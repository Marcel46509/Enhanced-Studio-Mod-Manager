using System;
using System.Globalization;
using System.Collections.Generic;
using System.IO;
using System.Runtime.Versioning;
using System.Windows;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using Microsoft.Win32;
using RobloxStudioModManager.WPF;
using RobloxStudioModManager.Classes;

namespace RobloxStudioModManager
{
    static class Program
    {
        public const string RepoBranch = "main";
        public const string RepoOwner = "Marcel46509";
        public const string RepoName = "Enhanced-Studio-Mod-Manager";

        public static readonly string ReleaseUrl = $"https://api.github.com/repos/{RepoOwner}/{RepoName}/releases/latest";

        public const string BaseUrl = "https://setup.rbxcdn.com";
        public static readonly string BaseConfigUrl = $"https://raw.githubusercontent.com/{RepoOwner}/{RepoName}/{RepoBranch}/Config/";

        public static readonly CultureInfo Format = CultureInfo.InvariantCulture;

        public const StringComparison StringFormat = StringComparison.Ordinal;
        public static readonly NumberFormatInfo NumberFormat = NumberFormatInfo.InvariantInfo;

        public static string CurrentDirectory { get; private set; }
        public static string RootDir { get; private set; }

        public static ModManagerState State { get; private set; }
        public static Updater SelfUpdater { get; private set; }

        private readonly static JsonSerializerSettings JsonSettings = new()
        {
            ContractResolver = new OrdinalSortJson()
        };

        [SupportedOSPlatform("windows")]
        private static RegistryKey GetSubKey(this RegistryKey key, params string[] path)
        {
            string constructedPath = Path.Combine(path);
            return key.CreateSubKey(constructedPath, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryOptions.None);
        }

        // This sets up the following:
        // 1: The File Protocol to open .rbxl/.rbxlx files through the mod manager.
        // 2: The URI Protocol to open places from the website through the mod manager.
        // 3: The URI Protocol to route OAuth2 login requests to where we write RobloxStudioBeta.exe

        [SupportedOSPlatform("windows")]
        public static void UpdateStudioRegistryProtocols(string studioPath)
        {
            const string _ = ""; // Default empty key/value.

            string modManagerPath = Environment.ProcessPath;

            // Register the base "Roblox.Place" open protocol.
            RegistryKey classes = Registry.CurrentUser.GetSubKey("SOFTWARE", "Classes");

            RegistryKey robloxPlace = classes.GetSubKey("Roblox.Place");
            robloxPlace.SetValue(_, "Roblox Place");

            RegistryKey robloxPlaceCmd = robloxPlace.GetSubKey("shell", "open", "command");
            robloxPlaceCmd.SetValue(_, $"\"{modManagerPath}\" -task EditFile -localPlaceFile \"%1\"");

            // Pass the .rbx, .rbxl and .rbxlx file formats to Roblox.Place
            RegistryKey[] robloxLevelPass =
            {
                classes.GetSubKey(".rbx"),
                classes.GetSubKey(".rbxl"),
                classes.GetSubKey(".rbxlx")
            };

            foreach (RegistryKey rbxLevel in robloxLevelPass)
            {
                rbxLevel.SetValue(_, "Roblox.Place");
                rbxLevel.GetSubKey("Roblox.Place", "ShellNew");
            }

            // Setup the URI protocol for opening the mod manager through the website.
            RegistryKey robloxStudioUri = GetSubKey(classes, "roblox-studio");
            robloxStudioUri.SetValue(_, "URL: Roblox Protocol");
            robloxStudioUri.SetValue("URL Protocol", _);

            RegistryKey studioUriCmd = GetSubKey(robloxStudioUri, "shell", "open", "command");
            studioUriCmd.SetValue(_, $"\"{modManagerPath}\" %1");

            // Setup authentication route.
            RegistryKey robloxStudioAuthUri = GetSubKey(classes, "roblox-studio-auth");
            robloxStudioAuthUri.SetValue(_, "URL: Roblox Protocol");
            robloxStudioAuthUri.SetValue("URL Protocol", _);

            RegistryKey studioAuthUriCmd = GetSubKey(robloxStudioAuthUri, "shell", "open", "command");
            studioAuthUriCmd.SetValue(_, $"\"{studioPath}\" %1");

            // Set the default icon for all protocols.
            RegistryKey[] appReg =
            {
                robloxPlace,
                robloxStudioUri,
                robloxStudioAuthUri,
            };

            foreach (RegistryKey app in appReg)
            {
                RegistryKey defaultIcon = GetSubKey(app, "DefaultIcon");
                defaultIcon.SetValue(_, $"{modManagerPath},0");
            }
        }

