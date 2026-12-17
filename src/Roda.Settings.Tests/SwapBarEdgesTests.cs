using ManagedShell.AppBar;
using Xunit;

namespace Roda.Settings.Tests
{
    public class SwapBarEdgesTests
    {
        [Fact]
        public void Swap_exchanges_the_two_edges()
        {
            var s = new Roda.Common.Settings();
            s.SwapBarEdges();
            Assert.Equal(AppBarEdge.Bottom, s.MenuBarEdge);
            Assert.Equal(AppBarEdge.Top, s.TaskbarEdge);
            s.SwapBarEdges();
            Assert.Equal(AppBarEdge.Top, s.MenuBarEdge);
            Assert.Equal(AppBarEdge.Bottom, s.TaskbarEdge);
        }

        [Fact]
        public void Swap_keeps_both_bars_auto_hide()
        {
            var s = new Roda.Common.Settings { EnableMenuBarAutoHide = true, TaskbarMode = 2 };
            s.SwapBarEdges();
            Assert.True(s.EnableMenuBarAutoHide);
            Assert.Equal(2, s.TaskbarMode);
        }
    }
}
