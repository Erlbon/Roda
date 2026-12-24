using System;
using System.Linq;
using Roda.Clock;
using Xunit;

namespace Roda.Clock.Tests
{
    public class ClockCountTests
    {
        [Fact]
        public void ParsesAndWritesBack()
        {
            var c = ClockCount.Parse("Christmas|2026-12-24|1|Days|Bar");
            Assert.NotNull(c);
            Assert.True(c.Yearly);
            Assert.False(c.HasTime);
            Assert.Equal(ClockPlace.Bar, c.Place);
            Assert.Equal("Christmas|2026-12-24|1|Days|Bar", c.ToString());
            var t = ClockCount.Parse("Launch|2027-01-15T09:30|0|Near|Box");
            Assert.True(t.HasTime);
            Assert.Equal(new DateTime(2027, 1, 15, 9, 30, 0), t.Moment);
            Assert.Null(ClockCount.Parse("bad|31.12.2026"));
            Assert.Null(ClockCount.Parse(""));
        }

        [Fact]
        public void DaysDownUpAndToday()
        {
            var now = new DateTime(2026, 12, 6, 14, 0, 0);
            Assert.Equal("Christmas: 18 days", ClockCount.Parse("Christmas|2026-12-24|0").Describe(now));
            Assert.Equal("Moved: 5 days since", ClockCount.Parse("Moved|2026-12-01|0").Describe(now));
            Assert.Equal("Today: today", ClockCount.Parse("Today|2026-12-06|0").Describe(now));
        }

        [Fact]
        public void YearlyRollsToNextYear()
        {
            var c = ClockCount.Parse("Birthday|1980-03-10|1");
            var now = new DateTime(2026, 12, 6);
            Assert.Equal(new DateTime(2027, 3, 10), c.Target(now));
            Assert.True(c.IsCountDown(now));
            Assert.Equal(new DateTime(2026, 3, 10), c.Target(new DateTime(2026, 3, 10, 20, 0, 0)));   // the day itself
            var leap = ClockCount.Parse("Leap|2024-02-29|1");
            Assert.Equal(new DateTime(2027, 2, 28), leap.Target(new DateTime(2026, 12, 6)));
        }

        [Fact]
        public void NearShowsHoursAndMinutes()
        {
            var c = ClockCount.Parse("Deadline|2026-12-08T16:30|0|Near");
            Assert.Equal("Deadline: 2 d 4 h 10 min", c.Describe(new DateTime(2026, 12, 6, 12, 20, 0)));
            Assert.Equal("Deadline: 45 min", c.Describe(new DateTime(2026, 12, 8, 15, 45, 0)));
            Assert.Equal("Deadline: 20 days", ClockCount.Parse("Deadline|2026-12-26T16:30|0|Near").Describe(new DateTime(2026, 12, 6)));
        }

        [Fact]
        public void WorkingDaysSkipWeekendsAndHolidays()
        {
            // Mon 21 Dec to Thu 31 Dec 2026: 22,23,24 working; 25,26 holidays (25 Fri, 26 Sat), 28-31 working
            var c = ClockCount.Parse("Year end|2026-12-31|0|Working");
            Assert.Equal("Year end: 7 working days", c.Describe(new DateTime(2026, 12, 21)));
        }

        // 2637B (10 Dec 2026): the Counts tab shows the name beside the words, so Value is Describe without the name
        [Fact]
        public void ValueIsTheWordsWithoutTheName()
        {
            var now = new DateTime(2026, 12, 6, 12, 20, 0);
            Assert.Equal("18 days", ClockCount.Parse("Christmas|2026-12-24|0").Value(now));
            Assert.Equal("5 days since", ClockCount.Parse("Moved|2026-12-01|0").Value(now));
            Assert.Equal("today", ClockCount.Parse("Today|2026-12-06|0").Value(now));
            Assert.Equal("2 d 4 h 10 min", ClockCount.Parse("Deadline|2026-12-08T16:30|0|Near").Value(now));
            Assert.Equal("1 day", ClockCount.Parse("|2026-12-07|0").Value(now));
            Assert.Equal("1 day", ClockCount.Parse("|2026-12-07|0").Describe(now));   // no name: no ": " in front
        }
    }

    public class IcsCalendarTests
    {
        private const string Sample =
            "BEGIN:VCALENDAR\r\nVERSION:2.0\r\n" +
            "BEGIN:VEVENT\r\nUID:1\r\nDTSTART;VALUE=DATE:20261224\r\nDTEND;VALUE=DATE:20261227\r\nSUMMARY:Christmas at\r\n  the cabin\r\nEND:VEVENT\r\n" +
            "BEGIN:VEVENT\r\nUID:2\r\nDTSTART:20261210T090000\r\nDTEND:20261210T100000\r\nSUMMARY:Dentist\\, 2nd floor\r\nEND:VEVENT\r\n" +
            "BEGIN:VEVENT\r\nUID:3\r\nDTSTART;VALUE=DATE:20261231\r\nSUMMARY:New Year's Eve\r\nEND:VEVENT\r\n" +
            "END:VCALENDAR\r\n";

