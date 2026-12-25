// Roda addition (24 Dec 2026, 2664C, 4240A-4244A). Licensed under the Apache License 2.0.
// What the Phone room and the Android room share when a window is docked in the program panel: how wide the panel
// is and where the window goes inside its spot. The rest is DockSpot.cs. Pure (the tests use it).
using System;

namespace Roda.ActionCentre
{
    public static class DockRules
    {
        /// <summary>What the panel holds beside the docked window, in DIP: the room's margins (12 + 12), the panel's edge
        /// line (1) and the spot's line (2 + 2).</summary>
        public const double ChromeDip = 29;

        /// <summary>
        /// The panel's width while a window is docked (14 Dec 2026, the owner: "I asked for the phone screen to be
        /// widened"; 4240A, 24 Dec: the same for an Android app): just wide enough for the window as tall as its spot, at
        /// its shape, so the height decides and no black bars are left at the sides. Never narrower than
        /// <paramref name="narrow"/>, nor wider than <paramref name="max"/> (a tablet's wide screen would take the desktop).
        /// </summary>
        public static double Width(double spotHeightDip, double aspect, double narrow, double max)
        {
            double width = Math.Ceiling((spotHeightDip - 4) / Shape(aspect) + ChromeDip);
            return Math.Max(narrow, Math.Min(max, width));
        }

        /// <summary>The window's shape, height over width; a usual phone's (20:9) until it is known.</summary>
        private static double Shape(double aspect) => aspect > 0 && !double.IsNaN(aspect) ? aspect : 20.0 / 9.0;

        /// <summary>
        /// Where the docked window goes inside its spot: as large as fits with its shape (height over width), centred.
        /// All in the same units (device pixels). A spot too small gives an empty size.
        /// </summary>
        public static (int X, int Y, int Width, int Height) Fit(int x, int y, int width, int height, double aspect)
        {
            if (width <= 0 || height <= 0) return (x, y, 0, 0);
            aspect = Shape(aspect);
            int w = width, h = (int)Math.Round(width * aspect);
            if (h > height) { h = height; w = (int)Math.Round(height / aspect); }
            return (x + (width - w) / 2, y + (height - h) / 2, w, h);
        }
    }
}
