// Roda addition (28 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows.Threading;
using Microsoft.Win32;

namespace Roda.Common
{
    /// <summary>One change of screens. Windows tells of a change in several messages, spread over a second or more, and when each part
    /// of Roda acts on each of them, the bars push each other about for as long. So all of them wait here until Windows is quiet and
    /// then act once, in the order they subscribed: the window manager (the bars, the desktop) first, as it is made first.</summary>
    public static class ScreenWait
    {
        private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(300), WhileAway = TimeSpan.FromSeconds(2);
        private const long LongestWait = 2000;

        private static DispatcherTimer _timer;
        private static long _since;
        private static EventHandler _settled;

        /// <summary>The device name of the main screen, read from Windows each time (Screen.PrimaryScreen can be an old one).</summary>
        internal static Func<string> MainScreen { get; set; } = () => System.Windows.Forms.Screen.FromPoint(System.Drawing.Point.Empty).DeviceName;

        /// <summary>The screens have changed and Windows is done. Raised on the thread of the first subscriber.</summary>
        public static event EventHandler Settled
        {
            add
            {
                if (_timer == null)
                {
                    _timer = new DispatcherTimer(DispatcherPriority.Normal);
                    _timer.Tick += OnTick;
                    SystemEvents.DisplaySettingsChanged += (s, e) => _timer.Dispatcher.BeginInvoke(new Action(Heard));
                }
                _settled += value;
            }
            remove => _settled -= value;
        }

        /// <summary>Raised at each message about the screens, before anything of Roda's has moved; on the thread of <see cref="Settled"/>.</summary>
        public static event Action Changing;

        /// <summary>All of <see cref="Settled"/> have acted and what they moved has been drawn.</summary>
        public static event Action Done;

        /// <summary>A message about the screens has come: on the subscribers' thread.</summary>
        public static void Heard()
        {
            if (_timer == null) return;
            if (!_timer.IsEnabled) _since = Environment.TickCount64;
            else if (Environment.TickCount64 - _since > LongestWait) return;   // the messages keep coming: not put off any longer
            _timer.Stop();
            _timer.Interval = Quiet;
            _timer.Start();
            Changing?.Invoke();
        }

        private static void OnTick(object sender, EventArgs e)
        {
            // While a session is disconnected Windows shows it a stand-in screen of this name. Nobody sees it, and the bars would be
            // moved to it and back again; they wait for a real one.
            if (MainScreen() == "WinDisc")
            {
                _timer.Interval = WhileAway;
                _since = Environment.TickCount64;
                return;
            }
            _timer.Stop();
            if (_settled == null) return;
            // each on its own: one that fails does not keep the change from the others
            foreach (Delegate one in _settled.GetInvocationList()) _timer.Dispatcher.BeginInvoke(one, null, EventArgs.Empty);
            _timer.Dispatcher.BeginInvoke(DispatcherPriority.ContextIdle, new Action(() =>
            {
                if (!_timer.IsEnabled) Done?.Invoke();   // else another change has begun
            }));
        }
    }
}
