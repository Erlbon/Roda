// Roda addition (21 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
#if !RODAPE
using System;
using System.Windows;
using System.Windows.Media;

namespace Roda.MenuBar
{
    /// <summary>The last readings as a filled line, newest on the right; 0 at the bottom, 1 at the top.</summary>
    internal sealed class Sparkline : FrameworkElement
    {
        private readonly int _capacity;
        private double[] _values = new double[0];

        /// <param name="capacity">How many readings fill the width.</param>
        public Sparkline(int capacity) => _capacity = capacity;

        public double[] Values
        {
            set { _values = value; InvalidateVisual(); }
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 2 || h < 2) return;
            var ink = (Brush)GetValue(System.Windows.Documents.TextElement.ForegroundProperty) ?? Brushes.Gray;
            var floor = new Pen(System.Windows.Application.Current?.TryFindResource("RodaBarLine") as Brush ?? Brushes.Gray, 1);
            dc.DrawLine(floor, new Point(0, h - 0.5), new Point(w, h - 0.5));
            int n = _values.Length;
            if (n < 2) return;
            double step = w / (_capacity - 1);
            Point At(int i) => new Point(w - (n - 1 - i) * step, h - 1 - Math.Min(1, Math.Max(0, _values[i])) * (h - 2));
            var line = new StreamGeometry();
            using (var g = line.Open())
            {
                g.BeginFigure(At(0), false, false);
                for (int i = 1; i < n; i++) g.LineTo(At(i), true, true);
            }
            var area = new StreamGeometry();
            using (var g = area.Open())
            {
                g.BeginFigure(new Point(At(0).X, h), true, true);
                for (int i = 0; i < n; i++) g.LineTo(At(i), true, false);
                g.LineTo(new Point(w, h), true, false);
            }
            var fill = ink.Clone();
            fill.Opacity = 0.18;
            dc.DrawGeometry(fill, null, area);
            dc.DrawGeometry(null, new Pen(ink, 1.5) { LineJoin = PenLineJoin.Round }, line);
        }
    }
}
#endif
