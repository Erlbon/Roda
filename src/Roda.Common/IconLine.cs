// Roda addition (12 Dec 2026, the outcome of cards 2790-2799). Licensed under the Apache License 2.0, like the rest of
// this tree. The owner closed the icon work with today's set, drawn thin ("They work"; "build the thin set"): the icons on
// the bars and in the action centre keep their drawings and get one thin line. The desktop build only; RodaPE keeps
// its own bars, so there every icon keeps the line it had.
using System;
using System.Windows;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.Common
{
    public static class IconLine
    {
        /// <summary>The thin set's line, in DIP: the 1.1 of the decision page (a 24 grid shown at 24).</summary>
        public const double Width = 1.1;

        /// <summary>The line for an icon drawn in code: thin in the desktop build, the old width in RodaPE.</summary>
        public static double For(double old)
        {
#if RODAPE
            return old;
#else
            return Width;
#endif
        }

        /// <summary>Set on a shape in XAML, after its StrokeThickness (or in its style): the shape takes the thin line
        /// in the desktop build and keeps the line the XAML gave it in RodaPE.</summary>
        public static readonly DependencyProperty ThinProperty = DependencyProperty.RegisterAttached(
            "Thin", typeof(bool), typeof(IconLine), new PropertyMetadata(false, OnThinChanged));

        public static bool GetThin(DependencyObject o) => (bool)o.GetValue(ThinProperty);

        public static void SetThin(DependencyObject o, bool value) => o.SetValue(ThinProperty, value);

        private static void OnThinChanged(DependencyObject o, DependencyPropertyChangedEventArgs e)
        {
#if !RODAPE
            if (!(o is Shape shape) || !(bool)e.NewValue) return;
            shape.StrokeThickness = Width;
            // a path shown as drawn (not stretched) is also set on whole pixels; decided once it is loaded, when the
            // rest of its XAML has been read
            if (shape is Path path) path.Loaded += SharpenWhenLoaded;
#endif
        }

        /// <summary>Set on a path in an icon set's XAML: the drawing is shown this many times as large, on whole screen
        /// pixels and in the thin line (<see cref="Sharpen"/>). Does nothing in RodaPE.</summary>
        public static readonly DependencyProperty DrawnAtProperty = DependencyProperty.RegisterAttached(
            "DrawnAt", typeof(double), typeof(IconLine), new PropertyMetadata(0.0, OnDrawnAtChanged));

        public static double GetDrawnAt(DependencyObject o) => (double)o.GetValue(DrawnAtProperty);

        public static void SetDrawnAt(DependencyObject o, double value) => o.SetValue(DrawnAtProperty, value);

        private static void OnDrawnAtChanged(DependencyObject o, DependencyPropertyChangedEventArgs e)
        {
#if !RODAPE
            if (!(o is Path path) || !((double)e.NewValue > 0)) return;
            // once loaded, when its Data and size have been read
            path.Loaded -= SharpenDrawnAt;
            path.Loaded += SharpenDrawnAt;
#endif
        }

        // ---- sharp: the drawing set on whole screen pixels (12 Dec 2026) ----
        // The bar's icons were drawn on a 16 grid and shown 1.4 times as large, so their lines fell between pixels and
        // blurred. Here the enlargement goes into the drawing itself: every point is moved to the middle of a screen
        // pixel (to its edge for a line an even number of pixels wide) and the line is a whole number of pixels, at
        // the scaling of the screen the icon is on.

        /// <summary>The line's width in screen pixels at a scaling (1 = 100 %): 1 up to 150 %, 2 from 175 %.</summary>
        public static int LinePixels(double dpi) => Math.Max(1, (int)Math.Floor(Width * dpi + 0.25));

        /// <summary>The drawing enlarged by <paramref name="scale"/> with its points on whole screen pixels at the
        /// scaling <paramref name="dpi"/>. In DIP, like the source.</summary>
        public static Geometry Snapped(Geometry source, double scale, double dpi)
        {
            if (source == null) return null;
            bool odd = LinePixels(dpi) % 2 == 1;
            double k = scale * dpi;
            double S(double v) => odd ? (Math.Floor(v * k) + 0.5) / dpi : Math.Round(v * k) / dpi;
            Point Plain(Point p) => new Point(p.X * scale, p.Y * scale);
            double R(double r) => Math.Max(1, Math.Round(r * k)) / dpi;

            PathGeometry from = PathGeometry.CreateFromGeometry(source);
            var to = new PathGeometry { FillRule = from.FillRule };
            foreach (PathFigure figure in from.Figures)
            {
                Point was = figure.StartPoint;                       // the last point, as drawn
                Point at = new Point(S(was.X), S(was.Y));            // the same point, on a pixel
                var made = new PathFigure { StartPoint = at, IsClosed = figure.IsClosed, IsFilled = figure.IsFilled };
                // the end of a piece, on a pixel; a piece too short to survive that (a dot drawn as a hair of a line,
                // a circle drawn as one arc back to its start) keeps its own length
                Point End(Point p)
                {
                    var q = new Point(S(p.X), S(p.Y));
                    if (q == at && p != was) q = new Point(at.X + (p.X - was.X) * scale, at.Y + (p.Y - was.Y) * scale);
                    return q;
                }
                Vector Moved(Point drawn, Point placed) => placed - Plain(drawn);
                // a curve's control point, between ends that have moved to pixels. Where it was drawn between the two
                // ends (a rounded corner) it stays in proportion between them; moved along with one end only, it could
                // pass the other and give the corner a spur. Otherwise it moves with its own end.
                double Axis(double c, double a0, double a1, double n0, double n1, double with) =>
                    Math.Abs(a1 - a0) > 0.01 && c >= Math.Min(a0, a1) - 0.01 && c <= Math.Max(a0, a1) + 0.01
                        ? n0 + (c - a0) * (n1 - n0) / (a1 - a0)
                        : c * scale + with;
                Point Control(Point c, Point from0, Point to0, Point from1, Point to1, Vector with) =>
                    new Point(Axis(c.X, from0.X, to0.X, from1.X, to1.X, with.X), Axis(c.Y, from0.Y, to0.Y, from1.Y, to1.Y, with.Y));
                foreach (PathSegment segment in figure.Segments)
                {
                    bool stroked = segment.IsStroked;
                    switch (segment)
                    {
                        case LineSegment line:
                        {
                            Point q = End(line.Point);
                            made.Segments.Add(new LineSegment(q, stroked));
                            was = line.Point; at = q;
                            break;
                        }
                        case PolyLineSegment lines:
                            foreach (Point p in lines.Points)
                            {
                                Point q = End(p);
                                made.Segments.Add(new LineSegment(q, stroked));
                                was = p; at = q;
                            }
                            break;
                        case ArcSegment arc:
                        {
                            Point q = End(arc.Point);
                            var radii = new Size(R(arc.Size.Width), R(arc.Size.Height));
                            // a quarter turn (a rounded corner): its ends can move by different amounts, so its radii are
                            // taken from where they landed; the rounded radius alone bulged past the straight sides
                            if (!arc.IsLargeArc && arc.RotationAngle == 0 && q.X != at.X && q.Y != at.Y
                                && Math.Abs(Math.Abs(arc.Point.X - was.X) - arc.Size.Width) < 0.01
                                && Math.Abs(Math.Abs(arc.Point.Y - was.Y) - arc.Size.Height) < 0.01)
                                radii = new Size(Math.Abs(q.X - at.X), Math.Abs(q.Y - at.Y));
                            made.Segments.Add(new ArcSegment(q, radii, arc.RotationAngle, arc.IsLargeArc, arc.SweepDirection, stroked));
                            was = arc.Point; at = q;
                            break;
                        }
                        case BezierSegment curve:
                        {
                            Point q = End(curve.Point3);
                            made.Segments.Add(new BezierSegment(Control(curve.Point1, was, curve.Point3, at, q, Moved(was, at)),
                                Control(curve.Point2, was, curve.Point3, at, q, Moved(curve.Point3, q)), q, stroked));
                            was = curve.Point3; at = q;
                            break;
                        }
                        case PolyBezierSegment curves:
                            for (int i = 0; i + 2 < curves.Points.Count; i += 3)
                            {
                                Point q = End(curves.Points[i + 2]);
                                made.Segments.Add(new BezierSegment(Control(curves.Points[i], was, curves.Points[i + 2], at, q, Moved(was, at)),
                                    Control(curves.Points[i + 1], was, curves.Points[i + 2], at, q, Moved(curves.Points[i + 2], q)), q, stroked));
                                was = curves.Points[i + 2]; at = q;
                            }
                            break;
                        case QuadraticBezierSegment bend:
                        {
                            Point q = End(bend.Point2);
                            made.Segments.Add(new QuadraticBezierSegment(Control(bend.Point1, was, bend.Point2, at, q, (Moved(was, at) + Moved(bend.Point2, q)) / 2), q, stroked));
                            was = bend.Point2; at = q;
                            break;
                        }
                        case PolyQuadraticBezierSegment bends:
                            for (int i = 0; i + 1 < bends.Points.Count; i += 2)
                            {
                                Point q = End(bends.Points[i + 1]);
                                made.Segments.Add(new QuadraticBezierSegment(Control(bends.Points[i], was, bends.Points[i + 1], at, q, (Moved(was, at) + Moved(bends.Points[i + 1], q)) / 2), q, stroked));
                                was = bends.Points[i + 1]; at = q;
                            }
                            break;
                    }
                }
                to.Figures.Add(made);
            }
            to.Freeze();
            return to;
        }

        /// <summary>Shows a path's drawing <paramref name="scale"/> times as large, on whole screen pixels and in the
        /// thin line, and keeps it so when the window moves to a screen with another scaling. Takes the place of a
        /// LayoutTransform on the path. The desktop build only; in RodaPE it does nothing.</summary>
        public static void Sharpen(Path path, double scale)
        {
#if !RODAPE
            if (path == null || path.Data == null) return;
            path.SetValue(SourceProperty, path.Data);
            path.SetValue(ScaleProperty, scale);
            path.SetValue(DrawnSizeProperty, new Size(path.Width, path.Height));
            path.ClearValue(FrameworkElement.LayoutTransformProperty);
            path.Stretch = Stretch.None;
            path.UseLayoutRounding = true;
            path.SnapsToDevicePixels = true;
            Apply(path);
            path.Loaded -= SharpenWhenLoaded;
            path.Loaded -= OnLoaded; path.Loaded += OnLoaded;
            path.Unloaded -= OnUnloaded; path.Unloaded += OnUnloaded;
            if (path.IsLoaded) Watch(path, true);
#endif
        }

        /// <summary>13 Dec 2026 (the rail: "Are these orderly icons or an odd collection of different things?"): shows an
        /// icon drawn on its own grid (16 or 24) so its drawing is <paramref name="size"/> DIP across, as the panel's own
        /// icons are, still on whole pixels. Every path in <paramref name="icon"/> is enlarged alike; the parts with a size
        /// of their own (a dot, the grid round the paths) grow with them. Call once it is loaded. Nothing in RodaPE.</summary>
        public static void FitTo(FrameworkElement icon, double size)
        {
#if !RODAPE
            var paths = new System.Collections.Generic.List<Path>();
            var others = new System.Collections.Generic.List<FrameworkElement>();
            Collect(icon, paths, others);
            // the parts shown now (the network's Wi-Fi arcs or its plug, not both)
            Rect drawn = Rect.Empty;
            foreach (Path path in paths)
                if (path.IsVisible && (path.GetValue(SourceProperty) as Geometry ?? path.Data) is Geometry g)
                    drawn.Union(g.Bounds);
            if (drawn.IsEmpty || Math.Max(drawn.Width, drawn.Height) <= 0) return;
            // 16 Dec 2026: sized by area, not by the longest side, so a wide, shallow icon (the battery, the keyboard)
            // and a narrow, tall one (Bluetooth) carry the same weight as a round one; the longest side stays under 1.05 x size
            double k = Math.Min(size * 1.05 / Math.Max(drawn.Width, drawn.Height), size * 0.76 / Math.Sqrt(drawn.Width * drawn.Height));
            icon.Margin = new Thickness(0);
            foreach (FrameworkElement e in others)
            {
                if (!double.IsNaN(e.Width)) e.Width *= k;
                if (!double.IsNaN(e.Height)) e.Height *= k;
                if (!ReferenceEquals(e, icon)) { Thickness m = e.Margin; e.Margin = new Thickness(m.Left * k, m.Top * k, m.Right * k, m.Bottom * k); }
            }
            foreach (Path path in paths)
            {
                if (ReferenceEquals(path, icon)) path.Margin = new Thickness(0);
                if (path.GetValue(SourceProperty) == null) { Sharpen(path, k); continue; }
                path.SetValue(ScaleProperty, k);
                Apply(path);
            }
#endif
        }

#if !RODAPE
        private static void Collect(DependencyObject at, System.Collections.Generic.List<Path> paths, System.Collections.Generic.List<FrameworkElement> others)
        {
            if (at is Path path) { paths.Add(path); return; }
            if (at is FrameworkElement e && !(e is System.Windows.Controls.Panel panel && double.IsNaN(panel.Width))) others.Add(e);
            foreach (object child in LogicalTreeHelper.GetChildren(at))
                if (child is DependencyObject d) Collect(d, paths, others);
        }

        private static readonly DependencyProperty SourceProperty = DependencyProperty.RegisterAttached("Source", typeof(Geometry), typeof(IconLine));
        private static readonly DependencyProperty ScaleProperty = DependencyProperty.RegisterAttached("Scale", typeof(double), typeof(IconLine), new PropertyMetadata(1.0));
        private static readonly DependencyProperty DrawnSizeProperty = DependencyProperty.RegisterAttached("DrawnSize", typeof(Size), typeof(IconLine));
        private static readonly DependencyProperty WatchedWindowProperty = DependencyProperty.RegisterAttached("WatchedWindow", typeof(Window), typeof(IconLine));
        private static readonly System.ComponentModel.DependencyPropertyDescriptor DataDescriptor =
            System.ComponentModel.DependencyPropertyDescriptor.FromProperty(Path.DataProperty, typeof(Path));

        [ThreadStatic] private static bool _applying;

        private static void SharpenDrawnAt(object sender, RoutedEventArgs e)
        {
            var path = (Path)sender;
            path.Loaded -= SharpenDrawnAt;
            Sharpen(path, GetDrawnAt(path));
        }

        private static void SharpenWhenLoaded(object sender, RoutedEventArgs e)
        {
            var path = (Path)sender;
            path.Loaded -= SharpenWhenLoaded;
            if (path.Stretch == Stretch.None) Sharpen(path, 1);
        }

        private static void Apply(Path path)
        {
            if (!(path.GetValue(SourceProperty) is Geometry source)) return;
            double scale = (double)path.GetValue(ScaleProperty);
            double dpi = VisualTreeHelper.GetDpi(path).DpiScaleX;
            if (!(dpi > 0)) dpi = 1;
            _applying = true;
            try { path.SetCurrentValue(Path.DataProperty, Snapped(source, scale, dpi)); }   // SetCurrentValue: a binding on Data stays
            finally { _applying = false; }
            path.SetCurrentValue(Shape.StrokeThicknessProperty, LinePixels(dpi) / dpi);
            var drawn = (Size)path.GetValue(DrawnSizeProperty);
            if (!double.IsNaN(drawn.Width)) path.SetCurrentValue(FrameworkElement.WidthProperty, Math.Round(drawn.Width * scale * dpi) / dpi);
            if (!double.IsNaN(drawn.Height)) path.SetCurrentValue(FrameworkElement.HeightProperty, Math.Round(drawn.Height * scale * dpi) / dpi);
        }

        private static void OnLoaded(object sender, RoutedEventArgs e) { Watch((Path)sender, true); Apply((Path)sender); }

        private static void OnUnloaded(object sender, RoutedEventArgs e) => Watch((Path)sender, false);

        /// <summary>While the path is shown: a new drawing (the volume's states, a pin pushed in) and a new scaling
        /// (the window moved to another screen) are set on pixels again.</summary>
        private static void Watch(Path path, bool on)
        {
            DataDescriptor.RemoveValueChanged(path, OnDataChanged);
            if (path.GetValue(WatchedWindowProperty) is Window old) old.DpiChanged -= OnWindowDpiChanged;
            path.ClearValue(WatchedWindowProperty);
            if (!on) return;
            DataDescriptor.AddValueChanged(path, OnDataChanged);
            Window window = Window.GetWindow(path);
            if (window == null) return;
            path.SetValue(WatchedWindowProperty, window);
            window.DpiChanged += OnWindowDpiChanged;
        }

        private static void OnDataChanged(object sender, EventArgs e)
        {
            if (_applying) return;
            var path = (Path)sender;
            if (path.Data == null) return;
            path.SetValue(SourceProperty, path.Data);
            Apply(path);
        }

        private static void OnWindowDpiChanged(object sender, DpiChangedEventArgs e)
        {
            // every sharpened path in that window; found by walking is costly, so each path keeps its own window and
            // the window tells all: here the paths are reached through the window's tree once per change
            if (sender is Window window) ApplyAll(window);
        }

        private static void ApplyAll(DependencyObject root)
        {
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(root, i);
                if (child is Path path && path.GetValue(SourceProperty) != null) Apply(path);
                else ApplyAll(child);
            }
        }
#endif
    }
}
