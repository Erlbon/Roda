// Roda addition (new file, 14 Dec 2026, 2871A). Licensed under the Apache License 2.0.
// Live pictures made of Windows' own (DWM thumbnails): a desktop's screen beside the desktop list while a row is
// pointed at, each window where it is on the screen (2871A), and one window above its button on the window bar (3260A).
// It never takes the focus, so the menu it stands beside stays open.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common;
using Roda.Common.Localization;
using Win32 = Roda.VirtualDesktops.Native.Win32;

namespace Roda.VirtualDesktops
{
    /// <summary>Where the picture and the windows in it go; all in screen pixels.</summary>
    public static class DesktopPreviewLayout
    {
        /// <summary>A picture of the screen, in its proportions, left of <paramref name="list"/> (the list's top left
        /// corner); null when there is no room for one worth looking at.</summary>
        public static Rect? Picture(Rect screen, Point list, double gap, double maxWidth, double minWidth, double listRight = double.NaN, double screenRight = double.NaN)
        {
            double width = Math.Floor(Math.Min(maxWidth, list.X - screen.Left - 2 * gap));
            bool left = width >= minWidth;
            // 3924A: the list stands near the screen's left edge, so the picture goes on its right
            if (!left && !double.IsNaN(listRight) && !double.IsNaN(screenRight))
                width = Math.Floor(Math.Min(maxWidth, screenRight - listRight - 2 * gap));
            if (width < minWidth) return null;
            double height = Math.Round(width * screen.Height / screen.Width);
            double x = left ? list.X - gap - width : listRight + gap;
            return new Rect(x, Math.Max(screen.Top, Math.Min(list.Y, screen.Bottom - height)), width, height);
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

        /// <summary>A window of size <paramref name="source"/> in its proportions, as large as fits in
        /// <paramref name="most"/> and never larger than itself.</summary>
        public static Size Fit(Size source, Size most)
        {
            double scale = Math.Min(1, Math.Min(most.Width / source.Width, most.Height / source.Height));
            return new Size(Math.Round(source.Width * scale), Math.Round(source.Height * scale));
        }

        /// <summary>The top left corner of a box centred above <paramref name="button"/>, or below it, kept on the screen
        /// sideways.</summary>
        public static Point Above(Rect screen, Rect button, Size box, double gap, bool below = false)
        {
            double x = button.X + (button.Width - box.Width) / 2;
            return new Point(Math.Round(Math.Max(screen.Left, Math.Min(x, screen.Right - box.Width))),
                Math.Round(below ? button.Bottom + gap : button.Y - gap - box.Height));
        }
    }

    public sealed class DesktopPreview : Window
    {
        // sizes in DIP: the picture's widest and narrowest, the frame round it, the space to the list, the cut corner
        private const double WidestPicture = 440, NarrowestPicture = 180, Inset = 7, Gap = 8, Cut = 6;
        // one window's picture, at most this large; the box is never narrower, so its words have room
        private const double WindowPictureWidth = 300, WindowPictureHeight = 190;

        private readonly List<IntPtr> _thumbs = new List<IntPtr>();
        private readonly Border _frame;
        private readonly Border[] _lines = { new Border { Height = 1 }, new Border { Height = 1, Margin = new Thickness(0, 2, 0, 0) } };
        private readonly TextBlock _title = new TextBlock { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock _detail = new TextBlock { Opacity = 0.7, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly StackPanel _words;
        // 4265A: previous, play or pause, next, under the picture of a window whose program plays music or video
        private readonly StackPanel _player = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3) };
        private readonly Path _playIcon = PlayerIcon(PlayerIcons.Play);
        private readonly Button _previous, _play, _next;
        private MediaSession _media;

        /// <summary>One of the player's buttons was pressed.</summary>
        public event Action<string, MediaCommand> PlayerPressed;

        public bool ShowsPlayer => _media != null;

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
            _words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(Inset, 0, Inset, 5) };
            _previous = PlayerButton(PlayerIcon(PlayerIcons.Previous), () => MediaCommand.Previous);
            _play = PlayerButton(_playIcon, () => _media.Playing ? MediaCommand.Pause : MediaCommand.Play);
            _next = PlayerButton(PlayerIcon(PlayerIcons.Next), () => MediaCommand.Next);
            _previous.ToolTip = "Previous";
            _next.ToolTip = "Next";
            _words.Children.Add(_player);
            AutoTranslate.SetKeep(_title, true);
            _words.Children.Add(_title);
            _words.Children.Add(_detail);
            var content = new Grid();
            content.Children.Add(lines);
            content.Children.Add(_words);
            _frame = new Border { BorderThickness = new Thickness(1), Child = content };
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            Content = _frame;
        }

