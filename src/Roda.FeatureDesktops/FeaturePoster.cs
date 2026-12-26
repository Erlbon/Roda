// Roda addition (new file, 11 Dec 2026). Licensed under the Apache License 2.0.
// The feature desktops' posters: a picture for each kind behind the wallpaper's name and programs, so a screen with
// nothing on it yet looks like something (the owner: "They look very boring to start with. The Games desktop had a good
// idea - a poster graphic"). The games library has the games' own pictures, and one of these until a game is picked; the
// web games have no wide pictures of their own, so theirs stays.
// They are drawn here, as vectors, so they are sharp on every screen, need no picture files and have no one else's rights in them. Drawn once for each kind,
// frozen and kept: nothing moves, so nothing wakes an idle Roda (W10).

using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Roda.FeatureDesktops
{
    public static class FeaturePoster
    {
        /// <summary>The share of the screen the poster takes, at the top; the rest is left for programs, menus and windows
        /// (the owner, 11 Dec 2026: "Only use the top 40%").</summary>
        public const double Share = 0.4;

        /// <summary>The canvas is this high, and as wide as the area's shape asks for, at least <see cref="Least"/>: a wide
        /// band shows the whole motif with more sky at its left, where the name is.</summary>
        public const double Height = 900, Least = 1600;

        private const double Cy = 420;                          // the middle of every motif
        private const double FromRight = 520;
        private static double Width = Least;                    // the canvas being drawn
        private static double Cx => Width - FromRight;
        private static double Dx => Width - Least;              // how far a motif drawn for the least width moves right

        private static readonly Dictionary<string, Drawing> Made = new Dictionary<string, Drawing>();

        /// <summary>The middle of the motif on the canvas for this area.</summary>
        public static Point Middle(Size area) => new Point(CanvasWidth(area) - FromRight, Cy);

        public static double CanvasWidth(Size area) =>
            area.Width > 0 && area.Height > 0 ? Math.Max(Least, Math.Round(Height * area.Width / area.Height)) : Least;

        /// <summary>The kind's poster for an area of this size. A kind without one gets Roda's wheel.</summary>
        public static Brush For(string kind, Size area)
        {
            var brush = new DrawingBrush(Picture(kind, CanvasWidth(area)))
            {
                Viewbox = View(area),
                ViewboxUnits = BrushMappingMode.Absolute,
                Stretch = Stretch.Fill,   // the view has the area's shape already
            };
            brush.Freeze();
            return brush;
        }

        /// <summary>The part of the canvas an area of this size shows: all of it, or on a narrower area the part with the
        /// motif a little right of the middle.</summary>
        public static Rect View(Size area)
        {
            double width = CanvasWidth(area);
            if (!(area.Width > 0 && area.Height > 0)) return new Rect(0, 0, width, Height);
            double w = Math.Min(width, Height * area.Width / area.Height);
            return new Rect(Math.Clamp(Middle(area).X - w * 0.55, 0, width - w), 0, w, Height);
        }

        private static Drawing Picture(string kind, double width)
        {
            string key = (kind ?? "").ToLowerInvariant();
            string kept = key + "/" + width.ToString(System.Globalization.CultureInfo.InvariantCulture);
            if (Made.TryGetValue(kept, out Drawing made)) return made;

            Width = width;
            var art = new DrawingGroup();
            using (DrawingContext dc = art.Open())
            {
                dc.PushClip(new RectangleGeometry(new Rect(0, 0, Width, Height)));
                switch (key)
                {
                    case FeatureKinds.Media: Media(dc); break;
                    case FeatureKinds.Machine: Machine(dc); break;
                    case FeatureKinds.Hardware: Hardware(dc); break;
                    case FeatureKinds.Web: Web(dc); break;
                    case FeatureKinds.Ai: Ai(dc); break;
                    case FeatureKinds.Games: Games(dc); break;
                    default: Wheel(dc); break;
                }
                dc.Pop();
            }
            art.Freeze();
            Made[kept] = art;
            return art;
        }

        /// <summary>The screen's whole area: the poster with the kind's name over the top of it, and a quiet field under it.
        /// What is returned is the top of that field, for the programs.</summary>
        public static StackPanel Fill(Grid root, string kind)
        {
            root.Background = Ground(kind);
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(Share, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1 - Share, GridUnitType.Star) });
            var band = new Grid();
            Band(band, kind);
            root.Children.Add(band);
            var under = new StackPanel { VerticalAlignment = VerticalAlignment.Top };
            Grid.SetRow(under, 1);
            root.Children.Add(under);
            band.SizeChanged += (s, e) => { double edge = Edge(e.NewSize); under.Margin = new Thickness(edge, edge * 0.7, edge, 0); };
            return under;
        }

        /// <summary>The poster alone, filling the panel, with nothing written on it.</summary>
        public static void Backdrop(Grid band, string kind)
        {
            band.ClipToBounds = true;
            // the poster has its own colours whatever the theme, as the games library has, so the text is always light;
            // darker towards the lower left, where the name is
            var shade = new LinearGradientBrush(Color.FromArgb(0xb0, 0x05, 0x06, 0x12), Color.FromArgb(0, 0x05, 0x06, 0x12), new Point(0, 1), new Point(0.4, 0.2));
            shade.Freeze();
            band.Children.Add(new Border { Background = shade, IsHitTestVisible = false });
            band.SizeChanged += (s, e) => band.Background = For(kind, e.NewSize);
        }

        /// <summary>The poster with the kind's name large in its lower left corner.</summary>
        public static void Band(Grid band, string kind)
        {
            Backdrop(band, kind);

            var corner = new StackPanel { HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom };
            var rule = new Border { Background = Solid("#E0A040", 1), HorizontalAlignment = HorizontalAlignment.Left };
            var name = new TextBlock
            {
                Text = FeatureKinds.DisplayName(kind),
                FontFamily = new FontFamily("Bahnschrift"),
                FontWeight = FontWeights.Bold,
                Foreground = Solid("#F4F6FB", 1),
                HorizontalAlignment = HorizontalAlignment.Left,
            };
            corner.Children.Add(rule);
            corner.Children.Add(name);
            band.Children.Add(corner);

            // sized by the band, so it is whole on a small panel (480 x 320, 1920 x 480) too
            band.SizeChanged += (s, e) =>
            {
                name.FontSize = Math.Clamp(Math.Min(e.NewSize.Height, e.NewSize.Width * 0.6) * 0.17, 24, 120);
                rule.Width = name.FontSize * 0.9;
                rule.Height = Math.Max(3, name.FontSize * 0.06);
                double edge = Edge(e.NewSize);
                corner.Margin = new Thickness(edge, 0, edge, edge * 0.4);
                name.Margin = new Thickness(0, name.FontSize * 0.06, 0, 0);
            };
        }

        private static double Edge(Size band) => Math.Clamp(Math.Min(band.Height, band.Width * 0.6) * 0.08, 12, 60);

        /// <summary>The field under the poster: the poster's own darkest colour.</summary>
        public static Brush Ground(string kind) => Solid((kind ?? "").ToLowerInvariant() switch
        {
            FeatureKinds.Media => "#160824",
            FeatureKinds.Machine => "#0B0D24",
            FeatureKinds.Hardware => "#04191D",
            FeatureKinds.Web => "#06163A",
            FeatureKinds.Ai => "#100B2C",
            FeatureKinds.Games => "#0A0726",
            _ => "#171220",
        });

        #region The posters

        /// <summary>A controller over a neon floor, with invaders in the sky.</summary>
        private static void Games(DrawingContext dc)
        {
            const double horizon = 610;
            Sky(dc, "#05081F", "#0C1F5C", "#2A3FA8", "#B03AA8");
            Stars(dc, 130, horizon, 21);
            int[] crab = { 0x104, 0x088, 0x1FC, 0x376, 0x7FF, 0x5FD, 0x505, 0x0D8 };
            var places = new (double X, double Y, double Dot, string Colour)[]
                { (150, 110, 9, "#5CF2E0"), (340, 110, 9, "#5CF2E0"), (530, 110, 9, "#5CF2E0"), (245, 250, 9, "#FF6FC4"), (435, 250, 9, "#FF6FC4"), (1440, 90, 7, "#FFD36A") };
            foreach (var p in places)
                for (int r = 0; r < crab.Length; r++)
                    for (int c = 0; c < 11; c++)
                        if ((crab[r] >> c & 1) == 1) dc.DrawRectangle(Solid(p.Colour, 0.9), null, new Rect(p.X + c * p.Dot, p.Y + r * p.Dot, p.Dot + 0.3, p.Dot + 0.3));

            // the floor
            dc.DrawRectangle(Down("#2A0F52", "#0A0726"), null, new Rect(0, horizon, Width, Height - horizon));
            dc.PushClip(new RectangleGeometry(new Rect(0, horizon, Width, Height - horizon)));
            for (int i = -30 - (int)(Dx / 14); i <= 30; i++) dc.DrawLine(Line("#FF5CC8", 0.6, 2.5), new Point(Cx + i * 14, horizon), new Point(Cx + i * 170, Height));
            for (int i = 0; i < 12; i++) { double y = horizon + 290 * Math.Pow(i / 11.0, 2); dc.DrawLine(Line("#FF5CC8", 0.3 + i * 0.04, 2.5), new Point(0, y), new Point(Width, y)); }
            dc.Pop();
            dc.DrawLine(Line("#FFC2EC", 0.95, 5), new Point(0, horizon), new Point(Width, horizon));
            Glow(dc, Cx, Cy, 560, "#6FD8FF", 0.6);

            // the controller
            dc.DrawEllipse(Solid("#000000", 0.35), null, new Point(Cx, 745), 330, 34);
            dc.PushTransform(new TranslateTransform(Cx, Cy));
            dc.PushTransform(new RotateTransform(-9));
            dc.PushTransform(new ScaleTransform(1.22, 1.22));
            foreach (int side in new[] { -1, 1 })
                dc.DrawRoundedRectangle(Solid("#8FA6E8", 1), null, new Rect(side * 195 - 70, -162, 140, 80), 30, 30);
            Geometry body = Shape(new Point(-150, -125), true, s =>
            {
                s.LineTo(new Point(150, -125), true, false);
                s.BezierTo(new Point(230, -152), new Point(300, -112), new Point(320, -20), true, false);
                s.BezierTo(new Point(350, 90), new Point(375, 190), new Point(330, 218), true, false);
                s.BezierTo(new Point(280, 248), new Point(225, 150), new Point(165, 108), true, false);
                s.LineTo(new Point(-165, 108), true, false);
                s.BezierTo(new Point(-225, 150), new Point(-280, 248), new Point(-330, 218), true, false);
                s.BezierTo(new Point(-375, 190), new Point(-350, 90), new Point(-320, -20), true, false);
                s.BezierTo(new Point(-300, -112), new Point(-230, -152), new Point(-150, -125), true, false);
            });
            dc.DrawGeometry(Down("#FBFCFF", "#B9C6EE"), Line("#FFFFFF", 0.9, 3), body);
            dc.DrawRoundedRectangle(Solid("#1A2354", 1), null, new Rect(-80, -100, 160, 70), 14, 14);
            dc.DrawRoundedRectangle(Solid("#5CF2E0", 1), null, new Rect(-58, -71, 116, 11), 5, 5);
            dc.DrawRoundedRectangle(Solid("#1A2354", 1), null, new Rect(-258, -46, 116, 40), 9, 9);
            dc.DrawRoundedRectangle(Solid("#1A2354", 1), null, new Rect(-220, -84, 40, 116), 9, 9);
            Disc(dc, 200, -72, 23, "#FFC53D");
            Disc(dc, 200, 20, 23, "#37C98B");
            Disc(dc, 154, -26, 23, "#3E8BFF");
            Disc(dc, 246, -26, 23, "#FF4F6E");
            foreach (int x in new[] { -92, 92 })
            {
                Disc(dc, x, 48, 50, "#1A2354");
                Disc(dc, x, 44, 36, "#3A478C");
                Disc(dc, x, 42, 24, "#4C5BA8");
            }
            dc.Pop();
            dc.Pop();
            dc.Pop();
        }


        /// <summary>A record on the turntable in a burst of light, over the bars of an equaliser.</summary>
        private static void Media(DrawingContext dc)
        {
            Sky(dc, "#1B0A2E", "#6A1B4D", "#C93A4A", "#F7874A");
            for (int i = 0; i < 20; i++) dc.DrawGeometry(Solid("#FFD9A0", 0.10), null, Wedge(Cx, Cy, Width, i * 18, 9));
            Glow(dc, Cx, Cy, 560, "#FFC878", 0.55);

            dc.DrawEllipse(Solid("#000000", 0.28), null, new Point(Cx + 14, Cy + 22), 338, 338);
            Disc(dc, Cx, Cy, 334, "#150A1C");
            for (int r = 324; r > 136; r -= 9) dc.DrawEllipse(null, Line("#FFFFFF", r % 4 == 0 ? 0.13 : 0.06, 1.6), new Point(Cx, Cy), r, r);
            dc.PushClip(new EllipseGeometry(new Point(Cx, Cy), 330, 330));
            foreach (double a in new[] { -62.0, 118.0 })
            {
                dc.DrawGeometry(Solid("#FFFFFF", 0.07), null, Wedge(Cx, Cy, 340, a, 34));
                dc.DrawGeometry(Solid("#FFFFFF", 0.08), null, Wedge(Cx, Cy, 340, a + 10, 14));
            }
            dc.Pop();
            Disc(dc, Cx, Cy, 122, "#F2A63B");
            dc.DrawEllipse(null, Line("#7A1F3F", 1, 5), new Point(Cx, Cy), 104, 104);
            Poly(dc, "#3A0F2C", Cx - 28, Cy - 48, Cx + 52, Cy, Cx - 28, Cy + 48);

            // the arm
            Path(dc, Line("#000000", 0.25, 18), Cx + 412, Cy - 292, Cx + 412, Cy + 8, Cx + 262, Cy + 152);
            Path(dc, Line("#F6E3C5", 1, 13), Cx + 400, Cy - 304, Cx + 400, Cy, Cx + 250, Cy + 142);
            Disc(dc, Cx + 400, Cy - 304, 44, "#F6E3C5");
            Disc(dc, Cx + 400, Cy - 304, 21, "#6A1B4D");
            Path(dc, Line("#F2A63B", 1, 30), Cx + 264, Cy + 129, Cx + 230, Cy + 161);

            for (int i = 0; i * 36 < Width; i++)
            {
                double h = 70 + 78 * Math.Abs(Math.Sin(i * 0.43) + 0.6 * Math.Sin(i * 1.27 + 1));
                dc.DrawRectangle(Solid("#5A1442", 0.75), null, new Rect(i * 36, Height - h - 34, 28, h + 34));
            }
            for (int i = 0; i * 36 < Width; i++)
            {
                double h = 36 + 72 * Math.Abs(Math.Sin(i * 0.61 + 2) + 0.5 * Math.Sin(i * 1.9));
                dc.DrawRectangle(Solid("#1B0A2E"), null, new Rect(i * 36, Height - h, 28, h));
            }
        }

        /// <summary>A city at sunset whose towers are racks of machines with their lamps lit.</summary>
        private static void Machine(DrawingContext dc)
        {
            Sky(dc, "#141238", "#4A2468", "#C5486A", "#FFA660");
            Stars(dc, 70, 300, 7);
            Glow(dc, Cx, 470, 620, "#FFD08A", 0.6);
            dc.DrawEllipse(Down("#FFF0B8", "#FF9C5B"), null, new Point(Cx, 470), 270, 270);
            for (int i = 0; i < 4; i++)   // thin clouds over the sun
                dc.DrawRoundedRectangle(Solid("#C5486A", 0.75), null, new Rect(Cx - 340 + i * 90, 500 + i * 46, 420 + i * 50, 8 + i * 3), 8, 8);

            var rnd = new Random(11);
            Towers(dc, rnd, "#7E3568", 640, 60, 150, 50, 90, 0);
            Towers(dc, rnd, "#40235C", 690, 70, 260, 70, 120, 0.25);
            // the near racks: tall at the edges and behind the motif's sides, low in front of the sun and the name
            for (double x = -30; x < Dx - 30; x += 175)
            {
                double h = rnd.Next(150, 330);
                Rack(dc, rnd, x, Height - h, 160, h);
            }
            foreach (var t in new[] { (-30, 150, 470), (640, 120, 450), (770, 96, 330), (1290, 130, 400), (1430, 190, 640) })
                Rack(dc, rnd, Dx + t.Item1, Height - t.Item3, t.Item2, t.Item3);
            foreach (var t in new[] { (120, 150, 230), (270, 190, 180), (460, 170, 250), (866, 150, 200), (1016, 130, 250), (1146, 144, 180) })
                Rack(dc, rnd, Dx + t.Item1, Height - t.Item3, t.Item2, t.Item3);
        }

        /// <summary>A processor with a gauge on its lid, and the board's traces running out from it.</summary>
        private static void Hardware(DrawingContext dc)
        {
            Sky(dc, "#031A1E", "#06343A", "#0A5450", "#0B3B40");
            for (int x = 0; x <= Width; x += 40) dc.DrawLine(Line("#7FE8D0", 0.05, 1), new Point(x, 0), new Point(x, Height));
            for (int y = 20; y <= Height; y += 40) dc.DrawLine(Line("#7FE8D0", 0.05, 1), new Point(0, y), new Point(Width, y));
            Glow(dc, Cx, Cy, 700, "#2FD6B5", 0.5);

            const double half = 215;
            for (int side = 0; side < 4; side++)
            {
                dc.PushTransform(new RotateTransform(side * 90, Cx, Cy));
                for (int i = -5; i <= 5; i++)
                {
                    // out of the chip, aside at 45 degrees, on to a pad
                    double y = Cy + i * 34, aside = i * 26, x1 = Cx + half + 40 + (5 - Math.Abs(i)) * 14, x2 = x1 + Math.Abs(aside);
                    double end = x2 + 60 + ((i * 7 + 70 + side * 3) % 5) * 95 + (i % 2 == 0 ? 300 : 0);
                    if (side == 2 && i < -2) end = x2 + 60;   // not through the name
                    string colour = (i + side) % 3 == 0 ? "#F2A63B" : "#37C9AE";
                    Path(dc, Line(colour, 0.85, 6), Cx + half, y, x1, y, x2, y + aside, end, y + aside);
                    dc.DrawEllipse(Solid("#04262A"), Line(colour, 1, 6), new Point(end, y + aside), 11, 11);
                    dc.DrawRectangle(Solid("#E9C98A"), null, new Rect(Cx + half - 4, y - 8, 26, 16));
                }
                dc.Pop();
            }

            dc.DrawRoundedRectangle(Solid("#000000", 0.35), null, new Rect(Cx - half + 12, Cy - half + 20, half * 2, half * 2), 20, 20);
            dc.DrawRoundedRectangle(Solid("#0A1A1E"), Line("#2E6F6A", 1, 4), new Rect(Cx - half, Cy - half, half * 2, half * 2), 20, 20);
            dc.DrawRoundedRectangle(Down("#24484C", "#102A2F"), Line("#4FA79B", 0.8, 3), new Rect(Cx - 172, Cy - 172, 344, 344), 34, 34);
            Poly(dc, "#F2A63B", Cx - 200, Cy + 200, Cx - 200, Cy + 176, Cx - 176, Cy + 200);   // pin 1

            // the gauge: from lower left round to lower right, cool to hot
            string[] heat = { "#37C9AE", "#37C9AE", "#37C9AE", "#8FD06A", "#8FD06A", "#F2C84B", "#F2A63B", "#F0703C", "#E8443C" };
            for (int i = 0; i < heat.Length; i++) Arc(dc, Line(heat[i], 1, 26, false), Cx, Cy + 12, 118, 150 + i * 26.7, 23);
            for (int i = 0; i <= 18; i++)
                dc.DrawLine(Line("#D8F5EC", i % 3 == 0 ? 0.9 : 0.4, 3), At(Cx, Cy + 12, 82, 150 + i * 13.33), At(Cx, Cy + 12, i % 3 == 0 ? 94 : 90, 150 + i * 13.33));
            Point tip = At(Cx, Cy + 12, 100, 318), l = At(Cx, Cy + 12, 12, 228), rr = At(Cx, Cy + 12, 12, 48);
            Poly(dc, "#FFF4DC", l.X, l.Y, tip.X, tip.Y, rr.X, rr.Y);
            Disc(dc, Cx, Cy + 12, 20, "#FFF4DC");
            Disc(dc, Cx, Cy + 12, 8, "#102A2F");
        }

        /// <summary>The globe over the sea, with lines from place to place and a paper plane on its way round.</summary>
        private static void Web(DrawingContext dc)
        {
            Sky(dc, "#071338", "#0D3C7A", "#1F86B0", "#8FE0D0");
            Stars(dc, 90, 420, 3);
            Glow(dc, Cx, Cy, 640, "#8FF0FF", 0.5);
            const double r = 310;
            dc.DrawEllipse(Round("#3FC0D8", "#0B3F86", 0.35, 0.3), null, new Point(Cx, Cy), r, r);
            dc.PushClip(new EllipseGeometry(new Point(Cx, Cy), r, r));
            dc.PushTransform(new RotateTransform(-18, Cx, Cy));
            Pen grid = Line("#E6FFFB", 0.45, 2.5);
            for (int i = 0; i < 6; i++) dc.DrawEllipse(null, grid, new Point(Cx, Cy), r * Math.Sin(i * Math.PI / 12), r);
            for (int lat = -60; lat <= 60; lat += 20)
            {
                double a = lat * Math.PI / 180;
                dc.DrawEllipse(null, grid, new Point(Cx, Cy + r * Math.Sin(a) * 0.97), r * Math.Cos(a), r * Math.Cos(a) * 0.2);
            }
            dc.Pop();
            dc.Pop();
            dc.DrawEllipse(null, Line("#E6FFFB", 0.9, 5), new Point(Cx, Cy), r, r);

            // places, and the lines between them
            Point[] places = { new Point(Cx - 170, Cy - 80), new Point(Cx - 20, Cy - 190), new Point(Cx + 160, Cy - 90), new Point(Cx + 90, Cy + 90), new Point(Cx - 100, Cy + 120) };
            int[,] links = { { 0, 1 }, { 1, 2 }, { 0, 2 }, { 2, 3 }, { 0, 3 }, { 4, 3 }, { 4, 0 } };
            for (int i = 0; i < links.GetLength(0); i++)
            {
                Point a = places[links[i, 0]], b = places[links[i, 1]];
                var over = new Point((a.X + b.X) / 2, (a.Y + b.Y) / 2 - 70);
                dc.DrawGeometry(null, Line("#FFC45E", 0.95, 4), Curve(a, over, b));
            }
            foreach (Point p in places)
            {
                dc.DrawEllipse(Solid("#FFC45E", 0.3), null, p, 24, 24);
                dc.DrawEllipse(Solid("#FFF4DC"), Line("#FF8A4A", 1, 5), p, 10, 10);
            }

            // the plane and its trail
            dc.PushTransform(new TranslateTransform(Dx, 0));
            Pen dash = new Pen(Solid("#FFFFFF", 0.85), 4) { DashStyle = new DashStyle(new double[] { 3, 4 }, 0), DashCap = PenLineCap.Round };
            dash.Freeze();
            dc.DrawGeometry(null, dash, Shape(new Point(560, 610), false, s =>
                s.BezierTo(new Point(600, 300), new Point(760, 120), new Point(985, 62), true, false)));
            dc.PushTransform(new TranslateTransform(1010, 50));
            dc.PushTransform(new RotateTransform(-14));
            Poly(dc, "#FFFFFF", 78, 0, -34, -40, -10, 0);
            Poly(dc, "#CFEFF2", 78, 0, -10, 0, -34, 34);
            Poly(dc, "#7FB9C9", 78, 0, -10, 0, -14, 22);
            dc.Pop();
            dc.Pop();

            dc.Pop();
            Wave(dc, "#1A7FA3", 735, 18, 250, 0);
            Wave(dc, "#125E8C", 785, 20, 310, 90);
            Wave(dc, "#0C3E6E", 830, 16, 270, 40);
            Wave(dc, "#071E45", 868, 12, 330, 150);
        }

        /// <summary>A wheel of stars joined like thoughts, a bright spark in its hub, above the mountains.</summary>
        private static void Ai(DrawingContext dc)
        {
            Sky(dc, "#070A26", "#1E1A5C", "#6A2E92", "#F07A9C");
            Stars(dc, 190, 640, 5);
            Glow(dc, Cx, Cy - 50, 640, "#9C7BFF", 0.65);

            double cy = Cy - 50;
            var outer = new Point[16];
            var inner = new Point[8];
            for (int i = 0; i < 16; i++) outer[i] = At(Cx, cy, i % 2 == 0 ? 300 : 268, i * 22.5);
            for (int i = 0; i < 8; i++) inner[i] = At(Cx, cy, 158, i * 45 + 22.5);
            for (int i = 0; i < 16; i++) dc.DrawLine(Line("#C9D6FF", 0.55, 2.5), outer[i], outer[(i + 1) % 16]);
            for (int i = 0; i < 8; i++)
            {
                dc.DrawLine(Line("#C9D6FF", 0.5, 2.5), inner[i], inner[(i + 1) % 8]);
                dc.DrawLine(Line("#8FB8FF", 0.35, 2), inner[i], outer[(i * 2) % 16]);
                dc.DrawLine(Line("#8FB8FF", 0.35, 2), inner[i], outer[(i * 2 + 2) % 16]);
                dc.DrawLine(Line("#FFD58A", 0.65, 3), new Point(Cx, cy), inner[i]);
                dc.DrawLine(Line("#FFD58A", 0.4, 2), inner[i], outer[i * 2 + 1]);
            }
            for (int i = 0; i < 16; i++)
            {
                dc.DrawEllipse(Solid("#C9D6FF", 0.22), null, outer[i], i % 2 == 0 ? 22 : 13, i % 2 == 0 ? 22 : 13);
                Disc(dc, outer[i].X, outer[i].Y, i % 2 == 0 ? 10 : 6, "#FFFFFF");
            }
            foreach (Point p in inner)
            {
                dc.DrawEllipse(Solid("#FFD58A", 0.25), null, p, 19, 19);
                Disc(dc, p.X, p.Y, 8, "#FFE9BE");
            }
            Glow(dc, Cx, cy, 190, "#FFE3A3", 0.95);
            Spark(dc, Cx, cy, 120, "#FFF6E0");
            Spark(dc, Cx + 420, 130, 34, "#FFFFFF");
            Spark(dc, 430, 190, 26, "#FFFFFF");

            dc.PushTransform(new ScaleTransform(Width / Least, 1));
            Poly(dc, "#8B3F8F", 0, 720, 190, 590, 330, 680, 520, 560, 700, 700, 880, 610, 1060, 720, 1260, 655, 1420, 680, 1600, 580, 1600, 900, 0, 900);
            Poly(dc, "#4C2672", 0, 800, 160, 690, 360, 790, 560, 660, 790, 800, 980, 710, 1180, 800, 1400, 650, 1600, 770, 1600, 900, 0, 900);
            Poly(dc, "#150F3A", 0, 830, 240, 770, 480, 850, 720, 770, 960, 860, 1220, 780, 1440, 850, 1600, 790, 1600, 900, 0, 900);
            dc.Pop();
        }

        /// <summary>Roda's wheel as the sun over the hills: any kind without a poster of its own.</summary>
        private static void Wheel(DrawingContext dc)
        {
            Sky(dc, "#0E2A47", "#1F6A7A", "#E3A567", "#F8D9A0");
            for (int i = 0; i < 16; i++) dc.DrawGeometry(Solid("#FFF2CE", 0.09), null, Wedge(Cx, Cy, Width, i * 22.5 + 5.6, 11.25));
            Glow(dc, Cx, Cy, 520, "#FFE9B0", 0.8);
            dc.DrawEllipse(Down("#F7C566", "#E8833A"), null, new Point(Cx, Cy), 250, 250);
            Pen wood = Line("#5A2A1C", 1, 22);
            dc.DrawEllipse(null, Line("#5A2A1C", 1, 30), new Point(Cx, Cy), 236, 236);
            for (int i = 0; i < 8; i++) dc.DrawLine(wood, new Point(Cx, Cy), At(Cx, Cy, 230, i * 45));
            Disc(dc, Cx, Cy, 54, "#5A2A1C");
            Disc(dc, Cx, Cy, 22, "#F2A63B");
            Wave(dc, "#C46A45", 640, 40, 760, 0);
            Wave(dc, "#8A4038", 720, 36, 620, 260);
            Wave(dc, "#4A2735", 790, 30, 700, 120);
            Wave(dc, "#1D1728", 850, 18, 560, 300);
        }

        #endregion

        #region Drawing

        private static Color C(string hex, double opacity = 1)
        {
            var c = (Color)ColorConverter.ConvertFromString(hex);
            c.A = (byte)Math.Round(255 * opacity);
            return c;
        }

        private static Brush Solid(string hex, double opacity = 1)
        {
            var b = new SolidColorBrush(C(hex, opacity));
            b.Freeze();
            return b;
        }

        private static Pen Line(string hex, double opacity, double width, bool round = true)
        {
            PenLineCap cap = round ? PenLineCap.Round : PenLineCap.Flat;
            var p = new Pen(Solid(hex, opacity), width) { StartLineCap = cap, EndLineCap = cap, LineJoin = PenLineJoin.Round };
            p.Freeze();
            return p;
        }

        private static Brush Down(params string[] colours)
        {
            var b = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
            for (int i = 0; i < colours.Length; i++) b.GradientStops.Add(new GradientStop(C(colours[i]), i / (colours.Length - 1.0)));
            b.Freeze();
            return b;
        }

        private static Brush Round(string middle, string edge, double x, double y)
        {
            var b = new RadialGradientBrush(C(middle), C(edge)) { GradientOrigin = new Point(x, y), Center = new Point(x, y), RadiusX = 0.8, RadiusY = 0.8 };
            b.Freeze();
            return b;
        }

        private static void Sky(DrawingContext dc, params string[] colours) =>
            dc.DrawRectangle(Down(colours), null, new Rect(0, 0, Width, Height));

        private static void Glow(DrawingContext dc, double x, double y, double r, string hex, double opacity)
        {
            var b = new RadialGradientBrush(C(hex, opacity), C(hex, 0));
            b.Freeze();
            dc.DrawEllipse(b, null, new Point(x, y), r, r);
        }

        private static void Disc(DrawingContext dc, double x, double y, double r, string hex) =>
            dc.DrawEllipse(Solid(hex), null, new Point(x, y), r, r);

        /// <summary>A point at this distance and angle (degrees, clockwise from the right).</summary>
        private static Point At(double x, double y, double r, double degrees)
        {
            double a = degrees * Math.PI / 180;
            return new Point(x + r * Math.Cos(a), y + r * Math.Sin(a));
        }

        private static Geometry Shape(Point start, bool closed, Action<StreamGeometryContext> draw)
        {
            var g = new StreamGeometry();
            using (StreamGeometryContext s = g.Open())
            {
                s.BeginFigure(start, closed, closed);
                draw(s);
            }
            g.Freeze();
            return g;
        }

        private static Geometry Wedge(double x, double y, double r, double from, double sweep) =>
            Shape(new Point(x, y), true, s =>
            {
                s.LineTo(At(x, y, r, from), true, false);
                s.ArcTo(At(x, y, r, from + sweep), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false);
            });

        private static Geometry Curve(Point a, Point over, Point b) =>
            Shape(a, false, s => s.QuadraticBezierTo(over, b, true, false));

        private static void Arc(DrawingContext dc, Pen pen, double x, double y, double r, double from, double sweep) =>
            dc.DrawGeometry(null, pen, Shape(At(x, y, r, from), false, s =>
                s.ArcTo(At(x, y, r, from + sweep), new Size(r, r), 0, false, SweepDirection.Clockwise, true, false)));

        private static void Poly(DrawingContext dc, string hex, params double[] xy) =>
            dc.DrawGeometry(Solid(hex), null, Shape(new Point(xy[0], xy[1]), true, s => Lines(s, xy)));

        private static void Path(DrawingContext dc, Pen pen, params double[] xy) =>
            dc.DrawGeometry(null, pen, Shape(new Point(xy[0], xy[1]), false, s => Lines(s, xy)));

        private static void Lines(StreamGeometryContext s, double[] xy)
        {
            for (int i = 2; i + 1 < xy.Length; i += 2) s.LineTo(new Point(xy[i], xy[i + 1]), true, false);
        }

        /// <summary>A band of waves or hills from this height down to the bottom.</summary>
        private static void Wave(DrawingContext dc, string hex, double y, double swing, double length, double shift) =>
            dc.DrawGeometry(Solid(hex), null, Shape(new Point(0, Height), true, s =>
            {
                for (double x = 0; x < Width + 10; x += 10)
                    s.LineTo(new Point(x, y + swing * Math.Sin((x + shift) * 2 * Math.PI / length)), true, false);
                s.LineTo(new Point(Width, Height), true, false);
            }));

        /// <summary>A star with four long points.</summary>
        private static void Spark(DrawingContext dc, double x, double y, double r, string hex) =>
            dc.DrawGeometry(Solid(hex), null, Shape(new Point(x + r, y), true, s =>
            {
                for (int i = 1; i <= 4; i++) s.QuadraticBezierTo(At(x, y, r * 0.12, i * 90 - 45), At(x, y, r, i * 90), true, false);
            }));

        /// <summary>The same stars every time (the seed is fixed).</summary>
        private static void Stars(DrawingContext dc, int count, double down, int seed)
        {
            var rnd = new Random(seed);
            for (int i = 0; i < count * Width / Least; i++)
            {
                double r = 0.8 + rnd.NextDouble() * 1.9;
                dc.DrawEllipse(Solid("#FFFFFF", 0.35 + rnd.NextDouble() * 0.6), null, new Point(rnd.NextDouble() * Width, rnd.NextDouble() * down), r, r);
            }
        }

        private static void Towers(DrawingContext dc, Random rnd, string hex, double ground, int low, int high, int narrow, int wide, double lit)
        {
            for (double x = -20; x < Width;)
            {
                double w = rnd.Next(narrow, wide), h = rnd.Next(low, high), top = ground - h;
                dc.DrawRectangle(Solid(hex), null, new Rect(x, top, w + 1, Height - top));
                if (rnd.Next(3) == 0) dc.DrawLine(Line(hex, 1, 4), new Point(x + w / 2, top), new Point(x + w / 2, top - 46));
                if (lit > 0)
                    for (double y = top + 16; y < ground + 60; y += 20)
                        for (double wx = x + 12; wx < x + w - 14; wx += 18)
                            if (rnd.NextDouble() < lit) dc.DrawRectangle(Solid("#FFC878", 0.75), null, new Rect(wx, y, 8, 8));
                x += w;
            }
        }

        /// <summary>A rack of machines: units one above the other, each with its lamps.</summary>
        private static void Rack(DrawingContext dc, Random rnd, double x, double y, double w, double h)
        {
            string[] lamps = { "#4FF0C8", "#4FF0C8", "#FFC45E", "#FF6A5E" };
            dc.DrawRoundedRectangle(Solid("#0C0E28"), null, new Rect(x, y, w - 4, h + 20), 6, 6);
            dc.DrawLine(Line("#FFB98A", 0.5, 2), new Point(x + 5, y + 1), new Point(x + w - 9, y + 1));
            for (double uy = y + 14; uy < Height; uy += 28)
            {
                dc.DrawRoundedRectangle(Solid("#1A1D45"), null, new Rect(x + 9, uy, w - 22, 21), 3, 3);
                for (int i = 0; i < 3; i++)
                    if (rnd.Next(4) != 0) Disc(dc, x + 21 + i * 12, uy + 10.5, 3.2, lamps[rnd.Next(lamps.Length)]);
                for (double vx = x + 66; vx < x + w - 24; vx += 9) dc.DrawLine(Line("#0C0E28", 1, 3), new Point(vx, uy + 6), new Point(vx, uy + 15));
            }
        }

        #endregion
    }
}
