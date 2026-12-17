// Roda addition (17 Dec 2026, card 3707A): which program icons sit on the rail, the rest being in the tray list.
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class TrayRailIconsTests
    {
        [Fact]
        public void NothingIsOnTheRailUntilTheyChooseIt()
        {
            string key = TrayRailIcons.KeyOf(@"C:\Program Files\Steam\steam.exe", "Steam");
            Assert.False(TrayRailIcons.IsOn("", key));
            Assert.False(TrayRailIcons.IsOn(null, key));
        }

        [Fact]
        public void AnIconPutOnTheRailStaysThereAndCanBeTakenOff()
        {
            string steam = TrayRailIcons.KeyOf(@"C:\Program Files\Steam\steam.exe", "Steam");
            string vpn = TrayRailIcons.KeyOf(@"C:\Program Files\Tailscale\tailscale-ipn.exe", "Tailscale");
            string list = TrayRailIcons.With(TrayRailIcons.With("", steam, true), vpn, true);
            Assert.True(TrayRailIcons.IsOn(list, steam));
            Assert.True(TrayRailIcons.IsOn(list, vpn));
            list = TrayRailIcons.With(list, steam, false);
            Assert.False(TrayRailIcons.IsOn(list, steam));
            Assert.True(TrayRailIcons.IsOn(list, vpn));
            Assert.Equal(list, TrayRailIcons.With(list, vpn, true));
        }

        [Fact]
        public void TheFileDecidesNotTheCaseAndAnIconWithoutOneIsKnownByItsTitle()
        {
            Assert.Equal(TrayRailIcons.KeyOf(@"C:\Tools\A.exe", "x"), TrayRailIcons.KeyOf(@"c:\tools\a.EXE", "y"));
            Assert.NotEqual(TrayRailIcons.KeyOf("", "Alpha"), TrayRailIcons.KeyOf(null, "Beta"));
        }
    }
}
