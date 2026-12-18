// Roda addition (18 Dec 2026). Licensed under the Apache License 2.0.
using Roda.ActionCentre;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class ScreenSleepLogicTests
    {
        [Theory]
        [InlineData(60u, 44.9, null)]   // not yet
        [InlineData(60u, 45.0, 15.0)]   // the warning starts 15 s before
        [InlineData(60u, 52.5, 7.5)]
        [InlineData(60u, 60.0, null)]   // the screens are off now, or something keeps them on: no warning
        [InlineData(60u, 400.0, null)]
        public void The_warning_covers_the_last_fifteen_seconds_before_the_screens_go_off(uint timeout, double idle, double? left)
        {
            Assert.Equal(left, ScreenSleepLogic.Remaining(timeout, idle));
        }

        [Theory]
        [InlineData(0u)]    // never
        [InlineData(15u)]   // too short to warn in
        public void No_warning_when_the_screens_never_go_off_or_go_off_too_soon(uint timeout)
        {
            Assert.Null(ScreenSleepLogic.Remaining(timeout, 10));
        }
    }
}
