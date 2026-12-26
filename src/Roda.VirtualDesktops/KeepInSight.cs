// Roda addition (new file, 24 Dec 2026, 4264A). Licensed under the Apache License 2.0.
// Keep in sight: one small live copy of a window, above the others while the window itself lies behind (a video, a long
// build, a chat). The picture is Windows' own (DwmThumbnail), in a window of Roda's that never takes the keyboard: drag it
// where you like, pull a corner to change its size (the window's proportions stay), click it to go to the window, close it
// with the cross. One copy at a time. The idea is PiP-Tool's (MIT); none of its code is used.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Localization;
using Win32 = Roda.VirtualDesktops.Native.Win32;

namespace Roda.VirtualDesktops
{
    public enum KeepCorner { TopLeft, TopRight, BottomLeft, BottomRight }

    /// <summary>Where the copy goes and how big it is, in screen pixels. The copy is a picture in its window's proportions
    /// (<c>ratio</c>, width over height) with <c>extra</c> pixels of strips above and below it.</summary>
    public static class KeepInSightLayout
    {
        public static Size SizeForWidth(double width, double ratio, double extra) =>
            new Size(Math.Round(width), Math.Round(extra + width / ratio));

        /// <summary>The first size: the window's proportions, as large as fits in <paramref name="mostPicture"/>, never
        /// narrower than <paramref name="minWidth"/>.</summary>
        public static Size FirstSize(double ratio, double extra, Size mostPicture, double minWidth) =>
            SizeForWidth(Math.Max(minWidth, Math.Min(mostPicture.Width, mostPicture.Height * ratio)), ratio, extra);

        /// <summary>Low and to the right in the work area, where a picture-in-picture stands.</summary>
        public static Rect FirstPlace(Rect workArea, Size size, double margin) =>
            new Rect(workArea.Right - margin - size.Width, workArea.Bottom - margin - size.Height, size.Width, size.Height);

        /// <summary>The copy while a corner is pulled to <paramref name="pointer"/>: the opposite corner stays, the proportions
        /// stay, and the width stays between <paramref name="minWidth"/> and what fits in <paramref name="most"/>.</summary>
        public static Rect Resize(Rect start, KeepCorner corner, Point pointer, double ratio, double extra, double minWidth, Size most)
        {
            bool left = corner is KeepCorner.TopLeft or KeepCorner.BottomLeft;
            bool top = corner is KeepCorner.TopLeft or KeepCorner.TopRight;
            double anchorX = left ? start.Right : start.Left, anchorY = top ? start.Bottom : start.Top;
            // what the pointer asks for along each side; the larger one wins, so the corner reaches the pointer on one side
            double wantX = left ? anchorX - pointer.X : pointer.X - anchorX;
            double wantY = (top ? anchorY - pointer.Y : pointer.Y - anchorY) - extra;
            Size size = SizeForWidth(WidthWithin(Math.Max(wantX, wantY * ratio), ratio, extra, minWidth, most), ratio, extra);
            return new Rect(left ? anchorX - size.Width : anchorX, top ? anchorY - size.Height : anchorY, size.Width, size.Height);
        }

        /// <summary>The copy kept on a screen that exists: on the work area it overlaps most (the nearest one when it overlaps
        /// none), no larger than that area, in the given proportions, and wholly inside it. Also what sets a copy right after
        /// its window changed shape, a screen went away or a work area shrank.</summary>
        public static Rect Keep(Rect place, double ratio, double extra, double minWidth, IReadOnlyList<Rect> workAreas)
        {
            Rect area = AreaOf(place, workAreas);
            Size size = SizeForWidth(WidthWithin(place.Width, ratio, extra, minWidth, area.Size), ratio, extra);
            return new Rect(Math.Max(area.Left, Math.Min(place.X, area.Right - size.Width)),
                Math.Max(area.Top, Math.Min(place.Y, area.Bottom - size.Height)), size.Width, size.Height);
        }

        public static Rect AreaOf(Rect place, IReadOnlyList<Rect> workAreas)
        {
            Rect best = workAreas[0];
            double bestOverlap = -1, bestDistance = double.MaxValue;
            foreach (Rect area in workAreas)
            {
                Rect on = Rect.Intersect(place, area);
                double overlap = on.IsEmpty ? 0 : on.Width * on.Height;
                double dx = area.X + area.Width / 2 - (place.X + place.Width / 2), dy = area.Y + area.Height / 2 - (place.Y + place.Height / 2);
                double distance = dx * dx + dy * dy;
                if (overlap > bestOverlap || (overlap == 0 && bestOverlap == 0 && distance < bestDistance))
                {
                    best = area;
                    bestOverlap = overlap;
                    bestDistance = distance;
                }
            }
            return best;
        }

