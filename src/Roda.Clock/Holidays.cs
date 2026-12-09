using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Clock
{
    /// <summary>Norway's public holidays, computed (1909B): the fixed days plus those that follow Easter.</summary>
    public static class NorwayHolidays
    {
        /// <summary>Easter Sunday (Gregorian), the anonymous Gregorian computus (Meeus/Jones/Butcher).</summary>
        public static DateTime EasterSunday(int year)
        {
            int a = year % 19, b = year / 100, c = year % 100, d = b / 4, e = b % 4;
            int f = (b + 8) / 25, g = (b - f + 1) / 3, h = (19 * a + b - d - g + 15) % 30;
            int i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7, m = (a + 11 * h + 22 * l) / 451;
            int month = (h + l - 7 * m + 114) / 31, day = (h + l - 7 * m + 114) % 31 + 1;
            return new DateTime(year, month, day);
        }

        public static IReadOnlyList<(DateTime Date, string Name)> For(int year)
        {
            DateTime e = EasterSunday(year);
            var list = new List<(DateTime, string)>
            {
                (new DateTime(year, 1, 1), "New Year's Day"),
                (e.AddDays(-3), "Maundy Thursday"),
                (e.AddDays(-2), "Good Friday"),
                (e, "Easter Sunday"),
                (e.AddDays(1), "Easter Monday"),
                (new DateTime(year, 5, 1), "Labour Day"),
                (new DateTime(year, 5, 17), "Constitution Day"),
                (e.AddDays(39), "Ascension Day"),
                (e.AddDays(49), "Whit Sunday"),
                (e.AddDays(50), "Whit Monday"),
                (new DateTime(year, 12, 25), "Christmas Day"),
                (new DateTime(year, 12, 26), "Boxing Day"),
            };
            return list.OrderBy(x => x.Item1).ToList();
        }

        public static string NameOf(DateTime date)
            => For(date.Year).Where(h => h.Date == date.Date).Select(h => h.Name).FirstOrDefault();

        public static bool IsHoliday(DateTime date) => NameOf(date) != null;
    }

    /// <summary>Working days (1913A, 1919B): skips the free weekdays and the public holidays.</summary>
    public sealed class WorkingWeek
    {
        public ISet<DayOfWeek> FreeDays { get; } = new HashSet<DayOfWeek> { DayOfWeek.Saturday, DayOfWeek.Sunday };
        public bool SkipHolidays { get; set; } = true;

        public bool IsWorkingDay(DateTime d)
            => !FreeDays.Contains(d.DayOfWeek) && !(SkipHolidays && NorwayHolidays.IsHoliday(d));

        /// <summary>Working days after <paramref name="from"/> up to and including <paramref name="to"/> (0 when to is not later).</summary>
        public int Between(DateTime from, DateTime to)
        {
            int n = 0;
            for (DateTime d = from.Date.AddDays(1); d <= to.Date; d = d.AddDays(1))
                if (IsWorkingDay(d)) n++;
            return n;
        }

        /// <summary>"FreeDays" setting text: "Sat;Sun" style (first three letters, English).</summary>
        public static WorkingWeek Parse(string freeDays)
        {
            var w = new WorkingWeek();
            if (freeDays == null) return w;
            w.FreeDays.Clear();
            foreach (string part in freeDays.Split(new[] { ';', ',', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                foreach (DayOfWeek day in Enum.GetValues(typeof(DayOfWeek)))
                    if (day.ToString().StartsWith(part.Trim(), StringComparison.OrdinalIgnoreCase) && part.Trim().Length >= 2)
                        w.FreeDays.Add(day);
            return w;
        }
    }
}
