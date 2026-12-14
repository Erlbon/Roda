// Roda addition (new file, 11 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// A drop-down menu in rounded boxes, as the side panel's cards. A menu item with MenuBoxes.On opens its menu this way:
// each run of lines between two separators is one box, and a separator with MenuBoxes.Title is the box's heading. A run
// with no visible line draws nothing, its heading neither. The lines stay the menu's own items, so the keys work as before.
// With MenuBoxes.Columns (13 Dec 2026, 3000) the boxes stand side by side in columns; see PlaceColumns.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.Common
{
    public static class MenuBoxes
    {
        /// <summary>On the menu's top item: its menu is drawn in boxes.</summary>
        public static readonly DependencyProperty OnProperty =
            DependencyProperty.RegisterAttached("On", typeof(bool), typeof(MenuBoxes), new PropertyMetadata(false));
        public static bool GetOn(DependencyObject d) => (bool)d.GetValue(OnProperty);
        public static void SetOn(DependencyObject d, bool value) => d.SetValue(OnProperty, value);

        /// <summary>On a separator: the heading of the box under it.</summary>
        public static readonly DependencyProperty TitleProperty =
            DependencyProperty.RegisterAttached("Title", typeof(string), typeof(MenuBoxes), new PropertyMetadata(null));
        public static string GetTitle(DependencyObject d) => (string)d.GetValue(TitleProperty);
        public static void SetTitle(DependencyObject d, string value) => d.SetValue(TitleProperty, value);

        /// <summary>On a line that stands outside the boxes (the search line, the Programs menu).</summary>
        public static readonly DependencyProperty PlainProperty =
            DependencyProperty.RegisterAttached("Plain", typeof(bool), typeof(MenuBoxes), new PropertyMetadata(false));
        public static bool GetPlain(DependencyObject d) => (bool)d.GetValue(PlainProperty);
        public static void SetPlain(DependencyObject d, bool value) => d.SetValue(PlainProperty, value);

        /// <summary>On the menu's top item: its boxes fill at least this many columns side by side, more when the screen's
        /// height needs them (3000, 13 Dec 2026: the Roda menu's answer of the same day, "horisontally, like the program
        /// menu"). 0 or 1: one column, the boxes stacked.</summary>
        public static readonly DependencyProperty ColumnsProperty =
            DependencyProperty.RegisterAttached("Columns", typeof(int), typeof(MenuBoxes), new PropertyMetadata(0));
        public static int GetColumns(DependencyObject d) => (int)d.GetValue(ColumnsProperty);
        public static void SetColumns(DependencyObject d, int value) => d.SetValue(ColumnsProperty, value);

        // 3085B (14 Dec 2026, the Settings menu): a heading that folds its box. A folded box has the heading and no lines, and
        // is still drawn. Count (the text at the heading's right) and Glyph (an icon before the title) are drawn by the
        // heading's template; HeadingBrush is the colour a chosen box colour gives the title.
        public static readonly DependencyProperty FoldableProperty =
            DependencyProperty.RegisterAttached("Foldable", typeof(bool), typeof(MenuBoxes), new PropertyMetadata(false));
        public static bool GetFoldable(DependencyObject d) => (bool)d.GetValue(FoldableProperty);
        public static void SetFoldable(DependencyObject d, bool value) => d.SetValue(FoldableProperty, value);

        public static readonly DependencyProperty FoldedProperty =
            DependencyProperty.RegisterAttached("Folded", typeof(bool), typeof(MenuBoxes), new PropertyMetadata(false));
        public static bool GetFolded(DependencyObject d) => (bool)d.GetValue(FoldedProperty);
        public static void SetFolded(DependencyObject d, bool value) => d.SetValue(FoldedProperty, value);

        public static readonly DependencyProperty CountProperty =
            DependencyProperty.RegisterAttached("Count", typeof(string), typeof(MenuBoxes), new PropertyMetadata(null));
        public static string GetCount(DependencyObject d) => (string)d.GetValue(CountProperty);
        public static void SetCount(DependencyObject d, string value) => d.SetValue(CountProperty, value);

        public static readonly DependencyProperty GlyphProperty =
            DependencyProperty.RegisterAttached("Glyph", typeof(string), typeof(MenuBoxes), new PropertyMetadata(null));
        public static string GetGlyph(DependencyObject d) => (string)d.GetValue(GlyphProperty);
        public static void SetGlyph(DependencyObject d, string value) => d.SetValue(GlyphProperty, value);

        public static readonly DependencyProperty HeadingBrushProperty =
            DependencyProperty.RegisterAttached("HeadingBrush", typeof(Brush), typeof(MenuBoxes), new PropertyMetadata(null));
        public static Brush GetHeadingBrush(DependencyObject d) => (Brush)d.GetValue(HeadingBrushProperty);
        public static void SetHeadingBrush(DependencyObject d, Brush value) => d.SetValue(HeadingBrushProperty, value);

        /// <summary>On the menu's top item: a chosen colour for all its boxes (2979B, 2980A); null keeps the theme's own.</summary>
        public static readonly DependencyProperty BoxFillProperty =
            DependencyProperty.RegisterAttached("BoxFill", typeof(Brush), typeof(MenuBoxes), new PropertyMetadata(null));
        public static Brush GetBoxFill(DependencyObject d) => (Brush)d.GetValue(BoxFillProperty);
        public static void SetBoxFill(DependencyObject d, Brush value) => d.SetValue(BoxFillProperty, value);

        public static readonly DependencyProperty BoxLineProperty =
            DependencyProperty.RegisterAttached("BoxLine", typeof(Brush), typeof(MenuBoxes), new PropertyMetadata(null));
        public static Brush GetBoxLine(DependencyObject d) => (Brush)d.GetValue(BoxLineProperty);
        public static void SetBoxLine(DependencyObject d, Brush value) => d.SetValue(BoxLineProperty, value);

        /// <summary>Set by the panel on every line of a menu in boxes, for the templates.</summary>
        public static readonly DependencyProperty InBoxProperty =
            DependencyProperty.RegisterAttached("InBox", typeof(bool), typeof(MenuBoxes), new PropertyMetadata(false));
        public static bool GetInBox(DependencyObject d) => (bool)d.GetValue(InBoxProperty);
        public static void SetInBox(DependencyObject d, bool value) => d.SetValue(InBoxProperty, value);
    }

    /// <summary>The panel of a drop-down menu: a plain stack, or the boxes.</summary>
    public class BoxedMenuPanel : StackPanel
    {
        public static readonly DependencyProperty BoxedProperty = DependencyProperty.Register(nameof(Boxed), typeof(bool), typeof(BoxedMenuPanel),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty FillProperty = DependencyProperty.Register(nameof(Fill), typeof(Brush), typeof(BoxedMenuPanel),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty LineProperty = DependencyProperty.Register(nameof(Line), typeof(Brush), typeof(BoxedMenuPanel),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

        public bool Boxed { get => (bool)GetValue(BoxedProperty); set => SetValue(BoxedProperty, value); }
        public Brush Fill { get => (Brush)GetValue(FillProperty); set => SetValue(FillProperty, value); }
        /// <summary>A menu that is one plain line (the Programs menu's control) is laid out as ever.</summary>
        private bool InBoxes => Boxed && InternalChildren.Cast<UIElement>().Any(c => !MenuBoxes.GetPlain(c));

        public Brush Line { get => (Brush)GetValue(LineProperty); set => SetValue(LineProperty, value); }

        /// <summary>A colour chosen for the menu's boxes (MenuBoxes.BoxFill and BoxLine); null: Fill and Line.</summary>
        public static readonly DependencyProperty TintFillProperty = DependencyProperty.Register(nameof(TintFill), typeof(Brush), typeof(BoxedMenuPanel),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public static readonly DependencyProperty TintLineProperty = DependencyProperty.Register(nameof(TintLine), typeof(Brush), typeof(BoxedMenuPanel),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));
        public Brush TintFill { get => (Brush)GetValue(TintFillProperty); set => SetValue(TintFillProperty, value); }
        public Brush TintLine { get => (Brush)GetValue(TintLineProperty); set => SetValue(TintLineProperty, value); }

        public static readonly DependencyProperty ColumnsProperty = DependencyProperty.Register(nameof(Columns), typeof(int), typeof(BoxedMenuPanel),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public int Columns { get => (int)GetValue(ColumnsProperty); set => SetValue(ColumnsProperty, value); }

        /// <summary>How tall the columns may grow before another is added; the work area by default.</summary>
        public double Room { get; set; } = double.NaN;

        private bool InColumns => InBoxes && Columns > 1;

        private const double Side = 8, Edge = 5, Gap = 8, PadX = 4, PadY = 5, Corner = 6;

        private readonly List<Rect> _boxes = new List<Rect>();
        private List<KeyValuePair<UIElement, Rect>> _places = new List<KeyValuePair<UIElement, Rect>>();

        /// <summary>The boxes as last laid out (for the tests).</summary>
        public IReadOnlyList<Rect> Boxes => _boxes;

        public BoxedMenuPanel()
        {
            PreviewKeyDown += OnColumnKeys;
        }

        protected override Size MeasureOverride(Size constraint)
        {
            if (InColumns) return MeasureColumns();
            if (!InBoxes)
            {
                // A stack offers its lines any height, so a menu that is one plain line never heard the popup's limit and
                // was cut off instead of scrolling (the Programs menu on a small screen).
                if (InternalChildren.Count != 1) return base.MeasureOverride(constraint);
                InternalChildren[0].Measure(constraint);
                return InternalChildren[0].DesiredSize;
            }
            double inner = Math.Max(0, constraint.Width - 2 * (Side + PadX)), widest = 0;
            foreach (UIElement child in InternalChildren)
            {
                MenuBoxes.SetInBox(child, true);
                child.Measure(new Size(inner, double.PositiveInfinity));
                widest = Math.Max(widest, child.DesiredSize.Width);
            }
            return new Size(widest + 2 * (Side + PadX), Place(widest + 2 * (Side + PadX)));
        }

        protected override Size ArrangeOverride(Size arrangeSize)
        {
            if (!InBoxes)
            {
                _boxes.Clear();
                return base.ArrangeOverride(arrangeSize);
            }
            if (InColumns) PlaceColumns(arrangeSize.Width);
            else Place(arrangeSize.Width);
            foreach (var p in _places) p.Key.Arrange(p.Value);
            InvalidateVisual();
            return arrangeSize;
        }

        /// <summary>Works out where the lines and the boxes go; returns the height of it all.</summary>
        private double Place(double width)
        {
            _boxes.Clear();
            _places = new List<KeyValuePair<UIElement, Rect>>();
            double y = Edge, start = -1;
            UIElement heading = null;
            void Put(UIElement e)
            {
                _places.Add(new KeyValuePair<UIElement, Rect>(e, new Rect(Side + PadX, y, Math.Max(0, width - 2 * (Side + PadX)), e.DesiredSize.Height)));
                y += e.DesiredSize.Height;
            }
            void Nowhere(UIElement e)
            {
                if (e != null) _places.Add(new KeyValuePair<UIElement, Rect>(e, new Rect(0, 0, 0, 0)));
            }
            void End()
            {
                if (start >= 0)
                {
                    y += PadY;
                    _boxes.Add(new Rect(Side, start, Math.Max(0, width - 2 * Side), y - start));
                    y += Gap;
                    start = -1;
                }
                Nowhere(heading);
                heading = null;
            }
            foreach (UIElement child in InternalChildren)
            {
                if (child.Visibility == Visibility.Collapsed) continue;
                if (child is Separator)
                {
                    End();
                    if (MenuBoxes.GetTitle(child) != null) heading = child;
                    else Nowhere(child);
                }
                else if (MenuBoxes.GetPlain(child))
                {
                    End();
                    _places.Add(new KeyValuePair<UIElement, Rect>(child, new Rect(0, y, width, child.DesiredSize.Height)));
                    y += child.DesiredSize.Height + Gap;
                }
                else
                {
                    if (start < 0)
                    {
                        start = y;
                        y += PadY;
                        if (heading != null) Put(heading);
                        heading = null;
                    }
                    Put(child);
                }
            }
            End();
            return Math.Max(0, y - Gap + Edge);
        }

        // ---- columns (3000, 13 Dec 2026) ----
        // Plain lines run across the top over all columns. The boxes are filled, in order, into Columns columns at least
        // (ColumnPacker, as the Programs menu's sections), more when the screen's height needs them; the last box of each
        // column stretches so all columns end on one line.

        private sealed class Box
        {
            public UIElement Heading;
            public readonly List<UIElement> Lines = new List<UIElement>();
            public double Height => 2 * PadY + (Heading?.DesiredSize.Height ?? 0) + Lines.Sum(l => l.DesiredSize.Height);
            public double Width => Math.Max(Heading?.DesiredSize.Width ?? 0, Lines.Select(l => l.DesiredSize.Width).DefaultIfEmpty(0).Max()) + 2 * PadX;
        }

        private const double ColumnGap = 10;
        private readonly Dictionary<UIElement, int> _columnOf = new Dictionary<UIElement, int>();

        /// <summary>The plain lines, the boxes with something to show, and what is drawn nowhere.</summary>
        private (List<UIElement> plain, List<Box> boxes, List<UIElement> nowhere) Group()
        {
            var plain = new List<UIElement>();
            var boxes = new List<Box>();
            var nowhere = new List<UIElement>();
            Box current = null;
            UIElement heading = null;
            void End()
            {
                if (current != null) boxes.Add(current);
                else if (heading != null && MenuBoxes.GetFolded(heading)) boxes.Add(new Box { Heading = heading });   // a folded box: its heading only
                else if (heading != null) nowhere.Add(heading);
                current = null;
                heading = null;
            }
            foreach (UIElement child in InternalChildren)
            {
                if (child.Visibility == Visibility.Collapsed) continue;
                if (child is Separator)
                {
                    End();
                    if (MenuBoxes.GetTitle(child) != null) heading = child;
                    else nowhere.Add(child);
                }
                else if (MenuBoxes.GetPlain(child))
                {
                    End();
                    plain.Add(child);
                }
                else
                {
                    if (current == null) current = new Box { Heading = heading };
                    heading = null;
                    current.Lines.Add(child);
                }
            }
            End();
            return (plain, boxes, nowhere);
        }

        private Size MeasureColumns()
        {
            foreach (UIElement child in InternalChildren)
            {
                MenuBoxes.SetInBox(child, true);
                child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            }
            return PlaceColumns(double.NaN);
        }

        /// <summary>Lays out the plain lines and the columns; width NaN: as wide as they need. Returns the size.</summary>
        private Size PlaceColumns(double width)
        {
            _boxes.Clear();
            _columnOf.Clear();
            _places = new List<KeyValuePair<UIElement, Rect>>();
            var (plain, boxes, nowhere) = Group();
            foreach (UIElement e in nowhere) _places.Add(new KeyValuePair<UIElement, Rect>(e, new Rect(0, 0, 0, 0)));

            double top = plain.Sum(p => p.DesiredSize.Height + Gap);
            double room = (double.IsNaN(Room) ? SystemParameters.WorkArea.Height - 80 : Room) - top - 2 * Edge;
            List<List<int>> packed = ColumnPacker.Pack(boxes.Select(b => b.Height + Gap).ToList(), room + Gap, int.MaxValue, Columns);
            var widths = packed.Select(c => c.Max(i => boxes[i].Width)).ToList();
            double natural = 2 * Side + widths.Sum() + ColumnGap * Math.Max(0, widths.Count - 1);
            double widestPlain = plain.Count == 0 ? 0 : plain.Max(p => p.DesiredSize.Width);
            if (double.IsNaN(width)) width = Math.Max(natural, widestPlain);
            double spare = widths.Count == 0 ? 0 : Math.Max(0, width - natural) / widths.Count;   // a wider top line widens every column alike

            double y = Edge;
            foreach (UIElement p in plain)
            {
                _places.Add(new KeyValuePair<UIElement, Rect>(p, new Rect(0, y, width, p.DesiredSize.Height)));
                y += p.DesiredSize.Height + Gap;
            }
            double foot = y + packed.Select(c => c.Sum(i => boxes[i].Height) + Gap * (c.Count - 1)).DefaultIfEmpty(0).Max();

            double x = Side;
            for (int c = 0; c < packed.Count; c++)
            {
                double w = widths[c] + spare, by = y;
                for (int k = 0; k < packed[c].Count; k++)
                {
                    Box box = boxes[packed[c][k]];
                    double start = by, ly = by + PadY;
                    foreach (UIElement e in (box.Heading == null ? box.Lines : box.Lines.Prepend(box.Heading)))
                    {
                        _places.Add(new KeyValuePair<UIElement, Rect>(e, new Rect(x + PadX, ly, Math.Max(0, w - 2 * PadX), e.DesiredSize.Height)));
                        _columnOf[e] = c;
                        ly += e.DesiredSize.Height;
                    }
                    bool last = k == packed[c].Count - 1;
                    double end = last ? foot : start + box.Height;   // the last box reaches the common foot
                    _boxes.Add(new Rect(x, start, w, end - start));
                    by = end + Gap;
                }
                x += w + ColumnGap;
            }
            return new Size(width, Math.Max(y, foot) + Edge - (packed.Count == 0 ? Gap : 0));
        }

        /// <summary>In columns, Up and Down run through the lines in order (on into the next box and column), and Left
        /// and Right jump to the nearest line of the column beside. Past the outer columns Left and Right do what they
        /// always did: the next menu on the bar.</summary>
        private void OnColumnKeys(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (!InColumns || e.Handled) return;
            var lines = _places.Where(p => _columnOf.ContainsKey(p.Key) && p.Key is MenuItem m && m.IsEnabled && m.Focusable && m.IsVisible)
                .Select(p => (Item: (MenuItem)p.Key, Column: _columnOf[p.Key], Rect: p.Value)).ToList();
            if (lines.Count == 0) return;
            int at = lines.FindIndex(l => l.Item.IsKeyboardFocusWithin);
            MenuItem to = null;
            switch (e.Key)
            {
                case Key.Down:
                    if (at >= 0 && lines[at].Item.IsSubmenuOpen) return;
                    to = lines[at < 0 ? 0 : (at + 1) % lines.Count].Item;
                    break;
                case Key.Up:
                    if (at >= 0 && lines[at].Item.IsSubmenuOpen) return;
                    to = lines[at <= 0 ? lines.Count - 1 : at - 1].Item;
                    break;
                case Key.Left:
                case Key.Right:
                    if (at < 0) return;
                    var here = lines[at];
                    if (e.Key == Key.Right && here.Item.HasItems) return;   // Right opens its submenu, as ever
                    int column = here.Column + (e.Key == Key.Right ? 1 : -1);
                    var beside = lines.Where(l => l.Column == column).ToList();
                    if (beside.Count == 0) return;
                    double mid = here.Rect.Top + here.Rect.Height / 2;
                    to = beside.OrderBy(l => Math.Abs(l.Rect.Top + l.Rect.Height / 2 - mid)).First().Item;
                    break;
                default:
                    return;
            }
            to.Focus();
            e.Handled = true;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (!Boxed) return;
            Brush fill = TintFill ?? Fill, line = TintLine ?? Line;
            var pen = line == null ? null : new Pen(line, 1);
            foreach (Rect b in _boxes)
            {
                Rect r = new Rect(b.X + 0.5, b.Y + 0.5, Math.Max(0, b.Width - 1), Math.Max(0, b.Height - 1));
                dc.PushGuidelineSet(new GuidelineSet(new[] { b.Left, b.Left + 1, b.Right - 1, b.Right }, new[] { b.Top, b.Top + 1, b.Bottom - 1, b.Bottom }));
                // 2722 (11 Dec 2026): the boxes take Roda's cut corners, like every menu and panel (Erlend: "2722: cut").
                // Was a rounded rectangle of 8.
                dc.DrawGeometry(fill, pen, DecoGeometry.Chamfer(r, new CornerRadius(Corner), new Thickness(0)));
                dc.Pop();
            }
        }
    }
}
