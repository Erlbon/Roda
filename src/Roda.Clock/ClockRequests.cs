using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Roda.Clock
{
    public enum ClockRequestKind { Timer, Stopwatch, Until, Since, OldStyle, NewStyle, Task, Week, Today }

    /// <summary>A clock request typed in the search box (1923B).</summary>
    public sealed class ClockRequest
    {
        public ClockRequestKind Kind { get; set; }
        /// <summary>The answer line shown in the search box's list: English words round dates in Roda's language; the box puts the words in it too.</summary>
        public string Text { get; set; } = "";
        /// <summary>Timer length (Timer).</summary>
        public TimeSpan Duration { get; set; }
        /// <summary>The date asked about (Until, Since) or the Gregorian date (OldStyle, NewStyle).</summary>
        public DateTime Date { get; set; }
        /// <summary>What Enter copies or does: the timer starts; dates copy this text.</summary>
        public string CopyText { get; set; } = "";
        /// <summary>The new task's words (Task).</summary>
        public string TaskText { get; set; } = "";
        /// <summary>The new task's due day, when one was typed at its end (Task).</summary>
        public DateTime? Due { get; set; }
    }

    /// <summary>The clock's requests in the search box (1923B): "timer 25" (minutes; "1:30", "90s", "2h" too),
    /// "stopwatch", "until 24.12", "since 1.1.2026", "25.10.1917 os" (an Old Style date), "7.11.1917 ns" and
    /// "task order printer ink fri" (2551A), "week" and "date" (913).
    /// Dates are day.month[.year]; anything else is not a clock request (null) and the search runs as before.</summary>
    public static class ClockRequests
    {
        private static readonly Regex TimerRx = new Regex(
            @"^(?:timer|countdown)\s+(?:(?<h>\d{1,2}):(?<m>\d{1,2})|(?<n>\d{1,4})\s*(?<u>s|sec|m|min|h|hr|hours?|minutes?|seconds?)?)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex TaskRx = new Regex(@"^task\s+(?<t>\S.*)$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex DateWordRx = new Regex(
            @"^(?<w>until|since|to|from)\s+(?<d>\d{1,2})[./-](?<mo>\d{1,2})(?:[./-](?<y>\d{1,4}))?\.?$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        private static readonly Regex StyleRx = new Regex(
            @"^(?<d>\d{1,2})[./-](?<mo>\d{1,2})[./-](?<y>\d{1,4})\s*(?<s>os|o\.s\.|ns|n\.s\.|julian|gregorian)$",
            RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        // 2882B (13 Dec 2026): Windows tools whose names start with "task ", so plain "task manager" still searches
        // for Task Manager instead of adding a task called "manager" (a leading space still forces a task command).
        private static readonly string[] ReservedTaskPhrases = { "task manager", "task scheduler", "task view", "task host" };

        /// <summary>2882B (13 Dec 2026, replacing 2558A's mandatory leading space): plain-word commands work directly
        /// ("timer 25", "stopwatch", "until 24.12", "task buy milk"); a leading space is still accepted and overrides
        /// reserved Windows names like "task manager".</summary>
        public static ClockRequest ParseTyped(string typed, DateTime now)
        {
            if (string.IsNullOrWhiteSpace(typed)) return null;
            bool forced = char.IsWhiteSpace(typed[0]);
            ClockRequest req = Parse(typed, now);
            if (req == null) return null;
            if (!forced && req.Kind == ClockRequestKind.Task)
            {
                string trimmed = typed.Trim();
                foreach (string reserved in ReservedTaskPhrases)
                {
                    if (trimmed.Equals(reserved, StringComparison.OrdinalIgnoreCase)
                        || trimmed.StartsWith(reserved + " ", StringComparison.OrdinalIgnoreCase))
                        return null;
                }
            }
            return req;
        }

        public static ClockRequest Parse(string query, DateTime now)
        {
            if (string.IsNullOrWhiteSpace(query)) return null;
            string q = query.Trim();

            if (q.Equals("stopwatch", StringComparison.OrdinalIgnoreCase))
                return new ClockRequest { Kind = ClockRequestKind.Stopwatch, Text = "Start the stopwatch in the status panel" };

            // 913 (16 Dec 2026): "week" and "date" answer at once; Enter copies the week number or the date
            string word = q.ToLowerInvariant();
            if (word == "week" || word == "uke")
            {
                int week = IsoWeek.Of(now);
                DateTime monday = now.Date.AddDays(-(((int)now.DayOfWeek + 6) % 7));
                return new ClockRequest
                {
                    Kind = ClockRequestKind.Week, Date = now.Date, CopyText = week.ToString(CultureInfo.InvariantCulture),
                    Text = $"Week {week}: Monday {ClockCalendars.Long(monday)} to Sunday {ClockCalendars.Long(monday.AddDays(6))}"
                };
            }
            if (word == "date" || word == "dato")
            {
                return new ClockRequest
                {
                    Kind = ClockRequestKind.Today, Date = now.Date,
                    CopyText = now.ToString("dd.MM.yyyy", CultureInfo.InvariantCulture),
                    Text = $"{ClockCard.CardTitle(now)}, week {IsoWeek.Of(now)}"
                };
            }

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
                    Text = $"Start a {DurationText(length)} timer in the status panel"
                };
            }

            // 2551A (9 Dec 2026): "task order printer ink fri" adds a task, due the day at its end
            m = TaskRx.Match(q);
            if (m.Success)
            {
                ClockTasks.SplitDue(m.Groups["t"].Value, now, out string taskText, out DateTime? due);
                if (taskText.Length == 0) return null;
                string dueLabel = due == null ? null : due.Value.Date == now.Date ? "today" : ClockTasks.DayLabel(due.Value, now);
                return new ClockRequest
                {
                    Kind = ClockRequestKind.Task, TaskText = taskText, Due = due,
                    Text = dueLabel == null ? $"Add the task: {taskText}" : $"Add the task: {taskText} (due {dueLabel})"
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
                DateTimeFormatInfo names = StatusClock.Culture.DateTimeFormat;
                string weekday = names.GetDayName(g.DayOfWeek);
                var j = HistoricDates.ToJulian(g);
                string text = oldStyle
                    ? $"{d} {names.MonthGenitiveNames[mo - 1]} {y} O.S. = {ClockCalendars.Long(g)} N.S., {weekday} ({dbl})"
                    : $"{ClockCalendars.Long(g)} N.S. = {j.Day} {names.MonthGenitiveNames[j.Month - 1]} {j.Year} O.S., {weekday} ({dbl})";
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

        /// <summary>A timer length in the search box's words (2180A): "25" (minutes), "1:30", "90s", "2h".</summary>
        public static bool TryLength(string text, out TimeSpan length)
        {
            length = TimeSpan.Zero;
            if (string.IsNullOrWhiteSpace(text)) return false;
            ClockRequest r = Parse("timer " + text.Trim(), DateTime.Now);
            if (r == null || r.Kind != ClockRequestKind.Timer) return false;
            length = r.Duration;
            return true;
        }

        private static readonly Regex TimeOfDayRx = new Regex(@"^(?<h>[01]?[0-9]|2[0-3])(?:[:., ]?(?<m>[0-5][0-9]))?$", RegexOptions.CultureInvariant);

        /// <summary>A time of day as people type it: "07:30", "7.30", "7,30" (a Norwegian number pad has a comma), "0730", "730",
        /// and "7" for seven o'clock.</summary>
        public static bool TryTimeOfDay(string text, out TimeSpan time)
        {
            Match m = TimeOfDayRx.Match((text ?? "").Trim());
            time = m.Success ? new TimeSpan(int.Parse(m.Groups["h"].Value), m.Groups["m"].Success ? int.Parse(m.Groups["m"].Value) : 0, 0) : TimeSpan.Zero;
            return m.Success;
        }

        /// <summary>A timer preset (2182B): a length, then an optional name, "25" or "4 Tea" or "1:30 Bread".</summary>
        public static bool TryPreset(string text, out TimeSpan length, out string name)
        {
            name = "";
            length = TimeSpan.Zero;
            string t = (text ?? "").Trim();
            int space = t.IndexOf(' ');
            string first = space < 0 ? t : t.Substring(0, space);
            if (!TryLength(first, out length)) return false;
            name = space < 0 ? "" : t.Substring(space + 1).Trim();
            return true;
        }

        /// <summary>A preset's chip text: "5 min", "Tea 4 min".</summary>
        public static string PresetText(TimeSpan length, string name)
            => string.IsNullOrEmpty(name) ? DurationText(length) : name + " " + DurationText(length);

        /// <summary>The egg timer's kinds, in the order of the settings' three lengths.</summary>
        public static readonly string[] EggKinds = { "Soft", "Medium", "Hard" };

        /// <summary>The egg timer's buttons from the settings' lengths ("6", "8", "10"): the kind and its length,
        /// skipping a kind whose length is missing or wrong. The timer itself is named "Soft egg" and so on.</summary>
        public static List<(string Kind, TimeSpan Length)> Eggs(string[] times)
        {
            var eggs = new List<(string, TimeSpan)>();
            for (int i = 0; i < EggKinds.Length; i++)
                if (times != null && i < times.Length && TryEggLength(times[i], out TimeSpan length))
                    eggs.Add((EggKinds[i], length));
            return eggs;
        }

        private static readonly Regex EggRx = new Regex(@"^(?<m>\d{1,2}):(?<s>[0-5]\d)$", RegexOptions.CultureInvariant);

        /// <summary>An egg's length: minutes ("6"), or minutes and seconds ("6:30" is 6 min 30 s, not 6 hours as in
        /// the timer box), or the timer box's other words ("390s").</summary>
        public static bool TryEggLength(string text, out TimeSpan length)
        {
            Match m = EggRx.Match((text ?? "").Trim());
            if (m.Success)
            {
                length = new TimeSpan(0, int.Parse(m.Groups["m"].Value), int.Parse(m.Groups["s"].Value));
                return length > TimeSpan.Zero;
            }
            return TryLength(text, out length);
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
