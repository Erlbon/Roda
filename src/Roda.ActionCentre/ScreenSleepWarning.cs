// Roda addition (24 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    /// <summary>When the warning before the screens sleep is due.</summary>
    internal static class ScreenSleepLogic
    {
        public const int WarnSeconds = 15;

        /// <summary>The seconds left before Windows turns the screens off, while that is <see cref="WarnSeconds"/> or
        /// less. Null when it is further off, when the screens are off already, and when the plan's time is never (0)
        /// or so short that the warning would be up all the time.</summary>
        public static double? Remaining(uint timeoutSeconds, double idleSeconds)
        {
            if (timeoutSeconds <= WarnSeconds) return null;
            double left = timeoutSeconds - idleSeconds;
            return left > 0 && left <= WarnSeconds ? left : (double?)null;
        }
    }

    /// <summary>Fifteen seconds before Windows turns the screens off, every screen gets a veil that counts down; any
    /// input takes it away (the owner, 18 Dec 2026). It stays away where the screens are not about to sleep or the warning
    /// would be in the way: a full-screen program or a presentation, a program holding the screens awake (a film, a
    /// call, Roda's own Keep awake), and a remote session, which has no screens of its own to turn off.</summary>
    internal sealed class ScreenSleepWarning
    {
        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO { public uint Size; public uint Time; }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        [DllImport("powrprof.dll")]
        private static extern uint CallNtPowerInformation(int level, IntPtr input, uint inputSize, out uint output, uint outputSize);

        private readonly List<VeilWindow> _veils = new List<VeilWindow>();
        // four times a second, so input takes the veil away at once; it runs only while the warning is on the screens
        private readonly DispatcherTimer _fast = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        private bool _quiet;
        // Windows counts the time to screen-off afresh when the last program holding the screens awake lets go
        // (seen in the test VM, 24 Dec 2026), so the warning counts from then too
        private long _lastHeld;

        public ScreenSleepWarning() => _fast.Tick += (s, e) => Update();

        /// <summary>Once a second, from the host. <paramref name="quiet"/>: a full-screen program or a presentation is on.</summary>
        public void Tick(bool quiet)
        {
            _quiet = quiet;
            if (!_fast.IsEnabled) Update();
        }

        public void Hide()
        {
            _fast.Stop();
            foreach (VeilWindow veil in _veils) veil.Close();
            _veils.Clear();
        }

        private void Update()
        {
            bool held = HeldAwake();
            if (held) _lastHeld = Environment.TickCount64;
            double? left = _quiet || System.Windows.Forms.SystemInformation.TerminalServerSession || held
                ? null
                : ScreenSleepLogic.Remaining(PowerSettings.ScreenOffSeconds() ?? 0,
                    Math.Min(IdleSeconds(), (Environment.TickCount64 - _lastHeld) / 1000.0));
            if (left == null)
            {
                Hide();
                return;
            }
            if (_veils.Count == 0)
            {
                string line = AutoTranslate.Text("Screens are going to sleep in");
                string hint = AutoTranslate.Text("Move the mouse to keep them on");
                foreach (System.Windows.Forms.Screen screen in System.Windows.Forms.Screen.AllScreens)
                    _veils.Add(new VeilWindow(screen.Bounds, line, VeilWindow.Hint(hint), takesKeys: false));
                _fast.Start();
            }
            foreach (VeilWindow veil in _veils) veil.Say(left.Value, ScreenSleepLogic.WarnSeconds);
        }

        private static double IdleSeconds()
        {
            var info = new LASTINPUTINFO { Size = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.Time) / 1000.0 : 0;
        }

        /// <summary>A program has asked Windows to keep the screens on, so the plan's timer does not run.</summary>
        private static bool HeldAwake()
        {
            const int SystemExecutionState = 16;
            const uint ES_DISPLAY_REQUIRED = 0x2;
            return CallNtPowerInformation(SystemExecutionState, IntPtr.Zero, 0, out uint state, sizeof(uint)) == 0 && (state & ES_DISPLAY_REQUIRED) != 0;
        }
    }
}
