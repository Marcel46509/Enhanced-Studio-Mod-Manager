using System;
using System.Diagnostics;
using System.IO;
using System.Runtime.Versioning;
using System.Windows;

namespace RobloxStudioModManager.WPF
{
    [SupportedOSPlatform("windows")]
    public partial class Settings : Window
    {
        public Settings()
        {
            InitializeComponent();

            debugModeCheckBox.IsChecked = Program.State.DebugMode;
            allowUnsupportedVersions.IsChecked = Program.State.AllowUnsupportedVersions;
            autoUpdateCheckBox.IsChecked = Program.State.AutoUpdates;
        }

        private void shortcutButton_Click(object sender, RoutedEventArgs e)
        {
            string exePath = Environment.ProcessPath;
            string shortcutPath = Path.Combine(Program.CurrentDirectory, "Roblox Studio.lnk");

            try
            {
                if (File.Exists(shortcutPath))
                {
                    File.Delete(shortcutPath);
                }

                Type shellType = Type.GetTypeFromProgID("WScript.Shell");

                dynamic shell = Activator.CreateInstance(shellType);

                var shortcut = shell.CreateShortcut(shortcutPath);

                shortcut.TargetPath = exePath;
                shortcut.WorkingDirectory = Path.GetDirectoryName(exePath);
                shortcut.IconLocation = exePath;

                shortcut.Arguments = "-launch";
                shortcut.Description = "Launch Roblox Studio";

                shortcut.Save();

                Process.Start(new ProcessStartInfo
                {
                    FileName = Program.CurrentDirectory,
                    UseShellExecute = true,
                });
            }
            catch (Exception ex)
            {
                MessageBox.Show("Failed to create shortcut. \n" + ex.Message, "Shortcut failed");
            }
        }

        private void debugModeCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            Program.State.DebugMode = debugModeCheckBox.IsChecked ?? false;
        }

        private void allowUnsupportedVersions_Checked(object sender, RoutedEventArgs e)
        {
            Program.State.AllowUnsupportedVersions = allowUnsupportedVersions.IsChecked ?? false;

            if (Owner is Launcher mainWindow)
            {
                mainWindow.setVersionHistory();
            }
        }

        private void autoUpdateCheckBox_Checked(object sender, RoutedEventArgs e)
        {
            Program.State.AutoUpdates = autoUpdateCheckBox.IsChecked ?? false;
        }
    }
}
