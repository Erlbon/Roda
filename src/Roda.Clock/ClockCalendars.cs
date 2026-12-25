using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Roda.Clock
{
    /// <summary>A date's parts in one calendar; Era only matters for the Japanese calendar.</summary>
    public sealed class CalendarDate
    {
        public int Era { get; set; }
        public int Year { get; set; }
        public int Month { get; set; }
        public int Day { get; set; }
    }

    /// <summary>One calendar the clock and the converter know (1918C, 1920B): .NET's own calendars plus names.</summary>
    public sealed class ClockCalendar
    {
        internal ClockCalendar(string id, string name, string tag, Calendar calendar)
        {
            Id = id;
            Name = name;
            Tag = tag;
            Calendar = calendar;
        }

        /// <summary>The setting value (ClockOtherCalendar), "Julian", "Hebrew", ...</summary>
        public string Id { get; }
        /// <summary>Shown in lists and the box: "Julian (Old Style)".</summary>
        public string Name { get; }
        /// <summary>The short mark on the bar and after a year: "O.S.", "AH", "AM".</summary>
        public string Tag { get; }
        public Calendar Calendar { get; }

        public DateTime Min => Calendar.MinSupportedDateTime;
        public DateTime Max => Calendar.MaxSupportedDateTime;
        public bool InRange(DateTime gregorian) => gregorian.Date >= Min.Date && gregorian.Date <= Max.Date;

        public bool IsLunisolar => Calendar is EastAsianLunisolarCalendar;
    }

    /// <summary>The calendars, conversions and their names (1918C, 1920B). Gregorian dates are DateTime (proleptic before
    /// 15 October 1582, as .NET counts them).</summary>
    public static class ClockCalendars
    {
        private static readonly string[] GregorianMonths =
            { "January", "February", "March", "April", "May", "June", "July", "August", "September", "October", "November", "December" };

        private static readonly string[] HijriMonths =
        {
            "Muharram", "Safar", "Rabi' al-awwal", "Rabi' al-thani", "Jumada al-ula", "Jumada al-akhirah", "Rajab", "Sha'ban",
            "Ramadan", "Shawwal", "Dhu al-Qi'dah", "Dhu al-Hijjah"
        };

        private static readonly string[] HebrewMonths =
            { "Tishrei", "Cheshvan", "Kislev", "Tevet", "Shevat", "Adar", "Nisan", "Iyar", "Sivan", "Tammuz", "Av", "Elul" };

        private static readonly string[] HebrewLeapMonths =
            { "Tishrei", "Cheshvan", "Kislev", "Tevet", "Shevat", "Adar I", "Adar II", "Nisan", "Iyar", "Sivan", "Tammuz", "Av", "Elul" };

        private static readonly string[] PersianMonths =
        {
            "Farvardin", "Ordibehesht", "Khordad", "Tir", "Mordad", "Shahrivar", "Mehr", "Aban", "Azar", "Dey", "Bahman", "Esfand"
        };

        private static readonly string[] JapaneseEras = { "", "Meiji", "Taisho", "Showa", "Heisei", "Reiwa" };

        private static readonly string[] ChineseStems = { "Jia", "Yi", "Bing", "Ding", "Wu", "Ji", "Geng", "Xin", "Ren", "Gui" };
        private static readonly string[] ChineseBranches = { "Zi", "Chou", "Yin", "Mao", "Chen", "Si", "Wu", "Wei", "Shen", "You", "Xu", "Hai" };
        private static readonly string[] KoreanStems = { "Gap", "Eul", "Byeong", "Jeong", "Mu", "Gi", "Gyeong", "Sin", "Im", "Gye" };
        private static readonly string[] KoreanBranches = { "Ja", "Chuk", "In", "Myo", "Jin", "Sa", "O", "Mi", "Sin", "Yu", "Sul", "Hae" };
        private static readonly string[] Animals = { "Rat", "Ox", "Tiger", "Rabbit", "Dragon", "Snake", "Horse", "Goat", "Monkey", "Rooster", "Dog", "Pig" };

        public static readonly IReadOnlyList<ClockCalendar> All = new List<ClockCalendar>
        {
            new ClockCalendar("Gregorian", "Gregorian (New Style)", "N.S.", new GregorianCalendar()),
            new ClockCalendar("Julian", "Julian (Old Style)", "O.S.", new JulianCalendar()),
            new ClockCalendar("Hijri", "Hijri (tabular)", "AH", new HijriCalendar()),
            new ClockCalendar("UmAlQura", "Hijri (Umm al-Qura)", "AH", new UmAlQuraCalendar()),
            new ClockCalendar("Hebrew", "Hebrew", "AM", new HebrewCalendar()),
            new ClockCalendar("Persian", "Persian (Solar Hijri)", "SH", new PersianCalendar()),
            new ClockCalendar("Japanese", "Japanese era", "", new JapaneseCalendar()),
            new ClockCalendar("Chinese", "Chinese lunisolar", "", new ChineseLunisolarCalendar()),
            new ClockCalendar("Korean", "Korean lunisolar", "", new KoreanLunisolarCalendar()),
            new ClockCalendar("ThaiBuddhist", "Thai Buddhist", "BE", new ThaiBuddhistCalendar()),
        };

        public static ClockCalendar Get(string id)
            => All.FirstOrDefault(c => c.Id.Equals(id ?? "", StringComparison.OrdinalIgnoreCase));

        public static string GregorianMonth(int month) => GregorianMonths[month - 1];

        /// <summary>The parts of a Gregorian date in the calendar, or null outside its range.</summary>
        public static CalendarDate Parts(ClockCalendar c, DateTime gregorian)
        {
            if (c == null || !c.InRange(gregorian)) return null;
            Calendar cal = c.Calendar;
            DateTime d = gregorian.Date;
            return new CalendarDate { Era = cal.GetEra(d), Year = cal.GetYear(d), Month = cal.GetMonth(d), Day = cal.GetDayOfMonth(d) };
        }

        /// <summary>The month names of a year in the calendar, in the calendar's own month order (13 in a Hebrew leap year
        /// or a lunisolar year with a leap month).</summary>
        public static IReadOnlyList<string> MonthNames(ClockCalendar c, int year, int era = 0)
        {
            Calendar cal = c.Calendar;
            switch (c.Id)
            {
                case "Hijri":
                case "UmAlQura":
                    return HijriMonths;
                case "Hebrew":
                    return SafeLeap(cal, year, era) ? HebrewLeapMonths : HebrewMonths;
                case "Persian":
                    return PersianMonths;
                case "Chinese":
                case "Korean":
                {
                    int leap = SafeLeapMonth(cal, year, era);
                    var names = new List<string>();
                    int count = leap > 0 ? 13 : 12;
                    for (int m = 1; m <= count; m++) names.Add(LunisolarMonth(m, leap));
                    return names;
                }
                default:
                    return GregorianMonths;
            }
        }

        private static bool SafeLeap(Calendar cal, int year, int era)
        {
            try { return cal.IsLeapYear(year, era); }
            catch (ArgumentException) { return false; }
        }

        private static int SafeLeapMonth(Calendar cal, int year, int era)
        {
            try { return cal.GetLeapMonth(year, era); }
            catch (ArgumentException) { return 0; }
        }

        private static string LunisolarMonth(int m, int leap)
        {
            if (leap > 0 && m == leap) return $"Leap month {m - 1}";
            return $"Month {(leap > 0 && m > leap ? m - 1 : m)}";
        }

        /// <summary>The date in the calendar as text: long "23 November 2026 Julian (Old Style)"-style parts without the
        /// calendar's name ("23 November 2026"), or short for the bar ("23 Nov O.S."). Null outside the range.</summary>
        public static string Format(ClockCalendar c, DateTime gregorian, bool shortForm = false)
        {
            CalendarDate p = Parts(c, gregorian);
            if (p == null) return null;
            Calendar cal = c.Calendar;
            string month = MonthNames(c, p.Year, p.Era)[p.Month - 1];
            switch (c.Id)
            {
                case "Japanese":
                {
                    string era = p.Era >= 1 && p.Era < JapaneseEras.Length ? JapaneseEras[p.Era] : "Era " + p.Era;
                    return shortForm ? $"{p.Day} {Abbrev(month)} {era} {p.Year}" : $"{p.Day} {month} {era} {p.Year}";
                }
                case "Chinese":
                case "Korean":
                {
                    var lunar = (EastAsianLunisolarCalendar)cal;
                    int sexagenary = lunar.GetSexagenaryYear(gregorian.Date);
                    int stem = lunar.GetCelestialStem(sexagenary) - 1, branch = lunar.GetTerrestrialBranch(sexagenary) - 1;
                    bool korean = c.Id == "Korean";
                    string yearName = (korean ? KoreanStems : ChineseStems)[stem] + "-"
                                      + (korean ? KoreanBranches : ChineseBranches)[branch].ToLowerInvariant();
                    return shortForm
                        ? $"{month.ToLowerInvariant()}, day {p.Day}"
                        : $"day {p.Day} of {month.ToLowerInvariant()}, {yearName} year ({Animals[branch]})";
                }
                default:
                {
                    string tag = string.IsNullOrEmpty(c.Tag) || c.Id == "Gregorian" || c.Id == "Julian" ? "" : " " + c.Tag;
                    if (shortForm) return $"{p.Day} {Abbrev(month)} {c.Tag}".TrimEnd();
                    return $"{p.Day} {month} {p.Year}{tag}";
                }
            }
        }

        private static string Abbrev(string month) => month.Length <= 4 ? month : month.Substring(0, 3);

        /// <summary>The Gregorian date for parts typed in the calendar; false when they are not a date there or fall outside
        /// .NET's range.</summary>
        public static bool TryToGregorian(ClockCalendar c, int year, int month, int day, out DateTime gregorian, int era = 0)
        {
            gregorian = default;
            try
            {
                gregorian = c.Calendar.ToDateTime(year, month, day, 0, 0, 0, 0, era == 0 ? Calendar.CurrentEra : era);
                return true;
            }
            catch (ArgumentException)
            {
                return false;
            }
        }

        /// <summary>The range shown on a greyed calendar: "1 January 1583 to 29 September 2239".</summary>
        public static string RangeText(ClockCalendar c)
        {
            DateTime min = c.Min, max = c.Max;
            string Long(DateTime d) => $"{d.Day} {GregorianMonths[d.Month - 1]} {d.Year}";
            return $"{Long(min)} to {Long(max)}";
        }

        /// <summary>A Gregorian date in words, "7 November 1917", in Roda's language.</summary>
        public static string Long(DateTime d) => d.ToString("d MMMM yyyy", StatusClock.Culture);
    }
}
