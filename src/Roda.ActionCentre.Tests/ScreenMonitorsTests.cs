// Roda addition (15 Dec 2026, 3131). Licensed under the Apache License 2.0.
using Roda.ActionCentre;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class ScreenMonitorsTests
    {
        [Theory]
        [InlineData(0u, 100u, 100u, 100)]
        [InlineData(0u, 100u, 0u, 0)]
        [InlineData(0u, 255u, 128u, 50)]    // a monitor whose raw range is not 0 to 100
        [InlineData(10u, 90u, 50u, 50)]     // a range that does not start at 0
        [InlineData(0u, 100u, 250u, 100)]   // a reading past the top stays 100
        [InlineData(5u, 5u, 5u, 0)]         // no range: no divide by zero
        public void A_raw_level_reads_as_a_percent_of_the_monitors_own_range(uint min, uint max, uint current, int percent)
        {
            Assert.Equal(percent, ScreenMonitors.ToPercent(min, current, max));
        }

        [Theory]
        [InlineData("DEL", "U2720Q", "Dell U2720Q")]
        [InlineData("DEL", "DELL U2720Q", "Dell U2720Q")]     // a screen that puts its maker in the model: not said twice
        [InlineData("XYZ", "Model 1", "XYZ Model 1")]         // a maker not in the table keeps its letters
        public void A_monitor_is_named_by_its_maker_and_model(string maker, string model, string name)
        {
            Assert.Equal(name, ScreenMonitors.ModelName(maker, model));
        }

        [Fact]
        public void A_screens_device_path_becomes_its_WMI_id()
        {
            Assert.Equal(@"DISPLAY\ACR049E\5&1a2b", ScreenMonitors.WmiKey(@"\\?\DISPLAY#ACR049E#5&1a2b#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}"));
        }

        [Fact]
        public void A_percent_goes_back_to_the_monitors_own_range()
        {
            Assert.Equal(128u, ScreenMonitors.ToRaw(0, 255, 50));
            Assert.Equal(50u, ScreenMonitors.ToRaw(10, 90, 50));
            Assert.Equal(100u, ScreenMonitors.ToRaw(0, 100, 150));
            Assert.Equal(0u, ScreenMonitors.ToRaw(0, 100, -5));
        }
    }
}
