// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Moved to Spoke-Fanum on 11 Dec 2026 from Roda (src/Roda.ScreenGrab/GrabLogic.cs); the dates and cards below are Roda's.
// The screen grabber's rules, kept free of windows and screens so they can be tested (Fanum.Tests).
// Erlend's answers of 4 Dec 2026: 922C after-grab setting, 923 "it asks before saving", 924 JPG by default and the
// name "YYYY-MM-DD hhmmss - program/window name", 925B delay and mouse pointer.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;

namespace Fanum.Engine
{
    /// <summary>What a grab takes (920A): a cropped area, the window in front, or the whole screen the mouse is on.</summary>
    public enum GrabKind
    {
        Crop,
        Window,
        Screen,
        /// <summary>2217A (7 Dec 2026): every screen in one picture, as they lie; the gaps between screens black.</summary>
        AllScreens
    }

    /// <summary>What happens after a grab (922C). "Save" always means a Save As box (923).</summary>
    public enum AfterGrab
    {
        SaveAndCopy = 0,
        SaveOnly = 1,
        CopyOnly = 2
    }

    /// <summary>A top-level window as the grabber saw it: its bounds in screen pixels, its title and program.</summary>
    public sealed class WindowInfo
    {
        public IntPtr Handle { get; set; }
        public Rectangle Bounds { get; set; }
        public string Title { get; set; }
        public string Program { get; set; }
        public uint ProcessId { get; set; }
        public bool IsToolWindow { get; set; }
    }

    public static class GrabLogic
    {
        /// <summary>The delays offered in Settings (925B), in seconds.</summary>
        public static readonly int[] Delays = { 0, 3, 5, 10 };

        public const int MaxNameLength = 80;

        public static bool Saves(AfterGrab after) => after != AfterGrab.CopyOnly;

        public static bool Copies(AfterGrab after) => after != AfterGrab.SaveOnly;

        /// <summary>
        /// 2219A (7 Dec 2026): Erlend: "default behaviour should really be to put the screengrab into the clipboard". At
        /// the first start of the build that made copy only the default, a stored "save and copy" (the old default, which
        /// every install had) becomes copy only; any other choice stays. The desktop build only (2220B: RodaPE keeps
        /// save and copy, since there saving asks nothing and the stick outlives the restart).
        /// </summary>
        public static int MovedToCopyOnly(int stored) => stored == (int)AfterGrab.SaveAndCopy ? (int)AfterGrab.CopyOnly : stored;

        /// <summary>A stored setting turned into one of the three choices; anything unknown is the default.</summary>
        public static AfterGrab AfterFromSetting(int value) =>
            Enum.IsDefined(typeof(AfterGrab), value) ? (AfterGrab)value : AfterGrab.SaveAndCopy;

        /// <summary>A stored delay turned into one the grabber offers; anything else is no delay.</summary>
        public static int DelayFromSetting(int seconds) => Delays.Contains(seconds) ? seconds : 0;

        /// <summary>"png" or "jpg"; anything else is JPG, the default (924).</summary>
        public static string FormatFromSetting(string format) =>
            string.Equals(format?.Trim(), "png", StringComparison.OrdinalIgnoreCase) ? "png" : "jpg";

        /// <summary>
        /// The file name the Save As box suggests (924): "2026-12-04 141503 - Name.jpg". With no usable name, only the
        /// date and time.
        /// </summary>
        public static string FileName(DateTime when, string name, string format)
        {
            string stamp = when.ToString("yyyy-MM-dd HHmmss", System.Globalization.CultureInfo.InvariantCulture);
            string clean = CleanName(name);
            string ext = FormatFromSetting(format);
            return clean.Length == 0 ? $"{stamp}.{ext}" : $"{stamp} - {clean}.{ext}";
        }

        /// <summary>
        /// 1533A: the path for <paramref name="fileName"/> in <paramref name="folder"/> that is not taken yet: two grabs
        /// in the same second become "name.jpg" and "name (2).jpg".
        /// </summary>
        public static string FreePath(string folder, string fileName, Func<string, bool> exists)
        {
            string path = Path.Combine(folder, fileName);
            if (!exists(path)) return path;
            string stem = Path.GetFileNameWithoutExtension(fileName), ext = Path.GetExtension(fileName);
            for (int i = 2; ; i++)
            {
                path = Path.Combine(folder, $"{stem} ({i}){ext}");
                if (!exists(path)) return path;
            }
        }

