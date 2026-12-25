// Roda addition (new file, 7 Dec 2026, 1976D, 1987A, 2153B, 1938D; folded with the AI desktop's layouts 7 Dec 2026,
// 2295A, 2297A, 2301A, 2147C). Licensed under the Apache License 2.0.
// Where each program's window goes on a feature desktop, in screen pixels. Pure, so it is tested without a screen.
// The three layouts every kind has (1987A, the AI desktop's): the one in front fills the area; a grid whose tiles come
// nearest 16:10, a short last row sharing the whole width; one large window with the others waiting behind it and
// shown as live pictures in a strip (2297A). 6 px between places for every kind (2301A). Each kind keeps its own strip
// side and size (AI by the screen's shape and a fifth, 2147C; the others down the right side and a sixth, 2153B).

using System;
using System.Collections.Generic;

namespace Roda.FeatureDesktops
{
    /// <summary>A rectangle in screen pixels.</summary>
    public readonly struct Box : IEquatable<Box>
    {
        public Box(int left, int top, int width, int height)
        {
            Left = left; Top = top; Width = Math.Max(0, width); Height = Math.Max(0, height);
        }

        public int Left { get; }
        public int Top { get; }
        public int Width { get; }
        public int Height { get; }
        public int Right => Left + Width;
        public int Bottom => Top + Height;
        public bool IsEmpty => Width == 0 || Height == 0;

        public bool Equals(Box o) => Left == o.Left && Top == o.Top && Width == o.Width && Height == o.Height;
        public override bool Equals(object obj) => obj is Box b && Equals(b);
        public override int GetHashCode() => HashCode.Combine(Left, Top, Width, Height);
        public override string ToString() => $"{Left},{Top} {Width}x{Height}";
        public static bool operator ==(Box a, Box b) => a.Equals(b);
        public static bool operator !=(Box a, Box b) => !a.Equals(b);
    }

    /// <summary>Where the strip goes (2147C). Auto: down the right side on a screen wider than 16:9, else along the bottom.</summary>
    public enum StripSide { Auto, Side, Bottom }

    /// <summary>The places of one layout.</summary>
    public sealed class LayoutPlan
    {
        /// <summary>Front: every window's place. LargeWithStrip: the large window's place, where the others wait too.</summary>
        public Box Large { get; set; }

        /// <summary>Grid and by hand: one place per window, in order.</summary>
        public List<Box> Tiles { get; } = new List<Box>();

        /// <summary>LargeWithStrip: the whole strip (where the live pictures are drawn), or empty.</summary>
        public Box Strip { get; set; }

        /// <summary>LargeWithStrip: one slot per window after the large one, inside Strip.</summary>
        public List<Box> Slots { get; } = new List<Box>();

        /// <summary>The side the strip took (Side or Bottom); Auto when there is no strip.</summary>
        public StripSide SideUsed { get; set; } = StripSide.Auto;
    }

    public static class Layouts
    {
        /// <summary>Pixels between windows, and between the large window and the strip (2301A).</summary>
        public const int Gap = 6;

        /// <summary>The space the programs get: the screen less Roda's bars at the top (the menu bar and the feature
        /// desktop's own bar, 2152B), or the whole screen with "Hide Roda's bars here" (1938D).</summary>
        public static Box ProgramArea(Box screen, int barsHeight, bool hideBars)
        {
            if (hideBars || barsHeight <= 0) return screen;
            int h = Math.Min(barsHeight, screen.Height);
            return new Box(screen.Left, screen.Top + h, screen.Width, screen.Height - h);
        }

        /// <summary>True where every window has a place of its own, and none waits behind a large one.</summary>
        public static bool Spread(FeatureLayout layout) => layout == FeatureLayout.Grid || layout == FeatureLayout.ByHand;

        /// <summary>16:9 and narrower get the strip at the bottom (2147C).</summary>
        public static StripSide Resolve(StripSide side, int screenWidth, int screenHeight)
        {
            if (side != StripSide.Auto) return side;
            if (screenWidth <= 0 || screenHeight <= 0) return StripSide.Bottom;
            return (double)screenWidth / screenHeight > 16.0 / 9.0 + 0.01 ? StripSide.Side : StripSide.Bottom;
        }

        /// <param name="fraction">The strip takes 1/fraction of the width (side) or the height (bottom).</param>
        public static LayoutPlan Compute(FeatureLayout layout, Box area, int count, StripSide side = StripSide.Side, int fraction = 6,
            int screenWidth = 0, int screenHeight = 0)
        {
            var r = new LayoutPlan { Large = area };
            if (count <= 0 || area.Width <= 0 || area.Height <= 0) return r;
            switch (layout)
            {
                case FeatureLayout.Grid:
                    Grid(area, count, r);
                    break;
                case FeatureLayout.LargeWithStrip:
                    if (count > 1) Strip(area, count - 1, Resolve(side, screenWidth <= 0 ? area.Width : screenWidth, screenHeight <= 0 ? area.Height : screenHeight), Math.Max(2, fraction), r);
                    break;
            }
            return r;
        }

