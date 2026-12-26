// Roda addition (new file, 25 Dec 2026, 4321A). Licensed under the Apache License 2.0.
// What the overview on Win+Tab shows, and where. All sizes in DIP.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;

namespace Roda.VirtualDesktops
{
    /// <summary>A box in the overview and the place of the picture in it.</summary>
    public readonly record struct OverviewBox(Rect Box, Rect Picture);

    public static class OverviewLayout
    {
        /// <summary>The space round a picture in its box, a window's title above its picture, a desktop's name below its own.</summary>
        public const double Inset = 8, TitleHeight = 28, NameHeight = 24;
        private const double Gap = 16, Edge = 24, WidestDesktop = 200, HighestDesktop = 120, NarrowestWindow = 150;

        /// <summary>The desktops in a row at the top, each a picture in the screen's proportions, and one box more for a new
        /// desktop. The row gets smaller when there are many.</summary>
        public static List<OverviewBox> Desktops(Size area, int desktops, double ratio)
        {
            int boxes = desktops + 1;
            double room = (area.Width - 2 * Edge - (boxes - 1) * Gap) / boxes - 2 * Inset;
            double width = Math.Floor(Math.Min(room, Math.Min(WidestDesktop, HighestDesktop * ratio)));
            var picture = new Size(width, Math.Floor(width / ratio));
            var box = new Size(width + 2 * Inset, picture.Height + 2 * Inset + NameHeight);
            double left = Math.Floor((area.Width - boxes * box.Width - (boxes - 1) * Gap) / 2);
            return Enumerable.Range(0, boxes).Select(i =>
            {
                var at = new Point(left + i * (box.Width + Gap), Edge);
                return new OverviewBox(new Rect(at, box), new Rect(new Point(at.X + Inset, at.Y + Inset), picture));
            }).ToList();
        }

        /// <summary>The place for the windows: what is left under the row of desktops.</summary>
        public static Rect Below(Size area, IReadOnlyList<OverviewBox> desktops)
        {
            double top = desktops.Count == 0 ? Edge : desktops[0].Box.Bottom + Edge;
            return new Rect(Edge, top, area.Width - 2 * Edge, area.Height - top - Edge);
        }

        /// <summary>The windows in rows from the left, in the order given, each in its proportions. All pictures get the same
        /// greatest height, the largest with which every row fits; a window is never shown larger than it is.</summary>
        public static List<OverviewBox> Windows(Rect area, IReadOnlyList<Size> windows)
        {
            var boxes = new List<OverviewBox>();
            if (windows.Count == 0) return boxes;
            double height = Math.Floor(Math.Min(area.Height, windows.Max(w => w.Height)));
            List<List<Size>> rows = Rows(area, windows, height);
            while (height > 1 && Height(rows) > area.Height) rows = Rows(area, windows, --height);

            double top = area.Top + Math.Floor((area.Height - Height(rows)) / 2);
            foreach (List<Size> row in rows)
            {
                double tallest = row.Max(p => BoxOf(p).Height);
                double left = area.Left + Math.Floor((area.Width - Width(row)) / 2);
                foreach (Size picture in row)
                {
                    Size box = BoxOf(picture);
                    var at = new Point(left, top + Math.Floor((tallest - box.Height) / 2));
                    boxes.Add(new OverviewBox(new Rect(at, box),
                        new Rect(new Point(at.X + Math.Floor((box.Width - picture.Width) / 2), at.Y + Inset + TitleHeight), picture)));
                    left += box.Width + Gap;
                }
                top += tallest + Gap;
            }
            return boxes;
        }

        private static List<List<Size>> Rows(Rect area, IReadOnlyList<Size> windows, double height)
        {
            var rows = new List<List<Size>> { new List<Size>() };
            foreach (Size window in windows)
            {
                Size picture = DesktopPreviewLayout.Fit(window, new Size(area.Width - 2 * Inset, height));
                if (rows[^1].Count > 0 && Width(rows[^1]) + Gap + BoxOf(picture).Width > area.Width) rows.Add(new List<Size>());
                rows[^1].Add(picture);
            }
            return rows;
        }

        private static Size BoxOf(Size picture) => new Size(Math.Max(NarrowestWindow, picture.Width + 2 * Inset), picture.Height + 2 * Inset + TitleHeight);
        private static double Width(List<Size> row) => row.Sum(p => BoxOf(p).Width) + (row.Count - 1) * Gap;
        private static double Height(List<List<Size>> rows) => rows.Sum(r => r.Max(p => BoxOf(p).Height)) + (rows.Count - 1) * Gap;

        /// <summary>The windows of the desktop you are on. <paramref name="elsewhere"/>: on a screen with desktops of its own, or
        /// in a room. A window Windows names no desktop for is shown, as on the window bar.</summary>
        public static List<IntPtr> OnDesktop(IEnumerable<IntPtr> windows, Guid? current, Func<IntPtr, Guid?> desktopOf,
            Func<IntPtr, bool> onEveryDesktop, Func<IntPtr, bool> elsewhere) =>
            windows.Where(h => !elsewhere(h) && (current == null || desktopOf(h) is not Guid d || d == current || onEveryDesktop(h))).ToList();
    }
}
