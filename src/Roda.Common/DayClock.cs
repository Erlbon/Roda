using System;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Microsoft.Win32;

namespace Roda.Common
{
    /// <summary>
    /// Roda addition (7 Dec 2026, 2032): tells the wheel wallpaper and the theme when the share of the day changes. One
    /// clock for both (Shared), so the picture and the bars change together. It looks at the time every 30 seconds and
    /// at once when the PC wakes up or the clock is changed, so a sleep over a change point catches up. The tests give
    /// it a clock of their own (now) and call Check themselves.
    /// </summary>
    public sealed class DayClock : IDisposable
    {
        private static DayClock _shared;

        /// <summary>The clock Roda's services share; started on first use, on the thread that first asks (the UI thread).</summary>
        public static DayClock Shared
        {
            get
            {
                if (_shared == null)
                {
                    _shared = new DayClock(() => DateTime.Now);
                    _shared.Start();
                }
                return _shared;
            }
        }

        private readonly Func<DateTime> _now;
        private DispatcherTimer _timer;

        public DayClock(Func<DateTime> now)
        {
            _now = now ?? (() => DateTime.Now);
            Share = DayCycle.ShareAt(_now());
        }

        /// <summary>The share now (as of the last check).</summary>
        public DayShare Share { get; private set; }

        public DateTime Now => _now();

        /// <summary>Raised on the clock's thread when the share changes; the argument is the new share.</summary>
        public event EventHandler<DayShare> ShareChanged;

        /// <summary>Looks at the time; raises ShareChanged and returns true when the share is not the one seen last.</summary>
        public bool Check()
        {
            DayShare now = DayCycle.ShareAt(_now());
            if (now == Share) return false;
            DayShare was = Share;
            Share = now;
            ShellLogger.Info($"DayClock: {DayCycle.ShareName(was)} -> {DayCycle.ShareName(now)}");
            ShareChanged?.Invoke(this, now);
            return true;
        }

        private void Start()
        {
            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(30) };
            _timer.Tick += (s, e) => SafeCheck();
            _timer.Start();
            SystemEventsSubscribe.Posted(() => SystemEvents.PowerModeChanged += PowerModeChanged);
            SystemEventsSubscribe.Posted(() => SystemEvents.TimeChanged += TimeChanged);
        }

        private void SafeCheck()
        {
            try { Check(); }
            catch (Exception e) { ShellLogger.Error($"DayClock: {e.Message}"); }
        }

        private void PowerModeChanged(object sender, PowerModeChangedEventArgs e)
        {
            if (e.Mode == PowerModes.Resume) _timer?.Dispatcher.BeginInvoke(new Action(SafeCheck));
        }

        private void TimeChanged(object sender, EventArgs e) => _timer?.Dispatcher.BeginInvoke(new Action(SafeCheck));

        public void Dispose()
        {
            _timer?.Stop();
            SystemEvents.PowerModeChanged -= PowerModeChanged;
            SystemEvents.TimeChanged -= TimeChanged;
        }
    }
}
