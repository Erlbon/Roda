// Roda addition (new file, 16 Dec 2026, cards 3270A-3277B; ROADMAP 1764, 1305). Licensed under the Apache License 2.0.
// The status panel's copy of Windows' notifications. Windows' UserNotificationListener works for an unpackaged program
// (tried 16 Dec 2026), but its change event throws, so Windows' store is looked at every 2 seconds and the list read when it changed. Not in RodaPE: it has no
// Windows notification system. The text of a toast is private: it goes to the panel and to the history file, never to a log.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.Common;
#if !RODAPE
using Windows.UI.Notifications;
using Windows.UI.Notifications.Management;
#endif

namespace Roda.ActionCentre
{
    [System.Runtime.Versioning.SupportedOSPlatform("windows10.0.14393.0")]
    public sealed class WindowsToastAlerts
    {
        public const string AlertKey = "windows-notifications";

        /// <summary>For the Settings page (3277B): "Allowed", "Not allowed", or "" while not asked / not available.</summary>
        public static string Status { get; private set; } = "";

#if RODAPE
        public WindowsToastAlerts(AlertCenter center, IActionCentreOptions options) { }
        public void Start() { }
        public void Stop() { }
#else
        private readonly AlertCenter _center;
        private readonly IActionCentreOptions _options;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2) };
        private readonly string _historyFile = System.IO.Path.Combine(RodaPaths.DataFolder, "windows-notifications.json");
        private readonly ToastBanners _banners = new ToastBanners(ToastBanners.WindowsRoot, System.IO.Path.Combine(RodaPaths.DataFolder, "toast-banners.json"));
        private UserNotificationListener _listener;
        private ToastMirror _mirror;
        private bool _busy, _bannersHidden;
        // What was read of each notification Windows lists. Every field is a call to another process, a dozen for each, and the
        // mirror takes a notification as it was when it came: read again and again they kept an idle Roda busy (2698A).
        private readonly Dictionary<uint, ToastInfo> _read = new Dictionary<uint, ToastInfo>();
        // The list itself is some 300 thread switches for ten notifications, so it is asked for when Windows has written to its store.
        // The listener's own event throws "Element not found" in a program without a package.
        private static readonly string StoreFile = System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), @"Microsoft\Windows\Notifications\wpndatabase.db-wal");
        private DateTime _writtenThen, _readAt;
        private List<ToastInfo> _listed;
        // Already logged: one that cannot be read is tried again each time, and the same fault would fill the log
        private readonly HashSet<uint> _unreadable = new HashSet<uint>();
        private string _pollFault;

        public WindowsToastAlerts(AlertCenter center, IActionCentreOptions options)
        {
            _center = center;
            _options = options;
            _bannersHidden = _banners.AnyChanged;   // banners a crashed run left off are put back when the option is off (card 3428)
        }

        public async void Start()
        {
            ToastHistoryFile.Load(_historyFile, _center);
            _center.Ended += (a, r) => { if (a.Key != null && a.Key.StartsWith(ToastMirror.KeyPrefix, StringComparison.Ordinal)) ToastHistoryFile.Save(_historyFile, _center); };

            UserNotificationListenerAccessStatus access;
            try
            {
                _listener = UserNotificationListener.Current;   // throws CLASS_E_CLASSNOTAVAILABLE where Windows' notification classes are missing (LiberNT)
                access = await _listener.RequestAccessAsync();
            }
            catch (System.Runtime.InteropServices.COMException ex)
            {
                Status = "Not available";
                ShellLogger.Warning("Windows' notification listener is not available: " + ex.GetType().Name);
                return;
            }
            Status = access == UserNotificationListenerAccessStatus.Allowed ? "Allowed" : "Not allowed";
            if (access != UserNotificationListenerAccessStatus.Allowed)
            {
                TellRefused();
                return;
            }

            _mirror = new ToastMirror(_center, () => _options.ToastLeaveOut, () => _options.ToastUrgentApps, RemoveFromWindows, OpenApp);
            _timer.Tick += async (s, e) => await Poll();
            _timer.Start();
        }

        public void Stop()
        {
            _timer.Stop();
            _mirror?.Stop();
            if (_bannersHidden) _banners.RestoreAll();   // without Roda's panel the user would see no message at all
        }

        // 3277B: once, the first time; the Settings page says it every time
        private void TellRefused()
        {
            if (_options.ToastRefusedTold) return;
            _options.ToastRefusedTold = true;
            _center.Post(new Alert
            {
                Key = AlertKey,
                Source = "Roda",
                Title = "Windows notifications are not shown here",
                Message = "Windows has not allowed Roda to read its notifications. Allow it in Windows' privacy settings and restart Roda.",
                Colour = AlertColour.Yellow,
                ActionText = "Open Windows' settings",
                Act = () => Process.Start(new ProcessStartInfo("ms-settings:privacy-notifications") { UseShellExecute = true }),
            });
        }

        private async Task Poll()
        {
            if (_busy) return;
            _busy = true;
            try
            {
                if (_options.MirrorWindowsToasts)
                {
                    DateTime now = DateTime.UtcNow, written = System.IO.File.GetLastWriteTimeUtc(StoreFile);
                    if (ToastMirror.MustRead(written, _writtenThen, _readAt, now))
                    {
                        IReadOnlyList<UserNotification> list = await _listener.GetNotificationsAsync(NotificationKinds.Toast);
                        _listed = ToastMirror.ReadNew(_read, list, n => n.Id, ReadOrNull);
                        (_writtenThen, _readAt) = (written, now);
                    }
                    _mirror.Sync(_listed);
                    if (_options.ToastHideBanners)
                    {
                        foreach (string appId in _listed.Select(t => t.AppId).Where(id => id != null).Distinct()) _banners.Hide(appId);
                        _bannersHidden = true;
                    }
                }
                if (!_options.ToastHideBanners && _bannersHidden)
                {
                    _banners.RestoreAll();
                    _bannersHidden = false;
                }
                _pollFault = null;
            }
            catch (Exception ex)   // the timer's async handler: anything thrown here would reach the crash handler (card 3450); the type only, a toast's text is private
            {
                string fault = ex.GetType().Name;
                if (fault != _pollFault) ShellLogger.Warning("Reading Windows' notifications failed: " + fault);
                _pollFault = fault;
            }
            finally { _busy = false; }
        }

        private ToastInfo ReadOrNull(UserNotification n)
        {
            try { return Read(n); }
            catch (Exception ex)   // any type: Windows' error codes arrive as different .NET exceptions, and one notification must not stop the others
            {
                if (_unreadable.Add(n.Id)) ShellLogger.Warning("A Windows notification could not be read: " + ex.GetType().Name);
                return null;
            }
        }

        private static ToastInfo Read(UserNotification n)
        {
            Windows.ApplicationModel.AppInfo app = null;
            try { app = n.AppInfo; }
            catch (NotImplementedException) { }   // the sender's id is not one Windows has an app for (PowerToys, 23 Dec 2026); the text can still be read

            List<string> texts = n.Notification.Visual.Bindings.FirstOrDefault()?.GetTextElements().Select(t => t.Text).ToList() ?? new List<string>();
            return new ToastInfo
            {
                Id = n.Id,
                AppId = app?.AppUserModelId,
                App = app?.DisplayInfo.DisplayName ?? ToastInfo.UnknownApp,
                Title = texts.FirstOrDefault() ?? "",
                Body = string.Join("\n", texts.Skip(1)),
                Time = n.CreationTime.LocalDateTime,
            };
        }

        private void RemoveFromWindows(uint id) => _listener.RemoveNotification(id);

        // 3276B: starts the app; it cannot take you to the exact message
        private static void OpenApp(string appId)
        {
            try { Process.Start(new ProcessStartInfo("shell:AppsFolder\\" + appId) { UseShellExecute = true }); }
            catch (Win32Exception ex) { ShellLogger.Warning("A mirrored notification's app could not be opened: " + ex.Message); }
        }
#endif
    }
}
