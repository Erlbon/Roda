using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Roda.Clock
{
    public enum ClockRequestKind { Timer, Stopwatch, Until, Since, OldStyle, NewStyle }

    /// <summary>A clock request typed in the search box (1923B).</summary>
    public sealed class ClockRequest
    {
        public ClockRequestKind Kind { get; set; }
        /// <summary>The answer line shown in the search box's list.</summary>
        public string Text { get; set; } = "";
        /// <summary>Timer length (Timer).</summary>
        public TimeSpan Duration { get; set; }
        /// <summary>The date asked about (Until, Since) or the Gregorian date (OldStyle, NewStyle).</summary>
        public DateTime Date { get; set; }
        /// <summary>What Enter copies or does: the timer starts; dates copy this text.</summary>
        public string CopyText { get; set; } = "";
    }

    /// <summary>The clock's requests in the search box (1923B): "timer 25" (minutes; "1:30", "90s", "2h" too),
    /// "stopwatch", "until 24.12", "since 1.1.2026", "25.10.1917 os" (an Old Style date) and "7.11.1917 ns".
    /// Dates are day.month[.year]; anything else is not a clock request (null) and the search runs as before.</summary>
    public static class ClockRequests
    {
        private static readonly Regex TimerRx = new Regex(
            @"^(?:timer|countdown)\s+(?:(?<h>\d{1,2}):(?<m>\d{1,2})|(?<n>\d{1,4})\s*(?<u>s|sec|m|min|h|hr|hours?|minutes?|seconds?)?)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex DateWordRx = new Regex(
            @"^(?<w>until|since|to|from)\s+(?<d>\d{1,2})[./-](?<mo>\d{1,2})(?:[./-](?<y>\d{1,4}))?\.?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex StyleRx = new Regex(
            @"^(?<d>\d{1,2})[./-](?<mo>\d{1,2})[./-](?<y>\d{1,4})\s*(?<s>os|o\.s\.|ns|n\.s\.|julian|gregorian)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        public static ClockRequest Parse(string query, DateTime now)
        {
            if (string.IsNullOrWhiteSpace(query)) return null;
            string q = query.Trim();

            if (q.Equals("stopwatch", StringComparison.OrdinalIgnoreCase))
                return new ClockRequest { Kind = ClockRequestKind.Stopwatch, Text = "Start the stopwatch in the action centre" };

            Match m = TimerRx.Match(q);
            if (m.Success)
            {
                TimeSpan length;
                if (m.Groups["h"].Success)
                    length = new TimeSpan(int.Parse(m.Groups["h"].Value), int.Parse(m.Groups["m"].Value), 0);
                else
                {
                    int n = int.Parse(m.Groups["n"].Value);
                    string u = m.Groups["u"].Success ? m.Groups["u"].Value.ToLowerInvariant() : "m";
                    length = u.StartsWith("s") ? TimeSpan.FromSeconds(n) : u.StartsWith("h") ? TimeSpan.FromHours(n) : TimeSpan.FromMinutes(n);
                }
                if (length <= TimeSpan.Zero || length > TimeSpan.FromDays(1)) return null;
                return new ClockRequest
                {
                    Kind = ClockRequestKind.Timer, Duration = length,
                    Text = $"Start a {DurationText(length)} timer in the action centre"
                };
            }

            m = DateWordRx.Match(q);
            if (m.Success)
            {
                bool until = m.Groups["w"].Value.Equals("until", StringComparison.OrdinalIgnoreCase)
                             || m.Groups["w"].Value.Equals("to", StringComparison.OrdinalIgnoreCase);
                if (!TryDate(m, now, until, out DateTime date)) return null;
                int days = Math.Abs((date - now.Date).Days);
                string dayWord = days == 1 ? "1 day" : $"{days} days";
                string text = until
                    ? (date >= now.Date ? $"{dayWord} until {ClockCalendars.Long(date)}" : $"{ClockCalendars.Long(date)} was {dayWord} ago")
                    : (date <= now.Date ? $"{dayWord} since {ClockCalendars.Long(date)}" : $"{ClockCalendars.Long(date)} is in {dayWord}");
                int weeks = days / 7;
                if (weeks > 0) text += $" ({weeks} weeks {days % 7} days)";
                return new ClockRequest { Kind = until ? ClockRequestKind.Until : ClockRequestKind.Since, Date = date, Text = text, CopyText = text };
            }

            m = StyleRx.Match(q);
            if (m.Success)
            {
                int d = int.Parse(m.Groups["d"].Value), mo = int.Parse(m.Groups["mo"].Value), y = int.Parse(m.Groups["y"].Value);
                string s = m.Groups["s"].Value.ToLowerInvariant();
                bool oldStyle = s.StartsWith("o") || s == "julian";
                DateTime g;
                if (oldStyle)
                {
                    if (!HistoricDates.TryFromJulian(y, mo, d, out g)) return null;
                }
                else
                {
                    try { g = new DateTime(y, mo, d); }
                    catch (ArgumentException) { return null; }
                }
                string dbl = HistoricDates.DoubleDate(g);
                string weekday = g.DayOfWeek.ToString();
                var j = HistoricDates.ToJulian(g);
                string text = oldStyle
                    ? $"{d} {ClockCalendars.GregorianMonth(mo)} {y} O.S. = {ClockCalendars.Long(g)} N.S., {weekday} ({dbl})"
                    : $"{ClockCalendars.Long(g)} N.S. = {j.Day} {ClockCalendars.GregorianMonth(j.Month)} {j.Year} O.S., {weekday} ({dbl})";
                return new ClockRequest { Kind = oldStyle ? ClockRequestKind.OldStyle : ClockRequestKind.NewStyle, Date = g, Text = text, CopyText = dbl };
            }
            return null;
        }

        private static bool TryDate(Match m, DateTime now, bool forward, out DateTime date)
        {
            date = default;
            int d = int.Parse(m.Groups["d"].Value), mo = int.Parse(m.Groups["mo"].Value);
            try
            {
                if (m.Groups["y"].Success)
                {
                    int y = int.Parse(m.Groups["y"].Value);
                    if (m.Groups["y"].Value.Length <= 2) y += 2000;
                    date = new DateTime(y, mo, d);
                    return true;
                }
                // no year: the next one ahead for "until", the last one passed for "since"
                date = new DateTime(now.Year, mo, d);
                if (forward && date < now.Date) date = date.AddYears(1);
                if (!forward && date > now.Date) date = date.AddYears(-1);
                return true;
            }
            catch (ArgumentOutOfRangeException)
            {
                return false;
            }
        }

        /// <summary>"25 min", "1 h 30 min", "90 s".</summary>
        public static string DurationText(TimeSpan t)
        {
            if (t.TotalMinutes < 1) return $"{(int)t.TotalSeconds} s";
            int h = (int)t.TotalHours, min = t.Minutes, s = t.Seconds;
            string text = h > 0 ? (min > 0 ? $"{h} h {min} min" : $"{h} h") : $"{min} min";
            return s > 0 ? text + $" {s} s" : text;
        }
    }
}
