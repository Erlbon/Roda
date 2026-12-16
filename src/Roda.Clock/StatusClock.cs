using System;
using System.Globalization;
using System.Linq;

namespace Roda.Clock
{
    /// <summary>What the status panel's big clock shows (2548C, 9 Dec 2026), a choice in Settings, Clock.</summary>
    public enum BigClockLook
    {
        FaceAndDigits,   // the start value
        FaceOnly,
        DigitsOnly
    }

    /// <summary>The look of the big clock's round face (9 Dec 2026): Plain follows the theme; Classic and Commander keep
    /// their own colours (2557A). The names are shown as they are, in every language: they are the faces' styles
    /// ("_keep" in texts.json). Classic was "Dress" until 10 Dec 2026 (Erlend: "dress" is a Norwegian word, for a
    /// suit), and a saved "Dress" still reads as Classic.</summary>
    public enum BigClockFace
    {
        Plain,
        Classic,
        Commander,
        Skeleton,  // the movement shows through a cut-out dial (9 Dec 2026; rates in Movement)
        Minimal    // a thin ring and two hands; follows the theme (13 Dec 2026)
    }

    /// <summary>What the status panel's block shows (2547A); the corner signs flip it and it is remembered. The task
    /// list is the third state (2549B); timers, stopwatch and alarms the fourth (2952A, 13 Dec 2026).</summary>
    public enum StatusBlockView
    {
        Month,
        Clock,
        Tasks,
        Timers
    }

    /// <summary>Roda addition (9 Dec 2026, 2546A-2548C): the words and angles of the status panel's block with the big
    /// clock and the month view. No WPF here, so it can be tested.</summary>
    public static class StatusClock
    {
        private static readonly CultureInfo En = CultureInfo.InvariantCulture;

        /// <summary>The culture of the clock's day and month names: Roda's own language, not Windows' (Erlend, 14 Dec
        /// 2026), set once when the shell starts.</summary>
        public static CultureInfo Culture { get; set; } = CultureInfo.InvariantCulture;

        /// <summary>The saved look; anything unknown is the start value, round face and digits.</summary>
        public static BigClockLook ParseLook(string saved)
            => Enum.TryParse(saved, true, out BigClockLook look) && Enum.IsDefined(typeof(BigClockLook), look) ? look : BigClockLook.FaceAndDigits;

        /// <summary>The saved face (2554A-2557A): anything unknown is Minimal, the start value (Erlend, 13 Dec 2026).</summary>
        public static BigClockFace ParseFace(string saved)
            => string.Equals(saved, "Dress", StringComparison.OrdinalIgnoreCase) ? BigClockFace.Classic   // saved before 10 Dec 2026
             : Enum.TryParse(saved, true, out BigClockFace face) && Enum.IsDefined(typeof(BigClockFace), face) ? face : BigClockFace.Minimal;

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

        /// <summary>The Classic face's dials and the Plain face's (9 Dec 2026): the first is the start value. Plain was
        /// "Theme" (it followed the theme, 2557A) or "Dark"; it is now Light or Dark in every theme (Erlend, 9 Dec
        /// 2026: "follow the theme is not important here"), and a saved "Theme" reads as Light.</summary>
        public static readonly string[] ClassicDials = { "Silver", "Dark" };
        public static readonly string[] PlainDials = { "Light", "Dark" };

        /// <summary>The Skeleton face's dials: steel bridges over brass wheels, or gilt bridges over steel wheels.</summary>
        public static readonly string[] SkeletonDials = { "Steel", "Gold" };

        /// <summary>A face's dials, the first being its start value; none for Minimal.</summary>
        public static string[] DialsOf(BigClockFace face) => face switch
        {
            BigClockFace.Classic => ClassicDials,
            BigClockFace.Commander => CommanderDials,
            BigClockFace.Skeleton => SkeletonDials,
            BigClockFace.Minimal => Array.Empty<string>(),
            _ => PlainDials
        };