        /// <summary>
        /// A window title or program name made safe for a file name: characters Windows forbids become spaces, runs of
        /// spaces become one, the length is capped, and dots and spaces at the end are removed.
        /// </summary>
        public static string CleanName(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return "";

            var bad = new HashSet<char>(Path.GetInvalidFileNameChars());
            var sb = new StringBuilder(name.Length);
            bool lastSpace = false;
            foreach (char c in name)
            {
                // A forbidden character counts as a space, so "C:\Temp\a.txt" stays readable as "C Temp a.txt".
                if (char.IsWhiteSpace(c) || char.IsControl(c) || bad.Contains(c))
                {
                    if (!lastSpace && sb.Length > 0) sb.Append(' ');
                    lastSpace = true;
                    continue;
                }
                sb.Append(c);
                lastSpace = false;
            }

            string s = sb.ToString();
            if (s.Length > MaxNameLength) s = s.Substring(0, MaxNameLength);
            return s.TrimEnd(' ', '.');
        }

        /// <summary>The name for a window: its title, or the program's name when it has none.</summary>
        public static string NameFor(WindowInfo window)
        {
            if (window == null) return "";
            if (!string.IsNullOrWhiteSpace(window.Title)) return window.Title.Trim();
            return window.Program?.Trim() ?? "";
        }

        /// <summary>The top-most window (the list is in Z order, top first) that contains the point, or null.</summary>
        public static WindowInfo WindowAt(IEnumerable<WindowInfo> zOrder, Point p) =>
            zOrder?.FirstOrDefault(w => w != null && w.Bounds.Contains(p));

        /// <summary>The name for a cropped area: the window under its centre.</summary>
        public static string NameForArea(IEnumerable<WindowInfo> zOrder, Rectangle area)
        {
            var centre = new Point(area.X + area.Width / 2, area.Y + area.Height / 2);
            return NameFor(WindowAt(zOrder, centre));
        }

        public const int VkSnapshot = 0x2C;
        public const int VkS = 0x53;

        /// <summary>
        /// 2215A, 2216A, 2217A (7 Dec 2026): which grab a key press starts when Roda's key watcher sees it first, or null
        /// to let the key pass on untouched. Print Screen = crop, Alt = the window in front, Ctrl = the screen under the
        /// mouse, Ctrl+Shift = all screens, Win+Shift+S = crop (Windows' own crop key). Shift+Print Screen alone is left
        /// to "Send to AI" (2135A, its own hot key) and Win+Print Screen to Windows.
        /// </summary>
        public static GrabKind? KeyToGrab(int vk, bool ctrl, bool alt, bool shift, bool win)
        {
            if (vk == VkS)
                return win && shift && !ctrl && !alt ? GrabKind.Crop : (GrabKind?)null;
            if (vk != VkSnapshot || win) return null;
            if (!ctrl && !alt && !shift) return GrabKind.Crop;
            if (alt && !ctrl && !shift) return GrabKind.Window;
            if (ctrl && !alt && !shift) return GrabKind.Screen;
            if (ctrl && shift && !alt) return GrabKind.AllScreens;
            return null;
        }

        /// <summary>
        /// 2218B: where the small picture after a copy sits: the bottom-right corner of the work area (which already
        /// leaves out a pinned action centre and the menu bar), <paramref name="margin"/> pixels in.
        /// </summary>
        public static Point CornerFor(Rectangle workArea, Size size, int margin) =>
            new Point(workArea.Right - size.Width - margin, workArea.Bottom - size.Height - margin);

        /// <summary>2218B: the small picture's size: the grab scaled to fit <paramref name="box"/>, never enlarged.</summary>
        public static Size FitInside(Size picture, Size box)
        {
            if (picture.Width <= 0 || picture.Height <= 0) return new Size(1, 1);
            double s = Math.Min(1.0, Math.Min((double)box.Width / picture.Width, (double)box.Height / picture.Height));
            return new Size(Math.Max(1, (int)Math.Round(picture.Width * s)), Math.Max(1, (int)Math.Round(picture.Height * s)));
        }

        /// <summary>
        /// Text extractor (9 Dec 2026): how much a grab is scaled before Windows reads its text. Small grabs are
        /// enlarged (Windows' reader misses small print; PowerToys Text Extractor enlarges too), up to 2x, and a
        /// grab larger than the reader takes (<paramref name="maxSide"/>, OcrEngine.MaxImageDimension) is shrunk.
        /// </summary>
        public static double OcrScale(Size picture, int maxSide)
        {
            if (picture.Width <= 0 || picture.Height <= 0 || maxSide <= 0) return 1.0;
            int longest = Math.Max(picture.Width, picture.Height);
            double scale = longest < 1000 ? 2.0 : 1.0;
            if (longest * scale > maxSide) scale = (double)maxSide / longest;
            return scale;
        }

