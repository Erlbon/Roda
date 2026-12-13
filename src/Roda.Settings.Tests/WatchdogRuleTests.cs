using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class WatchdogRuleTests
    {
        // Seen in the VM (13 Dec 2026): Windows restarted Roda both times before the watchdog looked
        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public void SecondUnexpectedEndWithinAMinute_Explorer(bool windowsRestartedIt)
        {
            var rule = new WatchdogRule();
            var first = windowsRestartedIt ? WatchdogStep.Follow : WatchdogStep.Start;
            Assert.Equal(first, rule.AfterEnd(handedOver: false, windowsRestartedIt, endedMs: 1_000));
            Assert.Equal(WatchdogStep.Explorer, rule.AfterEnd(handedOver: false, windowsRestartedIt, endedMs: 13_000));
        }

        [Fact]
        public void EndsAMinuteApart_RodaAgain()
        {
            var rule = new WatchdogRule();
            rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 1_000);
            Assert.Equal(WatchdogStep.Start, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 61_000));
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
            Assert.Equal(WatchdogStep.Explorer, rule.AfterEnd(handedOver: false, otherRoda: false, endedMs: 2_000));
        }
    }
}
