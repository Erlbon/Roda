// Roda addition (7 Dec 2026, cards 2315C-2320A): what Roda's two update buttons do. Desktop build only: RodaPE has
// no update buttons (a PE is rebuilt, not updated).
//
// Card 411 stands: nothing here runs by itself. "Check for updates" asks GitHub for the latest release (one small
// request to api.github.com); "Update now" downloads that release's setup into %LOCALAPPDATA%\Roda\Updates, checks
// it against the release's SHA256SUMS.txt and GitHub's own fingerprint (2319A), and after one question runs it
// silently (2318A); the setup closes Roda, replaces the files and starts Roda again (453A). Every step is logged.
#if !RODAPE
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.Common.Updates;
using System;
using System.Diagnostics;
using System.IO;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Updates
{
    public static class RodaUpdater
    {
        private static readonly HttpClient Http = MakeClient();

        /// <summary>Where "Update now" puts the setup it downloads; emptied at Roda's next start.</summary>
        public static string DownloadFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roda", "Updates");

        /// <summary>The running Roda's version (0.4.605 from "0.4.605+b12c0edb60").</summary>
        public static Version RunningVersion
        {
            get
            {
#if DEBUG
                // For trying the buttons from a build folder: pretend to be an older Roda (Debug builds only)
                var pretend = UpdateRules.ParseVersion(Environment.GetEnvironmentVariable("RODA_UPDATE_PRETEND_VERSION"));
                if (pretend != null) return pretend;
#endif
                return UpdateRules.ParseVersion(ThisAssembly.AssemblyInformationalVersion);
            }
        }

        public static string RunningFrom => AppContext.BaseDirectory;

        /// <summary>The folder the setup recorded (HKCU\Software\Roda, Install_Dir), or null.</summary>
        public static string SetupFolder
        {
            get
            {
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(@"Software\Roda");
                    return key?.GetValue("Install_Dir") as string;
                }
                catch (Exception) { return null; }
            }
        }

        /// <summary>2320A: true when this Roda was installed with the setup (and so can update itself).</summary>
        public static bool InstalledWithSetup => UpdateRules.IsSetupInstall(SetupFolder, RunningFrom);

        /// <summary>"Check for updates": the latest release, or null with the reason in <paramref name="error"/>.</summary>
        public static async Task<(ReleaseInfo release, string error)> CheckAsync(CancellationToken cancel = default)
        {
            ShellLogger.Info($"Updates: asking {UpdateRules.LatestUrl} for the latest release (this Roda is {RunningVersion})");
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, UpdateRules.LatestUrl);
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                using var response = await Http.SendAsync(request, cancel).ConfigureAwait(false);
                string body = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    ShellLogger.Warning($"Updates: GitHub answered {(int)response.StatusCode} {response.ReasonPhrase}");
                    return (null, $"GitHub answered {(int)response.StatusCode} {response.ReasonPhrase}");
                }
                var release = UpdateRules.ParseLatest(body);
                if (release == null)
                {
                    ShellLogger.Warning("Updates: GitHub's answer has no Roda release Roda can read");
                    return (null, "GitHub's answer has no Roda release Roda can read");
                }
                ShellLogger.Info($"Updates: the latest release is {release.Tag} ({release.Published:yyyy-MM-dd}); setup {release.Setup?.Name ?? "missing"}, {UpdateRules.SumsName} {(release.Sums != null ? "present" : "missing")}");
                return (release, null);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException)
            {
                ShellLogger.Warning($"Updates: could not reach GitHub: {e.Message}");
                return (null, $"could not reach GitHub: {e.Message}");
            }
        }

        /// <summary>
        /// "Update now", first half: downloads the setup and checks it. Returns the checked file, or null with the
        /// reason. A file that fails the check is deleted at once.
        /// </summary>
        public static async Task<(string path, string error)> DownloadAsync(ReleaseInfo release, IProgress<int> percent, CancellationToken cancel = default)
        {
            if (release?.Setup == null) return (null, "the release has no setup");
            if (release.Sums == null) return (null, $"the release has no {UpdateRules.SumsName}");

            string folder = DownloadFolder;
            string path = Path.Combine(folder, release.Setup.Name);
            try
            {
                Directory.CreateDirectory(folder);
                ShellLogger.Info($"Updates: downloading {release.Sums.Url}");
                string sums = await Http.GetStringAsync(release.Sums.Url, cancel).ConfigureAwait(false);
                string sumsHex = UpdateRules.HashFromSums(sums, release.Setup.Name);

                ShellLogger.Info($"Updates: downloading {release.Setup.Url} ({release.Setup.Size} bytes) to {path}");
                using (var response = await Http.GetAsync(release.Setup.Url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    long total = response.Content.Headers.ContentLength ?? release.Setup.Size;
                    using var from = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
                    using var to = new FileStream(path, FileMode.Create, FileAccess.Write, FileShare.None);
                    var buffer = new byte[81920];
                    long done = 0;
                    int last = -1, n;
                    while ((n = await from.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
                    {
                        await to.WriteAsync(buffer.AsMemory(0, n), cancel).ConfigureAwait(false);
                        done += n;
                        int p = total > 0 ? (int)(done * 100 / total) : 0;
                        if (p != last) { last = p; percent?.Report(p); }
                    }
                }

                string actual;
                using (var file = File.OpenRead(path))
                    actual = Convert.ToHexString(SHA256.HashData(file)).ToLowerInvariant();
                string why = UpdateRules.WhyNotSafe(actual, sumsHex, release.Setup.Sha256);
                if (why != null)
                {
                    ShellLogger.Warning($"Updates: {release.Setup.Name} refused: {why} (file {actual}, {UpdateRules.SumsName} {sumsHex ?? "none"}, GitHub {release.Setup.Sha256 ?? "none"}); deleted");
                    TryDelete(path);
                    return (null, why);
                }
                ShellLogger.Info($"Updates: {release.Setup.Name} matches {UpdateRules.SumsName}{(release.Setup.Sha256 != null ? " and GitHub's fingerprint" : "")} ({actual})");
                return (path, null);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException || e is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Updates: the download failed: {e.Message}");
                TryDelete(path);
                return (null, cancel.IsCancellationRequested ? "cancelled" : $"the download failed: {e.Message}");
            }
        }

        /// <summary>
        /// "Update now", second half (after the question): runs the checked setup silently. The setup closes this Roda,
        /// replaces the files and starts Roda again; the setup file is deleted at the next start.
        /// </summary>
        public static bool RunSetup(string path)
        {
            try
            {
                ShellLogger.Info($"Updates: running \"{path}\" /S; it closes Roda, replaces the files in {RunningFrom} and starts Roda again");
                Process.Start(new ProcessStartInfo(path, "/S") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path) });
                return true;
            }
            catch (Exception e)
            {
                ShellLogger.Error($"Updates: could not start the setup: {e.Message}");
                return false;
            }
        }

        /// <summary>At Roda's start: removes setups left in the download folder by an earlier update (2318A).</summary>
        public static void CleanUp()
        {
            try
            {
                string folder = DownloadFolder;
                if (!Directory.Exists(folder)) return;
                foreach (string f in Directory.GetFiles(folder, "RodaSetup-*.exe"))
                {
                    if (TryDelete(f)) ShellLogger.Info($"Updates: deleted {f}, the setup of an earlier update");
                }
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"Updates: could not tidy {DownloadFolder}: {e.Message}");
            }
        }

        private static bool TryDelete(string path)
        {
            try { if (File.Exists(path)) { File.Delete(path); return true; } } catch (Exception) { }
            return false;
        }

        private static HttpClient MakeClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromMinutes(15) };
            // GitHub's API wants a User-Agent; this one names only the program
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Roda-update-check");
            return c;
        }
    }
}
#endif
