using Xunit;

namespace Roda.ActionCentre.Tests
{
    // 2690A (11 Dec 2026): the 100 ms edge check runs only while it has work, so an idle Roda does not wake nine times
    // a second for each panel.
    public class EdgePollingTests
    {
        [Fact]
        public void ClosedPanel_pointerAway_stops()
        {
            Assert.True(EdgePolling.CanStop(haveStrips: true, panelShown: false, pinned: false, triggerOpen: false, nearEdge: false));
        }

        [Fact]
        public void ClosedPanel_pointerInStrip_keepsRunning_untilItOpens()
        {
            Assert.False(EdgePolling.CanStop(haveStrips: true, panelShown: false, pinned: false, triggerOpen: false, nearEdge: true));
        }

        [Fact]
        public void TriggerOpenButPanelNotYetShown_keepsRunning()
        {
            Assert.False(EdgePolling.CanStop(haveStrips: true, panelShown: false, pinned: false, triggerOpen: true, nearEdge: false));
        }

        [Fact]
        public void OpenUnpinnedPanel_keepsRunning_toCloseItWhenThePointerLeaves()
        {
            Assert.False(EdgePolling.CanStop(haveStrips: true, panelShown: true, pinned: false, triggerOpen: true, nearEdge: false));
            Assert.False(EdgePolling.CanStop(haveStrips: true, panelShown: true, pinned: false, triggerOpen: true, nearEdge: true));
        }

        [Fact]
        public void PinnedOpenPanel_stops_becauseThePointerNeverClosesIt()
        {
            Assert.True(EdgePolling.CanStop(haveStrips: true, panelShown: true, pinned: true, triggerOpen: true, nearEdge: false));
        }

        [Fact]
        public void WithoutStrips_neverStops()
        {
            Assert.False(EdgePolling.CanStop(haveStrips: false, panelShown: false, pinned: false, triggerOpen: false, nearEdge: false));
            Assert.False(EdgePolling.CanStop(haveStrips: false, panelShown: true, pinned: true, triggerOpen: true, nearEdge: false));
        }

        [Fact]
        public void SafetyCheck_startsTheFastCheck_whenNeeded()
        {
            Assert.True(EdgePolling.NeedsFast(haveStrips: false, panelShown: false, pinned: false, pointerInStrip: false));   // no strips
            Assert.True(EdgePolling.NeedsFast(haveStrips: true, panelShown: false, pinned: false, pointerInStrip: true));     // a missed mouse-enter
            Assert.True(EdgePolling.NeedsFast(haveStrips: true, panelShown: true, pinned: false, pointerInStrip: false));     // open, unpinned
            Assert.False(EdgePolling.NeedsFast(haveStrips: true, panelShown: false, pinned: false, pointerInStrip: false));   // idle
            Assert.False(EdgePolling.NeedsFast(haveStrips: true, panelShown: true, pinned: true, pointerInStrip: false));     // pinned open
        }
    }
}
