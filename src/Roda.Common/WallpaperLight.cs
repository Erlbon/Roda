// Roda addition (25 Dec 2026, 4338A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ManagedShell.Common.Logging;

namespace Roda.Common
{
    /// <summary>Whether the wallpaper is light where the bars lie, along its edges. A dark see-through theme then makes its bars
    /// firmer (ThemeModes.Opacity). The bars keep their room free, so nothing but the wallpaper is behind them.</summary>
    public static class WallpaperLight
    {
        /// <summary>From this grey up, half a dark layer leaves Glass's grey text under 4.5 to 1.</summary>
        private const double LightGrey = 134;

        /// <summary>The part of the edge that may be light. Measured on 13 wallpapers (Roda's and Windows'): the two light ones had 42 and
        /// 18 percent, the dark ones 9 at most.</summary>
        private const double Allowed = 1.0 / 8;

        public static bool IsLight { get; private set; }

        /// <summary>Raised on the thread that called <see cref="Look"/>.</summary>
        public static event Action Changed;

        private static int _turn;

        /// <summary>Looks at a new wallpaper off the UI thread. Called on the UI thread; of two calls the last one counts.</summary>
        public static async void Look(Func<Brush> wallpaper)
        {
            int turn = ++_turn;
            try
            {
                bool light = await Task.Run(() => Of(wallpaper()));
                if (turn != _turn || light == IsLight) return;
                IsLight = light;
                Changed?.Invoke();
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"WallpaperLight: could not look at the wallpaper: {ex.Message}");
            }
        }

        public static bool Of(Brush wallpaper)
        {
            if (wallpaper is DrawingBrush { Drawing: Drawing slides } && FirstPicture(slides) is { } first) wallpaper = new ImageBrush(first);   // a slideshow: the first screen's picture
            if (wallpaper is SolidColorBrush plain) return Grey(plain.Color.R, plain.Color.G, plain.Color.B) > LightGrey;
            if (!(wallpaper is ImageBrush { ImageSource: BitmapSource picture })) return false;

            // about what Windows' blur leaves: 48 by 27 patches
            var small = new FormatConvertedBitmap(
                new TransformedBitmap(picture, new ScaleTransform(48.0 / picture.PixelWidth, 27.0 / picture.PixelHeight)), PixelFormats.Bgr32, null, 0);
            int width = small.PixelWidth, height = small.PixelHeight, edge = 0, light = 0;
            var pixels = new byte[width * height * 4];
            small.CopyPixels(pixels, width * 4, 0);
            for (int y = 0; y < height; y++)
            {
                for (int x = 0; x < width; x++)
                {
                    if (y > 0 && y < height - 1 && x > 1 && x < width - 2) continue;   // the middle
                    int at = (y * width + x) * 4;
                    edge++;
                    if (Grey(pixels[at + 2], pixels[at + 1], pixels[at]) > LightGrey) light++;
                }
            }
            return light > edge * Allowed;
        }

        private static BitmapSource FirstPicture(Drawing drawing) => drawing switch
        {
            ImageDrawing { ImageSource: BitmapSource picture } => picture,
            DrawingGroup group => group.Children.Select(FirstPicture).FirstOrDefault(p => p != null),
            _ => null,
        };

        private static double Grey(byte r, byte g, byte b) => 0.2126 * r + 0.7152 * g + 0.0722 * b;
    }
}