        /// <summary>One box per window, in the order given (the first is the large one). Front and LargeWithStrip: every
        /// window gets the large place, the ones behind wait there (2297A); Grid: the tiles.</summary>
        public static IReadOnlyList<Box> Arrange(FeatureLayout layout, Box area, int count, StripSide side = StripSide.Side, int fraction = 6)
        {
            LayoutPlan p = Compute(layout, area, count, side, fraction);
            var boxes = new List<Box>();
            for (int i = 0; i < count; i++) boxes.Add(layout == FeatureLayout.Grid ? p.Tiles[i] : p.Large);
            return boxes;
        }

        private static void Grid(Box area, int count, LayoutPlan r)
        {
            // as square as the tiles can be: try every column count, keep the one whose tiles are closest to 16:10
            int bestCols = 1;
            double bestScore = double.MaxValue;
            for (int cols = 1; cols <= count; cols++)
            {
                int rows = (count + cols - 1) / cols;
                double w = (area.Width - Gap * (cols - 1)) / (double)cols;
                double h = (area.Height - Gap * (rows - 1)) / (double)rows;
                if (w <= 0 || h <= 0) continue;
                double score = Math.Abs(Math.Log(w / h / 1.6)) + (cols * rows - count) * 0.15;   // empty cells cost a little
                if (score < bestScore) { bestScore = score; bestCols = cols; }
            }
            int c = bestCols, rowsN = (count + c - 1) / c;
            int tileW = (area.Width - Gap * (c - 1)) / c;
            int tileH = (area.Height - Gap * (rowsN - 1)) / rowsN;
            for (int i = 0; i < count; i++)
            {
                int row = i / c, col = i % c;
                // the last row, when short, shares the whole width, so no corner is left empty (the owner, 7 Dec 2026)
                int inRow = row == rowsN - 1 ? count - row * c : c;
                int w = inRow == c ? tileW : (area.Width - Gap * (inRow - 1)) / inRow;
                r.Tiles.Add(new Box(area.Left + col * (w + Gap), area.Top + row * (tileH + Gap), w, tileH));
            }
        }

        private static void Strip(Box area, int small, StripSide side, int fraction, LayoutPlan r)
        {
            r.SideUsed = side;
            if (side == StripSide.Side)
            {
                int stripW = (int)Math.Round(area.Width / (double)fraction);
                r.Large = new Box(area.Left, area.Top, area.Width - stripW - Gap, area.Height);
                r.Strip = new Box(area.Right - stripW, area.Top, stripW, area.Height);
                int slotH = (r.Strip.Height - Gap * (small - 1)) / small;
                // a slot no taller than the large window's shape needs: the pictures keep its proportions
                int natural = (int)Math.Round(stripW * (double)r.Large.Height / Math.Max(1, r.Large.Width));
                slotH = Math.Max(1, Math.Min(slotH, Math.Max(natural, 1)));
                for (int i = 0; i < small; i++)
                    r.Slots.Add(new Box(r.Strip.Left, r.Strip.Top + i * (slotH + Gap), stripW, slotH));
            }
            else
            {
                int stripH = (int)Math.Round(area.Height / (double)fraction);
                r.Large = new Box(area.Left, area.Top, area.Width, area.Height - stripH - Gap);
                r.Strip = new Box(area.Left, area.Bottom - stripH, area.Width, stripH);
                int slotW = (r.Strip.Width - Gap * (small - 1)) / small;
                int natural = (int)Math.Round(stripH * (double)r.Large.Width / Math.Max(1, r.Large.Height));
                slotW = Math.Max(1, Math.Min(slotW, Math.Max(natural, 1)));
                for (int i = 0; i < small; i++)
                    r.Slots.Add(new Box(r.Strip.Left + i * (slotW + Gap), r.Strip.Top, slotW, stripH));
            }
        }

        /// <summary>Where to put a window whose top cut pixels are clipped away (Windows Terminal's tab row), so that
        /// what is left fills the place: the window reaches cut pixels higher, its clipped band out of sight.</summary>
        public static Box WithCutAbove(Box place, int cut) =>
            cut <= 0 ? place : new Box(place.Left, place.Top - cut, place.Width, place.Height + cut);

        /// <summary>A picture of a window of this size, as large as fits in the slot, centred, proportions kept.</summary>
        public static Box FitPicture(int sourceWidth, int sourceHeight, Box slot)
        {
            if (sourceWidth <= 0 || sourceHeight <= 0) return slot;
            double k = Math.Min(slot.Width / (double)sourceWidth, slot.Height / (double)sourceHeight);
            int w = Math.Max(1, (int)Math.Round(sourceWidth * k)), h = Math.Max(1, (int)Math.Round(sourceHeight * k));
            return new Box(slot.Left + (slot.Width - w) / 2, slot.Top + (slot.Height - h) / 2, w, h);
        }

        /// <summary>The size of a picture of the given shape fitted inside a box (for the video size the decision
        /// page showed: a 16:9 video in the large window).</summary>
        public static (int Width, int Height) Fit(Box box, int aspectW, int aspectH)
        {
            if (box.Width * aspectH <= box.Height * aspectW) return (box.Width, box.Width * aspectH / aspectW);
            return (box.Height * aspectW / aspectH, box.Height);
        }

        public static string Name(FeatureLayout l) => l switch
        {
            FeatureLayout.Front => "The one in front fills it",
            FeatureLayout.Grid => "A grid",
            FeatureLayout.ByHand => "By hand",
            _ => "One large, the others in a strip",
        };
    }
}
