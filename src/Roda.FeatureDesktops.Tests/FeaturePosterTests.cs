using System.Windows;
using System.Windows.Media;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    // Roda addition (11 Dec 2026): the feature desktops' posters. Drawn, but no window is opened.
    public class FeaturePosterTests
    {
        [Theory]
        [InlineData(FeatureKinds.Media)]
        [InlineData(FeatureKinds.Machine)]
        [InlineData(FeatureKinds.Hardware)]
        [InlineData(FeatureKinds.Web)]
        [InlineData(FeatureKinds.Ai)]
        [InlineData(FeatureKinds.Games)]
        [InlineData("MEDIA")]
        [InlineData("a kind of your own")]
        [InlineData(null)]
        public void Every_kind_has_a_poster_that_covers_the_canvas(string kind)
        {
            var brush = Assert.IsType<DrawingBrush>(FeaturePoster.For(kind, new Size(2560, 560)));
            Assert.True(brush.IsFrozen);
            Assert.Equal(new Rect(0, 0, FeaturePoster.CanvasWidth(new Size(2560, 560)), FeaturePoster.Height), brush.Drawing.Bounds);
        }

        [Theory]
        [InlineData(1600, 900)]
        [InlineData(1920, 480)]
        [InlineData(480, 320)]
        [InlineData(900, 1600)]
        [InlineData(3440, 1440)]
        [InlineData(2560, 560)]
        public void The_view_has_the_screens_shape_stays_on_the_canvas_and_shows_the_motif(double w, double h)
        {
            Rect v = FeaturePoster.View(new Size(w, h));
            Assert.Equal(w / h, v.Width / v.Height, 2);
            Assert.True(v.Left >= 0 && v.Top >= 0 && v.Right <= FeaturePoster.CanvasWidth(new Size(w, h)) + 0.001 && v.Bottom <= FeaturePoster.Height);
            Assert.True(v.Contains(FeaturePoster.Middle(new Size(w, h))));
        }

        [Fact]
        public void No_size_yet_is_the_whole_canvas() =>
            Assert.Equal(new Rect(0, 0, FeaturePoster.Least, FeaturePoster.Height), FeaturePoster.View(new Size(0, 0)));
    }
}
