using System.Drawing;
using System.Linq;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    /// <summary>The strips and panel places shared by the action centre (right) and the app bar (left, 1798A, 1799A).</summary>
    public class EdgeGeometryTests
    {
        // Erlend's desk (6 Dec 2026), as in ScreenEdgesTests.
        private static readonly Rectangle Main = new Rectangle(0, 0, 2560, 1440);
        private static readonly Rectangle Above = new Rectangle(10, -1440, 2560, 1440);
        private static readonly Rectangle Left = new Rectangle(-2560, -14, 2560, 1440);
        private static readonly Rectangle Small = new Rectangle(-2560, -1454, 2048, 1152);
        private static readonly Rectangle[] Desk = { Main, Above, Left, Small };

        [Fact]
        public void LeftStrips_everyScreenOnErlendsDesk_alsoWhereTheLeftEdgeMeetsAnotherScreen()
        {
            var strips = EdgeGeometry.ScreensWithStrip(PanelSide.Left, Desk);
            Assert.Equal(4, strips.Count);
            Assert.Contains(Main, strips);   // 1799A: the main screen's left edge meets the left screen
            Assert.False(ScreenEdges.LeftEdgeIsFree(Main, Desk));
        }

        [Fact]
        public void RightStrips_onlyFreeRightEdges_asBefore()
        {
            var strips = EdgeGeometry.ScreensWithStrip(PanelSide.Right, Desk);
            Assert.Equal(new[] { Main, Above, Small }, strips.ToArray());
        }

        [Fact]
        public void OneScreen_aStripOnBothSides()
        {
            Assert.Single(EdgeGeometry.ScreensWithStrip(PanelSide.Left, new[] { Main }));
            Assert.Single(EdgeGeometry.ScreensWithStrip(PanelSide.Right, new[] { Main }));
        }

        [Fact]
        public void PanelTarget_left_startsAtTheScreenEdge_betweenMenuBarAndRodaBar()
        {
            var strip = new Rectangle(0, 0, 10, 1440);              // an app bar spans the full height
            var workArea = new Rectangle(10, 29, 2550, 1363);        // below the 29 px menu bar, above RodaBar
            Rectangle r = EdgeGeometry.PanelTarget(PanelSide.Left, strip, workArea, 260);
            Assert.Equal(new Rectangle(0, 29, 260, 1363), r);
        }

        [Fact]
        public void PanelTarget_right_endsAtTheScreenEdge()
        {
            var strip = new Rectangle(2550, 0, 10, 1440);
            var workArea = new Rectangle(0, 29, 2550, 1363);
            Assert.Equal(new Rectangle(2180, 29, 380, 1363), EdgeGeometry.PanelTarget(PanelSide.Right, strip, workArea, 380));
        }

        [Fact]
        public void PanelTarget_pinnedStrip_stillAgainstTheScreenEdge()
        {
            // pinned, the strip is as wide as the panel (1796A): the panel covers exactly the reserved space
            var strip = new Rectangle(-2560, -14, 325, 1440);        // 260 dip at 125 %
            var workArea = new Rectangle(-2235, 15, 2235, 1363);
            Assert.Equal(new Rectangle(-2560, 15, 325, 1363), EdgeGeometry.PanelTarget(PanelSide.Left, strip, workArea, 325));
        }

        [Fact]
        public void SlideX_left_comesInFromBeyondTheLeftEdge()
        {
            var target = new Rectangle(0, 29, 260, 1000);
            Assert.Equal(-260, EdgeGeometry.SlideX(PanelSide.Left, target, 0));
            Assert.Equal(-130, EdgeGeometry.SlideX(PanelSide.Left, target, 0.5));
            Assert.Equal(0, EdgeGeometry.SlideX(PanelSide.Left, target, 1));
        }

        [Fact]
        public void SlideX_right_comesInFromBeyondTheRightEdge()
        {
            var target = new Rectangle(2180, 29, 380, 1000);
            Assert.Equal(2560, EdgeGeometry.SlideX(PanelSide.Right, target, 0));
            Assert.Equal(2180, EdgeGeometry.SlideX(PanelSide.Right, target, 1));
            Assert.Equal(2180, EdgeGeometry.SlideX(PanelSide.Right, target, 3));   // clamped
        }

        [Fact]
        public void InStrip_onlyBetweenMenuBarAndRodaBar()
        {
            var strip = new Rectangle(0, 0, 10, 1440);
            var workArea = new Rectangle(10, 29, 2550, 1363);
            Assert.True(EdgeGeometry.InStrip(strip, workArea, new Point(3, 600)));
            Assert.True(EdgeGeometry.InStrip(strip, workArea, new Point(9, 29)));
            Assert.False(EdgeGeometry.InStrip(strip, workArea, new Point(10, 600)));   // just past the strip
            Assert.False(EdgeGeometry.InStrip(strip, workArea, new Point(3, 10)));     // on the menu bar
            Assert.False(EdgeGeometry.InStrip(strip, workArea, new Point(3, 1400)));   // on RodaBar
        }

        [Fact]
        public void AtScreenEdge_withoutStrips_theOuterTwoPixels()
        {
            var screen = new Rectangle(0, 0, 1920, 1080);
            var wa = new Rectangle(0, 29, 1920, 1003);
            Assert.True(EdgeGeometry.AtScreenEdge(PanelSide.Left, screen, wa, new Point(0, 500)));
            Assert.True(EdgeGeometry.AtScreenEdge(PanelSide.Left, screen, wa, new Point(1, 500)));
            Assert.False(EdgeGeometry.AtScreenEdge(PanelSide.Left, screen, wa, new Point(2, 500)));
            Assert.True(EdgeGeometry.AtScreenEdge(PanelSide.Right, screen, wa, new Point(1919, 500)));
            Assert.False(EdgeGeometry.AtScreenEdge(PanelSide.Right, screen, wa, new Point(1917, 500)));
            Assert.False(EdgeGeometry.AtScreenEdge(PanelSide.Left, screen, wa, new Point(0, 10)));
        }
    }
}
