// Roda addition (24 Dec 2026, 4264A). Where the copy of a window kept in sight stands, how big it is, and what is a click.
using System.Windows;
using Xunit;

namespace Roda.VirtualDesktops.Tests
{
    public class KeepInSightLayoutTests
    {
        // a copy is its picture (the window's proportions) between strips of 40 pixels together
        private const double Extra = 40, Min = 140;
        private static readonly Rect Screen = new Rect(0, 0, 1920, 1040);
        private static readonly Rect Copy = new Rect(1000, 700, 320, 200);   // a 2:1 picture, 320 x 160, in its strips

        private static double PictureRatio(Rect r) => r.Width / (r.Height - Extra);

        [Fact]
        public void The_first_copy_is_as_large_as_fits_in_the_windows_proportions_low_and_to_the_right() // 4264A
        {
            Size wide = KeepInSightLayout.FirstSize(16.0 / 9, Extra, new Size(320, 200), Min);
            Assert.Equal(new Size(320, 220), wide);
            Assert.Equal(new Rect(1588, 808, 320, 220), KeepInSightLayout.FirstPlace(Screen, wide, margin: 12));
            // a tall window is limited by the height, but never gets narrower than the strips need
            Assert.Equal(new Size(Min, 40 + 280), KeepInSightLayout.FirstSize(0.5, Extra, new Size(320, 200), Min));
        }

        [Fact]
        public void A_corner_pulled_keeps_the_proportions_and_the_opposite_corner() // 4264A
        {
            Rect right = KeepInSightLayout.Resize(Copy, KeepCorner.BottomRight, new Point(1500, 800), 2, Extra, Min, Screen.Size);
            Assert.Equal(new Rect(1000, 700, 500, 290), right);

            Rect left = KeepInSightLayout.Resize(Copy, KeepCorner.TopLeft, new Point(1100, 600), 2, Extra, Min, Screen.Size);
            Assert.Equal(new Rect(800, 600, 520, 300), left);
            Assert.Equal(PictureRatio(Copy), PictureRatio(left));
            Assert.Equal(Copy.BottomRight, left.BottomRight);
        }

        [Fact]
        public void A_corner_pulled_far_stops_at_the_smallest_and_at_the_screen() // 4264A
        {
            Assert.Equal(new Size(Min, 40 + 70), KeepInSightLayout.Resize(Copy, KeepCorner.BottomRight, new Point(1010, 710), 2, Extra, Min, Screen.Size).Size);
            Assert.Equal(new Size(1920, 40 + 960), KeepInSightLayout.Resize(Copy, KeepCorner.BottomRight, new Point(5000, 5000), 2, Extra, Min, Screen.Size).Size);
        }

        [Fact]
        public void The_copy_follows_when_its_window_changes_shape_and_stays_on_the_screen() // 4264A
        {
            // the window turned tall: the copy keeps its width, grows downwards as far as the screen allows, and is moved up
            Rect tall = KeepInSightLayout.Keep(Copy, 0.5, Extra, Min, new[] { Screen });
            Assert.Equal(new Rect(1000, 360, 320, 680), tall);
        }

        [Fact]
        public void A_copy_is_never_left_where_no_screen_is() // 4264A
        {
            var left = new Rect(0, 0, 1920, 1040);
            var right = new Rect(1920, 0, 1920, 1040);
            // its screen was unplugged: it comes to the one that is left
            Assert.Equal(new Rect(1600, 100, 320, 200), KeepInSightLayout.Keep(new Rect(2500, 100, 320, 200), 2, Extra, Min, new[] { left }));
            // across two screens: the one with more of it
            Assert.Equal(new Rect(1920, 100, 320, 200), KeepInSightLayout.Keep(new Rect(1800, 100, 320, 200), 2, Extra, Min, new[] { left, right }));
            // on none: the nearest
            Assert.Equal(new Rect(0, 0, 320, 200), KeepInSightLayout.Keep(new Rect(-900, -700, 320, 200), 2, Extra, Min, new[] { left, right }));
        }

        [Fact]
        public void A_shaky_click_is_still_a_click_and_a_pull_is_a_drag() // 4264A
        {
            var drag = new Size(4, 4);
            Assert.False(KeepInSightLayout.IsDrag(new Point(100, 100), new Point(103, 98), drag));
            Assert.True(KeepInSightLayout.IsDrag(new Point(100, 100), new Point(105, 100), drag));
            Assert.True(KeepInSightLayout.IsDrag(new Point(100, 100), new Point(100, 95), drag));
        }
    }
}
