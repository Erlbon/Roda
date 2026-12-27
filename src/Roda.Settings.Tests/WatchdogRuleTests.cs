using System;
using System.IO;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class WatchdogRuleTests
    {
        private const long Minute = 60_000;

        // Seen in the VM (13 Dec 2026): Windows restarted Roda both times before the watchdog looked
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SecondUnexpectedEndWithinFiveMinutes_SafeMode(bool windowsRestartedIt)
        {
            var rule = new WatchdogRule();
            var first = windowsRestartedIt ? WatchdogStep.Follow : WatchdogStep.Start;
            Assert.Equal(first, rule.AfterEnd(handedOver: false, windowsRestartedIt, endedMs: 1_000));
            Assert.Equal(WatchdogStep.Safe, rule.AfterEnd(handedOver: false, windowsRestartedIt, endedMs: 4 * Minute));
        }

        [Theory]
        [InlineData(true, true, true)]
        [InlineData(true, false, false)]   // Explorer did not come: Roda goes on, or the screen stays black
        [InlineData(false, true, false)]
        public void ShiftAtSignIn_StopsRodaOnlyWhenExplorerCame(bool shift, bool came, bool stops)
        {
            bool tried = false;
            Assert.Equal(stops, WatchdogRule.StopsForExplorer(shift, () => { tried = true; return came; }));
            Assert.Equal(shift, tried);
        }

        [Theory]
        [InlineData(KeepAnswer.Waiting, false, true)]    // Roda could not stay up before anybody said yes
        [InlineData(KeepAnswer.Waiting, true, false)]    // /quit is no answer: the rescue panel, as always
        [InlineData(KeepAnswer.Explorer, true, true)]
        [InlineData(KeepAnswer.Keep, false, false)]
        [InlineData(KeepAnswer.NotAsked, false, false)]
        public void ExplorerForGood_OnlyWithoutAYes_AndNotAfterAnEndOnPurpose(KeepAnswer answer, bool onPurpose, bool forGood) =>
            Assert.Equal(forGood, WatchdogRule.GivesWayForGood(answer, onPurpose));

        // 1859A: with nobody to start Explorer, a Roda that ended would leave a black screen
        [Fact]
        public void ExplorerIsAskedForOnlyWhileAWatchdogIsThere()
        {
            string name = "Roda.Tests." + Guid.NewGuid().ToString("N");
            Assert.False(ExplorerRequest.Make(name));
            using (var watchdog = new ExplorerRequest(name))
            {
                Assert.False(watchdog.IsMade);
                Assert.True(ExplorerRequest.Make(name));
                Assert.True(watchdog.IsMade);
            }
            Assert.False(ExplorerRequest.Make(name));
        }

        [Fact]
        public void ARodaThatDoesNotMakeWayInTime_IsOverdue_UntilTheRequestIsTakenBack()
        {
            string name = "Roda.Tests." + Guid.NewGuid().ToString("N");
            using var watchdog = new ExplorerRequest(name);
            Assert.False(watchdog.IsOverdue(0));
            ExplorerRequest.Make(name);
            Assert.False(watchdog.IsOverdue(Minute));   // seen first now
            Assert.False(watchdog.IsOverdue(Minute + ExplorerRequest.EndWithinMs - 1));
            Assert.True(watchdog.IsOverdue(Minute + ExplorerRequest.EndWithinMs));
            watchdog.TakeBack();
            Assert.False(watchdog.IsOverdue(3 * Minute));
        }

        [Fact]
        public void EndsMoreThanFiveMinutesApart_RodaAgain()
        {
            var rule = new WatchdogRule();
            rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 1_000);
            Assert.Equal(WatchdogStep.Start, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 6 * Minute));
        }

        [Fact]
        public void FifthEndInTheSession_SafeModeEvenWhenSpreadOut()
        {
            var rule = new WatchdogRule();
            for (int i = 0; i < 4; i++)
                Assert.Equal(WatchdogStep.Start, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: i * 10 * Minute));
            Assert.Equal(WatchdogStep.Safe, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 40 * Minute));
        }

        [Fact]
        public void SafeModeEndingWithinFiveMinutes_Explorer()
        {
            var rule = new WatchdogRule();
            rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 1_000);
            Assert.Equal(WatchdogStep.Safe, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 2_000));
            Assert.Equal(WatchdogStep.Explorer, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 2_000 + 3 * Minute));
        }

        [Fact]
        public void SafeModeThatRanLong_StartsSafeAgain()
        {
            var rule = new WatchdogRule();
            rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 1_000);
            rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 2_000);
            Assert.Equal(WatchdogStep.Safe, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 20 * Minute));
        }

        [Fact]
        public void StartedInSafeModeAtSignIn_EndingWithinFiveMinutes_Explorer()
        {
            var rule = new WatchdogRule(startedSafe: true, nowMs: 100_000);
            Assert.Equal(WatchdogStep.Explorer, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 100_000 + Minute));
        }

        [Fact]
        public void RodasOwnRestart_IsNotCounted()
        {
            var rule = new WatchdogRule();
            Assert.Equal(WatchdogStep.Follow, rule.AfterEnd(handedOver: true, otherRoda: true, endedMs: 1_000));
            Assert.Equal(WatchdogStep.Follow, rule.AfterEnd(handedOver: true, otherRoda: true, endedMs: 2_000));
            Assert.Equal(WatchdogStep.Start, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 3_000));
        }

        [Fact]
        public void RodasOwnRestartThatBroughtNoCopy_IsCounted()
        {
            var rule = new WatchdogRule();
            Assert.Equal(WatchdogStep.Start, rule.AfterEnd(handedOver: true, otherRoda: false, endedMs: 1_000));
            Assert.Equal(WatchdogStep.Safe, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 2_000));
        }
    }

    public class HangWatchTests
    {
        [Fact]
        public void SilentTwentySecondsAfterTheFirstMinute_Hung()
        {
            var watch = new HangWatch(startedMs: 0);
            Assert.False(watch.IsHung(answered: false, nowMs: 70_000));
            Assert.False(watch.IsHung(answered: false, nowMs: 89_000));
            Assert.True(watch.IsHung(answered: false, nowMs: 90_000));
        }

        [Fact]
        public void AnAnswerStartsTheCountAgain()
        {
            var watch = new HangWatch(startedMs: 0);
            Assert.False(watch.IsHung(false, 70_000));
            Assert.False(watch.IsHung(true, 85_000));
            Assert.False(watch.IsHung(false, 90_000));
            Assert.False(watch.IsHung(false, 105_000));
            Assert.True(watch.IsHung(false, 110_000));
        }

        [Fact]
        public void SilentBeforeAndAfterThePcSlept_IsNotHungUntilTwentySecondsAwake()
        {
            var watch = new HangWatch(startedMs: 0);
            const long woke = 8 * 3_600_000;
            Assert.False(watch.IsHung(false, 70_000));
            Assert.False(watch.IsHung(false, woke));
            Assert.False(watch.IsHung(false, woke + 10_000));
            Assert.True(watch.IsHung(false, woke + 20_000));
        }

        [Fact]
        public void SilenceInTheFirstMinute_IsLeftAlone()
        {
            var watch = new HangWatch(startedMs: 0);
            Assert.False(watch.IsHung(false, 10_000));
            Assert.False(watch.IsHung(false, 59_000));
            Assert.False(watch.IsHung(false, 70_000));
        }
    }

    public class SignInHistoryTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "roda-signin-" + Guid.NewGuid().ToString("N"));
        private string HistoryFile => Path.Combine(_folder, "signins.txt");

        public void Dispose()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, true);
        }

        [Fact]
        public void TwoSignInsInExplorerThenOneThatEndedWell_StartsOver()
        {
            Assert.Equal(0, SignInHistory.EndedInExplorer(HistoryFile));
            SignInHistory.RecordExplorer(HistoryFile);
            SignInHistory.RecordExplorer(HistoryFile);
            Assert.Equal(SignInHistory.ExplorerSignInsBeforeSafeMode, SignInHistory.EndedInExplorer(HistoryFile));
            SignInHistory.RecordWell(HistoryFile);
            Assert.Equal(0, SignInHistory.EndedInExplorer(HistoryFile));
        }
    }
}
