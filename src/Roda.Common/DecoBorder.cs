// Roda addition (11 Dec 2026, 2722 2723). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;

namespace Roda.Common
{
    /// <summary>
    /// Roda's box: a Border whose corners are cut at 45° instead of rounded (2722, the owner, 11 Dec 2026: "2722: cut ·
    /// 2723: double lines"). Each corner's CornerRadius is read as the length of its cut, so a box keeps the corner
    /// values its theme gives it, and a menu hanging from the bar keeps its square top corners. A corner of 0 stays
    /// square; with every corner 0, or Cut off, it draws exactly as a Border.
    /// Rule draws the double line's second line (2723): one line 1 DIP inside the edge named by RuleEdge, past that
    /// edge's own border line, so the border and the rule make two thin lines with a 1 DIP gap. The rule is drawn over
    /// the box's content, so a child with its own background does not hide it.
    /// </summary>
    public class DecoBorder : Border
    {
        public static readonly DependencyProperty CutProperty = DependencyProperty.Register(nameof(Cut), typeof(bool),
            typeof(DecoBorder), new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender | FrameworkPropertyMetadataOptions.AffectsArrange));

        /// <summary>Cut the corners (the default); false draws rounded corners as a Border does.</summary>
        public bool Cut
        {
            get => (bool)GetValue(CutProperty);
            set => SetValue(CutProperty, value);
        }

