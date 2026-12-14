// Roda addition (14 Dec 2026, 3050, 3051, 3052, 3054A, 3056). Licensed under the Apache License 2.0, like the rest of
// this tree.
using System;
using System.Windows;
using System.Windows.Controls;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The rail's sums, free of WPF so they can be tested. Every item but the program icons' space keeps its own height
    /// (3050: the foot always gets its room); the space gets what is left, in whole rows of two icons (3052), with a
    /// chevron above and below only when the icons do not all fit (3054A); what the rail has over is shared evenly
    /// between its items (3056), so the first item stays at the top and power in the corner.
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

        /// <summary>The offset that brings an icon's row into view (a balloon, 3055A); kept when the row shows already.</summary>
        public static int OffsetShowing(int row, int offset, int rows, int shown)
        {
            if (shown <= 0) return offset;
            if (row < offset) return Scroll(0, row, rows, shown);
            if (row >= offset + shown) return Scroll(0, row - shown + 1, rows, shown);
            return offset;
        }

        /// <summary>The room between two items when the rail has <paramref name="spare"/> DIP over (3056): shared evenly
        /// between the gaps of <paramref name="items"/> items, none when there is nothing over.</summary>
        public static double Gap(double spare, int items) => items > 1 && spare > 0 ? spare / (items - 1) : 0;
    }

    /// <summary>
    /// The rail, top to bottom (3050, 3056): every child keeps its own height, the <see cref="Space"/> (the program icons)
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
            double used = 0;
            int items = 0;
            foreach (UIElement child in InternalChildren)
            {
                if (child.Visibility == Visibility.Collapsed || child.DesiredSize.Height <= 0) continue;
                used += child.DesiredSize.Height;
                items++;
            }
            double gap = RailLayout.Gap(final.Height - used, items), y = 0;
            foreach (UIElement child in InternalChildren)
            {
                double h = child.Visibility == Visibility.Collapsed ? 0 : child.DesiredSize.Height;
                child.Arrange(new Rect(0, y, final.Width, h));
                if (h > 0) y += h + gap;
            }
            return final;
        }
    }
}
