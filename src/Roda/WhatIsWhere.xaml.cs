// Roda addition (new file, 6 Dec 2026, 2012 2013). Licensed under the Apache License 2.0. Desktop build only.
// "What is where": a picture of Roda's screen with a numbered mark on each part, a line for each part, and the keys.
// Only parts that are switched on are shown, numbered in order.
// The picture is drawn here in the theme's own colours (so it matches the theme Roda shows); a screenshot of a running
// Roda can replace DrawScreen later, keeping the marks' places (Part.X, Part.Y on a 1600 x 900 screen).
// The keys come from HotKeyManager.Listed: the keys Roda holds right now, each described where it is registered.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;
using Roda.MenuBar;

namespace Roda
{
    public partial class WhatIsWhere : Window
    {
        private const double W = 1600, H = 900, MenuH = 36, BarH = 56, RailW = 72, StripW = 14;

        private static WhatIsWhere _open;

        private readonly Settings _settings;
        private readonly List<(string Id, string Name)> _menus;   // the menu bar's left side, after the Roda menu

        /// <summary>Opens the window, or brings the open one to the front.</summary>
        public static void ShowOne(Settings settings)
        {
            if (_open != null)
            {
                _open.Activate();
                return;
            }
            _open = new WhatIsWhere(settings);
            _open.Closed += (s, e) => _open = null;
            _open.Show();
            _open.Activate();
        }

        private WhatIsWhere(Settings settings)
        {
            _settings = settings;
            _menus = MenuBarItemSwitches.Menus(settings);
            InitializeComponent();
            this.KeepInWorkArea();

            double screenHeight = SystemParameters.WorkArea.Height;
            scroller.MaxHeight = Math.Max(300, screenHeight - 140);

            var parts = Parts().Where(p => p.Shown).ToList();
            DrawScreen();
            for (int i = 0; i < parts.Count; i++)
            {
                DrawMark(parts[i], i + 1);
                AddLine(parts[i], i + 1);
            }

            FillKeys();
            HotKeyManager.ListedChanged += OnKeysChanged;
            Closed += (s, e) => HotKeyManager.ListedChanged -= OnKeysChanged;
        }

        #region The parts

        private sealed class Part
        {
            public string Text;
            public bool Shown;
            public double X, Y;   // where the mark goes, on a 1600 x 900 screen
        }

        private IEnumerable<Part> Parts()
        {
            bool menuBar = _settings.EnableMenuBar;
            bool desktop = _settings.EnableDesktop;
            yield return new Part { Text = DisplayString.sWhatIsWhere_RodaMenu, Shown = menuBar, X = 36, Y = 62 };
            for (int i = 0; i < _menus.Count; i++) yield return new Part { Text = TextOf(_menus[i]), Shown = menuBar, X = MenuX(i), Y = 62 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_Desktop, Shown = menuBar, X = W / 2, Y = 62 };
            yield return Tool(BarObject.Search, DisplayString.sWhatIsWhere_Search, menuBar && SearchOn);
            yield return Tool(BarObject.Camera, DisplayString.sWhatIsWhere_ScreenGrabber, menuBar && CameraOn);
            yield return new Part { Text = DisplayString.sWhatIsWhere_ActionCentre, Shown = menuBar && Placements.PanelOn(_settings), X = W - RailW - 26, Y = H - 212 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_AppBar, Shown = _settings.EnableAppBar, X = StripW + 34, Y = H / 2 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_RodaBar, Shown = _settings.EnableTaskbar, X = 560, Y = H - BarH - 26 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_Overlay, Shown = desktop, X = 1240, Y = 420 };
        }

        private static string TextOf((string Id, string Name) menu)
        {
            switch (menu.Id)
            {
                case MenuBarItemOrder.Programs: return DisplayString.sWhatIsWhere_Programs;
                case MenuBarItemOrder.Places: return DisplayString.sWhatIsWhere_Places;
                case MenuBarItemOrder.Machines: return DisplayString.sWhatIsWhere_Machines;
                case MenuBarItemOrder.Tasks: return DisplayString.sWhatIsWhere_Tasks;
                case MenuBarItemOrder.SettingsMenu: return DisplayString.sWhatIsWhere_Settings;
                default: return menu.Name;
            }
        }

        private static double MenuX(int menu) => 96 + menu * 60;

        private bool SearchOn => _settings.EnableMenuExtraSearch;
        private bool CameraOn => _settings.EnableScreenGrabber && _settings.EnableMenuExtraScreenGrab;

        /// <summary>The middle of the search's or the camera's icon: on the rail, or on the menu bar once it is moved there or the
        /// status panel is off.</summary>
        private Point PlaceOf(BarObject o)
        {
            bool search = o == BarObject.Search;
            return Placements.InPanel(_settings, o) ? new Point(W - RailW / 2, MenuH + 40 + (search ? 4 : 5) * 54) : new Point(search ? 1460 : 1400, MenuH / 2);
        }

