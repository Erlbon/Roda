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
        }

        /// <summary>The work area of the screen a shown window is on, in the window's own units.</summary>
        public static Rect WorkArea(this Window window)
        {
            System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromHandle(new WindowInteropHelper(window).Handle).WorkingArea;
            Matrix toDip = PresentationSource.FromVisual(window).CompositionTarget.TransformFromDevice;
            return new Rect(toDip.Transform(new Point(work.Left, work.Top)), toDip.Transform(new Point(work.Right, work.Bottom)));
        }

        private static void Fit(Window window)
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
