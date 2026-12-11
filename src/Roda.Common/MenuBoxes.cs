// Roda addition (new file, 11 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// A drop-down menu in rounded boxes, as the side panel's cards. A menu item with MenuBoxes.On opens its menu this way:
// each run of lines between two separators is one box, and a separator with MenuBoxes.Title is the box's heading. A run
// with no visible line draws nothing, its heading neither. The lines stay the menu's own items, so the keys work as before.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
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

        private const double Side = 8, Edge = 5, Gap = 8, PadX = 4, PadY = 5, Corner = 6;

        private readonly List<Rect> _boxes = new List<Rect>();
        private List<KeyValuePair<UIElement, Rect>> _places = new List<KeyValuePair<UIElement, Rect>>();

        /// <summary>The boxes as last laid out (for the tests).</summary>
        public IReadOnlyList<Rect> Boxes => _boxes;

        protected override Size MeasureOverride(Size constraint)
        {
            if (!InBoxes) return base.MeasureOverride(constraint);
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
            Place(arrangeSize.Width);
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

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);
            if (!Boxed) return;
            var pen = Line == null ? null : new Pen(Line, 1);
            foreach (Rect b in _boxes)
            {
                Rect r = new Rect(b.X + 0.5, b.Y + 0.5, Math.Max(0, b.Width - 1), Math.Max(0, b.Height - 1));
                dc.PushGuidelineSet(new GuidelineSet(new[] { b.Left, b.Left + 1, b.Right - 1, b.Right }, new[] { b.Top, b.Top + 1, b.Bottom - 1, b.Bottom }));
                // 2722 (11 Dec 2026): the boxes take Roda's cut corners, like every menu and panel (Erlend: "2722: cut").
                // Was a rounded rectangle of 8.
                dc.DrawGeometry(Fill, pen, DecoGeometry.Chamfer(r, new CornerRadius(Corner), new Thickness(0)));
                dc.Pop();
            }
        }
    }
}