        private Part Tool(BarObject o, string text, bool shown)
        {
            Point at = PlaceOf(o);
            return Placements.InPanel(_settings, o)
                ? new Part { Text = text, Shown = shown, X = W - RailW - 26, Y = at.Y }
                : new Part { Text = text, Shown = shown, X = at.X, Y = 62 };
        }

        private void AddLine(Part part, int number)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var mark = Mark(number, 22);
            mark.Margin = new Thickness(0, 0, 10, 0);
            mark.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(mark, Dock.Left);
            row.Children.Add(mark);
            row.Children.Add(new TextBlock { Text = part.Text, Style = (Style)FindResource("WhereText") });
            pnlParts.Children.Add(row);
        }

        #endregion

        #region The picture

        private Brush B(string key, string fallback)
        {
            if (TryFindResource(key) is Brush brush) return brush;
            return (Brush)new BrushConverter().ConvertFromString(fallback);
        }

        private void Rect(double x, double y, double w, double h, Brush fill, Brush stroke = null, double radius = 0)
        {
            var r = new Rectangle { Width = w, Height = h, Fill = fill, RadiusX = radius, RadiusY = radius };
            if (stroke != null) { r.Stroke = stroke; r.StrokeThickness = 1.5; }
            Canvas.SetLeft(r, x);
            Canvas.SetTop(r, y);
            cvsPicture.Children.Add(r);
        }

        private void Text(double x, double y, string text, Brush brush, double size = 17, bool bold = false)
        {
            var t = new TextBlock { Text = text, Foreground = brush, FontSize = size, FontFamily = Roda.Common.RodaFonts.Text };
            if (bold) t.FontWeight = FontWeights.SemiBold;
            Canvas.SetLeft(t, x);
            Canvas.SetTop(t, y);
            cvsPicture.Children.Add(t);
        }

        private void IconAt(Point middle, FrameworkElement icon)
        {
            const double size = 22;
            var box = new Viewbox { Child = icon, Width = size, Height = size };
            Canvas.SetLeft(box, middle.X - size / 2);
            Canvas.SetTop(box, middle.Y - size / 2);
            cvsPicture.Children.Add(box);
        }

        /// <summary>Roda's screen, drawn in the theme's colours: the menu bar at the top, the program panel's borderline at the
        /// left edge, the window bar at the bottom, the status panel's rail at the right with the time above it, the desktop and one window. The desktop's navigation bar is left out on purpose
        /// (the owner, 6 Dec 2026: he wants it out of Roda).</summary>
        private void DrawScreen()
        {
            Brush back = B("RodaBarBack", "#FF12171F");
            Brush line = B("RodaBarLine", "#FF313B4F");
            Brush rise = B("RodaBarRise", "#FF1E2535");
            Brush active = B("RodaBarActive", "#FF2A3448");
            Brush text = B("RodaBarText", "#FFD8DDE6");
            Brush muted = B("RodaBarMuted", "#FF8A93A5");
            Brush accent = B("RodaBarAmber", "#FFE8A33D");

            // the desktop
            var sky = new LinearGradientBrush((Color)ColorConverter.ConvertFromString("#FF2B2A35"), (Color)ColorConverter.ConvertFromString("#FF0E0F14"), 90);
            Rect(0, 0, W, H, sky);

            // a window
            Rect(430, 140, 560, 380, rise, line, 6);
            Rect(430, 140, 560, 34, active, null, 6);
            Text(446, 145, "Documents", text, 16);

            // the menu bar
            Rect(0, 0, W, MenuH, back);
            Rect(0, MenuH - 1, W, 1, line);
            // the menu bar's left side is icons only: the wheel, then the menus that are on
            IconAt(new Point(36, MenuH / 2), new WheelMark("RodaBarText"));
            for (int i = 0; i < _menus.Count; i++) IconAt(new Point(MenuX(i), MenuH / 2), MenuBarItemSwitches.MenuIcon(_menus[i].Id));
            // the desktop button in the middle: an arrow at each end, the desktop's number on a coin, and the program in
            // front in a pill (2610C, 3160A)
            Text(W / 2 - 126, 3, "‹", muted, 24);
            Rect(W / 2 - 100, 5, 26, 26, accent, null, 13);
            Text(W / 2 - 92, 7, "1", back, 16, true);
            Rect(W / 2 - 68, 5, 150, 26, rise, null, 6);
            Text(W / 2 - 40, 7, "Documents", text, 16, true);
            Text(W / 2 + 92, 3, "›", muted, 24);

            // the program panel's borderline: a thin strip at the left edge with a tab on it (3935A)
            Rect(0, MenuH, StripW, H - MenuH - BarH, back);
            Rect(StripW - 1, MenuH, 1, H - MenuH - BarH, line);
            Rect(0, H / 2 - 28, StripW - 2, 56, accent, null, 4);

            // the window bar
            Rect(0, H - BarH, W, BarH, back);
            Rect(0, H - BarH, W, 1, line);
            string[] windows = { "Documents", "Mail", "Terminal" };
            for (int i = 0; i < windows.Length; i++)
            {
                Rect(30 + i * 190, H - BarH + 9, 176, 38, i == 0 ? active : rise, i == 0 ? accent : line, 6);
                Text(44 + i * 190, H - BarH + 16, windows[i], text, 16);
            }

            if (Placements.PanelOn(_settings))
            {
                // the status panel's rail down the right edge, from the menu bar's line to the bottom edge, over the window bar's
                // end (2788B): icons stacked, the bell with its count, and power in the corner; the time stands above it (2950)
                Rect(W - RailW, MenuH, RailW, H - MenuH, back);
                Rect(W - RailW, MenuH, 1, H - MenuH, line);
                for (int i = 0; i < 7; i++) Rect(W - RailW + 16, MenuH + 20 + i * 54, 40, 40, rise, line, 8);
                Rect(W - RailW + 16, H - 150, 40, 40, rise, accent, 8);
                Rect(W - RailW + 16, H - 96, 40, 40, rise, line, 8);
                Rect(W - RailW, 0, 1, MenuH, line);
                Text(W - RailW + 15, 7, "14:05", text, 17);
            }
            if (SearchOn) IconAt(PlaceOf(BarObject.Search), BarObjectUi.CreateIcon(BarObject.Search, 22, "RodaBarText"));
            if (CameraOn) IconAt(PlaceOf(BarObject.Camera), BarObjectUi.CreateIcon(BarObject.Camera, 22, "RodaBarText"));
        }

