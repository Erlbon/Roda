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
    }
}
