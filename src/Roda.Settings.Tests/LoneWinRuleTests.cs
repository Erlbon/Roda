// Roda addition (19 Dec 2026): when the keyboard hook takes a release for the Win key pressed alone.
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class LoneWinRuleTests
    {
        private const int Win = 0x5B, R = 0x52, L = 0x4C;
        private readonly LoneWinRule _rule = new LoneWinRule();

        [Fact]
        public void WinAlone_Counts()
        {
            _rule.Released(Win, true);
            _rule.Released(Win, true);   // held: Windows repeats the press
            Assert.True(_rule.Released(Win, false));
        }

        [Fact]
        public void WinWithAnotherKey_DoesNot()
        {
            _rule.Released(Win, true);
            _rule.Released(R, true);
            Assert.False(_rule.Released(R, false));
            Assert.False(_rule.Released(Win, false));
        }

        [Fact]
        public void TheNextPressAfterALock_StillCounts()
        {
            _rule.Released(Win, true);
            _rule.Released(L, true);   // Win+L: the releases go to the lock screen
            _rule.Released(Win, true);
            Assert.True(_rule.Released(Win, false));
        }
    }
}
