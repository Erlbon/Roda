using Xunit;

namespace Roda.ActionCentre.Tests
{
    // The owner, 9 Dec 2026: "The pinned sidebar panel is overlapping even mstsc in fullscreen. That is not good"
    public class FullscreenYieldTests
    {
        [Fact]
        public void PinnedPanel_hidesForFullscreen_andComesBackAfter()
        {
            var y = new FullscreenYield();
            Assert.Equal(YieldAction.Hide, y.Update(pinned: true, shown: true, fullscreenHere: true));
            Assert.True(y.Yielded);
            Assert.Equal(YieldAction.None, y.Update(pinned: true, shown: false, fullscreenHere: true));   // a second full-screen program
            Assert.Equal(YieldAction.Return, y.Update(pinned: true, shown: false, fullscreenHere: false));
            Assert.False(y.Yielded);
            Assert.Equal(YieldAction.None, y.Update(pinned: true, shown: true, fullscreenHere: false));
        }

        [Fact]
        public void UnpinnedPanel_isLeftToTheEdgeRules()
        {
            var y = new FullscreenYield();
            Assert.Equal(YieldAction.None, y.Update(pinned: false, shown: true, fullscreenHere: true));
            Assert.Equal(YieldAction.None, y.Update(pinned: false, shown: false, fullscreenHere: false));
        }

        [Fact]
        public void UnpinnedWhileHidden_staysShut()
        {
            var y = new FullscreenYield();
            y.Update(pinned: true, shown: true, fullscreenHere: true);
            Assert.Equal(YieldAction.None, y.Update(pinned: false, shown: false, fullscreenHere: false));
            Assert.False(y.Yielded);
        }

        [Fact]
        public void OpenedByHandWhileHidden_isNotOpenedTwice()
        {
            var y = new FullscreenYield();
            y.Update(pinned: true, shown: true, fullscreenHere: true);
            Assert.Equal(YieldAction.None, y.Update(pinned: true, shown: true, fullscreenHere: true));   // opened by hand: left open
            Assert.Equal(YieldAction.None, y.Update(pinned: true, shown: true, fullscreenHere: false));
        }

        [Fact]
        public void FullscreenOnAnotherScreen_changesNothing()
        {
            var y = new FullscreenYield();
            Assert.Equal(YieldAction.None, y.Update(pinned: true, shown: true, fullscreenHere: false));
            Assert.False(y.Yielded);
        }
    }
}
