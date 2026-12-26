using System;
using System.Globalization;
using System.Text;
using System.Text.RegularExpressions;

namespace Roda.Clock
{
    /// <summary>ISO 8601 week numbers (898, 1903A) and the week number in the clock's format string.</summary>
    public static class IsoWeek
    {
        public static int Of(DateTime date) => ISOWeek.GetWeekOfYear(date);

        /// <summary>
        /// Replaces every unquoted W or WW in a .NET date format with the ISO week (W = 7, WW = 07), quoted so the
        /// date formatter leaves it alone. Text inside '...' or "..." and an escaped \W stay as they are.
        /// </summary>
        public static string ApplyToFormat(string format, DateTime date)
        {
            if (string.IsNullOrEmpty(format) || format.IndexOf('W') < 0) return format;
            int week = Of(date);
            var sb = new StringBuilder();
            char quote = '\0';
            for (int i = 0; i < format.Length; i++)
            {
                char c = format[i];
                if (quote != '\0')
                {
                    sb.Append(c);
                    if (c == quote) quote = '\0';
                    continue;
                }
                if (c == '\'' || c == '"') { quote = c; sb.Append(c); continue; }
                if (c == '\\' && i + 1 < format.Length) { sb.Append(c).Append(format[i + 1]); i++; continue; }
                if (c == 'W')
                {
                    bool two = i + 1 < format.Length && format[i + 1] == 'W';
                    sb.Append('\'').Append(two ? week.ToString("00") : week.ToString()).Append('\'');
                    if (two) i++;
                    continue;
                }
                sb.Append(c);
            }
            return sb.ToString();
        }

        /// <summary>DateTime.ToString with the ISO week filled in first.</summary>
        public static string Format(DateTime date, string format, IFormatProvider culture = null)
            => date.ToString(ApplyToFormat(format, date), culture ?? CultureInfo.CurrentCulture);
    }

    /// <summary>The Clock group's ticks (1903A) composed into a TimeFormat string; "Custom" keeps the user's own string.</summary>
    public sealed class ClockFormatOptions
    {
        public bool Hours24 { get; set; } = true;
        public bool Seconds { get; set; }
        public bool Weekday { get; set; } = true;
        public bool Date { get; set; }
        public bool WeekNumber { get; set; }
        /// <summary>The year after the date ("7 Dec 2026", 7 Dec 2026). The year belongs to the date, so Year
        /// shows the date too; the Settings tick turns Date on with it.</summary>
        public bool Year { get; set; }

        public string Compose()
        {
            var parts = new System.Collections.Generic.List<string>();
            if (WeekNumber) parts.Add("'w'W");
            if (Weekday) parts.Add("ddd");
            if (Date || Year) parts.Add(Year ? "d MMM yyyy" : "d MMM");
            string time = Hours24 ? "HH:mm" : "h:mm";
            if (Seconds) time += ":ss";
            if (!Hours24) time += " tt";
            parts.Add(time);
            return string.Join(" ", parts);
        }

        /// <summary>Reads ticks back from a format this class made; null when the string is someone's own (Custom).
        /// Year = false is tried first, so every format made before Year existed reads back exactly as before.</summary>
        public static ClockFormatOptions TryParse(string format)
        {
            foreach (bool y in new[] { false, true })
            foreach (bool h in new[] { true, false })
            foreach (bool s in new[] { false, true })
            foreach (bool d in new[] { true, false })
            foreach (bool dt in new[] { false, true })
            foreach (bool w in new[] { false, true })
            {
                if (y && !dt) continue;   // Year always comes with Date
                var o = new ClockFormatOptions { Hours24 = h, Seconds = s, Weekday = d, Date = dt, WeekNumber = w, Year = y };
                if (o.Compose() == format) return o;
            }
            return null;
        }
    }

    /// <summary>What a part of the time can be shown in: nowhere, the status panel's block, or that and the bar.</summary>
    public enum ClockPlaces
    {
        Off,
        Block,
        Both
    }

    public enum ClockPart
    {
        Seconds,
        Weekday,
        Date,
        Year,
        WeekNumber
    }

