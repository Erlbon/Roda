// Roda addition (25 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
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

        private static bool _traySays;

        /// <summary>Starts Roda's tray, which sends every program the message a new Explorer sends, so that they give it their icons.
        /// Windows hands it to Roda's own windows before the start returns, and they are not to take it for a new Explorer: each start
        /// made all bars twice (28 Dec 2026).</summary>
        public static void StartTray(Action start)
        {
            _traySays = true;
            try { start(); }
            finally { _traySays = false; }
        }

        /// <summary>The message says that Explorer is new; not when it is Roda's own.</summary>
        public static bool IsNewExplorer(int msg) => msg == TaskbarCreated && !_traySays;

        /// <summary>For a bar's WndProc. An Explorer that was ended and came back knows none of the bars, and maximised windows
        /// go under those that do not register again.</summary>
        public static void RegisterWithNewExplorer(this AppBarWindow bar, AppBarManager manager, int msg)
        {
            if (!IsNewExplorer(msg) || EnvironmentHelper.IsAppRunningAsShell) return;
            bar.Dispatcher.BeginInvoke(new Action(() =>
            {
                if (!manager.AppBars.Contains(bar)) return;   // closed meanwhile
                manager.RegisterBar(bar);   // takes a known bar away
                manager.RegisterBar(bar);
            }));
        }

        private static bool _raising;

        /// <summary>For a bar's OnFullScreenLeave, in place of ManagedShell's own, which shows each bar and gives it the keyboard as
        /// it puts it on top again. A bar Roda has hidden, for a game in front, stays hidden, and the keyboard stays with the program
        /// in use. Windows heeds "do not activate" only in the call itself, not when it is added in WM_WINDOWPOSCHANGING.</summary>
        public static void RaiseQuietly(Window bar, IntPtr handle)
        {
            _raising = true;
            try
            {
                bar.Topmost = true;
                SetWindowPos(handle, HWND_TOPMOST, 0, 0, 0, 0,
                    (int)(NativeMethods.SetWindowPosFlags.SWP_NOSIZE | NativeMethods.SetWindowPosFlags.SWP_NOMOVE | NativeMethods.SetWindowPosFlags.SWP_NOACTIVATE));
            }
            finally { _raising = false; }
        }

        /// <summary>For the same bar's WndProc. Windows does not always let a window go topmost; ManagedShell insists in the same way.</summary>
        public static void InsistOnTopmost(int msg, IntPtr lParam)
        {
            if (!_raising || msg != (int)NativeMethods.WM.WINDOWPOSCHANGING) return;
            var pos = NativeMethods.WINDOWPOS.FromMessage(lParam);
            if ((pos.flags & NativeMethods.SetWindowPosFlags.SWP_NOZORDER) != 0) return;
            pos.hwndInsertAfter = HWND_TOPMOST;
            pos.UpdateMessage(lParam);
        }

        /// <summary>For a bar's ContentRendered. One made where the one just closed stood can show nothing, or only a part of itself, for
        /// good (the VM: a room's bar in 1 change of the screens in 10); a Win32 redraw makes Windows take the whole window again.</summary>
        public static void RepaintLater(Window bar)
        {
            foreach (int ms in new[] { 300, 1500, 4000 })
            {
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(ms) };
                t.Tick += (s, e) =>
                {
                    t.Stop();
                    if (bar.IsVisible) RedrawWindow(new WindowInteropHelper(bar).Handle, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW | RDW_FRAME);
                };
                t.Start();
            }
        }

        private const uint RDW_INVALIDATE = 0x1, RDW_ERASE = 0x4, RDW_ALLCHILDREN = 0x80, RDW_UPDATENOW = 0x100, RDW_FRAME = 0x400;
        [DllImport("user32.dll")] private static extern bool RedrawWindow(IntPtr window, IntPtr rect, IntPtr region, uint flags);

        /// <summary>For a bar's OnFullScreenEnter (4412A): the bar slides out over its edge, all bars in the same beat, and then goes under
        /// the program.</summary>
        /// <param name="concede">ManagedShell's own OnFullScreenEnter.</param>
        public static void StepAside(this AppBarWindow bar, FullScreenHelper programs, FullScreenApp program, bool blurred, Action concede)
        {
            // ManagedShell's own rule: a bar that keeps no space free stays for a program that Windows calls full screen and that does not fill the screen
            var (at, screen) = (program.rect, program.screen.Bounds);
            if (bar.AppBarMode != AppBarMode.Normal && program.fromTasksService
                && (at.Left != screen.Left || at.Top != screen.Top || at.Right != screen.Right || at.Bottom != screen.Bottom)) return;

            Slide(bar, bar.AppBarEdge, goes: true, blurred, then: () =>
            {
                if (On(bar, programs) != null) concede();
                else Slide(bar, bar.AppBarEdge, goes: false, blurred);   // over again before the bar was out
            });
        }

        /// <summary>For the OnSourceInitialized of a bar that is made again when the screens change: ManagedShell tells a bar only of
        /// programs that go full screen later, so it stood over the game that was there.</summary>
        /// <param name="enter">The bar's OnFullScreenEnter.</param>
        public static void StartAside(this AppBarWindow bar, FullScreenHelper programs, Action<FullScreenApp> enter)
        {
            if (On(bar, programs) is { } program) enter(program);
        }

        private static FullScreenApp On(AppBarWindow bar, FullScreenHelper programs) =>
            programs.FullScreenApps.FirstOrDefault(p => p.screen.DeviceName == bar.Screen.DeviceName || p.screen.IsVirtualScreen);

        /// <summary>For the same bar's OnFullScreenLeave.</summary>
        public static void ComeBack(this AppBarWindow bar, IntPtr handle, bool blurred)
        {
            RaiseQuietly(bar, handle);
            Slide(bar, bar.AppBarEdge, goes: false, blurred);
        }

        /// <summary>What a window at the screen's edge shows slides out over that edge, or in again. The window itself stays where it is:
        /// another screen may begin past the edge. With Windows' animations off it is there or gone at once.</summary>
        /// <param name="blurred">Windows blurs what is behind the window; it would go on doing so where the content has gone.</param>
        /// <param name="distance">How far; the window's own size when not said.</param>
        public static void Slide(Window window, AppBarEdge over, bool goes, bool blurred = false, Action then = null, double? distance = null)
        {
            var content = VisualTreeHelper.GetChildrenCount(window) > 0 ? (UIElement)VisualTreeHelper.GetChild(window, 0) : null;
            var move = content?.RenderTransform as TranslateTransform;
#if RODAPE
            bool animate = false;
#else
            bool animate = content != null && window.IsVisible && SystemParameters.ClientAreaAnimation;
#endif
            if (goes ? !animate : move == null)   // gone at once; or it never went
            {
                then?.Invoke();
                return;
            }

            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (move == null)
            {
                content.RenderTransform = move = new TranslateTransform();
                if (!window.AllowsTransparency) move.Changed += (s, e) => ClipTo(window, handle, move);
            }
            if (blurred) WindowHelper.SetWindowBlur(handle, false);

            bool sideways = over == AppBarEdge.Left || over == AppBarEdge.Right;
            DependencyProperty along = sideways ? TranslateTransform.XProperty : TranslateTransform.YProperty;
            double to = !goes ? 0 : (distance ?? (sideways ? window.ActualWidth : window.ActualHeight)) * (over == AppBarEdge.Left || over == AppBarEdge.Top ? -1 : 1);
            void End()
            {
                if (Math.Abs((double)move.GetValue(along) - to) > 0.5) return;   // it has been turned round since
                if (!goes)
                {
                    move.BeginAnimation(along, null);
                    if (blurred) WindowHelper.SetWindowBlur(handle, true);
                }
                then?.Invoke();
            }
            var slide = new DoubleAnimation(to, TimeSpan.FromMilliseconds(animate ? SlideMs : 0)) { EasingFunction = new CubicEase() };
            slide.Completed += (s, e) => End();
            move.BeginAnimation(along, slide);
        }

        private const int SlideMs = 200;

        // where the content of a window that is not see-through has gone, the window would be black
        private static void ClipTo(Window window, IntPtr handle, TranslateTransform move)
        {
            if (move.X == 0 && move.Y == 0) { SetWindowRgn(handle, IntPtr.Zero, true); return; }
            DpiScale scale = VisualTreeHelper.GetDpi(window);
            int x = (int)Math.Round(move.X * scale.DpiScaleX), y = (int)Math.Round(move.Y * scale.DpiScaleY);
            int width = (int)Math.Round(window.ActualWidth * scale.DpiScaleX), height = (int)Math.Round(window.ActualHeight * scale.DpiScaleY);
            SetWindowRgn(handle, CreateRectRgn(x, y, x + width, y + height), true);   // Windows owns the region from here
        }

        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr window, IntPtr region, bool redraw);
        [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int width, int height, int flags);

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