        /// <summary>A press that moved no further than Windows' own drag distance is still a click.</summary>
        public static bool IsDrag(Point down, Point now, Size dragDistance) =>
            Math.Abs(now.X - down.X) > dragDistance.Width || Math.Abs(now.Y - down.Y) > dragDistance.Height;

        private static double WidthWithin(double width, double ratio, double extra, double minWidth, Size most) =>
            Math.Max(minWidth, Math.Min(width, Math.Min(most.Width, (most.Height - extra) * ratio)));
    }

    /// <summary>The one copy. The window bar's menu keeps a window in sight, stops it, and asks which window is the one kept.</summary>
    public static class KeepInSight
    {
        private static KeepInSightWindow _copy;

        /// <summary>A program docked in Roda's panel is hidden with the panel, so Windows has nothing to copy then.</summary>
        public static bool CanKeep(IntPtr window) => Win32.IsWindow(window) && !Roda.Interop.DockedWindows.Listed().Contains(window);

        public static bool IsKept(IntPtr window) => _copy != null && _copy.Source == window;

        /// <param name="goTo">What a click on the copy does with the window: bring it forward from wherever it is.</param>
        public static void Keep(IntPtr window, Action<IntPtr> goTo)
        {
            if (!Win32.IsWindow(window)) return;   // closed between the menu and the click: the copy would close itself, and Show on a closed window throws
            if (_copy == null)
            {
                _copy = new KeepInSightWindow();
                _copy.Closed += (s, e) => _copy = null;
            }
            _copy.Follow(window, goTo);
        }

        public static void Stop() => _copy?.Close();
    }

    internal sealed class KeepInSightWindow : Window
    {
        // in DIP: the strip with the title and the cross, the strip with the grip (and the words when there is something to
        // say), the smallest width, the first picture's largest size, the space to the screen's edge, the corner to pull, the cut corner
        private const double HeadDip = 24, FootDip = 18, MinWidthDip = 160, FirstWidthDip = 320, FirstHeightDip = 200, MarginDip = 12, GripDip = 10, CutDip = 6;
        // no timer at 500 ms or faster (ROADMAP 3af); the copy follows its window's shape, state and end through this one
        private static readonly TimeSpan Tick = TimeSpan.FromSeconds(1);

        private enum Mode { None, Press, Move, Resize }
        private enum Notice { None, Minimised, OtherDesktop, Hidden, NoPicture }

        private readonly DispatcherTimer _timer;
        private readonly TextBlock _title = SmallText();
        private readonly TextBlock _foot = SmallText();
        private readonly TextBlock _message = SmallText();
        private IntPtr _source, _hwnd, _thumb;
        private Action<IntPtr> _goTo;
        private double _ratio = 16.0 / 9;
        private System.Drawing.Rectangle _crop;
        private bool _picture;
        private System.Drawing.Size _laidOut;
        private Mode _mode;
        private KeepCorner _corner;
        private Point _pressAt, _grab;
        private Rect _pressRect, _placed;

        public IntPtr Source => _source;

        public KeepInSightWindow()
        {
            Title = "Roda window kept in sight";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.Manual;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            Topmost = true;

            // the program's own title is not Roda's text: AutoTranslate must leave it alone
            AutoTranslate.SetKeep(_title, true);
            _title.Margin = new Thickness(8, 0, HeadDip + GripDip, 0);
            _foot.Opacity = 0.75;
            _foot.Margin = new Thickness(8, 0, 8 + GripDip, 0);
            _message.HorizontalAlignment = HorizontalAlignment.Center;
            _message.TextAlignment = TextAlignment.Center;
            _message.TextWrapping = TextWrapping.Wrap;
            _message.Margin = new Thickness(10, 0, 10, 0);

            var grid = new Grid { Background = Brushes.Transparent };
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(HeadDip) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            grid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(FootDip) });
            grid.Children.Add(Strip("MenuBarBackground", 0, _title));
            grid.Children.Add(Strip("RodaBarRise", 1, _message));
            grid.Children.Add(Strip("MenuBarBackground", 2, _foot));
            grid.Children.Add(Cross());
            foreach (KeepCorner corner in Enum.GetValues(typeof(KeepCorner))) grid.Children.Add(Grip(corner));

