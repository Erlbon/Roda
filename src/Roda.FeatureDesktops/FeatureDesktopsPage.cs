// Roda addition (new file, 7 Dec 2026, 1960C, 2165A, 2166A, 2150B). Licensed under the Apache License 2.0.
// The "Feature desktops" page of Roda Settings: the screens drawn to scale as they stand, as in Windows' display
// settings, each with its number, name and what it is now. Click one; under the drawing come its tick, kind, layout,
// the hide tick and the kind's list. The main screen and a last free screen cannot be ticked, and say why. Every change
// takes effect at once, as every other line in Roda Settings (2166A). Built in code; Roda Settings adds it as a tab.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.FeatureDesktops
{
    public sealed class FeatureDesktopsPage : StackPanel
    {
        private const double DrawingWidth = 470, DrawingHeight = 170;

        private readonly FeatureDesktopHost _host;
        private readonly Style _header;
        private readonly Canvas _drawing = new Canvas { Width = DrawingWidth, Height = DrawingHeight, Margin = new Thickness(5, 6, 5, 10), HorizontalAlignment = HorizontalAlignment.Left };
        private readonly StackPanel _details = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(5, 0, 5, 0) };
        private string _picked;   // the picked screen's monitor id
        private bool _filling;

        public FeatureDesktopsPage(FeatureDesktopHost host, Style groupHeader)
        {
            _host = host;
            _header = groupHeader;
            Orientation = Orientation.Vertical;

            Children.Add(new TextBlock { Text = "Feature desktops", Style = _header });
            Children.Add(new TextBlock
            {
                Text = "A feature desktop gives a whole screen to one kind of program, with a bar of its own, and keeps other windows off it. Click a screen to choose what it is.",
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(5, 0, 5, 0),
                MaxWidth = DrawingWidth,   // the settings window is only about as wide as the drawing
                HorizontalAlignment = HorizontalAlignment.Left,
            });
            Children.Add(_drawing);
            Children.Add(_details);

            Loaded += (s, e) => { _host.Changed += OnChanged; _host.DesktopsChanged += OnChanged; Fill(); };
            Unloaded += (s, e) => { _host.Changed -= OnChanged; _host.DesktopsChanged -= OnChanged; };
        }

        private void OnChanged(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(Fill));

        private void Fill()
        {
            if (_filling) return;
            _filling = true;
            try
            {
                IReadOnlyList<FeatureDesktopHost.PageScreen> screens = _host.PageScreens();
                if (_picked == null || !screens.Any(s => s.MonitorId == _picked))
                    _picked = (screens.FirstOrDefault(s => s.Desktop != null) ?? screens.FirstOrDefault(s => !s.IsMain) ?? screens.FirstOrDefault())?.MonitorId;
                Draw(screens);
                Details(screens.FirstOrDefault(s => s.MonitorId == _picked));
            }
            finally { _filling = false; }
        }

        private Brush Res(string key, Brush fallback) => TryFindResource(key) as Brush ?? fallback;

        /// <summary>The screens to scale, as they stand; the picked one outlined in blue, feature screens tinted.</summary>
        private void Draw(IReadOnlyList<FeatureDesktopHost.PageScreen> screens)
        {
            _drawing.Children.Clear();
            if (screens.Count == 0) return;
            int left = screens.Min(s => s.Bounds.Left), top = screens.Min(s => s.Bounds.Top);
            int right = screens.Max(s => s.Bounds.Right), bottom = screens.Max(s => s.Bounds.Bottom);
            double scale = Math.Min((DrawingWidth - 4) / Math.Max(1, right - left), (DrawingHeight - 4) / Math.Max(1, bottom - top));
            double offX = (DrawingWidth - (right - left) * scale) / 2, offY = (DrawingHeight - (bottom - top) * scale) / 2;

            var lit = new SolidColorBrush(Color.FromRgb(0x6f, 0xb3, 0xff));
            var feature = new SolidColorBrush(Color.FromRgb(0x16, 0x20, 0x3a));
            var plain = new SolidColorBrush(Color.FromRgb(0x2a, 0x2a, 0x2a));
            var line = new SolidColorBrush(Color.FromRgb(0x55, 0x55, 0x55));

            foreach (FeatureDesktopHost.PageScreen s in screens)
            {
                bool picked = s.MonitorId == _picked;
                string what = s.Desktop != null
                    ? FeatureKinds.DisplayName(s.Desktop.Kind) + " · " + LayoutName(s.Desktop.Layout)
                    : s.IsMain ? "Main screen" : "Ordinary";
                var text = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                text.Children.Add(new TextBlock { Text = s.Number + " · " + s.Name, Foreground = Brushes.White, FontSize = 12, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                text.Children.Add(new TextBlock { Text = what, Foreground = new SolidColorBrush(Color.FromRgb(0x9a, 0xa6, 0xc4)), FontSize = 11, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
                var box = new Border
                {
                    Width = Math.Max(20, s.Bounds.Width * scale - 3),
                    Height = Math.Max(14, s.Bounds.Height * scale - 3),
                    Background = s.Desktop != null ? feature : plain,
                    BorderBrush = picked ? lit : line,
                    BorderThickness = new Thickness(2),
                    CornerRadius = new CornerRadius(3),
                    Child = text,
                    Cursor = Cursors.Hand,
                    ToolTip = s.Name + ", " + s.Bounds.Width + "×" + s.Bounds.Height,
                };
                string id = s.MonitorId;
                box.MouseLeftButtonUp += (o, e) => { _picked = id; Fill(); };
                Canvas.SetLeft(box, offX + (s.Bounds.Left - left) * scale + 1);
                Canvas.SetTop(box, offY + (s.Bounds.Top - top) * scale + 1);
                _drawing.Children.Add(box);
            }
        }

        private static string LayoutName(FeatureLayout l) => l switch
        {
            FeatureLayout.Grid => "Grid",
            FeatureLayout.LargeWithStrip => "One large with a strip",
            _ => "The one in front fills it",
        };

        private static StackPanel Row(string label, UIElement value)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 3, 0, 3) };
            row.Children.Add(new TextBlock { Text = label, Width = 120, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(value);
            return row;
        }

        /// <summary>The picked screen's lines.</summary>
        private void Details(FeatureDesktopHost.PageScreen s)
        {
            _details.Children.Clear();
            if (s == null) return;
            _details.Children.Add(new TextBlock { Text = "Screen " + s.Number + ", " + s.Name, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 0, 0, 4) });

            FeatureDesktop d = s.Desktop;
            var tick = new CheckBox { Content = new Label { Content = "A feature desktop", Padding = new Thickness(2, 0, 0, 0) }, IsChecked = d != null, IsEnabled = d != null || s.WhyNot == null, VerticalAlignment = VerticalAlignment.Center };
            var tickRow = new StackPanel { Orientation = Orientation.Horizontal };
            tickRow.Children.Add(tick);
            if (d == null && s.WhyNot != null)
                tickRow.Children.Add(new TextBlock { Text = "(" + s.WhyNot + ")", Opacity = 0.7, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center });
            _details.Children.Add(tickRow);
            string device = s.DeviceName, monitor = s.MonitorId;
            tick.Click += (o, e) =>
            {
                // 2166A: at once
                if (tick.IsChecked == true) _host.Make(device, FeatureKinds.Media);
                else _host.Unmake(monitor);
                Fill();
            };

            var kind = new ComboBox { Width = 220, IsEnabled = d != null };
            foreach (string k in FeatureDesktopHost.AllKinds)
            {
                bool built = FeatureDesktopHost.IsBuilt(k);
                kind.Items.Add(new ComboBoxItem { Content = FeatureKinds.DisplayName(k) + (built ? "" : " (later)"), Tag = k, IsEnabled = built });
            }
            kind.SelectedIndex = Math.Max(0, FeatureDesktopHost.AllKinds.ToList().IndexOf(d?.Kind ?? FeatureKinds.Media));
            _details.Children.Add(Row("Kind", kind));

            var layout = new ComboBox { Width = 220, IsEnabled = d != null };
            foreach (FeatureLayout l in new[] { FeatureLayout.Front, FeatureLayout.Grid, FeatureLayout.LargeWithStrip })
                layout.Items.Add(new ComboBoxItem { Content = LayoutName(l), Tag = l });
            layout.SelectedIndex = (int)(d?.Layout ?? FeatureKinds.DefaultLayout(FeatureKinds.Media));
            layout.SelectionChanged += (o, e) =>
            {
                if (_filling || d == null || !(layout.SelectedItem is ComboBoxItem item)) return;
                _host.SetLayout(d, (FeatureLayout)item.Tag);
            };
            _details.Children.Add(Row("Layout", layout));

            var hide = new CheckBox { Content = new Label { Content = "Hide them here", Padding = new Thickness(2, 0, 0, 0) }, IsChecked = d?.HideBars == true, IsEnabled = d != null };
            hide.Click += (o, e) => { if (d != null) _host.SetHideBars(d, hide.IsChecked == true); };
            _details.Children.Add(Row("Roda's bars", hide));

            // the kind's list (2150B: a program that is not installed is greyed)
            IReadOnlyList<KindProgram> list = KindPrograms.Media;
            IReadOnlyList<InstalledProgram> installed = ProgramFinder.Installed(list);
            var programs = new Expander
            {
                Header = "The Media list (" + list.Count + " programs, " + installed.Count + " installed)",
                IsExpanded = false,
            };
            var names = new WrapPanel { MaxWidth = 470, Margin = new Thickness(4, 4, 0, 0) };
            foreach (KindProgram p in list)
            {
                bool here = installed.Any(i => i.Program == p);
                names.Children.Add(new TextBlock { Text = p.Name, Margin = new Thickness(0, 0, 14, 3), Opacity = here ? 1 : 0.45, ToolTip = here ? "Installed" : "Not installed on this PC" });
            }
            programs.Content = names;
            _details.Children.Add(Row("Programs", programs));
            _details.Children.Add(new TextBlock
            {
                Text = "Changing the list comes later. Kinds other than Media come in later builds.",
                Opacity = 0.65,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = DrawingWidth,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 8, 0, 0),
            });
        }
    }
}
