using System;
using System.Runtime.Versioning;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using RobloxDeployHistory;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Media;

namespace RobloxStudioModManager.WPF
{
    [SupportedOSPlatform("windows")]
    public partial class Launcher : Window
    {
        private static VersionManifest versionRegistry => Program.State.VersionData;
        private readonly string[] args = null;

        public Launcher(params string[] mainArgs)
        {
            if (mainArgs.Length > 0)
                args = mainArgs;

            InitializeComponent();

            releaseTag.Text = Program.SelfUpdater.CurrentVersion;
        }

        /*
        private void promptNewRelease(string releaseTag)
        {
#if !DEBUG
            IsEnabled = false;
 
            var result = MessageBox.Show
            (
                "There's a new version of the mod manager available!\n" +
                "This version is likely broken or no longer supported.\n" +
                "Would you like to check it out?",
 
                "Update available!",
                MessageBoxButton.YesNo,
                MessageBoxImage.Information
            );
 
            if (result == MessageBoxResult.Yes)
            {
                Process.Start(new ProcessStartInfo
                {
                    FileName = $"https://github.com/{Program.RepoOwner}/{Program.RepoName}/releases/tag/{releaseTag}",
                    UseShellExecute = true,
                });
                Application.Current.Shutdown();
            }
 
            IsEnabled = true;
#endif
        }
        */

