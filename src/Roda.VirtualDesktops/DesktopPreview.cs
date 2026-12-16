// Roda addition (new file, 14 Dec 2026, 2871A). Licensed under the Apache License 2.0.
// A live picture of a desktop's screen, shown beside the desktop list while a row is pointed at: Windows' own live
// pictures (DWM thumbnails) of the windows seen on that desktop, each where it is on the screen. It never takes the
// focus, so the menu it stands beside stays open.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using Win32 = Roda.VirtualDesktops.Native.Win32;

namespace Roda.VirtualDesktops
{
    /// <summary>Where the picture and the windows in it go; all in screen pixels.</summary>
    public static class DesktopPreviewLayout
    {
        /// <summary>A picture of the screen, in its proportions, left of <paramref name="list"/> (the list's top left
        /// corner); null when there is no room for one worth looking at.</summary>
        public static Rect? Picture(Rect screen, Point list, double gap, double maxWidth, double minWidth)
        {
            double width = Math.Floor(Math.Min(maxWidth, list.X - screen.Left - 2 * gap));
            if (width < minWidth) return null;
            double height = Math.Round(width * screen.Height / screen.Width);
            return new Rect(list.X - gap - width, Math.Max(screen.Top, Math.Min(list.Y, screen.Bottom - height)), width, height);
        }

        /// <summary>The part of a window that is on the screen, in the window's own pixels, and where it goes in the
        /// picture; null when none of it is. <paramref name="seen"/> is the window's frame without its shadow.</summary>
        public static (Rect Source, Rect Dest)? Window(Rect screen, Rect window, Rect seen, double pictureWidth)
        {
            Rect on = Rect.Intersect(seen, screen);
            if (on.IsEmpty || on.Width < 1 || on.Height < 1) return null;
            double scale = pictureWidth / screen.Width;
            return (new Rect(on.X - window.X, on.Y - window.Y, on.Width, on.Height),
                new Rect((on.X - screen.X) * scale, (on.Y - screen.Y) * scale, on.Width * scale, on.Height * scale));
        }
    }

    public sealed class DesktopPreview : Window
    {
        // sizes in DIP: the picture's widest and narrowest, the frame round it, the space to the list, the cut corner
        private const double WidestPicture = 440, NarrowestPicture = 180, Inset = 7, Gap = 8, Cut = 6;

        private readonly List<IntPtr> _thumbs = new List<IntPtr>();
        private readonly Border _frame;
        private readonly Border[] _lines = { new Border { Height = 1 }, new Border { Height = 1, Margin = new Thickness(0, 2, 0, 0) } };

        public DesktopPreview()
        {
            Title = "Roda desktop picture";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            Topmost = true;
            var lines = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            foreach (Border line in _lines) lines.Children.Add(line);
            _frame = new Border { BorderThickness = new Thickness(1), Child = lines };
            Content = _frame;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr h = new WindowInteropHelper(this).Handle;
            SetWindowLongPtr(h, Win32.GWL_EXSTYLE, new IntPtr(Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE).ToInt64() | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE));
        }

        /// <summary>Shows the screen as the given windows (topmost first) make it, left of the list whose top left
        /// corner is <paramref name="list"/> (screen pixels).</summary>
        public void ShowBeside(Point list, IReadOnlyList<IntPtr> windows, Brush back, Brush edge)
        {
            var at = new POINT { X = (int)list.X, Y = (int)list.Y };
            IntPtr monitor = MonitorFromPoint(at, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
            if (!GetMonitorInfo(monitor, ref info)) return;
            Rect screen = info.Monitor.ToRect();
            _frame.Background = back;
            _frame.BorderBrush = edge;
            foreach (Border line in _lines) line.Background = edge;

            IntPtr h = new WindowInteropHelper(this).EnsureHandle();
            double dpi = GetDpiForWindow(h) / 96.0;
            int inset = (int)Math.Round(Inset * dpi);
            Rect? place = DesktopPreviewLayout.Picture(screen, list, Gap * dpi + inset, WidestPicture * dpi, NarrowestPicture * dpi);
            if (place == null) { HidePicture(); return; }
            Rect p = place.Value;
            int width = (int)p.Width + 2 * inset, height = (int)p.Height + 2 * inset;
            SetWindowPos(h, HWND_TOPMOST, (int)p.X - inset, (int)p.Y - inset, width, height, SWP_NOACTIVATE);
            SetWindowRgn(h, CutCorners(width, height, (int)Math.Round(Cut * dpi)), true);
            Show();

            Clear();
            // Windows draws the later one on top: the bottom window first, under them all Windows' own desktop
            foreach (IntPtr w in windows.Append(GetShellWindow()).Reverse())
            {
                if (!GetWindowRect(w, out RECT outer)) continue;
                if (DwmGetWindowAttribute(w, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT seen, Marshal.SizeOf<RECT>()) != 0) seen = outer;
                var part = DesktopPreviewLayout.Window(screen, outer.ToRect(), seen.ToRect(), p.Width);
                if (part == null) continue;
                IntPtr thumb = DwmThumbnail.Register(h, w);
                if (thumb == IntPtr.Zero) continue;
                _thumbs.Add(thumb);
                var (source, dest) = part.Value;
                // a window that does not scale with the screen has a picture of another size than its rectangle
                var size = DwmThumbnail.SourceSize(thumb);
                double kx = size.Width / outer.ToRect().Width, ky = size.Height / outer.ToRect().Height;
                source.Scale(kx, ky);
                dest.Offset(inset, inset);
                DwmThumbnail.Show(thumb, Pixels(dest), true, Pixels(source));
            }
        }

        public void HidePicture()
        {
            Clear();
            Hide();
        }

        protected override void OnClosed(EventArgs e)
        {
            Clear();
            base.OnClosed(e);
        }

        private void Clear()
        {
            foreach (IntPtr t in _thumbs) DwmThumbnail.Unregister(t);
            _thumbs.Clear();
        }

        private static System.Drawing.Rectangle Pixels(Rect r) => System.Drawing.Rectangle.FromLTRB(
            (int)Math.Round(r.Left), (int)Math.Round(r.Top), (int)Math.Round(r.Right), (int)Math.Round(r.Bottom));

        // Roda's boxes have cut corners (2722)
        private static IntPtr CutCorners(int w, int h, int cut)
        {
            POINT[] points =
            {
                new POINT { X = cut, Y = 0 }, new POINT { X = w - cut, Y = 0 }, new POINT { X = w, Y = cut }, new POINT { X = w, Y = h - cut },
                new POINT { X = w - cut, Y = h }, new POINT { X = cut, Y = h }, new POINT { X = 0, Y = h - cut }, new POINT { X = 0, Y = cut },
            };
            return CreatePolygonRgn(points, points.Length, 1);
        }

        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const uint SWP_NOACTIVATE = 0x10, MONITOR_DEFAULTTONEAREST = 2;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential)] private struct POINT { public int X, Y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
            public Rect ToRect() => new Rect(Left, Top, Math.Max(0, Right - Left), Math.Max(0, Bottom - Top));
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO { public int Size; public RECT Monitor, Work; public uint Flags; }

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int index, IntPtr value);
        [DllImport("user32.dll")] private static extern IntPtr MonitorFromPoint(POINT at, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr h, IntPtr region, bool redraw);
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("gdi32.dll")] private static extern IntPtr CreatePolygonRgn(POINT[] points, int count, int fillMode);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT value, int size);
    }
}