        public static readonly DependencyProperty ClipContentProperty = DependencyProperty.Register(nameof(ClipContent), typeof(bool),
            typeof(DecoBorder), new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsArrange));

        /// <summary>Clip the content to the cut shape, so a highlighted row at a menu's foot does not square its corner.</summary>
        public bool ClipContent
        {
            get => (bool)GetValue(ClipContentProperty);
            set => SetValue(ClipContentProperty, value);
        }

        public static readonly DependencyProperty RuleProperty = DependencyProperty.Register(nameof(Rule), typeof(Brush),
            typeof(DecoBorder), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender, OnRuleChanged));

        private static void OnRuleChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            var box = (DecoBorder)d;
            if (e.NewValue != null && box._overlay == null)
            {
                box._overlay = new DrawingVisual();
                box.AddVisualChild(box._overlay);
            }
            else if (e.NewValue == null && box._overlay != null)
            {
                box.RemoveVisualChild(box._overlay);
                box._overlay = null;
            }
        }

        /// <summary>The second line of a double line (2723), or null for none.</summary>
        public Brush Rule
        {
            get => (Brush)GetValue(RuleProperty);
            set => SetValue(RuleProperty, value);
        }

        public static readonly DependencyProperty RuleEdgeProperty = DependencyProperty.Register(nameof(RuleEdge), typeof(Dock),
            typeof(DecoBorder), new FrameworkPropertyMetadata(Dock.Top, FrameworkPropertyMetadataOptions.AffectsRender));

        /// <summary>The edge the rule runs along: Top, Bottom, Left or Right.</summary>
        public Dock RuleEdge
        {
            get => (Dock)GetValue(RuleEdgeProperty);
            set => SetValue(RuleEdgeProperty, value);
        }

        /// <summary>What a press does, for a box that acts as a button: a screen reader reads it as a button by its accessible
        /// name and can press it. With null, the default, the box is only a frame, which a screen reader passes by.</summary>
        public Action Press { get; set; }

        protected override AutomationPeer OnCreateAutomationPeer() => Press == null ? base.OnCreateAutomationPeer() : new ButtonPeer(this);

        private sealed class ButtonPeer : FrameworkElementAutomationPeer, IInvokeProvider
        {
            public ButtonPeer(DecoBorder owner) : base(owner) { }

            protected override string GetClassNameCore() => Owner.GetType().Name;

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;

            public override object GetPattern(PatternInterface pattern) => pattern == PatternInterface.Invoke ? this : base.GetPattern(pattern);

            void IInvokeProvider.Invoke()
            {
                if (!IsEnabled()) throw new ElementNotEnabledException();
                Dispatcher.BeginInvoke(((DecoBorder)Owner).Press);
            }
        }

        private DrawingVisual _overlay;
        private bool _clipped;

        private bool Cutting => Cut && !DecoGeometry.IsSquare(CornerRadius);

        protected override int VisualChildrenCount => base.VisualChildrenCount + (_overlay != null ? 1 : 0);

        protected override Visual GetVisualChild(int index)
        {
            if (_overlay != null && index == base.VisualChildrenCount) return _overlay;
            return base.GetVisualChild(index);
        }

        protected override Size ArrangeOverride(Size finalSize)
        {
            Size size = base.ArrangeOverride(finalSize);
            UIElement child = Child;
            if (child != null)
            {
                if (ClipContent && Cutting)
                {
                    // 12 Dec 2026: the shape is made at the child's offset; Chamfer's geometry is frozen, so setting its
                    // Transform threw on every layout of a box with ClipContent (Roda 0.4.873)
                    Vector at = VisualTreeHelper.GetOffset(child);
                    child.Clip = DecoGeometry.Chamfer(new Rect(-at.X, -at.Y, size.Width, size.Height), CornerRadius, BorderThickness);
                    _clipped = true;
                }
                else if (_clipped)
                {
                    child.ClearValue(UIElement.ClipProperty);
                    _clipped = false;
                }
            }
            return size;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (!Cutting)
            {
                base.OnRender(dc);
            }
            else
            {
                Size size = RenderSize;
                if (size.Width > 0 && size.Height > 0)
                {
                    Thickness t = BorderThickness;
                    bool framed = BorderBrush != null && !DecoGeometry.IsZero(t);
                    Geometry outer = DecoGeometry.Chamfer(new Rect(size), CornerRadius, new Thickness(0));
                    Geometry inner = framed ? DecoGeometry.Chamfer(new Rect(size), CornerRadius, t) : outer;
                    if (Background != null) dc.DrawGeometry(Background, null, inner);
                    // outer less inner; a CombinedGeometry works that out at every drawing, over a second for the Settings menu's Edit
                    if (framed) dc.DrawGeometry(BorderBrush, null, new GeometryGroup { FillRule = FillRule.EvenOdd, Children = { outer, inner } });
                }
            }
            DrawRule();
        }

        private void DrawRule()
        {
            Brush rule = Rule;
            if (rule == null || _overlay == null) return;
            Size size = RenderSize;
            Thickness t = BorderThickness;
            CornerRadius c = Cutting ? CornerRadius : new CornerRadius(0);
            Dock edge = RuleEdge;
            using (DrawingContext odc = _overlay.RenderOpen())
            {
                if (edge == Dock.Left || edge == Dock.Right)
                {
                    bool leftSide = edge == Dock.Left;
                    double x = leftSide ? t.Left + 1 : size.Width - t.Right - 2;
                    double top = t.Top + (leftSide ? c.TopLeft : c.TopRight);
                    double bottom = size.Height - t.Bottom - (leftSide ? c.BottomLeft : c.BottomRight);
                    if (bottom > top && x >= 0 && x + 1 <= size.Width)
                    {
                        var line = new Rect(x, top, 1, bottom - top);
                        odc.PushGuidelineSet(new GuidelineSet(new[] { line.Left, line.Right }, new[] { line.Top, line.Bottom }));
                        odc.DrawRectangle(rule, null, line);
                        odc.Pop();
                    }
                    return;
                }
                bool topSide = edge != Dock.Bottom;
                double y = topSide ? t.Top + 1 : size.Height - t.Bottom - 2;
                double left = t.Left + (topSide ? c.TopLeft : c.BottomLeft);
                double right = size.Width - t.Right - (topSide ? c.TopRight : c.BottomRight);
                if (right > left && y >= 0 && y + 1 <= size.Height)
                {
                    var line = new Rect(left, y, right - left, 1);
                    odc.PushGuidelineSet(new GuidelineSet(new[] { line.Left, line.Right }, new[] { line.Top, line.Bottom }));
                    odc.DrawRectangle(rule, null, line);
                    odc.Pop();
                }
            }
        }
    }

    /// <summary>The shapes of Roda's cut corners, for DecoBorder and anything else that draws a box.</summary>
    public static class DecoGeometry
    {
        public static bool IsSquare(CornerRadius c) => c.TopLeft <= 0 && c.TopRight <= 0 && c.BottomRight <= 0 && c.BottomLeft <= 0;

        public static bool IsZero(Thickness t) => t.Left <= 0 && t.Top <= 0 && t.Right <= 0 && t.Bottom <= 0;

        /// <summary>The outline of <paramref name="r"/> with each corner cut at 45° by its CornerRadius value (no corner cut
        /// past half the box's shorter side), moved in by <paramref name="inset"/> on each side: the cut edges move in by
        /// the mean of their two sides, so a frame keeps its width along the cuts.</summary>
        public static Geometry Chamfer(Rect r, CornerRadius c, Thickness inset)
        {
            double most = Math.Max(0, Math.Min(r.Width, r.Height) / 2);
            double tl = Clamp(c.TopLeft, most), tr = Clamp(c.TopRight, most), br = Clamp(c.BottomRight, most), bl = Clamp(c.BottomLeft, most);
            double x0 = r.Left, y0 = r.Top, x1 = r.Right, y1 = r.Bottom;

            // the outline clockwise on screen (y down), each edge with how far its side moves in
            var edges = new List<(Point A, Point B, double In)>();
            void Edge(Point a, Point b, double d) { if ((b - a).Length > 1e-6) edges.Add((a, b, d)); }
            Edge(new Point(x0 + tl, y0), new Point(x1 - tr, y0), inset.Top);
            Edge(new Point(x1 - tr, y0), new Point(x1, y0 + tr), (inset.Top + inset.Right) / 2);
            Edge(new Point(x1, y0 + tr), new Point(x1, y1 - br), inset.Right);
            Edge(new Point(x1, y1 - br), new Point(x1 - br, y1), (inset.Right + inset.Bottom) / 2);
            Edge(new Point(x1 - br, y1), new Point(x0 + bl, y1), inset.Bottom);
            Edge(new Point(x0 + bl, y1), new Point(x0, y1 - bl), (inset.Bottom + inset.Left) / 2);
            Edge(new Point(x0, y1 - bl), new Point(x0, y0 + tl), inset.Left);
            Edge(new Point(x0, y0 + tl), new Point(x0 + tl, y0), (inset.Left + inset.Top) / 2);

            var points = new List<Point>(edges.Count);
            for (int i = 0; i < edges.Count; i++)
            {
                var prev = edges[(i + edges.Count - 1) % edges.Count];
                var cur = edges[i];
                points.Add(Meet(Moved(prev), Moved(cur)));
            }

            var geometry = new StreamGeometry();
            if (points.Count >= 3)
            {
                using (StreamGeometryContext g = geometry.Open())
                {
                    g.BeginFigure(points[0], true, true);
                    g.PolyLineTo(points.GetRange(1, points.Count - 1), true, false);
                }
            }
            geometry.Freeze();
            return geometry;
        }

        private static double Clamp(double v, double most) => double.IsNaN(v) || v < 0 ? 0 : Math.Min(v, most);

        /// <summary>An edge as a line moved inwards: for a clockwise outline on screen the inside is to the right of travel.</summary>
        private static (Point P, Vector D) Moved((Point A, Point B, double In) e)
        {
            Vector d = e.B - e.A;
            d.Normalize();
            var inward = new Vector(-d.Y, d.X);
            return (e.A + inward * e.In, d);
        }

        private static Point Meet((Point P, Vector D) a, (Point P, Vector D) b)
        {
            double cross = a.D.X * b.D.Y - a.D.Y * b.D.X;
            if (Math.Abs(cross) < 1e-9) return b.P;   // parallel: the two moved lines join where the second starts
            Vector w = b.P - a.P;
            double s = (w.X * b.D.Y - w.Y * b.D.X) / cross;
            return a.P + a.D * s;
        }
    }
}
