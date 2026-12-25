// Roda addition (10 Dec 2026, cards 2612B, 2616A). Licensed under the Apache License 2.0, like the rest of this tree.
// The menu bar's layout rules, free of WPF so they can be tested: where the desktop button sits and how much room an
// icon button has.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.Common
{
    /// <summary>A menu bar item that is wider for a few seconds (a balloon beside a program icon).</summary>
    public interface IPassingWidth
    {
        double PassingWidth { get; }
    }

    public static class BarLayout
    {
        /// <summary>The width of one icon button on the menu bar's left side (36 DIP since 12 Dec 2026, was 30). A minimum: flat buttons
        /// need room. The owner, 11 Dec 2026: "the first flat version had no distance between the icons. It gave me the
        /// choice of box or bad. There needs to be a minimum width". A button is never made narrower and the gap never smaller.</summary>
        public const double IconButtonWidth = 36;
        /// <summary>Space between two buttons: at least 10 DIP (the first build had 2, which the owner found too tight).</summary>
        public const double IconButtonGap = 10;

        /// <summary>2612B: where the desktop button starts so that it sits in the bar's middle and never moves: half of
        /// what is left after it. Does not go below 0.</summary>
        public static double CentreLeft(double barWidth, double buttonWidth) => Math.Max(0, (barWidth - buttonWidth) / 2);

        /// <summary>1928A: the items the menu bar's right side cannot hold, taken from the far left of its order (the tray
        /// first) until the rest fits. An item that cannot go anywhere else (the clock) stays and keeps its room.</summary>
        public static List<string> NoRoom(IReadOnlyList<(string Id, double Width, bool CanGo)> items, double room)
        {
            double used = items.Sum(i => i.Width);
            var gone = new List<string>();
            foreach (var item in items)
            {
                if (used <= room + 0.5) break;
                if (!item.CanGo || item.Width <= 0) continue;
                gone.Add(item.Id);
                used -= item.Width;
            }
            return gone;
        }

        /// <summary>3952A: which of the lines in the row show: one between two groups that show an item (1927A: an item that
        /// is alone in its group may be hidden).</summary>
        public static bool[] LinesShown(IReadOnlyList<(bool IsLine, string Group, bool Shown)> row)
        {
            var shown = new bool[row.Count];
            string lastGroup = null;
            int line = -1;
            for (int i = 0; i < row.Count; i++)
            {
                if (row[i].IsLine) { if (line < 0) line = i; continue; }
                if (!row[i].Shown || row[i].Group == null) continue;
                if (line >= 0 && lastGroup != null && lastGroup != row[i].Group) shown[line] = true;   // no line: the item changed group and the bar is not made again yet
                lastGroup = row[i].Group;
                line = -1;
            }
            return shown;
        }
    }
}
