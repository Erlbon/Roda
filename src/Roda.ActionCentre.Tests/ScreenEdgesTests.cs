using System.Drawing;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class ScreenEdgesTests
    {
        // The owner's desk (6 Dec 2026): main screen, one above it (10 px to the right), one to its left, a small one top left.
        private static readonly Rectangle Main = new Rectangle(0, 0, 2560, 1440);
        private static readonly Rectangle Above = new Rectangle(10, -1440, 2560, 1440);
        private static readonly Rectangle Left = new Rectangle(-2560, -14, 2560, 1440);
        private static readonly Rectangle Small = new Rectangle(-2560, -1454, 2048, 1152);
        private static readonly Rectangle[] Desk = { Main, Above, Left, Small };

        [Fact]
        public void RightEdges_onErlendsDesk_mainAboveAndSmallAreFree()
        {
            Assert.True(ScreenEdges.RightEdgeIsFree(Main, Desk));
            Assert.True(ScreenEdges.RightEdgeIsFree(Above, Desk));
            Assert.True(ScreenEdges.RightEdgeIsFree(Small, Desk));
            Assert.False(ScreenEdges.RightEdgeIsFree(Left, Desk));   // meets the main screen
        }

        [Fact]
        public void LeftEdges_onErlendsDesk_mainIsNotFree()
        {
            Assert.False(ScreenEdges.LeftEdgeIsFree(Main, Desk));
            Assert.True(ScreenEdges.LeftEdgeIsFree(Left, Desk));
            Assert.True(ScreenEdges.LeftEdgeIsFree(Small, Desk));
        }

        [Fact]
        public void OneScreen_bothEdgesFree()
        {
            Assert.True(ScreenEdges.RightEdgeIsFree(Main, new[] { Main }));
            Assert.True(ScreenEdges.LeftEdgeIsFree(Main, new[] { Main }));
        }

        [Fact]
        public void ScreenBeyondOnlyAlongPartOfTheEdge_isNotFree()
        {
            var lower = new Rectangle(2560, 1000, 1920, 1080);   // overlaps the main screen's right edge from y 1000
            Assert.False(ScreenEdges.RightEdgeIsFree(Main, new[] { Main, lower }));
        }

        [Fact]
        public void FullscreenProgram_countsOnlyOnItsOwnScreen()
        {
            var remoteDesktopOnLeft = new Rectangle(-2560, -14, 2560, 1440);   // the live test, 6 Dec 2026
            Assert.False(ScreenEdges.HasFullscreenProgram(Main, new[] { remoteDesktopOnLeft }));   // only touches x = 0
            Assert.True(ScreenEdges.HasFullscreenProgram(Left, new[] { remoteDesktopOnLeft }));
            Assert.True(ScreenEdges.HasFullscreenProgram(Main, new[] { remoteDesktopOnLeft, Main }));
            Assert.False(ScreenEdges.HasFullscreenProgram(Main, new Rectangle[0]));
        }

        [Fact]
        public void ScreenTouchingOnlyAtACorner_leavesTheEdgeFree()
        {
            var diagonal = new Rectangle(2560, 1440, 1920, 1080);
            Assert.True(ScreenEdges.RightEdgeIsFree(Main, new[] { Main, diagonal }));
        }
    }
}
