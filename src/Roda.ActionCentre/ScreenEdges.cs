using System.Collections.Generic;
using System.Drawing;

namespace Roda.ActionCentre
{
    /// <summary>Pure logic on screen rectangles in device pixels.</summary>
    public static class ScreenEdges
    {
        /// <summary>True when one of the full-screen programs' windows lies on this screen (shares some area with it;
        /// a window that only touches the screen's edge does not count). A full-screen program on another screen must
        /// not keep this screen's action centre shut (found in the live test, 6 Dec 2026: a full-screen Remote
        /// Desktop window on the left screen held the panel shut on the main screen).</summary>
        public static bool HasFullscreenProgram(Rectangle screen, IEnumerable<Rectangle> fullscreenWindows)
        {
            foreach (Rectangle w in fullscreenWindows)
            {
                if (w.Left < screen.Right && screen.Left < w.Right && OverlapsVertically(screen, w)) return true;
            }
            return false;
        }

        private static bool OverlapsVertically(Rectangle a, Rectangle b) => a.Top < b.Bottom && b.Top < a.Bottom;
    }
}
