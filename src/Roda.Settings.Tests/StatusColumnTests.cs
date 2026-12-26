// Roda addition (10 Dec 2026, cards 2613A, 2615A). The status panel down the right side: when the menu bar's right side
// is full, and which screens it belongs on.
using System;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class StatusColumnTests
    {
        [Fact]
        public void An_item_fits_while_the_head_has_room() // 2615A
        {
            Assert.True(StatusColumn.HeadHasRoom(326));          // today's right side, 326 DIP, has room for one more
            Assert.False(StatusColumn.HeadHasRoom(350));         // 350 + 36 is past 380
            Assert.True(StatusColumn.HeadHasRoom(344));          // 344 + 36 is exactly 380
            Assert.True(StatusColumn.HeadHasRoom(380, 0));
            Assert.False(StatusColumn.HeadHasRoom(380));
            Assert.False(StatusColumn.HeadHasRoom(0, room: 12));    // a narrow screen with the panel pinned
            Assert.False(StatusColumn.HeadHasRoom(380, room: 900)); // never past 380, however wide the screen
        }

        [Fact]
        public void The_head_counts_how_many_more_items_it_takes() // 2615A
        {
            Assert.Equal(1, StatusColumn.HeadRoomFor(326));
            Assert.Equal(0, StatusColumn.HeadRoomFor(350));
            Assert.Equal(0, StatusColumn.HeadRoomFor(900));   // over full: none, never negative
            Assert.Equal(3, StatusColumn.HeadRoomFor(272));
            Assert.Equal(0, StatusColumn.HeadRoomFor(100, 0));
        }

        [Fact]
        public void The_refusal_says_what_to_do() // 2615A
        {
            Assert.Equal("No room on the menu bar. Move something to the panel first.", StatusColumn.NoRoomMessage);
        }

        [Theory]
        [InlineData(true, false, false, true, true)]
        [InlineData(false, false, false, true, false)]   // the action centre is off: no column
        [InlineData(true, true, false, true, false)]     // a short bar has the clock only
        [InlineData(true, false, true, true, false)]     // a feature desktop's bar
        [InlineData(true, false, false, false, false)]   // the panel is on another screen
        public void The_column_belongs_on_the_full_bar_of_the_panels_screen(bool on, bool shortBar, bool feature, bool here, bool expected) // 2613A
        {
            Assert.Equal(expected, StatusColumn.BelongsOn(on, shortBar, feature, here));
        }

        [Theory]
        [InlineData(false, false, false)]   // closed: the bell opens the panel
        [InlineData(true, false, false)]    // open: the bell closes it
        [InlineData(true, true, true)]      // open and pinned: it stays open and keeps its pin (the bug of 14 Dec 2026)
        public void The_bell_never_drops_the_pin(bool open, bool pinned, bool keepsOpen)
        {
            Assert.Equal(keepsOpen, StatusColumn.BellKeepsOpen(open, pinned));
        }

        [Theory]
        [InlineData(false, false, false, false)]   // closed, not pinned
        [InlineData(false, false, true, true)]     // pinned closed
        [InlineData(true, false, true, false)]     // pinned closed, then opened by the bell: the pin does not hold it open
        [InlineData(true, true, false, true)]      // pinned open
        public void The_pin_is_in_only_when_it_holds_the_panel_as_it_is(bool open, bool pinned, bool pinnedClosed, bool isIn)
        {
            Assert.Equal(isIn, StatusColumn.PinIsIn(open, pinned, pinnedClosed));
        }

        [Fact]
        public void A_menu_from_the_rail_opens_on_its_left_level_with_the_item() // 3063
        {
            // the open rail on the owner's 2880x1800 screen at 175 %: rail at 2215 px, the Wi-Fi item at 2219,150
            (double x, double y) = StatusColumn.LeftOfRail(2215, 2219, 150, 665, 1200, 0, 1800);
            Assert.Equal(2215 - 665, 2219 + x);   // its right edge on the rail's left edge, never over the rail
            Assert.Equal(0, y);

            // an item low on the rail: moved up so the menu stays on the screen
            (_, y) = StatusColumn.LeftOfRail(2215, 2219, 1500, 665, 1200, 0, 1800);
            Assert.Equal(600, 1500 + y);

            // a menu taller than the screen starts at the screen's top
            (_, y) = StatusColumn.LeftOfRail(2215, 2219, 900, 665, 2000, 0, 1800);
            Assert.Equal(0, 900 + y);
        }

        [Fact]
        public void With_the_sides_swapped_a_menu_from_the_rail_opens_on_its_right_level_with_the_item()
        {
            // rail on the left edge, its right edge at 120 px; the item at 40,150
            (double x, double y) = StatusColumn.RightOfRail(120, 40, 150, 1200, 0, 1800);
            Assert.Equal(120, 40 + x);   // its left edge on the rail's right edge, never over the rail
            Assert.Equal(0, y);

            // an item low on the rail: moved up so the menu stays on the screen
            (_, y) = StatusColumn.RightOfRail(120, 40, 1500, 1200, 0, 1800);
            Assert.Equal(600, 1500 + y);
        }

        [Fact]
        public void The_panel_stands_on_the_main_screen_or_one_with_a_free_edge() // 1797A, 1964B
        {
            // the owner's desk: a screen to the left of the main one, and one above it, 10 px to the right
            var main = new System.Drawing.Rectangle(0, 0, 2560, 1440);
            var left = new System.Drawing.Rectangle(-2560, -14, 2560, 1440);
            var above = new System.Drawing.Rectangle(10, -1440, 2560, 1440);
            var desk = new[] { above, left, main };
            Assert.Equal(main, StatusColumn.PanelScreen(desk, desk, onLeft: false));   // the one above has a free edge too
            Assert.Equal(above, StatusColumn.PanelScreen(desk, desk, onLeft: true));   // the main screen's left edge meets the left screen

            var right = new System.Drawing.Rectangle(2560, 1000, 1920, 1080);   // beside only the foot of the main screen
            Assert.Equal(right, StatusColumn.PanelScreen(new[] { main, right }, new[] { main, right }, onLeft: false));
            Assert.Equal(main, StatusColumn.PanelScreen(new[] { main }, new[] { main, right }, onLeft: false));   // the right one is a room

            var corner = new System.Drawing.Rectangle(2560, 1440, 1920, 1080);   // meets the main screen only at the corner
            Assert.Equal(main, StatusColumn.PanelScreen(new[] { main, corner }, new[] { main, corner }, onLeft: false));
        }

        [Fact]
        public void Under_the_bar_the_open_panel_leaves_the_bars_end_to_its_buttons() // 3890C
        {
            // 1024 wide, sides swapped: the desktop button stays in the middle and each half is about 392
            const double half = 392, fiveButtons = 5 * (BarLayout.IconButtonWidth + BarLayout.IconButtonGap);
            try
            {
                StatusColumn.SetUnderBar(true);
                Assert.True(half - StatusColumn.BarEndTakes(open: true) >= fiveButtons);
                Assert.Equal(StatusColumn.BarEndTakes(open: false), StatusColumn.BarEndTakes(open: true));

                StatusColumn.SetPanelScreenWidth(2560);   // 21 Dec 2026: with room, the clock is as wide as the open panel
                Assert.Equal(StatusColumn.PanelWidth, StatusColumn.BarEndTakes(open: true));
                Assert.Equal(StatusColumn.CornerWidth, StatusColumn.BarEndTakes(open: false));
                StatusColumn.SetPanelScreenWidth(1024);
                Assert.Equal(StatusColumn.CornerWidth, StatusColumn.BarEndTakes(open: true));

                StatusColumn.SetUnderBar(false);   // the bar at the bottom or hiding itself: the open panel covers its end
                Assert.Equal(StatusColumn.PanelWidth, StatusColumn.BarEndTakes(open: true));
            }
            finally { StatusColumn.SetUnderBar(false); StatusColumn.SetPanelScreenWidth(0); }
        }

        [Fact]
        public void The_time_is_as_tall_as_the_menu_bar_also_with_a_rooms_bar_under_it()
        {
            Assert.Equal(29, StatusColumn.TimeHeight(29));
            Assert.Equal(29, StatusColumn.TimeHeight(29 + 30));
            Assert.Equal(24, StatusColumn.TimeHeight(0));   // the menu bar is at the bottom or hides itself
        }

        [Fact]
        public void The_state_raises_Changed_only_when_it_changes() // 2614B
        {
            int raised = 0;
            Action handler = () => raised++;
            StatusColumn.Changed += handler;
            try
            {
                StatusColumn.Set(false, false);
                int start = raised;
                StatusColumn.Set(true, false);
                StatusColumn.Set(true, false);
                StatusColumn.Set(true, true);
                Assert.Equal(start + 2, raised);
                Assert.True(StatusColumn.IsOpen);
                Assert.True(StatusColumn.IsPinned);

                Assert.False(StatusColumn.StandsOpen);   // it is still sliding
                StatusColumn.SetStandsOpen();
                Assert.True(StatusColumn.StandsOpen);
                StatusColumn.Set(false, true);           // the bar's ground is back before the panel uncovers it
                Assert.False(StatusColumn.StandsOpen);
            }
            finally
            {
                StatusColumn.Changed -= handler;
                StatusColumn.Set(false, false);
            }
        }
    }
}
