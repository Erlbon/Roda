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
    }
}
