using System.Windows;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class WorkAreaFitTests
    {
        // Roda settings, 780 wide, centred by WPF on the 644 left beside the pinned status panel on a 1024 screen
        [Theory]
        [InlineData(0, -68, 0)]        // panel on the right
        [InlineData(380, 312, 380)]    // panel on the left
        public void AWindowWiderThanTheWorkAreaIsNarrowedIntoIt(double areaLeft, double centred, double expected)
        {
            Rect fit = WorkAreaFit.Inside(new Rect(centred, 84, 780, 600), new Rect(areaLeft, 28, 644, 704));

            Assert.Equal(new Rect(expected, 84, 644, 600), fit);
        }

        [Fact]
        public void ADraggedWindowIsPushedOutOfAPinnedPanelsStrip_butNotOutOfAnOpenEdge()
        {
            var bounds = new Rect(0, 0, 2880, 1800);
            var work = new Rect(18, 51, 2197, 1672);   // panel pinned on the right, bars at the top and left

            Assert.Equal(new Rect(1165, 300, 1050, 700), WorkAreaFit.PushOutOfReserved(new Rect(1400, 300, 1050, 700), bounds, work));
            Assert.Equal(new Rect(100, 51, 1050, 700), WorkAreaFit.PushOutOfReserved(new Rect(100, 20, 1050, 700), bounds, work));

            var free = new Rect(0, 0, 2880, 1800);   // nothing reserved: a window may hang off the edge
            Assert.Equal(new Rect(2500, 300, 1050, 700), WorkAreaFit.PushOutOfReserved(new Rect(2500, 300, 1050, 700), bounds, free));
        }

        [Fact]
        public void AWindowThatFitsIsOnlyMovedInFromTheEdges()
        {
            var area = new Rect(0, 28, 1540, 1000);

            Assert.Equal(new Rect(100, 100, 780, 600), WorkAreaFit.Inside(new Rect(100, 100, 780, 600), area));
            Assert.Equal(new Rect(760, 28, 780, 600), WorkAreaFit.Inside(new Rect(900, 0, 780, 600), area));
        }
    }
}
