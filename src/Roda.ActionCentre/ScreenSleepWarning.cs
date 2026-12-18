// Roda addition (18 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Fifteen seconds before Windows turns the screens off for lack of input, every screen is dimmed and a Roda card says how long
// is left (look B of the mockup, Erlend, 18 Dec 2026). Any input takes it away. Windows still turns the screens off by its own
// clock: this only tells the person first.

using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    public static class ScreenSleepLogic
    {
        public const int WarnSeconds = 15;

        /// <summary>The seconds left before the screens go off, while it is time to warn; otherwise null. A timeout of
        /// zero (never) or too short to warn in gives no warning.</summary>
        public static double? Remaining(uint timeoutSeconds, double idleSeconds)
        {
            if (timeoutSeconds <= WarnSeconds) return null;
            double left = timeoutSeconds - idleSeconds;
            return left > 0 && left <= WarnSeconds ? left : (double?)null;
        }
    }

    internal sealed class ScreenSleepWarning
    {
        private readonly DispatcherTimer _fast = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        private readonly System.Collections.Generic.List<VeilWindow> _windows = new System.Collections.Generic.List<VeilWindow>();

        public ScreenSleepWarning()
        {
            _fast.Tick += (s, e) => Update(suppress: false);
        }

        /// <summary>Once a second (the host's slow timer). Nothing is shown while a full-screen program or a presentation has
        /// the screens: Windows keeps them on then.</summary>
        public void Tick(bool suppress)
        {
            if (!_fast.IsEnabled) Update(suppress);
        }

        public void Hide()
        {
            _fast.Stop();
            foreach (VeilWindow w in _windows) w.Close();
            _windows.Clear();
        }

        private void Update(bool suppress)
        {
            double idle = IdleSeconds();
            double? left = suppress || idle < ScreenSleepLogic.WarnSeconds ? null : ScreenSleepLogic.Remaining(DisplayTimeoutSeconds(), idle);
            if (left == null) { Hide(); return; }
            if (_windows.Count == 0)
            {
                foreach (System.Windows.Forms.Screen screen in System.Windows.Forms.Screen.AllScreens)
                    _windows.Add(new VeilWindow(screen.Bounds, AutoTranslate.Text("Screens are going to sleep in"), VeilWindow.Hint(AutoTranslate.Text("Move the mouse to keep them on"))));
                _fast.Start();
            }
            foreach (VeilWindow w in _windows) w.Say((int)Math.Ceiling(left.Value), left.Value / ScreenSleepLogic.WarnSeconds);
        }

        // ---- what Windows says ----

        [StructLayout(LayoutKind.Sequential)]
        private struct LASTINPUTINFO { public uint cbSize; public uint dwTime; }

        [DllImport("user32.dll")]
        private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);

        private static double IdleSeconds()
        {
            var info = new LASTINPUTINFO { cbSize = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            return GetLastInputInfo(ref info) ? unchecked((uint)Environment.TickCount - info.dwTime) / 1000.0 : 0;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct SYSTEM_POWER_STATUS { public byte ACLineStatus, BatteryFlag, BatteryLifePercent, SystemStatusFlag; public uint BatteryLifeTime, BatteryFullLifeTime; }

        [DllImport("kernel32.dll")]
        private static extern bool GetSystemPowerStatus(out SYSTEM_POWER_STATUS status);

        [DllImport("powrprof.dll")]
        private static extern uint PowerGetActiveScheme(IntPtr userRootPowerKey, out IntPtr scheme);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadACValueIndex(IntPtr root, IntPtr scheme, ref Guid subgroup, ref Guid setting, out uint value);

        [DllImport("powrprof.dll")]
        private static extern uint PowerReadDCValueIndex(IntPtr root, IntPtr scheme, ref Guid subgroup, ref Guid setting, out uint value);

        [DllImport("kernel32.dll")]
        private static extern IntPtr LocalFree(IntPtr memory);

        private static readonly Guid VideoSubgroup = new Guid("7516b95f-f776-4464-8c53-06167f40cc99");
        private static readonly Guid VideoPowerdownTimeout = new Guid("3c0bc021-c8a8-4e07-a973-6b14cbcb2b7e");

        /// <summary>The active power plan's "turn off the display after", in seconds, for mains or battery as now; 0 is never.</summary>
        private static uint DisplayTimeoutSeconds()
        {
            if (PowerGetActiveScheme(IntPtr.Zero, out IntPtr scheme) != 0) return 0;
            try
            {
                Guid subgroup = VideoSubgroup, setting = VideoPowerdownTimeout;
                bool onMains = !GetSystemPowerStatus(out SYSTEM_POWER_STATUS power) || power.ACLineStatus != 0;
                uint seconds;
                uint result = onMains
                    ? PowerReadACValueIndex(IntPtr.Zero, scheme, ref subgroup, ref setting, out seconds)
                    : PowerReadDCValueIndex(IntPtr.Zero, scheme, ref subgroup, ref setting, out seconds);
                return result == 0 ? seconds : 0;
            }
            finally
            {
                LocalFree(scheme);
            }
        }
    }
}