        internal async void setVersionHistory(string channelName = "LIVE", string channelToken = "")
        {
            // Grab the version currently being targeted.
            string targetId = Program.State.TargetVersion;
            const string latest = "(Use Current Version)";

            // Clear the current list of target items.
            targetVersion.Items.Clear();
            targetVersion.Items.Add(latest);

            // Populate the items list using the deploy history.
            var deployLogs = await StudioDeployLogs.Get(Program.State.AllowUnsupportedVersions, channelName, channelToken);
            HashSet<DeployLog> targets = deployLogs.CurrentLogs;

            targetVersion.IsEnabled = deployLogs.HasHistory;
            targetVersionLabel.IsEnabled = deployLogs.HasHistory;

            if (deployLogs.ChannelName == channelName || deployLogs.ChannelName == "zbeta")
            {
                if (!string.IsNullOrEmpty(channelName)) Program.State.ChannelData.ChannelName = channelName;
                if (!string.IsNullOrEmpty(channelToken)) Program.State.ChannelData.ChannelToken = channelToken;
            }
            else
            {
                MessageBox.Show("Could not fetch client version info with the channel name and token!\nEnsure you have entered them correctly.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
                Program.State.ChannelData.ChannelName = "LIVE";
                Program.State.ChannelData.ChannelToken = "";
                channelNameBox.Text = "LIVE";
                channelTokenBox.Password = "";
            }

            if (deployLogs.HasHistory)
            {
                var items = targets
                    .OrderByDescending(t => t.CommitId)
                    .Cast<object>()
                    .ToArray();

                foreach (var item in items)
                    targetVersion.Items.Add(item);
            }

            // Select the deploy log being targeted.
            DeployLog target = targets
                .Where(log => log.VersionId == targetId)
                .FirstOrDefault();

            if (target != null)
            {
                targetVersion.SelectedItem = target;
                Cursor = null;
                IsEnabled = true;
                return;
            }

            // If the target isn't valid, fallback to live.
            targetVersion.SelectedItem = latest;
        }

        private void Window_Loaded(object sender, RoutedEventArgs e)
        {
            IsEnabled = false;
            Cursor = Cursors.Wait;

            if (args != null)
            {
                launchStudioButton_Click();

                WindowStyle = WindowStyle.None;

                Height = 0;
                Width = 0;

                SizeToContent = SizeToContent.Manual;

                Left = (SystemParameters.PrimaryScreenWidth - ActualWidth) / 2;
                Top = (SystemParameters.PrimaryScreenHeight - ActualHeight) / 2;

                Hide();

                return;
            }

            /*
            try
            {
                using var http = new HttpClient();

                string latestTag = (await http.GetStringAsync(Program.BaseConfigUrl + "LatestReleaseTag.txt")).Trim();

                if (latestTag != Program.ReleaseTag)
                    promptNewRelease(latestTag);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException)
            {
                MessageBox.Show("Could not fetch latest release tag!\nYou may not have an internet connection.", "Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
            */

            setVersionHistory();

            Cursor = null;
            IsEnabled = true;
        }

        public static string getModPath()
        {
            string root = Path.Combine(Program.RootDir, "ModFiles");

            if (!Directory.Exists(root))
            {
                // Build a folder structure so the usage is more clear.
                Directory.CreateDirectory(root);

                string[] folderPaths = new string[]
                {
                    "BuiltInPlugins",
                    "content/avatar",
                    "content/fonts",
                    "content/models",
                    "content/scripts",
                    "content/sky",
                    "content/sounds",
                    "content/textures",
                    "content/translations"
                };

                foreach (string f in folderPaths)
                {
                    string path = Path.Combine(root, f);
                    Directory.CreateDirectory(path);
                }
            }

            return root;
        }

        private void manageModsButton_Click(object sender, RoutedEventArgs e)
        {
            string modPath = getModPath();

            var open = new ProcessStartInfo()
            {
                FileName = modPath,
                UseShellExecute = true,
                Verb = "open"
            };

            Process.Start(open);
        }

        private bool confirmFlagWarning()
        {
            if (Program.State.DisableFlagWarning)
                return true;

            SystemSounds.Hand.Play();
            var dontShow = new CheckBox { Content = "Do not show this warning again.", Margin = new Thickness(0, 12, 0, 12) };
            var yes = new Button { Content = "Yes", Width = 90, Margin = new Thickness(0, 0, 8, 0) };
            var no = new Button { Content = "No", Width = 90, IsCancel = true, IsDefault = true };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Children = { yes, no } };
            var text = new TextBlock
            {
                TextWrapping = TextWrapping.Wrap,
                Text = "Editing flags can make Roblox Studio unstable, and could potentially corrupt your places and game data.\n\n" +
                       "You should not edit them unless you are just experimenting with new features locally, and you know what you're doing.\n\n" +
                       "Are you sure you would like to continue?"
            };
            var prompt = new Window
            {
                Title = "WARNING: HERE BE DRAGONS",
                Width = 425,
                SizeToContent = SizeToContent.Height,
                Owner = this,
                ResizeMode = ResizeMode.NoResize,
                WindowStartupLocation = WindowStartupLocation.CenterScreen,
                Content = new StackPanel { Margin = new Thickness(14), Children = { text, dontShow, buttons } }
            };
            yes.Click += (_, _) => prompt.DialogResult = true;

            if (prompt.ShowDialog() != true)
                return false;

            Program.State.DisableFlagWarning = dontShow.IsChecked == true;
            return true;
        }

        private async void editFVariablesButton_Click(object sender, RoutedEventArgs e)
        {
            if (!confirmFlagWarning())
                return;

            IsEnabled = false;
            Cursor = Cursors.Wait;

            try
            {
                var info = await StudioBootstrapper.GetCurrentVersionInfo();
                await BootstrapperForm.BringUpToDate(info.VersionGuid, "Some newer flags might be missing.");
                new FlagEditor { Owner = this }.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Flag editor failed");
            }
            finally
            {
                IsEnabled = true;
                Cursor = null;
                Activate();
            }
        }