        private static Path PlayerIcon(string data)
        {
            var icon = new Path { Data = Geometry.Parse(data), StrokeThickness = IconLine.Width, Width = 16, Height = 16 };
            icon.SetResourceReference(Shape.StrokeProperty, "RodaIconInk");
            return icon;
        }

        private Button PlayerButton(Path icon, Func<MediaCommand> command)
        {
            var button = new Button { Content = icon, Width = 34, Height = 26, Margin = new Thickness(3, 0, 3, 0), Focusable = false };
            button.SetResourceReference(StyleProperty, "RodaIconButton");
            button.Click += (s, e) => PlayerPressed?.Invoke(_media.AppId, command());
            _player.Children.Add(button);
            return button;
        }

        /// <summary>The player's buttons as it is now; none when <paramref name="media"/> is null. The box keeps its size, so
        /// a player that came or went needs <see cref="ShowAbove"/>.</summary>
        public void ShowPlayer(MediaSession media)
        {
            _media = media;
            _player.Visibility = media == null ? Visibility.Collapsed : Visibility.Visible;
            if (media == null) return;
            _playIcon.Data = Geometry.Parse(media.Playing ? PlayerIcons.Pause : PlayerIcons.Play);
            _play.ToolTip = media.Playing ? "Pause" : "Play";
            _previous.IsEnabled = media.CanPrevious;
            _next.IsEnabled = media.CanNext;
            foreach (Button b in new[] { _previous, _next }) b.Opacity = b.IsEnabled ? 1 : 0.5;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            IntPtr h = new WindowInteropHelper(this).Handle;
            SetWindowLongPtr(h, Win32.GWL_EXSTYLE, new IntPtr(Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE).ToInt64() | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE));
        }

        /// <summary>Shows the screen as the given windows (topmost first) make it, left of the list whose top left
        /// corner is <paramref name="list"/> (screen pixels); right of it, from <paramref name="listRight"/>, when the left has no
        /// room (3924A). <paramref name="of"/>: the screen the windows are on, when
        /// it is not the one the list is on.</summary>
        public void ShowBeside(Point list, double listRight, IReadOnlyList<IntPtr> windows, Brush back, Brush edge, Rect? of = null)
        {
            if (ScreenAt(list) is not Rect listScreen) return;
            Rect screen = of ?? listScreen;
            Paint(back, edge);
            _words.Visibility = Visibility.Collapsed;

            IntPtr h = new WindowInteropHelper(this).EnsureHandle();
            double dpi = GetDpiForWindow(h) / 96.0;
            int inset = (int)Math.Round(Inset * dpi);
            // the picture has the shown screen's proportions, but stands where the list's screen is
            Rect? place = DesktopPreviewLayout.Picture(new Rect(listScreen.Location, screen.Size), list, Gap * dpi + inset, WidestPicture * dpi, NarrowestPicture * dpi, listRight, listScreen.Right);
            if (place == null) { HidePicture(); return; }
            Rect p = place.Value;
            Place(h, new Rect(p.X - inset, p.Y - inset, p.Width + 2 * inset, p.Height + 2 * inset), dpi);

            Clear();
            _thumbs.AddRange(DrawDesktop(h, new Rect(inset, inset, p.Width, p.Height), screen, windows));
        }

        /// <summary>Draws a screen as the given windows (topmost first) make it, at <paramref name="picture"/> in the window
        /// <paramref name="on"/> (pixels). Gives back the live pictures; whoever asked for them unregisters them.</summary>
        public static List<IntPtr> DrawDesktop(IntPtr on, Rect picture, Rect screen, IReadOnlyList<IntPtr> windows)
        {
            var thumbs = new List<IntPtr>();
            // Windows draws the later one on top: the bottom window first, under them all Windows' own desktop
            foreach (IntPtr w in windows.Append(Roda.Interop.TheDesktop.Window).Reverse())
            {
                if (!GetWindowRect(w, out RECT outer)) continue;
                if (DwmGetWindowAttribute(w, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT seen, Marshal.SizeOf<RECT>()) != 0) seen = outer;
                var part = DesktopPreviewLayout.Window(screen, outer.ToRect(), seen.ToRect(), picture.Width);
                if (part == null) continue;
                IntPtr thumb = DwmThumbnail.Register(on, w);
                if (thumb == IntPtr.Zero) continue;
                thumbs.Add(thumb);
                var (source, dest) = part.Value;
                // a window that does not scale with the screen has a picture of another size than its rectangle
                var size = DwmThumbnail.SourceSize(thumb);
                double kx = size.Width / outer.ToRect().Width, ky = size.Height / outer.ToRect().Height;
                source.Scale(kx, ky);
                dest.Offset(picture.X, picture.Y);
                DwmThumbnail.Show(thumb, DwmThumbnail.Pixels(dest), true, DwmThumbnail.Pixels(source));
            }
            return thumbs;
        }

        /// <summary>Shows one window live above its button (<paramref name="button"/> in screen pixels), with its title
        /// and a line under it (3260A). A minimised window shows its last picture. <paramref name="below"/>: under the
        /// button, for a bar at the head of the screen. <paramref name="media"/>: the window's player, or null (4265A).</summary>
        public void ShowAbove(Rect button, IntPtr window, string title, string detail, Brush back, Brush fore, Brush edge, bool below = false, MediaSession media = null)
        {
            Clear();
            if (ScreenAt(button.TopLeft) is not Rect screen) return;
            IntPtr h = new WindowInteropHelper(this).EnsureHandle();
            IntPtr thumb = DwmThumbnail.Register(h, window);
            var size = thumb == IntPtr.Zero ? default : DwmThumbnail.SourceSize(thumb);
            if (size.Width < 1 || size.Height < 1)
            {
                if (thumb != IntPtr.Zero) DwmThumbnail.Unregister(thumb);
                HidePicture();
                return;
            }
            _thumbs.Add(thumb);

            Paint(back, edge);
            Foreground = fore;
            _title.Text = title;
            _detail.Text = detail;
            _words.Visibility = Visibility.Visible;
            ShowPlayer(media);
            double dpi = GetDpiForWindow(h) / 96.0;
            int inset = (int)Math.Round(Inset * dpi);
            Size picture = DesktopPreviewLayout.Fit(new Size(size.Width, size.Height), new Size(WindowPictureWidth * dpi, WindowPictureHeight * dpi));
            double width = Math.Round(WindowPictureWidth * dpi) + 2 * inset;
            _words.Measure(new Size(width / dpi, double.PositiveInfinity));
            var box = new Size(width, picture.Height + 2 * inset + Math.Ceiling(_words.DesiredSize.Height * dpi));
            Point at = DesktopPreviewLayout.Above(screen, button, box, Gap * dpi, below);
            Place(h, new Rect(at, box), dpi);
            var dest = new Rect(new Point((width - picture.Width) / 2, inset), picture);
            DwmThumbnail.Show(thumb, DwmThumbnail.Pixels(dest), true);
        }

        private static Rect? ScreenAt(Point point)
        {
            IntPtr monitor = MonitorFromPoint(new POINT { X = (int)point.X, Y = (int)point.Y }, MONITOR_DEFAULTTONEAREST);
            var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
            return GetMonitorInfo(monitor, ref info) ? info.Monitor.ToRect() : null;
        }

        private void Paint(Brush back, Brush edge)
        {
            _frame.Background = back;
            _frame.BorderBrush = edge;
            foreach (Border line in _lines) line.Background = edge;
        }

        private void Place(IntPtr h, Rect at, double dpi)
        {
            SetWindowPos(h, HWND_TOPMOST, (int)at.X, (int)at.Y, (int)at.Width, (int)at.Height, SWP_NOACTIVATE);
            SetWindowRgn(h, CutCorners((int)at.Width, (int)at.Height, (int)Math.Round(Cut * dpi)), true);
            Show();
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

        // Roda's boxes have cut corners (2722)
        internal static IntPtr CutCorners(int w, int h, int cut)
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
        [DllImport("gdi32.dll")] private static extern IntPtr CreatePolygonRgn(POINT[] points, int count, int fillMode);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT value, int size);
    }
}
