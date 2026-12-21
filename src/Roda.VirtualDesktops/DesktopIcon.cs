// Roda addition (new file, 7 Dec 2026, 1822C-1827A, built with 2195A). Licensed under the Apache License 2.0, like
// the rest of this tree.

using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.VirtualDesktops
{
    /// <summary>
    /// A desktop's icon (1822C-1827A): 1 a small circle with the 1 inside, 2 a line with the 2 above it, 3 to 12 the
    /// shape with that many corners and the number inside, 13 and up a circle again; 20 px on the menu bar and the app bar. The current desktop
    /// is filled (the number in the bar's own colour), the others are outlines.
    /// </summary>
    public static class DesktopIcon
    {
        /// <param name="foreground">The shape's colour (the bar's text colour).</param>
        /// <param name="background">The number's colour inside a filled shape (the bar's background).</param>
        public static FrameworkElement Make(int number, bool filled, Brush foreground, Brush background, double size = 20)
        {
            var canvas = new Canvas { Width = size, Height = size, SnapsToDevicePixels = true, IsHitTestVisible = false };
            double c = size / 2, stroke = size / 13;
            int corners = DesktopLogic.CornersFor(number);
            Brush numberBrush = filled ? background : foreground;
            double fontSize = size * (number >= 10 ? 0.38 : 0.45);
            double numberY = c;

            if (corners == 1)
            {
                double r = size * 0.42;
                var e = new Ellipse { Width = 2 * r, Height = 2 * r, StrokeThickness = stroke, Stroke = foreground, Fill = filled ? foreground : null };
                Canvas.SetLeft(e, c - r);
                Canvas.SetTop(e, c - r);
                canvas.Children.Add(e);
            }
            else if (corners == 2)
            {
                // a line along the bottom, the number above it; filled = a thicker line
                double y = size * 0.82;
                canvas.Children.Add(new Line
                {
                    X1 = size * 0.12, X2 = size * 0.88, Y1 = y, Y2 = y, Stroke = foreground,
                    StrokeThickness = filled ? stroke * 2.2 : stroke, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                });
                numberBrush = foreground;
                numberY = size * 0.42;
                fontSize = size * 0.55;
            }
            else
            {
                // odd shapes have their weight low (the triangle's number sits a little below the middle)
                double cy = corners == 3 ? c + size * 0.08 : c;
                double r = corners == 3 ? size * 0.52 : size * 0.47;
                var points = new PointCollection(DesktopLogic.ShapePoints(corners, c, cy, r).Select(p => new Point(p.X, p.Y)));
                canvas.Children.Add(new Polygon
                {
                    Points = points, Stroke = foreground, StrokeThickness = stroke, Fill = filled ? foreground : null,
                    StrokeLineJoin = PenLineJoin.Round,
                });
                if (corners == 3) { numberY = c + size * 0.16; fontSize = size * 0.4; }
            }

            var text = new TextBlock
            {
                Text = number.ToString(), FontSize = fontSize, FontWeight = FontWeights.Bold, Foreground = numberBrush,
                FontFamily = System.Windows.Application.Current?.TryFindResource("GlobalFontFamily") as FontFamily ?? new FontFamily("Segoe UI"), TextAlignment = TextAlignment.Center, Width = size,
            };
            text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(text, 0);
            Canvas.SetTop(text, numberY - text.DesiredSize.Height / 2);
            canvas.Children.Add(text);
            return canvas;
        }

        /// <summary>The mark for a program shown on every desktop (2200A): "all" in a small rounded box.</summary>
        public static FrameworkElement MakeEvery(Brush foreground, double size = 20)
        {
            var border = new Border
            {
                Height = size * 0.7, MinWidth = size, CornerRadius = new CornerRadius(3), BorderBrush = foreground,
                BorderThickness = new Thickness(1), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false,
                Child = new TextBlock { Text = "all", FontSize = size * 0.42, Foreground = foreground, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            return border;
        }
    }
}