        /// <summary>The saved view; anything unknown is the month view.</summary>
        public static StatusBlockView ParseView(string saved)
            => Enum.TryParse(saved, true, out StatusBlockView view) && Enum.IsDefined(typeof(StatusBlockView), view) ? view : StatusBlockView.Month;

        /// <summary>The block's top line, shown in every state: "Wednesday 9 December".</summary>
        public static string HeadDate(DateTime now, bool shortDay = false) => now.ToString(shortDay ? "ddd d MMMM" : "dddd d MMMM", Culture);

        /// <summary>The same with no weekday, for the narrowest line: "9 December".</summary>
        public static string HeadDayMonth(DateTime now) => now.ToString("d MMMM", Culture);

        /// <summary>Beside it: "Week 50" (the ISO week).</summary>
        public static string HeadWeek(DateTime now) => $"Week {IsoWeek.Of(now)}";

        /// <summary>The big digits: "14:07", or "2:07" on 12 hours.</summary>
        public static string Digits(DateTime now, bool hours24 = true) => now.ToString(hours24 ? "HH:mm" : "h:mm", En);

        /// <summary>"PM", beside the digits on 12 hours.</summary>
        public static string HalfDay(DateTime now) => now.ToString("tt", Culture);

        /// <summary>The small seconds after the digits: "32".</summary>
        public static string Seconds(DateTime now) => now.ToString("ss", En);

        /// <summary>Under the digits, as ticked: "Wednesday 9 December 2026"; empty with neither weekday nor date.</summary>
        public static string DateLine(DateTime now, ClockFormatOptions shows, string between = " ") =>
            string.Join(between, new[] { shows.Weekday ? "dddd" : null, shows.Date ? shows.Year ? "d MMMM yyyy" : "d MMMM" : null }
                .Where(p => p != null).Select(p => now.ToString(p, Culture)));

        /// <summary>"Week 50, day 343 of 365", the same words as the box beneath the menu bar's clock.</summary>
        public static string YearLine(DateTime now)
        {
            int daysInYear = DateTime.IsLeapYear(now.Year) ? 366 : 365;
            return $"Week {IsoWeek.Of(now)}, day {now.DayOfYear} of {daysInYear}";
        }

        /// <summary>"UTC 13:07", from the local time given.</summary>
        public static string UtcLine(DateTime now, bool hours24 = true) =>
            "UTC " + (hours24 ? Digits(now.ToUniversalTime()) : Digits(now.ToUniversalTime(), false) + " " + HalfDay(now.ToUniversalTime()));

        /// <summary>The hands' angles in degrees, clockwise from the top. The hour and minute hands creep; the second
        /// hand steps. On a 24-hour dial (2554A, the faces slice) the hour hand goes round once a day.</summary>
        public static (double Hour, double Minute, double Second) HandAngles(DateTime now, bool dial24 = false, bool sweep = false)
        {
            double minutes = now.TimeOfDay.TotalMinutes;
            double hour = dial24 ? minutes / 1440.0 * 360.0 : minutes % 720.0 / 720.0 * 360.0;
            // sweep (Erlend, 9 Dec 2026: the watch faces are precision watches): the second hand glides, it does not step
            return (hour, minutes % 60.0 * 6.0, sweep ? now.TimeOfDay.TotalSeconds % 60.0 * 6.0 : now.Second * 6.0);
        }

        /// <summary>The block folded to one line (Erlend, 10 Dec 2026: "the output I would normally get in a taskbar",
        /// "You are clearly not using the same settings as the clock"): the menu bar clock's own text, from its own
        /// format (Settings' TimeFormat, W for the week included), so it reads as the clock on the bar does. Nothing is
        /// added beside it. The culture is Windows' own unless one is given (the tests).</summary>
        public static string FoldedLine(DateTime now, string clockFormat, CultureInfo culture = null)
            => IsoWeek.Format(now, string.IsNullOrWhiteSpace(clockFormat) ? "HH:mm" : clockFormat, culture);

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
