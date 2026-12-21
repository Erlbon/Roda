// Roda addition (20 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace Roda.Common
{
    /// <summary>WPF centres a window on the work area even when the window is the larger of the two, so it hangs off both
    /// sides (Roda settings left the screen beside the pinned status panel on a 1024 wide screen).</summary>
    public static class WorkAreaFit
    {
        /// <summary>The window's rectangle made no larger than the area, and moved inside it.</summary>
        public static Rect Inside(Rect window, Rect area)
        {
            double width = Math.Min(window.Width, area.Width), height = Math.Min(window.Height, area.Height);
            return new Rect(Math.Max(area.Left, Math.Min(window.X, area.Right - width)),
                            Math.Max(area.Top, Math.Min(window.Y, area.Bottom - height)), width, height);
        }

        /// <summary>Call in the constructor: the window opens wholly inside its screen's work area, smaller than its own
        /// minimum where the area is.</summary>
        public static void KeepInWorkArea(this Window window)
        {
            window.Loaded += (s, e) => Fit(window);
            window.ContentRendered += (s, e) => Fit(window);   // a window that sizes to its content is centred again once drawn
            window.SourceInitialized += (s, e) => HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)?.AddHook(OnMoving);
        }

        /// <summary>Pinned panels and bars take their strip out of the work area; a window being dragged is pushed back out
        /// of any such strip it reaches into (Erlend, 21 Dec 2026: "you should not be able to drag it under the rail when
        /// the rail is pinned"). A side the work area leaves free is not limited, so a window can still be dragged on to
        /// the next screen or half off the screen's open edge.</summary>
        public static Rect PushOutOfReserved(Rect window, Rect bounds, Rect work)
        {
            double x = window.X, y = window.Y;
            if (work.Right < bounds.Right && x + window.Width > work.Right && x < work.Right) x = Math.Max(work.Left, work.Right - window.Width);
            if (work.Left > bounds.Left && x < work.Left && x + window.Width > work.Left) x = work.Left;
            if (work.Bottom < bounds.Bottom && y + window.Height > work.Bottom && y < work.Bottom) y = Math.Max(work.Top, work.Bottom - window.Height);
            if (work.Top > bounds.Top && y < work.Top && y + window.Height > work.Top) y = work.Top;
            return new Rect(x, y, window.Width, window.Height);
        }

        private const int WM_MOVING = 0x0216;

        private static IntPtr OnMoving(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg != WM_MOVING) return IntPtr.Zero;
            RECT r = System.Runtime.InteropServices.Marshal.PtrToStructure<RECT>(lParam);
            System.Windows.Forms.Screen screen = System.Windows.Forms.Screen.FromRectangle(System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom));
            var now = new Rect(r.Left, r.Top, r.Right - r.Left, r.Bottom - r.Top);
            Rect pushed = PushOutOfReserved(now, ToRect(screen.Bounds), ToRect(screen.WorkingArea));
            if (pushed == now) return IntPtr.Zero;
            r = new RECT { Left = (int)pushed.Left, Top = (int)pushed.Top, Right = (int)pushed.Right, Bottom = (int)pushed.Bottom };
            System.Runtime.InteropServices.Marshal.StructureToPtr(r, lParam, false);
            handled = true;
            return (IntPtr)1;
        }

        private static Rect ToRect(System.Drawing.Rectangle r) => new Rect(r.Left, r.Top, r.Width, r.Height);

        private static void Fit(Window window)
        {
            if (window.WindowState != WindowState.Normal) return;
            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (!GetWindowRect(handle, out RECT at)) return;
            System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromHandle(handle).WorkingArea;
            Matrix toDip = PresentationSource.FromVisual(window).CompositionTarget.TransformFromDevice;
            var area = new Rect(toDip.Transform(new Point(work.Left, work.Top)), toDip.Transform(new Point(work.Right, work.Bottom)));
            var now = new Rect(toDip.Transform(new Point(at.Left, at.Top)), toDip.Transform(new Point(at.Right, at.Bottom)));
            Rect fit = Inside(now, area);
            if (fit.Width < now.Width)
            {
                window.MinWidth = Math.Min(window.MinWidth, fit.Width);
                window.SizeToContent &= ~SizeToContent.Width;
                window.Width = fit.Width;
            }
            if (fit.Height < now.Height)
            {
                window.MinHeight = Math.Min(window.MinHeight, fit.Height);
                window.SizeToContent &= ~SizeToContent.Height;
                window.Height = fit.Height;
            }
            window.Left = fit.X;
            window.Top = fit.Y;
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
    }
}
