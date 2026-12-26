using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.Common
{
    /// <summary>The four shares of the day (2032): six hours each, by the plain clock.</summary>
    public enum DayShare
    {
        Night = 0,     // 22-04
        Dawn = 1,      // 04-10
        Day = 2,       // 10-16
        Evening = 3    // 16-22
    }

    /// <summary>
    /// Roda addition (7 Dec 2026, 1995D 2032 2033A 2034A 2035A 2036A-2039A): the rules of Roda's wheel wallpaper and its
    /// day cycle, without WPF, the registry or a timer, so the tests can reach them with any clock time.
    /// </summary>
    public static class DayCycle
    {
        // --- The shares (2032, 2035A: plain clock times, no town, no sun) -------------------------------------------

        /// <summary>The hour each share starts at, in the day's order.</summary>
        public const int DawnStarts = 4, DayStarts = 10, EveningStarts = 16, NightStarts = 22;

        public static DayShare ShareAt(DateTime time)
        {
            int h = time.Hour;
            if (h >= NightStarts || h < DawnStarts) return DayShare.Night;
            if (h < DayStarts) return DayShare.Dawn;
            if (h < EveningStarts) return DayShare.Day;
            return DayShare.Evening;
        }

        /// <summary>The next time the share changes after <paramref name="time"/> (04, 10, 16 or 22 o'clock).</summary>
        public static DateTime NextChange(DateTime time)
        {
            foreach (int h in new[] { DawnStarts, DayStarts, EveningStarts, NightStarts })
            {
                DateTime at = time.Date.AddHours(h);
                if (at > time) return at;
            }
            return time.Date.AddDays(1).AddHours(DawnStarts);
        }

        /// <summary>2033A: the bars are light only in the day share; dark in night, dawn and evening.</summary>
        public static bool IsLight(DayShare share) => share == DayShare.Day;

        /// <summary>The share's words, for the settings page and the log ("evening (16-22)").</summary>
        public static string ShareName(DayShare share)
        {
            switch (share)
            {
                case DayShare.Dawn: return "dawn (04-10)";
                case DayShare.Day: return "day (10-16)";
                case DayShare.Evening: return "evening (16-22)";
                default: return "night (22-04)";
            }
        }

        // --- The pictures (1995D 1996A 2034A) -----------------------------------------------------------------------

        /// <summary>The choice that makes a theme follow the four barn pictures through the day.</summary>
        public const string FollowTheDay = "day";

        /// <summary>
        /// Roda's five pictures by key. The key is what the settings and the code use; the file behind each key is named
        /// in the pictures' own list (Wallpapers\wallpapers.json), so new versions (2001A, 4K) replace the files only.
        /// </summary>
        public const string Black = "black", DarkBarn = "dark", BrightBarn = "bright", Dawn = "dawn", Night = "night";

        public static readonly string[] PictureKeys = { DarkBarn, BrightBarn, Dawn, Night, Black };

        /// <summary>The picture key of each share (2032): dawn, the bright barn, the dark barn (torch lit), night.</summary>
        public static string PictureFor(DayShare share)
        {
            switch (share)
            {
                case DayShare.Dawn: return Dawn;
                case DayShare.Day: return BrightBarn;
                case DayShare.Evening: return DarkBarn;
                default: return Night;
            }
        }

        public static string PictureName(string key)
        {
            switch (key)
            {
                case FollowTheDay: return "Follow the day (dawn, day, evening, night)";
                case DarkBarn: return "Dark barn (torch lit)";
                case BrightBarn: return "Bright barn";
                case Dawn: return "Dawn";
                case Night: return "Night";
                case Black: return "Black studio";
                default: return key;
            }
        }

        /// <summary>
        /// The choice a theme starts with (2034A): Metal Dark keeps the black studio all day, every other theme follows
        /// the day (Dark, Light, Glass, Metal Light, and a theme of one's own).
        /// </summary>
        public static string StartChoice(string theme) =>
            string.Equals(ThemeNames.ToDisplay(theme), ThemeNames.MetalDark, StringComparison.OrdinalIgnoreCase) ? Black : FollowTheDay;

        /// <summary>
        /// The theme's choice: "day", a picture key, or the full path of a picture of one's own. The setting
        /// (WheelPictures) holds one "theme=choice" pair per theme whose choice was changed, separated by ";"; a theme
        /// not in it has its start choice.
        /// </summary>
        public static string ChoiceFor(string wheelPictures, string theme)
        {
            string display = ThemeNames.ToDisplay(theme);
            foreach (var pair in Pairs(wheelPictures))
            {
                if (string.Equals(pair.Key, display, StringComparison.OrdinalIgnoreCase)) return pair.Value;
            }
            return StartChoice(display);
        }

        /// <summary>The setting's new text with one theme's choice changed; going back to the start choice drops the pair.</summary>
        public static string WithChoice(string wheelPictures, string theme, string choice, bool peBuild)
        {
            string display = ThemeNames.ToDisplay(theme);
            var pairs = Pairs(wheelPictures)
                .Where(p => !string.Equals(p.Key, display, StringComparison.OrdinalIgnoreCase))
                .ToList();
            if (!string.IsNullOrWhiteSpace(choice) && choice != StartChoice(display))
                pairs.Add(new KeyValuePair<string, string>(display, choice.Trim()));
            string text = string.Join(";", pairs.Select(p => ThemeNames.ToSaved(p.Key, peBuild) + "=" + p.Value));
            return text.Length == 0 ? null : text;
        }

        /// <summary>
        /// What to show now: the picture key for the theme's choice in this share ("day" becomes the share's picture),
        /// or the path of a picture of one's own.
        /// </summary>
        public static string PictureNow(string wheelPictures, string theme, DayShare share)
        {
            string choice = ChoiceFor(wheelPictures, theme);
            return choice == FollowTheDay ? PictureFor(share) : choice;
        }

        /// <summary>True when the choice is a picture of one's own (a path), not one of Roda's keys.</summary>
        public static bool IsOwnPicture(string choice) =>
            !string.IsNullOrWhiteSpace(choice) && choice != FollowTheDay && !PictureKeys.Contains(choice);

        private static IEnumerable<KeyValuePair<string, string>> Pairs(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) yield break;
            foreach (string part in text.Split(';'))
            {
                // the theme's name comes first and has no "="; a path after it may
                int eq = part.IndexOf('=');
                if (eq <= 0) continue;
                string name = part.Substring(0, eq).Trim();
                string choice = part.Substring(eq + 1).Trim();
                if (name.Length == 0 || choice.Length == 0) continue;
                yield return new KeyValuePair<string, string>(ThemeNames.ToDisplay(name), choice);
            }
        }

        // --- On or off (2000A 2038B) --------------------------------------------------------------------------------

        /// <summary>
        /// The wheel wallpaper and the bars following the day are two ticks (2038B). Never set (null): on as the shell,
        /// off beside Explorer (2000A); the setup page or the Desktop page writes the tick.
        /// </summary>
        public static bool IsOn(bool? setting, bool asShell) => setting ?? asShell;

        // --- A picture picked elsewhere (1850B 2039A) ---------------------------------------------------------------

        /// <summary>
        /// True when Windows' wallpaper is now a picture the user picked elsewhere (Windows' Settings, a picture's "Set
        /// as desktop background"): it is not what Roda last saw or set, and not W11PPI's (its panel picture or its
        /// clean copy, both in its own folder, 2025D). Then the user's picture wins and the wheel goes off (2039A).
        /// </summary>
        public static bool PickedElsewhere(string wallpaperNow, string lastSeen, string w11ppiFolder)
        {
            if (SamePath(wallpaperNow, lastSeen)) return false;
            if (IsUnder(wallpaperNow, w11ppiFolder)) return false;
            return true;
        }

        public static bool SamePath(string a, string b)
        {
            if (string.IsNullOrWhiteSpace(a) || string.IsNullOrWhiteSpace(b)) return string.IsNullOrWhiteSpace(a) && string.IsNullOrWhiteSpace(b);
            return string.Equals(Normal(a), Normal(b), StringComparison.OrdinalIgnoreCase);
        }

        public static bool IsUnder(string path, string folder)
        {
            if (string.IsNullOrWhiteSpace(path) || string.IsNullOrWhiteSpace(folder)) return false;
            string f = Normal(folder).TrimEnd('\\') + "\\";
            return Normal(path).StartsWith(f, StringComparison.OrdinalIgnoreCase);
        }

        private static string Normal(string path)
        {
            try { return Path.GetFullPath(path.Trim()); }
            catch (Exception) { return path.Trim(); }
        }

        // --- Windows' wallpaper before the wheel (rule: never do invisible things) ---------------------------------

        /// <summary>Windows' wallpaper as Roda found it: the picture, WallpaperStyle and TileWallpaper, kept as one text.</summary>
        public static string BeforeText(string path, string style, string tile) => $"{style ?? ""}|{tile ?? ""}|{path ?? ""}";

        public static (string Path, string Style, string Tile) ParseBefore(string text)
        {
            if (string.IsNullOrEmpty(text)) return (null, null, null);
            string[] parts = text.Split(new[] { '|' }, 3);
            if (parts.Length < 3) return (text, null, null);
            return (parts[2], parts[0], parts[1]);
        }

        /// <summary>1851C: Windows' picture on each screen as it was, "position|screen|picture|screen|picture...". Kept apart from
        /// <see cref="BeforeText"/>, whose last part is read to the end of the text by a Roda from before.</summary>
        public static string ScreensBeforeText(string position, IEnumerable<(string Screen, string Picture)> screens) =>
            string.Join("|", new[] { position }.Concat(screens.SelectMany(s => new[] { s.Screen, s.Picture })));

        public static (string Position, List<(string Screen, string Picture)> Screens) ParseScreensBefore(string text)
        {
            var screens = new List<(string, string)>();
            if (string.IsNullOrEmpty(text)) return (null, screens);
            string[] parts = text.Split('|');
            for (int i = 1; i + 1 < parts.Length; i += 2) screens.Add((parts[i], parts[i + 1]));
            return (parts[0], screens);
        }
    }
}
