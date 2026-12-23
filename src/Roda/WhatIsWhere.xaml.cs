// Roda addition (new file, 6 Dec 2026, 2012 2013). Licensed under the Apache License 2.0. Desktop build only.
// "What is where": a picture of Roda's screen with a numbered mark on each part, a line for each part, and the keys.
// Only parts that Roda has and that are switched on are shown, numbered in order. Parts Roda does not have yet (the
// Machines menu, 1930A; the launcher on Alt+Space, 1629B) get a line here when they are built.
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
using Roda.Common;
using Roda.Common.Localization;

namespace Roda
{
    public partial class WhatIsWhere : Window
    {
        private const double W = 1600, H = 900, MenuH = 36, BarH = 56, RailW = 72, StripW = 14;

        private static WhatIsWhere _open;

        private readonly Settings _settings;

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
            yield return new Part { Text = DisplayString.sWhatIsWhere_Programs, Shown = menuBar && _settings.EnableProgramsMenu, X = 96, Y = 62 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_Places, Shown = menuBar && _settings.EnablePlacesMenu, X = 156, Y = 62 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_Settings, Shown = menuBar && _settings.EnableSettingsMenu, X = 216, Y = 62 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_Desktop, Shown = menuBar, X = W / 2, Y = 62 };
#if RODAPE
            yield return new Part { Text = DisplayString.sWhatIsWhere_Stacks, Shown = menuBar, X = 452, Y = 62 };
#endif
            yield return new Part { Text = DisplayString.sWhatIsWhere_ScreenGrabber, Shown = menuBar && _settings.EnableScreenGrabber && _settings.EnableMenuExtraScreenGrab, X = 1262, Y = 62 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_Search, Shown = menuBar && _settings.EnableMenuExtraSearch, X = 1366, Y = 62 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_ActionCentre, Shown = menuBar && _settings.EnableMenuExtraActionCenter, X = 1570, Y = 62 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_AppBar, Shown = _settings.EnableAppBar, X = StripW + 34, Y = H / 2 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_RodaBar, Shown = _settings.EnableTaskbar, X = 560, Y = H - BarH - 26 };
            yield return new Part { Text = DisplayString.sWhatIsWhere_Overlay, Shown = desktop, X = 1240, Y = 420 };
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

        /// <summary>Roda's screen, drawn in the theme's colours: the menu bar at the top, the program panel's borderline at the
        /// left edge, the window bar at the bottom, the status panel's rail at the right, the desktop and one window. The desktop's navigation bar is left out on purpose
        /// (Erlend, 6 Dec 2026: he wants it out of Roda).</summary>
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
            // the menu bar's left side is icons only: the wheel, Programs (a grid), Files (a folder), Settings (a gear)
            Text(24, 6, "◎", text, 20, true);
            for (int i = 0; i < 4; i++) Rect(88 + (i % 2) * 11, 9 + (i / 2) * 11, 8, 8, muted, null, 1);
            Rect(146, 14, 22, 14, rise, text, 2);
            Rect(146, 10, 10, 5, rise, text, 1);
            Text(205, 5, "⚙", text, 20);
            Text(418, 7, "▤ Projects", text, 17);
            // the desktop button in the middle: an arrow at each end, the desktop's number on a coin, and the program in
            // front in a pill (2610C, 3160A)
            Text(W / 2 - 126, 3, "‹", muted, 24);
            Rect(W / 2 - 100, 5, 26, 26, accent, null, 13);
            Text(W / 2 - 92, 7, "1", back, 16, true);
            Rect(W / 2 - 68, 5, 150, 26, rise, null, 6);
            Text(W / 2 - 40, 7, "Documents", text, 16, true);
            Text(W / 2 + 92, 3, "›", muted, 24);
            Text(1250, 6, "📷", text, 17);
            Rect(1300, 6, 140, 24, rise, line, 4);
            Text(1310, 8, "Search", muted, 15);
            Text(1462, 7, "Sat 14:05", text, 17);
            Text(1560, 5, "☰", accent, 19);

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

            // the status panel's rail down the right edge, from the menu bar's line to the bottom edge, over the window bar's
            // end (2788B): icons stacked, the bell with its count, and power in the corner
            Rect(W - RailW, MenuH, RailW, H - MenuH, back);
            Rect(W - RailW, MenuH, 1, H - MenuH, line);
            for (int i = 0; i < 7; i++) Rect(W - RailW + 16, MenuH + 20 + i * 54, 40, 40, rise, line, 8);
            Rect(W - RailW + 16, H - 150, 40, 40, rise, accent, 8);
            Rect(W - RailW + 16, H - 96, 40, 40, rise, line, 8);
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
