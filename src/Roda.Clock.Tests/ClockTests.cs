using System;
using System.Globalization;
using System.Linq;
using Roda.Clock;
using Xunit;

namespace Roda.Clock.Tests
{
    public class IsoWeekTests
    {
        [Theory]
        [InlineData(2026, 1, 1, 1)]     // Thursday: week 1
        [InlineData(2027, 1, 1, 53)]    // Friday: still 2026's week 53
        [InlineData(2024, 12, 30, 1)]   // Monday: 2025's week 1
        [InlineData(2026, 12, 6, 49)]
        public void WeekOfYear(int y, int m, int d, int week) => Assert.Equal(week, IsoWeek.Of(new DateTime(y, m, d)));

        [Fact]
        public void ReplacesUnquotedW()
        {
            var date = new DateTime(2026, 1, 5);   // week 2
            Assert.Equal("'2' ddd", IsoWeek.ApplyToFormat("W ddd", date));
            Assert.Equal("'02'", IsoWeek.ApplyToFormat("WW", date));
            Assert.Equal("'W' '2'", IsoWeek.ApplyToFormat("'W' W", date));
            Assert.Equal("\\W", IsoWeek.ApplyToFormat("\\W", date));
            Assert.Equal("w2 Mon", IsoWeek.Format(date, "'w'W ddd", CultureInfo.InvariantCulture));
        }

        [Fact]
        public void ComposeAndReadBack()
        {
            var o = new ClockFormatOptions { Hours24 = true, Seconds = true, Weekday = true, Date = true, WeekNumber = true };
            string f = o.Compose();
            Assert.Equal("'w'W ddd d MMM HH:mm:ss", f);
            var back = ClockFormatOptions.TryParse(f);
            Assert.NotNull(back);
            Assert.True(back.Seconds && back.WeekNumber && back.Date);
            Assert.Null(ClockFormatOptions.TryParse("yyyy HH"));
            Assert.Equal("h:mm tt", new ClockFormatOptions { Hours24 = false, Weekday = false }.Compose());
        }

        [Fact]
        public void YearComposesAndReadsBack()
        {
            var o = new ClockFormatOptions { Weekday = true, Date = true, Year = true };
            string f = o.Compose();
            Assert.Equal("ddd d MMM yyyy HH:mm", f);
            Assert.Equal("Mon 7 Dec 2026 14:05", new DateTime(2026, 12, 7, 14, 5, 0).ToString(f, CultureInfo.InvariantCulture));
            var back = ClockFormatOptions.TryParse(f);
            Assert.NotNull(back);
            Assert.True(back.Year && back.Date && back.Weekday);
            Assert.Equal(f, back.Compose());
            // Year without Date still shows the date: the year belongs to it
            Assert.Equal("d MMM yyyy HH:mm", new ClockFormatOptions { Weekday = false, Year = true }.Compose());
        }

        [Fact]
        public void EveryFormatMadeBeforeYearReadsBackTheSame()
        {
            foreach (bool h in new[] { true, false })
            foreach (bool s in new[] { false, true })
            foreach (bool d in new[] { true, false })
            foreach (bool dt in new[] { false, true })
            foreach (bool w in new[] { false, true })
            {
                var old = new ClockFormatOptions { Hours24 = h, Seconds = s, Weekday = d, Date = dt, WeekNumber = w };
                var back = ClockFormatOptions.TryParse(old.Compose());
                Assert.NotNull(back);
                Assert.False(back.Year);
                Assert.Equal((h, s, d, dt, w), (back.Hours24, back.Seconds, back.Weekday, back.Date, back.WeekNumber));
            }
            Assert.False(ClockFormatOptions.TryParse("ddd HH:mm").Year);   // the default
            Assert.Null(ClockFormatOptions.TryParse("ddd yyyy HH:mm"));      // a year alone is someone's own
        }
    }

    public class FaceTests
    {
        [Fact]
        public void Beats()
        {
            Assert.Equal("@000", ClockFaces.Beats(new DateTime(2026, 1, 1, 23, 0, 0, DateTimeKind.Utc)));
            Assert.Equal("@500", ClockFaces.Beats(new DateTime(2026, 1, 1, 11, 0, 0, DateTimeKind.Utc)));
            Assert.Equal("@999", ClockFaces.Beats(new DateTime(2026, 1, 1, 22, 59, 59, DateTimeKind.Utc)));
        }