        private async void launchStudioButton_Click(object sender = null, RoutedEventArgs e = null)
        {
            var overrideGuid = "";

            if (args != null && args.Length > 0 && args[0].StartsWith("version-"))
                overrideGuid = args[0];

            var bootstrapper = new StudioBootstrapper
            {
                ForceInstall = forceRebuild.IsChecked == true,
                ApplyModManagerPatches = true,
                OverrideGuid = overrideGuid
            };

            IsEnabled = false;
            Cursor = Cursors.Wait;

            try
            {
                await new BootstrapperForm(bootstrapper).Bootstrap();

                string studioRoot = StudioBootstrapper.GetStudioDirectory();
                string modPath = getModPath();

                foreach (string file in Directory.GetFiles(modPath, "*.*", SearchOption.AllDirectories))
                {
                    try
                    {
                        var info = new FileInfo(file);
                        var filePath = file;
                        var delete = false;

                        if (info.Length == 0 && info.Name.StartsWith("DELETE"))
                        {
                            var realName = info.Name[6..].TrimStart();
                            filePath = Path.Combine(info.DirectoryName, realName);
                            delete = true;
                        }

                        string relativeFile = filePath.Replace(modPath, studioRoot);
                        string relativeDir = Directory.GetParent(relativeFile).ToString();

                        if (!Directory.Exists(relativeDir))
                            Directory.CreateDirectory(relativeDir);

                        byte[] contents = info.Length > 0
                            ? File.ReadAllBytes(file)
                            : Array.Empty<byte>();

                        if (File.Exists(relativeFile))
                        {
                            byte[] relative = File.ReadAllBytes(relativeFile);

                            if (relative.SequenceEqual(contents))
                                continue;

                            if (delete)
                            {
                                File.Delete(relativeFile);
                                continue;
                            }

                            info.CopyTo(relativeFile, true);
                        }
                        else if (!delete)
                        {
                            File.WriteAllBytes(relativeFile, contents);
                        }
                    }
                    catch
                    {
                        Console.WriteLine("Failed to overwrite {0}!", file);
                    }
                }

                var robloxStudioInfo = new ProcessStartInfo()
                {
                    FileName = StudioBootstrapper.GetStudioPath(),
                    Arguments = ""
                };

                if (args != null)
                {
                    string firstArg = args[0];

                    if (firstArg != null && firstArg.StartsWith("roblox-studio", Program.StringFormat))
                    {
                        // Arguments were passed by URI.
                        robloxStudioInfo.Arguments = firstArg;
                    }
                    else
                    {
                        // Arguments were passed directly.
                        foreach (string rawArg in args)
                        {
                            string arg = rawArg.Contains(' ') ? $"\"{rawArg}\"" : rawArg;
                            robloxStudioInfo.Arguments += ' ' + arg;
                        }
                    }
                }

                if (openStudioDirectory.IsChecked == true)
                {
                    Process.Start(new ProcessStartInfo()
                    {
                        FileName = studioRoot,
                        UseShellExecute = true,
                    });
                }
                else
                {
                    versionRegistry.LastExecutedVersion = versionRegistry.VersionGuid;
                    Process.Start(robloxStudioInfo);
                }

                Program.SaveState();
                Environment.Exit(Environment.ExitCode);
            }
            catch (Exception ex)
            {
                Show();
                IsEnabled = true;
                Cursor = null;
                MessageBox.Show(ex.ToString(), "Launch failed");
            }
        }

        private void targetVersion_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (targetVersion.SelectedIndex == 0)
            {
                Program.State.TargetVersion = "";
                return;
            }

            if (targetVersion.SelectedItem is not DeployLog target) return;
            Program.State.TargetVersion = target.VersionId;

            if (target.Unsupported)
            {
                MessageBox.Show(
                    "This version of Roblox Studio is no longer supported!\nYou are strongly advised against using it in the future.\nNo technical support will be provided, use it at your own risk!",
                    "Tread Lightly!",

                    MessageBoxButton.OK,
                    MessageBoxImage.Warning
                );
            }
        }

        private void channelTokenBox_LostFocus(object sender, RoutedEventArgs e)
        {
            setVersionHistory(channelNameBox.Text, channelTokenBox.Password);
        }

        private void settingsButton_Click(object sender, RoutedEventArgs e)
        {
            IsEnabled = false;
            Cursor = Cursors.Wait;

            try
            {
                new Settings { Owner = this }.ShowDialog();
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "Settings failed");
            }
            finally
            {
                IsEnabled = true;
                Cursor = null;
                Activate();
            }
        }
    }
}
