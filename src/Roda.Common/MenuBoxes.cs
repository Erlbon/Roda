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
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.Common
{
    public enum DropMark { None, Above, Below }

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

        /// <summary>On a line in a menu with columns: it stands at the top of the first column, outside any box, with the
        /// boxes under it (the Roda card, 16 Dec 2026). Plain lines run across all columns instead.</summary>
        public static readonly DependencyProperty LeadProperty =
            DependencyProperty.RegisterAttached("Lead", typeof(bool), typeof(MenuBoxes), new PropertyMetadata(false));
        public static bool GetLead(DependencyObject d) => (bool)d.GetValue(LeadProperty);
        public static void SetLead(DependencyObject d, bool value) => d.SetValue(LeadProperty, value);

        /// <summary>On a line in a menu with columns: it runs across all columns under the boxes (the power tools' power
        /// buttons, 22 Dec 2026). Plain lines run across the top instead.</summary>
        public static readonly DependencyProperty FootProperty =
            DependencyProperty.RegisterAttached("Foot", typeof(bool), typeof(MenuBoxes), new PropertyMetadata(false));
        public static bool GetFoot(DependencyObject d) => (bool)d.GetValue(FootProperty);
        public static void SetFoot(DependencyObject d, bool value) => d.SetValue(FootProperty, value);

        /// <summary>On the menu's top item: its boxes fill at least this many columns side by side, more when the screen's
        /// height needs them (3000, 13 Dec 2026: the Roda menu's answer of the same day, "horisontally, like the program
        /// menu"). 1: one column that scrolls as a whole. 0: one column, the boxes stacked.</summary>
        public static readonly DependencyProperty ColumnsProperty =
            DependencyProperty.RegisterAttached("Columns", typeof(int), typeof(MenuBoxes), new PropertyMetadata(0));
        public static int GetColumns(DependencyObject d) => (int)d.GetValue(ColumnsProperty);
        public static void SetColumns(DependencyObject d, int value) => d.SetValue(ColumnsProperty, value);

        /// <summary>On the menu's top item: at most this many columns (16 Dec 2026: the Settings menu ran across the whole
        /// screen); boxes too tall for it scroll. 0: as many as the screen's height needs.</summary>
        public static readonly DependencyProperty MaxColumnsProperty =
            DependencyProperty.RegisterAttached("MaxColumns", typeof(int), typeof(MenuBoxes), new PropertyMetadata(0));
        public static int GetMaxColumns(DependencyObject d) => (int)d.GetValue(MaxColumnsProperty);
        public static void SetMaxColumns(DependencyObject d, int value) => d.SetValue(MaxColumnsProperty, value);

        /// <summary>On the menu's top item: how wide the menu may be, in DIPs (16 Dec 2026: the screen less the status panel); fewer columns then.</summary>
        public static readonly DependencyProperty RoomWidthProperty =
            DependencyProperty.RegisterAttached("RoomWidth", typeof(double), typeof(MenuBoxes), new PropertyMetadata(double.NaN));
        public static double GetRoomWidth(DependencyObject d) => (double)d.GetValue(RoomWidthProperty);
        public static void SetRoomWidth(DependencyObject d, double value) => d.SetValue(RoomWidthProperty, value);

        /// <summary>On the menu's top item: how tall the menu may be, in DIPs; boxes taller than that scroll. NaN: the work area.</summary>
        public static readonly DependencyProperty RoomProperty =
            DependencyProperty.RegisterAttached("Room", typeof(double), typeof(MenuBoxes), new PropertyMetadata(double.NaN));
        public static double GetRoom(DependencyObject d) => (double)d.GetValue(RoomProperty);
        public static void SetRoom(DependencyObject d, double value) => d.SetValue(RoomProperty, value);

        /// <summary>Lets the menu reach from its own button to the work area's right edge, which stops short of a docked status
        /// panel (16 Dec 2026); wider than that it has fewer columns. With heightShare, it is also no taller than that share
        /// of the work area's height. Call when the menu opens.</summary>
        public static void LimitToWorkArea(FrameworkElement root, double heightShare = 0)
        {
            PresentationSource source = PresentationSource.FromVisual(root);
            if (source == null) return;
            Point at = root.PointToScreen(new Point(0, 0));
            System.Drawing.Rectangle work = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)at.X, (int)at.Y)).WorkingArea;
            double scale = source.CompositionTarget.TransformToDevice.M11;
            SetRoomWidth(root, (work.Right - at.X) / scale);
            if (heightShare > 0) SetRoom(root, work.Height * heightShare / scale);
        }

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

        /// <summary>A drawn icon (16 x 16, strokes) before the title, in place of a font's Glyph: the Programs menu's.</summary>
        public static readonly DependencyProperty GlyphPathProperty =
            DependencyProperty.RegisterAttached("GlyphPath", typeof(Geometry), typeof(MenuBoxes), new PropertyMetadata(null));
        public static Geometry GetGlyphPath(DependencyObject d) => (Geometry)d.GetValue(GlyphPathProperty);
        public static void SetGlyphPath(DependencyObject d, Geometry value) => d.SetValue(GlyphPathProperty, value);

        /// <summary>The name of the heading's part under the pointer: arrow, editUp, editDown, editRemove. Found by the visual:
        /// InputHitTest gives a TextBlock's Run for the text of ▲ ▼ ×, and a Run has no Name.</summary>
        public static string PartAt(Visual heading, MouseEventArgs e) =>
            VisualTreeHelper.HitTest(heading, e.GetPosition((IInputElement)heading))?.VisualHit is FrameworkElement part ? part.Name : null;

        /// <summary>3840A (18 Dec 2026, the Files menu's Edit mode): the heading shows its grip, ▲ ▼ and ×; the menu draws
        /// nothing of what they do, it hears the clicks on the elements named editUp, editDown and editRemove (PartAt).</summary>
        public static readonly DependencyProperty EditingProperty =
            DependencyProperty.RegisterAttached("Editing", typeof(bool), typeof(MenuBoxes), new PropertyMetadata(false));
        public static bool GetEditing(DependencyObject d) => (bool)d.GetValue(EditingProperty);
        public static void SetEditing(DependencyObject d, bool value) => d.SetValue(EditingProperty, value);

        /// <summary>A button the menu puts at a heading's right (the Settings menu's Edit mode). A separator is disabled, so
        /// it hears nothing itself: the menu finds what is under the pointer on the heading's own events.</summary>
        public static readonly DependencyProperty HeadingButtonProperty =
            DependencyProperty.RegisterAttached("HeadingButton", typeof(UIElement), typeof(MenuBoxes), new PropertyMetadata(null));
        public static UIElement GetHeadingButton(DependencyObject d) => (UIElement)d.GetValue(HeadingButtonProperty);
        public static void SetHeadingButton(DependencyObject d, UIElement value) => d.SetValue(HeadingButtonProperty, value);

        /// <summary>A heading dragged over in Edit mode: a bar above or below it marks where the dragged box will land.</summary>
        public static readonly DependencyProperty DropMarkProperty =
            DependencyProperty.RegisterAttached("DropMark", typeof(DropMark), typeof(MenuBoxes), new PropertyMetadata(DropMark.None));
        public static DropMark GetDropMark(DependencyObject d) => (DropMark)d.GetValue(DropMarkProperty);
        public static void SetDropMark(DependencyObject d, DropMark value) => d.SetValue(DropMarkProperty, value);

        public static readonly DependencyProperty HeadingBrushProperty =
            DependencyProperty.RegisterAttached("HeadingBrush", typeof(Brush), typeof(MenuBoxes), new PropertyMetadata(null));
        public static Brush GetHeadingBrush(DependencyObject d) => (Brush)d.GetValue(HeadingBrushProperty);
        public static void SetHeadingBrush(DependencyObject d, Brush value) => d.SetValue(HeadingBrushProperty, value);

        /// <summary>A heading with keys of its own: a stop in the column walk. A separator is disabled unless told otherwise and
        /// takes no focus. The mouse still passes it by to the panel, which hands the clicks on (OnMouseLeftButtonUp).</summary>
        public static void MakeKeyStop(Separator heading)
        {
            heading.IsEnabled = true;
            heading.IsHitTestVisible = false;
            heading.Focusable = true;
            heading.FocusVisualStyle = null;
            ToolTipService.SetShowsToolTipOnKeyboardFocus(heading, false);   // it would lie over the box's first line
        }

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

        public static readonly DependencyProperty MaxColumnsProperty = DependencyProperty.Register(nameof(MaxColumns), typeof(int), typeof(BoxedMenuPanel),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        public int MaxColumns { get => (int)GetValue(MaxColumnsProperty); set => SetValue(MaxColumnsProperty, value); }

        public static readonly DependencyProperty RoomProperty = DependencyProperty.Register(nameof(Room), typeof(double), typeof(BoxedMenuPanel),
            new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        /// <summary>How tall the columns may grow before another is added; the work area by default.</summary>
        public double Room { get => (double)GetValue(RoomProperty); set => SetValue(RoomProperty, value); }

        public static readonly DependencyProperty RoomWidthProperty = DependencyProperty.Register(nameof(RoomWidth), typeof(double), typeof(BoxedMenuPanel),
            new FrameworkPropertyMetadata(double.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));
        /// <summary>How wide the menu may be: more columns than fit are dropped, and their boxes scroll.</summary>
        public double RoomWidth { get => (double)GetValue(RoomWidthProperty); set => SetValue(RoomWidthProperty, value); }

        private bool InColumns => InBoxes && Columns > 0;

        private const double Side = 8, Edge = 5, Gap = 8, PadX = 4, PadY = 5, Corner = 6;

        private readonly List<Rect> _boxes = new List<Rect>();
        private List<KeyValuePair<UIElement, Rect>> _places = new List<KeyValuePair<UIElement, Rect>>();

        /// <summary>The boxes as last laid out (for the tests).</summary>
        public IReadOnlyList<Rect> Boxes => _boxes;

        public BoxedMenuPanel()
        {
            PreviewKeyDown += OnColumnKeys;
            GotKeyboardFocus += (s, e) =>
            {
                // Tab, or a heading given the keyboard back after its box moved, can land on a line that is scrolled away
                UIElement line = _places.FirstOrDefault(p => p.Key.IsKeyboardFocusWithin).Key;
                if (InColumns && line is FrameworkElement { ActualHeight: 0 }) ScrollTo(line);
            };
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
                ForgetColumns();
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
            ForgetColumns();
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
            /// <summary>The tallest the box may be; a box with more lines than fit scrolls its lines (mouse wheel).</summary>
            public double Cap = double.PositiveInfinity;
            public double Avail;   // room for lines, set by the last layout
            public double ListTop;   // where the lines start, set by the last layout
            /// <summary>A whole column's list: its scroll position is kept by the menu's top line, which outlives a rebuild of the rest, and the column's number.</summary>
            public object Anchor;
            public object Key => Anchor ?? Heading ?? Lines[0];

            private readonly HashSet<int> _starts = new HashSet<int>();
            /// <summary>The height line i takes; the first of a joined box has the edges and the gap between two boxes above it.</summary>
            public double Room(int i) => Lines[i].DesiredSize.Height + (_starts.Contains(i) ? 2 * PadY + Gap : 0);

            /// <summary>Boxes that do not fit under each other: they scroll as one list, each still drawn as a box.</summary>
            public static Box Joined(IEnumerable<Box> boxes, object anchor)
            {
                var one = new Box { Anchor = anchor };
                foreach (Box b in boxes)
                {
                    if (one.Lines.Count > 0) one._starts.Add(one.Lines.Count);
                    if (b.Heading != null) one.Lines.Add(b.Heading);
                    one.Lines.AddRange(b.Lines);
                }
                return one;
            }
            public double Height => Math.Min(Cap, 2 * PadY + (Heading?.DesiredSize.Height ?? 0) + Total);
            public double Total => Enumerable.Range(0, Lines.Count).Sum(Room);
            public double Width => Math.Max(Heading?.DesiredSize.Width ?? 0, Lines.Select(l => l.DesiredSize.Width).DefaultIfEmpty(0).Max()) + 2 * PadX;
        }

        private const double ColumnGap = 10;
        private readonly Dictionary<UIElement, int> _columnOf = new Dictionary<UIElement, int>();
        private readonly Dictionary<object, int> _first = new Dictionary<object, int>();   // a box's first shown line, by its Key
        private readonly Dictionary<UIElement, Box> _boxOf = new Dictionary<UIElement, Box>();
        private readonly List<(Rect Area, Box Box)> _boxViews = new List<(Rect, Box)>();

        /// <summary>The largest first line that still fills the box to its foot.</summary>
        private static int LastFirst(Box box)
        {
            double used = 0;
            int first = box.Lines.Count;
            while (first > 0 && used + box.Room(first - 1) <= box.Avail + 0.5)
                used += box.Room(--first);
            return first;
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            Point at = e.GetPosition(this);
            foreach (var view in _boxViews)
            {
                if (!view.Area.Contains(at)) continue;
                int max = LastFirst(view.Box);
                if (max == 0) break;   // the box shows all it has: the wheel is not ours
                _first.TryGetValue(view.Box.Key, out int first);
                _first[view.Box.Key] = Math.Max(0, Math.Min(max, first + (e.Delta > 0 ? -3 : 3)));
                InvalidateArrange();
                e.Handled = true;
                return;
            }
            base.OnMouseWheel(e);
        }

        // ---- the scroll bar of a box with more lines than fit (16 Dec 2026): a thin thumb in the box's right margin, no track ----

        private const double BarGutter = 8, BarWidth = 4, BarMinThumb = 24;
        private Box _dragging;

        /// <summary>The bar's track for a box that scrolls; null for one that shows all it has.</summary>
        private static Rect? Track(Rect area, Box box) =>
            LastFirst(box) > 0 && box.Avail > 0 ? new Rect(area.Right - BarGutter, box.ListTop, BarGutter, box.Avail) : (Rect?)null;

        private Rect Thumb(Rect track, Box box)
        {
            double total = box.Total;
            double height = Math.Max(BarMinThumb, track.Height * Math.Min(1, box.Avail / Math.Max(1, total)));
            _first.TryGetValue(box.Key, out int first);
            double top = track.Top + (track.Height - height) * first / Math.Max(1, LastFirst(box));
            return new Rect(track.Right - BarWidth - 1, top, BarWidth, height);
        }

        private void DragTo(Box box, Rect track, double y)
        {
            double height = Thumb(track, box).Height;
            double share = Math.Max(0, Math.Min(1, (y - track.Top - height / 2) / Math.Max(1, track.Height - height)));
            _first[box.Key] = (int)Math.Round(share * LastFirst(box));
            InvalidateArrange();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            Point at = e.GetPosition(this);
            foreach (var view in _boxViews)
            {
                Rect? track = Track(view.Area, view.Box);
                if (track == null || !track.Value.Contains(at)) continue;
                _dragging = view.Box;
                CaptureMouse();
                DragTo(view.Box, track.Value, at.Y);
                e.Handled = true;
                return;
            }
            // the press on a heading lands on the panel too (see OnMouseLeftButtonUp)
            foreach (var place in _places)
            {
                if (place.Key is Separator heading && (MenuBoxes.GetFoldable(heading) || MenuBoxes.GetEditing(heading)) && place.Value.Contains(at))
                {
                    heading.RaiseEvent(new MouseButtonEventArgs(e.MouseDevice, e.Timestamp, MouseButton.Left) { RoutedEvent = PreviewMouseLeftButtonDownEvent, Source = heading });
                    e.Handled = true;
                    return;
                }
            }
            base.OnMouseLeftButtonDown(e);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (_dragging != null)
            {
                var view = _boxViews.FirstOrDefault(v => v.Box == _dragging);
                Rect? track = view.Box == null ? null : Track(view.Area, view.Box);
                if (track != null) DragTo(_dragging, track.Value, e.GetPosition(this).Y);
                e.Handled = true;
                return;
            }
            base.OnMouseMove(e);
        }

        // A click on a heading lands on the panel itself (16 Dec 2026), so the panel passes it to the heading it is over.
        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (_dragging != null)
            {
                _dragging = null;
                ReleaseMouseCapture();
                e.Handled = true;
                return;
            }
            Point at = e.GetPosition(this);
            foreach (var place in _places)
            {
                if (place.Key is Separator heading && (MenuBoxes.GetFoldable(heading) || MenuBoxes.GetEditing(heading)) && place.Value.Contains(at))
                {
                    heading.RaiseEvent(new MouseButtonEventArgs(e.MouseDevice, e.Timestamp, MouseButton.Left) { RoutedEvent = PreviewMouseLeftButtonUpEvent, Source = heading });
                    e.Handled = true;
                    return;
                }
            }
            base.OnMouseLeftButtonUp(e);
        }

        /// <summary>Scrolls the line's box so the line shows.</summary>
        private void ScrollTo(UIElement line)
        {
            if (!_boxOf.TryGetValue(line, out Box box)) return;
            int index = box.Lines.IndexOf(line);
            _first.TryGetValue(box.Key, out int first);
            if (index < first) first = index;
            else
            {
                double used = box.Room(index);
                int earliest = index;   // the earliest first line that still shows this one
                while (earliest > 0 && used + box.Room(earliest - 1) <= box.Avail + 0.5)
                    used += box.Room(--earliest);
                first = Math.Max(first, earliest);
            }
            _first[box.Key] = first;
            InvalidateArrange();
            UpdateLayout();
        }

        /// <summary>The plain lines, the boxes with something to show, and what is drawn nowhere.</summary>
        private (List<UIElement> plain, List<Box> boxes, List<UIElement> nowhere, List<UIElement> lead, List<UIElement> feet) Group()
        {
            var plain = new List<UIElement>();
            var feet = new List<UIElement>();
            var lead = new List<UIElement>();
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
                else if (MenuBoxes.GetLead(child))
                {
                    End();
                    lead.Add(child);
                }
                else if (MenuBoxes.GetFoot(child))
                {
                    End();
                    feet.Add(child);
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
            return (plain, boxes, nowhere, lead, feet);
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
        private void ForgetColumns()
        {
            _columnOf.Clear();
            _boxOf.Clear();
            _boxViews.Clear();
        }

        private Size PlaceColumns(double width)
        {
            _boxes.Clear();
            ForgetColumns();
            _places = new List<KeyValuePair<UIElement, Rect>>();
            var (plain, boxes, nowhere, lead, feet) = Group();
            if (Columns == 1 && boxes.Count > 0) boxes = new List<Box> { Box.Joined(boxes, (plain.FirstOrDefault(), 0)) };
            double leadHeight = lead.Sum(l => l.DesiredSize.Height), leadWidth = lead.Select(l => l.DesiredSize.Width).DefaultIfEmpty(0).Max();
            foreach (UIElement e in nowhere) _places.Add(new KeyValuePair<UIElement, Rect>(e, new Rect(0, 0, 0, 0)));

            double top = plain.Sum(p => p.DesiredSize.Height + Gap) + feet.Sum(f => f.DesiredSize.Height + Gap);
            double screen = SystemParameters.WorkArea.Height - 80 - top - 2 * Edge;
            double room = double.IsNaN(Room) ? screen : Room - top - 2 * Edge;
            List<List<int>> packed;
            int most = MaxColumns > 0 ? Math.Max(Columns, MaxColumns) : int.MaxValue;
            while (true)
            {
            foreach (Box b in boxes) b.Cap = Math.Max(120, room);
            packed = ColumnPacker.Pack(boxes.Select(b => b.Height + Gap).ToList(), room + Gap, most, Columns);
            if (MaxColumns > 0 || most != int.MaxValue)
            {
                // with the columns capped, a column still too tall shortens its tallest box, which then scrolls
                foreach (List<int> column in packed)
                {
                    for (int guard = 0; guard < 20; guard++)
                    {
                        double excess = column.Sum(i => boxes[i].Height) + Gap * (column.Count - 1) - room;
                        Box tallest = column.Select(i => boxes[i]).OrderByDescending(b => b.Height).First();
                        if (excess <= 0 || tallest.Height <= 120) break;
                        tallest.Cap = Math.Max(120, tallest.Height - excess);
                    }
                }
            }
            // wider than the room it has (the screen less the status panel): one column fewer, the boxes scroll instead
            if (!double.IsNaN(RoomWidth) && packed.Count > 1
                && 2 * Side + packed.Sum(c => c.Max(i => boxes[i].Width)) + ColumnGap * (packed.Count - 1) > RoomWidth)
            {
                most = packed.Count - 1;
                continue;
            }
            break;
            }
            // a column whose boxes are as short as they go and still run off the screen (Edit on a small screen) scrolls as a whole
            double limit = Math.Max(room, screen);
            for (int c = 0; c < packed.Count; c++)
            {
                if (packed[c].Count < 2 || packed[c].Sum(i => boxes[i].Height) + Gap * (packed[c].Count - 1) <= limit + 0.5) continue;
                Box one = Box.Joined(packed[c].Select(i => boxes[i]), (plain.FirstOrDefault(), c));
                one.Cap = Math.Max(120, room);
                boxes.Add(one);
                packed[c] = new List<int> { boxes.Count - 1 };
            }
            var current = new HashSet<object>(packed.SelectMany(c => c).Select(i => boxes[i].Key));   // lines rebuilt since: their old keys go (card 3447)
            foreach (object gone in _first.Keys.Where(k => !current.Contains(k)).ToList()) _first.Remove(gone);
            var widths = packed.Select(c => c.Max(i => boxes[i].Width)).ToList();
            if (widths.Count > 0) widths[0] = Math.Max(widths[0], leadWidth + 2 * PadX);
            double natural = 2 * Side + widths.Sum() + ColumnGap * Math.Max(0, widths.Count - 1);
            double widestPlain = plain.Concat(feet).Select(p => p.DesiredSize.Width).DefaultIfEmpty(0).Max();
            if (double.IsNaN(width)) width = Math.Max(natural, widestPlain);
            double spare = widths.Count == 0 ? 0 : Math.Max(0, width - natural) / widths.Count;   // a wider top line widens every column alike

            double y = Edge;
            foreach (UIElement p in plain)
            {
                _places.Add(new KeyValuePair<UIElement, Rect>(p, new Rect(0, y, width, p.DesiredSize.Height)));
                y += p.DesiredSize.Height + Gap;
            }
            double foot = y + packed.Select((c, n) => c.Sum(i => boxes[i].Height) + Gap * (c.Count - 1) + (n == 0 ? leadHeight : 0)).DefaultIfEmpty(0).Max();

            double x = Side;
            for (int c = 0; c < packed.Count; c++)
            {
                double w = widths[c] + spare, by = y;
                if (c == 0)
                {
                    foreach (UIElement l in lead)
                    {
                        _places.Add(new KeyValuePair<UIElement, Rect>(l, new Rect(x + PadX, by, Math.Max(0, w - 2 * PadX), l.DesiredSize.Height)));
                        by += l.DesiredSize.Height;
                    }
                }
                for (int k = 0; k < packed[c].Count; k++)
                {
                    Box box = boxes[packed[c][k]];
                    double start = by, ly = by + PadY;
                    bool last = k == packed[c].Count - 1;
                    double end = last && box.Lines.Count > 0 ? foot : start + box.Height;   // the last box reaches the common foot, unless it is folded or empty
                    if (box.Heading != null)
                    {
                        _places.Add(new KeyValuePair<UIElement, Rect>(box.Heading, new Rect(x + PadX, ly, Math.Max(0, w - 2 * PadX), box.Heading.DesiredSize.Height)));
                        _columnOf[box.Heading] = c;
                        ly += box.Heading.DesiredSize.Height;
                    }
                    // a box with more lines than fit shows from its first line on and scrolls by the wheel
                    box.ListTop = ly;
                    box.Avail = end - PadY - ly;
                    _first.TryGetValue(box.Key, out int first);
                    first = Math.Max(0, Math.Min(first, LastFirst(box)));
                    _first[box.Key] = first;
                    double used = 0, boxTop = start;
                    bool full = false;   // a short line after one that did not fit stays away too
                    for (int i = 0; i < box.Lines.Count; i++)
                    {
                        UIElement e = box.Lines[i];
                        _boxOf[e] = box;
                        double h = e.DesiredSize.Height, above = i > first ? box.Room(i) - h : 0;
                        full |= i >= first && used + above + h > box.Avail + 0.5;
                        if (i < first || full)
                        {
                            _places.Add(new KeyValuePair<UIElement, Rect>(e, new Rect(0, 0, 0, 0)));
                            _columnOf[e] = c;   // still in the key order; ScrollTo brings it into view
                            continue;
                        }
                        if (above > 0)
                        {
                            double boxEnd = ly + used + PadY;
                            _boxes.Add(new Rect(x, boxTop, w, boxEnd - boxTop));
                            boxTop = boxEnd + Gap;
                            used += above;
                        }
                        _places.Add(new KeyValuePair<UIElement, Rect>(e, new Rect(x + PadX, ly + used, Math.Max(0, w - 2 * PadX), h)));
                        _columnOf[e] = c;
                        used += h;
                    }
                    _boxViews.Add((new Rect(x, start, w, end - start), box));
                    _boxes.Add(new Rect(x, boxTop, w, end - boxTop));
                    by = end + Gap;
                }
                x += w + ColumnGap;
            }
            double bottom = Math.Max(y, foot);
            foreach (UIElement f in feet)
            {
                _places.Add(new KeyValuePair<UIElement, Rect>(f, new Rect(0, bottom + Gap, width, f.DesiredSize.Height)));
                bottom += Gap + f.DesiredSize.Height;
            }
            InvalidateVisual();   // the scroll bars follow a scrolled box
            return new Size(width, bottom + Edge - (packed.Count == 0 ? Gap : 0));
        }

        /// <summary>In columns, Up and Down run through the lines in order (on into the next box and column), and Left
        /// and Right jump to the nearest line of the column beside. Past the outer columns Left and Right do what they
        /// always did: the next menu on the bar.</summary>
        private void OnColumnKeys(object sender, System.Windows.Input.KeyEventArgs e)
        {
            // with Ctrl the keys are the line's own (Ctrl+Up and Down on a heading move its box)
            if (!InColumns || e.Handled || (Keyboard.Modifiers & ModifierKeys.Control) != 0) return;
            // a heading that folds its box is a stop too (3457): Enter or Space folds it
            var lines = _places.Where(p => _columnOf.ContainsKey(p.Key) && p.Key is FrameworkElement f && f.IsVisible &&
                    ((p.Key is MenuItem m && m.IsEnabled && m.Focusable) || (p.Key is Separator h && (MenuBoxes.GetFoldable(h) || MenuBoxes.GetEditing(h)) && h.Focusable)))
                .Select(p => (Item: (FrameworkElement)p.Key, Column: _columnOf[p.Key], Rect: p.Value)).ToList();
            if (lines.Count == 0) return;
            int at = lines.FindIndex(l => l.Item.IsKeyboardFocusWithin);
            FrameworkElement to = null;
            switch (e.Key)
            {
                case Key.Down:
                    if (at >= 0 && lines[at].Item is MenuItem { IsSubmenuOpen: true }) return;
                    to = lines[at < 0 ? 0 : (at + 1) % lines.Count].Item;
                    break;
                case Key.Up:
                    if (at >= 0 && lines[at].Item is MenuItem { IsSubmenuOpen: true }) return;
                    to = lines[at <= 0 ? lines.Count - 1 : at - 1].Item;
                    break;
                case Key.Left:
                case Key.Right:
                    if (at < 0) return;
                    var here = lines[at];
                    if (e.Key == Key.Right && here.Item is MenuItem { HasItems: true }) return;   // Right opens its submenu, as ever
                    int column = here.Column + (e.Key == Key.Right ? 1 : -1);
                    var beside = lines.Where(l => l.Column == column && l.Rect.Height > 0).ToList();
                    if (beside.Count == 0) return;
                    double mid = here.Rect.Top + here.Rect.Height / 2;
                    to = beside.OrderBy(l => Math.Abs(l.Rect.Top + l.Rect.Height / 2 - mid)).First().Item;
                    break;
                default:
                    return;
            }
            // a line stays lit when a heading takes the keyboard from it, unlike when another line does
            if (to is Separator && at >= 0 && lines[at].Item is MenuItem left) Selector.SetIsSelected(left, false);
            ScrollTo(to);
            to.Focus();
            e.Handled = true;
        }

        private Brush _penBrush, _thumbSource, _thumbBrush;
        private Pen _pen;

        // the scroll thumb is the theme's muted brush at half strength, rebuilt only when the theme brush changes
        private Brush ThumbBrush()
        {
            var source = TryFindResource("RodaMuted") as SolidColorBrush;
            if (source != _thumbSource || _thumbBrush == null)
            {
                _thumbSource = source;
                _thumbBrush = new SolidColorBrush(source?.Color ?? Colors.Gray) { Opacity = 0.5 };
                _thumbBrush.Freeze();
            }
            return _thumbBrush;
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (!Boxed) return;
            Brush fill = TintFill ?? Fill, line = TintLine ?? Line;
            if (line != _penBrush) { _pen = line == null ? null : new Pen(line, 1); _penBrush = line; }
            var pen = _pen;
            foreach (Rect b in _boxes)
            {
                Rect r = new Rect(b.X + 0.5, b.Y + 0.5, Math.Max(0, b.Width - 1), Math.Max(0, b.Height - 1));
                dc.PushGuidelineSet(new GuidelineSet(new[] { b.Left, b.Left + 1, b.Right - 1, b.Right }, new[] { b.Top, b.Top + 1, b.Bottom - 1, b.Bottom }));
                // 2722 (11 Dec 2026): the boxes take Roda's cut corners, like every menu and panel (the owner: "2722: cut").
                // Was a rounded rectangle of 8.
                dc.DrawGeometry(fill, pen, DecoGeometry.Chamfer(r, new CornerRadius(Corner), new Thickness(0)));
                dc.Pop();
            }
            Brush thumbBrush = ThumbBrush();
            foreach (var view in _boxViews)
            {
                Rect? track = Track(view.Area, view.Box);
                if (track != null) dc.DrawRoundedRectangle(thumbBrush, null, Thumb(track.Value, view.Box), BarWidth / 2, BarWidth / 2);
            }
        }
    }
}
