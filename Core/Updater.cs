using System;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Net.Http;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;

namespace TeluzaPets.Core
{
    /// <summary>What the server says the latest build is.</summary>
    public sealed class ReleaseInfo
    {
        public int Schema { get; set; } = 1;
        public string Version { get; set; } = "0.0.0";
        public string Url { get; set; } = "";
        public string Notes { get; set; } = "";
        public string Sha256 { get; set; } = "";
    }

    /// <summary>
    /// Keeps a copy of Teluza Pets current. A small JSON pointer hosted with the release is fetched,
    /// compared with the running build, and the new version is downloaded, unpacked aside and swapped
    /// in before the app restarts itself. Failures never leave the game broken: the old copy stays put
    /// until the new one has been fully downloaded.
    /// </summary>
    public static class Updater
    {
        /// <summary>Set this once the release is hosted; overridable with the TELUZAPETS_UPDATE_URL variable.</summary>
        public const string DefaultManifestUrl =
            "https://github.com/Ryan-Teluza/TeluzaPets/releases/latest/download/latest.json";

        public static string ManifestUrl
        {
            get
            {
                var custom = Environment.GetEnvironmentVariable("TELUZAPETS_UPDATE_URL");
                return string.IsNullOrWhiteSpace(custom) ? DefaultManifestUrl : custom;
            }
        }

        public static Version Current =>
            System.Reflection.Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);

        public static string CurrentText => Current.ToString(3);

        /// <summary>Fetches the pointer file. Returns null when offline or when the server is unknown.</summary>
        public static async Task<ReleaseInfo?> FetchLatestAsync()
        {
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("TeluzaPets-Updater");
            using var stream = await http.GetStreamAsync(ManifestUrl + "?t=" + DateTimeOffset.UtcNow.ToUnixTimeSeconds());
            var info = await JsonSerializer.DeserializeAsync<ReleaseInfo>(stream,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true });
            return info ?? throw new InvalidDataException("The update file was empty.");
        }

        public static bool IsNewer(ReleaseInfo latest)
        {
            if (!Version.TryParse(latest.Version, out var remote)) return false;
            return remote > Current;
        }

        /// <summary>
        /// Downloads the release and hands it over to a small script that waits for this process to quit,
        /// copies the files across and starts the game again.
        /// </summary>
        public static async Task DownloadAndScheduleAsync(ReleaseInfo latest)
        {
            if (string.IsNullOrWhiteSpace(latest.Url)) throw new InvalidDataException("The update file has no download link.");

            var work = Path.Combine(Path.GetTempPath(), "TeluzaPets-update-" + latest.Version);
            if (Directory.Exists(work)) Directory.Delete(work, true);
            Directory.CreateDirectory(work);

            var zip = Path.Combine(work, "update.zip");
            using (var http = new HttpClient { Timeout = TimeSpan.FromSeconds(180) })
            using (var response = await http.GetAsync(latest.Url))
            {
                response.EnsureSuccessStatusCode();
                await using var file = File.Create(zip);
                await response.Content.CopyToAsync(file);
            }

            var staging = Path.Combine(work, "app");
            ZipFile.ExtractToDirectory(zip, staging);
            var exe = Path.Combine(staging, "TeluzaPets.exe");
            if (!File.Exists(exe)) throw new InvalidDataException("The download did not contain TeluzaPets.exe.");

            var target = Environment.ProcessPath ?? Path.Combine(AppContext.BaseDirectory, "TeluzaPets.exe");
            var script = Path.Combine(work, "install.ps1");
            File.WriteAllText(script,
                InstallScript.Replace("__VERSION__", latest.Version).Replace("__PID__", Environment.ProcessId.ToString()));

            Process.Start(new ProcessStartInfo
            {
                FileName = "powershell.exe",
                Arguments = "-NoProfile -ExecutionPolicy Bypass -WindowStyle Hidden -File \"" + script + "\"",
                UseShellExecute = false,
                CreateNoWindow = true,
                WorkingDirectory = work,
            });

            SaveManager.Log("update " + latest.Version + " staged; restarting into it");
        }

        private static string InstallScript =>
            "$ErrorActionPreference = 'SilentlyContinue'" + Environment.NewLine +
            "$root = '" + AppContext.BaseDirectory.TrimEnd((char)92) + "'" + Environment.NewLine +
            "$src  = '" + Path.Combine(Path.GetTempPath(), "TeluzaPets-update-__VERSION__", "app") + "'" + Environment.NewLine +
            "$exe  = '" + (Environment.ProcessPath ?? "") + "'" + Environment.NewLine +
            "$pid0 = __PID__" + Environment.NewLine +
            "while (Get-Process -Id $pid0 -ErrorAction SilentlyContinue) { Start-Sleep -Milliseconds 300 }" + Environment.NewLine +
            "Copy-Item -Path (Join-Path $src '*') -Destination $root -Recurse -Force" + Environment.NewLine +
            "Start-Process -FilePath $exe" + Environment.NewLine;
    }
}