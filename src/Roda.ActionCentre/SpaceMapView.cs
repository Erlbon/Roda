// Roda addition (16 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree. The space map in
// "Free up space": every folder and file of a drive as a box, as big as what it takes up, folders holding their
// contents. The layout is SpaceMap's; this draws it, shows a tip on the box under the mouse and says what
// was clicked. Never in RodaPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Common.Localization;

namespace Roda.ActionCentre
{
    public sealed class SpaceMapView : FrameworkElement
    {
        /// <summary>A drive's map, worked out away from the window's thread (see <see cref="Prepare"/>).</summary>
        public sealed class Prepared
        {
            internal MapNode Root;
        }

        private sealed class Box
        {
            public MapNode Node;
            public Box Parent;
            public Rect Area;
            public int Depth;
            public double Header;
            public double Hue;
        }

        private const double HeaderHeight = 18;
        private const int MaxDepth = 3;
        private static readonly Brush Edge = Frozen(new SolidColorBrush(Color.FromArgb(150, 0, 0, 0)));
        private static readonly Pen EdgePen = new Pen(Edge, 1);
        private static readonly Pen HoverPen = new Pen(Brushes.White, 2);

        private MapNode _root;
        private MapNode _shown;
        private readonly List<string> _shownPath = new List<string>();
        private readonly List<Box> _boxes = new List<Box>();
        private Box _hover;

        /// <summary>A box was clicked: its names from the drive's root down, and whether it is a folder.</summary>
        public event Action<IReadOnlyList<string>, bool> Picked;

        public SpaceMapView()
        {
            ClipToBounds = true;
            Focusable = false;
            AutomationProperties.SetName(this, "Space map");
            ToolTipService.SetInitialShowDelay(this, 200);
        }

        /// <summary>Reads gdu's export and lays it out; null when it cannot be read. Safe on any thread.</summary>
        public static Prepared Prepare(string gduJson, double aspect)
        {
            var item = GduExport.Read(gduJson ?? "");
            return item == null ? null : new Prepared { Root = SpaceMap.Build(item, aspect) };
        }

        /// <summary>The width over the height the map is laid out for.</summary>
        public double Aspect => ActualHeight > 0 ? Math.Max(0.5, Math.Min(4, ActualWidth / ActualHeight)) : 1.6;

        public void Load(Prepared map)
        {
            _root = map.Root;
            Show(Array.Empty<string>());
        }

        /// <summary>Shows the folder with these names from the root; as far down as the map goes, when the rest is too small to be on it.</summary>
        public void Show(IReadOnlyList<string> names)
        {
            if (_root == null) return;
            _shown = _root;
            _shownPath.Clear();
            foreach (string n in names)
            {
                var next = _shown.Children.FirstOrDefault(c => c.Kind == SpaceKind.Folder && c.Name == n);
                if (next == null) break;
                _shown = next;
                _shownPath.Add(n);
            }
            Rebuild();
        }

        protected override void OnRenderSizeChanged(SizeChangedInfo info)
        {
            base.OnRenderSizeChanged(info);
            Rebuild();
        }

        private void Rebuild()
        {
            _boxes.Clear();
            _hover = null;
            if (_shown != null && ActualWidth > 8 && ActualHeight > 8)
                Place(_shown, null, new Rect(0, 0, ActualWidth, ActualHeight), 0, 0);
            InvalidateVisual();
        }

        private void Place(MapNode node, Box parent, Rect area, int depth, double hue)
        {
            var box = new Box { Node = node, Parent = parent, Area = area, Depth = depth, Hue = hue };
            _boxes.Add(box);
            // three levels at a time; click a box to go deeper
            if (node.Children.Count == 0 || depth >= MaxDepth || area.Width < 6 || area.Height < 6) return;
            box.Header = depth > 0 && area.Height >= 44 && area.Width >= 80 ? HeaderHeight : 0;
            var inner = new Rect(area.X + 1, area.Y + box.Header + 1, area.Width - 2, area.Height - box.Header - 2);
            if (inner.Width < 4 || inner.Height < 4) return;
            foreach (var c in node.Children)
            {
                var r = new Rect(inner.X + c.Rect.X * inner.Width, inner.Y + c.Rect.Y * inner.Height, c.Rect.W * inner.Width, c.Rect.H * inner.Height);
                Place(c, box, r, depth + 1, depth == 0 ? Hash(c.Name) : hue);
            }
        }

