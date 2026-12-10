using System;
using System.Globalization;
using System.Linq;
using Roda.Clock;
using Xunit;

namespace Roda.Clock.Tests
{
    // 10 Dec 2026 (2631A-2636A): the menu bar clock retired into the status panel's block; its hover card, copy lines
    // and folded faces as words.
    public class ClockCardTests
    {
        private static readonly DateTime Moment = new DateTime(2026, 12, 10, 14, 20, 5, DateTimeKind.Local);

        [Fact]
        public void Card_title_is_the_full_date()
            => Assert.Equal("Thursday 10 December 2026", ClockCard.CardTitle(Moment));

        [Fact]
        public void Card_lines_in_the_order_of_the_old_box()
        {
            var lines = ClockCard.CardLines(Moment, Moment.AddHours(-3).AddMinutes(-12), false, "Work: 2 h 40 min left", "27 November 2026  Julian");
            Assert.Equal(5, lines.Count);
            Assert.Equal("Week 50, day 344 of 365", lines[0]);
            Assert.StartsWith("UTC ", lines[1]);
            Assert.Equal(9, lines[1].Length);   // "UTC hh:mm", no seconds
            Assert.Equal("Signed in 11:08 (3 h 12 min ago)", lines[2]);
            Assert.Equal("Work: 2 h 40 min left", lines[3]);
            Assert.Equal("27 November 2026  Julian", lines[4]);
        }

        [Fact]
        public void Card_leaves_out_the_working_day_and_the_other_calendar_when_not_given()
        {
            var lines = ClockCard.CardLines(Moment, Moment.AddDays(-2).AddHours(-4), true, null, "");
            Assert.Equal(3, lines.Count);
            Assert.Equal(12, lines[1].Length);   // "UTC hh:mm:ss" with the seconds tick
            Assert.Equal("Signed in 8 Dec 10:20 (2 d 4 h ago)", lines[2]);
        }

        [Fact]
        public void Copy_formats_first_is_the_local_one_and_lines_read_as_before()
        {
            var formats = ClockCard.CopyFormats(Moment, CultureInfo.GetCultureInfo("nb-NO"));
            Assert.Equal(new[] { "Local", "ISO 8601", "Long date", "Unix time" }, formats.Select(f => f.Label).ToArray());
            Assert.Equal("10.12.2026 14:20:05", formats[0].Text);
            Assert.StartsWith("2026-12-10T14:20:05", formats[1].Text);
            Assert.Equal("Copy local:   x", ClockCard.CopyLine("Local", "x"));
            Assert.Equal("Copy long date:   x", ClockCard.CopyLine("Long date", "x"));
            Assert.Equal("Copy ISO 8601:   x", ClockCard.CopyLine("ISO 8601", "x"));
            Assert.Equal("Copy Unix time:   x", ClockCard.CopyLine("Unix time", "x"));
        }

        [Fact]
        public void World_rows_say_unknown_for_a_zone_Windows_lacks()
        {
            var rows = ClockCard.WorldRows(Moment, new[] { new WorldClock { Name = "Nowhere", ZoneId = "No/Such_Zone" } });
            Assert.Single(rows);
            Assert.Equal(("Nowhere", "unknown zone", ""), rows[0]);
        }

        [Fact]
        public void World_rows_give_the_time_there()
        {
            var rows = ClockCard.WorldRows(Moment, new[] { new WorldClock { Name = "UTC", ZoneId = "UTC" } });
            Assert.Equal("UTC", rows[0].Name);
            Assert.StartsWith(Moment.ToUniversalTime().ToString("HH:mm", CultureInfo.InvariantCulture), rows[0].Time);
        }

        [Fact]
        public void Folded_faces_as_text()
        {
            Assert.Equal("twenty past two", ClockCard.FaceText(ClockFace.Words, Moment, "HH:mm"));
            Assert.Equal(ClockFaces.Hexadecimal(Moment), ClockCard.FaceText(ClockFace.Hex, Moment, "HH:mm"));
            Assert.Equal(ClockFaces.FrenchDecimal(Moment, true), ClockCard.FaceText(ClockFace.French, Moment, "HH:mm:ss"));
            Assert.StartsWith("@", ClockCard.FaceText(ClockFace.Beats, Moment, "HH:mm"));
            Assert.Null(ClockCard.FaceText(ClockFace.Round, Moment, "HH:mm"));
            Assert.Null(ClockCard.FaceText(ClockFace.Binary, Moment, "HH:mm"));
            Assert.Equal("14:20", ClockCard.FaceText(ClockFace.Text, Moment, "HH:mm", CultureInfo.InvariantCulture));
        }

        [Fact]
        public void Ago_reads_as_the_box_did()
        {
            Assert.Equal("0 min ago", ClockCard.Ago(TimeSpan.FromSeconds(-5)));
            Assert.Equal("1 h 5 min ago", ClockCard.Ago(TimeSpan.FromMinutes(65)));
        }
    }
}
