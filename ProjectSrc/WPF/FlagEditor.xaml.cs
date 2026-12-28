using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace RobloxStudioModManager.WPF
{
    public partial class FlagEditor : Window
    {
        internal class ClientSettings
        {
            public Dictionary<string, string> ApplicationSettings = null;
        }

        internal class FlagDefaults
        {
            public int Format = 0;
            public Dictionary<string, string> Defaults = null;
        }

        private static VersionManifest versionRegistry => Program.State.VersionData;
        private static SortedDictionary<string, FVariable> flagRegistry => Program.State.FlagEditor;

        private static readonly IReadOnlyDictionary<string, string> flagTypes = new Dictionary<string, string>()
        {
            {"Flag",   "false"},
            {"Int",    "0"},
            {"String", " "},
            {"Log",    "0"},
        };

        private const string OVERRIDE_STATUS_OFF = "No local overrides were found on load.";
        private const string OVERRIDE_STATUS_ON = "Values highlighted in red were overridden locally.";

        private const string ENGINE_DEFAULTS_FILE = "FFlagDefaults.json";
        private const int ENGINE_DEFAULTS_FORMAT = 1;

        private const string CLIENT_SETTINGS_URL = "https://clientsettingscdn.roblox.com/v2/settings/application/PCDesktopClient";

        private static FlagRow ToRow(FVariable f) => new(f, flagRegistry.ContainsKey(f.Key));

        private List<FVariable> allFlags = new();
        private readonly ObservableCollection<FlagRow> overrides = new();

        public FlagEditor()
        {
            InitializeComponent();
            overrideGrid.ItemsSource = overrides;
        }

        protected override void OnClosed(EventArgs e)
        {
            Program.SaveState();
            base.OnClosed(e);
        }

        private static string getTypeDefault(string key)
        {
            string type = new FVariable(key, "").Type;

            foreach (var pair in flagTypes)
                if (type.EndsWith(pair.Key, Program.StringFormat))
                    return pair.Value;

            return "??";
        }

        // Maps each known flag to its engine default (null if it couldn't be determined).
        // Results are cached next to Studio and rescanned whenever the Studio version changes.
        private static Dictionary<string, string> loadEngineDefaults(string studioPath, string studioDir)
        {
            string versionGuid = versionRegistry.VersionGuid;
            string cachePath = Path.Combine(studioDir, ENGINE_DEFAULTS_FILE);

            if (versionRegistry.LastFlagScanVersion == versionGuid && File.Exists(cachePath))
            {
                try
                {
                    string json = File.ReadAllText(cachePath);
                    var data = JsonConvert.DeserializeObject<FlagDefaults>(json);

                    if (data.Format == ENGINE_DEFAULTS_FORMAT)
                    {
                        return data.Defaults;
                    }
                }
                catch (JsonException)
                {
                    // Fall through and rescan.
                }
            }

            var defaults = StudioFFlagDumper.DumpCppFlagDefaults(studioPath);
            var extraContentDir = Path.Combine(studioDir, "ExtraContent");

            if (Directory.Exists(extraContentDir))
                // DefineFast* only registers a flag if the engine hasn't already, so C++ defaults take priority.
                foreach (var pair in StudioFFlagDumper.DumpLuaFlagDefaults(extraContentDir))
                    defaults.TryAdd(pair.Key, pair.Value);

            var newDefaults = new FlagDefaults()
            {
                Format = ENGINE_DEFAULTS_FORMAT,
                Defaults = defaults
            };

            File.WriteAllText(cachePath, JsonConvert.SerializeObject(newDefaults));
            versionRegistry.LastFlagScanVersion = versionGuid;

            return defaults;
        }

        // Values served by the web JSON API, which override the engine defaults at runtime.
        private static async Task<Dictionary<string, string>> fetchWebOverrides()
        {
            var overrides = new Dictionary<string, string>();

            try
            {
                using (var http = new HttpClient())
                {
                    var settings = await http.GetStringAsync(CLIENT_SETTINGS_URL).ConfigureAwait(false);
                    var data = JsonConvert.DeserializeObject<ClientSettings>(settings);

                    if (data?.ApplicationSettings == null)
                        return overrides;

                    foreach (var pair in data.ApplicationSettings)
                    {
                        if (pair.Key.EndsWith("_PlaceFilter", Program.StringFormat))
                            continue;

                        overrides[pair.Key] = pair.Value;
                    }
                }
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is JsonException)
            {
                // Offline or unexpected response, fall back to the engine defaults alone.
            }

            return overrides;
        }

        private async void Window_Loaded(object sender, RoutedEventArgs e)
        {
            IsEnabled = false;
            Cursor = Cursors.Wait;

            var studioPath = StudioBootstrapper.GetStudioPath();
            var studioDir = StudioBootstrapper.GetStudioDirectory();

            var engineDefaults = await Task.Run(() => loadEngineDefaults(studioPath, studioDir));
            Program.SaveState();

            var webOverrides = await fetchWebOverrides();
            var flagSetup = new List<FVariable>(engineDefaults.Count);

            // Initialize flag browser
            foreach (var pair in engineDefaults)
            {
                string name = pair.Key;

                if (!webOverrides.TryGetValue(name, out string value))
                    value = pair.Value ?? getTypeDefault(name);

                var defaultFlag = new FVariable(name, value);

                if (defaultFlag.Type == "")
                    continue;

                if (flagRegistry.TryGetValue(defaultFlag.Key, out var flag))
                    flag.Reset = defaultFlag.Reset;
                else
                    flag = defaultFlag;

                flagSetup.Add(flag);
            }

            allFlags = flagSetup
                .OrderBy(flag => flag.Key)
                .ToList();


            foreach (var flag in flagRegistry.Values)
                overrides.Add(new FlagRow(flag, true));

            refreshFlags();
            updateStatus();
            IsEnabled = true;
            Cursor = null;
        }

        private void refreshFlags()
        {
            flagGrid.ItemsSource = allFlags
                .Where(f => f.Name.Contains(flagSearchFilter.Text, StringComparison.OrdinalIgnoreCase))
                .OrderBy(f => f.Name)
                .Select(ToRow)
                .ToList();
        }

        private void updateStatus()
        {
            bool any = overrides.Count > 0;
            overrideStatus.Text = any ? "Values highlighted in red were overridden locally." : "No local overrides were found on load.";
            overrideStatus.Foreground = any ? Brushes.Red : Brushes.Black;
        }

        private void addFlagOverride(FVariable flag)
        {
            var row = overrides.FirstOrDefault(r => r.Flag.Key == flag.Key);

            if (row == null)
            {
                if (flag.Type.EndsWith("Flag", Program.StringFormat) && bool.TryParse(flag.Value, out bool value))
                    flag.SetValue((!value).ToString().ToLowerInvariant());

                flagRegistry[flag.Key] = flag;
                overrides.Add(row = new FlagRow(flag, true));
                refreshFlags();
                updateStatus();
            }

            tabs.SelectedItem = overridesTab;
            overrideGrid.SelectedItem = row;
            overrideGrid.ScrollIntoView(row);
        }

        private void removeOverride(FlagRow row)
        {
            row.Flag.Clear();
            flagRegistry.Remove(row.Flag.Key);
            overrides.Remove(row);
        }

        private void overrideSelected_Click(object sender, RoutedEventArgs e)
        {
            if (flagGrid.SelectedItem is FlagRow row)
                addFlagOverride(row.Flag);
        }

        private void removeSelected_Click(object sender, RoutedEventArgs e)
        {
            if (overrideGrid.SelectedItem is not FlagRow row) return;
            removeOverride(row);
            refreshFlags();
            updateStatus();
        }

        private void removeAll_Click(object sender, RoutedEventArgs e)
        {
            var result = MessageBox.Show(this, "Are you sure you would like to remove all flag overrides?\nThis will also delete any custom flags!",
                "Confirmation", MessageBoxButton.YesNo, MessageBoxImage.Warning);

            if (result != MessageBoxResult.Yes) return;

            foreach (var row in overrides.ToList())
                removeOverride(row);

            refreshFlags();
            updateStatus();
        }

        private void addCustom_Click(object sender, RoutedEventArgs e)
        {
            var creator = new FlagCreator { Owner = this };
            if (creator.ShowDialog() != true) return;

            string type = creator.Result.Type;
            string value = flagTypes.FirstOrDefault(p => type.EndsWith(p.Key, Program.StringFormat)).Value;
            var flag = new FVariable(type + creator.Result.Name, value, true);

            // Added here so the initial value is not toggled or duplicated.
            flagRegistry[flag.Key] = flag;
            var old = overrides.FirstOrDefault(r => r.Flag.Key == flag.Key);
            if (old != null) overrides.Remove(old);
            overrides.Add(new FlagRow(flag, true));
            tabs.SelectedItem = overridesTab;
            updateStatus();
        }

        private void flagSearchFilter_TextChanged(object sender, TextChangedEventArgs e) => refreshFlags();

        private void flagGrid_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (e.OriginalSource is FrameworkElement { DataContext: FlagRow row })
            {
                Clipboard.SetText(row.Value);
                notice.Text = $"{row.Name}: value copied to clipboard!";
            }
        }

        private void value_ToolTipOpening(object sender, ToolTipEventArgs e)
        {
            var textBlock = (TextBlock)sender;

            var text = new FormattedText(
                textBlock.Text,
                CultureInfo.CurrentCulture,
                textBlock.FlowDirection,
                new Typeface(textBlock.FontFamily, textBlock.FontStyle, textBlock.FontWeight, textBlock.FontStretch),
                textBlock.FontSize,
                Brushes.Black,
                VisualTreeHelper.GetDpi(textBlock).PixelsPerDip);

            e.Handled = text.WidthIncludingTrailingWhitespace <= textBlock.ActualWidth;
        }

        public static void ApplyFlags()
        {
            var json = new JObject();

            foreach (string flagName in flagRegistry.Keys)
            {
                var flag = flagRegistry[flagName];
                string value = flag.Value;

                var token = JToken.FromObject(value);
                json.Add(flagName, token);
            }
            ;

            string file = json.ToString();
            string localAppData = Environment.GetEnvironmentVariable("LocalAppData");

            string clientSettings = Path.Combine(localAppData, "Roblox", "ClientSettings");
            Directory.CreateDirectory(clientSettings);

            string filePath = Path.Combine(clientSettings, "ClientAppSettings.json");
            File.WriteAllText(filePath, file);
        }
    }
}