        // a name's colour must not change when the map zooms, and string.GetHashCode differs on every run
        private static double Hash(string name)
        {
            uint h = 2166136261;
            foreach (char ch in name) h = (h ^ ch) * 16777619;
            return h % 360;
        }

        private static Brush Fill(Box b)
        {
            if (b.Node.Kind == SpaceKind.SmallFiles) return Frozen(new SolidColorBrush(Color.FromRgb(0x4A, 0x4F, 0x5A)));
            double lightness = Math.Min(0.46, 0.30 + 0.04 * b.Depth);
            double saturation = b.Node.Kind == SpaceKind.File ? 0.30 : 0.50;
            return Frozen(new SolidColorBrush(FromHsl(b.Hue, saturation, lightness)));
        }

        private static Color FromHsl(double h, double s, double l)
        {
            double c = (1 - Math.Abs(2 * l - 1)) * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = l - c / 2;
            (double r, double g, double bl) = (int)(h / 60) switch
            {
                0 => (c, x, 0.0), 1 => (x, c, 0.0), 2 => (0.0, c, x), 3 => (0.0, x, c), 4 => (x, 0.0, c), _ => (c, 0.0, x),
            };
            return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((bl + m) * 255));
        }

        private static Brush Frozen(Brush b)
        {
            b.Freeze();
            return b;
        }

        protected override void OnRender(DrawingContext dc)
        {
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, ActualWidth, ActualHeight));
            double dip = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var face = new Typeface(TextElement.GetFontFamily(this), FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);
            foreach (var b in _boxes)
            {
                if (b.Depth == 0) continue;
                dc.DrawRectangle(Fill(b), EdgePen, b.Area);
                string text = Label(b);
                if (text == null) continue;
                var ft = new FormattedText(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight, face, 11, Brushes.White, dip)
                {
                    MaxTextWidth = Math.Max(1, b.Area.Width - 6),
                    MaxTextHeight = Math.Max(1, b.Header > 0 ? b.Header : b.Area.Height - 1),
                    Trimming = TextTrimming.CharacterEllipsis,
                };
                dc.DrawText(ft, new Point(b.Area.X + 3, b.Area.Y + 1));
            }
            if (_hover != null && _hover.Depth > 0) dc.DrawRectangle(null, HoverPen, Rect.Inflate(_hover.Area, -1, -1));
        }

        private static string Label(Box b)
        {
            string size = FreeSpaceRules.Size(b.Node.Size);
            string name = b.Node.Kind == SpaceKind.SmallFiles ? AutoTranslate.Text(b.Node.Name) : b.Node.Name;
            if (b.Header > 0) return $"{name}  {size}";
            if (b.Area.Width < 64 || b.Area.Height < 18) return null;
            return b.Area.Height >= 34 ? $"{name}\n{size}" : name;
        }

        private Box HitBox(Point p)
        {
            for (int i = _boxes.Count - 1; i >= 0; i--)
                if (_boxes[i].Depth > 0 && _boxes[i].Area.Contains(p)) return _boxes[i];
            return null;
        }

        private IReadOnlyList<string> NamesOf(Box box)
        {
            var names = new List<string>();
            for (var b = box; b != null && b.Depth > 0; b = b.Parent) names.Insert(0, b.Node.Name);
            names.InsertRange(0, _shownPath);
            return names;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var hit = HitBox(e.GetPosition(this));
            if (hit == _hover) return;
            _hover = hit;
            bool usable = hit != null && hit.Node.Kind != SpaceKind.SmallFiles;
            Cursor = usable ? Cursors.Hand : Cursors.Arrow;
            ToolTip = hit == null ? null : hit.Node.Kind == SpaceKind.SmallFiles
                ? $"Many small items, {FreeSpaceRules.Size(hit.Node.Size)} together"
                : $"{string.Join("\\", NamesOf(hit))}\n{FreeSpaceRules.Size(hit.Node.Size)}";
            InvalidateVisual();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = null;
            ToolTip = null;
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            var hit = HitBox(e.GetPosition(this));
            if (hit == null || hit.Node.Kind == SpaceKind.SmallFiles) return;
            Picked?.Invoke(NamesOf(hit), hit.Node.Kind == SpaceKind.Folder);
        }
    }
}
#endif
