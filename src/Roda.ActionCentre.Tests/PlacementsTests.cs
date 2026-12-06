using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class PlacementsTests
    {
        [Fact]
        public void FreshInstall_allFiveInPanel_andSavesEmptyText()
        {
            var p = new Placements();
            foreach (BarObject o in Placements.All) Assert.True(p.IsInPanel(o));
            Assert.Equal("", p.ToString());
            Assert.Empty(p.In(BarPlace.MenuBar));
        }

        [Fact]
        public void Move_isOneOrTheOther_neverBoth()
        {
            var p = new Placements();
            Assert.True(p.Move(BarObject.WiFi, BarPlace.MenuBar));
            Assert.False(p.Move(BarObject.WiFi, BarPlace.MenuBar));   // no change
            Assert.True(p.IsInMenuBar(BarObject.WiFi));
            Assert.False(p.IsInPanel(BarObject.WiFi));
            Assert.True(p.IsInPanel(BarObject.Volume));
        }

        [Fact]
        public void RoundTrip_keepsPlaces()
        {
            var p = new Placements();
            p.Move(BarObject.WiFi, BarPlace.MenuBar);
            p.Move(BarObject.Battery, BarPlace.MenuBar);
            string text = p.ToString();
            Assert.Equal("WiFi=MenuBar;Battery=MenuBar", text);
            var q = Placements.Parse(text);
            Assert.True(q.IsInMenuBar(BarObject.WiFi));
            Assert.True(q.IsInMenuBar(BarObject.Battery));
            Assert.True(q.IsInPanel(BarObject.Volume));
            // moving back removes it from the saved text
            q.Move(BarObject.WiFi, BarPlace.Panel);
            Assert.Equal("Battery=MenuBar", q.ToString());
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("   ")]
        [InlineData("nonsense")]
        [InlineData("WiFi=Moon;Foo=MenuBar;=;;WiFi")]
        public void BadText_givesDefaults(string text)
        {
            var p = Placements.Parse(text);
            foreach (BarObject o in Placements.All) Assert.True(p.IsInPanel(o));
        }

        [Fact]
        public void Parse_ignoresNumbersAsPlaces()
        {
            // Enum.TryParse accepts "9"; it must not stick as a place that is neither
            var p = Placements.Parse("Volume=9");
            Assert.True(p.IsInPanel(BarObject.Volume));
            Assert.False(p.IsInMenuBar(BarObject.Volume));
        }
    }
}
