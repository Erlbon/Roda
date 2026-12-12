// Roda addition (new file, 12 Dec 2026; card 2751A, Erlend's answer A of 12 Dec 2026 and the placement he picked from the
// mockups: "A, on the bar"). Licensed under the Apache License 2.0.
// The Code room's quota strip, drawn on the right of the room's bar, before the layout button:
//   5 h [bar] 45%   Week [bar] 27%        (dim, and "read 3 h ago" after it, when the reading is old)
//   Quota unknown                          (dim, when there is no reading)
// The hover box carries the label, the reset times and the age. Its own class so the drawing can be rendered and
// looked at without a bar (the roda-quota-strip scratch harness).

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Roda.FeatureDesktops
{
    public sealed class QuotaStrip : StackPanel
    {
        private static readonly Brush Track = Frozen(Color.FromArgb(0x40, 0x9A, 0xA8, 0xC7));
        private static readonly Brush Fill = Frozen(Color.FromRgb(0x8A, 0xB4, 0xF8));
        private static readonly Brush High = Frozen(Color.FromRgb(0xF2, 0xB8, 0x4B));   // 80% and over, as the jobs' limit example

        private string _shown;

        public QuotaStrip()
        {
            Orientation = Orientation.Horizontal;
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
            Opacity = q.Dim || q.Unknown ? 0.55 : 1;

            if (q.Unknown) Children.Add(Text("Quota unknown", 0));
            else
            {
                foreach (BarQuotaWindow w in q.Windows)
                {
                    Children.Add(Text(w.Name, 5));
                    var track = new Border { Width = 34, Height = 6, CornerRadius = new CornerRadius(3), Background = Track, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 5, 0) };
                    if (w.Percent != null)
                    {
                        double p = Math.Max(0, Math.Min(100, w.Percent.Value));
                        track.Child = new Border { Width = 34 * p / 100, Height = 6, CornerRadius = new CornerRadius(3), HorizontalAlignment = HorizontalAlignment.Left, Background = p >= 80 ? High : Fill };
                    }
                    Children.Add(track);
                    Children.Add(Text(w.Text, 12));
                }
                if (!string.IsNullOrEmpty(q.AgeNote)) Children.Add(Text(q.AgeNote, 0));
            }

            var box = new StackPanel();
            for (int i = 0; i < q.Lines.Count; i++)
                box.Children.Add(new TextBlock { Text = q.Lines[i], FontWeight = i == 0 ? FontWeights.SemiBold : FontWeights.Normal, Opacity = i == 0 ? 1 : 0.85 });
            ToolTip = new ToolTip { Content = box };
            ToolTipService.SetShowDuration(this, int.MaxValue);
        }

        private static TextBlock Text(string s, double right)
        {
            var t = new TextBlock { Text = s, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, right, 0) };
            t.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            return t;
        }
    }
}
