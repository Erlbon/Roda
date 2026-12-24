// Roda addition (24 Dec 2026, 4270A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.Common.Emoji
{
    /// <summary>Emoji in rows, drawn as the font's line pictures in the theme's text colour (4270A). One element draws every cell,
    /// so a few hundred emoji cost one glyph run each and no controls. The cell the pointer or the arrow keys are on is lit with
    /// the theme's accent; a click, or <see cref="PickSelected"/>, picks it. It never takes the keyboard: the panel keeps the
    /// search box focused and sends the arrow keys here.</summary>
    public sealed class EmojiGrid : FrameworkElement
    {
        private readonly EmojiGlyphs _glyphs;
        private List<(EmojiEntry Entry, ushort Glyph)> _items = new();

        public EmojiGrid(EmojiGlyphs glyphs) => _glyphs = glyphs;

        public int Columns { get; init; } = 8;
        public double CellWidth { get; init; } = 43;
        public double CellHeight { get; init; } = 38;
        public double GlyphSize { get; init; } = 28;
        /// <summary>True for the tab strip: a cell is lit only while the pointer is on it. False: the lit cell is also the one the
        /// keys are on, and stays when the pointer leaves.</summary>
        public bool PointerOnly { get; init; }
        /// <summary>The cell to mark as the one that is open (the tab strip's tab), or -1.</summary>
        public int Marked { get => _marked; set { _marked = value; InvalidateVisual(); } }
        public int Selected { get; private set; } = -1;
        public int Count => _items.Count;
        public EmojiEntry SelectedEntry => Selected >= 0 ? _items[Selected].Entry : null;

        /// <summary>The lit cell changed: by the pointer or the keys.</summary>
        public event Action SelectionChanged;
        public event Action<EmojiEntry> Picked;

        private int _marked = -1;

        public void SetItems(IEnumerable<EmojiEntry> entries)
        {
            _items = entries.Select(e => (Entry: e, Glyph: _glyphs.TryGlyph(e.Text, out ushort g) ? g : (ushort)0)).ToList();
            Select(_items.Count > 0 && !PointerOnly ? 0 : -1);
            InvalidateMeasure();
            InvalidateVisual();
        }

        /// <summary>Moves the lit cell by columns and rows; it stops at the first and the last.</summary>
        public void Move(int columns, int rows)
        {
            if (_items.Count == 0) return;
            Select(Math.Clamp(Selected + columns + rows * Columns, 0, _items.Count - 1));
            BringIntoView(CellRect(Selected));
        }

        public void PickSelected()
        {
            if (Selected >= 0) Picked?.Invoke(_items[Selected].Entry);
        }

        private void Select(int index)
        {
            if (index == Selected) return;
            Selected = index;
            InvalidateVisual();
            SelectionChanged?.Invoke();
        }

        private Rect CellRect(int index) => new Rect(index % Columns * CellWidth, index / Columns * CellHeight, CellWidth, CellHeight);

        protected override Size MeasureOverride(Size available) =>
            new Size(Columns * CellWidth, Math.Ceiling(_items.Count / (double)Columns) * CellHeight);

        protected override void OnRender(DrawingContext dc)
        {
            double ppd = VisualTreeHelper.GetDpi(this).PixelsPerDip;
            var text = TryFindResource("RodaBarText") as Brush ?? Brushes.Black;
            Color accent = (TryFindResource("RodaBarAmber") as SolidColorBrush)?.Color ?? Colors.SteelBlue;
            var fill = new SolidColorBrush(accent) { Opacity = 0.18 };
            var line = new Pen(new SolidColorBrush(accent) { Opacity = 0.6 }, 1);
            fill.Freeze();
            line.Freeze();

            dc.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));   // so the whole area gets the pointer
            for (int i = 0; i < _items.Count; i++)
            {
                Rect cell = CellRect(i);
                if (i == Selected)
                    dc.DrawRectangle(fill, line, new Rect(cell.X + 0.5, cell.Y + 0.5, cell.Width - 1, cell.Height - 1));
                if (i == Marked)
                    dc.DrawRectangle(new SolidColorBrush(accent), null, new Rect(cell.X + 4, cell.Bottom - 2, cell.Width - 8, 2));
                if (_items[i].Glyph != 0)
                    _glyphs.Draw(dc, _items[i].Glyph, new Point(cell.X + cell.Width / 2, cell.Y + cell.Height / 2), GlyphSize, text, ppd);
            }
        }

        private int CellAt(Point p)
        {
            if (p.X < 0 || p.Y < 0 || p.X >= Columns * CellWidth) return -1;
            int index = (int)(p.Y / CellHeight) * Columns + (int)(p.X / CellWidth);
            return index < _items.Count ? index : -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            int cell = CellAt(e.GetPosition(this));
            if (cell >= 0) Select(cell);
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            if (PointerOnly) Select(-1);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            int cell = CellAt(e.GetPosition(this));
            if (cell >= 0) { Select(cell); PickSelected(); }
        }
    }
}
