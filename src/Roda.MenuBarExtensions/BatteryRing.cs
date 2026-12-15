// Roda addition (15 Dec 2026, 3132A, 3134B). Licensed under the Apache License 2.0.
// A circle that empties as the charge falls, with a dark outline around it while charging (nothing animates). Amber at 20 %
// or less, red at 10 % or less (3134B). The colours come from theme keys, so a theme change redraws it. The idea was liked
// in HaloBattery (GPL); this is Roda's own drawing.

using System;
using System.Windows;
using System.Windows.Media;

namespace Roda.MenuBarExtensions
{
    public enum RingLevel { Normal, Warn, Low }

    public static class BatteryRingLogic
    {
        public static RingLevel Level(int percent) => percent <= 10 ? RingLevel.Low : percent <= 20 ? RingLevel.Warn : RingLevel.Normal;
    }

    public sealed class BatteryRing : FrameworkElement
    {
        private const double Thickness = 2.5;

        public static readonly DependencyProperty PercentProperty = DependencyProperty.Register(nameof(Percent), typeof(int?), typeof(BatteryRing),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty ChargingProperty = DependencyProperty.Register(nameof(Charging), typeof(bool), typeof(BatteryRing),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty InkProperty = DependencyProperty.Register(nameof(Ink), typeof(Brush), typeof(BatteryRing),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty WarnInkProperty = DependencyProperty.Register(nameof(WarnInk), typeof(Brush), typeof(BatteryRing),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty LowInkProperty = DependencyProperty.Register(nameof(LowInk), typeof(Brush), typeof(BatteryRing),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public int? Percent { get => (int?)GetValue(PercentProperty); set => SetValue(PercentProperty, value); }
        public bool Charging { get => (bool)GetValue(ChargingProperty); set => SetValue(ChargingProperty, value); }
        public Brush Ink { get => (Brush)GetValue(InkProperty); set => SetValue(InkProperty, value); }
        public Brush WarnInk { get => (Brush)GetValue(WarnInkProperty); set => SetValue(WarnInkProperty, value); }
        public Brush LowInk { get => (Brush)GetValue(LowInkProperty); set => SetValue(LowInkProperty, value); }

        /// <summary>What the ring stands for, drawn small in the middle (24 grid, a line drawing); null for none.</summary>
        public Geometry Glyph { get; init; }

        private readonly double _size;

        public BatteryRing(double size)
        {
            _size = size;
            SnapsToDevicePixels = false;
            SetResourceReference(InkProperty, "MenuItemForeground");
            SetResourceReference(WarnInkProperty, "RodaBarBatteryWarn");
            SetResourceReference(LowInkProperty, "RodaBarBatteryLow");
        }

        protected override Size MeasureOverride(Size availableSize) => new Size(_size, _size);

        protected override void OnRender(DrawingContext dc)
        {
            Brush ink = Ink ?? Brushes.Black;
            double outer = _size / 2 - 0.75, r = _size / 2 - 4.5;
            var centre = new Point(_size / 2, _size / 2);

            if (Charging) dc.DrawEllipse(null, new Pen(ink, 1.5), centre, outer, outer);

            var track = new Pen(ink, Thickness);
            dc.PushOpacity(0.22);
            dc.DrawEllipse(null, track, centre, r, r);
            dc.Pop();

            if (Percent is int p && p > 0)
            {
                p = Math.Min(p, 100);
                Brush fill = BatteryRingLogic.Level(p) switch { RingLevel.Low => LowInk ?? ink, RingLevel.Warn => WarnInk ?? ink, _ => ink };
                var pen = new Pen(fill, Thickness);
                if (p >= 100) dc.DrawEllipse(null, pen, centre, r, r);
                else
                {
                    double angle = 2 * Math.PI * p / 100;
                    var end = new Point(centre.X + r * Math.Sin(angle), centre.Y - r * Math.Cos(angle));
                    var figure = new PathFigure { StartPoint = new Point(centre.X, centre.Y - r) };
                    figure.Segments.Add(new ArcSegment(end, new Size(r, r), 0, p > 50, SweepDirection.Clockwise, true));
                    dc.DrawGeometry(null, pen, new PathGeometry(new[] { figure }));
                }
            }

            if (Glyph != null)
            {
                double scale = (r - Thickness / 2 - 1) / 11.5;   // the longest corner of the glyph's 24 grid (about 11 from the middle) stays inside the ring's hole
                dc.PushTransform(new TransformGroup { Children = { new ScaleTransform(scale, scale), new TranslateTransform(centre.X - 12 * scale, centre.Y - 12 * scale) } });
                dc.DrawGeometry(null, new Pen(ink, 1.7 / scale * 0.55) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Glyph);
                dc.Pop();
            }
        }
    }
}
