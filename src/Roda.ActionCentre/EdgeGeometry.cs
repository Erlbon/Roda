using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;

namespace Roda.ActionCentre
{
    /// <summary>The side of the screen an edge panel lives on: the action centre on the right (1760A), the app bar on
    /// the left (1798A).</summary>
    public enum PanelSide { Left, Right }

    /// <summary>
    /// Where the edge panels and their strips go, shared by the action centre and the app bar. Pure logic on
    /// rectangles in device pixels.
    /// </summary>
    public static class EdgeGeometry
    {
        /// <summary>The screens that get a reserved strip on this side. The status panel (freeEdgeOnly): only a screen
        /// whose edge on that side is free (1797A). The program panel: every screen (1798A, 1799A): a free edge gets the
        /// strip like the status panel, and where the edge meets another screen the strip is what stops the pointer from
        /// passing straight over.</summary>
        public static List<Rectangle> ScreensWithStrip(PanelSide side, IReadOnlyList<Rectangle> screens, bool freeEdgeOnly)
        {
            if (!freeEdgeOnly) return screens.ToList();
            return screens.Where(s => side == PanelSide.Right ? ScreenEdges.RightEdgeIsFree(s, screens) : ScreenEdges.LeftEdgeIsFree(s, screens)).ToList();
        }

        /// <summary>The open panel's rectangle: against the strip's outer edge (the screen edge), between the menu bar
        /// and RodaBar (the work area's top and bottom).</summary>
        public static Rectangle PanelTarget(PanelSide side, Rectangle strip, Rectangle workArea, int widthPx)
        {
            int x = side == PanelSide.Right ? strip.Right - widthPx : strip.Left;
            return new Rectangle(x, workArea.Top, widthPx, workArea.Height);
        }

        /// <summary>The panel's left edge while it slides: shown 0 = just beyond the screen edge, 1 = fully in.</summary>
        public static int SlideX(PanelSide side, Rectangle target, double shown)
        {
            shown = Math.Max(0, Math.Min(1, shown));
            int visible = (int)Math.Round(target.Width * shown);
            return side == PanelSide.Right ? target.Right - visible : target.Left - target.Width + visible;
        }

        /// <summary>The part of a window that lies on one screen, as an (offset, width) pair in the window's own pixels.
        /// The panel's window is as wide as the open panel, so closed, most of it lies past the screen's edge: on the next
        /// screen when there is one (the owner's VM test, 16 Dec 2026).</summary>
        public static (int Offset, int Width) VisibleSpan(int left, int width, int screenLeft, int screenRight)
        {
            int from = Math.Max(0, screenLeft - left);
            int to = Math.Min(width, screenRight - left);
            return (from, Math.Max(0, to - from));
        }

        /// <summary>The pointer is in a strip, between the menu bar and RodaBar (above and below, the strip lets
        /// clicks through to those bars and does not open the panel).</summary>
        public static bool InStrip(Rectangle strip, Rectangle workArea, Point p) =>
            p.X >= strip.Left && p.X < strip.Right && p.Y >= strip.Top && p.Y < strip.Bottom
            && p.Y >= workArea.Top && p.Y < workArea.Bottom;

        /// <summary>Without strips (the preview rig): the outermost pixels of the primary screen open the panel.</summary>
        public static bool AtScreenEdge(PanelSide side, Rectangle screen, Rectangle workArea, Point p, int px = 2)
        {
            bool x = side == PanelSide.Right ? p.X >= screen.Right - px : p.X < screen.Left + px;
            return x && p.Y >= workArea.Top && p.Y < workArea.Bottom;
        }
    }
}
