// Roda addition (14 Dec 2026, 2871A). Where the live picture of a desktop and the windows in it go.
using System.Windows;
using Xunit;

namespace Roda.VirtualDesktops.Tests
{
    public class DesktopPreviewLayoutTests
    {
        private static readonly Rect Screen = new Rect(0, 0, 1920, 1080);

        [Fact]
        public void The_picture_stands_left_of_the_list_in_the_screens_proportions() // 2871A
        {
            Rect p = DesktopPreviewLayout.Picture(Screen, new Point(800, 40), gap: 10, maxWidth: 480, minWidth: 180).Value;
            Assert.Equal(new Rect(310, 40, 480, 270), p);
        }

        [Fact]
        public void With_little_room_the_picture_shrinks_and_with_too_little_there_is_none() // 2871A
        {
            Rect p = DesktopPreviewLayout.Picture(Screen, new Point(340, 40), gap: 10, maxWidth: 480, minWidth: 180).Value;
            Assert.Equal(new Rect(10, 40, 320, 180), p);
            Assert.Null(DesktopPreviewLayout.Picture(Screen, new Point(150, 40), gap: 10, maxWidth: 480, minWidth: 180));
        }

        [Fact]
        public void With_no_room_on_the_left_the_picture_stands_right_of_the_list() // 3924A
        {
            Rect p = DesktopPreviewLayout.Picture(Screen, new Point(12, 40), gap: 10, maxWidth: 480, minWidth: 180, listRight: 330, screenRight: 1920).Value;
            Assert.Equal(new Rect(340, 40, 480, 270), p);
            // too narrow on both sides: none
            Assert.Null(DesktopPreviewLayout.Picture(Screen, new Point(12, 40), gap: 10, maxWidth: 480, minWidth: 180, listRight: 330, screenRight: 500));
        }

        [Fact]
        public void Only_the_part_of_a_window_that_is_on_the_screen_is_drawn() // 2871A
        {
            // hangs 100 px off the left edge, with a 7 px shadow frame around what is seen
            var window = new Rect(-107, 93, 614, 407);
            var seen = new Rect(-100, 100, 600, 393);
            var part = DesktopPreviewLayout.Window(Screen, window, seen, pictureWidth: 480).Value;
            Assert.Equal(new Rect(107, 7, 500, 393), part.Source);
            Assert.Equal(new Rect(0, 25, 125, 98.25), part.Dest);
        }

        [Fact]
        public void A_window_on_another_screen_is_not_drawn() // 2871A
        {
            var away = new Rect(-1920, 0, 800, 600);
            Assert.Null(DesktopPreviewLayout.Window(Screen, away, away, pictureWidth: 480));
        }

        [Fact]
        public void A_windows_picture_keeps_its_proportions_and_is_never_enlarged() // 3260A
        {
            Assert.Equal(new Size(300, 150), DesktopPreviewLayout.Fit(new Size(1200, 600), new Size(300, 190)));
            Assert.Equal(new Size(95, 190), DesktopPreviewLayout.Fit(new Size(500, 1000), new Size(300, 190)));
            Assert.Equal(new Size(160, 90), DesktopPreviewLayout.Fit(new Size(160, 90), new Size(300, 190)));
        }

        [Fact]
        public void The_box_stands_above_its_button_and_stays_on_the_screen() // 3260A
        {
            var box = new Size(300, 200);
            Assert.Equal(new Point(450, 830), DesktopPreviewLayout.Above(Screen, new Rect(500, 1040, 200, 36), box, gap: 10));
            Assert.Equal(new Point(0, 830), DesktopPreviewLayout.Above(Screen, new Rect(0, 1040, 100, 36), box, gap: 10));
            Assert.Equal(new Point(1620, 830), DesktopPreviewLayout.Above(Screen, new Rect(1850, 1040, 70, 36), box, gap: 10));
        }

        [Fact]
        public void With_the_bar_at_the_screens_head_the_box_stands_below_its_button()
        {
            Assert.Equal(new Point(450, 46), DesktopPreviewLayout.Above(Screen, new Rect(500, 0, 200, 36), new Size(300, 200), gap: 10, below: true));
        }
    }
}
