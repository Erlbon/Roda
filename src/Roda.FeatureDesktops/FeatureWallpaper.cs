// Roda addition (new file, 7 Dec 2026, 2157A, 2192A, 2193A, 2194B, 2169A). Licensed under the Apache License 2.0.
// The feature desktop's own wallpaper: Roda's window at the bottom of the feature screen, just above the desktop (Roda's,
// or Windows' when Roda's desktop is off), so it shows wherever no program covers the screen. Windows' wallpaper is not
// touched, and it goes when Roda quits or the screen stops being a feature desktop (2192A). Since 11 Dec 2026
// a poster for the kind (FeaturePoster) on the top 40% of the screen, with the kind's name on it (2193A had a mark and the
// name in the theme's colours), and one line: the installed players of the Media list, a click starts one (2194B). Nothing is started by itself (2157A). A right-click opens the desktop's own menu (2169A).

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
using Roda.Common.Localization;

namespace Roda.FeatureDesktops
{
    public sealed class FeatureWallpaper : Window
    {
        private readonly AppBarScreen _screen;
        private IntPtr _hwnd;
        private bool _allowClose;

        public FeatureDesktop Desktop { get; }

        public string DeviceName => _screen.DeviceName;

        /// <summary>Roda's desktop window when it is there; set by the shell extension that starts the feature desktops.</summary>
        public static Func<IntPtr> RodaDesktopWindow { get; set; }

        /// <summary>A right-click on the wallpaper, at a point in screen pixels: the host opens the desktop's menu.</summary>
        public event Action<FeatureWallpaper, Point> MenuWanted;

        /// <summary>A click on one of the room's programs.</summary>
        public event Action<FeatureWallpaper, InstalledProgram> ProgramWanted;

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
            Fill(players);
            SourceInitialized += OnSourceInitialized;
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(Place));   // a screen of another scale: the size again in pixels
            MouseRightButtonUp += (s, e) =>
            {
                Point p = PointToScreen(e.GetPosition(this));
                MenuWanted?.Invoke(this, p);
                e.Handled = true;
            };
        }

        /// <summary>The poster with these programs on it: at the start, and again when the kind's list changes (1988A) or the programs were found.</summary>
        public void Fill(IReadOnlyList<InstalledProgram> players) => Content = Page(Desktop, players, p => ProgramWanted?.Invoke(this, p));

        /// <summary>The room's launcher page; also under a room in a window (2531A).</summary>
        /// <param name="players">Null while they are not known: the page then says nothing of them.</param>
        internal static UIElement Page(FeatureDesktop desktop, IReadOnlyList<InstalledProgram> players, Action<InstalledProgram> wanted)
        {
            Brush text = new SolidColorBrush(Color.FromRgb(0xf4, 0xf6, 0xfb));
            text.Freeze();

            var root = new Grid();
            StackPanel under = FeaturePoster.Fill(root, desktop.Kind);

            // the one line (2194B)
            var line = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Left };
            if (string.Equals(desktop.Kind, FeatureKinds.Web, StringComparison.OrdinalIgnoreCase))
            {
                // the pages cover the field once they are open; until the first one is added it says how
                if (desktop.Pages.Count == 0)
                    line.Children.Add(new TextBlock { Text = "No pages yet. Add one from the Web page menu on the bar, or right-click here.", Foreground = text, Opacity = 0.85, FontSize = Roda.Common.RodaFonts.LargeSize, TextWrapping = TextWrapping.Wrap, MaxWidth = 640 });
            }
            else if (players?.Count == 0 && HasList(desktop.Kind))
                line.Children.Add(new TextBlock { Text = string.Format(DisplayString.Translate("No program from the {0} list is installed on this PC."), DisplayString.Translate(FeatureKinds.DisplayName(desktop.Kind))), Foreground = text, Opacity = 0.85, FontSize = Roda.Common.RodaFonts.LargeSize, TextWrapping = TextWrapping.Wrap, MaxWidth = 640 });
            foreach (InstalledProgram p in players ?? Array.Empty<InstalledProgram>())
            {
                string name = DisplayString.Translate(p.Program.Name);   // out of Roda's own lists ("Media Player")
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                ImageSource icon = ProgramFinder.Icon(p, 32);
                if (icon != null) row.Children.Add(new Image { Source = icon, Width = 24, Height = 24, Margin = new Thickness(0, 0, 7, 0) });
                var label = new TextBlock { Text = name, FontSize = Roda.Common.RodaFonts.LargeSize, Foreground = text, VerticalAlignment = VerticalAlignment.Center };
                row.Children.Add(label);
                var b = new Button { Content = row, Padding = new Thickness(10, 6, 12, 6), Margin = new Thickness(-10, 0, 22, 0), Focusable = false, Cursor = Cursors.Hand, ToolTip = string.Format(DisplayString.Translate("Start {0}"), name) };
                b.SetResourceReference(FrameworkElement.StyleProperty, "RodaSegment");
                b.MouseEnter += (s, e) => label.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");   // the plate has the theme's colour, the poster does not
                b.MouseLeave += (s, e) => label.Foreground = text;
                AccessibleNames.Say(b, name);
                InstalledProgram captured = p;
                b.Click += (s, e) => wanted(captured);
                line.Children.Add(b);
            }
            under.Children.Add(line);
            return root;
        }

        /// <summary>The kinds with a list of programs today; the others have none to say anything about. Their page is
        /// the room's launcher.</summary>
        internal static bool HasList(string kind) =>
            string.Equals(kind, FeatureKinds.Media, StringComparison.OrdinalIgnoreCase)
            || string.Equals(kind, FeatureKinds.Ai, StringComparison.OrdinalIgnoreCase);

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
