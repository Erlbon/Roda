// Roda addition (new file, 12 Dec 2026; card 2751A, Erlend's answer A of 12 Dec 2026 and the placement he picked from the
// mockups: "A, on the bar"). Licensed under the Apache License 2.0.
// The Code room's quota strip, drawn on the right of the room's bar, before the layout button:
//   5 h  [bar] 45%      (two rows beneath each other, 12 Dec 2026: Erlend, "make the 5h and weekly quota stand
//   Week [bar] 27%       beneath each other. We can spend two lines on each bar"; dim, with "read 3 h ago" to the
//                        right of both rows, when the reading is old)
//   Quota unknown        (dim, when there is no reading)
// The hover box carries the label, the reset times and the age. Its own class so the drawing can be rendered and
// looked at without a bar (the roda-quota-strip scratch harness).

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Roda.FeatureDesktops
{
    public sealed class QuotaStrip : Grid
    {
        private static readonly Brush Track = Frozen(Color.FromArgb(0x40, 0x9A, 0xA8, 0xC7));
        private static readonly Brush Fill = Frozen(Color.FromRgb(0x8A, 0xB4, 0xF8));
        private static readonly Brush High = Frozen(Color.FromRgb(0xF2, 0xB8, 0x4B));   // 80% and over, as the jobs' limit example

        private const double TextSize = 10.5, BarWidth = 40, BarHeight = 5;   // two rows of about 13 px fit the 30 px bar

        private string _shown;

        public QuotaStrip()
        {
            VerticalAlignment = VerticalAlignment.Center;
            Margin = new Thickness(0, 0, 10, 0);
            Background = Brushes.Transparent;   // the whole strip, bars included, takes the hover
            Visibility = Visibility.Collapsed;
        }

        private static Brush Frozen(Color c)
        {
            var b = new SolidColorBrush(c);
            b.Freeze();
            return b;
        }

        /// <summary>Draws the strip; null hides it. Left alone when nothing changed, so an open hover box stays open.</summary>
        public void Show(BarQuota q)
        {
            if (q == null)
            {
                Visibility = Visibility.Collapsed;
                _shown = null;
                return;
            }
            Visibility = Visibility.Visible;
            if (q.Key == _shown) return;
            _shown = q.Key;
            Children.Clear();
            RowDefinitions.Clear();
            ColumnDefinitions.Clear();

            // One block per quota: Claude's, then each of agy's model groups that has a reading (card 3006A).
            var blocks = new List<BarQuota> { q };
            blocks.AddRange(q.More);
            var box = new StackPanel();
            for (int b = 0; b < blocks.Count; b++)
            {
                ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                Grid block = Block(blocks[b]);
                if (b > 0) block.Margin = new Thickness(12, 0, 0, 0);
                Grid.SetColumn(block, b);
                Children.Add(block);

                if (b > 0) box.Children.Add(new TextBlock { Height = 6 });
                for (int i = 0; i < blocks[b].Lines.Count; i++)
                    box.Children.Add(new TextBlock { Text = blocks[b].Lines[i], FontWeight = i == 0 ? FontWeights.SemiBold : FontWeights.Normal, Opacity = i == 0 ? 1 : 0.85 });
            }
            ToolTip = new ToolTip { Content = box };
            ToolTipService.SetShowDuration(this, int.MaxValue);
        }

        /// <summary>One quota as drawn before: (title,) then one row per window, beneath each other: name, bar, percent;
        /// the bars line up. The age note, when there is one, stands to the right of both rows.</summary>
        private static Grid Block(BarQuota q)
        {
            var g = new Grid { Opacity = q.Dim || q.Unknown ? 0.55 : 1 };
            int first = 0;
            if (q.Title != null)
            {
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var title = Text(q.Title, 6);
                title.FontWeight = FontWeights.SemiBold;
                Place(g, title, 0, 0);
                first = 1;
            }
            if (q.Unknown) { Place(g, Text("Quota unknown", 0), 0, first); return g; }

            for (int c = 0; c < 4; c++) g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            int row = 0;
            foreach (BarQuotaWindow w in q.Windows)
            {
                g.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                Place(g, Text(w.Name, 5), row, first);
                var track = new Border { Width = BarWidth, Height = BarHeight, CornerRadius = new CornerRadius(BarHeight / 2), Background = Track, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) };
                if (w.Percent != null)
                {
                    double p = Math.Max(0, Math.Min(100, w.Percent.Value));
                    track.Child = new Border { Width = BarWidth * p / 100, Height = BarHeight, CornerRadius = new CornerRadius(BarHeight / 2), HorizontalAlignment = HorizontalAlignment.Left, Background = p >= 80 ? High : Fill };
                }
                Place(g, track, row, first + 1);
                var pct = Text(w.Text, 0);
                pct.MinWidth = 28;
                pct.TextAlignment = TextAlignment.Right;
                Place(g, pct, row, first + 2);
                row++;
            }
            if (!string.IsNullOrEmpty(q.AgeNote))
            {
                var age = Text(q.AgeNote, 0);
                age.Margin = new Thickness(8, 0, 0, 0);
                Place(g, age, 0, first + 3);
                Grid.SetRowSpan(age, Math.Max(1, row));
            }
            return g;
        }

        private static void Place(Grid g, UIElement e, int row, int column)
        {
            Grid.SetRow(e, row);
            Grid.SetColumn(e, column);
            g.Children.Add(e);
        }

        private static TextBlock Text(string s, double right)
        {
            var t = new TextBlock { Text = s, FontSize = TextSize, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, right, 0) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            return t;
        }
    }
}
