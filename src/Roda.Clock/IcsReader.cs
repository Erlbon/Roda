using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Roda.Clock
{
    /// <summary>One event of an .ics file: all-day (dates only) or dated (local times).</summary>
    public sealed class IcsEvent
    {
        public string Summary { get; set; } = "";
        public DateTime Start { get; set; }
        /// <summary>Exclusive end, as in the file; for an all-day event the day after the last day.</summary>
        public DateTime End { get; set; }
        public bool AllDay { get; set; }

        /// <summary>True when the event touches the given day.</summary>
        public bool IsOn(DateTime day)
        {
            DateTime d = day.Date, next = d.AddDays(1);
            if (AllDay) return d >= Start.Date && d < (End > Start ? End.Date : Start.Date.AddDays(1));
            DateTime end = End > Start ? End : Start;
            return Start < next && (end > d || Start >= d);
        }
    }

    /// <summary>A tiny read-only .ics reader (1909B): VEVENT with DTSTART, DTEND and SUMMARY, all-day (VALUE=DATE) and
    /// dated (UTC "Z", floating, or TZID= a Windows or IANA zone .NET knows; otherwise taken as local). Folded lines are
    /// joined. Repeating events (RRULE) are read as their first occurrence only; nothing is ever written.</summary>
    public static class IcsReader
    {
        public static List<IcsEvent> Parse(string text)
        {
            var events = new List<IcsEvent>();
            if (string.IsNullOrEmpty(text)) return events;

            IcsEvent current = null;
            bool hasEnd = false;
            foreach (string line in Unfold(text))
            {
                if (line.Equals("BEGIN:VEVENT", StringComparison.OrdinalIgnoreCase))
                {
                    current = new IcsEvent();
                    hasEnd = false;
                    continue;
                }
                if (line.Equals("END:VEVENT", StringComparison.OrdinalIgnoreCase))
                {
                    if (current != null && current.Start != default)
                    {
                        if (!hasEnd) current.End = current.AllDay ? current.Start.AddDays(1) : current.Start;
                        events.Add(current);
                    }
                    current = null;
                    continue;
                }
                if (current == null) continue;

                int colon = line.IndexOf(':');
                if (colon <= 0) continue;
                string head = line.Substring(0, colon), value = line.Substring(colon + 1);
                string[] parts = head.Split(';');
                string name = parts[0].ToUpperInvariant();
                switch (name)
                {
                    case "SUMMARY":
                        current.Summary = Unescape(value);
                        break;
                    case "DTSTART":
                        if (TryDate(parts, value, out DateTime s, out bool allDay))
                        {
                            current.Start = s;
                            current.AllDay = allDay;
                        }
                        break;
                    case "DTEND":
                        if (TryDate(parts, value, out DateTime e, out _))
                        {
                            current.End = e;
                            hasEnd = true;
                        }
                        break;
                }
            }
            return events;
        }

        /// <summary>Joins folded lines: a line break followed by a space or a tab continues the line before.</summary>
        public static IEnumerable<string> Unfold(string text)
        {
            var sb = new StringBuilder();
            string[] lines = text.Replace("\r\n", "\n").Replace('\r', '\n').Split('\n');
            foreach (string raw in lines)
            {
                if (raw.Length > 0 && (raw[0] == ' ' || raw[0] == '\t'))
                {
                    sb.Append(raw, 1, raw.Length - 1);
                    continue;
                }
                if (sb.Length > 0) yield return sb.ToString();
                sb.Clear();
                sb.Append(raw);
            }
            if (sb.Length > 0) yield return sb.ToString();
        }

        private static string Unescape(string v)
        {
            var sb = new StringBuilder(v.Length);
            for (int i = 0; i < v.Length; i++)
            {
                char c = v[i];
                if (c == '\\' && i + 1 < v.Length)
                {
                    char n = v[++i];
                    sb.Append(n == 'n' || n == 'N' ? ' ' : n);
                }
                else sb.Append(c);
            }
            return sb.ToString().Trim();
        }

        private static bool TryDate(string[] parts, string value, out DateTime result, out bool allDay)
        {
            value = value.Trim();
            allDay = parts.Any(p => p.Equals("VALUE=DATE", StringComparison.OrdinalIgnoreCase)) || value.Length == 8;
            if (allDay)
                return DateTime.TryParseExact(value.Substring(0, Math.Min(8, value.Length)), "yyyyMMdd",
                    CultureInfo.InvariantCulture, DateTimeStyles.None, out result);

            bool utc = value.EndsWith("Z", StringComparison.OrdinalIgnoreCase);
            string v = utc ? value.Substring(0, value.Length - 1) : value;
            if (!DateTime.TryParseExact(v, new[] { "yyyyMMdd'T'HHmmss", "yyyyMMdd'T'HHmm" }, CultureInfo.InvariantCulture,
                    DateTimeStyles.None, out result))
                return false;

            if (utc)
            {
                result = DateTime.SpecifyKind(result, DateTimeKind.Utc).ToLocalTime();
                result = DateTime.SpecifyKind(result, DateTimeKind.Unspecified);
                return true;
            }
            string tzid = parts.Where(p => p.StartsWith("TZID=", StringComparison.OrdinalIgnoreCase))
                               .Select(p => p.Substring(5).Trim('"')).FirstOrDefault();
            if (tzid != null)
            {
                try
                {
                    TimeZoneInfo zone = TimeZoneInfo.FindSystemTimeZoneById(tzid);
                    result = TimeZoneInfo.ConvertTime(DateTime.SpecifyKind(result, DateTimeKind.Unspecified), zone, TimeZoneInfo.Local);
                    result = DateTime.SpecifyKind(result, DateTimeKind.Unspecified);
                }
                catch (Exception)
                {
                    // an unknown zone: keep the wall time as written
                }
            }
            return true;
        }
    }
}
