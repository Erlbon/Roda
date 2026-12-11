// Roda addition (new file, 9 Dec 2026). Licensed under the Apache License 2.0.
// Moved to Spoke-Fanum on 11 Dec 2026 from Roda (src/Roda.ScreenGrab/GrabText.cs); the dates and cards below are Roda's.
// The text extractor: reads the text in a grab with Windows' own reader (Windows.Media.Ocr, built into Windows 10 and
// 11, offline, in the languages installed in Windows), the way PowerToys Text Extractor does
// (src/modules/PowerOCR/PowerOCR/Helpers/OcrExtensions.cs and ImageMethods.cs, Copyright (c) Microsoft Corporation, MIT
// licence; the notice is in THIRD-PARTY-NOTICES.md). The rules (scaling, joining words) are in GrabLogic and tested.
// Windows PE (RodaPE) has no WinRT reader. Built with -p:RodaPE=true or -p:FanumNoText=true, Fanum.Engine.csproj leaves
// the WinRT DLLs out and defines FANUM_NO_TEXT; then GrabText is the stub at the end: Available is false, the camera
// menu hides the item and Win+Shift+T is not registered.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Threading.Tasks;
#if !FANUM_NO_TEXT
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Linq;
using Windows.Graphics.Imaging;
using Windows.Media.Ocr;
#endif

namespace Fanum.Engine
{
#if !FANUM_NO_TEXT
    // The reader needs Windows 10 or later; Available checks that first, so the rest may call WinRT freely (CA1416).
#pragma warning disable CA1416
    public static class GrabText
    {
        private static bool? _available;

        /// <summary>True when Windows has a text reader for one of the user's languages (false in Windows PE).</summary>
        public static bool Available
        {
            get
            {
                if (_available == null)
                {
                    try
                    {
                        _available = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 10240)
                                     && OcrEngine.AvailableRecognizerLanguages.Count > 0;
                    }
                    catch (Exception) { _available = false; }
                }
                return _available.Value;
            }
        }

        /// <summary>
        /// 9 Dec 2026 ("Read as"): the readers installed in Windows, as (language tag, name), e.g. ("fr-FR", "French
        /// (France)"). Read fresh each time, so a reader installed while Roda runs shows at the next menu.
        /// </summary>
        public static IReadOnlyList<(string Tag, string Name)> Languages
        {
            get
            {
                try
                {
                    if (!OperatingSystem.IsWindowsVersionAtLeast(10, 0, 10240)) return Array.Empty<(string, string)>();
                    return OcrEngine.AvailableRecognizerLanguages.Select(l => (l.LanguageTag, l.DisplayName)).ToList();
                }
                catch (Exception) { return Array.Empty<(string, string)>(); }
            }
        }

        /// <summary>The language Windows picks by itself (the first in the user's language list that has a reader), or "".</summary>
        public static string WindowsChoice
        {
            get
            {
                try { return OcrEngine.TryCreateFromUserProfileLanguages()?.RecognizerLanguage?.LanguageTag ?? ""; }
                catch (Exception) { return ""; }
            }
        }

        /// <summary>The text in <paramref name="picture"/>, line by line; "" when there is none. Throws when Windows
        /// has no reader. <paramref name="language"/>: a reader's tag ("Read as"), or "" for Windows' own choice.</summary>
        public static async Task<string> Read(Bitmap picture, string language = "")
        {
            string tag = GrabLogic.ReaderFor(language, Languages.Select(l => l.Tag).ToList());
            var engine = (tag.Length > 0 ? OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language(tag)) : null)
                         ?? OcrEngine.TryCreateFromUserProfileLanguages()
                         ?? Languages.Select(l => OcrEngine.TryCreateFromLanguage(new Windows.Globalization.Language(l.Tag))).FirstOrDefault(e => e != null)
                         ?? throw new InvalidOperationException("Windows has no text reader");

            double scale = GrabLogic.OcrScale(picture.Size, (int)OcrEngine.MaxImageDimension);
            using var scaled = Scaled(picture, scale);

            using var bmp = new MemoryStream();
            scaled.Save(bmp, ImageFormat.Bmp);
            bmp.Position = 0;
            using var stream = bmp.AsRandomAccessStream();
            var decoder = await BitmapDecoder.CreateAsync(stream);
            using var software = await decoder.GetSoftwareBitmapAsync(BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied);

            var result = await engine.RecognizeAsync(software);
            bool withoutSpaces = GrabLogic.WritesWithoutSpaces(engine.RecognizerLanguage?.LanguageTag);
            return GrabLogic.JoinOcrLines(result.Lines.Select(l => l.Words.Select(w => w.Text)), withoutSpaces);
        }

        private static Bitmap Scaled(Bitmap picture, double scale)
        {
            if (Math.Abs(scale - 1.0) < 0.001) return new Bitmap(picture);
            int w = Math.Max(1, (int)Math.Round(picture.Width * scale));
            int h = Math.Max(1, (int)Math.Round(picture.Height * scale));
            var result = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            using var g = Graphics.FromImage(result);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(picture, 0, 0, w, h);
            return result;
        }
    }
#pragma warning restore CA1416
#else
    public static class GrabText
    {
        public static bool Available => false;

        public static IReadOnlyList<(string Tag, string Name)> Languages => Array.Empty<(string, string)>();

        public static string WindowsChoice => "";

        public static Task<string> Read(Bitmap picture, string language = "") =>
            throw new PlatformNotSupportedException("Windows PE has no text reader");
    }
#endif
}
