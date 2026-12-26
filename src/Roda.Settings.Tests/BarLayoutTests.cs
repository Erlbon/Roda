// Roda addition (10 Dec 2026, card 2612B). The menu bar's layout rules: the desktop button stays in the middle.
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class BarLayoutTests
    {
        [Fact]
        public void The_desktop_button_sits_in_the_middle_and_never_moves() // 2612B
        {
            Assert.Equal(710, BarLayout.CentreLeft(1646, 226));
            Assert.Equal(0, BarLayout.CentreLeft(100, 300));   // never below the left edge
            // the button's centre is the bar's centre whatever its own width
            foreach (double w in new[] { 120.0, 226.0, 301.5 })
                Assert.Equal(1646 / 2.0, BarLayout.CentreLeft(1646, w) + w / 2, 6);
        }

        [Fact]
        public void What_the_right_side_cannot_hold_leaves_from_the_far_left_and_the_clock_stays() // 1928A
        {
            var items = new[] { ("Tray", 100.0, true), ("WiFi", 36.0, true), ("Clock", 110.0, false) };
            Assert.Empty(BarLayout.NoRoom(items, 332));
            Assert.Equal(new[] { "Tray" }, BarLayout.NoRoom(items, 200));
            // 1024 DIP with the panel pinned leaves about 12: everything that can go goes
            Assert.Equal(new[] { "Tray", "WiFi" }, BarLayout.NoRoom(items, 12));
        }

        [Fact]
        public void A_title_gives_way_before_any_icon_and_comes_back_when_everything_fits() // 1927A
        {
            var items = new[] { ("Volume", 36.0, true), ("Battery", 36.0, true), ("NowPlaying", 38.0, true), ("Clock", 110.0, false) };
            Assert.True(BarLayout.TitleFits(items, 120, 340));
            Assert.False(BarLayout.TitleFits(items, 120, 300));   // the title goes
            Assert.Empty(BarLayout.NoRoom(items, 300));           // and no icon does
            Assert.Equal(new[] { "Volume" }, BarLayout.NoRoom(items, 200));   // not enough without it: now an icon goes too
            Assert.False(BarLayout.TitleFits(items, 20, 200));    // and no title takes the place it left
        }

        [Fact]
        public void A_group_line_shows_only_between_two_groups_that_show_an_item() // 3952A, 1927A
        {
            (bool, string, bool) Line = (true, null, true), Clock = (false, null, true);
            (bool, string, bool) Item(string group, bool shown = true) => (false, group, shown);

            Assert.Equal(new[] { false, true, false, false }, BarLayout.LinesShown(new[] { Item("Hardware"), Line, Item("Tools"), Clock }));
            Assert.Equal(new[] { false, false, false, false }, BarLayout.LinesShown(new[] { Item("Hardware"), Line, Item("Tools", shown: false), Clock }));
            Assert.Equal(new[] { false, true, false, false, false }, BarLayout.LinesShown(new[] { Item("Hardware"), Line, Item("Tools", shown: false), Line, Item("Tray") }));
            Assert.Equal(new[] { false, false, false, false }, BarLayout.LinesShown(new[] { Item("Tools", shown: false), Line, Item("Tray"), Clock }));
            Assert.Equal(new[] { false, false }, BarLayout.LinesShown(new[] { Item("Hardware"), Item("Tools") }));   // moved to another group, the bar not made again yet
        }

        // 870: a bar button's progress strip, from the flags and the value a program gave the taskbar
        [Theory]
        [InlineData(0, ProgressKind.None)]
        [InlineData(1, ProgressKind.Indeterminate)]
        [InlineData(2, ProgressKind.Normal)]
        [InlineData(4, ProgressKind.Error)]
        [InlineData(8, ProgressKind.Paused)]
        [InlineData(6, ProgressKind.Error)]   // error wins over normal
        public void The_progress_flags_a_program_sets_pick_the_strip(int flags, ProgressKind kind) =>
            Assert.Equal(kind, TaskProgress.KindOf(flags));

        [Fact]
        public void The_strip_is_filled_to_the_value_held_to_0_to_100_and_full_when_indeterminate()
        {
            Assert.Equal(0.8, TaskProgress.Fraction(ProgressKind.Normal, 80), 6);
            Assert.Equal(1, TaskProgress.Fraction(ProgressKind.Normal, 250));
            Assert.Equal(0, TaskProgress.Fraction(ProgressKind.Paused, -5));
            Assert.Equal(1, TaskProgress.Fraction(ProgressKind.Indeterminate, 0));
            Assert.Equal(0, TaskProgress.Fraction(ProgressKind.None, 80));
        }
    }
}
