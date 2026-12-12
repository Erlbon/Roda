// Roda addition (12 Dec 2026, card 2751A): the Code bar's quota strip, from a quota reading to what the bar draws.
#if !RODAPE
using System;
using System.Linq;
using Roda.Ai;
using Roda.FeatureDesktops;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class QuotaBarTests
    {
        private static readonly DateTimeOffset Now = new DateTimeOffset(2026, 12, 12, 0, 8, 0, TimeSpan.FromHours(1));

        private static QuotaReading Ok(DateTimeOffset written, double? five, double? seven) => new QuotaReading
        {
            State = QuotaState.Ok,
            Label = "Claude Code CLI (Max)",
            WrittenAt = written,
            FiveHour = five == null ? null : new QuotaWindow { UsedPercent = five, ResetsAt = Now.AddMinutes(90) },
            SevenDay = seven == null ? null : new QuotaWindow { UsedPercent = seven, ResetsAt = Now.AddDays(5) },
        };

        [Fact]
        public void AFreshReadingShowsBothWindowsAndIsNotDim()
        {
            BarQuota q = AiQuotaBar.From(Ok(Now.AddMinutes(-1), 45, 27), Now);
            Assert.False(q.Unknown);
            Assert.False(q.Dim);
            Assert.Null(q.AgeNote);
            Assert.Equal(new[] { "5 h", "Week" }, q.Windows.Select(w => w.Name));
            Assert.Equal(new[] { "45%", "27%" }, q.Windows.Select(w => w.Text));
            Assert.Equal("Claude Code CLI (Max)", q.Lines[0]);
        }

        [Fact]
        public void AnOldReadingIsDimAndSaysHowOld()
        {
            BarQuota q = AiQuotaBar.From(Ok(Now.AddHours(-3), 45, 27), Now);
            Assert.True(q.Dim);
            Assert.Equal("read 3 h ago", q.AgeNote);
            Assert.Equal("45%", q.Windows[0].Text);   // still its number: the age says how far to trust it
        }

        [Fact]
        public void TheAgeFollowsTheClockNotTheTimeOfTheRead()
        {
            QuotaReading r = Ok(Now.AddMinutes(-1), 45, 27);
            AiQuotaBar.From(r, Now);
            BarQuota later = AiQuotaBar.From(r, Now.AddHours(2));
            Assert.Equal("read 2 h ago", later.AgeNote);
        }

        [Fact]
        public void AWindowWithNoNumberShowsADash()
        {
            QuotaReading r = Ok(Now.AddMinutes(-1), null, 27);
            r.FiveHour = new QuotaWindow { UsedPercent = null, ResetPassed = true, ResetsAt = Now.AddMinutes(-5) };
            BarQuota q = AiQuotaBar.From(r, Now);
            Assert.Equal("-", q.Windows[0].Text);
            Assert.Null(q.Windows[0].Percent);
            Assert.Equal("27%", q.Windows[1].Text);
        }

        [Fact]
        public void NoFileIsUnknownWithNoPercentAnywhere()
        {
            BarQuota q = AiQuotaBar.From(new QuotaReading { Note = "No quota file yet: a Claude Code terminal session writes it." }, Now);
            Assert.True(q.Unknown);
            Assert.Empty(q.Windows);
            Assert.DoesNotContain(q.Lines, l => l.Contains("%"));
            Assert.Contains(q.Lines, l => l.Contains("No quota file"));
        }

        [Fact]
        public void AFileWithNoLimitsInItIsUnknownToo()
        {
            BarQuota q = AiQuotaBar.From(Ok(Now.AddMinutes(-1), null, null), Now);
            Assert.True(q.Unknown);
            Assert.Contains(q.Lines, l => l.Contains("no limits"));
        }

        [Fact]
        public void TheKeyChangesWhenWhatIsDrawnChanges()
        {
            string a = AiQuotaBar.From(Ok(Now.AddMinutes(-1), 45, 27), Now).Key;
            string same = AiQuotaBar.From(Ok(Now.AddMinutes(-1), 45, 27), Now).Key;
            string other = AiQuotaBar.From(Ok(Now.AddMinutes(-1), 46, 27), Now).Key;
            Assert.Equal(a, same);
            Assert.NotEqual(a, other);
        }
    }
}
#endif