        // Weekly on Mondays from 7 Dec 2026: the 21st is skipped (EXDATE), the 28th moved to Tuesday the 29th (RECURRENCE-ID);
        // a birthday every year, with no end.
        private const string Repeating =
            "BEGIN:VCALENDAR\r\nVERSION:2.0\r\n" +
            "BEGIN:VEVENT\r\nUID:standup\r\nDTSTART:20261207T090000\r\nDTEND:20261207T091500\r\nRRULE:FREQ=WEEKLY;BYDAY=MO\r\n" +
            "EXDATE:20261221T090000\r\nSUMMARY:Stand-up\r\nEND:VEVENT\r\n" +
            "BEGIN:VEVENT\r\nUID:standup\r\nRECURRENCE-ID:20261228T090000\r\nDTSTART:20261229T100000\r\nDTEND:20261229T101500\r\nSUMMARY:Stand-up, moved\r\nEND:VEVENT\r\n" +
            "BEGIN:VEVENT\r\nUID:birthday\r\nDTSTART;VALUE=DATE:19800310\r\nRRULE:FREQ=YEARLY\r\nSUMMARY:Birthday\r\nEND:VEVENT\r\n" +
            "END:VCALENDAR\r\n";

        private static string[] On(IcsCalendar calendar, DateTime day) =>
            calendar.EventsIn(day.Year).Where(e => e.IsOn(day)).Select(e => e.Summary).ToArray();

        [Fact]
        public void ReadsAllDayDatedAndFolded()
        {
            var events = IcsCalendar.Parse(Sample).EventsIn(2026);   // earliest first
            Assert.Equal(3, events.Count);
            Assert.Equal("Dentist, 2nd floor", events[0].Summary);
            Assert.False(events[0].AllDay);
            Assert.True(events[0].IsOn(new DateTime(2026, 12, 10)));
            Assert.False(events[0].IsOn(new DateTime(2026, 12, 11)));
            Assert.Equal("Christmas at the cabin", events[1].Summary);
            Assert.True(events[1].AllDay);
            Assert.True(events[1].IsOn(new DateTime(2026, 12, 26)));
            Assert.False(events[1].IsOn(new DateTime(2026, 12, 27)));
            Assert.True(events[2].IsOn(new DateTime(2026, 12, 31)));    // no DTEND: one day
            Assert.False(events[2].IsOn(new DateTime(2027, 1, 1)));
        }

        [Fact]
        public void RepeatingEventsShowOnEveryDate_SkippedAndMovedOnesToo()
        {
            var calendar = IcsCalendar.Parse(Repeating);

            Assert.Equal(new[] { "Stand-up" }, On(calendar, new DateTime(2026, 12, 14)));
            Assert.Empty(On(calendar, new DateTime(2026, 12, 21)));
            Assert.Empty(On(calendar, new DateTime(2026, 12, 28)));
            Assert.Equal(new[] { "Stand-up, moved" }, On(calendar, new DateTime(2026, 12, 29)));
            Assert.Equal(new[] { "Stand-up" }, On(calendar, new DateTime(2027, 1, 4)));
            Assert.Equal(new DateTime(2027, 1, 4, 9, 0, 0), calendar.EventsIn(2027).First(e => e.IsOn(new DateTime(2027, 1, 4))).Start);
            // no window: a year far ahead is worked out when it is asked for
            Assert.Equal(new[] { "Birthday" }, On(calendar, new DateTime(2041, 3, 10)));
        }

        [Fact]
        public void ZonedTimesAreShownInLocalTime_IanaAndWindowsNames()
        {
            var calendar = IcsCalendar.Parse("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n" +
                "BEGIN:VEVENT\r\nUID:t\r\nDTSTART;TZID=Asia/Tokyo:20261210T090000\r\nSUMMARY:Tokyo\r\nEND:VEVENT\r\n" +
                "BEGIN:VEVENT\r\nUID:w\r\nDTSTART;TZID=Tokyo Standard Time:20261211T090000\r\nSUMMARY:Windows name\r\nEND:VEVENT\r\n" +
                "BEGIN:VEVENT\r\nUID:u\r\nDTSTART:20261212T000000Z\r\nSUMMARY:UTC\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n");
            DateTime nineInTokyo = new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero).ToLocalTime().DateTime;

            var events = calendar.EventsIn(2026);

            Assert.Equal(new[] { nineInTokyo, nineInTokyo.AddDays(1), nineInTokyo.AddDays(2) }, events.Select(e => e.Start));
        }

        [Fact]
        public void AnEventInAZoneNobodyKnowsDoesNotTakeTheOthersWithIt()
        {
            var calendar = IcsCalendar.Parse("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n" +
                "BEGIN:VEVENT\r\nUID:z\r\nDTSTART;TZID=Nowhere/Land:20261210T090000\r\nSUMMARY:Lost zone\r\nEND:VEVENT\r\n" +
                "BEGIN:VEVENT\r\nUID:o\r\nDTSTART:20261211T090000\r\nSUMMARY:Fine\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n");

            Assert.Contains("Fine", calendar.EventsIn(2026).Select(e => e.Summary));
        }

