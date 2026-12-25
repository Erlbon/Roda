// Roda addition (12 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
#if !RODAPE
using System;
using System.Windows;
using System.Windows.Media;
using Roda.Common;

namespace Roda.MenuBar
{
    /// <summary>The menu bar's wheel: eight spokes, rim and spokes in the icons' thin line (the owner, 12 Dec 2026, "a":
    /// all thin). Built on whole screen pixels at the scaling of the screen it is on, not shrunk from a larger
    /// drawing, so the rim's edges fall between pixels nowhere.</summary>
    public sealed class WheelMark : FrameworkElement
    {
        /// <summary>The wheel's width and height, in DIP.</summary>
        public const double MarkSize = 19;

        public static readonly DependencyProperty InkProperty = DependencyProperty.Register(
            nameof(Ink), typeof(Brush), typeof(WheelMark), new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush Ink
        {
            get => (Brush)GetValue(InkProperty);
            set => SetValue(InkProperty, value);
        }

        /// <summary>The hub's own colour, which only the coloured icon set has; else the hub is drawn in the ink.</summary>
        public static readonly DependencyProperty HubProperty = DependencyProperty.Register(
            nameof(Hub), typeof(Brush), typeof(WheelMark), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public Brush Hub
        {
            get => (Brush)GetValue(HubProperty);
            set => SetValue(HubProperty, value);
        }

        /// <param name="ink">The theme's key for the colour of the words beside it; null when <see cref="Ink"/> is bound.</param>
        public WheelMark(string ink = null)
        {
            UseLayoutRounding = true;
            SnapsToDevicePixels = true;
            if (ink != null) SetResourceReference(InkProperty, ink);
            SetResourceReference(HubProperty, "Icon.WheelHub");
        }

        protected override Size MeasureOverride(Size available) => new Size(MarkSize, MarkSize);

        protected override void OnRender(DrawingContext dc) => Draw(dc, VisualTreeHelper.GetDpi(this).DpiScaleX, Ink, Hub);

        protected override void OnDpiChanged(DpiScale oldDpi, DpiScale newDpi)
        {
            base.OnDpiChanged(oldDpi, newDpi);
            InvalidateVisual();
        }

        /// <summary>Draws the wheel from (0, 0) at a scaling (1 = 100 %). Worked out in screen pixels.</summary>
        public static void Draw(DrawingContext dc, double dpi, Brush ink, Brush hubInk = null)
        {
            double size = Math.Round(MarkSize * dpi), centre = size / 2;
            double line = IconLine.LinePixels(dpi);
            double rim = (size - line) / 2;                 // the rim's middle, so its outer edge is the box's edge
            // the hub and the spokes' start keep the proportions of the loading screen's wheel (69 units across)
            double hub = size * 8 / 69, start = size * 5 / 69;
            var pen = new Pen(ink, line);

            dc.PushTransform(new ScaleTransform(1 / dpi, 1 / dpi));
            dc.DrawEllipse(null, pen, new Point(centre, centre), rim, rim);
            for (int i = 0; i < 8; i++)
            {
                double a = (i + 0.5) * Math.PI / 4;
                double x = Math.Cos(a), y = Math.Sin(a);
                dc.DrawLine(pen, new Point(centre + start * x, centre + start * y), new Point(centre + rim * x, centre + rim * y));
            }
            // a coloured hub is a little larger, so the colour is seen
            if (hubInk != null) hub = size * 11 / 69;
            dc.DrawEllipse(hubInk ?? ink, null, new Point(centre, centre), hub, hub);
            dc.Pop();
        }
    }
}
#endif