        public static void SaveState()
        {
            var stateFile = Path.Combine(RootDir, "state.json");
            string json = JsonConvert.SerializeObject(State, Formatting.Indented, JsonSettings);
            File.WriteAllText(stateFile, json);
        }

        [STAThread]
        [SupportedOSPlatform("windows")]
        static void Main(string[] rawArgs)
        {
            // Init the REAL current directory

            string currentFilePath = Environment.ProcessPath;

            CurrentDirectory = Path.GetDirectoryName(currentFilePath)!;

            // Initialize application state.

            var localAppData = Environment.GetEnvironmentVariable("localappdata");
            RootDir = Path.Combine(localAppData, "Enhanced Studio Mod Manager");

            if (!Directory.Exists(RootDir))
                Directory.CreateDirectory(RootDir);

            var stateFile = Path.Combine(RootDir, "state.json");

            string json = "";

            if (File.Exists(stateFile))
                json = File.ReadAllText(stateFile);

            if (string.IsNullOrEmpty(json))
            {
                var root = new JObject();

                json = root.ToString();

                File.WriteAllText(stateFile, json);
            }

            string versionFile = Path.Combine(RootDir, "version.txt");

            bool skipPrompt = false;

            if (!File.Exists(versionFile))
            {
                File.WriteAllText(versionFile, "");
                skipPrompt = true; // Why? Let's say the user has a version from 202- of the mod manager, and they have no idea that a new version is available. So we force an update on first launch, It's only when user has never launched the mod manager before.
            }

            var unprocessedArgs = new List<string>();

            foreach (var rawArg in rawArgs)
            {
                var arg = rawArg.ToLowerInvariant();

                switch (arg)
                {
                    // This code is setup for multiple launch arguments in the future,
                    // but right now we only have one.

                    /*case "-allowunsupported":
                    {
                        AllowUnsupportedVersions = true; // Outdated
                        break;
                    }*/
                    default:
                        {
                            unprocessedArgs.Add(rawArg);
                            break;
                        }
                }
            }

            var args = unprocessedArgs.ToArray();

            State = JsonConvert.DeserializeObject<ModManagerState>(json) ?? new ModManagerState();

            if (State.AutoUpdates)
            {
                skipPrompt = true;
            }

            SelfUpdater = new Updater(ReleaseUrl, versionFile);

            while (SelfUpdater.IsUpdateAvailableAsync().Result) // Had to do it like that because Main() cannot be async.
            {
                MessageBoxResult result;

                if (!skipPrompt)
                {
                    result = MessageBox.Show("A new version of the Enhanced Studio Mod Manager is available. Would you like to update now?", "Update Available", MessageBoxButton.YesNo, MessageBoxImage.Information);
                }
                else
                {
                    result = MessageBoxResult.Yes;
                }

                if (result == MessageBoxResult.Yes)
                {
                    SelfUpdater.UpdateLauncherAsync().Wait();
                }
                else
                {
                    break;
                }

                return; // Exit the application after updating
            }

            var app = new App
            {
                ShutdownMode = ShutdownMode.OnMainWindowClose
            };

            app.InitializeComponent();
            app.Exit += (_, _) => SaveState();
            app.Run(new Launcher(args));
        }
    }
}