            var line = new Border { BorderThickness = new Thickness(1), IsHitTestVisible = false };
            line.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            Grid.SetRowSpan(line, 3);
            grid.Children.Add(line);
            Content = grid;

            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = Tick };
            _timer.Tick += (s, e) => Update(first: false);
            SizeChanged += (s, e) => LayoutPicture();
        }

        private static TextBlock SmallText()
        {
            var text = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, FontSize = RodaFonts.SmallSize, FontFamily = RodaFonts.Small };
            text.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            return text;
        }

        private static Border Strip(string background, int row, UIElement child)
        {
            var strip = new Border { Child = child };
            strip.SetResourceReference(Border.BackgroundProperty, background);
            Grid.SetRow(strip, row);
            return strip;
        }

        private static UIElement Cross()
        {
            var glyph = new Path { Data = Geometry.Parse("M4,4 L12,12 M12,4 L4,12"), StrokeThickness = 1.4, Width = 16, Height = 16, Stretch = Stretch.None, SnapsToDevicePixels = true };
            glyph.SetResourceReference(Shape.StrokeProperty, "RodaBarText");
            var cross = new Border
            {
                Width = HeadDip, Height = HeadDip, Margin = new Thickness(0, 0, GripDip, 0), Background = Brushes.Transparent,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Child = glyph, ToolTip = "Stop keeping in sight",
            };
            cross.MouseEnter += (s, e) => cross.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            cross.MouseLeave += (s, e) => cross.Background = Brushes.Transparent;
            cross.MouseLeftButtonDown += (s, e) => e.Handled = true;
            cross.MouseLeftButtonUp += (s, e) => { e.Handled = true; KeepInSight.Stop(); };
            return cross;
        }

        private static Cursor CornerCursor(KeepCorner corner) =>
            corner is KeepCorner.TopLeft or KeepCorner.BottomRight ? Cursors.SizeNWSE : Cursors.SizeNESW;

        private UIElement Grip(KeepCorner corner)
        {
            var grip = new Border
            {
                Width = GripDip, Height = GripDip, Background = Brushes.Transparent, Cursor = CornerCursor(corner),
                HorizontalAlignment = corner is KeepCorner.TopLeft or KeepCorner.BottomLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right,
                VerticalAlignment = corner is KeepCorner.TopLeft or KeepCorner.TopRight ? VerticalAlignment.Top : VerticalAlignment.Bottom,
            };
            if (corner == KeepCorner.BottomRight)
            {
                var mark = new Path { Data = Geometry.Parse("M9,1 L1,9 M9,5 L5,9"), StrokeThickness = 1.2, SnapsToDevicePixels = true };
                mark.SetResourceReference(Shape.StrokeProperty, "RodaBarLine");
                grip.Child = mark;
            }
            Grid.SetRowSpan(grip, 3);
            grip.MouseLeftButtonDown += (s, e) => { e.Handled = true; Begin(Mode.Resize, corner); };
            return grip;
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            _hwnd = new WindowInteropHelper(this).Handle;
            SetWindowLongPtr(_hwnd, Win32.GWL_EXSTYLE, new IntPtr(Win32.GetWindowLongPtr(_hwnd, Win32.GWL_EXSTYLE).ToInt64() | Win32.WS_EX_TOOLWINDOW | Win32.WS_EX_NOACTIVATE));
            HwndSource.FromHwnd(_hwnd)?.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg != WM_MOUSEACTIVATE) return IntPtr.Zero;
                handled = true;
                return new IntPtr(MA_NOACTIVATE);
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            _timer.Stop();
            DwmThumbnail.Unregister(_thumb);
            _thumb = IntPtr.Zero;
            base.OnClosed(e);
        }

        /// <summary>Keeps <paramref name="source"/> in sight: the first time low and to the right on the screen the pointer is
        /// on, after that where the copy stands, in the new window's proportions.</summary>
        public void Follow(IntPtr source, Action<IntPtr> goTo)
        {
            bool first = !IsVisible;
            _hwnd = new WindowInteropHelper(this).EnsureHandle();
            DwmThumbnail.Unregister(_thumb);
            _thumb = IntPtr.Zero;
            _source = source;
            _goTo = goTo;
            Update(first);
            if (!first) return;
            Show();
            Put(_placed);
            _timer.Start();
            // a copy that stands on every Windows desktop stays in sight when the desktop changes
            DesktopService.Instance?.SetWindowOnEveryDesktop(_hwnd, true);
        }

        private void Update(bool first)
        {
            if (!Win32.IsWindow(_source)) { Close(); return; }
            _title.Text = Roda.Interop.WindowInterop.GetWindowTitle(_source);
            double ratio = Measure(out Notice notice);
            if (_mode == Mode.None) Fit(ratio, first);
            Say(notice);
        }

        private void Fit(double ratio, bool first)
        {
            List<Rect> areas = WorkAreas();
            Rect place;
            if (first)
            {
                // onto that screen first, hidden: its scaling decides the size in pixels
                Rect area = KeepInSightLayout.AreaOf(new Rect(CursorPoint(), new Size(1, 1)), areas);
                Put(new Rect(area.Location, new Size(1, 1)));
                double scale = Scale;
                place = KeepInSightLayout.FirstPlace(area, KeepInSightLayout.FirstSize(ratio, Extra(),
                    new Size(FirstWidthDip * scale, FirstHeightDip * scale), MinWidthDip * scale), MarginDip * scale);
            }
            else place = Current();
            _ratio = ratio;
            Put(KeepInSightLayout.Keep(place, ratio, Extra(), MinWidthDip * Scale, areas));
        }

        /// <summary>The picture's proportions, and why it does not move, if it does not: never a blank copy without a word.</summary>
        private double Measure(out Notice notice)
        {
            bool shown = Win32.IsWindowVisible(_source);
            if (_thumb == IntPtr.Zero) _thumb = DwmThumbnail.Register(_hwnd, _source);
            System.Drawing.Size full = _thumb == IntPtr.Zero ? System.Drawing.Size.Empty : DwmThumbnail.SourceSize(_thumb);
            _picture = shown && full.Width > 0 && full.Height > 0;
            notice = !shown ? Notice.Hidden : Win32.IsIconic(_source) ? Notice.Minimised : Cloaked(_source) ? Notice.OtherDesktop : !_picture ? Notice.NoPicture : Notice.None;
            if (!_picture) return _ratio;
            _crop = ClientPart(full);
            return _crop.IsEmpty ? full.Width / (double)full.Height : _crop.Width / (double)_crop.Height;
        }

        /// <summary>The window's own area, without its frame and shadow, in the pixels the picture is made of; empty when it
        /// has none now (a minimised window), and then the picture is all of the window.</summary>
        private System.Drawing.Rectangle ClientPart(System.Drawing.Size full)
        {
            var origin = new POINT();
            if (!GetWindowRect(_source, out RECT outer) || !GetClientRect(_source, out RECT client) || !ClientToScreen(_source, ref origin)) return default;
            // a program that does not scale with the screen has a picture of another size than its rectangle
            double kx = full.Width / (double)Math.Max(1, outer.Right - outer.Left), ky = full.Height / (double)Math.Max(1, outer.Bottom - outer.Top);
            var part = new System.Drawing.Rectangle((int)Math.Round((origin.X - outer.Left) * kx), (int)Math.Round((origin.Y - outer.Top) * ky),
                (int)Math.Round((client.Right - client.Left) * kx), (int)Math.Round((client.Bottom - client.Top) * ky));
            bool inside = part.X >= 0 && part.Y >= 0 && part.Right <= full.Width && part.Bottom <= full.Height;
            return part.Width >= 8 && part.Height >= 8 && inside ? part : default;
        }

        private static string Words(Notice notice) => notice switch
        {
            Notice.Minimised => "Minimised: its last picture",
            Notice.OtherDesktop => "On another desktop",
            Notice.Hidden => "This window is hidden",
            Notice.NoPicture => "Windows gives no picture of it",
            _ => "",
        };

        /// <summary>The words stand under the picture, or in its place when there is none.</summary>
        private void Say(Notice notice)
        {
            string words = Words(notice);
            _foot.Text = _picture ? words : "";
            _message.Text = _picture ? "" : words;
            LayoutPicture();
        }

        /// <summary>The cut corners, and the picture between the strips.</summary>
        private void LayoutPicture()
        {
            if (_hwnd == IntPtr.Zero || !GetClientRect(_hwnd, out RECT c)) return;
            int w = c.Right - c.Left, h = c.Bottom - c.Top;
            if (_laidOut.Width != w || _laidOut.Height != h)
            {
                _laidOut = new System.Drawing.Size(w, h);
                SetWindowRgn(_hwnd, DesktopPreview.CutCorners(w, h, (int)Math.Round(CutDip * Scale)), true);
            }
            var (head, foot) = Strips();
            // the picture leaves the window's frame line at its sides
            int edge = (int)Math.Ceiling(Scale);
            if (_thumb != IntPtr.Zero) DwmThumbnail.Show(_thumb, new System.Drawing.Rectangle(edge, head, Math.Max(0, w - 2 * edge), Math.Max(0, h - head - foot)), _picture, _crop);
        }

        // ---- the mouse: a press is a click until it moves further than Windows' own drag distance ----

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            if (!e.Handled) Begin(Mode.Press, default);
            e.Handled = true;
        }

        private void Begin(Mode mode, KeepCorner corner)
        {
            if (_mode != Mode.None || !GetWindowRect(_hwnd, out RECT r)) return;
            _mode = mode;
            _corner = corner;
            _pressAt = CursorPoint();
            _pressRect = r.ToRect();
            _grab = new Point((_pressAt.X - _pressRect.X) / Math.Max(1, _pressRect.Width), (_pressAt.Y - _pressRect.Y) / Math.Max(1, _pressRect.Height));
            if (mode == Mode.Resize) Cursor = CornerCursor(corner);
            CaptureMouse();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_mode == Mode.None) return;
            Point at = CursorPoint();
            if (_mode == Mode.Press && KeepInSightLayout.IsDrag(_pressAt, at, DragDistance()))
            {
                _mode = Mode.Move;
                Cursor = Cursors.SizeAll;
            }
            if (_mode == Mode.Move)
            {
                // the grabbed spot stays under the pointer, also when another screen's scaling changes the size on the way
                Rect now = Current();
                Put(new Rect(at.X - _grab.X * now.Width, at.Y - _grab.Y * now.Height, now.Width, now.Height));
            }
            else if (_mode == Mode.Resize)
            {
                Put(KeepInSightLayout.Resize(_pressRect, _corner, at, _ratio, Extra(), MinWidthDip * Scale, KeepInSightLayout.AreaOf(_pressRect, WorkAreas()).Size));
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            Mode was = _mode;
            if (was == Mode.None) return;
            e.Handled = true;
            ReleaseMouseCapture();
            _mode = Mode.None;
            Cursor = null;
            if (was == Mode.Press) _goTo?.Invoke(_source);
            else Update(first: false);
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            _mode = Mode.None;
            Cursor = null;
        }

        // ---- places and screens, in pixels ----

        private double Scale => _hwnd == IntPtr.Zero ? 1 : GetDpiForWindow(_hwnd) / 96.0;

        /// <summary>The strips' heights in pixels, rounded once so that they and the window's height always add up.</summary>
        private (int Head, int Foot) Strips() => ((int)Math.Round(HeadDip * Scale), (int)Math.Round(FootDip * Scale));

        private double Extra() { var (head, foot) = Strips(); return head + foot; }

        private Rect Current() => GetWindowRect(_hwnd, out RECT r) ? r.ToRect() : Rect.Empty;

        private void Put(Rect r)
        {
            _placed = r;
            if (r == Current()) return;
            SetWindowPos(_hwnd, HWND_TOPMOST, (int)Math.Round(r.X), (int)Math.Round(r.Y), (int)Math.Round(r.Width), (int)Math.Round(r.Height), SWP_NOACTIVATE);
            LayoutPicture();
        }

        private static Point CursorPoint() => GetCursorPos(out POINT p) ? new Point(p.X, p.Y) : default;

        private Size DragDistance()
        {
            uint dpi = _hwnd == IntPtr.Zero ? 96 : GetDpiForWindow(_hwnd);
            return new Size(GetSystemMetricsForDpi(SM_CXDRAG, dpi), GetSystemMetricsForDpi(SM_CYDRAG, dpi));
        }

        private static bool Cloaked(IntPtr h) => Win32.DwmGetWindowAttribute(h, Win32.DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

        private static List<Rect> WorkAreas()
        {
            var list = new List<Rect>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (monitor, dc, rect, data) =>
            {
                var info = new MONITORINFO { Size = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(monitor, ref info)) list.Add(info.Work.ToRect());
                return true;
            }, IntPtr.Zero);
            return list;
        }

        private const int WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3, SM_CXDRAG = 68, SM_CYDRAG = 69;
        private const uint SWP_NOACTIVATE = 0x10;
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

        private delegate bool MonitorEnumProc(IntPtr monitor, IntPtr dc, IntPtr rect, IntPtr data);

        [DllImport("user32.dll")] private static extern bool GetCursorPos(out POINT p);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool GetClientRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool ClientToScreen(IntPtr h, ref POINT p);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr h, IntPtr region, bool redraw);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern int GetSystemMetricsForDpi(int index, uint dpi);
        [DllImport("user32.dll")] private static extern bool EnumDisplayMonitors(IntPtr dc, IntPtr clip, MonitorEnumProc proc, IntPtr data);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFO info);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr(IntPtr h, int index, IntPtr value);
    }
}
