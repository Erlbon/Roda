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
            Children.Add(e);
        }

        private void Tick(double r1, double r2, double deg, Brush brush, double thickness)
        {
            var (x1, y1) = P(r1, deg);
            var (x2, y2) = P(r2, deg);
            Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = brush, StrokeThickness = thickness });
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
            Children.Add(grid);
            return t;
        }

        private void Kite(double len, double w, double tail, Brush fill, RotateTransform turn)
        {
            Children.Add(new Polygon
            {
                Points = new PointCollection { new Point(Mid, Mid - len), new Point(Mid + w, Mid), new Point(Mid, Mid + tail), new Point(Mid - w, Mid) },
                Fill = fill, RenderTransform = turn
            });
        }

        private void Hand(double len, double tail, double thickness, Brush brush, RotateTransform turn)
        {
            Children.Add(new Line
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
                    Children.Add(new Polygon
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
            Kite(34, 4.4, 8, mark, _hour);
            Kite(53, 3.4, 9, mark, _minute);
            Hand(56, 14, 0.8, mark, _second);
            Disc(Mid, Mid, 2.6, Rgb(0x8E949C));
        }

        private void DrawCommander(string dial)
        {
            int dialRgb = DialColour(dial);
            bool light = dialRgb == 0xEEE5D0;
            Brush num = Rgb(light ? 0x1E2226 : 0xEDE6CC), lume = Rgb(light ? 0x5E7A3C : 0xCFE3B4);
            Brush red = Rgb(0xD2362F), silver = Rgb(0xC9CED6);
            // the ring: a steel tone leaning to the dial's colour, with a bright outer edge and a thin silver line against
            // the dial (Erlend, 9 Dec 2026: the blue and green just needed something little extra, "the edge feels off")
            Disc(Mid, Mid, 65.5, null, Rgb(Blend(0x474D57, dialRgb, dialRgb == 0x14181C ? 0 : 0.35)), 7);
            Disc(Mid, Mid, 68.8, null, new SolidColorBrush(Color.FromArgb(0x70, 0xFF, 0xFF, 0xFF)), 0.8);   // he likes this one
            Disc(Mid, Mid, 61.6, null, new SolidColorBrush(Color.FromArgb(0x55, 0, 0, 0)), 1.6);   // a soft groove, not a hard line
            for (int i = 0; i < 12; i++)
            {
                var (x, y) = P(65.5, i * 30);
                Disc(x, y, i == 0 ? 1.9 : 1.2, i == 0 ? red : silver);
            }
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
                    Children.Add(window);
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
            Children.Add(new Polygon { Points = star, Fill = red });
            Baton(33, 5.4, num, lume, _hour);
            Baton(52, 4.2, num, lume, _minute);
            Hand(54, 14, 1, red, _second);
            Disc(Mid, Mid, 3, silver);
        }

        private void Baton(double len, double w, Brush body, Brush lume, RotateTransform turn)
        {
            var g = new Canvas { RenderTransform = turn };
            var outer = new Rectangle { Width = w, Height = len + 8, RadiusX = w / 2, RadiusY = w / 2, Fill = body };
            SetLeft(outer, Mid - w / 2);
            SetTop(outer, Mid - len);
            var inner = new Rectangle { Width = w - 2.4, Height = len - 14, RadiusX = 1, RadiusY = 1, Fill = lume };
            SetLeft(inner, Mid - w / 2 + 1.2);
            SetTop(inner, Mid - len + 3);
            g.Children.Add(outer);
            g.Children.Add(inner);
            Children.Add(g);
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
