using System;
using Roda.Clock;
using Xunit;

namespace Roda.Clock.Tests
{
    // 9 Dec 2026 (2546A-2548C): the words and angles of the status panel's block with the big clock and the month view.
    public class StatusClockTests
    {
        private static readonly DateTime Mockup = new DateTime(2026, 12, 9, 14, 7, 32);   // the mockup's moment

        [Fact]
        public void Look_starts_as_round_face_and_digits()
        {
            Assert.Equal(BigClockLook.FaceAndDigits, StatusClock.ParseLook(null));
            Assert.Equal(BigClockLook.FaceAndDigits, StatusClock.ParseLook(""));
            Assert.Equal(BigClockLook.FaceAndDigits, StatusClock.ParseLook("Sundial"));
            Assert.Equal(BigClockLook.FaceAndDigits, StatusClock.ParseLook("7"));
        }

        [Fact]
        public void Look_reads_back_what_Settings_saves()
        {
            foreach (BigClockLook look in Enum.GetValues(typeof(BigClockLook)))
                Assert.Equal(look, StatusClock.ParseLook(look.ToString()));
            Assert.Equal(BigClockLook.DigitsOnly, StatusClock.ParseLook("digitsonly"));
        }

        [Fact]
        public void Settings_list_order_is_the_looks_order()
        {
            // Settings, Clock saves the list's index as the look: face and digits, face only, digits only
            Assert.Equal(0, (int)BigClockLook.FaceAndDigits);
            Assert.Equal(1, (int)BigClockLook.FaceOnly);
            Assert.Equal(2, (int)BigClockLook.DigitsOnly);
        }

        [Fact]
        public void Face_starts_minimal_and_the_list_order_is_the_enums()
        {
            Assert.Equal(BigClockFace.Minimal, StatusClock.ParseFace(null));
            Assert.Equal(BigClockFace.Minimal, StatusClock.ParseFace("Sundial"));
            Assert.Equal(BigClockFace.Plain, StatusClock.ParseFace("Plain"));   // a saved choice stays
            Assert.Equal(BigClockFace.Classic, StatusClock.ParseFace("Classic"));
            Assert.Equal(BigClockFace.Classic, StatusClock.ParseFace("dress"));   // saved before 10 Dec 2026
            Assert.Equal(BigClockFace.Commander, StatusClock.ParseFace("Commander"));
            Assert.Equal(2, (int)BigClockFace.Commander);   // Settings saves the list's index
            Assert.Equal(4, (int)BigClockFace.Minimal);
            Assert.Empty(StatusClock.DialsOf(BigClockFace.Minimal));
        }

        [Fact]
        public void Commander_dial_starts_black_and_knows_four_colours()
        {
            Assert.Equal("Black", StatusClock.ParseDial(null));
            Assert.Equal("Black", StatusClock.ParseDial("Purple"));
            Assert.Equal("Cream", StatusClock.ParseDial("cream"));
            Assert.Equal(new[] { "Black", "Green", "Blue", "Cream" }, StatusClock.CommanderDials);
        }

        [Fact]
        public void The_24_hour_hand_goes_round_once_a_day_with_midnight_up()
        {
            Assert.Equal(0, StatusClock.HandAngles(new DateTime(2026, 12, 9, 0, 0, 0), true).Hour, 6);
            Assert.Equal(180, StatusClock.HandAngles(new DateTime(2026, 12, 9, 12, 0, 0), true).Hour, 6);
            Assert.Equal(270, StatusClock.HandAngles(new DateTime(2026, 12, 9, 18, 0, 0), true).Hour, 6);
        }

        [Fact]
        public void View_starts_as_the_month_and_remembers_the_clock()
        {
            Assert.Equal(StatusBlockView.Month, StatusClock.ParseView(null));
            Assert.Equal(StatusBlockView.Tasks, StatusClock.ParseView("Tasks"));   // the third state (2549B)
            Assert.Equal(StatusBlockView.Month, StatusClock.ParseView("Notes"));
            Assert.Equal(StatusBlockView.Month, StatusClock.ParseView("9"));
            Assert.Equal(StatusBlockView.Clock, StatusClock.ParseView(StatusBlockView.Clock.ToString()));
            Assert.Equal(StatusBlockView.Month, StatusClock.ParseView(StatusBlockView.Month.ToString()));
        }

