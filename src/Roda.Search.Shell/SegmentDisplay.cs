using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Roda.Search.Shell
{
    /// <summary>
    /// Roda addition (11 Dec 2026, 1629B): the pocket calculator's LCD. Eight seven-segment digits and a sign, drawn
    /// here (no font), slanted a little, with the faint unlit segments a real LCD shows. Text is what
    /// CalculatorKeys.DisplayText gives ("270.", "-4.25", "E"); a point lights the dot after its digit.
    /// </summary>
    public sealed class SegmentDisplay : FrameworkElement
    {
        public static readonly DependencyProperty TextProperty = DependencyProperty.Register(
            nameof(Text), typeof(string), typeof(SegmentDisplay),
            new FrameworkPropertyMetadata("0.", FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty IsOnProperty = DependencyProperty.Register(
            nameof(IsOn), typeof(bool), typeof(SegmentDisplay),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty InkProperty = DependencyProperty.Register(
            nameof(Ink), typeof(Brush), typeof(SegmentDisplay),
            new FrameworkPropertyMetadata(new SolidColorBrush(Color.FromRgb(0x1E, 0x24, 0x1A)), FrameworkPropertyMetadataOptions.AffectsRender));

        public string Text
        {
            get => (string)GetValue(TextProperty);
            set => SetValue(TextProperty, value);
        }

        public bool IsOn
        {
            get => (bool)GetValue(IsOnProperty);
            set => SetValue(IsOnProperty, value);
        }

        public Brush Ink
        {
            get => (Brush)GetValue(InkProperty);
            set => SetValue(InkProperty, value);
        }

        private const int Cells = 9;   // a sign and eight digits

        // Segments a-g: a top, b upper right, c lower right, d bottom, e lower left, f upper left, g middle.
        private static readonly Dictionary<char, string> Lit = new Dictionary<char, string>
        {
            ['0'] = "abcdef", ['1'] = "bc", ['2'] = "abged", ['3'] = "abgcd", ['4'] = "fgbc",
            ['5'] = "afgcd", ['6'] = "afgedc", ['7'] = "abc", ['8'] = "abcdefg", ['9'] = "abcdfg",
            ['-'] = "g", ['E'] = "adefg", [' '] = ""
        };

        protected override Size MeasureOverride(Size availableSize) => new Size(0, 0);

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w <= 0 || h <= 0 || !IsOn) return;

            // the cells, right to left; the sign takes the leftmost one
            var cells = new (char ch, bool dot)[Cells];
            for (int i = 0; i < Cells; i++) cells[i] = (' ', false);
            string text = Text ?? "";
            bool negative = text.StartsWith("-");
            if (negative) text = text.Substring(1);
            int at = Cells - 1;
            for (int i = text.Length - 1; i >= 0 && at >= 1; i--)
            {
                char c = text[i];
                if (c == '.')
                {
                    // the dot belongs to the digit before it
                    char before = i > 0 ? text[i - 1] : '0';
                    cells[at] = (before, true);
                    i--;
                    at--;
                    continue;
                }
                cells[at] = (c, false);
                at--;
            }
            if (negative) cells[0] = ('-', false);

            double cellW = w / Cells;
            double digitW = cellW * 0.66;
            double digitH = h * 0.86;
            double top = (h - digitH) / 2;
            double t = digitH * 0.11;   // segment thickness

            Brush ink = Ink;
            Brush ghost = ink.Clone();
            ghost.Opacity = 0.07;
            ghost.Freeze();

            dc.PushTransform(new SkewTransform(-7, 0, w / 2, h / 2));
            for (int i = 0; i < Cells; i++)
            {
                double x = i * cellW + (cellW - digitW) * 0.35;
                string on = Lit.TryGetValue(cells[i].ch, out string s) ? s : "";
                foreach (char seg in "abcdefg")
                {
                    dc.DrawGeometry(on.IndexOf(seg) >= 0 ? ink : ghost, null, Segment(seg, x, top, digitW, digitH, t));
                }
                var dot = new Rect(x + digitW + t * 0.35, top + digitH - t, t, t);
                dc.DrawRectangle(cells[i].dot ? ink : ghost, null, dot);
            }
            dc.Pop();
        }

        private static Geometry Segment(char seg, double x, double y, double w, double h, double t)
        {
            double g = t * 0.18;   // the gap between segments
            double half = t / 2;
            double left = x + half, right = x + w - half;
            double top = y + half, mid = y + h / 2, bottom = y + h - half;
            switch (seg)
            {
                case 'a': return Horizontal(left + g, right - g, top, t);
                case 'g': return Horizontal(left + g, right - g, mid, t);
                case 'd': return Horizontal(left + g, right - g, bottom, t);
                case 'f': return Vertical(left, top + g, mid - g, t);
                case 'b': return Vertical(right, top + g, mid - g, t);
                case 'e': return Vertical(left, mid + g, bottom - g, t);
                default: return Vertical(right, mid + g, bottom - g, t);   // c
            }
        }

        private static Geometry Horizontal(double x0, double x1, double y, double t)
        {
            double h = t / 2;
            return Polygon(new Point(x0, y), new Point(x0 + h, y - h), new Point(x1 - h, y - h),
                           new Point(x1, y), new Point(x1 - h, y + h), new Point(x0 + h, y + h));
        }

        private static Geometry Vertical(double x, double y0, double y1, double t)
        {
            double h = t / 2;
            return Polygon(new Point(x, y0), new Point(x + h, y0 + h), new Point(x + h, y1 - h),
                           new Point(x, y1), new Point(x - h, y1 - h), new Point(x - h, y0 + h));
        }

        private static Geometry Polygon(params Point[] points)
        {
            var g = new StreamGeometry();
            using (var c = g.Open())
            {
                c.BeginFigure(points[0], true, true);
                c.PolyLineTo(points[1..], false, false);
            }
            g.Freeze();
            return g;
        }
    }
}
