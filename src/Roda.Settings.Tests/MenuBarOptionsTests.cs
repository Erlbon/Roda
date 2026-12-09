using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    // 1901C, 1902B, 1905C (6 Dec 2026): the menu bar's saved order, screen modes and own Roda menu entries.
    public class MenuBarOptionsTests
    {
        private const string Def = "Tray;Camera;Volume;Battery;Bluetooth;Brightness;WiFi;Keyboard;Clock;Search;ActionCentre";

        [Fact]
        public void Empty_order_is_the_default()
        {
            Assert.Equal(Def, MenuBarItemOrder.Format(MenuBarItemOrder.Parse("")));
        }

        [Fact]
        public void Unknown_ids_are_dropped_and_missing_ones_return_after_their_default_neighbour()
        {
            var order = MenuBarItemOrder.Parse("Clock;Bogus;Tray");
            // Clock, then Keyboard's neighbours: Camera..Keyboard follow Tray, Search and then the status panel's
            // button (last by default) follow Clock
            Assert.Equal("Clock;Search;ActionCentre;Tray;Camera;Volume;Battery;Bluetooth;Brightness;WiFi;Keyboard",
                MenuBarItemOrder.Format(order));
        }

        [Fact]
        public void Move_up_and_down_and_at_the_ends()
        {
            Assert.StartsWith("Camera;Tray;", MenuBarItemOrder.Move("", "Camera", -1));
            Assert.StartsWith("Tray;", MenuBarItemOrder.Move("", "Tray", -1));
            Assert.EndsWith("Clock;ActionCentre;Search", MenuBarItemOrder.Move("", "Search", 1));
            Assert.EndsWith("Search;Clock;ActionCentre", MenuBarItemOrder.Move("", "Clock", 1));
            Assert.EndsWith("Search;ActionCentre", MenuBarItemOrder.Move("", "ActionCentre", 1));   // already last
        }

        [Fact]
        public void Move_before_another_or_to_the_end()
        {
            Assert.StartsWith("Clock;Tray;", MenuBarItemOrder.MoveBefore("", "Clock", "Tray"));
            Assert.EndsWith("ActionCentre;Tray", MenuBarItemOrder.MoveBefore("", "Tray", null));
        }

        [Fact]
        public void Screen_modes_main_is_always_full_and_unlisted_follow_multimon()
        {
            const string saved = @"\\.\DISPLAY2=Short;\\.\DISPLAY3=Off";
            Assert.Equal(MenuBarScreenMode.Full, MenuBarScreenModes.ModeFor(saved, @"\\.\DISPLAY3", true, false));
            Assert.Equal(MenuBarScreenMode.Short, MenuBarScreenModes.ModeFor(saved, @"\\.\DISPLAY2", false, false));
            Assert.Equal(MenuBarScreenMode.Off, MenuBarScreenModes.ModeFor(saved, @"\\.\display3", false, true));
            Assert.Equal(MenuBarScreenMode.Short, MenuBarScreenModes.ModeFor(saved, @"\\.\DISPLAY4", false, true));   // 7 Dec 2026: short by default
            Assert.Equal(MenuBarScreenMode.Off, MenuBarScreenModes.ModeFor(saved, @"\\.\DISPLAY4", false, false));
        }

        [Fact]
        public void Screen_modes_cycle_and_set()
        {
            Assert.Equal(MenuBarScreenMode.Short, MenuBarScreenModes.Next(MenuBarScreenMode.Full));
            Assert.Equal(MenuBarScreenMode.Off, MenuBarScreenModes.Next(MenuBarScreenMode.Short));
            Assert.Equal(MenuBarScreenMode.Full, MenuBarScreenModes.Next(MenuBarScreenMode.Off));
            string s = MenuBarScreenModes.Set(@"\\.\DISPLAY2=Short", @"\\.\DISPLAY2", MenuBarScreenMode.Off);
            Assert.Equal(@"\\.\DISPLAY2=Off", s);
        }

        [Fact]
        public void Menu_entries_round_trip_system_menu_lines()
        {
            var e = RodaMenuEntry.Parse("Notes | notepad.exe | C:\\a.txt");
            Assert.Equal("Notes", e.Label);
            Assert.Equal("notepad.exe", e.Target);
            Assert.Equal("C:\\a.txt", e.Arguments);
            Assert.Equal("Notes|notepad.exe|C:\\a.txt", e.ToString());
            Assert.True(RodaMenuEntry.Parse("-").IsSeparator);
            Assert.Equal("Docs|D:\\Docs", RodaMenuEntry.Parse("Docs|D:\\Docs").ToString());
        }
    }
}
