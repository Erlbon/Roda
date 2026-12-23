// Roda addition (new file, 8 Dec 2026, 2375B). Licensed under the Apache License 2.0.
// The Programs menu's categories are stacked in a few columns under their amber headings, the columns filled evenly,
// within the 768-pixel rule (the menu fits the screen's height without scrolling). This picks the fewest columns that
// fit and splits the categories, in their order, so the tallest column is as short as it can be.
// Moved here from Roda.AppGrabber (13 Dec 2026, 3000): the menus in boxes (MenuBoxes) fill their columns the same way.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    public static class ColumnPacker
    {
        /// <summary>
        /// Splits blocks of the given heights, in order, into columns. Uses the fewest columns whose tallest column is
        /// no taller than <paramref name="maxHeight"/> (at most <paramref name="maxColumns"/>; when even that does not
        /// fit, that many), and among the splits into that many columns the one with the shortest tallest column.
        /// Never fewer than <paramref name="minColumns"/> while there are that many blocks.
        /// Returns, for each column, the indexes of its blocks.
        /// </summary>
        public static List<List<int>> Pack(IReadOnlyList<double> heights, double maxHeight, int maxColumns, int minColumns = 1)
        {
            var result = new List<List<int>>();
            int n = heights?.Count ?? 0;
            if (n == 0) return result;
            maxColumns = Math.Max(1, Math.Min(maxColumns, n));

            int columns = maxColumns;
            for (int k = Math.Min(Math.Max(1, minColumns), maxColumns); k <= maxColumns; k++)
            {
                if (Split(heights, k).Max(c => c.Sum(i => heights[i])) <= maxHeight) { columns = k; break; }
            }
            return Split(heights, columns);
        }

        /// <summary>4220: the height at which the Programs menu starts a new column: half the room there is, or the tallest
        /// block when that needs more. Pack still goes taller when the width runs out.</summary>
        public static double WideRoom(IReadOnlyList<double> heights, double room) => Math.Min(room, Math.Max(room / 2, heights.Max()));

        /// <summary>The split of the blocks, in order, into k columns with the shortest tallest column (k at most the
        /// number of blocks; no column is left empty).</summary>
        public static List<List<int>> Split(IReadOnlyList<double> heights, int k)
        {
            int n = heights.Count;
            k = Math.Max(1, Math.Min(k, n));
            var prefix = new double[n + 1];
            for (int i = 0; i < n; i++) prefix[i + 1] = prefix[i] + heights[i];

            // best[j, i]: the shortest tallest column when the first i blocks go into j columns
            var best = new double[k + 1, n + 1];
            var cut = new int[k + 1, n + 1];
            for (int i = 0; i <= n; i++) { best[1, i] = prefix[i]; cut[1, i] = 0; }
            for (int j = 2; j <= k; j++)
            {
                for (int i = 0; i <= n; i++)
                {
                    best[j, i] = double.MaxValue;
                    for (int c = j - 1; c <= i; c++)
                    {
                        double tallest = Math.Max(best[j - 1, c], prefix[i] - prefix[c]);
                        if (tallest < best[j, i]) { best[j, i] = tallest; cut[j, i] = c; }
                    }
                }
            }

            var columns = new List<List<int>>();
            int end = n;
            for (int j = k; j >= 1; j--)
            {
                int start = j == 1 ? 0 : cut[j, end];
                columns.Insert(0, Enumerable.Range(start, end - start).ToList());
                end = start;
            }
            return columns.Where(c => c.Count > 0).ToList();
        }
    }
}