        [Fact]
        public void FrenchDecimal()
        {
            Assert.Equal("5:00", ClockFaces.FrenchDecimal(new DateTime(2026, 1, 1, 12, 0, 0)));
            Assert.Equal("0:00:00", ClockFaces.FrenchDecimal(new DateTime(2026, 1, 1), true));
            Assert.Equal("7:50", ClockFaces.FrenchDecimal(new DateTime(2026, 1, 1, 18, 0, 0)));
        }

        [Fact]
        public void Hexadecimal()
        {
            Assert.Equal("8_00_0", ClockFaces.Hexadecimal(new DateTime(2026, 1, 1, 12, 0, 0)));
            Assert.Equal("0_00_0", ClockFaces.Hexadecimal(new DateTime(2026, 1, 1)));
            Assert.Equal("F_FF_F", ClockFaces.Hexadecimal(new DateTime(2026, 1, 1, 23, 59, 59)));
        }

        [Fact]
        public void BinaryColumns()
        {
            var cols = ClockFaces.BinaryColumns(new DateTime(2026, 1, 1, 19, 45, 3));
            Assert.Equal(6, cols.Count);
            Assert.Equal(new[] { false, false, false, true }, cols[0]);   // 1
            Assert.Equal(new[] { true, false, false, true }, cols[1]);    // 9
            Assert.Equal(new[] { false, false, true, true }, cols[5]);    // 3
            Assert.Equal(4, ClockFaces.BinaryColumns(DateTime.Today, false).Count);
        }

        [Theory]
        [InlineData(10, 0, "ten o'clock")]
        [InlineData(10, 4, "five past ten")]
        [InlineData(15, 31, "half past three")]
        [InlineData(15, 41, "twenty to four")]
        [InlineData(11, 45, "quarter to twelve")]
        [InlineData(23, 58, "twelve o'clock")]
        [InlineData(0, 25, "twenty-five past twelve")]
        public void Words(int h, int m, string words) => Assert.Equal(words, ClockFaces.Words(new DateTime(2026, 1, 1, h, m, 0)));
    }

    public class HolidayTests
    {
        [Theory]
        [InlineData(2024, 3, 31)]
        [InlineData(2025, 4, 20)]
        [InlineData(2026, 4, 5)]
        [InlineData(2027, 3, 28)]
        [InlineData(2038, 4, 25)]
        public void Easter(int y, int m, int d) => Assert.Equal(new DateTime(y, m, d), NorwayHolidays.EasterSunday(y));

        [Fact]
        public void TwelveDaysIn2026()
        {
            var days = NorwayHolidays.For(2026);
            Assert.Equal(12, days.Count);
            Assert.Equal("Constitution Day", NorwayHolidays.NameOf(new DateTime(2026, 5, 17)));
            Assert.Equal("Ascension Day", NorwayHolidays.NameOf(new DateTime(2026, 5, 14)));
            Assert.Equal("Whit Monday", NorwayHolidays.NameOf(new DateTime(2026, 5, 25)));
            Assert.False(NorwayHolidays.IsHoliday(new DateTime(2026, 12, 24)));
        }

        [Fact]
        public void WorkingDays()
        {
            var w = new WorkingWeek();
            // after Sun 29 Mar 2026 up to Tue 7 Apr: Mon 30, Tue 31, Wed 1 and Tue 7 (Easter Thu-Mon and the weekend are off)
            Assert.Equal(4, w.Between(new DateTime(2026, 3, 29), new DateTime(2026, 4, 7)));
        }

        [Fact]
        public void WorkingDaysPlainWeek()
        {
            var w = new WorkingWeek();
            Assert.Equal(5, w.Between(new DateTime(2026, 12, 6), new DateTime(2026, 12, 13)));
            Assert.Equal(0, w.Between(new DateTime(2026, 12, 13), new DateTime(2026, 12, 6)));
            var four = WorkingWeek.Parse("Fri;Sat;Sun");
            Assert.Equal(4, four.Between(new DateTime(2026, 12, 6), new DateTime(2026, 12, 13)));
        }
    }
}