        [Fact]
        public void Folded_line_is_the_menu_bar_clocks_own_text()
        {
            // Erlend, 10 Dec 2026: "You are clearly not using the same settings as the clock": the same format, the
            // same words, as the bar's Clock.FaceText (IsoWeek.Format with TimeFormat)
            var nb = new System.Globalization.CultureInfo("nb-NO");
            Assert.Equal(IsoWeek.Format(Mockup, "ddd HH:mm", nb), StatusClock.FoldedLine(Mockup, "ddd HH:mm", nb));
            var en = System.Globalization.CultureInfo.InvariantCulture;
            Assert.Equal("Wed 14:07", StatusClock.FoldedLine(Mockup, "ddd HH:mm", en));
            Assert.Equal("w50 Wed 9 Dec 14:07:32", StatusClock.FoldedLine(Mockup, "'w'W ddd d MMM HH:mm:ss", en));   // the clock's ticks
            Assert.Equal("14:07", StatusClock.FoldedLine(Mockup, "", en));   // no format at all: the time
        }

        [Fact]
        public void Top_line_has_the_date_and_the_week()
        {
            Assert.Equal("Wednesday 9 December", StatusClock.HeadDate(Mockup));
            Assert.Equal("Wed 9 December", StatusClock.HeadDate(Mockup, shortDay: true));   // when four tabs leave too little room
            Assert.Equal("9 December", StatusClock.HeadDayMonth(Mockup));
            Assert.Equal("Week 50", StatusClock.HeadWeek(Mockup));
            // 1 January 2027 is a Friday in ISO week 53 of 2026
            Assert.Equal("Week 53", StatusClock.HeadWeek(new DateTime(2027, 1, 1)));
        }

        [Fact]
        public void Big_clock_lines_are_the_mockups()
        {
            Assert.Equal("14:07", StatusClock.Digits(Mockup));
            Assert.Equal("32", StatusClock.Seconds(Mockup));
            Assert.Equal("9 December", StatusClock.DateLine(Mockup, new ClockFormatOptions { Weekday = false, Date = true }));
            Assert.Equal("Wednesday 9 December 2026", StatusClock.DateLine(Mockup, new ClockFormatOptions { Date = true, Year = true }));
            Assert.Equal("Week 50, day 343 of 365", StatusClock.YearLine(Mockup));
            Assert.Equal("Week 53, day 366 of 366", StatusClock.YearLine(new DateTime(2020, 12, 31)));
        }

        [Fact]
        public void Digits_are_24_hours_with_leading_zeros()
        {
            Assert.Equal("00:05", StatusClock.Digits(new DateTime(2026, 12, 9, 0, 5, 3)));
            Assert.Equal("03", StatusClock.Seconds(new DateTime(2026, 12, 9, 0, 5, 3)));
            Assert.Equal("23:59", StatusClock.Digits(new DateTime(2026, 12, 9, 23, 59, 59)));
        }

        [Fact]
        public void The_block_shows_what_the_bar_shows_and_its_own()
        {
            var (bar, block) = ("ddd d MMM HH:mm", ClockShows.BlockStart);
            Assert.Equal(ClockPlaces.Both, ClockShows.PlaceOf(ClockPart.Weekday, bar, block));
            Assert.Equal(ClockPlaces.Block, ClockShows.PlaceOf(ClockPart.Year, bar, block));
            foreach (ClockPlaces where in new[] { ClockPlaces.Off, ClockPlaces.Block, ClockPlaces.Both })
            {
                var chosen = ClockShows.Choose(ClockPart.Year, where, bar, block);
                Assert.Equal(where, ClockShows.PlaceOf(ClockPart.Year, chosen.Bar, chosen.Block));
            }
            var noDate = ClockShows.Choose(ClockPart.Date, ClockPlaces.Off, bar, block);
            Assert.Equal(ClockPlaces.Off, ClockShows.PlaceOf(ClockPart.Year, noDate.Bar, noDate.Block));   // no date, no year
        }

