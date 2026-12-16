using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Roda.Common;
using Roda.InfoStamp;

namespace Roda.DynamicDesktop.InfoStamp
{
    /// <summary>
    /// The stamp itself (2018B): the header on one line (2339B: the host name and the user), then the rows under small
    /// group headings (2335A), in four columns: the label, the value, a short figure set to the right ("27 %", "48 °C") and
    /// a thin bar (2332A, 2337A, 2338B). In the colours and font of the menu bar (RodaSurfaceBack at the theme's see-through
    /// step, MenuItemForeground, GlobalFontFamily), dark on the dark themes and light on the light ones. Yellow and red
    /// values as on W11PPI's panel (2016B), in shades that read on either.
    /// </summary>
    public sealed class InfoStampView : DecoBorder
    {
        private const double BarWidth = 70;

        private readonly Grid _table = new Grid();
        private readonly TextBlock _title = new TextBlock();
        private List<StampRow> _rows = new List<StampRow>();

        public InfoStampView()
        {
            SetResourceReference(BackgroundProperty, "RodaSurfaceBack");
            SetResourceReference(TextElement.ForegroundProperty, "MenuItemForeground");
            SetResourceReference(TextElement.FontFamilyProperty, "GlobalFontFamily");
            TextElement.SetFontSize(this, 13);
            BorderThickness = new Thickness(1);
            CornerRadius = new CornerRadius(6);
            Padding = new Thickness(12, 8, 12, 9);
            SnapsToDevicePixels = true;
            UseLayoutRounding = true;

            _title.FontSize = 18;
            _title.FontWeight = FontWeights.SemiBold;
            _title.Margin = new Thickness(0, 0, 0, 2);
            _table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var stack = new StackPanel();
            stack.Children.Add(_title);
            stack.Children.Add(_table);
            Child = stack;
        }

        public IReadOnlyList<StampRow> Rows => _rows;

        public string Title => _title.Text;

        public void Show(string title, IEnumerable<StampRow> rows)
        {
            _rows = rows.ToList();
            _title.Text = title ?? "";
            bool light = IsLightBackground();
            BorderBrush = new SolidColorBrush(light ? Color.FromArgb(0x1F, 0, 0, 0) : Color.FromArgb(0x1F, 0xFF, 0xFF, 0xFF));
            Brush rule = new SolidColorBrush(light ? Color.FromArgb(0x26, 0, 0, 0) : Color.FromArgb(0x26, 0xFF, 0xFF, 0xFF));
            Brush track = new SolidColorBrush(light ? Color.FromArgb(0x22, 0, 0, 0) : Color.FromArgb(0x2A, 0xFF, 0xFF, 0xFF));
            bool anyBar = _rows.Any(r => r.BarValue.HasValue);
            _table.ColumnDefinitions[3].Width = anyBar ? new GridLength(BarWidth + 8) : new GridLength(0);

            _table.Children.Clear();
            _table.RowDefinitions.Clear();
            string group = null;
            int line = 0;
            foreach (StampRow r in _rows)
            {
                // 2335A: a small heading where a group starts
                if (!string.IsNullOrEmpty(r.Group) && r.Group != group)
                {
                    group = r.Group;
                    _table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    var heading = new Border
                    {
                        BorderBrush = rule,
                        BorderThickness = new Thickness(0, 0, 0, 1),
                        Margin = new Thickness(0, line == 0 ? 4 : 8, 0, 2),
                        Child = new TextBlock { Text = group.ToUpperInvariant(), FontSize = 10.5, FontFamily = Roda.Common.RodaFonts.Small, Opacity = 0.55, Margin = new Thickness(0, 0, 0, 1) },
                    };
                    Grid.SetRow(heading, line);
                    Grid.SetColumnSpan(heading, 4);
                    _table.Children.Add(heading);
                    line++;
                }

                _table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var label = new TextBlock { Text = r.Label, Opacity = 0.65, Margin = new Thickness(r.Sub ? 12 : 0, 0, 12, 0), Tag = r };
                var value = new TextBlock { Text = r.Value, FontWeight = FontWeights.SemiBold, Tag = r };
                Brush level = LevelBrush(r.Level, light);
                if (level != null) value.Foreground = level;
                Grid.SetRow(label, line);
                Grid.SetRow(value, line);
                Grid.SetColumn(value, 1);
                _table.Children.Add(label);
                _table.Children.Add(value);

                bool hasFigure = !string.IsNullOrEmpty(r.Figure), hasBar = r.BarValue.HasValue;
                if (!hasFigure && !hasBar) Grid.SetColumnSpan(value, 3);
                if (hasFigure)
                {
                    var figure = new TextBlock
                    {
                        Text = r.Figure,
                        FontWeight = FontWeights.SemiBold,
                        TextAlignment = TextAlignment.Right,
                        MinWidth = 40,
                        Margin = new Thickness(10, 0, 0, 0),
                        Tag = r,
                    };
                    Typography.SetNumeralAlignment(figure, FontNumeralAlignment.Tabular);
                    if (level != null) figure.Foreground = level;
                    Grid.SetRow(figure, line);
                    Grid.SetColumn(figure, 2);
                    _table.Children.Add(figure);
                }
                if (hasBar)
                {
                    FrameworkElement bar = Bar(r, track, light);
                    Grid.SetRow(bar, line);
                    Grid.SetColumn(bar, 3);
                    _table.Children.Add(bar);
                }
                line++;
            }
        }

