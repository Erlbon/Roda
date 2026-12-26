// Roda addition (new file, 13 Dec 2026, 3024A). Licensed under the Apache License 2.0, like the rest of this tree.
// Desktop build only. Roda looks for a newer Roda and its parts once a day and after each start; card 411 changes in this one point. A look
// downloads nothing, except under the opt-in "Install updates by itself" (off by default); otherwise only "Update" and "Update all" download, after their question. What a look finds is kept on the Spoke
// Manager (RodaReady, the parts' lookups), where the Roda menu shows it as a mark and a line. The Android apps' own daily look (4233A)
// starts from here too; it has a tick of its own and is the Android room's work.

#if !RODAPE
using System;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Updates;
using Roda.Infrastructure.DependencyInjection;
using Roda.MenuBar;
using Roda.MenuBar.Spokes;

namespace Roda.Updates
{
    public sealed class UpdateLook : RodaBackgroundService
    {
        private readonly Settings _settings;
        private Timer _timer;

        /// <summary>The newest release the last look that reached GitHub found, or null.</summary>
        public static ReleaseInfo Newest { get; private set; }

        /// <summary>The newest release when it is newer than this Roda, or null.</summary>
        public static ReleaseInfo Found => Newest != null && UpdateRules.IsNewer(RodaUpdater.RunningVersion, Newest.Version) ? Newest : null;

        public UpdateLook(Settings settings)
        {
            _settings = settings;
            ServiceStartTask = new Task(() => _timer = new Timer(_ => Due(), null, TimeSpan.FromMinutes(2), TimeSpan.FromHours(1)));
        }

        private async void Due()
        {
            if (!await LookIfDueAsync()) AndroidRoomService.Instance?.LookForUpdates(asked: false);
        }

        /// <summary>True when Roda's own setup was started: Roda closes now.</summary>
        private async Task<bool> LookIfDueAsync()
        {
            if (!_settings.AutoCheckUpdates || !UpdateRules.LookIsDue(Newest != null && !SpokeManager.Instance.LookFailed, _settings.UpdatesLookedAt, DateTime.Now)) return false;
            ShellLogger.Info("Updates: looking for a newer Roda and its parts");
            await LookAsync(_settings);
            if (_installTried) return false;
            _installTried = true;   // only the first look after a start installs; a failure is not retried until the next start
            return await InstallIfAskedAsync();
        }

        private bool _installTried;

        /// <summary>The opt-in "Install updates by itself": download and check the setup like "Update now", then run it.
        /// Not when Roda is the Windows shell or was unzipped (cannot update itself).</summary>
        private async Task<bool> InstallIfAskedAsync()
        {
            var release = Found;
            if (!_settings.AutoInstallUpdates || release?.Setup == null || !RodaUpdater.InstalledWithSetup
                || ManagedShell.Common.Helpers.EnvironmentHelper.IsAppRunningAsShell) return false;
            ShellLogger.Info($"Updates: installing {release.Version} by itself, as the setting asks");
            var (path, error) = await RodaUpdater.DownloadAsync(release, null);
            if (path == null)
            {
                ShellLogger.Warning($"Updates: not installed by itself: {error}");
                return false;
            }
            return RodaUpdater.RunSetup(path);
        }

        /// <summary>One look for Roda and every part (2624A), from the daily look and from the Settings page's button.</summary>
        public static async Task<(ReleaseInfo release, string error)> LookAsync(Settings settings)
        {
            var (release, error) = await RodaUpdater.CheckAsync();
            if (release != null)
            {
                Newest = release;
                SpokeManager.LastUpdateError = null;
                SpokeManager.LastCheckedAt = DateTime.Now;
            }
            else
            {
                SpokeManager.LastUpdateError = error;
            }
            SpokeManager.Instance.RodaReady = Found?.Version;
            try
            {
                await SpokeManager.Instance.CheckAsync(release?.Release);
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"Updates: the parts could not be looked up: {e.Message}");
            }
            if (release != null) settings.UpdatesLookedAt = DateTime.Now;
            else ShellLogger.Warning($"Updates: could not look for a newer Roda: {error}");
            return (release, error);
        }

        public override void Dispose()
        {
            _timer?.Dispose();
            base.Dispose();
        }
    }
}
#endif
