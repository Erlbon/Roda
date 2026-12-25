using System.Drawing;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class ScreenEdgesTests
    {
        // The owner's desk (6 Dec 2026): the main screen and the one to its left.
        private static readonly Rectangle Main = new Rectangle(0, 0, 2560, 1440);
        private static readonly Rectangle Left = new Rectangle(-2560, -14, 2560, 1440);

        [Fact]
        public void FullscreenProgram_countsOnlyOnItsOwnScreen()
        {
            var remoteDesktopOnLeft = new Rectangle(-2560, -14, 2560, 1440);   // the live test, 6 Dec 2026
            Assert.False(ScreenEdges.HasFullscreenProgram(Main, new[] { remoteDesktopOnLeft }));   // only touches x = 0
            Assert.True(ScreenEdges.HasFullscreenProgram(Left, new[] { remoteDesktopOnLeft }));
            Assert.True(ScreenEdges.HasFullscreenProgram(Main, new[] { remoteDesktopOnLeft, Main }));
            Assert.False(ScreenEdges.HasFullscreenProgram(Main, new Rectangle[0]));
        }
    }
}
