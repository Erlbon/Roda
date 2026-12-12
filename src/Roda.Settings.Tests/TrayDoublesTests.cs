// Roda addition (12 Dec 2026, 1761): Windows' own volume, network and battery icons in the menu bar's tray are hidden
// while Roda shows its own item for the same thing, so volume never shows twice.
using ManagedShell.WindowsTray;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class TrayDoublesTests
    {
        private static readonly TrayDoubles.RodaItems All = new TrayDoubles.RodaItems(true, true, true);
        private static readonly TrayDoubles.RodaItems None = new TrayDoubles.RodaItems(false, false, false);

        [Fact]
        public void WindowsVolumeIsADoubleWhileRodaShowsVolume()
        {
            Assert.True(TrayDoubles.IsDouble(NotificationArea.VOLUME_GUID, All));
            Assert.True(TrayDoubles.IsDouble(NotificationArea.VOLUME_GUID.ToUpperInvariant(), All));
            Assert.False(TrayDoubles.IsDouble(NotificationArea.VOLUME_GUID, None));
        }

        [Fact]
        public void NetworkAndBatteryFollowTheirOwnItems()
        {
            var volumeOnly = new TrayDoubles.RodaItems(true, false, false);
            Assert.False(TrayDoubles.IsDouble(NotificationArea.NETWORK_GUID, volumeOnly));
            Assert.False(TrayDoubles.IsDouble(NotificationArea.POWER_GUID, volumeOnly));
            Assert.True(TrayDoubles.IsDouble(NotificationArea.NETWORK_GUID, All));
            Assert.True(TrayDoubles.IsDouble(NotificationArea.POWER_GUID, All));
        }

        [Fact]
        public void OtherIconsAreNeverHidden()
        {
            Assert.False(TrayDoubles.IsDouble(NotificationArea.HEALTH_GUID, All));
            Assert.False(TrayDoubles.IsDouble(NotificationArea.MICROPHONE_GUID, All));
            Assert.False(TrayDoubles.IsDouble("{00000000-0000-0000-0000-000000000000}", All));
            Assert.False(TrayDoubles.IsDouble(null, All));
        }

        [Fact]
        public void FromSettingsFollowsThePanelAndTheTicks()
        {
            // a test's own Settings object: it never saves to settings.json
            var s = new Roda.Common.Settings();

            // the status panel on: volume always (panel or bar); Wi-Fi in the panel always, in the bar with its tick
            s.EnableMenuExtraActionCenter = true;
            s.EnableMenuExtraVolume = false;
            s.EnableMenuExtraNetwork = false;
            var r = TrayDoubles.FromSettings(s, wifiInMenuBar: false, hasBattery: true, windows10OrBetter: true);
            Assert.True(r.Volume);
            Assert.True(r.Network);
            Assert.True(r.Battery);
            Assert.False(TrayDoubles.FromSettings(s, true, true, true).Network);
            Assert.False(TrayDoubles.FromSettings(s, false, false, true).Battery);

            // the panel off: the menu bar's own items decide; no Roda battery item there
            s.EnableMenuExtraActionCenter = false;
            s.EnableMenuExtraVolume = true;
            s.EnableMenuExtraNetwork = true;
            r = TrayDoubles.FromSettings(s, false, true, true);
            Assert.True(r.Volume);
            Assert.True(r.Network);
            Assert.False(r.Battery);
            Assert.False(TrayDoubles.FromSettings(s, false, true, windows10OrBetter: false).Volume);
            s.EnableMenuExtraVolume = false;
            Assert.False(TrayDoubles.FromSettings(s, false, true, true).Volume);
        }

        [Theory]
        [InlineData(nameof(Roda.Common.Settings.EnableMenuExtraActionCenter), true)]
        [InlineData(nameof(Roda.Common.Settings.ActionCentrePlacements), true)]
        [InlineData("Theme", false)]
        public void OnlyTheRightSettingsRecheck(string name, bool affects) => Assert.Equal(affects, TrayDoubles.Affects(name));
    }
}
