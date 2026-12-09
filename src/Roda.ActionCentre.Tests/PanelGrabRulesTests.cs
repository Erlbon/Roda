using System;
using System.Collections.Generic;
using System.Drawing;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class PanelGrabRulesTests
    {
        private static readonly Rectangle Main = new Rectangle(0, 0, 2560, 1440);
        private static readonly Rectangle Left = new Rectangle(-2560, -14, 2560, 1440);
        // the pinned panel on the main screen, 380 dip at 150 %
        private static readonly Rectangle Panel = new Rectangle(2560 - 570, 40, 570, 1360);

        [Fact]
        public void PinnedOpenOnTheGrabsScreen_goesToPanel()
        {
            Assert.True(PanelGrabRules.GoesToPanel(shown: true, pinned: true, fullscreenOnPanelScreen: false, Panel, Main));
        }

        [Fact]
        public void OpenButNotPinned_cornerPicture()
        {
            Assert.False(PanelGrabRules.GoesToPanel(shown: true, pinned: false, fullscreenOnPanelScreen: false, Panel, Main));
        }

        [Fact]
        public void PinnedButHidden_cornerPicture()
        {
            Assert.False(PanelGrabRules.GoesToPanel(shown: false, pinned: true, fullscreenOnPanelScreen: false, Panel, Main));
        }

        [Fact]
        public void GrabOnAnotherScreen_cornerPicture()
        {
            Assert.False(PanelGrabRules.GoesToPanel(shown: true, pinned: true, fullscreenOnPanelScreen: false, Panel, Left));
        }

        [Fact]
        public void FullscreenProgramOnThePanelsScreen_cornerPicture()
        {
            Assert.False(PanelGrabRules.GoesToPanel(shown: true, pinned: true, fullscreenOnPanelScreen: true, Panel, Main));
        }

        [Fact]
        public void NoPanelBounds_cornerPicture()
        {
            Assert.False(PanelGrabRules.GoesToPanel(shown: true, pinned: true, fullscreenOnPanelScreen: false, Rectangle.Empty, Main));
        }

        [Fact]
        public void AddNewest_putsNewOnTop_andKeepsThree()
        {
            var list = new List<string>();
            Assert.Empty(PanelGrabRules.AddNewest(list, "a"));
            Assert.Empty(PanelGrabRules.AddNewest(list, "b"));
            Assert.Empty(PanelGrabRules.AddNewest(list, "c"));
            Assert.Equal(new[] { "c", "b", "a" }, list);

            List<string> dropped = PanelGrabRules.AddNewest(list, "d");
            Assert.Equal(new[] { "d", "c", "b" }, list);
            Assert.Equal(new[] { "a" }, dropped);
        }

        [Fact]
        public void AddNewest_keepIsThreeByDefault()
        {
            Assert.Equal(3, PanelGrabRules.Keep);
        }

        [Fact]
        public void AddNewest_smallerKeep_dropsSeveralOldestLast()
        {
            var list = new List<int> { 3, 2, 1 };
            List<int> dropped = PanelGrabRules.AddNewest(list, 4, keep: 1);
            Assert.Equal(new[] { 4 }, list);
            Assert.Equal(new[] { 1, 2, 3 }, dropped);
        }

        [Fact]
        public void WhenText_todayIsTimeOnly_otherDaysHaveTheDate()
        {
            var now = new DateTime(2026, 12, 9, 18, 30, 0);
            Assert.Equal("18:05", PanelGrabRules.WhenText(new DateTime(2026, 12, 9, 18, 5, 0), now));
            Assert.Equal("8 Dec 23:59", PanelGrabRules.WhenText(new DateTime(2026, 12, 8, 23, 59, 0), now));
        }

        [Fact]
        public void PanelGrab_releasesOnce()
        {
            int n = 0;
            var g = new PanelGrab { Released = () => n++ };
            g.Release();
            g.Release();
            Assert.Equal(1, n);
        }
    }
}
