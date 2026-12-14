using System.Linq;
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

        // ---- 2553A (10 Dec 2026): the panel's three buttons move like the icons ----

        [Fact]
        public void EveryObject_theIconsThenTheButtons()
        {
            Assert.Equal(new[]
            {
                BarObject.WiFi, BarObject.Volume, BarObject.Battery, BarObject.Bluetooth, BarObject.Brightness, BarObject.Keyboard, BarObject.Mouse,
                BarObject.Clipboard, BarObject.Search, BarObject.Camera, BarObject.Tray,
                BarObject.LightDark, BarObject.Timers, BarObject.Dnd, BarObject.Presenting
            }, Placements.All);
        }

        [Fact]
        public void IsPanelButton_onlyTheFourButtons()
        {
            foreach (BarObject o in Placements.All)
            {
                bool button = o == BarObject.LightDark || o == BarObject.Timers || o == BarObject.Dnd || o == BarObject.Presenting;
                Assert.Equal(button, Placements.IsPanelButton(o));
            }
        }

        [Fact]
        public void OldSettingsText_keepsTheThreeButtonsInThePanel()
        {
            // a file saved before 2553A has no word about the buttons: they stay in the panel, the icons keep their places
            var p = Placements.Parse("WiFi=MenuBar;Battery=MenuBar");
            Assert.True(p.IsInPanel(BarObject.LightDark));
            Assert.True(p.IsInPanel(BarObject.Timers));
            Assert.True(p.IsInPanel(BarObject.Dnd));
            Assert.True(p.IsInMenuBar(BarObject.WiFi));
            Assert.Equal("WiFi=MenuBar;Battery=MenuBar", p.ToString());   // saving it again adds nothing
        }

        [Fact]
        public void Buttons_moveAndRoundTrip()
        {
            var p = new Placements();
            Assert.True(p.Move(BarObject.Timers, BarPlace.MenuBar));
            Assert.True(p.Move(BarObject.Dnd, BarPlace.MenuBar));
            Assert.True(p.Move(BarObject.Volume, BarPlace.MenuBar));
            string text = p.ToString();
            Assert.Equal("Volume=MenuBar;Timers=MenuBar;Dnd=MenuBar", text);   // in Placements.All's order
            var q = Placements.Parse(text);
            Assert.True(q.IsInMenuBar(BarObject.Timers));
            Assert.True(q.IsInMenuBar(BarObject.Dnd));
            Assert.True(q.IsInPanel(BarObject.LightDark));
            Assert.True(q.Move(BarObject.Dnd, BarPlace.Panel));
            Assert.Equal("Volume=MenuBar;Timers=MenuBar", q.ToString());
        }

        [Fact]
        public void InPanel_givesTheGroupsOrder_iconsBeforeButtons()
        {
            var p = Placements.Parse("Volume=MenuBar;LightDark=MenuBar");
            Assert.Equal(new[]
            {
                BarObject.WiFi, BarObject.Battery, BarObject.Bluetooth, BarObject.Brightness, BarObject.Keyboard, BarObject.Mouse,
                BarObject.Clipboard, BarObject.Search, BarObject.Camera, BarObject.Tray,
                BarObject.Timers, BarObject.Dnd, BarObject.Presenting
            }, p.In(BarPlace.Panel));
            Assert.Equal(new[] { BarObject.Volume, BarObject.LightDark }, p.In(BarPlace.MenuBar));
        }

        [Fact]
        public void Parse_buttonNamesAreCaseSensitiveLikeTheOthers()
        {
            // Enum.TryParse without ignoreCase, as for the icons: a wrong case is ignored, the default stays
            var p = Placements.Parse("dnd=MenuBar");
            Assert.True(p.IsInPanel(BarObject.Dnd));
        }

        [Fact]
        public void Parse_ignoresNumbersAsPlaces()
        {
            // Enum.TryParse accepts "9"; it must not stick as a place that is neither
            var p = Placements.Parse("Volume=9");
            Assert.True(p.IsInPanel(BarObject.Volume));
            Assert.False(p.IsInMenuBar(BarObject.Volume));
            // nor numbers as objects (2553A: "7" would have been Timers), nor a place given as a number ("1" = MenuBar)
            var q = Placements.Parse("7=MenuBar;Dnd=1");
            foreach (BarObject o in Placements.All) Assert.True(q.IsInPanel(o));
        }

        [Fact]
        public void MoveBefore_reordersTheRail_andRoundTripsWithThePlaces()
        {
            var p = new Placements();
            Assert.True(p.MoveBefore(BarObject.Tray, BarObject.WiFi));
            Assert.True(p.MoveBefore(BarObject.WiFi, null));   // last
            Assert.False(p.MoveBefore(BarObject.WiFi, null));  // already last
            p.Move(BarObject.Volume, BarPlace.MenuBar);

            var back = Placements.Parse(p.ToString());
            Assert.Equal(p.In(BarPlace.Panel), back.In(BarPlace.Panel));
            Assert.Equal(BarObject.Tray, back.In(BarPlace.Panel).First());
            Assert.Equal(BarObject.WiFi, back.In(BarPlace.Panel).Last());
            Assert.True(back.IsInMenuBar(BarObject.Volume));
        }

        [Fact]
        public void Order_badNamesAreDropped_andMissingOnesKeepTheirPlaceAfterTheSavedOnes()
        {
            // a text saved before the order existed reads as before; a saved order with a repeat, a number and an
            // unknown name keeps only the real names, and every object is still there once
            Assert.Equal("Volume=MenuBar", Placements.Parse("Volume=MenuBar").ToString());
            var p = Placements.Parse("Order=Dnd,Dnd,7,Nothing,Camera");
            var order = p.In(BarPlace.Panel).ToList();
            Assert.Equal(new[] { BarObject.Dnd, BarObject.Camera }, order.Take(2));
            Assert.Equal(Placements.All.Length, order.Distinct().Count());
            Assert.Equal(order.Count, Placements.All.Length);
        }
    }
}
