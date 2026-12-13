// Roda addition (13 Dec 2026, ROADMAP 1643A, 2923A). Licensed under the Apache License 2.0.
// Uses WPF's built-in WIC PNG encoder/decoder (zero LGPL native image codecs).
using System;
using System.IO;
using System.Security.Cryptography;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Roda.MenuBarExtensions.Clipboard
{
    internal static class WpfClipboardImageCodec
    {
        public static (byte[] PngBytes, int Width, int Height, string PixelHash) EncodePng(BitmapSource source)
        {
            if (source == null) throw new ArgumentNullException(nameof(source));

            // Normalize to Bgra32 so pixel hashing is deterministic across apps and DPI settings
            BitmapSource bgra = source.Format == PixelFormats.Bgra32
                ? source
                : new FormatConvertedBitmap(source, PixelFormats.Bgra32, null, 0);

            int width = bgra.PixelWidth;
            int height = bgra.PixelHeight;
            int stride = checked(width * 4);
            byte[] pixels = new byte[checked(stride * height)];
            bgra.CopyPixels(pixels, stride, 0);

            string pixelHash = ComputePixelHash(width, height, pixels);

            var encoder = new PngBitmapEncoder();
            encoder.Frames.Add(BitmapFrame.Create(bgra));
            using var ms = new MemoryStream();
            encoder.Save(ms);
            return (ms.ToArray(), width, height, pixelHash);
        }

        public static (int Width, int Height, string PixelHash) InspectPngBytes(byte[] pngBytes)
        {
            using var ms = new MemoryStream(pngBytes, writable: false);
            BitmapDecoder decoder = BitmapDecoder.Create(ms, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.OnLoad);
            BitmapFrame frame = decoder.Frames[0];
            BitmapSource bgra = frame.Format == PixelFormats.Bgra32
                ? frame
                : new FormatConvertedBitmap(frame, PixelFormats.Bgra32, null, 0);

            int width = bgra.PixelWidth;
            int height = bgra.PixelHeight;
            int stride = checked(width * 4);
            byte[] pixels = new byte[checked(stride * height)];
            bgra.CopyPixels(pixels, stride, 0);

            return (width, height, ComputePixelHash(width, height, pixels));
        }

        /// <summary>Loads a frozen thumbnail from disk without keeping a file lock.</summary>
        public static BitmapImage LoadThumbnail(string filePath, int decodeHeight = 56)
        {
            if (string.IsNullOrEmpty(filePath) || !File.Exists(filePath)) return null;
            byte[] bytes = File.ReadAllBytes(filePath);
            using var ms = new MemoryStream(bytes, writable: false);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.CreateOptions = BitmapCreateOptions.IgnoreColorProfile;
            img.DecodePixelHeight = decodeHeight;
            img.StreamSource = ms;
            img.EndInit();
            img.Freeze();
            return img;
        }

        /// <summary>Loads a full frozen BitmapImage from PNG bytes for clipboard restoration.</summary>
        public static BitmapImage LoadFullImage(byte[] pngBytes)
        {
            using var ms = new MemoryStream(pngBytes, writable: false);
            var img = new BitmapImage();
            img.BeginInit();
            img.CacheOption = BitmapCacheOption.OnLoad;
            img.StreamSource = ms;
            img.EndInit();
            img.Freeze();
            return img;
        }

        private static string ComputePixelHash(int width, int height, byte[] bgraPixels)
        {
            using var sha = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
            sha.AppendData(BitConverter.GetBytes(width));
            sha.AppendData(BitConverter.GetBytes(height));
            sha.AppendData(bgraPixels);
            return Convert.ToHexString(sha.GetHashAndReset()).ToLowerInvariant();
        }
    }
}
