// Roda addition (10 Dec 2026, cards 2613A, 2614B, 2615A). The status panel as a column down the right side: the widths of
// its head and foot, where the bars end and when the head is full.
using System;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class StatusColumnTests
    {
        [Fact]
        public void The_head_is_380_DIP_always_and_the_foot_150_closed_380_open() // 2614B
        {
            Assert.Equal(380, StatusColumn.HeadWidth);
            Assert.Equal(150, StatusColumn.FootWidth(open: false, pinned: false));
            Assert.Equal(380, StatusColumn.FootWidth(open: true, pinned: false));
            Assert.Equal(380, StatusColumn.FootWidth(open: false, pinned: true));
            Assert.Equal(380, StatusColumn.FootWidth(open: true, pinned: true));
        }

        [Fact]
        public void The_foot_shows_words_only_when_it_is_wide() // 2614B
        {
            Assert.False(StatusColumn.FootShowsWords(false, false));
            Assert.True(StatusColumn.FootShowsWords(true, false));
            Assert.True(StatusColumn.FootShowsWords(false, true));
        }

        [Fact]
        public void The_menu_bar_ends_where_the_column_begins() // 2613A
        {
            Assert.Equal(1646 - 380, StatusColumn.MenuBarContentWidth(1646));
            Assert.Equal(0, StatusColumn.MenuBarContentWidth(300));
        }

        [Fact]
        public void The_window_buttons_have_what_the_foot_leaves() // 2613A
        {
            Assert.Equal(1646 - 150, StatusColumn.WindowButtonsWidth(1646, false, false));
            Assert.Equal(1646 - 380, StatusColumn.WindowButtonsWidth(1646, true, false));
            // pinned, the bar loses the foot's open width instead of its closed one: 230 DIP more
            Assert.Equal(230, StatusColumn.WindowButtonsWidth(1646, false, false) - StatusColumn.WindowButtonsWidth(1646, false, true));
            Assert.Equal(0, StatusColumn.WindowButtonsWidth(100, true, true));
        }

        [Fact]
        public void An_item_fits_while_the_head_has_room() // 2615A
        {
            Assert.True(StatusColumn.HeadHasRoom(326));          // today's right side, 326 DIP, has room for one more
            Assert.False(StatusColumn.HeadHasRoom(350));         // 350 + 36 is past 380
            Assert.True(StatusColumn.HeadHasRoom(344));          // 344 + 36 is exactly 380
            Assert.True(StatusColumn.HeadHasRoom(380, 0));
            Assert.False(StatusColumn.HeadHasRoom(380));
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
        [InlineData(true, false, false, false, false)]   // another screen lies beyond the right edge: no panel there
        public void The_column_belongs_on_a_full_bar_with_a_free_right_edge(bool on, bool shortBar, bool feature, bool free, bool expected) // 2613A
        {
            Assert.Equal(expected, StatusColumn.BelongsOn(on, shortBar, feature, free));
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
            }
            finally
            {
                StatusColumn.Changed -= handler;
                StatusColumn.Set(false, false);
            }
        }
    }
}