        private void DrawMark(Part part, int number)
        {
            var mark = Mark(number, 40);
            Canvas.SetLeft(mark, part.X - 20);
            Canvas.SetTop(mark, part.Y - 20);
            cvsPicture.Children.Add(mark);
        }

        /// <summary>A numbered mark: an amber circle with a dark number, the same in the picture and the lines.</summary>
        private static FrameworkElement Mark(int number, double size)
        {
            var grid = new Grid { Width = size, Height = size };
            grid.Children.Add(new Ellipse
            {
                Fill = new SolidColorBrush(Color.FromRgb(0xE8, 0xA3, 0x3D)),
                Stroke = Brushes.White,
                StrokeThickness = size / 14
            });
            grid.Children.Add(new TextBlock
            {
                Text = number.ToString(),
                Foreground = new SolidColorBrush(Color.FromRgb(0x12, 0x17, 0x1F)),
                FontWeight = FontWeights.Bold,
                FontSize = size * 0.5,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            return grid;
        }

        #endregion

        #region The keys (2013)

        private void OnKeysChanged(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(FillKeys));

        private void FillKeys()
        {
            pnlKeys.Children.Clear();
            var keys = HotKeyManager.Listed;

            // A key Roda holds through one service and tries again through another (Win+S as the shell) is shown once,
            // as held; the same key and description twice (the Win key's left and right) once.
            var held = new HashSet<string>(keys.Where(k => k.IsRegistered).Select(k => k.Text));
            var seen = new HashSet<string>();
            int shown = 0;
            foreach (HotKey key in keys)
            {
                string text = key.Text;
                if (!key.IsRegistered && held.Contains(text)) continue;
                if (!seen.Add(text + "|" + key.Description)) continue;

                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 4) };
                var keysText = new TextBlock { Text = text, Style = (Style)FindResource("WhereText"), FontWeight = FontWeights.SemiBold, Width = 150 };
                DockPanel.SetDock(keysText, Dock.Left);
                row.Children.Add(keysText);
                string what = key.IsRegistered ? key.Description : key.Description + " (" + DisplayString.sWhatIsWhere_Taken + ")";
                var whatText = new TextBlock { Text = what, Style = (Style)FindResource("WhereText") };
                if (!key.IsRegistered) whatText.Opacity = 0.6;
                row.Children.Add(whatText);
                pnlKeys.Children.Add(row);
                shown++;
            }

            if (shown == 0)
            {
                pnlKeys.Children.Add(new TextBlock { Text = DisplayString.sWhatIsWhere_NoKeys, Style = (Style)FindResource("WhereText") });
            }
        }

        #endregion

        private void btnClose_Click(object sender, RoutedEventArgs e) => Close();

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
            {
                try { DragMove(); } catch (InvalidOperationException) { }
            }
        }
    }
}
