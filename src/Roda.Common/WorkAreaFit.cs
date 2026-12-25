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

        /// <summary>Where a window of this size stands beside another, level with its top: at the right, else at the left;
        /// null when the area has room on neither side.</summary>
        public static Point? Beside(Rect window, Size size, Rect area, double gap)
        {
            double y = Math.Max(area.Top, Math.Min(window.Top, area.Bottom - size.Height));
            if (window.Right + gap + size.Width <= area.Right) return new Point(window.Right + gap, y);
            if (window.Left - gap - size.Width >= area.Left) return new Point(window.Left - gap - size.Width, y);
            return null;
        }

        /// <summary>Call in the constructor: the window opens wholly inside its screen's work area, smaller than its own
        /// minimum where the area is.</summary>
        public static void KeepInWorkArea(this Window window)
        {
            window.Loaded += (s, e) => Fit(window);
            window.ContentRendered += (s, e) => Fit(window);   // a window that sizes to its content is centred again once drawn
            window.SourceInitialized += (s, e) => HwndSource.FromHwnd(new WindowInteropHelper(window).Handle)?.AddHook(
                (IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled) => KeepOutOfReserved(window, hwnd, msg, lParam));
        }

        /// <summary>The work area of the screen a shown window is on, in the window's own units.</summary>
        public static Rect WorkArea(this Window window)
        {
            System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle).WorkingArea;
            Matrix toDip = PresentationSource.FromVisual(window).CompositionTarget.TransformFromDevice;
            return new Rect(toDip.Transform(new Point(work.Left, work.Top)), toDip.Transform(new Point(work.Right, work.Bottom)));
        }

        /// <summary>Pinned panels and bars take their strip out of the work area; a window being dragged is pushed back out
        /// of any such strip it reaches into (the owner, 21 Dec 2026: "you should not be able to drag it under the rail when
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

        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002;

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

        // The position is corrected just before Windows applies it. (Changing the rectangle of WM_MOVING instead made
        // Windows' move loop resize the window: the settings card went from 600 to 639 wide when pushed.)
        private static IntPtr KeepOutOfReserved(Window window, IntPtr hwnd, int msg, IntPtr lParam)
        {
            if (msg != WM_WINDOWPOSCHANGING || window.WindowState != WindowState.Normal) return IntPtr.Zero;
            WINDOWPOS p = System.Runtime.InteropServices.Marshal.PtrToStructure<WINDOWPOS>(lParam);
            if ((p.flags & SWP_NOMOVE) != 0) return IntPtr.Zero;
            int width = p.cx, height = p.cy;
            if ((p.flags & SWP_NOSIZE) != 0)
            {
                if (!GetWindowRect(hwnd, out RECT cur)) return IntPtr.Zero;
                width = cur.Right - cur.Left;
                height = cur.Bottom - cur.Top;
            }
            System.Windows.Forms.Screen screen = System.Windows.Forms.Screen.FromRectangle(new System.Drawing.Rectangle(p.x, p.y, width, height));
            Rect pushed = PushOutOfReserved(new Rect(p.x, p.y, width, height), ToRect(screen.Bounds), ToRect(screen.WorkingArea));
            if ((int)pushed.X == p.x && (int)pushed.Y == p.y) return IntPtr.Zero;
            p.x = (int)pushed.X;
            p.y = (int)pushed.Y;
            System.Runtime.InteropServices.Marshal.StructureToPtr(p, lParam, false);
            return IntPtr.Zero;
        }

        private static Rect ToRect(System.Drawing.Rectangle r) => new Rect(r.Left, r.Top, r.Width, r.Height);

        /// <summary>Puts a shown window wholly inside its screen's work area.</summary>
        public static void Fit(Window window)
        {
            if (window.WindowState != WindowState.Normal) return;
            IntPtr handle = new WindowInteropHelper(window).Handle;
            if (!GetWindowRect(handle, out RECT at)) return;
            Matrix toDip = PresentationSource.FromVisual(window).CompositionTarget.TransformFromDevice;
            var area = window.WorkArea();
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
