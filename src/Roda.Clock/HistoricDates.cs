using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Roda.Clock
{
    /// <summary>When a country left the Julian calendar for the Gregorian: the last Julian (Old Style) day and the first
    /// Gregorian (New Style) day, which followed it directly.</summary>
    public sealed class SwitchOver
    {
        public SwitchOver(string country, int julianYear, int julianMonth, int julianDay, int year, int month, int day)
        {
            Country = country;
            LastJulian = (julianYear, julianMonth, julianDay);
            FirstGregorian = new DateTime(year, month, day);
        }

        public string Country { get; }
        public (int Year, int Month, int Day) LastJulian { get; }
        public DateTime FirstGregorian { get; }

        /// <summary>How many day numbers were left out at the switch (10 in 1582 and 1700, 11 in 1752, 13 after 1900).</summary>
        public int DaysLeftOut => (FirstGregorian - new DateTime(LastJulian.Year, LastJulian.Month, LastJulian.Day)).Days - 1;

        /// <summary>The calendar in civil use there on the day (a Gregorian DateTime): "Julian" before the switch.</summary>
        public string CivilCalendarOn(DateTime gregorian) => gregorian.Date < FirstGregorian ? "Julian" : "Gregorian";

        public string SwitchText
            => $"{LastJulian.Day} {ClockCalendars.GregorianMonth(LastJulian.Month)} {LastJulian.Year} (Old Style) was followed by "
               + $"{FirstGregorian.Day} {ClockCalendars.GregorianMonth(FirstGregorian.Month)} {FirstGregorian.Year} (New Style)";
    }

    /// <summary>The historian's help in the converter (1920B): the double date, the switch-over table, the 25 March year
    /// start and the proleptic warning. Roda's own table (6 Dec 2026); civil use only, not church use.</summary>
    public static class HistoricDates
    {
        private static readonly JulianCalendar Julian = new JulianCalendar();

        /// <summary>The first day of the Gregorian calendar anywhere (Rome, 15 October 1582).</summary>
        public static readonly DateTime GregorianStart = new DateTime(1582, 10, 15);

        public static readonly IReadOnlyList<SwitchOver> Table = new List<SwitchOver>
        {
            new SwitchOver("Italy, Spain, Portugal, Poland", 1582, 10, 4, 1582, 10, 15),
            new SwitchOver("France", 1582, 12, 9, 1582, 12, 20),
            new SwitchOver("Norway and Denmark", 1700, 2, 18, 1700, 3, 1),
            new SwitchOver("Protestant German states", 1700, 2, 18, 1700, 3, 1),
            new SwitchOver("Britain and its colonies", 1752, 9, 2, 1752, 9, 14),
            new SwitchOver("Sweden and Finland", 1753, 2, 17, 1753, 3, 1),
            new SwitchOver("Bulgaria", 1916, 3, 31, 1916, 4, 14),
            new SwitchOver("Russia", 1918, 1, 31, 1918, 2, 14),
            new SwitchOver("Serbia (Yugoslavia)", 1919, 1, 14, 1919, 1, 28),
            new SwitchOver("Romania", 1919, 3, 31, 1919, 4, 14),
            new SwitchOver("Greece", 1923, 2, 15, 1923, 3, 1),
        };

        /// <summary>The Julian (Old Style) parts of a Gregorian DateTime.</summary>
        public static (int Year, int Month, int Day) ToJulian(DateTime gregorian)
            => (Julian.GetYear(gregorian), Julian.GetMonth(gregorian), Julian.GetDayOfMonth(gregorian));

        /// <summary>The Gregorian DateTime for a Julian (Old Style) date; false when it is not a Julian date.</summary>
        public static bool TryFromJulian(int year, int month, int day, out DateTime gregorian)
        {
            gregorian = default;
            try
            {
                gregorian = Julian.ToDateTime(year, month, day, 0, 0, 0, 0);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>The double date to copy: "25 October / 7 November 1917", "1 / 14 March 1917",
        /// "21 December 1700 / 1 January 1701".</summary>
        public static string DoubleDate(DateTime gregorian)
        {
            var j = ToJulian(gregorian);
            DateTime g = gregorian.Date;
            string[] names = StatusClock.Culture.DateTimeFormat.MonthGenitiveNames;
            string jm = names[j.Month - 1], gm = names[g.Month - 1];
            if (j.Year != g.Year) return $"{j.Day} {jm} {j.Year} / {g.Day} {gm} {g.Year}";
            if (j.Month != g.Month) return $"{j.Day} {jm} / {g.Day} {gm} {g.Year}";
            return $"{j.Day} / {g.Day} {gm} {g.Year}";
        }

        /// <summary>Britain and its colonies began the year on 25 March until 1752 (the last such year was 1751): a Julian
        /// date from 1 January to 24 March is written with both years, "1720/21". Null when it does not apply.</summary>
        public static string EnglishYear(int julianYear, int julianMonth, int julianDay)
        {
            if (julianYear > 1751 || julianYear < 2) return null;
            if (julianMonth > 3 || (julianMonth == 3 && julianDay >= 25)) return null;
            int old = julianYear - 1;
            string second = julianYear % 100 == 0 ? julianYear.ToString(CultureInfo.InvariantCulture) : (julianYear % 100).ToString("00");
            return $"{old}/{second}";
        }

        /// <summary>True for a Gregorian date before 15 October 1582: counted back (proleptic), used nowhere at the time.</summary>
        public static bool IsProleptic(DateTime gregorian) => gregorian.Date < GregorianStart;

        /// <summary>The warnings shown under the converter for one day: proleptic, the 25 March year start, and the switch
        /// in any country within a month of the day (the left-out days).</summary>
        public static IReadOnlyList<string> Warnings(DateTime gregorian)
        {
            var list = new List<string>();
            if (IsProleptic(gregorian))
                list.Add("Before 15 October 1582 the Gregorian calendar was used nowhere: this Gregorian date is counted back (proleptic).");

            var j = ToJulian(gregorian);
            string english = EnglishYear(j.Year, j.Month, j.Day);
            if (english != null)
                list.Add($"In Britain and its colonies the year began on 25 March until 1752: this day was written in {english}.");

            foreach (SwitchOver s in Table)
            {
                if (Math.Abs((gregorian.Date - s.FirstGregorian).TotalDays) <= 31)
                    list.Add($"{s.Country}: {s.SwitchText}; {s.DaysLeftOut} day numbers were left out.");
            }
            return list;
        }
    }
}
