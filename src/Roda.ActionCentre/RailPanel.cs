// Roda addition (14 Dec 2026, 3060, 3061, 3062, 3064A, 3066). Licensed under the Apache License 2.0, like the rest of
// this tree.
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;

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
        /// whether the chevrons show, and the height it takes. With no room for one row and the chevrons, the rows that
        /// fit show without them: the wheel scrolls, and the first cell opens the list of every icon.</summary>
        public static (int shown, bool chevrons, double height) Space(double room, int rows, double rowHeight, double chevronHeight)
        {
            if (rows <= 0 || room <= 0) return (0, false, 0);
            if (rows * rowHeight <= room) return (rows, false, rows * rowHeight);
            int shown = (int)Math.Floor((room - 2 * chevronHeight) / rowHeight);
            if (shown > 0) return (shown, true, shown * rowHeight + 2 * chevronHeight);
            shown = (int)Math.Floor(room / rowHeight);
            return (shown, false, shown * rowHeight);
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

        /// <summary>The first of the items that sit against the bottom edge (the bell, You, power); null: none does.</summary>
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
            return final;
        }
    }
}
