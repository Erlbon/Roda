// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 13 Dec 2026, the owner: "Can we add the option to greyscale the windows program taskbar icons? So they don't stand out
// as much with garish colours?"
using System;
using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Roda.Common;

namespace Roda.MenuBarExtensions
{
    public static class GreyIcon
    {
        /// <summary>The picture in shades of grey (each pixel's brightness as the eye sees it), its see-through parts kept.
        /// Anything that is not a bitmap comes back as it is.</summary>
        public static ImageSource Of(ImageSource source)
        {
            if (!(source is BitmapSource bitmap)) return source;
            var bgra = new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0);
            int stride = bgra.PixelWidth * 4;
            var pixels = new byte[stride * bgra.PixelHeight];
            bgra.CopyPixels(pixels, stride, 0);
            for (int i = 0; i < pixels.Length; i += 4)
            {
                byte y = (byte)Math.Round(0.114 * pixels[i] + 0.587 * pixels[i + 1] + 0.299 * pixels[i + 2]);
                pixels[i] = pixels[i + 1] = pixels[i + 2] = y;
            }
            BitmapSource grey = BitmapSource.Create(bgra.PixelWidth, bgra.PixelHeight, bitmap.DpiX, bitmap.DpiY, PixelFormats.Bgra32, null, pixels, stride);
            grey.Freeze();
            return grey;
        }
    }

    /// <summary>A tray icon's picture, grey while the setting says so (Settings.GreyTrayIcons).</summary>
    [ValueConversion(typeof(ImageSource), typeof(ImageSource))]
    public class GreyIconConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
            Settings.Instance.GreyTrayIcons ? GreyIcon.Of(value as ImageSource) : value;

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
