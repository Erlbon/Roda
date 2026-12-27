// Roda addition (25 Dec 2026, 4321A). Where the overview on Win+Tab puts the desktops and the windows, and which windows it shows.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using Xunit;

namespace Roda.VirtualDesktops.Tests
{
    public class OverviewLayoutTests
    {
        private static readonly Size Wide = new Size(1920, 1000), Tall = new Size(1080, 1840);

        // a maximised window, a phone's tall one, a small dialog, one that lies over two screens and an ordinary one, over and over
        private static readonly Size[] Kinds = { new Size(1920, 1000), new Size(420, 900), new Size(380, 160), new Size(3840, 600), new Size(1200, 800) };

        [Theory]
        [InlineData(1)]
        [InlineData(3)]
        [InlineData(12)]
        [InlineData(30)]
        public void Every_window_has_a_place_of_its_own_in_its_proportions(int count)
        {
            Size[] windows = Enumerable.Range(0, count).Select(i => Kinds[i % Kinds.Length]).ToArray();
            foreach (Size screen in new[] { Wide, Tall })
            {
                Rect area = OverviewLayout.Below(screen, OverviewLayout.Desktops(screen, 3, screen.Width / screen.Height));
                List<OverviewBox> boxes = OverviewLayout.Windows(area, windows);

                Assert.Equal(count, boxes.Count);
                for (int i = 0; i < count; i++)
                {
                    Rect picture = boxes[i].Picture;
                    Assert.True(area.Contains(boxes[i].Box) && boxes[i].Box.Contains(picture), $"window {i} on {screen}");
                    Assert.True(picture.Width <= windows[i].Width && picture.Height <= windows[i].Height, "never larger than it is");
                    double ratio = windows[i].Width / windows[i].Height;   // to the nearest pixel either way
                    Assert.InRange(picture.Width, (picture.Height - 1) * ratio - 1, (picture.Height + 1) * ratio + 1);
                    if (i > 0) Assert.True(boxes[i].Box.Top >= boxes[i - 1].Box.Bottom || boxes[i].Box.Left >= boxes[i - 1].Box.Right, "read from the left, row by row");
                    foreach (OverviewBox other in boxes.Skip(i + 1))
                        Assert.False(boxes[i].Box.IntersectsWith(other.Box), "no box lies over another");
                }
            }
        }

        [Fact]
        public void The_pictures_are_as_large_as_their_number_allows()
        {
            Rect area = OverviewLayout.Below(Wide, OverviewLayout.Desktops(Wide, 3, 1.92));
            double Height(int count) => OverviewLayout.Windows(area, Enumerable.Repeat(new Size(1600, 900), count).ToList())[0].Picture.Height;
            Assert.InRange(Height(1), 600, 900);
            Assert.InRange(Height(3), 300, 600);
            Assert.InRange(Height(12), 130, 300);
            Assert.InRange(Height(30), 70, 130);
        }

        [Theory]
        [InlineData(1)]
        [InlineData(20)]
        public void The_desktops_and_the_box_for_a_new_one_stand_in_one_row_on_the_screen(int desktops)
        {
            foreach (Size screen in new[] { Wide, Tall })
            {
                List<OverviewBox> row = OverviewLayout.Desktops(screen, desktops, screen.Width / screen.Height);
                Assert.Equal(desktops + 1, row.Count);
                Assert.True(row[0].Box.Left >= 0 && row[^1].Box.Right <= screen.Width);
                for (int i = 1; i < row.Count; i++) Assert.True(row[i].Box.Left > row[i - 1].Box.Right && row[i].Box.Top == row[0].Box.Top);
                Assert.All(row, b => Assert.True(b.Picture.Width >= 15 && b.Box.Contains(b.Picture)));
            }
        }

        [Fact]
        public void Only_the_windows_of_the_desktop_you_are_on_are_shown_in_their_order()
        {
            Guid here = Guid.NewGuid(), other = Guid.NewGuid();
            IntPtr mine = 1, away = 2, everywhere = 3, unnamed = 4, inARoom = 5, last = 6;
            var on = new Dictionary<IntPtr, Guid?> { [mine] = here, [away] = other, [everywhere] = other, [unnamed] = null, [inARoom] = here, [last] = here };
            List<IntPtr> Shown(Guid? current) =>
                OverviewLayout.OnDesktop(new[] { last, away, everywhere, unnamed, inARoom, mine }, current, h => on[h], h => h == everywhere, h => h == inARoom);

            Assert.Equal(new[] { last, everywhere, unnamed, mine }, Shown(here));
            // safe mode: Windows has no desktops for Roda
            Assert.Equal(new[] { last, away, everywhere, unnamed, mine }, Shown(null));
        }
    }
}
