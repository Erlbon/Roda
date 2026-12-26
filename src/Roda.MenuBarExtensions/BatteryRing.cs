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

        /// <summary>3210 (16 Dec 2026, the owner): a theme that sets this (Metal light: 0.40) draws the battery item as a full
        /// circle with a wipe in the charge's colour at this strength, and a white battery on top, in place of the ring.
        /// Zero: the ring.</summary>
        public static readonly DependencyProperty DiscTintProperty = DependencyProperty.Register(nameof(DiscTint), typeof(double), typeof(BatteryRing),
            new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

        public double DiscTint { get => (double)GetValue(DiscTintProperty); set => SetValue(DiscTintProperty, value); }

        public Brush GoodInk { get => (Brush)GetValue(GoodInkProperty); set => SetValue(GoodInkProperty, value); }
        public Brush FullInk { get => (Brush)GetValue(FullInkProperty); set => SetValue(FullInkProperty, value); }
        public int? Percent { get => (int?)GetValue(PercentProperty); set => SetValue(PercentProperty, value); }
        /// <summary>While charging the unfilled part of the ring is blue, not grey (the owner, 16 Dec 2026).</summary>
        public bool Charging { get => (bool)GetValue(ChargingProperty); set => SetValue(ChargingProperty, value); }
        public Brush Ink { get => (Brush)GetValue(InkProperty); set => SetValue(InkProperty, value); }
        public Brush WarnInk { get => (Brush)GetValue(WarnInkProperty); set => SetValue(WarnInkProperty, value); }
        public Brush LowInk { get => (Brush)GetValue(LowInkProperty); set => SetValue(LowInkProperty, value); }

        /// <summary>What the ring stands for, drawn small in the middle (24 grid, a line drawing); null for none.</summary>
        public Geometry Glyph { get; init; }

        /// <summary>The glyph is a battery: four pieces inside it fill to show the charge, in the ring's colour.</summary>
        public bool Pieces { get; init; }

        /// <summary>The glyph is the one thing on the ring (the mouse, the keyboard): it takes the disc where the theme has one,
        /// as the battery does.</summary>
        public bool GlyphFillsDisc { get; init; }

        /// <summary>The glyph's outer shape, filled white on the disc so the disc does not show through it; null: the whole glyph is filled.</summary>
        public Geometry GlyphBody { get; init; }

        /// <summary>A part of the glyph drawn solid in the ink (the mouse's wheel); null for none.</summary>
        public Geometry GlyphSolid { get; init; }

        /// <summary>The glyph's centre and the distance from it to its farthest point.</summary>
        private static (Point centre, double reach) Reach(Geometry glyph)
        {
            Rect bounds = glyph.Bounds;
            var centre = new Point(bounds.X + bounds.Width / 2, bounds.Y + bounds.Height / 2);
            double reach = 0;
            foreach (PathFigure figure in glyph.GetFlattenedPathGeometry().Figures)
            {
                reach = Math.Max(reach, (figure.StartPoint - centre).Length);
                foreach (PathSegment segment in figure.Segments)
                    if (segment is PolyLineSegment line)
                        foreach (Point point in line.Points) reach = Math.Max(reach, (point - centre).Length);
            }
            return (centre, reach);
        }

        private readonly double _size;

        public BatteryRing(double size)
        {
            _size = size;
            SnapsToDevicePixels = false;
            SetResourceReference(InkProperty, "RodaIconInk");
            SetResourceReference(WarnInkProperty, "RodaBarBatteryWarn");
            SetResourceReference(LowInkProperty, "RodaBarBatteryLow");
            SetResourceReference(GoodInkProperty, "RodaBarBatteryGood");
            SetResourceReference(FullInkProperty, "RodaBarBatteryFull");
            SetResourceReference(DiscTintProperty, "RodaBarBatteryDiscTint");
            Loaded += (_, _) => UpdateBlink();
            Unloaded += (_, _) => Roda.Common.EndlessAnimation.Run(this, BlinkOpacityProperty, null);
        }

        private const int BlinkAt = 5;
        private static readonly DependencyProperty BlinkOpacityProperty = DependencyProperty.Register(nameof(BlinkOpacity), typeof(double), typeof(BatteryRing),
            new FrameworkPropertyMetadata(1.0, FrameworkPropertyMetadataOptions.AffectsRender));

        private double BlinkOpacity => (double)GetValue(BlinkOpacityProperty);

        /// <summary>At 5 % or less the last piece fades out and in, 1.6 s a cycle (the owner, 16 Dec 2026, mockup B); it runs only then and only while the ring is shown.</summary>
        private void UpdateBlink()
        {
            if (Pieces && IsLoaded && Percent is <= BlinkAt)
            {
                Roda.Common.EndlessAnimation.Run(this, BlinkOpacityProperty, new System.Windows.Media.Animation.DoubleAnimation(1, 0.18, TimeSpan.FromSeconds(0.8))
                {
                    AutoReverse = true,
                    RepeatBehavior = System.Windows.Media.Animation.RepeatBehavior.Forever,
                    EasingFunction = new System.Windows.Media.Animation.SineEase { EasingMode = System.Windows.Media.Animation.EasingMode.EaseInOut }
                });
                return;
            }
            Roda.Common.EndlessAnimation.Run(this, BlinkOpacityProperty, null);
        }

        protected override Size MeasureOverride(Size availableSize) => new Size(_size, _size);

        private Brush LevelInk(int percent, Brush ink) => BatteryRingLogic.Level(percent) switch
        {
            RingLevel.Low => LowInk ?? ink, RingLevel.Warn => WarnInk ?? ink, RingLevel.Good => GoodInk ?? ink, _ => FullInk ?? ink
        };

        /// <summary>The full circle with a circular wipe (3210): a faint circle, and over it the charge's colour at
        /// <see cref="DiscTint"/> from the top, clockwise, as far as the charge; while charging a thin blue edge. Returns
        /// the charge's colour, for the pieces in the battery.</summary>
        private Brush DrawDisc(DrawingContext dc, Point centre, Brush ink)
        {
            Brush level = ink;
            double radius = _size / 2 - 2;
            dc.PushOpacity(0.09);
            dc.DrawEllipse(ink, null, centre, radius, radius);
            dc.Pop();
            if (Percent is int percent)
            {
                int p = Math.Min(percent, 100);
                level = LevelInk(p, ink);
                dc.PushOpacity(DiscTint);
                if (p >= 100) dc.DrawEllipse(level, null, centre, radius, radius);
                else if (p > 0)
                {
                    double angle = 2 * Math.PI * p / 100;
                    var end = new Point(centre.X + radius * Math.Sin(angle), centre.Y - radius * Math.Cos(angle));
                    var figure = new PathFigure { StartPoint = centre, IsClosed = true };
                    figure.Segments.Add(new LineSegment(new Point(centre.X, centre.Y - radius), false));
                    figure.Segments.Add(new ArcSegment(end, new Size(radius, radius), 0, p > 50, SweepDirection.Clockwise, false));
                    dc.DrawGeometry(level, null, new PathGeometry(new[] { figure }));
                }
                dc.Pop();
            }
            if (Charging) dc.DrawEllipse(null, new Pen(FullInk ?? ink, 1.2), centre, radius, radius);
            return level;
        }

        protected override void OnRender(DrawingContext dc)
        {
            Brush ink = Ink ?? Brushes.Black;
            double r = _size / 2 - 5.5;
            var centre = new Point(_size / 2, _size / 2);
            Brush level = ink;

            bool disc = (Pieces || GlyphFillsDisc) && DiscTint > 0;
            double scale = r * 1.05 / 12;   // the glyph's 24 grid; its ends reach over the ring
            var glyphCentre = new Point(12, 12);
            if (disc && Glyph != null)
            {
                // on the disc the glyph is drawn half way between the size it had on the ring and the size at which its outer
                // points touch the disc (the owner, 18 Dec 2026, from the rendered mockups)
                (glyphCentre, double reach) = Reach(Glyph);
                scale = (_size / 2 - 2) / reach / 2 + scale / 2;
            }
            var glyphToRing = new TransformGroup { Children = { new TranslateTransform(-glyphCentre.X, -glyphCentre.Y), new ScaleTransform(scale, scale), new TranslateTransform(centre.X, centre.Y) } };
            if (Glyph != null && !disc)
            {
                // the ring stops at the glyph's edge, so the ground shows through the battery and the ring does not bleed into it
                Geometry body = Glyph.Clone();
                body.Transform = glyphToRing;
                dc.PushClip(new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, _size, _size)), body));
            }

            if (disc) level = DrawDisc(dc, centre, ink);
            else
            {
                var track = new Pen(Charging ? FullInk ?? ink : ink, Thickness);
                dc.PushOpacity(Charging ? 0.45 : 0.22);
                dc.DrawEllipse(null, track, centre, r, r);
                dc.Pop();
            }

            if (!disc && Percent is int p && p > 0)
            {
                p = Math.Min(p, 100);
                level = LevelInk(p, ink);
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
                if (!disc) dc.Pop();   // the clip
                dc.PushTransform(glyphToRing);
                // on the disc the glyph has a white body, so the disc does not show through it
                if (disc && GlyphBody != null) dc.DrawGeometry(Brushes.White, null, GlyphBody);
                dc.DrawGeometry(disc && GlyphBody == null ? Brushes.White : null, new Pen(ink, (disc ? 1.3 : 0.935) / scale) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round }, Glyph);
                if (GlyphSolid != null) dc.DrawGeometry(ink, null, GlyphSolid);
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
