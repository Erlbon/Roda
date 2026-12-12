using System;
using System.IO;
using System.Linq;
using Roda.Ai;
using Xunit;

namespace Roda.Ai.Tests
{
    /// <summary>The quota strip's reader and words (card 2751A, answer A of 12 Dec 2026).</summary>
    public class QuotaTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "roda-quota-" + Guid.NewGuid().ToString("N"));
        private string File_ => Path.Combine(_dir, "claude-code-cli.json");
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 12, 0, 8, 0, TimeSpan.FromHours(1));

        public QuotaTests() => Directory.CreateDirectory(_dir);
        public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

        private const string Good = @"{ ""schema"": 1, ""source"": ""claude-code-cli"", ""label"": ""Claude Code CLI (Max)"", ""plan"": ""Max"",
            ""writtenAt"": ""2026-12-12T00:07:03+01:00"",
            ""fiveHour"": { ""usedPercent"": 45, ""resetsAt"": ""2026-12-12T01:40:00+01:00"" },
            ""sevenDay"": { ""usedPercent"": 27.5, ""resetsAt"": ""2026-12-17T23:00:00+01:00"" } }";

        [Fact]
        public void NoFileIsUnknownWithNoNumber()
        {
            QuotaReading r = ClaudeQuota.Read(File_, Now);
            Assert.Equal(QuotaState.Unknown, r.State);
            Assert.Null(r.FiveHour);
            Assert.Contains("No quota file", r.Note);
        }

        [Fact]
        public void AGoodFileGivesTheNumbersTheLabelAndTheAge()
        {
            File.WriteAllText(File_, Good);
            QuotaReading r = ClaudeQuota.Read(File_, Now);
            Assert.Equal(QuotaState.Ok, r.State);
            Assert.Equal("Claude Code CLI (Max)", r.Label);
            Assert.Equal("Max", r.Plan);
            Assert.Equal(45, r.FiveHour.UsedPercent);
            Assert.Equal(27.5, r.SevenDay.UsedPercent);
            Assert.Equal(TimeSpan.FromSeconds(57), r.Age);
            Assert.False(r.IsStale);
        }

        [Fact]
        public void AReadingOlderThanAnHourIsStale()
        {
            File.WriteAllText(File_, Good);
            Assert.True(ClaudeQuota.Read(File_, Now.AddHours(3)).IsStale);
            Assert.False(ClaudeQuota.Read(File_, Now.AddMinutes(30)).IsStale);
        }

        [Fact]
        public void AWindowThatHasResetShowsNoOldNumber()
        {
            File.WriteAllText(File_, Good);
            QuotaReading r = ClaudeQuota.Read(File_, Now.AddMinutes(100));   // past 01:40
            Assert.True(r.FiveHour.ResetPassed);
            Assert.Null(r.FiveHour.UsedPercent);
            Assert.Equal("-", QuotaText.Percent(r.FiveHour));
            Assert.False(r.SevenDay.ResetPassed);
            Assert.Equal(27.5, r.SevenDay.UsedPercent);
        }

        [Fact]
        public void BrokenOrUnknownFormatsAreUnknown()
        {
            File.WriteAllText(File_, "{ broken");
            Assert.Equal(QuotaState.Unknown, ClaudeQuota.Read(File_, Now).State);
            File.WriteAllText(File_, @"{ ""schema"": 99 }");
            Assert.Equal(QuotaState.Unknown, ClaudeQuota.Read(File_, Now).State);
            File.WriteAllText(File_, @"{ ""schema"": 1, ""writtenAt"": ""not a time"" }");
            Assert.Equal(QuotaState.Unknown, ClaudeQuota.Read(File_, Now).State);
            File.WriteAllText(File_, "[1, 2]");
            Assert.Equal(QuotaState.Unknown, ClaudeQuota.Read(File_, Now).State);
        }

        [Fact]
        public void OneWindowAloneIsFineAndTheOtherIsNull()
        {
            File.WriteAllText(File_, @"{ ""schema"": 1, ""writtenAt"": ""2026-12-12T00:07:03+01:00"", ""fiveHour"": { ""usedPercent"": 10, ""resetsAt"": ""2026-12-12T01:40:00+01:00"" } }");
            QuotaReading r = ClaudeQuota.Read(File_, Now);
            Assert.Equal(QuotaState.Ok, r.State);
            Assert.Equal(10, r.FiveHour.UsedPercent);
            Assert.Null(r.SevenDay);
            Assert.Equal("Claude Code CLI", r.Label);   // no label in the file
        }

        [Fact]
        public void AFileWrittenInTheFutureHasAgeZero()
        {
            File.WriteAllText(File_, Good);
            Assert.Equal(TimeSpan.Zero, ClaudeQuota.Read(File_, Now.AddMinutes(-10)).Age);
        }

        [Fact]
        public void StruoHomeMovesTheFile()
        {
            string old = Environment.GetEnvironmentVariable("STRUO_HOME");
            try
            {
                Environment.SetEnvironmentVariable("STRUO_HOME", _dir);
                Assert.Equal(Path.Combine(_dir, "quota", "claude-code-cli.json"), ClaudeQuota.DefaultPath());
            }
            finally { Environment.SetEnvironmentVariable("STRUO_HOME", old); }
        }

        [Theory]
        [InlineData(10, "read just now", "Read just now, from a terminal session")]
        [InlineData(90, "read 1 min ago", "Read 1 min ago, from a terminal session")]
        [InlineData(720, "read 12 min ago", "Read 12 min ago, from a terminal session")]
        [InlineData(3 * 3600 + 120, "read 3 h ago", "Read 3 h ago, from a terminal session")]
        [InlineData(2 * 86400 + 5, "read 2 days ago", "Read 2 days ago, from a terminal session")]
        [InlineData(86400 + 5, "read 1 day ago", "Read 1 day ago, from a terminal session")]
        public void AgeIsSaidInTheLargestUnit(int seconds, string note, string line)
        {
            Assert.Equal(note, QuotaText.AgeNote(TimeSpan.FromSeconds(seconds)));
            Assert.Equal(line, QuotaText.ReadLine(TimeSpan.FromSeconds(seconds)));
        }

        [Fact]
        public void ResetIsAClockTimeWithinADayAndAFullDateLater()
        {
            DateTimeOffset soon = Now.AddHours(2);
            DateTimeOffset later = Now.AddDays(5);
            Assert.Equal(soon.ToLocalTime().ToString("HH:mm"), QuotaText.Reset(soon, Now));
            Assert.Equal(later.ToLocalTime().ToString("ddd d MMM HH:mm", System.Globalization.CultureInfo.InvariantCulture), QuotaText.Reset(later, Now));
        }

        [Fact]
        public void PercentIsRounded() =>
            Assert.Equal("28%", QuotaText.Percent(new QuotaWindow { UsedPercent = 27.5 }));

        [Fact]
        public void HoverBoxShowsLabelWindowsAndAge()
        {
            File.WriteAllText(File_, Good);
            var lines = QuotaText.HoverLines(ClaudeQuota.Read(File_, Now), Now);
            Assert.Equal("Claude Code CLI (Max)", lines[0]);
            Assert.StartsWith("5-hour: 45% used, resets ", lines[1]);
            Assert.StartsWith("Week: 28% used, resets ", lines[2]);
            Assert.Equal("Read just now, from a terminal session", lines[3]);
        }

        [Fact]
        public void HoverBoxOfAnUnknownQuotaSaysWhy()
        {
            var lines = QuotaText.HoverLines(ClaudeQuota.Read(File_, Now), Now);
            Assert.Equal("Quota unknown", lines[1]);
            Assert.Contains("No quota file", lines[2]);
            Assert.DoesNotContain(lines, l => l.Contains("%"));
        }
    }
}
