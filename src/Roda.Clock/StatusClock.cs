using System;
using System.Globalization;

namespace Roda.Clock
{
    /// <summary>What the status panel's big clock shows (2548C, 9 Dec 2026), a choice in Settings, Clock.</summary>
    public enum BigClockLook
    {
        FaceAndDigits,   // the start value
        FaceOnly,
        DigitsOnly
    }

    /// <summary>The look of the big clock's round face (9 Dec 2026): Plain follows the theme; Dress and Commander keep
    /// their own colours (2557A).</summary>
    public enum BigClockFace
    {
        Plain,
        Dress,
        Commander,
        Skeleton   // the movement shows through a cut-out dial (9 Dec 2026; rates in Movement)
    }

    /// <summary>What the status panel's block shows (2547A); the corner signs flip it and it is remembered. The task
    /// list is the third state (2549B).</summary>
    public enum StatusBlockView
    {
        Month,
        Clock,
        Tasks
    }

    /// <summary>Roda addition (9 Dec 2026, 2546A-2548C): the words and angles of the status panel's block with the big
    /// clock and the month view. No WPF here, so it can be tested.</summary>
    public static class StatusClock
    {
        private static readonly CultureInfo En = CultureInfo.InvariantCulture;

        /// <summary>The saved look; anything unknown is the start value, round face and digits.</summary>
        public static BigClockLook ParseLook(string saved)
            => Enum.TryParse(saved, true, out BigClockLook look) && Enum.IsDefined(typeof(BigClockLook), look) ? look : BigClockLook.FaceAndDigits;

        /// <summary>The saved face (2554A-2557A): anything unknown is Plain.</summary>
        public static BigClockFace ParseFace(string saved)
            => Enum.TryParse(saved, true, out BigClockFace face) && Enum.IsDefined(typeof(BigClockFace), face) ? face : BigClockFace.Plain;

        /// <summary>The saved Commander dial (2556C): Black, Green, Blue or Cream; anything unknown is Black.</summary>
        public static string ParseDial(string saved)
        {
            foreach (string name in CommanderDials)
                if (string.Equals(name, saved, StringComparison.OrdinalIgnoreCase)) return name;
            return CommanderDials[0];
        }

        public static readonly string[] CommanderDials = { "Black", "Green", "Blue", "Cream" };

        /// <summary>One of a list of saved words (a face's dials), whatever its case; anything unknown is the first.</summary>
        public static string ParseOf(string[] list, string saved)
        {
            foreach (string name in list)
                if (string.Equals(name, saved, StringComparison.OrdinalIgnoreCase)) return name;
            return list[0];
        }

        /// <summary>The Dress face's dials and the Plain face's (9 Dec 2026): the first is the start value. Plain was
        /// "Theme" (it followed the theme, 2557A) or "Dark"; it is now Light or Dark in every theme (Erlend, 9 Dec
        /// 2026: "follow the theme is not important here"), and a saved "Theme" reads as Light.</summary>
        public static readonly string[] DressDials = { "Silver", "Dark" };
        public static readonly string[] PlainDials = { "Light", "Dark" };

        /// <summary>The Skeleton face's dials: steel bridges over brass wheels, or gilt bridges over steel wheels.</summary>
        public static readonly string[] SkeletonDials = { "Steel", "Gold" };

        /// <summary>A face's dials, the first being its start value.</summary>
        public static string[] DialsOf(BigClockFace face) => face switch
        {
            BigClockFace.Dress => DressDials,
            BigClockFace.Commander => CommanderDials,
            BigClockFace.Skeleton => SkeletonDials,
            _ => PlainDials
        };

        /// <summary>The saved view; anything unknown is the month view.</summary>
        public static StatusBlockView ParseView(string saved)
            => Enum.TryParse(saved, true, out StatusBlockView view) && Enum.IsDefined(typeof(StatusBlockView), view) ? view : StatusBlockView.Month;

        /// <summary>The block's top line, shown in every state: "Wednesday 9 December".</summary>
        public static string HeadDate(DateTime now) => now.ToString("dddd d MMMM", En);

