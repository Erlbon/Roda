// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2833 (finding B7 in docs/shell-robustness.md): a wallpaper was decoded at its full size on the UI
// thread, so a huge picture stalled the desktop. It is now decoded off the UI thread, no larger than the screen needs.
using System;

namespace Roda.Common
{
    public static class WallpaperDecode
    {
        /// <summary>How long a wallpaper may take to read and decode before the desktop goes on without it.</summary>
        public static readonly TimeSpan Limit = TimeSpan.FromSeconds(15);

        /// <summary>
        /// The pixel width to decode a picture at so that it still covers a screen area of the given size in every
        /// scaled style (fill, fit, stretch), or 0 to decode it at its own size: when it is not larger than needed,
        /// when the style shows it unscaled (centre, tile), or when a size is unknown. The height follows the width.
        /// </summary>
        public static int Width(int imageWidth, int imageHeight, int screenWidth, int screenHeight, bool scaledStyle)
        {
            if (!scaledStyle || imageWidth <= 0 || imageHeight <= 0 || screenWidth <= 0 || screenHeight <= 0) return 0;
            double scale = Math.Max((double)screenWidth / imageWidth, (double)screenHeight / imageHeight);
            if (scale >= 1) return 0;
            return Math.Min(imageWidth, (int)Math.Ceiling(imageWidth * scale));
        }
    }
}
