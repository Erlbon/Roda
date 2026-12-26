// Roda addition (25 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using ManagedShell.AppBar;
using ManagedShell.Common.Helpers;
using ManagedShell.Interop;

namespace Roda.Common
{
    /// <summary>What the bars at the screens' edges ask about their screen.</summary>
    public static class AppBars
    {
        /// <summary>The screen has the place and the scale the bar was made for: the bar can stay as it is. Each bar that is
        /// taken away and made again gives its space back and takes it again, and when that happens twice while a screen is
        /// unplugged, Windows no longer puts that screen's windows back on it (test VM, 25 Dec 2026).</summary>
        public static bool StandsOn(this AppBarWindow bar, AppBarScreen screen) =>
            bar.Screen.DeviceName == screen.DeviceName && bar.Screen.Bounds == screen.Bounds && bar.DpiScale == ScaleOf(screen);

        private static readonly int TaskbarCreated = NativeMethods.RegisterWindowMessage("TaskbarCreated");

        /// <summary>For a bar's WndProc. An Explorer that was ended and came back knows none of the bars, and maximised windows
        /// go under those that do not register again.</summary>
        public static void RegisterWithNewExplorer(this AppBarWindow bar, AppBarManager manager, int msg)
        {
            if (msg != TaskbarCreated || EnvironmentHelper.IsAppRunningAsShell) return;
            bar.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!manager.AppBars.Contains(bar)) return;   // closed meanwhile
                manager.RegisterBar(bar);   // takes a known bar away
                manager.RegisterBar(bar);
            }));
        }

        private static bool _raising;

        /// <summary>For a bar's OnFullScreenLeave. When a full-screen window goes, ManagedShell puts each bar on top again and
        /// with that shows it and gives it the keyboard (its ShowWindowTopMost). A bar Roda has hidden, for a game in front,
        /// stays hidden, and the keyboard stays with the program in use. The message alone does not tell this call from an
        /// ordinary show: Windows does not pass HWND_TOPMOST on.</summary>
        public static void RaiseQuietly(Action raise)
        {
            _raising = true;
            try { raise(); }
            finally { _raising = false; }
        }

        /// <summary>For the same bar's WndProc: RaiseQuietly's other half.</summary>
        public static void ComeBackQuietly(IntPtr hwnd, int msg, IntPtr lParam)
        {
            if (!_raising || msg != (int)NativeMethods.WM.WINDOWPOSCHANGING) return;
            var pos = NativeMethods.WINDOWPOS.FromMessage(lParam);
            if ((pos.flags & NativeMethods.SetWindowPosFlags.SWP_SHOWWINDOW) == 0) return;
            pos.flags |= NativeMethods.SetWindowPosFlags.SWP_NOACTIVATE;
            if (!IsWindowVisible(hwnd)) pos.flags &= ~NativeMethods.SetWindowPosFlags.SWP_SHOWWINDOW;
            pos.UpdateMessage(lParam);
        }

        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);

        /// <summary>The screen's scale now; null when it is gone.</summary>
        public static double? ScaleOf(AppBarScreen screen) => GetDpiForMonitor(screen.HMonitor, 0, out uint dpi, out _) == 0 ? dpi / 96d : null;

        /// <summary>No other screen lies beyond this top or bottom edge, so the pointer cannot run past it.</summary>
        public static bool PointerStopsAt(AppBarEdge edge, Rectangle screen, IEnumerable<Rectangle> all) =>
            !all.Any(other => other.Left < screen.Right && screen.Left < other.Right
                && (edge == AppBarEdge.Top ? other.Top < screen.Top && other.Bottom >= screen.Top : other.Bottom > screen.Bottom && other.Top <= screen.Bottom));

        /// <summary>933: the window lies in the bar's place by more than a hair. A window that only touches the bar's edge, or is
        /// a pixel or two into it from the border Windows rounds, does not make the bar go in and out.</summary>
        public static bool Reaches(Rectangle bar, Rectangle window)
        {
            Rectangle common = Rectangle.Intersect(bar, window);
            return common.Width > 2 && common.Height > 2;
        }

        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr monitor, int type, out uint x, out uint y);
    }
}
