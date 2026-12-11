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
        [InlineData("airplane mode", AirplaneRequest.Toggle)]
        [InlineData("Flight mode", AirplaneRequest.Toggle)]
        [InlineData("flymodus", AirplaneRequest.Toggle)]
        [InlineData("airplane on", AirplaneRequest.On)]
        [InlineData("airplane off", AirplaneRequest.Off)]
        [InlineData("aeroplane mode on", AirplaneRequest.On)]
        [InlineData(" flight mode off ", AirplaneRequest.Off)]
        [InlineData("flymodus på", AirplaneRequest.On)]
        [InlineData("fly av", AirplaneRequest.Off)]
        public void An_airplane_command_says_what_it_wants(string text, AirplaneRequest request)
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

        [Fact]
        public void The_volume_command_still_works()
        {
            Assert.Equal(40, VolumeLogic.Command("vol 40"));
            Assert.Null(VolumeLogic.Command("bri 40"));
        }
    }
}
