using Roda.Clock;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace Roda.ActionCentre
{
    // Roda addition (9 Dec 2026): the Skeleton face of the status panel's big clock: a watch whose movement shows
    // through a cut-out dial. Our own drawing: no name, logo or text. Built like the Classic and the Commander
    // (WatchFaces.cs), in layers from the bottom:
    //   1. a still picture: the shadow under the watch, the bezel, the movement's floor (WatchPaint.SkeletonFloor);
    //   2. the wheels, each a small picture that is turned, with a sheen on top that stays where the light is: the
    //      barrel, the centre, third and fourth wheels, the escape wheel, the pallet fork, the balance and its spring;
    //   3. a still picture with holes: the bridges that hold the wheels and the chapter ring, with the shadows they
    //      throw on what is under them (WatchPaint.SkeletonBridges);
    //   4. marks and hands as shapes, with their shadows.
    // The wheels' angles are Roda.Clock.Movement's (true rates, tested); they are set at every frame with the hands.

    /// <summary>Where the Skeleton's wheels sit, on the 140 grid, from the middle of the face (x right, y down).</summary>
    internal static class SkeletonPlan
    {
        public const double Open = 52;   // the chapter ring's inner edge
        public static readonly Point Barrel = new Point(-12, -20.2), Third = new Point(15, -8), Fourth = new Point(20.4, 3.6),
            Escape = new Point(17.4, 14.7), Pallet = new Point(12.6, 20.6), Balance = new Point(4, 31);
        public const double BarrelR = 21, CentreR = 15, ThirdR = 11, FourthR = 10, EscapeR = 5.5, BalanceR = 13;
        public const double BalanceSwing = 105;   // degrees to each side
        public const double PalletSwing = 7;
    }

    public sealed partial class WatchFace
    {
        private Action<DateTime> _movement;

        private Image Turning(BitmapSource picture, Point at, Transform turn)
        {
            double size = picture.PixelWidth / 4.0;   // four pixels a unit
            var image = new Image { Width = size, Height = size, Stretch = Stretch.Fill, Source = picture, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = turn ?? Transform.Identity };
            RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
            SetLeft(image, Mid + at.X - size / 2);
            SetTop(image, Mid + at.Y - size / 2);
            Children.Add(image);
            return image;
        }

        private void DrawSkeleton(bool gold)
        {
            Image Whole(BitmapSource picture)
            {
                var image = new Image { Width = Box, Height = Box, Stretch = Stretch.Fill, Source = picture };
                RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
                Children.Add(image);
                return image;
            }

            Whole(WatchPaint.SkeletonFloor(gold));

            // the wheels, lowest first; under each turning picture's sheen nothing turns
            var barrel = new RotateTransform();
            var centre = new RotateTransform();
            var third = new RotateTransform();
            var fourth = new RotateTransform();
            var escape = new RotateTransform();
            var balance = new RotateTransform();
            var middle = new Point(0, 0);
            Turning(WatchPaint.SkeletonWheel("barrel", gold), SkeletonPlan.Barrel, barrel);
            Turning(WatchPaint.SkeletonSheen("barrel"), SkeletonPlan.Barrel, null);
            Point Under(Point p) => new Point(p.X + 0.7, p.Y + 1.1);   // where a wheel's shadow falls
            Turning(WatchPaint.SkeletonShade("centre"), Under(middle), null);
            Turning(WatchPaint.SkeletonWheel("centre", gold), middle, centre);
            Turning(WatchPaint.SkeletonSheen("centre"), middle, null);
            Turning(WatchPaint.SkeletonShade("third"), Under(SkeletonPlan.Third), null);
            Turning(WatchPaint.SkeletonWheel("third", gold), SkeletonPlan.Third, third);
            Turning(WatchPaint.SkeletonSheen("third"), SkeletonPlan.Third, null);
            Turning(WatchPaint.SkeletonShade("fourth"), Under(SkeletonPlan.Fourth), null);
            Turning(WatchPaint.SkeletonWheel("fourth", gold), SkeletonPlan.Fourth, fourth);
            Turning(WatchPaint.SkeletonSheen("fourth"), SkeletonPlan.Fourth, null);
            Turning(WatchPaint.SkeletonWheel("escape", gold), SkeletonPlan.Escape, escape);

            // the pallet fork: a steel lever from its pivot towards the balance, two arms with ruby pallets towards
            // the escape wheel. Drawn pointing up, then turned to lie between the two.
            double px = Mid + SkeletonPlan.Pallet.X, py = Mid + SkeletonPlan.Pallet.Y;
            double lie = Math.Atan2(SkeletonPlan.Balance.X - SkeletonPlan.Pallet.X, -(SkeletonPlan.Balance.Y - SkeletonPlan.Pallet.Y)) * 180 / Math.PI;
            var pallet = new RotateTransform(lie, px, py);
            Brush steel = Rgb(0xA4A9B0), steelLine = Rgb(0x2E3136), ruby = Rgb(0xB8203F);
            PointCollection At(params double[] xy)
            {
                var points = new PointCollection();
                for (int i = 0; i < xy.Length; i += 2) points.Add(new Point(px + xy[i], py + xy[i + 1]));
                return points;
            }
            Children.Add(new Polygon { Points = At(-0.3, 0.4, -3.9, 2.5, -3.3, 3.5, 0, 1.6, 3.3, 3.5, 3.9, 2.5, 0.3, 0.4), Fill = steel, Stroke = steelLine, StrokeThickness = 0.22, StrokeLineJoin = PenLineJoin.Round, RenderTransform = pallet });
            Children.Add(new Polygon { Points = At(-0.7, 0.6, -0.42, -9.5, -1.3, -10.1, -1.5, -11.6, -0.65, -10.8, 0, -10.4, 0.65, -10.8, 1.5, -11.6, 1.3, -10.1, 0.42, -9.5, 0.7, 0.6), Fill = steel, Stroke = steelLine, StrokeThickness = 0.22, StrokeLineJoin = PenLineJoin.Round, RenderTransform = pallet });
            Children.Add(new Polygon { Points = At(-4.1, 2.3, -3.2, 2.9, -2.6, 4.6, -3.5, 4.2), Fill = ruby, RenderTransform = pallet });
            Children.Add(new Polygon { Points = At(4.1, 2.3, 3.2, 2.9, 2.6, 4.6, 3.5, 4.2), Fill = ruby, RenderTransform = pallet });
            Disc(px, py, 0.75, Rgb(0xC9CDD2), steelLine, 0.2);

            Turning(WatchPaint.SkeletonShade("balance"), Under(SkeletonPlan.Balance), null);
            Turning(WatchPaint.SkeletonWheel("balance", gold), SkeletonPlan.Balance, balance);
            Turning(WatchPaint.SkeletonSheen("balance"), SkeletonPlan.Balance, null);
            // the hairspring: its inner end goes with the balance, its outer end is held, so it breathes
            var spring = new System.Windows.Shapes.Path { Stroke = Rgb(0x7F93C4), StrokeThickness = 0.36, StrokeLineJoin = PenLineJoin.Round };
            Children.Add(spring);

            Whole(WatchPaint.SkeletonBridges(gold));

            // the chapter ring's marks, in the metal of the watch (polished steel, or gold) on the dark ring: sticks,
            // and numerals at the quarters
            const string Din = "Bahnschrift";
            Brush blueLine = Rgb(0x0E1840), blueFace = Across(0x4A70DA, 0x223C96), blue = Rgb(0x2B49A8);
            Brush markLine = Rgb(gold ? 0x6E5420 : 0x2A2D31), markFace = gold ? Across(0xE2BE68, 0xA37C2C) : Across(0xD6D9DD, 0x9A9FA6), mark = Rgb(gold ? 0xCFAA55 : 0xC6CACF);
            for (int i = 0; i < 12; i++)
            {
                if (i % 3 == 0)
                {
                    string label = LabelAt(i);
                    Glyphs(56.5, i * 30, label, label.Length > 1 ? 7.0 : 7.6, Din, FontWeights.SemiBold).Fill = mark;
                }
                else
                {
                    var turn = new RotateTransform(i * 30, Mid, Mid);
                    var shadowTurn = new TransformGroup();
                    shadowTurn.Children.Add(turn);
                    shadowTurn.Children.Add(new TranslateTransform(0.4, 0.55));
                    var points = new PointCollection { new Point(Mid - 1.05, Mid - 59.3), new Point(Mid + 1.05, Mid - 59.3), new Point(Mid + 0.7, Mid - 54.1), new Point(Mid - 0.7, Mid - 54.1) };
                    Children.Add(new Polygon { Points = points, Fill = Rgb(0x000000, 0x40), RenderTransform = shadowTurn });
                    Children.Add(new Polygon { Points = points, Fill = markFace, Stroke = markLine, StrokeThickness = 0.2, RenderTransform = turn });
                }
                if (_h24)
                {
                    var (dx, dy) = P(56.5, i * 30 + 15);   // the odd hours of a 24-hour dial
                    Disc(dx, dy, 0.75, mark);
                }
            }

            // the hands: thin blued steel, two facets, a needle for the seconds; their shadows fall on the bridges
            AddShadowLayer();
            HandShape(_hour, blueFace, blueLine, 0.25, 0, 4.5, -2.15, -8, 0, -30, 2.15, -8);
            HandShape(_minute, blueFace, blueLine, 0.25, 0, 5.5, -1.7, -13, 0, -48.5, 1.7, -13);
            HandShape(_second, Rgb(0x4A70DA), null, 0, -0.5, 12.5, 0.5, 12.5, 0.28, 5, 0.2, -50, -0.2, -50, -0.28, 5);
            Disc(Mid, Mid, 2.1, Across(0xC9CDD2, 0x8F949B), Rgb(0x2A2D31), 0.3);
            Disc(Mid, Mid, 0.75, blue);

            double bx = Mid + SkeletonPlan.Balance.X, by = Mid + SkeletonPlan.Balance.Y;
            _movement = t =>
            {
                var train = Movement.TrainAngles(t);
                double seconds = t.TimeOfDay.TotalSeconds;
                barrel.Angle = train.Barrel;
                centre.Angle = train.Centre;
                third.Angle = train.Third;
                fourth.Angle = train.Fourth;
                escape.Angle = Movement.EscapeAngle(seconds);
                pallet.Angle = lie + SkeletonPlan.PalletSwing * Movement.PalletSwing(seconds);
                double swing = SkeletonPlan.BalanceSwing * Movement.BalanceSwing(seconds);
                balance.Angle = swing;
                spring.Data = Hairspring(bx, by, swing);
            };
        }

        /// <summary>The balance spring as a line: three and a half coils whose inner end is turned by the balance.</summary>
        private static Geometry Hairspring(double cx, double cy, double swingDegrees)
        {
            const int Steps = 112;
            const double Turns = 3.5, Inner = 2.6, Outer = 8.4;
            var g = new StreamGeometry();
            using (StreamGeometryContext c = g.Open())
            {
                for (int i = 0; i <= Steps; i++)
                {
                    double u = (double)i / Steps;
                    double a = (40 + swingDegrees * (1 - u)) * Math.PI / 180 + Turns * 2 * Math.PI * u;
                    double r = Inner + (Outer - Inner) * u;
                    var p = new Point(cx + r * Math.Sin(a), cy - r * Math.Cos(a));
                    if (i == 0) c.BeginFigure(p, false, false);
                    else c.LineTo(p, true, true);
                }
            }
            g.Freeze();
            return g;
        }
    }

    internal static partial class WatchPaint
    {
        private static readonly Dictionary<string, BitmapSource> Parts = new Dictionary<string, BitmapSource>();
        private static readonly Dab Clear = new Dab(0, 0, 0, 0);

        /// <summary>A square picture of the grid from -half to half, four pixels a unit, four samples a pixel; kept.</summary>
        private static BitmapSource Part(string key, double half, Func<double, double, Dab> at)
        {
            lock (Parts)
            {
                if (Parts.TryGetValue(key, out BitmapSource have)) return have;
                int n = (int)Math.Ceiling(2 * half * 4);
                double unit = 2 * half / n;
                var bytes = new byte[n * n * 4];
                for (int py = 0; py < n; py++)
                {
                    for (int px = 0; px < n; px++)
                    {
                        double r = 0, g = 0, b = 0, a = 0;
                        for (int s = 0; s < 4; s++)
                        {
                            Dab d = at((px + 0.25 + 0.5 * (s & 1)) * unit - half, (py + 0.25 + 0.5 * (s >> 1)) * unit - half);
                            r += d.R * d.A; g += d.G * d.A; b += d.B * d.A; a += d.A;
                        }
                        int i = (py * n + px) * 4;
                        bytes[i] = Byte(b / 4); bytes[i + 1] = Byte(g / 4); bytes[i + 2] = Byte(r / 4); bytes[i + 3] = Byte(a / 4);
                    }
                }
                BitmapSource made = BitmapSource.Create(n, n, 96, 96, PixelFormats.Pbgra32, null, bytes, n * 4);
                made.Freeze();
                Parts[key] = made;
                return made;
            }
        }

        public static BitmapSource SkeletonFloor(bool gold) => Part("floor" + gold, 70, (x, y) => FloorAt(x, y, gold));

        public static BitmapSource SkeletonBridges(bool gold) => Part("bridges" + gold, 70, (x, y) => BridgesAt(x, y, gold));

        public static BitmapSource SkeletonWheel(string name, bool gold)
        {
            Wheel w = WheelOf(name);
            // the Steel dial has brass wheels under steel bridges; the Gold dial has steel wheels under gilt bridges. The
            // escape wheel is steel and the balance is brass in both.
            bool brass = name == "balance" || (name != "escape" && !gold);
            return Part(name + brass, w.R + (w.Kind == BalanceKind ? 1.6 : 0.5), (x, y) => WheelAt(x, y, w, brass));
        }

        public static BitmapSource SkeletonSheen(string name)
        {
            Wheel w = WheelOf(name);
            double inner = w.Kind == BarrelKind ? 4.6 : w.RimIn, outer = w.R - w.Depth;
            return Part(name + "sheen", w.R + (w.Kind == BalanceKind ? 1.6 : 0.5), (x, y) => SheenAt(x, y, inner, outer, w.Hub));
        }

        /// <summary>The shadow a wheel throws on what lies under it: of its rim and its hub, soft.</summary>
        public static BitmapSource SkeletonShade(string name)
        {
            Wheel w = WheelOf(name);
            return Part(name + "shade", w.R + (w.Kind == BalanceKind ? 1.6 : 0.5), (x, y) =>
            {
                double r = Math.Sqrt(x * x + y * y);
                double rim = Step(w.RimIn - 0.9, w.RimIn + 0.2, r) * (1 - Step(w.R - w.Depth - 0.3, w.R + 0.3, r));
                double hub = 1 - Step(w.Hub - 0.5, w.Hub + 0.7, r);
                return new Dab(0, 0, 0, 0.42 * Math.Max(rim, hub));
            });
        }

        // ---- the metals ----

        private static Dab Brass(double v)
        {
            v = Math.Max(0.10, Math.Min(0.90, v));
            return new Dab(Math.Min(1, v * 1.03), v * 0.84, v * 0.50);
        }

        private static Dab Blend(Dab under, Dab over, double share) => new Dab(under.R + (over.R - under.R) * share, under.G + (over.G - under.G) * share, under.B + (over.B - under.B) * share, under.A);

        // ---- the wheels ----

        private const int WheelKind = 0, BarrelKind = 1, EscapeKind = 2, BalanceKind = 3;

        private struct Wheel
        {
            public int Kind, Teeth, Spokes, Leaves;
            public double R, Depth, RimIn, Hub, SpokeHalf, Pinion;
        }

        private static Wheel WheelOf(string name)
        {
            switch (name)
            {
                case "barrel": return new Wheel { Kind = BarrelKind, R = SkeletonPlan.BarrelR, Teeth = 84, Depth = 1.1, Hub = 4.6 };
                case "centre": return new Wheel { Kind = WheelKind, R = SkeletonPlan.CentreR, Teeth = 60, Depth = 1.0, RimIn = 12.2, Hub = 3.6, Spokes = 5, SpokeHalf = 0.85 };
                case "third": return new Wheel { Kind = WheelKind, R = SkeletonPlan.ThirdR, Teeth = 48, Depth = 0.9, RimIn = 8.6, Hub = 2.5, Spokes = 5, SpokeHalf = 0.7, Pinion = 1.5, Leaves = 8 };
                case "fourth": return new Wheel { Kind = WheelKind, R = SkeletonPlan.FourthR, Teeth = 44, Depth = 0.9, RimIn = 7.7, Hub = 2.3, Spokes = 4, SpokeHalf = 0.7, Pinion = 1.4, Leaves = 8 };
                case "escape": return new Wheel { Kind = EscapeKind, R = SkeletonPlan.EscapeR, Teeth = Movement.EscapeTeeth, Depth = 1.6, RimIn = 2.9, Hub = 1.3, Spokes = 3, SpokeHalf = 0.42, Pinion = 0.8, Leaves = 6 };
                default: return new Wheel { Kind = BalanceKind, R = SkeletonPlan.BalanceR, Depth = 0, RimIn = 11.2, Hub = 1.9, Spokes = 3, SpokeHalf = 0.72 };
            }
        }

        /// <summary>A wheel seen from above, its middle at (0, 0). Shaded the same all the way round, because the
        /// picture is turned; the light that does not turn is the sheen laid over it.</summary>
        private static Dab WheelAt(double x, double y, Wheel w, bool brass)
        {
            double r = Math.Sqrt(x * x + y * y);
            double th = Math.Atan2(x, -y);
            Func<double, Dab> metal = brass ? (Func<double, Dab>)Brass : Steel;
            double tone = brass ? 0.72 : 0.74;
            double root = w.R - w.Depth;
            double edge;   // how far inside the metal's edge this point lies

            if (w.Kind == BalanceKind)
            {
                // four timing weights on the rim
                for (int k = 0; k < 4; k++)
                {
                    double a = (45 + 90 * k) * Math.PI / 180;
                    double dx = x - (w.R + 0.15) * Math.Sin(a), dy = y + (w.R + 0.15) * Math.Cos(a);
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    if (d < 1.2 && r > w.R - 0.2) return metal(0.80 - 0.34 * Step(0.55, 1.2, d));
                }
            }
            if (r > w.R) return Clear;

            if (r > root)
            {
                // a tooth: narrower towards its tip; the escape wheel's teeth lean
                double up = (r - root) / w.Depth;
                double phase = th * w.Teeth / (2 * Math.PI) + (w.Kind == EscapeKind ? 0.46 * up : 0);
                phase -= Math.Floor(phase);
                double off = Math.Abs(phase - 0.5) * 2;
                double half = w.Kind == EscapeKind ? 0.40 - 0.25 * up : 0.66 - 0.30 * up;
                if (off > half) return Clear;
                edge = Math.Min((half - off) * Math.PI * r / w.Teeth, w.R - r);
            }
            else if (w.Kind == BarrelKind)
            {
                if (r > 17.4)
                {
                    edge = r - 17.4;
                    double v = tone - 0.30 * (1 - Step(0, 0.5, edge)) + 0.02 * Grain(r * 7.3);
                    return metal(v);
                }
                if (r > w.Hub)
                {
                    // the mainspring, seen through the open barrel: a blue-grey coil, dark between its turns
                    const double Pitch = 1.62;
                    double coil = (r - th / (2 * Math.PI) * Pitch) / Pitch;
                    coil -= Math.Floor(coil);
                    double band = Step(0.0, 0.14, coil) * (1 - Step(0.56, 0.70, coil));
                    double v = 0.05 + band * (0.40 + 0.10 * Math.Sin(coil / 0.63 * Math.PI));
                    v *= 1 - 0.5 * Step(15.6, 17.4, r);   // in the shade of the barrel's wall
                    return new Dab(v * 0.86, v * 0.96, v * 1.18);
                }
                edge = w.Hub - r;
                return Steel(0.56 - 0.26 * (1 - Step(0, 0.5, edge)));
            }
            else if (r >= w.RimIn) edge = w.Kind == BalanceKind ? Math.Min(r - w.RimIn, w.R - r) : r - w.RimIn;
            else if (r <= w.Hub) edge = w.Hub - r;
            else
            {
                // a spoke: wider at the hub, and it widens again where it meets the rim
                double period = 2 * Math.PI / w.Spokes;
                double a = th - period * Math.Round(th / period);
                double across = r * Math.Abs(Math.Sin(a));
                double u = (r - w.Hub) / (w.RimIn - w.Hub);
                double halfWidth = w.SpokeHalf * (1 + 0.55 * (1 - u) + 1.1 * Step(0.82, 1.0, u) * Step(0.82, 1.0, u));
                if (across > halfWidth) return Clear;
                edge = halfWidth - across;
            }

            double shade = tone - 0.32 * (1 - Step(0, 0.5, edge)) + 0.02 * Grain(r * 7.3);
            if (w.Pinion > 0 && r < w.Pinion + 0.3)
            {
                // the steel pinion on the wheel's arbor
                double leaves = 0.50 + 0.15 * Math.Cos(th * w.Leaves);
                return Steel(leaves - 0.32 * Step(w.Pinion - 0.25, w.Pinion + 0.3, r));
            }
            if (r < 0.75) return Steel(0.60 - 0.3 * Step(0.45, 0.75, r));   // the arbor's end
            return metal(shade);
        }

        /// <summary>The light on a wheel's rim (and hub), which stays put while the wheel turns under it: metal turned
        /// on a lathe shines in two opposite fans, along the light. Soft; never white.</summary>
        private static Dab SheenAt(double x, double y, double inner, double outer, double hub)
        {
            double r = Math.Sqrt(x * x + y * y);
            double band = Step(inner, inner + 0.5, r) * (1 - Step(outer - 0.5, outer, r));
            if (hub > 0) band = Math.Max(band, 1 - Step(hub - 0.6, hub - 0.1, r));
            if (band <= 0) return Clear;
            double deg = Math.Atan2(x, -y) * 180 / Math.PI;
            double fan = Math.Cos(2 * (deg - 315) * Math.PI / 180);
            return fan > 0 ? new Dab(1, 0.95, 0.82, 0.24 * fan * fan * band) : new Dab(0, 0, 0, 0.26 * fan * fan * band);
        }

        // ---- the floor: the shadow under the watch, the bezel, the movement's bottom plate ----

        private static Dab FloorAt(double x, double y, bool gold)
        {
            double r = Math.Sqrt(x * x + y * y);
            if (r > Case) return ShadowUnder(x, y);
            double nx = r > 0 ? x / r : 0, ny = r > 0 ? y / r : 0;
            double lit = -0.6 * nx - 0.8 * ny;
            double deg = Math.Atan2(x, -y) * 180 / Math.PI;
            if (deg < 0) deg += 360;
            Func<double, Dab> metal = gold ? (Func<double, Dab>)Gold : Steel;

            if (r > 62.2)
            {
                // the polished bezel, round like a ring (as the Classic)
                double across = (r - 62.2) / (Case - 62.2);
                double tilt = -Math.Cos(Math.PI * across);
                double facing = tilt * lit;
                double v = (gold ? 0.58 : 0.50) + (gold ? 0.26 : 0.33) * facing + 0.12 * Math.Sin(Math.PI * across) + 0.18 * Math.Pow(Math.Max(0, facing), 5) + 0.07 * Math.Cos(3 * (deg - 25) * Math.PI / 180);
                v -= 0.30 * Step(Case - 0.5, Case, r);
                return metal(v);
            }
            if (r > 61.2) return metal(0.30 - 0.08 * lit);

            // the bottom plate: dark, with the small overlapping circles a movement's plate is ground with
            const double Spot = 4.6;
            double row = Math.Round(y / (Spot * 0.866));
            double cx = (Math.Round(x / Spot - 0.5 * (row % 2 == 0 ? 0 : 1)) + 0.5 * (row % 2 == 0 ? 0 : 1)) * Spot, cy = row * Spot * 0.866;
            double sx = x - cx, sy = y - cy, sr = Math.Sqrt(sx * sx + sy * sy);
            double spotDeg = Math.Atan2(sx, -sy) * 180 / Math.PI;
            double ground = 0.095 + 0.020 * Math.Cos(2 * (spotDeg - 315) * Math.PI / 180) * Step(0.15, 0.9, sr) - 0.022 * Step(Spot * 0.42, Spot * 0.60, sr);
            // each wheel turns in a sink of its own, a little deeper than the plate
            ground *= 1 - 0.42 * Sink(x, y, 0, 0, SkeletonPlan.CentreR) ;
            ground *= 1 - 0.42 * Sink(x, y, SkeletonPlan.Barrel.X, SkeletonPlan.Barrel.Y, SkeletonPlan.BarrelR);
            ground *= 1 - 0.42 * Sink(x, y, SkeletonPlan.Third.X, SkeletonPlan.Third.Y, SkeletonPlan.ThirdR);
            ground *= 1 - 0.42 * Sink(x, y, SkeletonPlan.Fourth.X, SkeletonPlan.Fourth.Y, SkeletonPlan.FourthR);
            ground *= 1 - 0.42 * Sink(x, y, SkeletonPlan.Escape.X, SkeletonPlan.Escape.Y, SkeletonPlan.EscapeR);
            ground *= 1 - 0.42 * Sink(x, y, SkeletonPlan.Balance.X, SkeletonPlan.Balance.Y, SkeletonPlan.BalanceR);
            return gold ? new Dab(ground * 1.10, ground * 0.98, ground * 0.86) : new Dab(ground * 0.94, ground, ground * 1.10);
        }

        private static double Sink(double x, double y, double cx, double cy, double radius)
        {
            double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - radius - 0.9;
            return 1 - Step(-0.5, 0.5, d);
        }

        // ---- the bridges and the chapter ring ----

        private static double Smin(double a, double b, double k)
        {
            double h = Math.Max(k - Math.Abs(a - b), 0) / k;
            return Math.Min(a, b) - h * h * k * 0.25;
        }

        private static double Smax(double a, double b, double k) => -Smin(-a, -b, k);

        private static double Round(double x, double y, double cx, double cy, double radius)
            => Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) - radius;

        /// <summary>The distance to an arm from (ax, ay) to (bx, by), half as wide as ra at its start and rb at its end.</summary>
        private static double Arm(double x, double y, double ax, double ay, double bx, double by, double ra, double rb)
        {
            double vx = bx - ax, vy = by - ay;
            double t = Math.Max(0, Math.Min(1, ((x - ax) * vx + (y - ay) * vy) / (vx * vx + vy * vy)));
            double dx = x - ax - t * vx, dy = y - ay - t * vy;
            return Math.Sqrt(dx * dx + dy * dy) - (ra + (rb - ra) * t);
        }

        // where the bridges' screws and jewels are: x, y, radius, and for a screw the turn of its slot
        private static readonly double[][] Screws =
        {
            new[] { -40.9, -22.8, 1.75, 25 }, new[] { -9.8, -46.2, 1.75, 110 },     // the barrel bridge
            new[] { 37.6, -26.7, 1.75, 70 }, new[] { 46.6, 5.9, 1.75, 150 },         // the third and fourth wheels' fingers
            new[] { 35.3, 30.6, 1.6, 15 },                                           // the escape wheel's cock
            new[] { -2.9, 47.0, 1.9, 95 },                                           // the balance cock
            new[] { -41.0, 20.5, 1.75, 135 }, new[] { -27.0, 37.5, 1.75, 50 },      // the plate
            new[] { -12.0, -20.2, 3.0, 62 }                                          // the barrel's arbor
        };
        private static readonly double[][] Jewels =
        {
            new[] { 15.0, -8.0, 1.35 }, new[] { 20.4, 3.6, 1.35 }, new[] { 17.4, 14.7, 1.2 }, new[] { 4.0, 31.0, 1.7 }, new[] { -27.0, 12.5, 1.35 }
        };

        /// <summary>How far (x, y) is from the edge of the nearest bridge: negative on a bridge.</summary>
        private static double BridgeDistance(double x, double y)
        {
            const double K = 1.8;
            Point b = SkeletonPlan.Barrel, t = SkeletonPlan.Third, f = SkeletonPlan.Fourth, e = SkeletonPlan.Escape, bal = SkeletonPlan.Balance;

            // the barrel bridge: a ring over the arbor and two arms out to the rim
            // every bridge is a finger: slim at the jewel it holds, broad at its foot under the rim, where its screw is
            double barrel = Round(x, y, b.X, b.Y, 5.5);
            barrel = Smin(barrel, Arm(x, y, b.X, b.Y, -48.1, -23.5, 2.2, 4.5), K);
            barrel = Smin(barrel, Arm(x, y, b.X, b.Y, -9.3, -52.7, 2.2, 4.5), K);

            // the third wheel's finger and the fourth wheel's
            double train = Smin(Round(x, y, t.X, t.Y, 3.5), Arm(x, y, t.X, t.Y, 43.3, -31.4, 1.9, 4.4), K);
            train = Math.Min(train, Smin(Round(x, y, f.X, f.Y, 3.5), Arm(x, y, f.X, f.Y, 53.1, 6.5, 1.9, 4.4), K));

            // the escape wheel's cock and the balance cock
            double escape = Smin(Round(x, y, e.X, e.Y, 3.0), Arm(x, y, e.X, e.Y, 40.4, 35.1, 1.6, 3.9), K);
            double cock = Smin(Round(x, y, bal.X, bal.Y, 4.3), Arm(x, y, bal.X, bal.Y, -5.6, 53.2, 2.4, 4.6), K);

            // the plate at the lower left: a piece of the rim's ring, cut away round the centre wheel, the barrel and
            // the balance; an arm from it carries the middle
            double r = Math.Sqrt(x * x + y * y);
            double deg = Math.Atan2(x, -y) * 180 / Math.PI;
            double off = deg - 242;
            while (off > 180) off -= 360;
            while (off < -180) off += 360;
            double side = r * Math.Sin(Math.Max(-90, Math.Min(90, Math.Abs(off) - 34)) * Math.PI / 180);
            double plate = Smax(side, 19.6 - r, 2.2);
            plate = Smax(plate, 15.8 - Math.Sqrt((x - bal.X) * (x - bal.X) + (y - bal.Y) * (y - bal.Y)), 2.2);
            plate = Smax(plate, 23.4 - Math.Sqrt((x - b.X) * (x - b.X) + (y - b.Y) * (y - b.Y)), 2.2);
            plate = Math.Max(plate, r - 54);
            plate = Smin(plate, Arm(x, y, 0, 0, -24, 16, 2.0, 3.4), K);
            plate = Smin(plate, Round(x, y, 0, 0, 4.4), K);

            return Math.Min(Math.Min(barrel, train), Math.Min(Math.Min(escape, cock), plate));
        }

        private static Dab BridgesAt(double x, double y, bool gold)
        {
            double r = Math.Sqrt(x * x + y * y);
            if (r > 61.2) return Clear;
            double nx = r > 0 ? x / r : 0, ny = r > 0 ? y / r : 0;
            double lit = -0.6 * nx - 0.8 * ny;
            double deg = Math.Atan2(x, -y) * 180 / Math.PI;
            if (deg < 0) deg += 360;
            Func<double, Dab> metal = gold ? (Func<double, Dab>)Gold : Steel;

            if (r >= SkeletonPlan.Open)
            {
                // the chapter ring: a slope up from the opening, then a flat brushed round and round, with the minute
                // track cut into it; darker under the bezel at the top left
                if (r < SkeletonPlan.Open + 1.2) return metal(0.62 - 0.22 * lit);   // the polished slope round the opening
                // the flat: dark, brushed round and round; the minute track is cut through to the metal
                double v = 0.165 + 0.045 * Math.Cos(2 * (deg - 315) * Math.PI / 180)
                    + 0.012 * Grain(r * 13 + 2.2 * Math.Sin(deg * Math.PI / 90)) + 0.008 * Grain(r * 41 + 7);
                v *= 1 - Step(56.5, 61.2, r) * (0.16 + 0.22 * Math.Max(lit, -0.5));   // under the bezel
                v *= 1 - 0.5 * (1 - Step(0, 0.5, r - SkeletonPlan.Open - 1.2));         // the groove beside the slope
                Dab flat = gold ? new Dab(v * 1.08, v * 0.98, v * 0.84) : new Dab(v * 0.94, v, v * 1.10);
                if (r > 58.9 && r < 60.4)
                {
                    double step = deg / 6 - Math.Round(deg / 6);                 // from the nearest minute, in minutes
                    bool five = (int)Math.Round(deg / 6) % 5 == 0;
                    double across = Math.Abs(step) * 6 * Math.PI / 180 * r;
                    double cut = 1 - Step(five ? 0.17 : 0.09, five ? 0.30 : 0.20, across);
                    flat = Blend(flat, metal(0.62), cut);
                }
                return flat;
            }

            // what the ring shades: the light comes from the top left, so its shadow lies inside the opening there
            double ringShade = Step(-0.6, 2.4, Math.Sqrt((x - 1.1) * (x - 1.1) + (y - 1.7) * (y - 1.7)) - SkeletonPlan.Open);
            double d = BridgeDistance(x, y);
            if (d >= 0)
            {
                double a = 0.58 * (1 - Step(-0.5, 1.9, BridgeDistance(x - 1.1, y - 1.7)));
                return new Dab(0, 0, 0, 1 - (1 - a) * (1 - 0.5 * ringShade));
            }

            // on a bridge. Its flat top has Geneva stripes: bands across it, each going from light to dark
            const double Band = 5.4;
            double u = (x * 0.906 + y * 0.423) / Band, along = -x * 0.423 + y * 0.906;
            double inBand = u - Math.Floor(u);
            double top = (gold ? 0.56 : 0.52) + 0.21 * inBand * (1 - Step(0.93, 1.0, inBand))
                         + 0.016 * Grain(along * 2.3 + Math.Floor(u) * 19) + 0.012 * Grain(u * Band * 9);
            Dab here = metal(top);

            // its edge is cut at a slope and polished: light where the slope faces the light, dark where it faces away
            const double Slope = 0.95;
            if (d > -Slope)
            {
                const double H = 0.06;
                double gx = BridgeDistance(x + H, y) - BridgeDistance(x - H, y), gy = BridgeDistance(x, y + H) - BridgeDistance(x, y - H);
                double gl = Math.Sqrt(gx * gx + gy * gy);
                double facing = gl > 0 ? (-0.6 * gx - 0.8 * gy) / gl : 0;
                here = metal(0.57 + 0.36 * facing);
            }

            // jewels in their gold settings, and screws
            foreach (double[] j in Jewels)
            {
                double dx = x - j[0], dy = y - j[1], dist = Math.Sqrt(dx * dx + dy * dy), stone = j[2];
                if (dist > stone * 1.75) continue;
                if (dist > stone)
                {
                    double across = (dist - stone) / (stone * 0.75);
                    double facing = -Math.Cos(Math.PI * across) * (-0.6 * dx - 0.8 * dy) / dist;
                    here = Gold(0.60 + 0.25 * facing + 0.10 * Math.Sin(Math.PI * across) - 0.30 * Step(0.82, 1.0, across));
                }
                else
                {
                    // a ruby: deep red, lighter where the light catches its dome, a dark hole for the pivot
                    double hx = dx + 0.34 * stone, hy = dy + 0.40 * stone;
                    double glow = 1 - Step(0, 0.75 * stone, Math.Sqrt(hx * hx + hy * hy));
                    double rim = dist / stone;
                    double red = 0.46 + 0.36 * glow - 0.20 * rim * rim;
                    here = new Dab(red, 0.03 + 0.20 * glow * glow, 0.10 + 0.16 * glow * glow);
                    if (dist < 0.30 * stone) here = new Dab(0.16, 0.02, 0.04);
                }
            }
            foreach (double[] s in Screws)
            {
                double dx = x - s[0], dy = y - s[1], dist = Math.Sqrt(dx * dx + dy * dy), head = s[2];
                if (dist > head + 0.45) continue;
                if (dist > head) { here = Blend(here, new Dab(0, 0, 0), 0.55); continue; }   // the sink the head sits in
                double v = 0.66 + 0.10 * (-0.6 * dx - 0.8 * dy) / head;
                if (dist > 0.76 * head) v = 0.56 + 0.30 * (-0.6 * dx - 0.8 * dy) / dist;       // the head's rounded edge
                double turn = s[3] * Math.PI / 180;
                double slot = dx * Math.Cos(turn) + dy * Math.Sin(turn);                        // across the slot
                if (Math.Abs(slot) < 0.20 * head) v = 0.13;
                else if (slot > 0 && slot < 0.20 * head + 0.28) v += 0.10;                      // the slot's far lip
                here = Steel(v);
            }

            double shade = 1 - 0.40 * ringShade;
            return new Dab(here.R * shade, here.G * shade, here.B * shade);
        }
    }
}
