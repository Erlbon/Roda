// Roda addition (14 Dec 2026, 3060, 3061, 3062, 3064A, 3066). Licensed under the Apache License 2.0, like the rest of
// this tree.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The rail's sums, free of WPF so they can be tested. Every item but the program icons' space keeps its own height
    /// (3060: the foot always gets its room); the space gets what is left, in whole rows of two icons (3062), with a
    /// chevron above and below only when the icons do not all fit (3064A); what the rail has over is shared evenly
    /// between its items (3066), so the first item stays at the top and power in the corner.
    /// </summary>
    public static class RailLayout
    {
        /// <summary>Icons side by side in one row of the space.</summary>
        public const int Columns = 2;

        /// <summary>The rows the icons need.</summary>
        public static int RowsNeeded(int icons) => (Math.Max(0, icons) + Columns - 1) / Columns;

        /// <summary>The space for <paramref name="rows"/> rows of icons in <paramref name="room"/> DIP: how many rows show,
        /// whether the chevrons show, and the height it takes. With no room for one row and the chevrons, it shows
        /// nothing rather than push the foot off the screen.</summary>
        public static (int shown, bool chevrons, double height) Space(double room, int rows, double rowHeight, double chevronHeight)
        {
            if (rows <= 0 || room <= 0) return (0, false, 0);
            if (rows * rowHeight <= room) return (rows, false, rows * rowHeight);
            int shown = (int)Math.Floor((room - 2 * chevronHeight) / rowHeight);
            if (shown <= 0) return (0, false, 0);
            shown = Math.Min(shown, rows);
            return (shown, true, shown * rowHeight + 2 * chevronHeight);
        }

        /// <summary>The farthest the space scrolls, in rows: 0 when every row shows.</summary>
        public static int MaxOffset(int rows, int shown) => Math.Max(0, rows - shown);

        /// <summary>The offset after a scroll of <paramref name="by"/> rows, kept between 0 and the end.</summary>
        public static int Scroll(int offset, int by, int rows, int shown) => Math.Max(0, Math.Min(MaxOffset(rows, shown), offset + by));

        /// <summary>The offset that brings an icon's row into view (a balloon, 3065A); kept when the row shows already.</summary>
        public static int OffsetShowing(int row, int offset, int rows, int shown)
        {
            if (shown <= 0) return offset;
            if (row < offset) return Scroll(0, row, rows, shown);
            if (row >= offset + shown) return Scroll(0, row - shown + 1, rows, shown);
            return offset;
        }

        /// <summary>Where each item starts (3066, redone 16 Dec 2026): the items before <paramref name="footStart"/> stack
        /// from the top with no room between them, and the foot (You, power) stacks against the bottom, so what the rail
        /// has over is one gap above the foot. With too little height the foot follows the rest, as the rail used to run.</summary>
        public static double[] Tops(IReadOnlyList<double> heights, int footStart, double total)
        {
            var tops = new double[heights.Count];
            double y = 0, foot = 0;
            for (int i = 0; i < footStart; i++) { tops[i] = y; y += heights[i]; }
            for (int i = footStart; i < heights.Count; i++) foot += heights[i];
            y = Math.Max(y, total - foot);
            for (int i = footStart; i < heights.Count; i++) { tops[i] = y; y += heights[i]; }
            return tops;
        }
    }

    /// <summary>
    /// The rail, top to bottom (3060, 3066): every child keeps its own height, the <see cref="Space"/> (the program icons)
    /// is measured with the height the others leave, and what is over is shared evenly between the items, so the pin
    /// stays at the top and power in the lower-right corner. A DockPanel gave the foot only what was left, and its four
    /// buttons ran off the screen.
    /// </summary>
    public sealed class RailPanel : Panel
    {
        /// <summary>The child that takes the height the rest leave (the program icons' slot), or null.</summary>
        public UIElement Space
        {
            get => _space;
            set { _space = value; InvalidateMeasure(); }
        }

        private UIElement _space;

        /// <summary>An item that gets a plate behind it while the theme has one (not the program icons).</summary>
        public static readonly DependencyProperty PlatedProperty = DependencyProperty.RegisterAttached(
            "Plated", typeof(bool), typeof(RailPanel), new PropertyMetadata(false, (d, e) => (VisualTreeHelper.GetParent(d) as RailPanel)?.Dress((UIElement)d)));

        public static bool GetPlated(DependencyObject o) => (bool)o.GetValue(PlatedProperty);
        public static void SetPlated(DependencyObject o, bool value) => o.SetValue(PlatedProperty, value);

        /// <summary>16 Dec 2026: the plate's brush from the theme (RodaRailPlate, null in themes without one), the glyph's
        /// colour on it (RodaRailGlyph) and the pointer's glow (RodaRailLit). While a plate is set the rail's text colour and
        /// hover colours are the plate's, so the icons read on it.</summary>
        public static readonly DependencyProperty PlateProperty = Register(nameof(Plate));
        public static readonly DependencyProperty PlateGlyphProperty = Register(nameof(PlateGlyph));
        public static readonly DependencyProperty PlateLitProperty = Register(nameof(PlateLit));

        public Brush Plate { get => (Brush)GetValue(PlateProperty); set => SetValue(PlateProperty, value); }
        public Brush PlateGlyph { get => (Brush)GetValue(PlateGlyphProperty); set => SetValue(PlateGlyphProperty, value); }
        public Brush PlateLit { get => (Brush)GetValue(PlateLitProperty); set => SetValue(PlateLitProperty, value); }

        private static DependencyProperty Register(string name) => DependencyProperty.Register(
            name, typeof(Brush), typeof(RailPanel), new FrameworkPropertyMetadata(null, (d, e) => ((RailPanel)d).PlateChanged()));

        private void PlateChanged()
        {
            foreach (UIElement child in InternalChildren) Dress(child);
            InvalidateVisual();
        }

        protected override void OnVisualChildrenChanged(DependencyObject added, DependencyObject removed)
        {
            base.OnVisualChildrenChanged(added, removed);
            if (added is UIElement child) Dress(child);
        }

        private static readonly string[] OwnHover = { "RodaBarHover", "RodaBarHoverLine", "MenuHeaderButtonBackground", "MenuHeaderButtonRaised", "MenuHeaderButtonSunken" };

        /// <summary>A plated item looks and answers the same as the power button: its glyph in the enamel colour whatever the
        /// icon set draws (the green battery, the orange brightness), no hover of its own (the rail draws one glow on the
        /// plate), and it repaints the plates when the pointer comes or goes.</summary>
        private void Dress(UIElement child)
        {
            if (!(child is FrameworkElement item)) return;
            bool on = Plate != null && GetPlated(child);
            if (on)
            {
                item.Resources["RodaBarText"] = PlateGlyph ?? Brushes.Black;
                foreach (string key in OwnHover) item.Resources[key] = Brushes.Transparent;
                item.IsMouseDirectlyOverChanged -= Repaint;
                item.IsMouseDirectlyOverChanged += Repaint;
                item.MouseEnter -= Repaint2;
                item.MouseEnter += Repaint2;
                item.MouseLeave -= Repaint2;
                item.MouseLeave += Repaint2;
                RoutedEventHandler loaded = null;
                loaded = (s, e) =>
                {
                    item.Loaded -= loaded;
                    Dispatcher.BeginInvoke(new Action(() => Enamel(item)), System.Windows.Threading.DispatcherPriority.Loaded);
                };
                if (item.IsLoaded) Dispatcher.BeginInvoke(new Action(() => Enamel(item)), System.Windows.Threading.DispatcherPriority.Loaded);
                else item.Loaded += loaded;
            }
            else
            {
                item.Resources.Remove("RodaBarText");
                foreach (string key in OwnHover) item.Resources.Remove(key);
                item.MouseEnter -= Repaint2;
                item.MouseLeave -= Repaint2;
            }
        }

        private void Repaint(object s, DependencyPropertyChangedEventArgs e) => InvalidateVisual();
        private void Repaint2(object s, System.Windows.Input.MouseEventArgs e) => InvalidateVisual();

        /// <summary>Every line and fill of the item's drawing takes the glyph colour (the amber dot of a running timer stays).</summary>
        private void Enamel(DependencyObject at)
        {
            if (Plate == null) return;
            if (at is System.Windows.Shapes.Shape shape && !(shape is System.Windows.Shapes.Ellipse e && e.Name.EndsWith("Dot")))
            {
                if (shape.Stroke != null) shape.Stroke = PlateGlyph;
                if (shape is System.Windows.Shapes.Rectangle && shape.Fill is SolidColorBrush) shape.Fill = Brushes.Transparent;   // the You tile: the plate is its tile
                else if (shape.Fill != null && !(shape.Fill is SolidColorBrush f && f.Color.A == 0)) shape.Fill = PlateGlyph;
            }
            // the battery: its outline takes the enamel; the charge colours stay, they are the backlight (the theme's disc mode)
            else if (at.GetType().Name == "BatteryRing" && at.GetType().GetField("InkProperty")?.GetValue(null) is DependencyProperty ink)
                at.SetValue(ink, PlateGlyph);
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(at); i++) Enamel(VisualTreeHelper.GetChild(at, i));
        }

        private static readonly Brush PlateShadow = Freeze(new SolidColorBrush(Color.FromArgb(0x78, 0, 0, 0)));
        private static readonly Pen PlateLight = new Pen(Freeze(new SolidColorBrush(Color.FromArgb(0xB0, 0xFF, 0xF6, 0xCF))), 1.2);
        private static readonly Pen PlateDark = new Pen(Freeze(new SolidColorBrush(Color.FromArgb(0x70, 0x30, 0x20, 0x05))), 1.2);

        private static T Freeze<T>(T freezable) where T : Freezable { freezable.Freeze(); return freezable; }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (Plate == null) return;
            foreach (UIElement child in InternalChildren)
            {
                if (!GetPlated(child) || child.Visibility != Visibility.Visible || !(child is FrameworkElement item) || item.ActualHeight <= 0) continue;
                Rect box = item.TransformToAncestor(this).TransformBounds(new Rect(item.RenderSize));
                double w = Math.Min(42, box.Width), h = Math.Min(34, box.Height - 2), cut = Math.Min(7, h / 3);
                double x = box.X + (box.Width - w) / 2, y = box.Y + (box.Height - h) / 2;
                Geometry Shape(double dy)
                {
                    var g = new StreamGeometry();
                    using (StreamGeometryContext c = g.Open())
                    {
                        c.BeginFigure(new Point(x + cut, y + dy), true, true);
                        c.PolyLineTo(new[]
                        {
                            new Point(x + w - cut, y + dy), new Point(x + w, y + cut + dy), new Point(x + w, y + h - cut + dy),
                            new Point(x + w - cut, y + h + dy), new Point(x + cut, y + h + dy), new Point(x, y + h - cut + dy), new Point(x, y + cut + dy)
                        }, true, false);
                    }
                    g.Freeze();
                    return g;
                }
                dc.DrawGeometry(PlateShadow, null, Shape(1.6));
                dc.DrawGeometry(Plate, null, Shape(0));
                if (item.IsMouseOver && PlateLit != null) dc.DrawGeometry(PlateLit, null, Shape(0));
                dc.DrawLine(PlateLight, new Point(x + cut, y + 1.4), new Point(x + w - cut, y + 1.4));
                dc.DrawLine(PlateDark, new Point(x + cut, y + h - 1.4), new Point(x + w - cut, y + h - 1.4));
            }
        }

        /// <summary>The first of the items that sit against the bottom edge (You, power); null: none does.</summary>
        public UIElement FootFrom { get; set; }

        protected override Size MeasureOverride(Size available)
        {
            double width = available.Width, used = 0;
            foreach (UIElement child in InternalChildren)
            {
                if (ReferenceEquals(child, _space)) continue;
                child.Measure(new Size(width, double.PositiveInfinity));
                used += child.DesiredSize.Height;
            }
            double height = double.IsInfinity(available.Height) ? used : available.Height;
            if (_space != null && InternalChildren.Contains(_space))
            {
                _space.Measure(new Size(width, Math.Max(0, height - used)));
                used += _space.DesiredSize.Height;
            }
            return new Size(double.IsInfinity(width) ? 0 : width, Math.Max(used, double.IsInfinity(available.Height) ? used : 0));
        }

        protected override Size ArrangeOverride(Size final)
        {
            var heights = new List<double>();
            foreach (UIElement child in InternalChildren)
                heights.Add(child.Visibility == Visibility.Collapsed ? 0 : child.DesiredSize.Height);
            int foot = FootFrom == null ? heights.Count : InternalChildren.IndexOf(FootFrom);
            double[] tops = RailLayout.Tops(heights, foot < 0 ? heights.Count : foot, final.Height);
            for (int i = 0; i < heights.Count; i++)
                InternalChildren[i].Arrange(new Rect(0, tops[i], final.Width, heights[i]));
            InvalidateVisual();   // the plates sit where the items now are
            return final;
        }
    }
}
