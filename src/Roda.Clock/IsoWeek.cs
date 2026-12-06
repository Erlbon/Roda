using System;
using System.Globalization;
using System.Text;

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

        public string Compose()
        {
            var parts = new System.Collections.Generic.List<string>();
            if (WeekNumber) parts.Add("'w'W");
            if (Weekday) parts.Add("ddd");
            if (Date) parts.Add("d MMM");
            string time = Hours24 ? "HH:mm" : "h:mm";
            if (Seconds) time += ":ss";
            if (!Hours24) time += " tt";
            parts.Add(time);
            return string.Join(" ", parts);
        }

        /// <summary>Reads ticks back from a format this class made; null when the string is someone's own (Custom).</summary>
        public static ClockFormatOptions TryParse(string format)
        {
            foreach (bool h in new[] { true, false })
            foreach (bool s in new[] { false, true })
            foreach (bool d in new[] { true, false })
            foreach (bool dt in new[] { false, true })
            foreach (bool w in new[] { false, true })
            {
                var o = new ClockFormatOptions { Hours24 = h, Seconds = s, Weekday = d, Date = dt, WeekNumber = w };
                if (o.Compose() == format) return o;
            }
            return null;
        }
    }
}
