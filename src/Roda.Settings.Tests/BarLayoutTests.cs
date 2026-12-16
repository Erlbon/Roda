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
