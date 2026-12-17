// Roda addition (11 Dec 2026, 1629B): tests for the search fields' setting commands (QuickCommands).
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class QuickCommandsTests
    {
        [Theory]
        [InlineData("bri 60", 60)]
        [InlineData("brightness 0", 0)]
        [InlineData("Bri 100", 100)]
        [InlineData("lys 40", 40)]
        [InlineData(" lysstyrke 25 %", 25)]
        public void A_brightness_command_gives_the_percent(string text, int percent)
        {
            Assert.Equal(percent, QuickCommands.Brightness(text));
        }

        [Theory]
        [InlineData("bri")]
        [InlineData("bri 101")]
        [InlineData("bright 50")]
        [InlineData("lys")]
        [InlineData("lyspære 3")]
        [InlineData("vol 40")]
        public void Other_text_is_no_brightness_command(string text)
        {
            Assert.Null(QuickCommands.Brightness(text));
        }

        [Theory]
        [InlineData("airplane mode", SwitchRequest.Toggle)]
        [InlineData("Flight mode", SwitchRequest.Toggle)]
        [InlineData("flymodus", SwitchRequest.Toggle)]
        [InlineData("airplane on", SwitchRequest.On)]
        [InlineData("airplane off", SwitchRequest.Off)]
        [InlineData("aeroplane mode on", SwitchRequest.On)]
        [InlineData(" flight mode off ", SwitchRequest.Off)]
        [InlineData("flymodus på", SwitchRequest.On)]
        [InlineData("fly av", SwitchRequest.Off)]
        public void An_airplane_command_says_what_it_wants(string text, SwitchRequest request)
        {
            Assert.Equal(request, QuickCommands.Airplane(text));
        }

        [Theory]
        [InlineData("airplane")]
        [InlineData("flight")]
        [InlineData("fly")]
        [InlineData("airplane pictures")]
        [InlineData("mode on")]
        [InlineData("on")]
        [InlineData("")]
        [InlineData(null)]
        public void Other_text_is_no_airplane_command(string text)
        {
            Assert.Null(QuickCommands.Airplane(text));
        }

        [Theory]
        [InlineData("wifi on", PcRadio.WiFi, true)]
        [InlineData("Wi-Fi off", PcRadio.WiFi, false)]
        [InlineData("wlan på", PcRadio.WiFi, true)]
        [InlineData(" bluetooth off ", PcRadio.Bluetooth, false)]
        [InlineData("bt on", PcRadio.Bluetooth, true)]
        [InlineData("Bluetooth av", PcRadio.Bluetooth, false)]
        public void A_radio_command_says_which_radio_and_which_way(string text, PcRadio radio, bool on)
        {
            Assert.Equal((radio, on), QuickCommands.Radio(text));
        }

        [Theory]
        [InlineData("wifi")]
        [InlineData("bluetooth")]
        [InlineData("bluetooth headset")]
        [InlineData("wifi on now")]
        [InlineData("airplane on")]
        [InlineData("")]
        [InlineData(null)]
        public void Other_text_is_no_radio_command(string text)
        {
            Assert.Null(QuickCommands.Radio(text));
        }

        [Theory]
        [InlineData("dark mode", SwitchRequest.Toggle)]
        [InlineData("Dark mode on", SwitchRequest.On)]
        [InlineData("dark mode off", SwitchRequest.Off)]
        [InlineData("dark on", SwitchRequest.On)]
        [InlineData("dark off", SwitchRequest.Off)]
        [InlineData("light mode", SwitchRequest.Off)]
        [InlineData("light mode on", SwitchRequest.Off)]
        [InlineData("light mode off", SwitchRequest.On)]
        [InlineData("mørk modus på", SwitchRequest.On)]
        [InlineData("mørkt av", SwitchRequest.Off)]
        [InlineData("lys modus", SwitchRequest.Off)]
        public void A_dark_mode_command_says_which_way_for_dark(string text, SwitchRequest request)
        {
            Assert.Equal(request, QuickCommands.DarkMode(text));
        }

        [Theory]
        [InlineData("dark")]
        [InlineData("light")]
        [InlineData("dark souls")]
        [InlineData("lys 60")]
        [InlineData("mode on")]
        [InlineData("")]
        [InlineData(null)]
        public void Other_text_is_no_dark_mode_command(string text)
        {
            Assert.Null(QuickCommands.DarkMode(text));
        }

        [Theory]
        [InlineData("lock", PcCommand.Lock)]
        [InlineData(" Lås PC ", PcCommand.Lock)]
        [InlineData("sleep", PcCommand.Sleep)]
        [InlineData("dvalemodus", PcCommand.Hibernate)]
        [InlineData("Switch user", PcCommand.SwitchUser)]
        [InlineData("bytt bruker", PcCommand.SwitchUser)]
        [InlineData("sign  out", PcCommand.SignOut)]
        [InlineData("logg av", PcCommand.SignOut)]
        [InlineData("Restart", PcCommand.Restart)]
        [InlineData("start på nytt", PcCommand.Restart)]
        [InlineData("shut down", PcCommand.ShutDown)]
        [InlineData("slå av", PcCommand.ShutDown)]
        [InlineData("my IP", PcCommand.MyIp)]
        [InlineData("Empty Recycle Bin", PcCommand.EmptyRecycleBin)]
        [InlineData("tøm papirkurven", PcCommand.EmptyRecycleBin)]
        public void A_system_command_says_which(string text, PcCommand command)
        {
            Assert.Equal(command, QuickCommands.Pc(text));
        }

        // the ones that hurt: a program or a search that only starts like a command must never restart or sign out
        [Theory]
        [InlineData("restart manager")]
        [InlineData("lock screen")]
        [InlineData("switch user accounts")]
        [InlineData("shutdown timer")]
        [InlineData("sleep sounds")]
        [InlineData("ip")]
        [InlineData("empty recycle bin settings")]
        [InlineData("empty")]
        [InlineData("")]
        [InlineData(null)]
        public void Other_text_is_no_system_command(string text)
        {
            Assert.Null(QuickCommands.Pc(text));
        }

        [Fact]
        public void The_volume_command_still_works()
        {
            Assert.Equal(40, VolumeLogic.Command("vol 40"));
            Assert.Null(VolumeLogic.Command("bri 40"));
        }

        // 879: a program is found by the start of each typed word, and every typed word must match
        [Theory]
        [InlineData("Firefox Developer Edition", "fire", true)]
        [InlineData("Firefox Developer Edition", "dev fire", true)]
        [InlineData("Firefox Developer Edition", "FIRE EDITION", true)]
        [InlineData("Firefox Developer Edition", "fox", false)]
        [InlineData("Firefox Developer Edition", "fire chrome", false)]
        [InlineData("Visual Studio Code", "vs", false)]
        [InlineData("Microsoft Edge", "soft", false)]
        [InlineData(".NET Runtime", "net run", true)]
        [InlineData("C++ Redistributable", "c++", true)]
        [InlineData("Notes", "", false)]
        public void A_program_name_is_matched_by_the_start_of_each_typed_word(string name, string typed, bool found)
        {
            string[] words = typed.Split(' ', System.StringSplitOptions.RemoveEmptyEntries);
            Assert.Equal(found, NameMatch.EachWordStartsAWord(name, words));
        }

        // 903: Win+N acts on the Nth window bar button
        [Theory]
        [InlineData(1, 3, false, false, WindowNumberAction.BringForward)]
        [InlineData(3, 3, true, false, WindowNumberAction.Minimise)]
        [InlineData(2, 3, true, true, WindowNumberAction.NewCopy)]
        [InlineData(4, 3, false, false, WindowNumberAction.Nothing)]
        [InlineData(4, 3, false, true, WindowNumberAction.Nothing)]
        [InlineData(1, 0, false, false, WindowNumberAction.Nothing)]
        [InlineData(0, 3, false, false, WindowNumberAction.Nothing)]
        public void Win_and_a_number_acts_on_that_window_bar_button(int number, int buttons, bool inFront, bool shift, WindowNumberAction expected)
        {
            Assert.Equal(expected, WindowNumberKeys.Decide(number, buttons, inFront, shift));
        }
    }
}
