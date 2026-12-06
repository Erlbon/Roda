using System.Collections.Generic;
using System.Drawing;

namespace Roda.ActionCentre
{
    /// <summary>
    /// Which screen edges are free: no other screen lies beyond them anywhere along their length, so the pointer stops
    /// there instead of passing over (1797A: an action centre on every screen with a free right edge; 1799A uses the
    /// left edge for the app bar). Pure logic on screen rectangles in device pixels.
    /// </summary>
    public static class ScreenEdges
    {
        public static bool RightEdgeIsFree(Rectangle screen, IEnumerable<Rectangle> allScreens)
        {
            foreach (Rectangle other in allScreens)
            {
                if (other == screen) continue;
                bool across = other.Left <= screen.Right && other.Right > screen.Right;
                if (across && OverlapsVertically(screen, other)) return false;
            }
            return true;
        }

        public static bool LeftEdgeIsFree(Rectangle screen, IEnumerable<Rectangle> allScreens)
        {
            foreach (Rectangle other in allScreens)
            {
                if (other == screen) continue;
                bool across = other.Right >= screen.Left && other.Left < screen.Left;
                if (across && OverlapsVertically(screen, other)) return false;
            }
            return true;
        }

        private static bool OverlapsVertically(Rectangle a, Rectangle b) => a.Top < b.Bottom && b.Top < a.Bottom;
    }
}
