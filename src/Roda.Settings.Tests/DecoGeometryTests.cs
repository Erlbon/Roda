// Roda addition (11 Dec 2026, 2722). The shape of Roda's cut corners (DecoBorder): each corner's CornerRadius is the
// length of its 45° cut, a frame keeps its width along the cuts, and no corner is cut past half the box.
using System.Windows;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class DecoGeometryTests
    {
        [Fact]
        public void Each_corner_loses_a_triangle_of_its_cut()
        {
            var g = DecoGeometry.Chamfer(new Rect(0, 0, 40, 20), new CornerRadius(4), new Thickness(0));
            Assert.Equal(40 * 20 - 4 * (4 * 4 / 2.0), g.GetArea(), 3);   // four triangles of 4 by 4
            Assert.Equal(new Rect(0, 0, 40, 20), g.Bounds);
        }

        [Fact]
        public void A_menu_keeps_square_top_corners_and_cut_feet()
        {
            var g = DecoGeometry.Chamfer(new Rect(0, 0, 100, 50), new CornerRadius(0, 0, 6, 6), new Thickness(0));
            Assert.Equal(100 * 50 - 2 * 18, g.GetArea(), 3);
            Assert.True(g.FillContains(new Point(0.5, 0.5)));      // top left: square
            Assert.False(g.FillContains(new Point(0.5, 49.5)));    // bottom left: cut
        }

        [Fact]
        public void The_inside_of_a_frame_moves_in_by_its_width()
        {
            var g = DecoGeometry.Chamfer(new Rect(0, 0, 40, 20), new CornerRadius(4), new Thickness(1));
            Rect b = g.Bounds;
            Assert.Equal(1, b.Left, 3);
            Assert.Equal(1, b.Top, 3);
            Assert.Equal(39, b.Right, 3);
            Assert.Equal(19, b.Bottom, 3);
        }

        [Fact]
        public void No_corner_is_cut_past_half_the_box()
        {
            var g = DecoGeometry.Chamfer(new Rect(0, 0, 10, 10), new CornerRadius(50), new Thickness(0));
            Assert.Equal(50, g.GetArea(), 3);   // a diamond: every corner cut by 5
        }

        [Fact]
        public void Square_corners_draw_as_a_plain_box()
        {
            Assert.True(DecoGeometry.IsSquare(new CornerRadius(0)));
            var g = DecoGeometry.Chamfer(new Rect(0, 0, 30, 25), new CornerRadius(0), new Thickness(0));
            Assert.Equal(30 * 25, g.GetArea(), 3);
        }
    }
}
