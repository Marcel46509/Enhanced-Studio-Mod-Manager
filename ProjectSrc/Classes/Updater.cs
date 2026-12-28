using Newtonsoft.Json;
using RobloxStudioModManager.Classes.Globals;
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows;

namespace RobloxStudioModManager.Classes
{
    public class Updater
    {
        private readonly string ReleaseLink;

        public readonly string CurrentVersion;
        private readonly string VersionFilePath;

        private readonly HttpClient httpClient = new();

        public Updater(string releaseLink, string versionFilePath = "")
        {
            ReleaseLink = releaseLink;
            CurrentVersion = File.ReadAllText(versionFilePath);
            VersionFilePath = versionFilePath;
        }

        public async Task<bool> IsUpdateAvailableAsync()
        {
            try
            {
                GithubRelease.Item releaseJson = await GetLatestReleaseAsync();

                if (releaseJson == null)
                {
                    return false;
                }

                string latestVersion = releaseJson.TagName;

                return !string.IsNullOrEmpty(latestVersion) && !latestVersion.Equals(CurrentVersion, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error while checking for updates: {ex.Message}");

                return false;
            }
        }

        public async Task<bool> UpdateLauncherAsync()
        {
            try
            {
                GithubRelease.Item releaseJson = await GetLatestReleaseAsync();

                if (releaseJson == null)
                {
                    return false;
                }

                string downloadUrl = releaseJson.Assets[0].BrowserDownloadUrl;

                if (string.IsNullOrEmpty(downloadUrl))
                {
                    return false;
                }

                var downloadResponse = await httpClient.GetAsync(downloadUrl);

                downloadResponse.EnsureSuccessStatusCode();

                var fileBytes = await downloadResponse.Content.ReadAsByteArrayAsync();

                string currentFilePath = Environment.ProcessPath;
                string currentDirectory = Path.GetDirectoryName(currentFilePath)!;

                string newFilePath = Path.Combine(currentDirectory, "EnhancedStudioModManager.exe.new");

                string getFileNamePath = Path.GetFileName(currentFilePath);

                File.WriteAllBytes(newFilePath, fileBytes);

                string script = $@"
                    while(Get-Process -Id {Environment.ProcessId} -ErrorAction SilentlyContinue){{
                       Start-Sleep -Milliseconds 500
                    }}

                    Remove-Item '{getFileNamePath}' -Force
                    Move-Item '{newFilePath}' '{currentFilePath}' -Force

                    Start-Process '{currentFilePath}'
                ";

                Process.Start(new ProcessStartInfo
                {
                    FileName = "powershell.exe",
                    Arguments = $"-ExecutionPolicy Bypass -Command \"{script}\"",
                    CreateNoWindow = true,
                    UseShellExecute = false
                });

                File.WriteAllText(VersionFilePath, releaseJson.TagName);

                return true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"Error while updating the launcher: {ex.Message}");

                return false;
            }
        }

        private async Task<GithubRelease.Item> GetLatestReleaseAsync()
        {
            if (!httpClient.DefaultRequestHeaders.Contains("User-Agent"))
            {
                httpClient.DefaultRequestHeaders.Add("User-Agent", "EnhancedStudioModManager");
            }

            try
            {
                var response = await httpClient.GetAsync(ReleaseLink);

                response.EnsureSuccessStatusCode();

                var releaseInfo = await response.Content.ReadAsStringAsync();

                GithubRelease.Item releaseJson = JsonConvert.DeserializeObject<GithubRelease.Item>(releaseInfo);

                return releaseJson;
            }
            catch (Exception ex)
            {
                if (Program.State.DebugMode)
                {
                    MessageBox.Show($"Error while fetching the latest release: {ex.Message}");
                }

                return null;
            }
        }
    }
}
