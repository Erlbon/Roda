using System.Drawing;
using System.Linq;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    /// <summary>The strips and panel places shared by the action centre (right) and the app bar (left, 1798A, 1799A).</summary>
    public class EdgeGeometryTests
    {
        // The owner's desk (6 Dec 2026), as in ScreenEdgesTests.
        private static readonly Rectangle Main = new Rectangle(0, 0, 2560, 1440);
        private static readonly Rectangle Above = new Rectangle(10, -1440, 2560, 1440);
        private static readonly Rectangle Left = new Rectangle(-2560, -14, 2560, 1440);
        private static readonly Rectangle Small = new Rectangle(-2560, -1454, 2048, 1152);
        private static readonly Rectangle[] Desk = { Main, Above, Left, Small };

        [Fact]
        public void LeftStrips_everyScreenOnErlendsDesk_alsoWhereTheLeftEdgeMeetsAnotherScreen()
        {
            var strips = EdgeGeometry.ScreensWithStrip(PanelSide.Left, Desk, freeEdgeOnly: false);
            Assert.Equal(4, strips.Count);
            Assert.Contains(Main, strips);   // 1799A: the main screen's left edge meets the left screen
            Assert.False(ScreenEdges.LeftEdgeIsFree(Main, Desk));
        }

        [Fact]
        public void RightStrips_onlyFreeRightEdges_asBefore()
        {
            var strips = EdgeGeometry.ScreensWithStrip(PanelSide.Right, Desk, freeEdgeOnly: true);
            Assert.Equal(new[] { Main, Above, Small }, strips.ToArray());
        }

        [Fact]
        public void StatusPanelOnTheLeft_onlyFreeLeftEdges()
        {
            var strips = EdgeGeometry.ScreensWithStrip(PanelSide.Left, Desk, freeEdgeOnly: true);
            Assert.DoesNotContain(Main, strips);   // the main screen's left edge meets the left screen
            Assert.Contains(Left, strips);
        }

        [Fact]
        public void OneScreen_aStripOnBothSides()
        {
            Assert.Single(EdgeGeometry.ScreensWithStrip(PanelSide.Left, new[] { Main }, freeEdgeOnly: false));
            Assert.Single(EdgeGeometry.ScreensWithStrip(PanelSide.Right, new[] { Main }, freeEdgeOnly: true));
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
        public void VisibleSpan_closedPanelShowsOnlyTheRailOnItsOwnScreen()
        {
            // a 320 px window whose left edge is 40 px inside a 1024 px screen: the rest lies on the screen to the right
            Assert.Equal((0, 40), EdgeGeometry.VisibleSpan(984, 320, 0, 1024));
            Assert.Equal((0, 320), EdgeGeometry.VisibleSpan(704, 320, 0, 1024));   // open: all of it
            // on the left edge of a screen that has another to its left: the rail is the window's right 40 px
            Assert.Equal((280, 40), EdgeGeometry.VisibleSpan(-280, 320, 0, 1024));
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

        // ---- the rail's program icons (3060-3066, 14 Dec 2026): rows of 30 DIP, chevrons of 34 ----

        [Fact]
        public void RailIcons_twoSideBySide_andEveryIconFitsOnErlendsScreen_soNoChevrons()
        {
            Assert.Equal(8, RailLayout.RowsNeeded(15));   // his 15 program icons: 8 rows, the last one half full
            Assert.Equal(0, RailLayout.RowsNeeded(0));
            var space = RailLayout.Space(room: 300, rows: 8, rowHeight: 30, chevronHeight: 34);
            Assert.Equal((8, false, 240.0), space);   // 3064A: no chevrons when all fit
        }

        [Fact]
        public void RailIcons_moreThanFit_getChevrons_andTheSpaceNeverTakesTheFootsRoom()
        {
            var space = RailLayout.Space(room: 300, rows: 16, rowHeight: 30, chevronHeight: 34);
            Assert.Equal((7, true, 7 * 30 + 68.0), space);   // 32 icons: seven rows show between the chevrons

            // 3060: whatever is left, the space is never taller than it, so the foot below always keeps its room
            for (double room = 0; room <= 600; room += 7)
                for (int rows = 0; rows <= 20; rows++)
                    Assert.True(RailLayout.Space(room, rows, 30, 34).height <= room, $"room {room}, rows {rows}");

            Assert.Equal((0, false, 0.0), RailLayout.Space(room: 80, rows: 16, rowHeight: 30, chevronHeight: 34));   // no room for a row
        }

        [Fact]
        public void RailIcons_scrollTwoRowsAClick_andStopAtTheEnds()
        {
            Assert.Equal(2, RailLayout.Scroll(0, 2, rows: 16, shown: 7));
            Assert.Equal(9, RailLayout.Scroll(8, 2, rows: 16, shown: 7));   // the last row shows: no further
            Assert.Equal(0, RailLayout.Scroll(1, -2, rows: 16, shown: 7));
            Assert.Equal(0, RailLayout.Scroll(0, 2, rows: 6, shown: 6));    // everything shows: nothing to scroll
        }

        [Fact]
        public void RailIcons_aBalloonBringsItsRowIntoView() // 3065A
        {
            Assert.Equal(6, RailLayout.OffsetShowing(row: 12, offset: 0, rows: 16, shown: 7));   // last row of the view
            Assert.Equal(3, RailLayout.OffsetShowing(row: 3, offset: 5, rows: 16, shown: 7));    // first row of the view
            Assert.Equal(4, RailLayout.OffsetShowing(row: 6, offset: 4, rows: 16, shown: 7));    // already shows: stays
        }

        [Fact]
        public void Rail_spareHeightIsOneGapAboveTheFoot() // 3066, redone 16 Dec 2026
        {
            // pin, two icons, alerts, then You and power: 28, 44, 44, 44 at the top, 44 and 44 for the foot
            var tops = RailLayout.Tops(new double[] { 28, 44, 44, 44, 44, 44 }, footStart: 4, total: 600);
            Assert.Equal(new double[] { 0, 28, 72, 116, 512, 556 }, tops);   // the head packs, the foot ends at 600
        }

        [Fact]
        public void Rail_tooLittleHeight_theFootFollowsTheRest()
        {
            var tops = RailLayout.Tops(new double[] { 28, 44, 44, 44, 44, 44 }, footStart: 4, total: 200);
            Assert.Equal(new double[] { 0, 28, 72, 116, 160, 204 }, tops);   // nothing overlaps
        }
    }
}
