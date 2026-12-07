// Roda addition (new file, 7 Dec 2026, 2136C, 2138A). Licensed under the Apache License 2.0.
// The folder of pictures sent to terminal AI tools: a terminal takes a file's path, not a picture, so a grab sent to one
// is saved here first and its path typed in. %LOCALAPPDATA%\Roda\AiPictures by default; pictures older than 7 days are
// deleted. Both are changeable on the AI settings page. Only files Roda named itself are ever deleted.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;

namespace Roda.Ai
{
    public static class AiPictures
    {
        public const int DefaultDays = 7;

        /// <summary>The choices for "delete after" on the settings page; 0 is "never".</summary>
        public static readonly int[] DayChoices = { 1, 3, 7, 14, 30, 0 };

        private const string Prefix = "Roda AI ";
        private const string StampFormat = "yyyy-MM-dd HHmmss";

        public static string DefaultFolder =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Roda", "AiPictures");

        /// <summary>The setting, or the default folder when it is empty.</summary>
        public static string FolderOr(string setting) => string.IsNullOrWhiteSpace(setting) ? DefaultFolder : setting.Trim();

        /// <summary>The setting, or 7 when it is not one of the choices (0 = keep them).</summary>
        public static int DaysOr(int? setting) => setting.HasValue && DayChoices.Contains(setting.Value) ? setting.Value : DefaultDays;

        public static string DaysText(int days) => days <= 0 ? "never" : days == 1 ? "after 1 day" : $"after {days} days";

        /// <summary>"Roda AI 2026-12-07 141503.png", with " (2)" and up when that name is taken.</summary>
        public static string FreeName(string folder, DateTime when, Func<string, bool> exists)
        {
            string stem = Prefix + when.ToString(StampFormat, CultureInfo.InvariantCulture);
            string path = Path.Combine(folder, stem + ".png");
            for (int n = 2; exists(path); n++) path = Path.Combine(folder, $"{stem} ({n}).png");
            return path;
        }

        /// <summary>True for a file name Roda gave ("Roda AI 2026-12-07 141503.png" or "... (2).png").</summary>
        public static bool IsOurs(string fileName, out DateTime when)
        {
            when = default;
            if (fileName == null || !fileName.StartsWith(Prefix, StringComparison.Ordinal)
                || !fileName.EndsWith(".png", StringComparison.OrdinalIgnoreCase)) return false;
            string rest = fileName.Substring(Prefix.Length, fileName.Length - Prefix.Length - 4);
            if (rest.Length < StampFormat.Length) return false;
            string tail = rest.Substring(StampFormat.Length);
            if (tail.Length > 0 && !(tail.StartsWith(" (", StringComparison.Ordinal) && tail.EndsWith(")", StringComparison.Ordinal)
                                     && int.TryParse(tail.Substring(2, tail.Length - 3), out _))) return false;
            return DateTime.TryParseExact(rest.Substring(0, StampFormat.Length), StampFormat, CultureInfo.InvariantCulture, DateTimeStyles.None, out when);
        }

        /// <summary>The pictures to delete: Roda's own names, taken more than days ago (none when days is 0).</summary>
        public static IEnumerable<string> Expired(IEnumerable<string> paths, int days, DateTime now)
        {
            if (days <= 0) yield break;
            foreach (string p in paths)
                if (IsOurs(Path.GetFileName(p), out DateTime when) && now - when > TimeSpan.FromDays(days)) yield return p;
        }

        /// <summary>Deletes the expired pictures in the folder; returns how many. Never throws.</summary>
        public static int CleanUp(string folder, int days, DateTime now)
        {
            int n = 0;
            try
            {
                if (!Directory.Exists(folder)) return 0;
                foreach (string p in Expired(Directory.GetFiles(folder, "*.png"), days, now).ToList())
                {
                    try { File.Delete(p); n++; } catch (IOException) { } catch (UnauthorizedAccessException) { }
                }
            }
            catch (IOException) { } catch (UnauthorizedAccessException) { }
            return n;
        }
    }
}
