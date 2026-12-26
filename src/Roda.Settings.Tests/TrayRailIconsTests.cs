// Roda addition (17 Dec 2026, card 3707A): which program icons sit on the rail, the rest being in the tray list.
using System.Linq;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class TrayRailIconsTests
    {
        [Fact]
        public void EveryIconIsOnTheRailUntilItIsTakenOff()
        {
            string key = TrayRailIcons.KeyOf(@"C:\Program Files\Steam\steam.exe", "Steam");
            Assert.True(TrayRailIcons.IsOn("", key));
            Assert.True(TrayRailIcons.IsOn(null, key));
        }

        [Fact]
        public void AnIconTakenOffTheRailStaysOffAndCanBePutBack()
        {
            string steam = TrayRailIcons.KeyOf(@"C:\Program Files\Steam\steam.exe", "Steam");
            string vpn = TrayRailIcons.KeyOf(@"C:\Program Files\Tailscale\tailscale-ipn.exe", "Tailscale");
            string list = TrayRailIcons.With(TrayRailIcons.With("", steam, false), vpn, false);
            Assert.False(TrayRailIcons.IsOn(list, steam));
            Assert.False(TrayRailIcons.IsOn(list, vpn));
            list = TrayRailIcons.With(list, steam, true);
            Assert.True(TrayRailIcons.IsOn(list, steam));
            Assert.False(TrayRailIcons.IsOn(list, vpn));
            Assert.Equal(list, TrayRailIcons.With(list, vpn, false));
        }

        [Fact]
        public void AnIconGivenARoomShowsOnlyInThatRoomsBarAndInTheList()
        {
            string list = TrayRoomIcons.With("", "discord.exe", "games");
            Assert.Equal("games", TrayRoomIcons.RoomOf(list, "discord.exe"));
            Assert.True(TrayRoomIcons.Visible(false, "games", false, "games", false));
            Assert.False(TrayRoomIcons.Visible(false, "media", false, "games", false));
            Assert.False(TrayRoomIcons.Visible(false, null, true, "games", true));    // not on the rail, even ticked for it
            Assert.False(TrayRoomIcons.Visible(false, null, false, "games", false));  // nor in the menu bar's tray
            Assert.True(TrayRoomIcons.Visible(true, null, false, "games", false));    // the list shows every icon
        }

        [Fact]
        public void AnIconWithNoRoomFollowsTheRailTickAndNeverShowsInARoomBar()
        {
            Assert.True(TrayRoomIcons.Visible(false, null, true, null, true));
            Assert.False(TrayRoomIcons.Visible(false, null, true, null, false));
            Assert.True(TrayRoomIcons.Visible(false, null, false, null, false));      // the menu bar's tray has its own fold
            Assert.False(TrayRoomIcons.Visible(false, "games", false, null, true));
        }

        [Fact]
        public void ChangingOrClearingAnIconsRoomKeepsTheOthersAndKeysMayHoldEqualsSigns()
        {
            string list = TrayRoomIcons.With(TrayRoomIcons.With("", "a=b.exe", "games"), "c.exe", "media");
            list = TrayRoomIcons.With(list, "a=b.exe", "data");
            Assert.Equal("data", TrayRoomIcons.RoomOf(list, "a=b.exe"));
            Assert.Equal("media", TrayRoomIcons.RoomOf(list, "c.exe"));
            list = TrayRoomIcons.With(list, "c.exe", "");
            Assert.Equal("", TrayRoomIcons.RoomOf(list, "c.exe"));     // chosen: the main tray
            Assert.Null(TrayRoomIcons.RoomOf(list, "d.exe"));          // never chosen
            Assert.Equal("data", TrayRoomIcons.RoomOf(list, "a=b.exe"));
        }

        [Fact]
        public void IconsStandInTheOrderTheyWereGivenNewOnesAfterThemAndTwoOfOneProgramKeepTheirOrder()
        {
            string[] running = { "new.exe", "b.exe", "a.exe", "b.exe", "c.exe" };
            string[] shown = TrayIconOrder.Arrange(running, "a.exe|b.exe|b.exe|c.exe").Select(i => i + ":" + running[i]).ToArray();
            Assert.Equal(new[] { "2:a.exe", "1:b.exe", "3:b.exe", "4:c.exe", "0:new.exe" }, shown);
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, TrayIconOrder.Arrange(running, ""));   // nothing given: as they came
        }

        [Fact]
        public void AProgramThatIsNotRunningKeepsItsPlaceWhenOthersAreMoved()
        {
            string saved = "a.exe|gone.exe|b.exe|c.exe";
            string moved = TrayIconOrder.With(saved, new[] { "c.exe", "a.exe", "b.exe" });
            Assert.Equal("c.exe|a.exe|gone.exe|b.exe", moved);   // it stays after the icon that stood before it
            Assert.Equal("gone.exe|a.exe", TrayIconOrder.With("gone.exe", new[] { "a.exe" }));
            Assert.Equal(new[] { 1, 0 }, TrayIconOrder.Arrange(new[] { "gone.exe", "a.exe" }, "a.exe|gone.exe"));   // and is back in place when it starts again
        }

        [Fact]
        public void TheFileDecidesNotTheCaseAndAnIconWithoutOneIsKnownByItsTitle()
        {
            Assert.Equal(TrayRailIcons.KeyOf(@"C:\Tools\A.exe", "x"), TrayRailIcons.KeyOf(@"c:\tools\a.EXE", "y"));
            Assert.NotEqual(TrayRailIcons.KeyOf("", "Alpha"), TrayRailIcons.KeyOf(null, "Beta"));
        }
    }
}
