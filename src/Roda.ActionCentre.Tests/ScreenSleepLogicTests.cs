using Xunit;

namespace Roda.ActionCentre.Tests
{
    /// <summary>The warning before the screens sleep: up for the last fifteen seconds only, and never where it would be up all the time.</summary>
    public class ScreenSleepLogicTests
    {
        [Theory]
        [InlineData(60u, 44.9, null)]    // more than fifteen seconds to go
        [InlineData(60u, 45.0, 15.0)]
        [InlineData(60u, 52.5, 7.5)]
        [InlineData(60u, 60.0, null)]    // the screens are off now
        [InlineData(60u, 400.0, null)]
        public void The_warning_is_up_for_the_last_fifteen_seconds(uint timeout, double idle, double? left)
        {
            Assert.Equal(left, ScreenSleepLogic.Remaining(timeout, idle));
        }

        [Theory]
        [InlineData(0u)]     // never
        [InlineData(15u)]    // the whole wait would be the warning
        public void A_plan_that_never_turns_the_screens_off_or_does_so_at_once_gets_no_warning(uint timeout)
        {
            Assert.Null(ScreenSleepLogic.Remaining(timeout, 10));
        }
    }
}
