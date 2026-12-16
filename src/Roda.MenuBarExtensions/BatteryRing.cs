// Roda addition (15 Dec 2026, 3132A, 3134B). Licensed under the Apache License 2.0.
// A circle that empties as the charge falls. Blue at 100 %,
// green above 20 %, amber at 20 % or less, red at 10 % or less (3134B; blue and green 16 Dec 2026). The colours come from theme keys, so a theme change redraws it. The idea was liked
// in HaloBattery (GPL); this is Roda's own drawing.

using System;
using System.Windows;
using System.Windows.Media;

namespace Roda.MenuBarExtensions
{
    public enum RingLevel { Full, Good, Warn, Low }

    public static class BatteryRingLogic
    {
        public static RingLevel Level(int percent) => percent <= 10 ? RingLevel.Low : percent <= 20 ? RingLevel.Warn : percent < 100 ? RingLevel.Good : RingLevel.Full;
    }

    public sealed class BatteryRing : FrameworkElement
    {
        private const double Thickness = 3.5;

        public static readonly DependencyProperty PercentProperty = DependencyProperty.Register(nameof(Percent), typeof(int?), typeof(BatteryRing),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, (d, _) => ((BatteryRing)d).UpdateBlink()));
        public static readonly DependencyProperty ChargingProperty = DependencyProperty.Register(nameof(Charging), typeof(bool), typeof(BatteryRing),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty InkProperty = DependencyProperty.Register(nameof(Ink), typeof(Brush), typeof(BatteryRing),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty WarnInkProperty = DependencyProperty.Register(nameof(WarnInk), typeof(Brush), typeof(BatteryRing),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty LowInkProperty = DependencyProperty.Register(nameof(LowInk), typeof(Brush), typeof(BatteryRing),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public static readonly DependencyProperty GoodInkProperty = DependencyProperty.Register(nameof(GoodInk), typeof(Brush), typeof(BatteryRing),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FullInkProperty = DependencyProperty.Register(nameof(FullInk), typeof(Brush), typeof(BatteryRing),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush GoodInk { get => (Brush)GetValue(GoodInkProperty); set => SetValue(GoodInkProperty, value); }
        public Brush FullInk { get => (Brush)GetValue(FullInkProperty); set => SetValue(FullInkProperty, value); }
        public int? Percent { get => (int?)GetValue(PercentProperty); set => SetValue(PercentProperty, value); }
        /// <summary>While charging the unfilled part of the ring is blue, not grey (Erlend, 16 Dec 2026).</summary>
        public bool Charging { get => (bool)GetValue(ChargingProperty); set => SetValue(ChargingProperty, value); }
        public Brush Ink { get => (Brush)GetValue(InkProperty); set => SetValue(InkProperty, value); }
        public Brush WarnInk { get => (Brush)GetValue(WarnInkProperty); set => SetValue(WarnInkProperty, value); }
        public Brush LowInk { get => (Brush)GetValue(LowInkProperty); set => SetValue(LowInkProperty, value); }

        /// <summary>What the ring stands for, drawn small in the middle (24 grid, a line drawing); null for none.</summary>
        public Geometry Glyph { get; init; }

        /// <summary>The glyph is a battery: four pieces inside it fill to show the charge, in the ring's colour.</summary>
        public bool Pieces { get; init; }

        private readonly double _size;

        public BatteryRing(double size)
        {
            _size = size;
            SnapsToDevicePixels = false;
            SetResourceReference(InkProperty, "MenuItemForeground");
            SetResourceReference(WarnInkProperty, "RodaBarBatteryWarn");
            SetResourceReference(LowInkProperty, "RodaBarBatteryLow");
            SetResourceReference(GoodInkProperty, "RodaBarBatteryGood");
            SetResourceReference(FullInkProperty, "RodaBarBatteryFull");
            Loaded += (_, _) => UpdateBlink();
            Unloaded += (_, _) => BeginAnimation(BlinkOpacityProperty, null);
        }

        private const int BlinkAt = 5;
        private static readonly DependencyProperty BlinkOpacityProperty = DependencyProperty.Register(nameof(BlinkOpacity), typeof(double), typeof(BatteryRing),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        private double BlinkOpacity => (double)GetValue(BlinkOpacityProperty);

        /// <summary>At 5 % or less the last piece fades out and in, 1.6 s a cycle (Erlend, 16 Dec 2026, mockup B); it runs only then and only while the ring is shown.</summary>
        private void UpdateBlink()
        {
            if (Pieces && IsLoaded && Percent is <= BlinkAt)
            {
                BeginAnimation(BlinkOpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0.18, TimeSpan.FromSeconds(0.8))
                {
                    AutoReverse = true,
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
                    EasingFunction = new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut }
                });
                return;
            }
            BeginAnimation(BlinkOpacityProperty, null);
        }

        protected override Size MeasureOverride(Size availableSize) => new Size(_size, _size);

        protected override void OnRender(DrawingContext dc)
        {
            Brush ink = Ink ?? Brushes.Black;
            double r = _size / 2 - 5.5;
            var centre = new Point(_size / 2, _size / 2);
            Brush level = ink;

            double scale = r * 1.05 / 12;   // the glyph's 24 grid; its ends reach over the ring
            var glyphToRing = new TransformGroup { Children = { new ScaleTransform(scale, scale), new TranslateTransform(centre.X - 12 * scale, centre.Y - 12 * scale) } };
            if (Glyph != null)
            {
                // the ring stops at the glyph's edge, so the ground shows through the battery and the ring does not bleed into it
                Geometry body = Glyph.Clone();
                body.Transform = glyphToRing;
                dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, _size, _size)), body));
            }

            var track = new Pen(Charging ? FullInk ?? ink : ink, Thickness);
            dc.PushOpacity(Charging ? 0.45 : 0.22);
            dc.DrawEllipse(null, track, centre, r, r);
            dc.Pop();

            if (Percent is int p && p > 0)
            {
                p = Math.Min(p, 100);
                level = BatteryRingLogic.Level(p) switch { RingLevel.Low => LowInk ?? ink, RingLevel.Warn => WarnInk ?? ink, RingLevel.Good => GoodInk ?? ink, _ => FullInk ?? ink };
                var pen = new Pen(level, Thickness);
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
                dc.Pop();   // the clip
                dc.PushTransform(glyphToRing);
                dc.DrawGeometry(null, new Pen(ink, 1.7 / scale * 0.55) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Glyph);
                if (Pieces && Percent is int charge)
                {
                    int lit = (Math.Min(charge, 100) + 24) / 25;   // a quarter each, rounded up: 80 % lights four, 20 % one
                    for (int i = 0; i < 4; i++)
                    {
                        dc.PushOpacity(i == 0 && charge <= BlinkAt ? BlinkOpacity : i < lit ? 1 : 0.18);
                        dc.DrawRoundedRectangle(level, null, new Rect(3.6 + i * 3.5, 9.3, 2.6, 5.4), 0.4, 0.4);
                        dc.Pop();
                    }
                }
                dc.Pop();
            }
        }
    }
}
