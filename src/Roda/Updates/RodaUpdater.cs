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
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Updates
{
    public static class RodaUpdater
    {
        /// <summary>Where "Update now" puts the setup it downloads; emptied at Roda's next start.</summary>
        public static string DownloadFolder =>
            Roda.Places.RodaFolder.Updates;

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

        /// <summary>The version Roda was updated (or went back) from, recorded when the setup was started
        /// (HKCU\Software\Roda, Updated_From); null when none was recorded.</summary>
        public static Version UpdatedFrom
        {
            get
            {
                try
                {
                    using var key = Registry.CurrentUser.OpenSubKey(@"Software\Roda");
                    return UpdateRules.ParseVersion(key?.GetValue("Updated_From") as string);
                }
                catch (Exception) { return null; }
            }
        }

        private static void RecordUpdatedFrom()
        {
            try
            {
                using var key = Registry.CurrentUser.CreateSubKey(@"Software\Roda");
                key.SetValue("Updated_From", RunningVersion?.ToString() ?? "");
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"Updates: could not record the version updated from: {e.Message}");
            }
        }

        /// <summary>2320A: true when this Roda was installed with the setup (and so can update itself).</summary>
        public static bool InstalledWithSetup => UpdateRules.IsSetupInstall(SetupFolder, RunningFrom);

        /// <summary>"Check for updates": the latest release, or null with the reason in <paramref name="error"/>.</summary>
        public static async Task<(ReleaseInfo release, string error)> CheckAsync(CancellationToken cancel = default)
        {
            ShellLogger.Info($"Updates: asking GitHub for the latest release (this Roda is {RunningVersion})");
            // Spoke Manager (10 Dec 2026): the shared fetch (ReleaseFetch), also used by the Spokes page
            var answer = await ReleaseFetch.LatestAsync($"{UpdateRules.Owner}/{UpdateRules.Repo}", cancel).ConfigureAwait(false);
            if (answer.Error != null) return (null, answer.Error);
            var release = UpdateRules.FromRelease(answer.Release);
            if (release == null)
            {
                ShellLogger.Warning("Updates: GitHub's answer has no Roda release Roda can read");
                return (null, "GitHub's answer has no Roda release Roda can read");
            }
            ShellLogger.Info($"Updates: the latest release is {release.Tag} ({release.Published:yyyy-MM-dd}); setup {release.Setup?.Name ?? "missing"}, {UpdateRules.SumsName} {(release.Sums != null ? "present" : "missing")}");
            return (release, null);
        }

        /// <summary>
        /// "Go back to the previous version" (11 Dec 2026): the release to go back to, or null with the reason. Asks
        /// GitHub for the recent releases (one small request); runs only from "Check for updates" (card 411 stands).
        /// </summary>
        public static async Task<(ReleaseInfo release, string error)> FindGoBackAsync(CancellationToken cancel = default)
        {
            var (list, error) = await ReleaseFetch.ListAsync($"{UpdateRules.Owner}/{UpdateRules.Repo}", cancel).ConfigureAwait(false);
            if (list == null) return (null, error);
            var back = UpdateRules.GoBackTo(list, RunningVersion, UpdatedFrom);
            bool recorded = back != null && UpdatedFrom != null && back.Version.Equals(UpdatedFrom);
            if (back == null) ShellLogger.Info($"Updates: no older release with a setup to go back to (this Roda is {RunningVersion})");
            else ShellLogger.Info($"Updates: going back would take {back.Tag}{(recorded ? ", the version this Roda was updated from" : "")}");
            return (back, null);
        }

        /// <summary>
        /// "Update now", first half: downloads the setup and checks it (ReleaseFetch). Returns the checked file, or null
        /// with the reason. A file that fails the check is deleted at once.
        /// </summary>
        public static async Task<(string path, string error)> DownloadAsync(ReleaseInfo release, IProgress<int> percent, CancellationToken cancel = default)
        {
            if (release?.Setup == null) return (null, "the release has no setup");
            if (release.Sums == null) return (null, $"the release has no {UpdateRules.SumsName}");
            var progress = percent == null ? null : new Progress<double>(p => percent.Report((int)(p * 100)));
            var result = await ReleaseFetch.DownloadCheckedAsync(release.Release, release.Setup, DownloadFolder, progress, cancel).ConfigureAwait(false);
            if (result.path != null) _checkedSetup = (result.path, HashOf(result.path));
            return result;
        }

        // The checked setup and its hash, so RunSetup can tell a file swapped while the question was open (card 3401)
        private static (string path, string sha256) _checkedSetup;

        private static string HashOf(string path)
        {
            using var stream = File.OpenRead(path);
            return Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
        }

        /// <summary>
        /// "Update now", second half (after the question): runs the checked setup silently. The setup closes this Roda,
        /// replaces the files and starts Roda again; the setup file is deleted at the next start.
        /// </summary>
        public static bool RunSetup(string path)
        {
            try
            {
                if (_checkedSetup.path != path || _checkedSetup.sha256 != HashOf(path))
                {
                    ShellLogger.Warning($"Updates: \"{path}\" is not the file that was checked; not run");
                    return false;
                }
                ShellLogger.Info($"Updates: running \"{path}\" /S; it closes Roda, replaces the files in {RunningFrom} and starts Roda again");
                RecordUpdatedFrom();   // so "Go back to the previous version" finds this version
                using var p = Process.Start(new ProcessStartInfo(path, "/S") { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(path) });
                return p != null;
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
                // Spoke Manager (10 Dec 2026): a part's package left by a failed Add
                foreach (string f in Directory.GetFiles(folder, "*.zip"))
                {
                    if (TryDelete(f)) ShellLogger.Info($"Updates: deleted {f}, left by an earlier download");
                }
                // A download that was cut off stays a week, so the next try goes on from where it stopped (DownloadRules)
                foreach (string f in Directory.GetFiles(folder, "*.part"))
                {
                    if (DownloadRules.StalePartial(File.GetLastWriteTimeUtc(f), DateTime.UtcNow) && TryDelete(f))
                        ShellLogger.Info($"Updates: deleted {f}, a download cut off more than a week ago");
                }
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"Updates: could not tidy {DownloadFolder}: {e.Message}");
            }
        }

        private static bool TryDelete(string path) => ReleaseFetch.TryDelete(path);
    }
}
#endif
