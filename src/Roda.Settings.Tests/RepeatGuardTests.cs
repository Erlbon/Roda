using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class RepeatGuardTests
    {
        [Fact]
        public void First_press_acts_and_auto_repeats_do_not_until_the_key_is_let_go()
        {
            bool held = true;
            var guard = new RepeatGuard(() => held);

            Assert.True(guard.Accept());
            Assert.False(guard.Accept());   // auto-repeat while held
            guard.Poll();
            Assert.False(guard.Accept());   // still held

            held = false;
            guard.Poll();
            Assert.False(guard.Waiting);

            held = true;
            Assert.True(guard.Accept());    // a new press
        }
    }
}
