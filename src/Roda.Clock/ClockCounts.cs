using System;
using System.Collections.Generic;
using System.Globalization;

namespace Roda.Clock
{
    /// <summary>Where a face, a count or the other calendar shows (1915B): off, on the bar, or a line in the box.</summary>
    public enum ClockPlace { Off, Bar, Box }

    /// <summary>How a count is counted (1919B): days, days-hours-minutes near the end, or working days.</summary>
    public enum CountMode { Days, Near, Working }

    /// <summary>A named count-down or count-up (1919B). Setting line: "name|yyyy-MM-ddTHH:mm|yearly|mode|place".
    /// The date may be "yyyy-MM-dd" (no time = midnight). "yearly" is 1/0 (or yearly/empty).</summary>
    public sealed class ClockCount
    {
        public string Name { get; set; } = "";
        public DateTime Moment { get; set; }
        public bool HasTime { get; set; }
        public bool Yearly { get; set; }
        public CountMode Mode { get; set; } = CountMode.Days;
        public ClockPlace Place { get; set; } = ClockPlace.Box;

        public static ClockCount Parse(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return null;
            string[] p = line.Split('|');
            if (p.Length < 2) return null;
            var c = new ClockCount { Name = p[0].Trim() };
            string d = p[1].Trim();
            if (DateTime.TryParseExact(d, "yyyy-MM-dd'T'HH:mm", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime dt))
            {
                c.Moment = dt;
                c.HasTime = true;
            }
            else if (DateTime.TryParseExact(d, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out dt))
                c.Moment = dt;
            else
                return null;
            if (p.Length > 2) c.Yearly = p[2].Trim() == "1" || p[2].Trim().Equals("yearly", StringComparison.OrdinalIgnoreCase)
                                         || p[2].Trim().Equals("true", StringComparison.OrdinalIgnoreCase);
            if (p.Length > 3 && Enum.TryParse(p[3].Trim(), true, out CountMode m)) c.Mode = m;
            if (p.Length > 4 && Enum.TryParse(p[4].Trim(), true, out ClockPlace pl)) c.Place = pl;
            return c;
        }

        public override string ToString()
            => string.Join("|", Name.Replace("|", "/"),
                Moment.ToString(HasTime ? "yyyy-MM-dd'T'HH:mm" : "yyyy-MM-dd", CultureInfo.InvariantCulture),
                Yearly ? "1" : "0", Mode, Place);

        /// <summary>The moment counted against: the set date, or for "every year" the next one from <paramref name="now"/>
        /// (today's still counts until it has passed, so the day itself reads "today").</summary>
        public DateTime Target(DateTime now)
        {
            if (!Yearly) return Moment;
            for (int y = now.Year; y <= now.Year + 1; y++)
            {
                DateTime t = OnYear(y);
                if (HasTime ? t >= now : t >= now.Date) return t;
            }
            return OnYear(now.Year + 1);
        }

        private DateTime OnYear(int year)
        {
            int day = Math.Min(Moment.Day, DateTime.DaysInMonth(year, Moment.Month));   // 29 Feb -> 28 Feb
            return new DateTime(year, Moment.Month, day, Moment.Hour, Moment.Minute, 0);
        }

        /// <summary>True while counting down (the target is ahead), false when counting up from a past date.</summary>
        public bool IsCountDown(DateTime now) => HasTime ? Target(now) > now : Target(now).Date >= now.Date;

        /// <summary>The line shown in the box or on the bar: "Christmas: 18 days", "Deadline: 2 d 4 h 10 min",
        /// "Holiday: 12 working days", "Since moving: 340 days". Today reads "today".</summary>
        public string Describe(DateTime now, WorkingWeek week = null)
            => (string.IsNullOrEmpty(Name) ? "" : Name + ": ") + Value(now, week);

        /// <summary>The count's words without its name: "18 days", "2 d 4 h 10 min", "today" (10 Dec 2026, 2637B: the
        /// action centre's Counts tab shows the name beside them).</summary>
        public string Value(DateTime now, WorkingWeek week = null)
        {
            DateTime target = Target(now);
            bool down = IsCountDown(now);
            if (!HasTime && target.Date == now.Date) return "today";

            switch (Mode)
            {
                case CountMode.Working:
                {
                    var w = week ?? new WorkingWeek();
                    int n = down ? w.Between(now, target) : w.Between(target, now);
                    return Plural(n, "working day") + (down ? "" : " since");
                }
                case CountMode.Near:
                {
                    TimeSpan span = down ? target - now : now - target;
                    if (span.TotalDays < 7)
                    {
                        if (span < TimeSpan.Zero) span = TimeSpan.Zero;
                        string text = span.Days > 0
                            ? $"{span.Days} d {span.Hours} h {span.Minutes} min"
                            : span.Hours > 0 ? $"{span.Hours} h {span.Minutes} min" : $"{span.Minutes} min";
                        return text + (down ? "" : " since");
                    }
                    goto default;
                }
                default:
                {
                    int days = Math.Abs((target.Date - now.Date).Days);
                    return Plural(days, "day") + (down ? "" : " since");
                }
            }
        }

        private static string Plural(int n, string word) => n == 1 ? $"1 {word}" : $"{n} {word}s";
    }
}