        /// <summary>A thin bar: blue for how full or busy, warm for heat; yellow or red when the row is.</summary>
        private static FrameworkElement Bar(StampRow r, Brush track, bool light)
        {
            double v = Math.Max(0, Math.Min(1, r.BarValue ?? 0));
            Color fill = r.Level == StampLevel.Bad ? (light ? Color.FromRgb(0xC0, 0x26, 0x1B) : Color.FromRgb(0xFF, 0x6E, 0x64))
                : r.Level == StampLevel.Warn ? (light ? Color.FromRgb(0xB8, 0x7A, 0x10) : Color.FromRgb(0xFF, 0xC4, 0x5A))
                : r.Bar == StampBar.Heat ? (light ? Color.FromRgb(0xC0, 0x6A, 0x2E) : Color.FromRgb(0xE8, 0xB4, 0x8F))
                : (light ? Color.FromRgb(0x2E, 0x6D, 0xB4) : Color.FromRgb(0x8F, 0xB8, 0xE8));
            var outer = new Border
            {
                Width = BarWidth,
                Height = 5,
                CornerRadius = new CornerRadius(2.5),
                Background = track,
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center,
                HorizontalAlignment = HorizontalAlignment.Left,
                Tag = r,
            };
            outer.Child = new Border
            {
                Width = Math.Round(BarWidth * v),
                CornerRadius = new CornerRadius(2.5),
                Background = new SolidColorBrush(fill),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            return outer;
        }

        /// <summary>The row under a point in this view's coordinates, or null (a heading is no row).</summary>
        public StampRow RowAt(Point p)
        {
            foreach (FrameworkElement e in _table.Children.OfType<FrameworkElement>())
            {
                if (!(e.Tag is StampRow row)) continue;
                Point topLeft = e.TranslatePoint(new Point(0, 0), this);
                if (p.Y >= topLeft.Y && p.Y < topLeft.Y + e.ActualHeight) return row;
            }
            return null;
        }

        /// <summary>The whole stamp as text, one line a row, under its group headings, for "Copy all".</summary>
        public string AsText()
        {
            var lines = new List<string> { Title };
            string group = null;
            foreach (StampRow r in _rows)
            {
                if (!string.IsNullOrEmpty(r.Group) && r.Group != group)
                {
                    group = r.Group;
                    lines.Add("");
                    lines.Add(group);
                }
                lines.Add(((r.Sub ? "  " : "") + (r.Label ?? "")).PadRight(20) + r.CopyText);
            }
            return string.Join(Environment.NewLine, lines);
        }

        private bool IsLightBackground()
        {
            Brush b = TryFindResource("RodaSurfaceBack") as Brush;
            Color c = b is SolidColorBrush s ? s.Color
                : b is GradientBrush g && g.GradientStops.Count > 0 ? g.GradientStops[0].Color
                : Colors.Black;
            return (0.299 * c.R + 0.587 * c.G + 0.114 * c.B) > 140;
        }

        private static Brush LevelBrush(StampLevel level, bool light)
        {
            switch (level)
            {
                case StampLevel.Warn: return new SolidColorBrush(light ? Color.FromRgb(0x9A, 0x5B, 0x00) : Color.FromRgb(0xFF, 0xC4, 0x5A));
                case StampLevel.Bad: return new SolidColorBrush(light ? Color.FromRgb(0xC0, 0x26, 0x1B) : Color.FromRgb(0xFF, 0x6E, 0x64));
                default: return null;
            }
        }
    }
}