        /// <summary>
        /// Text extractor: Chinese and Japanese are written without spaces between words, and Windows' reader puts one
        /// between every word it finds; for those the words are joined without spaces (as PowerToys Text Extractor does).
        /// </summary>
        public static bool WritesWithoutSpaces(string languageTag)
        {
            if (string.IsNullOrWhiteSpace(languageTag)) return false;
            string lang = languageTag.Trim().Split('-')[0].ToLowerInvariant();
            return lang == "zh" || lang == "ja";
        }

        /// <summary>Text extractor: the words the reader found, line by line, made into the text that is copied.</summary>
        public static string JoinOcrLines(IEnumerable<IEnumerable<string>> lines, bool withoutSpaces)
        {
            if (lines == null) return "";
            var text = lines
                .Select(words => string.Join(withoutSpaces ? "" : " ",
                    (words ?? Enumerable.Empty<string>()).Where(w => !string.IsNullOrWhiteSpace(w)).Select(w => w.Trim())))
                .Where(line => line.Length > 0);
            return string.Join(Environment.NewLine, text);
        }

        /// <summary>
        /// "Read as" (9 Dec 2026): the reader to use: the chosen language's tag as Windows writes it when that reader is
        /// installed, else "" (Windows' own choice). A chosen reader that was removed from Windows falls back quietly.
        /// </summary>
        public static string ReaderFor(string chosen, IList<string> installed)
        {
            if (string.IsNullOrWhiteSpace(chosen) || installed == null) return "";
            return installed.FirstOrDefault(t => string.Equals(t, chosen.Trim(), StringComparison.OrdinalIgnoreCase)) ?? "";
        }

        /// <summary>Text extractor: the note after a read ("Copied 3 lines of text", "No text found").</summary>
        public static string TextNote(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return "No text found";
            int lines = text.Split('\n').Length;
            return lines == 1 ? "Copied 1 line of text" : $"Copied {lines} lines of text";
        }

        /// <summary>The rectangle two drag points span, whichever way the mouse went.</summary>
        public static Rectangle Span(Point a, Point b)
        {
            int x = Math.Min(a.X, b.X), y = Math.Min(a.Y, b.Y);
            return new Rectangle(x, y, Math.Abs(a.X - b.X), Math.Abs(a.Y - b.Y));
        }

        /// <summary>The part of an area that lies on the screens' bounding box (the frozen picture); may be empty.</summary>
        public static Rectangle Clip(Rectangle area, Rectangle screens)
        {
            var r = Rectangle.Intersect(area, screens);
            return r.Width > 0 && r.Height > 0 ? r : Rectangle.Empty;
        }

        /// <summary>The screen that contains the point, else the one nearest to it; null for an empty list.</summary>
        public static Rectangle? ScreenAt(IList<Rectangle> screens, Point p)
        {
            if (screens == null || screens.Count == 0) return null;
            foreach (var s in screens)
                if (s.Contains(p)) return s;

            return screens.OrderBy(s => DistanceSquared(s, p)).First();
        }

        private static long DistanceSquared(Rectangle r, Point p)
        {
            long dx = p.X < r.Left ? r.Left - p.X : p.X >= r.Right ? p.X - r.Right + 1 : 0;
            long dy = p.Y < r.Top ? r.Top - p.Y : p.Y >= r.Bottom ? p.Y - r.Bottom + 1 : 0;
            return dx * dx + dy * dy;
        }

        /// <summary>
        /// Where the Save As box opens: the folder used last if it still exists, else the first-time folder (RodaPE:
        /// the Ianitor stick), else Pictures\Screenshots, else Pictures, else "" (the box's own choice). 923: there is
        /// no fixed save folder; it asks every time.
        /// </summary>
        public static string StartFolder(string lastFolder, string firstFolder, string pictures, Func<string, bool> exists)
        {
            if (!string.IsNullOrWhiteSpace(lastFolder) && exists(lastFolder)) return lastFolder;
            if (!string.IsNullOrWhiteSpace(firstFolder) && exists(firstFolder)) return firstFolder;
            if (!string.IsNullOrWhiteSpace(pictures))
            {
                string shots = Path.Combine(pictures, "Screenshots");
                if (exists(shots)) return shots;
                // RodaPE's profile has no Pictures folder; then the box picks its own start
                if (exists(pictures)) return pictures;
            }
            return "";
        }
    }
}
