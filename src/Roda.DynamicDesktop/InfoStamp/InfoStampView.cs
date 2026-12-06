using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Roda.InfoStamp;

namespace Roda.DynamicDesktop.InfoStamp
{
    /// <summary>
    /// The stamp itself (2018B): the host name as the title, then a label and a value on each line, in the colours and
    /// font of the menu bar (RodaSurfaceBack at the theme's see-through step, MenuItemForeground, GlobalFontFamily), dark
    /// on the dark themes and light on the light ones. Yellow and red values as on W11PPI's panel (2016B), in shades that
    /// read on either.
    /// </summary>
    public sealed class InfoStampView : Border
    {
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
            _title.Margin = new Thickness(0, 0, 0, 4);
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

            _table.Children.Clear();
            _table.RowDefinitions.Clear();
            for (int i = 0; i < _rows.Count; i++)
            {
                StampRow r = _rows[i];
                _table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var label = new TextBlock { Text = r.Label, Opacity = 0.65, Margin = new Thickness(0, 0, 12, 0), Tag = r };
                var value = new TextBlock { Text = r.Value, FontWeight = FontWeights.SemiBold, Tag = r };
                Brush level = LevelBrush(r.Level, light);
                if (level != null) value.Foreground = level;
                Grid.SetRow(label, i);
                Grid.SetRow(value, i);
                Grid.SetColumn(value, 1);
                _table.Children.Add(label);
                _table.Children.Add(value);
            }
        }

        /// <summary>The row under a point in this view's coordinates, or null.</summary>
        public StampRow RowAt(Point p)
        {
            foreach (FrameworkElement e in _table.Children.OfType<FrameworkElement>())
            {
                Point topLeft = e.TranslatePoint(new Point(0, 0), this);
                if (p.Y >= topLeft.Y && p.Y < topLeft.Y + e.ActualHeight) return e.Tag as StampRow;
            }
            return null;
        }

        /// <summary>The whole stamp as text, one line a row, for "Copy all".</summary>
        public string AsText()
        {
            var lines = new List<string> { Title };
            lines.AddRange(_rows.Select(r => (r.Label ?? "").PadRight(20) + r.Value));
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
