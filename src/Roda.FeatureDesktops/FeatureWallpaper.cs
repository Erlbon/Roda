// Roda addition (new file, 7 Dec 2026, 2157A, 2192A, 2193A, 2194B, 2169A). Licensed under the Apache License 2.0.
// The feature desktop's own wallpaper: Roda's window at the bottom of the feature screen, just above the desktop (Roda's,
// or Windows' when Roda's desktop is off), so it shows wherever no program covers the screen. Windows' wallpaper is not
// touched, and it goes when Roda quits or the screen stops being a feature desktop (2192A). Drawn by Roda in the theme's
// colours: a large amber mark for the kind and its name (2193A), and one line: the installed players of the Media list,
// a click starts one (2194B). Nothing is started by itself (2157A). A right-click opens the desktop's own menu (2169A).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using ManagedShell.AppBar;

namespace Roda.FeatureDesktops
{
    public sealed class FeatureWallpaper : Window
    {
        private static readonly Color Amber = Color.FromRgb(0xe0, 0xa0, 0x40);

        private readonly AppBarScreen _screen;
        private IntPtr _hwnd;
        private bool _allowClose;

        public FeatureDesktop Desktop { get; }

        /// <summary>Roda's desktop window when it is there; set by the shell extension that starts the feature desktops.</summary>
        public static Func<IntPtr> RodaDesktopWindow { get; set; }

        /// <summary>A right-click on the wallpaper, at a point in screen pixels: the host opens the desktop's menu.</summary>
        public event Action<FeatureWallpaper, Point> MenuWanted;

        public FeatureWallpaper(AppBarScreen screen, FeatureDesktop desktop, IReadOnlyList<InstalledProgram> players)
        {
            _screen = screen;
            Desktop = desktop;
            Title = "Roda " + FeatureKinds.DisplayName(desktop.Kind) + " wallpaper";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Focusable = false;
            Content = Build(players);
            SourceInitialized += OnSourceInitialized;
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(Place));   // a screen of another scale: the size again in pixels
            MouseRightButtonUp += (s, e) =>
            {
                Point p = PointToScreen(e.GetPosition(this));
                MenuWanted?.Invoke(this, p);
                e.Handled = true;
            };
        }

