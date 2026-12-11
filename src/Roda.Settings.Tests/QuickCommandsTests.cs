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

        [Fact]
        public void The_volume_command_still_works()
        {
            Assert.Equal(40, VolumeLogic.Command("vol 40"));
            Assert.Null(VolumeLogic.Command("bri 40"));
        }
    }
}
