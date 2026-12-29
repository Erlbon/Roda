using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    // 1901C, 1902B, 1905C (6 Dec 2026): the menu bar's saved order, screen modes and own Roda menu entries.
    public class MenuBarOptionsTests
    {
        // 2553A (10 Dec 2026): the status panel's three buttons start just left of the panel's own button
        // 1643A (13 Dec 2026): Clipboard sits after Mouse in the desktop build
        private const string Def = "Programs;Places;Machines;Settings;Tasks;Tray;Camera;Volume;Battery;PowerPlan;Bluetooth;Brightness;WiFi;Keyboard;Mouse;NowPlaying;Speech;Clipboard;Search;LightDark;Timers;Dnd;Presenting;InUse;ActionCentre";   // 2630C (10 Dec 2026): no Clock in the desktop build

        [Fact]
        public void Empty_order_is_the_default()
        {
            Assert.Equal(Def, MenuBarItemOrder.Format(MenuBarItemOrder.Parse("")));
        }

        [Fact]
        public void Unknown_ids_are_dropped_and_missing_ones_return_after_their_default_neighbour()
        {
            var order = MenuBarItemOrder.Parse("Search;Bogus;Clock;Tray");
            // Search, then the panel's three buttons and the status panel's button (last by default) follow Search;
            // Camera..Keyboard follow Tray. A saved "Clock" is dropped like any unknown id (2630C, 10 Dec 2026).
            Assert.Equal("Programs;Places;Machines;Settings;Tasks;Search;LightDark;Timers;Dnd;Presenting;InUse;ActionCentre;Tray;Camera;Volume;Battery;PowerPlan;Bluetooth;Brightness;WiFi;Keyboard;Mouse;NowPlaying;Speech;Clipboard",
                MenuBarItemOrder.Format(order));
        }

        [Fact]
        public void An_order_saved_before_2553A_gets_the_three_buttons_after_the_search_box()
        {
            // a saved order with the status panel's button moved left of the search box (as 1901C allows)
            var order = MenuBarItemOrder.Parse("Tray;Camera;Volume;Battery;Bluetooth;Brightness;WiFi;Keyboard;Clock;ActionCentre;Search");
            Assert.Equal("Programs;Places;Machines;Settings;Tasks;Tray;Camera;Volume;Battery;PowerPlan;Bluetooth;Brightness;WiFi;Keyboard;Mouse;NowPlaying;Speech;Clipboard;ActionCentre;Search;LightDark;Timers;Dnd;Presenting;InUse",
                MenuBarItemOrder.Format(order));
        }

        [Fact]
        public void Move_up_and_down_and_at_the_ends()
        {
            Assert.Contains(";Camera;Tray;", MenuBarItemOrder.Move("", "Camera", -1));
            Assert.StartsWith("Programs;", MenuBarItemOrder.Move("", "Programs", -1));   // already first
            Assert.EndsWith("Clipboard;LightDark;Search;Timers;Dnd;Presenting;InUse;ActionCentre", MenuBarItemOrder.Move("", "Search", 1));
            Assert.EndsWith("Keyboard;NowPlaying;Mouse;Speech;Clipboard;Search;LightDark;Timers;Dnd;Presenting;InUse;ActionCentre", MenuBarItemOrder.Move("", "Mouse", 1));
            Assert.EndsWith("Presenting;InUse;ActionCentre", MenuBarItemOrder.Move("", "ActionCentre", 1));   // already last
        }

        [Fact]
        public void Move_before_another_or_to_the_end()
        {
            Assert.Contains(";Search;Tray;", MenuBarItemOrder.MoveBefore("", "Search", "Tray"));
            Assert.EndsWith("ActionCentre;Tray", MenuBarItemOrder.MoveBefore("", "Tray", null));
        }

        [Fact]
        public void A_menus_new_place_is_kept_and_the_right_side_stays_as_an_older_file_had_it()
        {
            const string older = "Camera;Tray;Volume;Battery;PowerPlan;Bluetooth;Brightness;WiFi;Keyboard;Mouse;NowPlaying;Speech;Clipboard;Search;LightDark;Timers;Dnd;Presenting;InUse;ActionCentre";
            string saved = MenuBarItemOrder.MoveBefore(older, "Tasks", "Programs");
            Assert.Equal("Tasks;Programs;Places;Machines;Settings;" + older, saved);
            Assert.Equal(saved, MenuBarItemOrder.Format(MenuBarItemOrder.Parse(saved)));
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