        private UIElement Build(IReadOnlyList<InstalledProgram> players)
        {
            Color field = FieldColour(Application.Current?.TryFindResource("RodaBarBack") as Brush);
            bool light = (0.299 * field.R + 0.587 * field.G + 0.114 * field.B) > 140;
            // the text follows the field, not the bar's text colour: a theme's bar may be a gradient (Metal), and the
            // field is one colour taken from it (live test, 7 Dec 2026: dark text on a dark field under Metal Light)
            Brush text = new SolidColorBrush(light ? Color.FromRgb(0x22, 0x24, 0x2a) : Color.FromRgb(0xe8, 0xec, 0xf6));
            text.Freeze();
            var back = new RadialGradientBrush(Lighter(field, light ? 0.0 : 0.04), Darker(field, light ? 0.10 : 0.55)) { RadiusX = 0.75, RadiusY = 0.75 };
            back.Freeze();

            var root = new Grid { Background = back };
            var middle = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            root.Children.Add(middle);

            middle.Children.Add(new TextBlock
            {
                Text = DesktopMark(Desktop.Kind),
                FontSize = 96,
                Foreground = new SolidColorBrush(Amber),
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, -6),
            });
            middle.Children.Add(new TextBlock
            {
                Text = FeatureKinds.DisplayName(Desktop.Kind),
                FontSize = 22,
                Foreground = text,
                Opacity = 0.85,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 22),
            });

            // the one line (2194B)
            var line = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center };
            if (string.Equals(Desktop.Kind, FeatureKinds.Web, StringComparison.OrdinalIgnoreCase))
            {
                // the pages cover the field once they are open; until the first one is added it says how
                if (Desktop.Pages.Count == 0)
                    line.Children.Add(new TextBlock { Text = "No pages yet. Add one from the Web page menu on the bar, or right-click here.", Foreground = text, Opacity = 0.7, FontSize = 14 });
            }
            else if (players.Count == 0)
                line.Children.Add(new TextBlock { Text = "No program from the " + FeatureKinds.DisplayName(Desktop.Kind) + " list is installed on this PC.", Foreground = text, Opacity = 0.7, FontSize = 14 });
            foreach (InstalledProgram p in players)
            {
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                ImageSource icon = ProgramFinder.Icon(p, 32);
                if (icon != null) row.Children.Add(new Image { Source = icon, Width = 24, Height = 24, Margin = new Thickness(0, 0, 7, 0) });
                row.Children.Add(new TextBlock { Text = p.Program.Name, FontSize = 15, Foreground = text, VerticalAlignment = VerticalAlignment.Center });
                var b = new Button { Content = row, Padding = new Thickness(10, 6, 12, 6), Margin = new Thickness(6, 0, 6, 0), Focusable = false, Cursor = Cursors.Hand, ToolTip = "Start " + p.Program.Name };
                b.Template = FlatButton();
                InstalledProgram captured = p;
                b.Click += (s, e) => ProgramFinder.Start(captured);
                line.Children.Add(b);
            }
            middle.Children.Add(line);
            return root;
        }

        private static string DesktopMark(string kind) => kind == FeatureKinds.Media ? "▶" : "▣";

        /// <summary>One colour for the field from the theme's bar: the bar's own colour, or the middle of its gradient.</summary>
        private static Color FieldColour(Brush bar)
        {
            switch (bar)
            {
                case SolidColorBrush s:
                    return Color.FromRgb(s.Color.R, s.Color.G, s.Color.B);
                case GradientBrush g when g.GradientStops.Count > 0:
                    int r = 0, gr = 0, b = 0;
                    foreach (GradientStop stop in g.GradientStops) { r += stop.Color.R; gr += stop.Color.G; b += stop.Color.B; }
                    int n = g.GradientStops.Count;
                    return Color.FromRgb((byte)(r / n), (byte)(gr / n), (byte)(b / n));
                default:
                    return Color.FromRgb(0x1c, 0x25, 0x41);
            }
        }

        private static Color Darker(Color c, double by) =>
            Color.FromRgb((byte)(c.R * (1 - by)), (byte)(c.G * (1 - by)), (byte)(c.B * (1 - by)));

        private static Color Lighter(Color c, double by) =>
            Color.FromRgb((byte)(c.R + (255 - c.R) * by), (byte)(c.G + (255 - c.G) * by), (byte)(c.B + (255 - c.B) * by));

        private static ControlTemplate FlatButton()
        {
            var bd = new FrameworkElementFactory(typeof(Border), "bd");
            bd.SetValue(Border.BackgroundProperty, Brushes.Transparent);
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(6));
            bd.SetBinding(Border.PaddingProperty, new System.Windows.Data.Binding("Padding") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            bd.AppendChild(new FrameworkElementFactory(typeof(ContentPresenter)));
            var t = new ControlTemplate(typeof(Button)) { VisualTree = bd };
            var hover = new SolidColorBrush(Color.FromArgb(0x30, 0xff, 0xff, 0xff));
            hover.Freeze();
            t.Triggers.Add(new Trigger { Property = UIElement.IsMouseOverProperty, Value = true, Setters = { new Setter(Border.BackgroundProperty, hover, "bd") } });
            return t;
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            Walls.Add(_hwnd);
            long ex = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
            HwndSource.FromHwnd(_hwnd)?.AddHook(WndProc);
            Place();
        }

        /// <summary>Over the screen's area under the bars, just above the desktop.</summary>
        public void Place()
        {
            if (_hwnd == IntPtr.Zero) return;
            // the work area now, not when the wallpaper was made: the bars dock after it is made (live test, 7 Dec 2026)
            System.Windows.Forms.Screen now = System.Windows.Forms.Screen.AllScreens.FirstOrDefault(s => s.DeviceName == _screen.DeviceName);
            System.Drawing.Rectangle r = Desktop.HideBars ? (now?.Bounds ?? _screen.Bounds) : (now?.WorkingArea ?? _screen.WorkingArea);
            IntPtr after = InsertAfter();
            SetWindowPos(_hwnd, after, r.Left, r.Top, r.Width, r.Height, SWP_NOACTIVATE | (after == _hwnd ? SWP_NOZORDER : 0));
        }

        /// <summary>Every feature wallpaper open now: on one layer, so their order among themselves does not matter.</summary>
        private static readonly HashSet<IntPtr> Walls = new HashSet<IntPtr>();

        /// <summary>The window to go under so that this one lies just above the desktop: Roda's desktop if it is
        /// there, else Windows' (Progman or the WorkerW behind the icons). This window itself when it is there already.
        /// 11 Dec 2026: Roda's desktop may be a child of Windows' own (Progman), and then the window before it is none,
        /// or another child. None is HWND_TOP to SetWindowPos: the wallpaper came over every window on its screen, Roda
        /// Settings too, at each layout. So the order is read from the top-level window the desktop is in.</summary>
        private IntPtr InsertAfter()
        {
            IntPtr anchor = RodaDesktopWindow?.Invoke() ?? IntPtr.Zero;
            if (anchor == IntPtr.Zero || !IsWindow(anchor) || !IsWindowVisible(anchor))
                anchor = ManagedShell.Common.Helpers.WindowHelper.GetLowestDesktopParentHwnd();
            if (anchor != IntPtr.Zero) anchor = Native.GetAncestor(anchor, Native.GA_ROOT);
            if (anchor == IntPtr.Zero) return HWND_BOTTOM;

            // only hidden windows and other feature wallpapers between this one and the desktop: it is in its place
            IntPtr w = Native.GetWindow(anchor, GW_HWNDPREV);
            while (w != IntPtr.Zero && w != _hwnd && (Walls.Contains(w) || !IsWindowVisible(w))) w = Native.GetWindow(w, GW_HWNDPREV);
            if (w == _hwnd) return _hwnd;

            IntPtr above = Native.GetWindow(anchor, GW_HWNDPREV);
            return above == IntPtr.Zero ? HWND_BOTTOM : above;   // never HWND_TOP
        }

        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_WINDOWPOSCHANGING)
            {
                // keep to the desktop's layer whenever Windows moves it up or down (as Roda's desktop does)
                var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
                if ((pos.flags & SWP_NOZORDER) == 0)
                {
                    IntPtr after = InsertAfter();
                    if (after == _hwnd) pos.flags |= SWP_NOZORDER;
                    else pos.hwndInsertAfter = after;
                    Marshal.StructureToPtr(pos, lParam, false);
                }
            }
            else if (msg == WM_MOUSEACTIVATE)
            {
                handled = true;
                return new IntPtr(MA_NOACTIVATE);
            }
            return IntPtr.Zero;
        }

        protected override void OnClosing(System.ComponentModel.CancelEventArgs e)
        {
            if (!_allowClose) e.Cancel = true;   // Alt+F4 never closes it
            base.OnClosing(e);
        }

        protected override void OnClosed(EventArgs e)
        {
            Walls.Remove(_hwnd);
            base.OnClosed(e);
        }

        public void CloseWallpaper()
        {
            _allowClose = true;
            Close();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS { public IntPtr hwnd, hwndInsertAfter; public int x, y, cx, cy; public uint flags; }

        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x00000080;
        private const int WM_WINDOWPOSCHANGING = 0x0046, WM_MOUSEACTIVATE = 0x0021, MA_NOACTIVATE = 3;
        private const uint SWP_NOACTIVATE = 0x0010, SWP_NOZORDER = 0x0004, GW_HWNDPREV = 3;
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        [DllImport("user32.dll")] private static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        [DllImport("user32.dll")] private static extern IntPtr SetWindowLongPtr(IntPtr hwnd, int index, IntPtr value);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
    }
}
