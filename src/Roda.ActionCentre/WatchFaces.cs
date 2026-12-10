using Roda.Clock;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Roda.ActionCentre
{
    /// <summary>A big face the status panel's block can show: it is told the time.</summary>
    public interface IBigFace
    {
        void Update(DateTime t);
    }

    // Roda addition (9 Dec 2026, 2554A-2557A): the Classic and Commander faces of the status panel's big clock (Classic was
    // "Dress" until 10 Dec 2026). They keep
    // their own colours in every theme (2557A): a real watch lying on the panel. Our own drawings: no name, logo or
    // text on the dial. The 24-hour dial (2554A, 2555A) has 24 at the top (midnight up).
    //
    // How they are drawn (third try, 9 Dec 2026). Stacked gradient rings looked like "1996-era graphics" and flat zones
    // were no better (Erlend). So the parts that do not move (case, bezel, dial, the shadow under the watch) are a
    // picture worked out once, point by point, by WatchPaint: every point of the metal is shaded by the way its
    // surface faces a light at the top left, with the grain of brushed steel or the rays of a sunburst dial. Nothing
    // in it is white. The parts that carry meaning or move (numerals, marks, hands, the date) are shapes on top.
    // Models: Erlend's two pictures of 9 Dec 2026, a brushed-steel commander's watch with a minute bezel and a gold
    // dress watch with a silver sunburst dial.
    public enum WatchKind { Classic, Commander, ClassicDark, Skeleton }

    public sealed partial class WatchFace : Canvas, IBigFace
    {
        private const double Box = 140, Mid = 70;

        private readonly bool _h24;
        private readonly RotateTransform _hour = new RotateTransform(0, Mid, Mid), _minute = new RotateTransform(0, Mid, Mid), _second = new RotateTransform(0, Mid, Mid);
        private readonly Canvas _shadows = new Canvas { Width = Box, Height = Box, IsHitTestVisible = false };
        private TextBlock _date;

        public WatchFace(double size, WatchKind kind, bool h24, string dial)
        {
            _h24 = h24;
            Width = Height = Box;
            LayoutTransform = new ScaleTransform(size / Box, size / Box);
            UseLayoutRounding = false;   // rounding to whole pixels bent the round rim (Erlend, 9 Dec 2026: "is this wobbly?")
            SnapsToDevicePixels = false;
            if (kind == WatchKind.Skeleton)
            {
                DrawSkeleton(string.Equals(dial, "Gold", StringComparison.OrdinalIgnoreCase));   // SkeletonFace.cs
                HookGlide();
                return;
            }
            int dialRgb = DialColour(dial);
            var still = new Image
            {
                Width = Box, Height = Box, Stretch = Stretch.Fill,
                Source = kind == WatchKind.Commander ? WatchPaint.Commander(dialRgb) : WatchPaint.Classic(kind == WatchKind.ClassicDark)
            };
            RenderOptions.SetBitmapScalingMode(still, BitmapScalingMode.HighQuality);
            Children.Add(still);
            if (kind != WatchKind.Commander) DrawClassic(kind == WatchKind.ClassicDark);
            else DrawCommander(dialRgb);
            HookGlide();
        }

        private void HookGlide()
        {
            // the hands glide while the face is on screen (Erlend, 9 Dec 2026: "why do the hands move like on a $10 timex").
            // Not at every frame the screen draws: that cost a quarter of a processor core (measured 9 Dec 2026). The
            // tip of the second hand moves under a tenth of the face's width a second, so it glides as smoothly when it
            // is set Pace times a second; the angles come from the clock, so an uneven tick does not show.
            var glide = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000.0 / (_movement != null ? MovementPace : HandPace)) };
            glide.Tick += Glide;
            Loaded += (s, e) => glide.Start();
            Unloaded += (s, e) => glide.Stop();
        }

        /// <summary>How many times a second the hands are set; the Skeleton's, whose balance swings three times a second.</summary>
        internal static double HandPace = 20, MovementPace = 30;

        /// <summary>The four dials of the Commander (2556C): the setting's words.</summary>
        public static int DialColour(string dial) => (dial ?? "").ToLowerInvariant() switch
        {
            "green" => 0x1E3A2C,
            "blue" => 0x1A2B4A,
            "cream" => 0xE9E0C9,
            _ => 0x17191C
        };

        private static SolidColorBrush Rgb(int rgb, byte alpha = 255)
        {
            var b = new SolidColorBrush(Color.FromArgb(alpha, (byte)(rgb >> 16), (byte)(rgb >> 8), (byte)rgb));
            b.Freeze();
            return b;
        }

        private static (double x, double y) P(double r, double deg)
        {
            double a = deg * Math.PI / 180;
            return (Mid + r * Math.Sin(a), Mid - r * Math.Cos(a));
        }

        private string LabelAt(int i) => (_h24 ? (i == 0 ? 24 : i * 2) : (i == 0 ? 12 : i)).ToString();

        private Ellipse Disc(double cx, double cy, double r, Brush fill, Brush stroke = null, double thickness = 0)
        {
            var e = new Ellipse { Width = 2 * r, Height = 2 * r, Fill = fill, Stroke = stroke, StrokeThickness = thickness };
            SetLeft(e, cx - r);
            SetTop(e, cy - r);
            Children.Add(e);
            return e;
        }

        private void Tick(double r1, double r2, double deg, Brush brush, double thickness)
        {
            var (x1, y1) = P(r1, deg);
            var (x2, y2) = P(r2, deg);
            Children.Add(new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, Stroke = brush, StrokeThickness = thickness });
        }

        /// <summary>A piece of text as a shape, its middle at (r, deg), turned by turn degrees.</summary>
        private System.Windows.Shapes.Path Glyphs(double r, double deg, string text, double size, string font, FontWeight weight, double turn = 0)
        {
            var ft = new FormattedText(text, CultureInfo.InvariantCulture, FlowDirection.LeftToRight,
                new Typeface(new FontFamily(font), FontStyles.Normal, weight, FontStretches.Normal), size, Brushes.Black, 1.0);
            Geometry g = ft.BuildGeometry(new Point(0, 0));
            Rect b = g.Bounds;   // the ink's own box, so the digits sit exactly on their place
            var (x, y) = P(r, deg);
            var group = new TransformGroup();
            group.Children.Add(new TranslateTransform(-(b.X + b.Width / 2), -(b.Y + b.Height / 2)));
            if (turn != 0) group.Children.Add(new RotateTransform(turn));
            group.Children.Add(new TranslateTransform(x, y));
            var path = new System.Windows.Shapes.Path { Data = g, RenderTransform = group };
            Children.Add(path);
            return path;
        }

        /// <summary>A hand as a closed shape pointing up from the middle, with its shadow on the dial.</summary>
        private Polygon HandShape(RotateTransform turn, Brush fill, Brush stroke, double strokeThickness, params double[] xy)
        {
            var points = new PointCollection();
            for (int i = 0; i < xy.Length; i += 2) points.Add(new Point(Mid + xy[i], Mid + xy[i + 1]));
            var shadowTurn = new TransformGroup();
            shadowTurn.Children.Add(turn);
            shadowTurn.Children.Add(new TranslateTransform(0.8, 1.3));
            // soft without a blur effect (which was redrawn at every move of a hand and cost a third of the face's
            // processor time): a darker middle and a lighter fringe, the outline drawn wide and round
            _shadows.Children.Add(new Polygon { Points = points, Fill = Rgb(0x000000, ShadowBlur ? (byte)0x70 : (byte)0x48), Stroke = ShadowBlur ? null : Rgb(0x000000, 0x26), StrokeThickness = 1.5, StrokeLineJoin = PenLineJoin.Round, RenderTransform = shadowTurn });
            var hand = new Polygon { Points = points, Fill = fill, Stroke = stroke, StrokeThickness = strokeThickness, StrokeLineJoin = PenLineJoin.Round, RenderTransform = turn };
            Children.Add(hand);
            return hand;
        }

        private void AddShadowLayer()
        {
            if (ShadowBlur) _shadows.Effect = new BlurEffect { Radius = 1.6, KernelType = KernelType.Gaussian };
            Children.Add(_shadows);
        }

        /// <summary>The old blurred shadows; kept only so the two can be compared.</summary>
        internal static bool ShadowBlur = false;

        private static LinearGradientBrush Across(int left, int right)
        {
            // from the hand's left edge to its right edge: two facets
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
            Color L = Color.FromRgb((byte)(left >> 16), (byte)(left >> 8), (byte)left), R = Color.FromRgb((byte)(right >> 16), (byte)(right >> 8), (byte)right);
            b.GradientStops.Add(new GradientStop(L, 0));
            b.GradientStops.Add(new GradientStop(L, 0.5));
            b.GradientStops.Add(new GradientStop(R, 0.5));
            b.GradientStops.Add(new GradientStop(R, 1));
            b.Freeze();
            return b;
        }

        private void DrawCommander(int dialRgb)
        {
            bool light = dialRgb == 0xE9E0C9;
            Brush num = Rgb(light ? 0x1E2226 : 0xE9E1CA), lume = Rgb(light ? 0x6F8A4E : 0xD3E2B6);
            Brush red = Rgb(0xCF2A2A);
            const string Din = "Bahnschrift";

            // the bezel: the red dot at the top and the minute scale, engraved (a light edge under the dark figure)
            var (rx, ry) = P(59.9, 0);
            var dot = new RadialGradientBrush(Color.FromRgb(0xE8, 0x45, 0x3C), Color.FromRgb(0xB3, 0x1C, 0x1F)) { GradientOrigin = new Point(0.38, 0.32) };
            dot.Freeze();
            Disc(rx, ry, 2.9, dot, Rgb(0x3A3D42, 0xB0), 0.45);
            string[] minutes = { "10", "20", "30", "40", "50" };
            for (int k = 0; k < 5; k++)
            {
                double deg = 60 * (k + 1), turn = deg > 90 && deg < 270 ? deg - 180 : deg;
                var (ex, ey) = P(59.9, deg);
                System.Windows.Shapes.Path edge = Glyphs(59.9, deg, minutes[k], 7.6, Din, FontWeights.SemiBold, turn);
                edge.Fill = Rgb(0xF2F4F6, 0x90);
                ((TransformGroup)edge.RenderTransform).Children.Add(new TranslateTransform(0.28, 0.34));
                Glyphs(59.9, deg, minutes[k], 7.6, Din, FontWeights.SemiBold, turn).Fill = k >= 3 ? Rgb(0xC0232A) : Rgb(0x1F2226);
            }

            // the dial: the minute track, the dots that glow, the numerals, the star, the date
            for (int i = 0; i < 60; i++)
            {
                bool hour = i % 5 == 0;
                Tick(49.2, hour ? 46.9 : 47.6, i * 6, num, hour ? 0.6 : 0.42);
            }
            for (int i = 0; i < 12; i++)
            {
                var (dx, dy) = P(44.4, i * 30);
                Disc(dx, dy, 1.55, lume, Rgb(0x000000, 0x40), 0.25);
                if (i == 3)
                {
                    // the date window at three o'clock: today's day of the month, behind a dark frame
                    var (wx, wy) = P(33.5, 90);
                    var window = new Rectangle { Width = 11.6, Height = 8.6, RadiusX = 0.7, RadiusY = 0.7, Fill = Rgb(0xE6E6E1), Stroke = Rgb(0x08090A), StrokeThickness = 0.8 };
                    SetLeft(window, wx - 5.8);
                    SetTop(window, wy - 4.3);
                    Children.Add(window);
                    var shade = new Rectangle { Width = 10, Height = 1.3, Fill = Rgb(0x000000, 0x38) };   // the frame's shadow on the date wheel
                    SetLeft(shade, wx - 5);
                    SetTop(shade, wy - 3.5);
                    Children.Add(shade);
                    var holder = new Grid { Width = 11.6, Height = 8.6 };
                    _date = new TextBlock
                    {
                        Text = DateTime.Today.Day.ToString(), FontSize = 6.6, FontFamily = new FontFamily(Din), Foreground = Rgb(0x1B1D20),
                        HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0.9, 0, 0)
                    };
                    holder.Children.Add(_date);
                    SetLeft(holder, wx - 5.8);
                    SetTop(holder, wy - 4.3);
                    Children.Add(holder);
                }
                else
                {
                    string label = LabelAt(i);
                    Glyphs(35.2, i * 30, label, label.Length > 1 ? 9.2 : 10.2, Din, FontWeights.SemiBold).Fill = num;
                }
            }
            var star = new PointCollection();
            for (int k = 0; k < 10; k++)
            {
                double r = k % 2 == 1 ? 1.75 : 4.5, a = k * 36 * Math.PI / 180;
                star.Add(new Point(Mid + r * Math.Sin(a), Mid - 17 - r * Math.Cos(a)));
            }
            Children.Add(new Polygon { Points = star, Fill = red });

            // the hands: steel swords with a glowing middle, a red seconds hand with a counterweight, shadows under all
            AddShadowLayer();
            Brush steel = Across(0xD4D7DB, 0xA4A9AF), rim = Rgb(0x2A2D31);
            Sword(_hour, 27.5, 2.9, steel, rim, lume);
            Sword(_minute, 44.5, 2.3, steel, rim, lume);
            HandShape(_second, red, null, 0, -0.38, 9, -1.0, 9, -1.0, 14.5, 1.0, 14.5, 1.0, 9, 0.38, 9, 0.2, -47, -0.2, -47);
            Disc(Mid, Mid, 2.7, Across(0xD9DCE0, 0x9EA3A9), rim, 0.35);
            Disc(Mid, Mid, 1.55, red);
            Disc(Mid, Mid, 0.45, Rgb(0x7A1418));
        }

        private void Sword(RotateTransform turn, double len, double half, Brush steel, Brush rim, Brush lume)
        {
            double wide = -len * 0.34;   // where the blade is widest
            HandShape(turn, steel, rim, 0.3, -0.9, 4.5, -0.9, -2, -half, wide, 0, -len, half, wide, 0.9, -2, 0.9, 4.5);
            double h = half - 0.95;
            Children.Add(new Polygon
            {
                Points = new PointCollection { new Point(Mid - 0.45, Mid - 5), new Point(Mid - h, Mid + wide), new Point(Mid, Mid - len + 5.5), new Point(Mid + h, Mid + wide), new Point(Mid + 0.45, Mid - 5) },
                Fill = lume, RenderTransform = turn
            });
        }

        private void DrawClassic(bool dark)
        {
            const string Din = "Bahnschrift";
            Brush goldLine = Rgb(0x6E5420), goldFace = Across(0xE2BE68, 0xA37C2C);
            // applied marks: open gold numerals at the even hours, tapered gold sticks at the odd ones
            for (int i = 0; i < 12; i++)
            {
                if (i % 2 == 0)
                {
                    string label = LabelAt(i);
                    System.Windows.Shapes.Path under = Glyphs(47, i * 30, label, label.Length > 1 ? 11 : 12.5, Din, FontWeights.Light);
                    under.Fill = Rgb(0x000000, 0x30);
                    ((TransformGroup)under.RenderTransform).Children.Add(new TranslateTransform(0.45, 0.6));
                    System.Windows.Shapes.Path n = Glyphs(47, i * 30, label, label.Length > 1 ? 11 : 12.5, Din, FontWeights.Light);
                    n.Fill = Rgb(0xC9A552);
                    n.Stroke = goldLine;
                    n.StrokeThickness = 0.28;
                }
                else
                {
                    var turn = new RotateTransform(i * 30, Mid, Mid);
                    var shadowTurn = new TransformGroup();
                    shadowTurn.Children.Add(turn);
                    shadowTurn.Children.Add(new TranslateTransform(0.45, 0.6));
                    var points = new PointCollection { new Point(Mid - 0.95, Mid - 54), new Point(Mid + 0.95, Mid - 54), new Point(Mid + 0.5, Mid - 42), new Point(Mid - 0.5, Mid - 42) };
                    Children.Add(new Polygon { Points = points, Fill = Rgb(0x000000, 0x30), RenderTransform = shadowTurn });
                    Children.Add(new Polygon { Points = points, Fill = goldFace, Stroke = goldLine, StrokeThickness = 0.22, RenderTransform = turn });
                }
                if (_h24)
                {
                    var (dx, dy) = P(57.5, i * 30 + 15);   // the odd hours of a 24-hour dial
                    Disc(dx, dy, 0.6, Rgb(dark ? 0xC9A552 : 0x6E5420));
                }
            }
            // the hands: two-faceted gold, a thin seconds hand, shadows under all
            AddShadowLayer();
            HandShape(_hour, goldFace, goldLine, 0.25, 0, 5, -2.5, 0, 0, -31, 2.5, 0);
            HandShape(_minute, goldFace, goldLine, 0.25, 0, 6, -2.0, 0, 0, -49, 2.0, 0);
            HandShape(_second, Rgb(dark ? 0xD8B25E : 0x7A4E1C), null, 0, -0.22, 11, 0.22, 11, 0.16, -50, -0.16, -50);
            Disc(Mid, Mid, 1.7, Across(0xE2BE68, 0xA37C2C), goldLine, 0.25);
        }

        private void Glide(object sender, EventArgs e)
        {
            if (IsVisible) Update(DateTime.Now);
        }

        public void Update(DateTime t)
        {
            var (hour, minute, second) = StatusClock.HandAngles(t, _h24, sweep: true);
            _hour.Angle = hour;
            _minute.Angle = minute;
            _second.Angle = second;
            if (_date != null) _date.Text = t.Day.ToString();
            _movement?.Invoke(t);   // the Skeleton's wheels
        }
    }

    /// <summary>The parts of a watch face that never move, as a picture worked out once: the shadow under the watch,
    /// the case and bezel, the dial. Each point of metal is shaded by how its surface faces a light at the top left
    /// (9 Dec 2026; see WatchFace). Four samples a pixel, so every edge is smooth. Kept for the life of the program.</summary>
    internal static partial class WatchPaint
    {
        private const int Pixels = 560;           // the 140 grid at four pixels a unit
        private const double Unit = 140.0 / Pixels;
        private const double Case = 67;           // the watch's outer radius on the 140 grid
        private static readonly Dictionary<int, BitmapSource> Made = new Dictionary<int, BitmapSource>();

        public static BitmapSource Commander(int dialRgb) => Get(dialRgb, (x, y) => CommanderAt(x, y, dialRgb));

        public static BitmapSource Classic(bool dark) => Get(dark ? -2 : -1, (x, y) => ClassicAt(x, y, dark));

        private struct Dab
        {
            public double R, G, B, A;
            public Dab(double r, double g, double b, double a = 1) { R = r; G = g; B = b; A = a; }
        }

        private static BitmapSource Get(int key, Func<double, double, Dab> at)
        {
            lock (Made)
            {
                if (Made.TryGetValue(key, out BitmapSource have)) return have;
                var bytes = new byte[Pixels * Pixels * 4];
                for (int py = 0; py < Pixels; py++)
                {
                    for (int px = 0; px < Pixels; px++)
                    {
                        double r = 0, g = 0, b = 0, a = 0;
                        for (int s = 0; s < 4; s++)
                        {
                            Dab d = at((px + 0.25 + 0.5 * (s & 1)) * Unit - 70, (py + 0.25 + 0.5 * (s >> 1)) * Unit - 70);
                            r += d.R * d.A; g += d.G * d.A; b += d.B * d.A; a += d.A;   // premultiplied
                        }
                        int i = (py * Pixels + px) * 4;
                        bytes[i] = Byte(b / 4); bytes[i + 1] = Byte(g / 4); bytes[i + 2] = Byte(r / 4); bytes[i + 3] = Byte(a / 4);
                    }
                }
                BitmapSource made = BitmapSource.Create(Pixels, Pixels, 96, 96, PixelFormats.Pbgra32, null, bytes, Pixels * 4);
                made.Freeze();
                Made[key] = made;
                return made;
            }
        }

        private static byte Byte(double v) => (byte)Math.Max(0, Math.Min(255, Math.Round(v * 255)));

        private static double Step(double from, double to, double x)
        {
            double t = Math.Max(0, Math.Min(1, (x - from) / (to - from)));
            return t * t * (3 - 2 * t);
        }

        private static double Hash(int i)
        {
            double s = Math.Sin(i * 127.1 + 31.7) * 43758.5453;
            return (s - Math.Floor(s)) * 2 - 1;
        }

        /// <summary>Smooth noise along a line, between -1 and 1.</summary>
        private static double Grain(double x)
        {
            int i = (int)Math.Floor(x);
            double f = x - i;
            f = f * f * (3 - 2 * f);
            return Hash(i) * (1 - f) + Hash(i + 1) * f;
        }

        /// <summary>The soft shadow the watch throws on the panel, down and to the right.</summary>
        private static Dab ShadowUnder(double x, double y)
        {
            double away = Math.Sqrt((x - 0.9) * (x - 0.9) + (y - 1.5) * (y - 1.5)) - Case;
            return new Dab(0, 0, 0, 0.34 * (1 - Step(-1.2, 3.0, away)));
        }

        private static Dab Steel(double v)
        {
            v = Math.Max(0.10, Math.Min(0.86, v));   // never white
            return new Dab(v * 0.985, v * 0.992, v);
        }

        private static Dab Gold(double v)
        {
            v = Math.Max(0.12, Math.Min(0.93, v));
            return new Dab(Math.Min(1, v * 1.04), v * 0.86, v * 0.52);
        }

        private static Dab CommanderAt(double x, double y, int dialRgb)
        {
            double r = Math.Sqrt(x * x + y * y);
            if (r > Case) return ShadowUnder(x, y);
            double nx = r > 0 ? x / r : 0, ny = r > 0 ? y / r : 0;
            double lit = -0.6 * nx - 0.8 * ny;                    // 1 where the point lies towards the light (top left)
            double deg = Math.Atan2(x, -y) * 180 / Math.PI;       // clock angle
            if (deg < 0) deg += 360;

            if (r > 51)
            {
                double v;
                if (r > 64.3)
                {
                    // the bezel's milled side, rounded outwards
                    double round = (r - 64.3) / (Case - 64.3);
                    v = 0.66 + 0.13 * lit - 0.18 * round * round + 0.022 * Math.Sin(deg * Math.PI / 180 * 220);
                    v -= 0.22 * Step(Case - 0.45, Case, r);
                }
                else if (r > 55.6)
                {
                    // the flat band: steel brushed round and round; it shines a little along the light and across it
                    v = 0.745 + 0.065 * Math.Cos(2 * (deg - 315) * Math.PI / 180) + 0.03 * lit
                        + 0.020 * Grain(r * 13 + 2.2 * Math.Sin(deg * Math.PI / 90)) + 0.012 * Grain(r * 41 + 7) + 0.008 * Grain(deg * 1.7);
                    // each number stands on its own piece: a cut on each side of it, dark with a light lip
                    for (int k = 1; k <= 5; k++)
                    {
                        double off = deg - 60 * k;
                        if (Math.Abs(off) < 9.4) v -= 0.018;
                        foreach (double side in new[] { -9.4, 9.4 })
                        {
                            double across = (off - side) * Math.PI / 180 * r;   // grid units from the cut
                            v -= 0.34 * (1 - Step(0.10, 0.30, Math.Abs(across)));
                            v += 0.10 * (1 - Step(0.05, 0.28, Math.Abs(across - 0.42)));
                        }
                    }
                    v -= 0.20 * (1 - Step(0, 0.35, 64.3 - r));   // the groove against the milled side
                    v += 0.07 * (1 - Step(0, 0.5, r - 55.6)) ;   // the band's inner lip catches a little light
                }
                else if (r > 52.0)
                {
                    // the slope down to the glass: it faces inwards, so it is lit where the band is not
                    v = 0.68 - 0.17 * lit + 0.012 * Grain(r * 30);
                }
                else
                {
                    // the ring that holds the glass
                    v = 0.40 - 0.10 * lit;
                    v -= 0.12 * (1 - Step(0, 0.5, r - 51));
                }
                return Steel(v);
            }

            // the dial under its glass: darker towards the rim, in the bezel's shadow at the top left, with a faint
            // sheen of the glass at the top
            double dr = ((dialRgb >> 16) & 0xFF) / 255.0, dg = ((dialRgb >> 8) & 0xFF) / 255.0, db = (dialRgb & 0xFF) / 255.0;
            double dim = (1 - 0.16 * Step(18, 51, r)) * (1 - Step(45.5, 51, r) * (0.34 + 0.30 * Math.Max(lit, -0.4)));
            double sheen = 0.045 * Step(30, 49, r) * Step(0.35, 1, -ny) * (1 - Step(49, 51, r));
            return new Dab(dr * dim + sheen, dg * dim + sheen, db * dim + sheen);
        }

        private static Dab ClassicAt(double x, double y, bool dark)
        {
            double r = Math.Sqrt(x * x + y * y);
            if (r > Case) return ShadowUnder(x, y);
            double nx = r > 0 ? x / r : 0, ny = r > 0 ? y / r : 0;
            double lit = -0.6 * nx - 0.8 * ny;
            double deg = Math.Atan2(x, -y) * 180 / Math.PI;
            if (deg < 0) deg += 360;

            if (r > 62.2)
            {
                // the polished gold bezel, round like a ring: its outer half faces out, its inner half faces in
                double across = (r - 62.2) / (Case - 62.2);       // 0 at the glass, 1 at the outside
                double tilt = -Math.Cos(Math.PI * across);        // -1 faces inwards, 1 outwards
                double facing = tilt * lit;
                double v = 0.58 + 0.26 * facing + 0.12 * Math.Sin(Math.PI * across) + 0.18 * Math.Pow(Math.Max(0, facing), 5) + 0.07 * Math.Cos(3 * (deg - 25) * Math.PI / 180);
                v -= 0.30 * Step(Case - 0.5, Case, r);
                return Gold(v);
            }
            if (r > 61.2) return Gold(0.30 - 0.08 * lit);         // the step down to the glass

            // the silver dial with its sunburst: rays from the middle, brighter along one line, and the fine grain of
            // the brushing; a little darker under the edge of the domed glass
            double sun = 0.775 + 0.085 * Math.Cos(2 * (deg - 52) * Math.PI / 180) + 0.022 * Math.Cos(4 * (deg - 20) * Math.PI / 180)
                         + 0.016 * Grain(deg * 3.1) + 0.011 * Grain(deg * 11.3 + 40) + 0.006 * Grain(deg * 37.0);
            sun *= 1 - Step(52, 61.2, r) * (0.10 + 0.12 * Math.Max(lit, -0.5));
            sun = Math.Min(0.91, sun);
            if (dark)
            {
                // "Dress, dark", now Classic, dark (Erlend, 9 Dec 2026): the same sunburst on an anthracite dial
                double coal = 0.045 + (sun - 0.60) * 0.42;
                return new Dab(coal, coal * 1.02, coal * 1.08);
            }
            return new Dab(sun, sun * 0.99, sun * 0.965);
        }
    }
}