        [Fact]
        public void ACalendarThatRepeatsEverySecondForEverGivesABoundedNumberOfEntries()
        {
            var calendar = IcsCalendar.Parse("BEGIN:VCALENDAR\r\nVERSION:2.0\r\n" +
                "BEGIN:VEVENT\r\nUID:s\r\nDTSTART:20200101T000000\r\nRRULE:FREQ=SECONDLY\r\nSUMMARY:Tick\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n");

            Assert.InRange(calendar.EventsIn(2026).Count, 1, IcsCalendar.MaxEventsPerYear);
        }

        [Fact]
        public void EmptyTextAndUndatedEventsGiveNothing()
        {
            Assert.Empty(IcsCalendar.Parse("").EventsIn(2026));
            Assert.Empty(IcsCalendar.Parse("BEGIN:VCALENDAR\r\nBEGIN:VEVENT\r\nUID:4\r\nSUMMARY:no date\r\nEND:VEVENT\r\nEND:VCALENDAR\r\n").EventsIn(2026));
        }

        [Fact]
        public void OnlyHttpsAndWebcalAreAddresses()
        {
            Assert.Equal("https://calendar.example.com/private-abc/basic.ics", IcsCalendar.AddressUri("webcal://calendar.example.com/private-abc/basic.ics").AbsoluteUri);
            Assert.Equal("https://example.com:8443/a.ics", IcsCalendar.AddressUri("https://example.com:8443/a.ics").AbsoluteUri);
            Assert.Null(IcsCalendar.AddressUri("http://example.com/a.ics"));
            Assert.Null(IcsCalendar.AddressUri(@"C:\Calendars\holidays.ics"));
            Assert.Null(IcsCalendar.AddressUri(@"\\server\share\a.ics"));
        }
    }

    public class GoogleCalendarJsonTests
    {
        [Fact]
        public void ReadsAllDayTimedInAnotherOffsetAndNoSummary()
        {
            const string json = @"{ ""items"": [
                { ""summary"": ""Christmas"", ""start"": { ""date"": ""2026-12-24"" }, ""end"": { ""date"": ""2026-12-27"" } },
                { ""summary"": ""Call"", ""start"": { ""dateTime"": ""2026-12-10T09:00:00+09:00"" }, ""end"": { ""dateTime"": ""2026-12-10T10:00:00+09:00"" } },
                { ""start"": { ""date"": ""2026-12-31"" }, ""end"": { ""date"": ""2027-01-01"" } } ],
                ""nextPageToken"": ""more"" }";

            var events = GoogleCalendarJson.Events(json, out string next);

            Assert.Equal("more", next);
            Assert.Equal(3, events.Count);
            Assert.True(events[0].AllDay);
            Assert.True(events[0].IsOn(new DateTime(2026, 12, 26)));
            Assert.False(events[0].IsOn(new DateTime(2026, 12, 27)));
            DateTime nineInTokyo = new DateTimeOffset(2026, 12, 10, 0, 0, 0, TimeSpan.Zero).ToLocalTime().DateTime;
            Assert.False(events[1].AllDay);
            Assert.Equal(nineInTokyo, events[1].Start);
            Assert.Equal(nineInTokyo.AddHours(1), events[1].End);
            Assert.Equal("", events[2].Summary);
            Assert.True(events[2].IsOn(new DateTime(2026, 12, 31)));
        }

        [Fact]
        public void OnlyTheTickedCalendarsAreRead()
        {
            const string json = @"{ ""items"": [ { ""id"": ""a@example.com"", ""selected"": true }, { ""id"": ""b"" }, { ""id"": ""c"", ""selected"": false },
                { ""id"": ""d@group"", ""selected"": true, ""summary"": ""Family"" }, { ""id"": ""e@group"", ""selected"": true, ""summary"": ""x"", ""summaryOverride"": ""Mine"" } ] }";
            Assert.Equal(new[] { ("a@example.com", "a@example.com"), ("d@group", "Family"), ("e@group", "Mine") }, GoogleCalendarJson.SelectedCalendars(json, out string next));
            Assert.Null(next);
        }

        [Fact]
        public void AnEventTheOwnerDeclinedIsLeftOut_otherPeoplesAnswersAreNot()
        {
            const string json = @"{ ""items"": [
                { ""summary"": ""Declined"", ""start"": { ""date"": ""2026-12-24"" }, ""attendees"": [ { ""responseStatus"": ""accepted"" }, { ""self"": true, ""responseStatus"": ""declined"" } ] },
                { ""summary"": ""Someone else declined"", ""start"": { ""date"": ""2026-12-25"" }, ""attendees"": [ { ""responseStatus"": ""declined"" }, { ""self"": true, ""responseStatus"": ""accepted"" } ] },
                { ""summary"": ""No guests"", ""start"": { ""date"": ""2026-12-26"" } } ] }";

            Assert.Equal(new[] { "Someone else declined", "No guests" }, GoogleCalendarJson.Events(json, out _).Select(e => e.Summary));
        }
    }

    public class CalendarTests
    {
        [Fact]
        public void JulianOfTheRevolution()
        {
            var g = new DateTime(1917, 11, 7);
            var julian = ClockCalendars.Get("Julian");
            Assert.Equal("25 October 1917", ClockCalendars.Format(julian, g));
            Assert.Equal("25 Oct O.S.", ClockCalendars.Format(julian, g, shortForm: true));
            Assert.True(ClockCalendars.TryToGregorian(julian, 1917, 10, 25, out DateTime back));
            Assert.Equal(g, back);
            Assert.Equal("25 October / 7 November 1917", HistoricDates.DoubleDate(g));
            Assert.Equal("1 / 14 March 1917", HistoricDates.DoubleDate(new DateTime(1917, 3, 14)));
            Assert.Equal("21 December 1700 / 1 January 1701", HistoricDates.DoubleDate(new DateTime(1701, 1, 1)));
        }

        [Fact]
        public void OtherCalendarsAndRanges()
        {
            var g = new DateTime(2026, 12, 6);
            Assert.Equal("6 December 2569 BE", ClockCalendars.Format(ClockCalendars.Get("ThaiBuddhist"), g));
            Assert.StartsWith("6 December Reiwa 8", ClockCalendars.Format(ClockCalendars.Get("Japanese"), g));
            Assert.EndsWith(" AM", ClockCalendars.Format(ClockCalendars.Get("Hebrew"), g));
            var hebrew = ClockCalendars.Get("Hebrew");
            Assert.False(hebrew.InRange(new DateTime(1500, 1, 1)));
            Assert.Null(ClockCalendars.Format(hebrew, new DateTime(1500, 1, 1)));
            Assert.StartsWith("1 January 1583", ClockCalendars.RangeText(hebrew));
            Assert.Contains("Horse", ClockCalendars.Format(ClockCalendars.Get("Chinese"), g));   // 2026 is a Horse year
            Assert.Equal(13, ClockCalendars.MonthNames(hebrew, 5784).Count);                    // 5784 is a leap year
            Assert.Equal(12, ClockCalendars.MonthNames(hebrew, 5786).Count);
            Assert.All(ClockCalendars.All, c => Assert.NotNull(ClockCalendars.Format(c, g)));
            Assert.All(ClockCalendars.All, c =>
            {
                var p = ClockCalendars.Parts(c, g);
                Assert.True(ClockCalendars.TryToGregorian(c, p.Year, p.Month, p.Day, out DateTime back, p.Era));
                Assert.Equal(g, back);
            });
        }

        [Fact]
        public void SwitchOverTableIsConsistent()
        {
            // the last Julian day and the first Gregorian day must be one day apart in absolute time
            foreach (SwitchOver s in HistoricDates.Table)
            {
                Assert.True(HistoricDates.TryFromJulian(s.LastJulian.Year, s.LastJulian.Month, s.LastJulian.Day, out DateTime last));
                Assert.Equal(s.FirstGregorian, last.AddDays(1));
            }
            var britain = HistoricDates.Table.First(s => s.Country.StartsWith("Britain"));
            Assert.Equal(11, britain.DaysLeftOut);
            Assert.Equal("Julian", britain.CivilCalendarOn(new DateTime(1752, 9, 13)));
            Assert.Equal("Gregorian", britain.CivilCalendarOn(new DateTime(1752, 9, 14)));
            Assert.Equal(13, HistoricDates.Table.First(s => s.Country == "Russia").DaysLeftOut);
            Assert.Equal(10, HistoricDates.Table.First(s => s.Country.StartsWith("Norway")).DaysLeftOut);
        }

        [Fact]
        public void EnglishYearAndProleptic()
        {
            Assert.Equal("1720/21", HistoricDates.EnglishYear(1721, 2, 10));
            Assert.Equal("1699/1700", HistoricDates.EnglishYear(1700, 1, 5));
            Assert.Null(HistoricDates.EnglishYear(1721, 3, 25));
            Assert.Null(HistoricDates.EnglishYear(1752, 1, 1));
            Assert.True(HistoricDates.IsProleptic(new DateTime(1582, 10, 14)));
            Assert.False(HistoricDates.IsProleptic(new DateTime(1582, 10, 15)));
            Assert.Contains(HistoricDates.Warnings(new DateTime(1500, 6, 1)), w => w.Contains("proleptic"));
            Assert.Contains(HistoricDates.Warnings(new DateTime(1721, 2, 21)), w => w.Contains("1720/21"));
            Assert.Contains(HistoricDates.Warnings(new DateTime(1752, 9, 20)), w => w.StartsWith("Britain"));
            Assert.Empty(HistoricDates.Warnings(new DateTime(2026, 12, 6)));
        }
    }

    public class ClockRequestTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 6, 12, 0, 0);

        [Theory]
        [InlineData("timer 25", 25 * 60)]
        [InlineData("Timer 1:30", 90 * 60)]
        [InlineData("timer 90s", 90)]
        [InlineData("timer 2h", 7200)]
        public void Timers(string q, int seconds)
        {
            var r = ClockRequests.Parse(q, Now);
            Assert.Equal(ClockRequestKind.Timer, r.Kind);
            Assert.Equal(TimeSpan.FromSeconds(seconds), r.Duration);
        }

        [Fact]
        public void StopwatchUntilSinceAndStyles()
        {
            Assert.Equal(ClockRequestKind.Stopwatch, ClockRequests.Parse("stopwatch", Now).Kind);
            var until = ClockRequests.Parse("until 24.12", Now);
            Assert.Equal(new DateTime(2026, 12, 24), until.Date);
            Assert.StartsWith("18 days until 24 December 2026", until.Text);
            Assert.Equal(new DateTime(2027, 1, 1), ClockRequests.Parse("until 1.1", Now).Date);
            var since = ClockRequests.Parse("since 1.1.2026", Now);
            Assert.StartsWith("339 days since 1 January 2026", since.Text);
            var os = ClockRequests.Parse("25.10.1917 os", Now);
            Assert.Equal(ClockRequestKind.OldStyle, os.Kind);
            Assert.Equal(new DateTime(1917, 11, 7), os.Date);
            Assert.Equal("25 October / 7 November 1917", os.CopyText);
            Assert.Contains("Wednesday", os.Text);
            Assert.Equal(new DateTime(1917, 11, 7), ClockRequests.Parse("7.11.1917 ns", Now).Date);
        }

        [Fact]
        public void WeekAndDate()
        {
            var week = ClockRequests.Parse("week", Now);   // Now is Sunday 6 Dec 2026
            Assert.Equal(ClockRequestKind.Week, week.Kind);
            Assert.Equal("49", week.CopyText);
            Assert.Equal("Week 49: Monday 30 November 2026 to Sunday 6 December 2026", week.Text);
            var date = ClockRequests.Parse("Dato", Now);
            Assert.Equal(ClockRequestKind.Today, date.Kind);
            Assert.Equal("06.12.2026", date.CopyText);
            Assert.Equal("Sunday 6 December 2026, week 49", date.Text);
        }

        [Theory]
        [InlineData("notepad")]
        [InlineData("weekly report")]
        [InlineData("date and time")]
        [InlineData("timer")]
        [InlineData("until 31.2")]
        [InlineData("timer 0")]
        [InlineData("report 25.10.1917")]
        public void OtherTextIsNotARequest(string q) => Assert.Null(ClockRequests.Parse(q, Now));
    }

    public class ClockTimersTests
    {
        private DateTime _now = new DateTime(2026, 12, 7, 6, 0, 0);   // a Monday

        [Fact]
        public void CountdownEndsOnceAndPauses()
        {
            var t = new ClockTimers(() => _now);
            var tea = t.StartCountdown(TimeSpan.FromMinutes(25), "Tea");
            Assert.True(t.AnyRunning);
            _now = _now.AddMinutes(10);
            t.Pause(tea);
            Assert.True(tea.Paused);
            Assert.True(t.AnyPaused);
            Assert.False(t.AnyRunning);
            _now = _now.AddHours(1);
            Assert.Equal(TimeSpan.FromMinutes(15), t.Left(tea));
            Assert.Equal(0.6, t.FractionLeft(tea), 3);
            t.Resume(tea);
            _now = _now.AddMinutes(14);
            Assert.Empty(t.Poll());
            _now = _now.AddMinutes(1);
            var ended = t.Poll();
            Assert.Single(ended);
            Assert.Equal("Tea has ended", ended[0].Title);
            Assert.Equal("Tea", ended[0].Name);
            Assert.Equal(TimeSpan.FromMinutes(25), ended[0].Length);   // for "Again" (2183A)
            Assert.False(t.AnyActive);
            Assert.Empty(t.Poll());
        }

        [Fact]
        public void SeveralTimersSoonestFirst()
        {
            var t = new ClockTimers(() => _now);
            var work = t.StartCountdown(TimeSpan.FromMinutes(25));
            var tea = t.StartCountdown(TimeSpan.FromMinutes(4), "Tea");
            Assert.Equal(new[] { tea, work }, t.Countdowns.ToArray());
            Assert.Equal("25 min timer", work.Title);
            _now = _now.AddMinutes(5);
            var ended = t.Poll();
            Assert.Single(ended);
            Assert.Equal("Tea has ended", ended[0].Title);
            Assert.NotEqual(ended[0].Key, "clock-timer:" + work.Id);
            Assert.Equal(new[] { work }, t.Countdowns.ToArray());
            t.Cancel(work);
            Assert.Empty(t.Countdowns);
            Assert.Equal("0:01", ClockTimers.Show(TimeSpan.FromMilliseconds(300)));   // a timer shows 0:01 until it ends
        }

        [Fact]
        public void SummerTimeDoesNotMoveTimers()
        {
            // local time jumps back an hour (end of summer time); UTC runs on
            DateTime local = new DateTime(2026, 10, 25, 2, 50, 0), utc = new DateTime(2026, 10, 25, 0, 50, 0, DateTimeKind.Utc);
            var t = new ClockTimers(() => local, () => utc);
            var c = t.StartCountdown(TimeSpan.FromMinutes(20));
            t.StartStopwatch();
            local = local.AddMinutes(10).AddHours(-1);
            utc = utc.AddMinutes(10);
            Assert.Equal(TimeSpan.FromMinutes(10), t.Left(c));
            Assert.Equal(TimeSpan.FromMinutes(10), t.StopwatchElapsed);
        }

        [Fact]
        public void StopwatchCountsOnlyWhileRunning()
        {
            var t = new ClockTimers(() => _now);
            t.StartStopwatch();
            _now = _now.AddSeconds(30);
            t.PauseStopwatch();
            Assert.True(t.StopwatchPaused);
            Assert.True(t.AnyPaused);
            _now = _now.AddMinutes(5);
            t.StartStopwatch();
            _now = _now.AddSeconds(15);
            Assert.Equal(TimeSpan.FromSeconds(45), t.StopwatchElapsed);
            t.Lap();
            Assert.Single(t.Laps);
            t.ResetStopwatch();
            Assert.False(t.StopwatchActive);
            Assert.Equal("1:02:03", ClockTimers.Show(new TimeSpan(1, 2, 3)));
            Assert.Equal("4:05.6", ClockTimers.Show(new TimeSpan(0, 0, 4, 5, 600), tenths: true));
        }

        [Fact]
        public void LapsTimesMarksAndCopy()
        {
            var t = new ClockTimers(() => _now);
            t.StartStopwatch();
            foreach (int s in new[] { 210, 220, 240 })
            {
                _now = _now.AddSeconds(s);
                t.Lap();
            }
            _now = _now.AddSeconds(5);
            t.PauseStopwatch();
            t.Lap();   // paused: no lap
            Assert.Equal(3, t.Laps.Count);
            Assert.Equal(TimeSpan.FromSeconds(220), t.Laps[1].LapTime);
            Assert.Equal(TimeSpan.FromSeconds(430), t.Laps[1].Total);
            Assert.Equal(4, t.CurrentLap.Number);
            Assert.Equal(TimeSpan.FromSeconds(5), t.CurrentLap.LapTime);
            Assert.Equal((1, 3), t.MarkedLaps());
            string[] lines = t.LapsText().Split(Environment.NewLine);
            Assert.Equal("Lap\tLap time\tTotal", lines[0]);
            Assert.Equal("2\t3:40.0\t7:10.0", lines[2]);
            Assert.Equal(5, lines.Length);
        }

        [Fact]
        public void StateSurvivesARestart()
        {
            var t = new ClockTimers(() => _now);
            var tea = t.StartCountdown(TimeSpan.FromMinutes(4), "Tea");
            var work = t.StartCountdown(TimeSpan.FromMinutes(25), "Work|x");
            t.Pause(work);
            t.StartStopwatch();
            _now = _now.AddMinutes(1);
            t.Lap();
            string[] saved = t.StateLines();

            _now = _now.AddMinutes(10);   // Roda was off; Tea ended meanwhile
            var back = new ClockTimers(() => _now);
            back.LoadState(saved);
            Assert.Equal(TimeSpan.FromMinutes(11), back.StopwatchElapsed);
            Assert.Single(back.Laps);
            var ended = back.Poll();
            Assert.Single(ended);
            Assert.Equal("Tea has ended", ended[0].Title);
            Assert.Contains("ended at 06:04, while Roda was not running", ended[0].Message);
            var left = back.Countdowns.Single();
            Assert.Equal("Work/x", left.Name);
            Assert.True(left.Paused);
            Assert.Equal(TimeSpan.FromMinutes(25), back.Left(left));
            back.LoadState(new[] { "rubbish", "timer|x|nope", "" });
            Assert.False(back.AnyActive);
            // a damaged tick count is skipped, not a crash at start (card 3456)
            back.LoadState(new[] { "timer|x|600000000|-5|0|0", "timer|y|600000000|9999999999999999999|0|0", "stopwatch|-1|0|" });
            Assert.False(back.AnyActive);
        }

        [Fact]
        public void PresetsAndTypedLengths()
        {
            Assert.True(ClockRequests.TryPreset("4 Tea", out TimeSpan len, out string name));
            Assert.Equal(TimeSpan.FromMinutes(4), len);
            Assert.Equal("Tea", name);
            Assert.True(ClockRequests.TryPreset("1:30 Bread rising", out len, out name));
            Assert.Equal(TimeSpan.FromMinutes(90), len);
            Assert.Equal("Bread rising", name);
            Assert.True(ClockRequests.TryLength("90s", out len));
            Assert.Equal(TimeSpan.FromSeconds(90), len);
            Assert.False(ClockRequests.TryLength("tea", out _));
            Assert.False(ClockRequests.TryPreset("", out _, out _));
            Assert.Equal("Tea 4 min", ClockRequests.PresetText(TimeSpan.FromMinutes(4), "Tea"));
        }

        [Theory]
        [InlineData("07:30", "07:30")]
        [InlineData("7.30", "07:30")]
        [InlineData("7,30", "07:30")]
        [InlineData("0730", "07:30")]
        [InlineData("730", "07:30")]
        [InlineData(" 7 ", "07:00")]
        [InlineData("2359", "23:59")]
        [InlineData("", null)]
        [InlineData("tea", null)]
        [InlineData("24:00", null)]
        [InlineData("0760", null)]
        [InlineData("07300", null)]
        public void AnAlarmsTimeIsReadAsPeopleTypeIt(string typed, string time) =>
            Assert.Equal(time, ClockAlarm.Parse("Work|" + typed)?.Time.ToString(@"hh\:mm"));

        [Fact]
        public void EggsFromTheSettingsLengths()
        {
            var eggs = ClockRequests.Eggs(new[] { "6", "8", "10" });
            Assert.Equal(new[] { "Soft", "Medium", "Hard" }, eggs.Select(e => e.Kind).ToArray());
            Assert.Equal(TimeSpan.FromMinutes(8), eggs[1].Length);
            // a wrong or missing length leaves that kind out; the others stay
            eggs = ClockRequests.Eggs(new[] { "6:30", "soft", "" });
            Assert.Single(eggs);
            Assert.Equal(new TimeSpan(0, 6, 30), eggs[0].Length);   // 6 min 30 s, not 6 hours
            Assert.True(ClockRequests.TryEggLength("390s", out TimeSpan len));
            Assert.Equal(new TimeSpan(0, 6, 30), len);
            Assert.False(ClockRequests.TryEggLength("0:00", out _));
            Assert.Empty(ClockRequests.Eggs(null));
            // the timer carries the egg's name through to its card and alert
            var t = new ClockTimers(() => _now);
            t.StartCountdown(TimeSpan.FromMinutes(6), "Soft egg");
            Assert.Equal("Soft egg", t.Countdowns.Single().Title);
        }

        [Fact]
        public void SnoozeBringsTheAlarmBack()
        {
            var t = new ClockTimers(() => _now);
            t.Snooze("Work");
            Assert.True(t.Countdowns.Single().IsSnooze);
            _now = _now.AddMinutes(10);
            var e = t.Poll().Single();
            Assert.True(e.IsAlarm);
            Assert.Equal("Work", e.Title);
            Assert.Equal("clock-alarm:Work", e.Key);
        }

        [Fact]
        public void AlarmsRingOnTheirDaysAndOnceSwitchesOff()
        {
            var t = new ClockTimers(() => _now);
            t.LoadAlarms(new[] { "Work|06:30|Mon,Tue,Wed,Thu,Fri|on", "Call|06:45||on", "Weekend|06:30|Sat,Sun|on", "Off|06:40||off" });
            Assert.Equal("Work|06:30|Mon,Tue,Wed,Thu,Fri|on", t.Alarms[0].ToString());
            _now = _now.AddMinutes(35);   // 06:35
            var rang = t.Poll();
            Assert.Single(rang);
            Assert.Equal("Work", rang[0].Title);
            _now = _now.AddMinutes(15);   // 06:50
            rang = t.Poll();
            Assert.Single(rang);
            Assert.Equal("Call", rang[0].Title);
            Assert.True(rang[0].AlarmsChanged);
            Assert.False(t.Alarms[1].On);
            Assert.EndsWith("|off", t.AlarmLines()[1]);
        }

        [Fact]
        public void ClockJumpsDoNotRingInABurst()
        {
            var t = new ClockTimers(() => _now);
            t.LoadAlarms(new[] { "Daily|07:00|Mon,Tue,Wed,Thu,Fri,Sat,Sun|on" });
            _now = _now.AddDays(3);
            Assert.Empty(t.Poll());
            _now = _now.AddHours(-2);
            Assert.Empty(t.Poll());
        }
    }

    public class ClockSettingsTests
    {
        [Fact]
        public void OneFaceOnTheBar()
        {
            var m = ClockFaceModes.Parse("");
            Assert.Equal(ClockFace.Text, m.BarFace);
            m.Set(ClockFace.Beats, ClockPlace.Bar);
            Assert.Equal(ClockFace.Beats, m.BarFace);
            Assert.Equal(ClockPlace.Off, m[ClockFace.Text]);
            m.Set(ClockFace.Binary, ClockPlace.Bar);
            Assert.Equal(ClockPlace.Off, m[ClockFace.Beats]);
            m.Set(ClockFace.Binary, ClockPlace.Box);
            Assert.Equal(ClockFace.Text, m.BarFace);
            Assert.Equal(ClockPlace.Bar, m[ClockFace.Text]);
            m.Set(ClockFace.Calendar, ClockPlace.Bar);
            Assert.Equal(ClockFace.Text, m.BarFace);
            var back = ClockFaceModes.Parse(m.ToString());
            Assert.Equal(ClockPlace.Box, back[ClockFace.Binary]);
            Assert.Equal(ClockPlace.Bar, back[ClockFace.Calendar]);
            Assert.Equal(new[] { ClockFace.Binary }, back.BoxFaces.ToArray());
        }

        [Fact]
        public void WorldClocks()
        {
            var w = WorldClock.Parse("Tokyo|Tokyo Standard Time|1");
            Assert.True(w.OnBar);
            Assert.Equal("Tokyo|Tokyo Standard Time|1", w.ToString());
            Assert.Equal(new DateTime(2026, 12, 6, 21, 0, 0), w.TimeAt(new DateTime(2026, 12, 6, 12, 0, 0)));
            Assert.Null(WorldClock.Parse("Nowhere|No Such Zone").TimeAt(DateTime.UtcNow));
            Assert.Equal("+8 h", WorldClock.Difference(new DateTime(2026, 1, 1, 20, 0, 0), new DateTime(2026, 1, 1, 12, 0, 0)));
            Assert.Equal("-4:30 h", WorldClock.Difference(new DateTime(2026, 1, 1, 7, 30, 0), new DateTime(2026, 1, 1, 12, 0, 0)));
        }

        [Fact]
        public void WorkingDayLine()
        {
            var week = WorkingWeek.Parse("Sat;Sun");
            Assert.Equal(0.5, WorkingDay.Progress(new DateTime(2026, 12, 7, 12, 0, 0), "08:00-16:00", week));
            Assert.Null(WorkingDay.Progress(new DateTime(2026, 12, 6, 12, 0, 0), "08:00-16:00", week));   // Sunday
            Assert.Null(WorkingDay.Progress(new DateTime(2026, 12, 25, 12, 0, 0), "08:00-16:00", week)); // Christmas Day
            Assert.Equal("1 h 30 min left of the working day", WorkingDay.Describe(new DateTime(2026, 12, 7, 14, 30, 0), "08:00-16:00", week));
            Assert.Equal("Christmas Day: no working day", WorkingDay.Describe(new DateTime(2026, 12, 25), "08:00-16:00", week));
            Assert.Null(WorkingDay.Progress(new DateTime(2026, 12, 7), "16:00-08:00", week));
        }

        [Fact]
        public void TimeSyncRule()
        {
            const string ok = "Source: pool.ntp.org,0x9 \nPhase Offset: 0.0100188s\nLast Sync Error: 2 (The computer did not resync because only stale time data was available.)\nTime since Last Good Sync Time: 2314.2696993s\n";
            var s = TimeSyncStatus.Parse(ok);
            Assert.Equal("pool.ntp.org,0x9", s.Source);
            Assert.Equal(2, s.LastSyncError);
            Assert.Null(s.AlertMessage());   // failed once, good sync 38 min ago

            Assert.Equal("The clock is 1 min 30 s off from the time server pool.ntp.org.",
                         TimeSyncStatus.Parse("Source: pool.ntp.org,0x9\nPhase Offset: -90.5s\n").AlertMessage());
            Assert.Null(TimeSyncStatus.Parse("Kilde: lokal\n"));

            // 10 Dec 2026: "not synced" or a day of failed syncs only makes it measure; an alert needs a measured offset
            var cmos = TimeSyncStatus.Parse("Source: Local CMOS Clock\nPhase Offset: 0.0000000s\n");
            Assert.True(cmos.Suspect);
            Assert.Null(cmos.AlertMessage());                                        // the server did not answer
            Assert.Null(cmos.AlertMessage(TimeSpan.FromSeconds(2.08), "time.windows.com"));   // the 10 Dec case
            Assert.Equal("The clock is 1 min 15 s off from the time server time.windows.com.\nWindows' time service has not synced since it last started.",
                         cmos.AlertMessage(TimeSpan.FromSeconds(-75.4), "time.windows.com"));
            var failed = TimeSyncStatus.Parse("Source: x\nLast Sync Error: 1 (The computer did not resync because no time data was available.)\nTime since Last Good Sync Time: 200000s\n");
            Assert.True(failed.Suspect);
            Assert.Null(failed.AlertMessage());
            Assert.Equal("The clock is 1 h 2 min off from the time server pool.ntp.org.\nWindows' last time sync failed:\nThe computer did not resync because no time data was available.",
                         failed.AlertMessage(TimeSpan.FromMinutes(62), "pool.ntp.org"));
            Assert.Equal("The clock is 3 d 4 h off from the time server x.", TimeSyncStatus.OffsetSentence(new TimeSpan(-3, -4, -5, 0), "x"));
            Assert.False(s.Suspect);
            Assert.Null(s.AlertMessage(TimeSpan.FromMinutes(5), "x"));                // not suspect: no measuring asked
        }

        [Fact]
        public void TimeCheckParsing()
        {
            const string chart = "Tracking time.windows.com [20.101.57.9:123].\r\nCollecting 3 samples.\r\nThe current time is 10.12.2026 10:11:59.\r\n"
                                 + "10:11:59, +02.0828977s\r\n10:12:01, +02.0838886s\r\n10:12:03, -01,5s\r\n";
            Assert.Equal(2.0828977, TimeCheck.ParseStripchart(chart).Value.TotalSeconds, 5);
            Assert.Null(TimeCheck.ParseStripchart("Tracking x [1.2.3.4:123].\nCollecting 3 samples.\n10:11:59, error: 0x800705B4\n"));
            Assert.Null(TimeCheck.ParseStripchart(""));

            Assert.Equal("time.windows.com", TimeCheck.FirstServer("time.windows.com,0x9"));
            Assert.Equal("ntp.uio.no", TimeCheck.FirstServer(" ntp.uio.no,0x8 pool.ntp.org,0x9"));
            Assert.Equal("time.windows.com", TimeCheck.FirstServer(null));
            Assert.Equal("time.windows.com", TimeCheck.FirstServer("  "));

            // 0x80070426 is Win32 error 1062, "the service has not been started" (worded in the Windows language)
            Assert.False(string.IsNullOrWhiteSpace(TimeCheck.ErrorText(unchecked((int)0x80070426))));
            Assert.StartsWith(new System.ComponentModel.Win32Exception(1062).Message.Trim().TrimEnd('.'), TimeCheck.ErrorText(unchecked((int)0x80070426)));
            Assert.EndsWith(".", TimeCheck.ErrorText(unchecked((int)0x80070426)));
            Assert.Equal("Reason. (w32tm /resync, code 0x80070426)", TimeCheck.FailureText(unchecked((int)0x80070426), "Reason."));
            Assert.Contains("ended with code 0x00000005", TimeCheck.FailureText(5, null));
        }
    }
}
