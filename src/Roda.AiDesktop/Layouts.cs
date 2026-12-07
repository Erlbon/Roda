// Roda addition (new file, 7 Dec 2026, 1976D, 1987A, 2146B, 2147C). Licensed under the Apache License 2.0.
// The AI desktop's three layouts as rectangles. Plain C#: the caller gives the free area of the AI screen (between
// the bars) in physical pixels and the number of AI windows; nothing here touches a window.
// This is the AI desktop's own base, built apart from the media desktop's (src/Roda.FeatureDesktops on its branch)
// so the two can be compared later (Erlend, 7 Dec 2026).

using System;
using System.Collections.Generic;
using System.Drawing;

namespace Roda.AiDesktop
{
    /// <summary>1976D: the one in front fills the screen; a grid of equal tiles; one large with the others in a strip.</summary>
    public enum AiLayout { Front, Grid, LargeStrip }

    /// <summary>2147C: where the strip goes. Auto: down the right side on a screen wider than 16:9, else along the bottom.</summary>
    public enum StripSide { Auto, Side, Bottom }

    public sealed class LayoutResult
    {
        /// <summary>Front: every window's place. LargeStrip: the large window's place, where the windows behind it wait too.</summary>
        public Rectangle Large { get; set; }

        /// <summary>Grid: one tile per window, in order.</summary>
        public List<Rectangle> Tiles { get; } = new List<Rectangle>();

        /// <summary>LargeStrip: the whole strip (where the strip window with the live pictures sits), or empty.</summary>
        public Rectangle Strip { get; set; }

        /// <summary>LargeStrip: one slot per window after the large one, inside Strip, in screen coordinates.</summary>
        public List<Rectangle> Slots { get; } = new List<Rectangle>();

        /// <summary>The side the strip took (Side or Bottom); Auto when there is no strip.</summary>
        public StripSide SideUsed { get; set; } = StripSide.Auto;
    }

    public static class Layouts
    {
        /// <summary>Pixels between windows and between the large window and the strip.</summary>
        public const int Gap = 6;

        /// <summary>The strip takes this part of the width (side) or the height (bottom).</summary>
        public const double StripPart = 0.2;

        /// <summary>16:9 and narrower get the strip at the bottom (2147C).</summary>
        public static StripSide Resolve(StripSide side, Size screen)
        {
            if (side != StripSide.Auto) return side;
            if (screen.Width <= 0 || screen.Height <= 0) return StripSide.Bottom;
            return (double)screen.Width / screen.Height > 16.0 / 9.0 + 0.01 ? StripSide.Side : StripSide.Bottom;
        }

        public static LayoutResult Compute(Rectangle area, int count, AiLayout layout, StripSide side, Size screen)
        {
            var r = new LayoutResult { Large = area };
            if (count <= 0 || area.Width <= 0 || area.Height <= 0) return r;
            switch (layout)
            {
                case AiLayout.Grid:
                    Grid(area, count, r);
                    break;
                case AiLayout.LargeStrip:
                    if (count > 1) Strip(area, count - 1, Resolve(side, screen), r);
                    break;
            }
            return r;
        }

        private static void Grid(Rectangle area, int count, LayoutResult r)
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
                // the last row, when short, shares the whole width, so no corner is left empty (Erlend, 7 Dec 2026:
                // with four windows the 3 + 1 rows showed the desktop, and any window behind, in two corners)
                int inRow = row == rowsN - 1 ? count - row * c : c;
                int w = inRow == c ? tileW : (area.Width - Gap * (inRow - 1)) / inRow;
                r.Tiles.Add(new Rectangle(area.Left + col * (w + Gap), area.Top + row * (tileH + Gap), w, tileH));
            }
        }

        private static void Strip(Rectangle area, int small, StripSide side, LayoutResult r)
        {
            r.SideUsed = side;
            if (side == StripSide.Side)
            {
                int stripW = (int)Math.Round(area.Width * StripPart);
                r.Large = new Rectangle(area.Left, area.Top, area.Width - stripW - Gap, area.Height);
                r.Strip = new Rectangle(area.Right - stripW, area.Top, stripW, area.Height);
                int slotH = (r.Strip.Height - Gap * (small - 1)) / small;
                // a slot no taller than the large window's shape needs: the pictures keep its proportions
                int natural = (int)Math.Round(stripW * (double)r.Large.Height / Math.Max(1, r.Large.Width));
                slotH = Math.Max(1, Math.Min(slotH, Math.Max(natural, 1)));
                for (int i = 0; i < small; i++)
                    r.Slots.Add(new Rectangle(r.Strip.Left, r.Strip.Top + i * (slotH + Gap), stripW, slotH));
            }
            else
            {
                int stripH = (int)Math.Round(area.Height * StripPart);
                r.Large = new Rectangle(area.Left, area.Top, area.Width, area.Height - stripH - Gap);
                r.Strip = new Rectangle(area.Left, area.Bottom - stripH, area.Width, stripH);
                int slotW = (r.Strip.Width - Gap * (small - 1)) / small;
                int natural = (int)Math.Round(stripH * (double)r.Large.Width / Math.Max(1, r.Large.Height));
                slotW = Math.Max(1, Math.Min(slotW, Math.Max(natural, 1)));
                for (int i = 0; i < small; i++)
                    r.Slots.Add(new Rectangle(r.Strip.Left + i * (slotW + Gap), r.Strip.Top, slotW, stripH));
            }
        }

        /// <summary>Where to put a window whose top cut pixels are clipped away (Windows Terminal's tab row), so that
        /// what is left fills the place: the window reaches cut pixels higher, its clipped band out of sight.</summary>
        public static Rectangle WithCutAbove(Rectangle place, int cut) =>
            cut <= 0 ? place : new Rectangle(place.Left, place.Top - cut, place.Width, place.Height + cut);

        /// <summary>A picture of a window of this size, as large as fits in the slot, centred, proportions kept.</summary>
        public static Rectangle Fit(Size source, Rectangle slot)
        {
            if (source.Width <= 0 || source.Height <= 0) return slot;
            double k = Math.Min(slot.Width / (double)source.Width, slot.Height / (double)source.Height);
            int w = Math.Max(1, (int)Math.Round(source.Width * k)), h = Math.Max(1, (int)Math.Round(source.Height * k));
            return new Rectangle(slot.Left + (slot.Width - w) / 2, slot.Top + (slot.Height - h) / 2, w, h);
        }

        public static string Name(AiLayout l) => l switch
        {
            AiLayout.Front => "The one in front fills it",
            AiLayout.Grid => "A grid",
            _ => "One large, the others in a strip",
        };

        public static AiLayout Parse(string s) =>
            Enum.TryParse(s, true, out AiLayout l) ? l : AiLayout.LargeStrip;   // 1987A: one large with a strip for AI

        public static StripSide ParseSide(string s) =>
            Enum.TryParse(s, true, out StripSide side) ? side : StripSide.Auto;
    }
}