        [Fact]
        public void A_bar_format_of_ones_own_is_kept_until_the_bar_is_changed()
        {
            const string own = "yyyy-MM-dd HH:mm";
            Assert.Equal(own, ClockShows.Choose(ClockPart.Seconds, ClockPlaces.Off, own, ClockShows.BlockStart).Bar);
            Assert.Equal("d MMM yyyy HH:mm:ss", ClockShows.Choose(ClockPart.Seconds, ClockPlaces.Both, own, ClockShows.BlockStart).Bar);
        }

        [Fact]
        public void A_typed_format_keeps_what_it_shows_when_a_part_is_added()
        {
            const string typed = "dddd d MMMM yyyy HH:mm:ss";
            var chosen = ClockShows.Choose(ClockPart.WeekNumber, ClockPlaces.Both, typed, ClockShows.BlockStart);
            Assert.Equal("'w'W ddd d MMM yyyy HH:mm:ss", chosen.Bar);
        }

        [Fact]
        public void Utc_line_is_the_same_moment_in_UTC()
        {
            var utc = new DateTime(2026, 12, 9, 13, 7, 32, DateTimeKind.Utc);
            Assert.Equal("UTC 13:07", StatusClock.UtcLine(utc));
            Assert.Equal("UTC 13:07", StatusClock.UtcLine(utc.ToLocalTime()));
        }

        [Fact]
        public void Hands_at_the_mockups_moment()
        {
            var (hour, minute, second) = StatusClock.HandAngles(Mockup);
            Assert.Equal(63.8, hour, 1);      // 14:07:32 on a 12-hour dial: a little past the 2
            Assert.Equal(45.2, minute, 1);    // 7 min 32 s: the minute hand creeps
            Assert.Equal(192, second, 6);     // 32 s: the second hand steps
        }

        [Fact]
        public void Hands_at_the_corners_of_the_dial()
        {
            Assert.Equal((0d, 0d, 0d), StatusClock.HandAngles(new DateTime(2026, 12, 9, 0, 0, 0)));
            Assert.Equal((0d, 0d, 0d), StatusClock.HandAngles(new DateTime(2026, 12, 9, 12, 0, 0)));
            Assert.Equal((90d, 0d, 0d), StatusClock.HandAngles(new DateTime(2026, 12, 9, 15, 0, 0)));
            Assert.Equal((195d, 180d, 0d), StatusClock.HandAngles(new DateTime(2026, 12, 9, 18, 30, 0)));
            Assert.Equal(270d, StatusClock.HandAngles(new DateTime(2026, 12, 9, 18, 30, 45)).Second);
            // a sweeping second hand glides between the seconds; a stepping one does not
            Assert.Equal(273d, StatusClock.HandAngles(new DateTime(2026, 12, 9, 18, 30, 45, 500), sweep: true).Second, 6);
            Assert.Equal(270d, StatusClock.HandAngles(new DateTime(2026, 12, 9, 18, 30, 45, 500)).Second);
        }

        [Fact]
        public void Hour_hand_goes_round_once_a_day_on_a_24_hour_dial()
        {
            Assert.Equal(0d, StatusClock.HandAngles(new DateTime(2026, 12, 9, 0, 0, 0), dial24: true).Hour);
            Assert.Equal(90d, StatusClock.HandAngles(new DateTime(2026, 12, 9, 6, 0, 0), dial24: true).Hour);
            Assert.Equal(180d, StatusClock.HandAngles(new DateTime(2026, 12, 9, 12, 0, 0), dial24: true).Hour);
            Assert.Equal(270d, StatusClock.HandAngles(new DateTime(2026, 12, 9, 18, 0, 0), dial24: true).Hour);
        }

        [Fact]
        public void Day_line_names_the_holiday_and_the_events()
        {
            var day = new DateTime(2026, 12, 25);
            Assert.Equal("Fri 25 Dec: Christmas Day; 18:00 Dinner", StatusClock.DayLine(day, "Christmas Day", new[] { "18:00 Dinner" }));
            Assert.Equal("Fri 11 Dec: Dentist; Choir", StatusClock.DayLine(new DateTime(2026, 12, 11), null, new[] { "Dentist", "Choir" }));
        }

        [Fact]
        public void Day_line_is_empty_for_a_day_with_nothing_on_it()
        {
            Assert.Null(StatusClock.DayLine(new DateTime(2026, 12, 10), null, new string[0]));
            Assert.Null(StatusClock.DayLine(new DateTime(2026, 12, 10), "", null));
        }
    }
}