        /// <summary>Beside it: "Week 50" (the ISO week).</summary>
        public static string HeadWeek(DateTime now) => $"Week {IsoWeek.Of(now)}";

        /// <summary>The big digits, always 24 hours: "14:07".</summary>
        public static string Digits(DateTime now) => now.ToString("HH:mm", En);

        /// <summary>The small seconds after the digits: "32".</summary>
        public static string Seconds(DateTime now) => now.ToString("ss", En);

        /// <summary>Under the digits: "9 December 2026"; with the weekday when there is room (digits only).</summary>
        public static string DateLine(DateTime now, bool weekday = false) => now.ToString(weekday ? "dddd d MMMM yyyy" : "d MMMM yyyy", En);

        /// <summary>"Week 50, day 343 of 365", the same words as the box beneath the menu bar's clock.</summary>
        public static string YearLine(DateTime now)
        {
            int daysInYear = DateTime.IsLeapYear(now.Year) ? 366 : 365;
            return $"Week {IsoWeek.Of(now)}, day {now.DayOfYear} of {daysInYear}";
        }

        /// <summary>"UTC 13:07", from the local time given.</summary>
        public static string UtcLine(DateTime now) => "UTC " + now.ToUniversalTime().ToString("HH:mm", En);

        /// <summary>The hands' angles in degrees, clockwise from the top. The hour and minute hands creep; the second
        /// hand steps. On a 24-hour dial (2554A, the faces slice) the hour hand goes round once a day.</summary>
        public static (double Hour, double Minute, double Second) HandAngles(DateTime now, bool dial24 = false, bool sweep = false)
        {
            double minutes = now.TimeOfDay.TotalMinutes;
            double hour = dial24 ? minutes / 1440.0 * 360.0 : minutes % 720.0 / 720.0 * 360.0;
            // sweep (Erlend, 9 Dec 2026: the watch faces are precision watches): the second hand glides, it does not step
            return (hour, minutes % 60.0 * 6.0, sweep ? now.TimeOfDay.TotalSeconds % 60.0 * 6.0 : now.Second * 6.0);
        }

        /// <summary>The folded block's format to start with (Erlend, 10 Dec 2026: "the output I would normally get in a
        /// taskbar", "Do not need the weekdays as default"): the date with its year and the 24-hour time, no weekday.</summary>
        public static readonly string FoldedDefault = new ClockFormatOptions { Weekday = false, Date = true, Year = true }.Compose();

        /// <summary>The block folded to one line: the time in a format set with the same ticks as the menu bar clock's
        /// (Erlend, 10 Dec 2026: "take the same settings for display time"), its own value; empty is
        /// <see cref="FoldedDefault"/>. The culture is Windows' own unless one is given (the tests).</summary>
        public static string FoldedLine(DateTime now, string format, CultureInfo culture = null)
            => IsoWeek.Format(now, string.IsNullOrWhiteSpace(format) ? FoldedDefault : format, culture);

        /// <summary>True when the folded format has the week number in it, so the week beside it would say it twice.</summary>
        public static bool FoldedHasWeek(string format)
        {
            string f = string.IsNullOrWhiteSpace(format) ? FoldedDefault : format;
            return IsoWeek.ApplyToFormat(f, DateTime.Today) != f;   // an unquoted W became the week
        }

        /// <summary>The line under the month view for a day that was clicked: "Fri 11 Dec: Dentist; 18:00 Choir".
        /// Null when the day has nothing on it.</summary>
        public static string DayLine(DateTime day, string holiday, System.Collections.Generic.IReadOnlyList<string> events)
        {
            var parts = new System.Collections.Generic.List<string>();
            if (!string.IsNullOrEmpty(holiday)) parts.Add(holiday);
            if (events != null) parts.AddRange(events);
            if (parts.Count == 0) return null;
            return day.ToString("ddd d MMM", En) + ": " + string.Join("; ", parts);
        }
    }
}