    /// <summary>The bar's format and the block's as one choice per part (the owner, 14 Dec 2026). The block shows all the
    /// bar shows, and 12 or 24 hours is the bar's, for both.</summary>
    public static class ClockShows
    {
        /// <summary>What the block showed before it had ticks of its own.</summary>
        public const string BlockStart = "'w'W d MMM yyyy HH:mm:ss";

        /// <summary>The bar's ticks. A format of someone's own (typed before 13 Dec 2026) is read by its letters, so
        /// what it shows is not marked Off and dropped by the next choice.</summary>
        public static ClockFormatOptions Bar(string barFormat)
        {
            ClockFormatOptions ticks = ClockFormatOptions.TryParse(barFormat);
            if (ticks != null) return ticks;
            string letters = Regex.Replace(barFormat ?? "", "'[^']*'|\"[^\"]*\"|\\\\.", "");   // quoted text shows no part
            return new ClockFormatOptions
            {
                Hours24 = !letters.Contains('h'),
                Seconds = letters.Contains('s'),
                Weekday = letters.Contains("ddd"),
                Date = Regex.IsMatch(letters, "(?<!d)d{1,2}(?!d)|M"),
                Year = letters.Contains('y'),
                WeekNumber = letters.Contains('W')
            };
        }

        public static ClockFormatOptions Block(string barFormat, string blockFormat)
        {
            ClockFormatOptions bar = Bar(barFormat), own = ClockFormatOptions.TryParse(blockFormat) ?? ClockFormatOptions.TryParse(BlockStart);
            return new ClockFormatOptions
            {
                Hours24 = bar.Hours24,
                Seconds = own.Seconds || bar.Seconds,
                Weekday = own.Weekday || bar.Weekday,
                Date = own.Date || bar.Date,
                Year = own.Year || bar.Year,
                WeekNumber = own.WeekNumber || bar.WeekNumber
            };
        }

        /// <summary>4341A: the bar's format with the date in it; on a screen without the status panel nothing else shows the date.</summary>
        public static string WithDate(string barFormat)
        {
            ClockFormatOptions bar = Bar(barFormat);
            if (bar.Date || bar.Year) return barFormat;
            bar.Date = true;
            return bar.Compose();
        }

        public static ClockPlaces PlaceOf(ClockPart part, string barFormat, string blockFormat) =>
            Get(Bar(barFormat), part) ? ClockPlaces.Both : Get(Block(barFormat, blockFormat), part) ? ClockPlaces.Block : ClockPlaces.Off;

        /// <summary>The two formats after a choice. A bar format of someone's own is replaced only when the choice
        /// changes what the bar shows.</summary>
        public static (string Bar, string Block) Choose(ClockPart part, ClockPlaces where, string barFormat, string blockFormat)
        {
            ClockFormatOptions bar = Bar(barFormat), block = Block(barFormat, blockFormat);
            string before = bar.Compose();
            Set(bar, part, where == ClockPlaces.Both);
            Set(block, part, where != ClockPlaces.Off);
            // the year belongs to the date: choosing it brings the date along, and no date leaves no year
            foreach (ClockFormatOptions o in new[] { bar, block })
                if (part == ClockPart.Year && o.Year) o.Date = true;
                else if (!o.Date) o.Year = false;
            return (bar.Compose() == before ? barFormat : bar.Compose(), block.Compose());
        }

        private static bool Get(ClockFormatOptions o, ClockPart part) => part switch
        {
            ClockPart.Seconds => o.Seconds,
            ClockPart.Weekday => o.Weekday,
            ClockPart.Date => o.Date,
            ClockPart.Year => o.Year,
            _ => o.WeekNumber
        };

        private static void Set(ClockFormatOptions o, ClockPart part, bool on)
        {
            switch (part)
            {
                case ClockPart.Seconds: o.Seconds = on; break;
                case ClockPart.Weekday: o.Weekday = on; break;
                case ClockPart.Date: o.Date = on; break;
                case ClockPart.Year: o.Year = on; break;
                default: o.WeekNumber = on; break;
            }
        }
    }
}
