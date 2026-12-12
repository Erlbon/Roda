using System;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>
    /// 12 Dec 2026: a DecoBorder that clips its content (ClipContent, as every menu box has) threw on every layout:
    /// it set the Transform of a frozen geometry. Roda 0.4.873 hit it as soon as a menu box was laid out. This lays one
    /// out for real, on a WPF thread.
    /// </summary>
    public class DecoBorderLayoutTests
    {
        private static void OnWpfThread(Action test)
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try { test(); }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(30)), "the layout test hung");
            Assert.Null(failed);
        }

        [Fact]
        public void A_box_that_clips_its_content_lays_out_and_clips_to_the_cut_shape()
        {
            OnWpfThread(() =>
            {
                var child = new Grid();
                var box = new DecoBorder
                {
                    CornerRadius = new CornerRadius(0, 0, 6, 6),
                    BorderThickness = new Thickness(1, 0, 1, 1),
                    Padding = new Thickness(4),
                    ClipContent = true,
                    Child = child,
                };

                box.Measure(new Size(200, 120));
                box.Arrange(new Rect(0, 0, 200, 120));
                box.Arrange(new Rect(0, 0, 180, 100));   // a second layout, as when a menu opens again

                Assert.NotNull(child.Clip);
                // the clip is in the child's own coordinates: the child starts 5 in (border 1 + padding 4), and the
                // clip is the box's inside (inset by the 1-pixel border), so its left edge is at -4 and it is 178 wide
                Rect bounds = child.Clip.Bounds;
                Assert.Equal(-4, bounds.Left, 3);
                Assert.Equal(178, bounds.Width, 3);
                Assert.False(child.Clip.FillContains(new Point(-4, 100 - 4 - 0.5)), "the cut corner is outside the clip");
                Assert.True(child.Clip.FillContains(new Point(50, 50)));
            });
        }

        [Fact]
        public void A_box_with_square_corners_does_not_clip()
        {
            OnWpfThread(() =>
            {
                var child = new Grid();
                var box = new DecoBorder { CornerRadius = new CornerRadius(0), ClipContent = true, Child = child };
                box.Measure(new Size(100, 50));
                box.Arrange(new Rect(0, 0, 100, 50));
                Assert.Null(child.Clip);
            });
        }
    }
}
