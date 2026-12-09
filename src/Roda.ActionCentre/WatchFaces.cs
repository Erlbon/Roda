using Roda.Clock;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.ActionCentre
{
    /// <summary>A big face the status panel's block can show: it is told the time.</summary>
    public interface IBigFace
    {
        void Update(DateTime t);
    }

    // Roda addition (9 Dec 2026, 2554A-2557A): the Dress and Commander faces of the status panel's big clock, drawn on
    // the mockup's 140 grid (C:\Temp\Claude\roda-clock-faces\index.html) and scaled to the size asked for. They keep their
    // own colours in every theme (2557A): a real watch lying on the panel. Our own drawings: no name, logo or text on
    // the dial. The 24-hour dial (2554A, 2555A) has 24 at the top (midnight up); the hour hand goes round once a day.
    public enum WatchKind { Dress, Commander }

    public sealed class WatchFace : Canvas, IBigFace
    {
        private const double Box = 140, Mid = 70;

        private readonly bool _h24;
        private readonly RotateTransform _hour = new RotateTransform(0, Mid, Mid), _minute = new RotateTransform(0, Mid, Mid), _second = new RotateTransform(0, Mid, Mid);
        private TextBlock _date;
        private Canvas _into;   // where the drawing helpers put things: the dial's layer while it is built, else this canvas

        private Canvas Target => _into ?? this;

        public WatchFace(double size, WatchKind kind, bool h24, string dial)
        {
            _h24 = h24;
            Width = Height = Box;
            LayoutTransform = new ScaleTransform(size / Box, size / Box);
            SnapsToDevicePixels = false;
            // drawn a little smaller inside its frame, so the rim does not touch the block's edge
            RenderTransform = new ScaleTransform(0.94, 0.94, Mid, Mid);
            if (kind == WatchKind.Dress) DrawDress();
            else DrawCommander(dial);
        }

        /// <summary>The four dials of the Commander (2556C): the setting's words.</summary>
        public static int DialColour(string dial) => (dial ?? "").ToLowerInvariant() switch
        {
            "green" => 0x1F4030,
            "blue" => 0x1B2F52,
            "cream" => 0xEEE5D0,
            _ => 0x14181C
        };

        /// <summary>A colour moved a part (0 to 1) of the way to another.</summary>
        private static int Blend(int from, int to, double part)
        {
            int Ch(int shift) => (int)Math.Round(((from >> shift) & 0xFF) * (1 - part) + ((to >> shift) & 0xFF) * part);
            return (Ch(16) << 16) | (Ch(8) << 8) | Ch(0);
        }

        private static SolidColorBrush Rgb(int rgb)
        {
            var b = new SolidColorBrush(Color.FromRgb((byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            b.Freeze();
            return b;
        }

        private static (double x, double y) P(double r, double deg)
        {
            double a = deg * Math.PI / 180;
            return (Mid + r * Math.Sin(a), Mid - r * Math.Cos(a));
        }

        private string LabelAt(int i) => (_h24 ? (i == 0 ? 24 : i * 2) : (i == 0 ? 12 : i)).ToString();

        private void Disc(double cx, double cy, double r, Brush fill, Brush stroke = null, double thickness = 0)
        {
            var e = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = fill, Stroke = stroke, StrokeThickness = thickness };
            SetLeft(e, cx - r);
            SetTop(e, cy - r);
            Target.Children.Add(e);
        }

        private void Tick(double r1, double r2, double deg, Brush brush, double thickness)
        {
            var (x1, y1) = P(r1, deg);
            var (x2, y2) = P(r2, deg);
            Target.Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = brush, StrokeThickness = thickness });
        }

        private TextBlock Text(double r, double deg, string text, double size, Brush brush, string font, FontWeight weight)
        {
            var (x, y) = P(r, deg);
            var grid = new Grid { Width = 40, Height = 40 };
            var t = new TextBlock
            {
                Text = text, FontSize = size, Foreground = brush, FontFamily = new FontFamily(font), FontWeight = weight,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center
            };
            grid.Children.Add(t);
            SetLeft(grid, x - 20);
            SetTop(grid, y - 20);
            Target.Children.Add(grid);
            return t;
        }

        private void Kite(double len, double w, double tail, Brush fill, RotateTransform turn)
        {
            Target.Children.Add(new Polygon
            {
                Points = new PointCollection { new Point(Mid, Mid - len), new Point(Mid + w, Mid), new Point(Mid, Mid + tail), new Point(Mid - w, Mid) },
                Fill = fill, RenderTransform = turn
            });
        }

        private void Hand(double len, double tail, double thickness, Brush brush, RotateTransform turn)
        {
            Target.Children.Add(new Line
            {
                X1 = Mid, Y1 = Mid + tail, X2 = Mid, Y2 = Mid - len, Stroke = brush, StrokeThickness = thickness, RenderTransform = turn
            });
        }

        private void DrawDress()
        {
            Brush mark = Rgb(0x26282C);
            Disc(Mid, Mid, 64, Rgb(0xEEE5D0), Rgb(0xAEB4BD), 4);
            Disc(Mid, Mid, 63.5, null, new SolidColorBrush(Color.FromArgb(0x30, 0, 0, 0)), 1);
            // the case's edge: a dark line outside and a bright one inside the steel ring
            Disc(Mid, Mid, 66.2, null, Rgb(0x6F757E), 0.8);
            Disc(Mid, Mid, 61.8, null, new SolidColorBrush(Color.FromArgb(0xC0, 0xFF, 0xFF, 0xFF)), 0.8);
            for (int i = 0; i < 12; i++)
            {
                bool numeral = _h24 ? i % 3 == 0 : i % 6 == 0;
                if (numeral) Text(47, i * 30, LabelAt(i), 15, mark, "Georgia", FontWeights.Normal);
                else
                {
                    Target.Children.Add(new Polygon
                    {
                        Points = new PointCollection { new Point(67, 13), new Point(73, 13), new Point(70, 33) },
                        Fill = mark, RenderTransform = new RotateTransform(i * 30, Mid, Mid)
                    });
                }
                if (_h24)
                {
                    var (dx, dy) = P(59, i * 30 + 15);
                    Disc(dx, dy, 1, mark);
                }
            }
            Kite(34, 3.4, 8, mark, _hour);
            Kite(54, 2.6, 9, mark, _minute);
            Hand(56, 14, 0.8, mark, _second);
            Disc(Mid, Mid, 2.6, Rgb(0x8E949C));
        }

        /// <summary>An arc of a circle round the middle, from one clock angle to another (0 = up, clockwise), as a line
        /// with round ends: the highlights and shadows of the flat steel.</summary>
        private void Arc(double r, double deg0, double deg1, Brush brush, double thickness)
        {
            var (x0, y0) = P(r, deg0);
            var (x1, y1) = P(r, deg1);
            var geometry = new StreamGeometry();
            using (StreamGeometryContext g = geometry.Open())
            {
                g.BeginFigure(new Point(x0, y0), false, false);
                g.ArcTo(new Point(x1, y1), new Size(r, r), 0, Math.Abs(deg1 - deg0) > 180, SweepDirection.Clockwise, true, false);
            }
            geometry.Freeze();
            Target.Children.Add(new System.Windows.Shapes.Path
            {
                Data = geometry, Stroke = brush, StrokeThickness = thickness,
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
            });
        }

        private void DrawCommander(string dial)
        {
            int dialRgb = DialColour(dial);
            bool light = dialRgb == 0xEEE5D0;
            Brush num = Rgb(light ? 0x1E2226 : 0xEDE6CC), lume = Rgb(light ? 0x5E7A3C : 0xCFE3B4);
            Brush red = Rgb(0xD2362F), silver = Rgb(0xC9CED6);
            // The bezel after Erlend's photo of the real watch (9 Dec 2026). Measured on it: the dial is about 73 per cent
            // of the bezel's radius; from outside in a rounded outer edge (65 to 69.5), a flat silver band with the
            // numbers (56 to 65) and a sloped chamfer by the glass (50.7 to 56). Erlend: "just a collection of circles, it
            // does not give an impression of a bevel": so each zone is cut into small segments, shaded by the direction
            // it faces (light from the top left): the outer edge is bright at the top left, the chamfer slopes the other
            // way and is bright at the bottom right, the chamfer in three strips with a bright crest, the band flat.
            // Erlend, 9 Dec 2026: "the clock does not belong on the background; you need something artistic or
            // photorealistic, this is 1996-era graphics". Route A (the artistic one): a flat illustration in the panel's
            // own language. Solid zones, no pretend chrome; the steel is said with one bright arc on the side that faces
            // the light (top left) and one dark arc on the other, and a thin outline round it all.
            Disc(Mid, Mid, 62.75, null, Rgb(0xB4B8BD), 13.5);   // the band with the numbers, one light grey ring out to the outline (Erlend: no white, no second ring)
            Disc(Mid, Mid, 53.35, null, Rgb(0x868C94), 5.3);   // the chamfer by the glass
            Disc(Mid, Mid, 56, null, Rgb(0x7E848C), 0.5);
            Disc(Mid, Mid, 69.8, null, Rgb(0x4F555D), 0.7);    // the outline
            Disc(Mid, Mid, 50.5, null, Rgb(0x2A2E33), 1.0);    // the glass's edge
            var (rx, ry) = P(60.5, 0);
            Disc(rx, ry, 3, red, new SolidColorBrush(Color.FromArgb(0x80, 0, 0, 0)), 0.5);
            string[] minutes = { "10", "20", "30", "40", "50" };
            for (int k = 0; k < 5; k++)
            {
                double deg = 60 * (k + 1);
                // each number is a raised block: a groove (a dark line with a bright one beside it) on each side of it
                foreach (double side in new[] { -9.0, 9.0 })
                {
                    Tick(56.2, 64.8, deg + side, new SolidColorBrush(Color.FromArgb(0x90, 0x20, 0x26, 0x30)), 0.7);
                    Tick(56.2, 64.8, deg + side + (side < 0 ? -0.9 : 0.9), new SolidColorBrush(Color.FromArgb(0xC0, 0xFF, 0xFF, 0xFF)), 0.5);
                }
                // all five alike (Erlend: the 30 on its own plate was "the odd man out"): dark, 40 and 50 red, no plates
                Brush ink = k >= 3 ? Rgb(0xC62828) : Rgb(0x23272C);
                TextBlock t = Text(60.5, deg, minutes[k], 8.6, ink, "Segoe UI", FontWeights.Bold);
                // the numbers follow the ring: the top ones lean out, the lower ones turn the other way round
                t.RenderTransformOrigin = new Point(0.5, 0.5);
                t.RenderTransform = new RotateTransform(deg > 90 && deg < 270 ? deg - 180 : deg);
            }
            // the dial, its numerals and the hands sit in a layer drawn smaller, inside the bezel
            var layer = new Canvas { Width = Box, Height = Box, RenderTransform = new ScaleTransform(0.83, 0.83, Mid, Mid) };
            Target.Children.Add(layer);
            _into = layer;
            // a soft glow from the middle, so a coloured dial is not a flat disc (black stays black)
            Brush face = Rgb(dialRgb);
            if (dialRgb != 0x14181C)
            {
                var glow = new RadialGradientBrush(Color.FromRgb((byte)(Blend(dialRgb, 0xFFFFFF, light ? 0.0 : 0.16) >> 16), (byte)(Blend(dialRgb, 0xFFFFFF, light ? 0.0 : 0.16) >> 8), (byte)Blend(dialRgb, 0xFFFFFF, light ? 0.0 : 0.16)),
                    Color.FromRgb((byte)(Blend(dialRgb, 0x000000, 0.22) >> 16), (byte)(Blend(dialRgb, 0x000000, 0.22) >> 8), (byte)Blend(dialRgb, 0x000000, 0.22)));
                glow.Freeze();
                face = glow;
            }
            Disc(Mid, Mid, 61, face);
            for (int i = 0; i < 60; i++) Tick(59.5, 57.5, i * 6, num, 0.6);
            for (int i = 0; i < 12; i++)
            {
                var (dx, dy) = P(54, i * 30);
                Disc(dx, dy, 1.7, lume);
                if (i == 3)
                {
                    // the date window at three o'clock: today's day of the month
                    var (wx, wy) = P(43, 90);
                    var window = new Rectangle { Width = 14, Height = 11, RadiusX = 1.5, RadiusY = 1.5, Fill = Rgb(0xF2F2F2) };
                    SetLeft(window, wx - 7);
                    SetTop(window, wy - 5.5);
                    Target.Children.Add(window);
                    _date = Text(43, 90, DateTime.Today.Day.ToString(), 9.5, Rgb(0x14181C), "Segoe UI", FontWeights.Bold);
                }
                else Text(44, i * 30, LabelAt(i), 10.5, num, "Segoe UI", FontWeights.Bold);
            }
            // the star under the top numeral
            var star = new PointCollection();
            for (int k = 0; k < 10; k++)
            {
                double r = k % 2 == 1 ? 2.4 : 6, a = k * 36 * Math.PI / 180;
                star.Add(new Point(Mid + r * Math.Sin(a), 50 - r * Math.Cos(a)));
            }
            Target.Children.Add(new Polygon { Points = star, Fill = red });
            Baton(40, 6.6, num, lume, _hour);
            Baton(57, 5, num, lume, _minute);
            Hand(62, 16, 1.3, red, _second);
            Disc(Mid, Mid, 3, silver);
        }

        private void Baton(double len, double w, Brush body, Brush lume, RotateTransform turn)
        {
            var g = new Canvas { RenderTransform = turn };
            // pointed, so the reading is easy (Erlend, 9 Dec 2026): full width over the first part, then a straight taper to
            // a sharp tip; the lume follows inside it
            double h = w / 2, shoulder = Mid - len * 0.5;
            var outer = new Polygon
            {
                Points = new PointCollection { new Point(Mid - h, Mid + 8), new Point(Mid - h, shoulder), new Point(Mid, Mid - len), new Point(Mid + h, shoulder), new Point(Mid + h, Mid + 8) },
                Fill = body
            };
            double hi = h - 1.2;
            var inner = new Polygon
            {
                Points = new PointCollection { new Point(Mid - hi, Mid + 4), new Point(Mid - hi, shoulder), new Point(Mid, Mid - len + 6), new Point(Mid + hi, shoulder), new Point(Mid + hi, Mid + 4) },
                Fill = lume
            };
            g.Children.Add(outer);
            g.Children.Add(inner);
            Target.Children.Add(g);
        }

        public void Update(DateTime t)
        {
            var (hour, minute, second) = StatusClock.HandAngles(t, _h24);
            _hour.Angle = hour;
            _minute.Angle = minute;
            _second.Angle = second;
            if (_date != null) _date.Text = t.Day.ToString();
        }
    }
}
