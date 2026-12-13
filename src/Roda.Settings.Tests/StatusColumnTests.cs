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
