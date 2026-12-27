using System;
using System.Linq;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class WindowOrderTests
    {
        private static int[] Bar(WindowOrder order, params int[] windows) =>
            order.For(windows.Select(w => (IntPtr)w).ToList(), h => true).Select(h => (int)h).ToArray();

        [Theory]
        [InlineData(10, 30, new[] { 20, 30, 10, 40 })]
        [InlineData(40, 20, new[] { 10, 40, 20, 30 })]
        public void A_dragged_window_takes_the_place_and_the_others_make_room(int window, int place, int[] expected)
        {
            var order = new WindowOrder();
            Bar(order, 10, 20, 30, 40);

            order.Move((IntPtr)window, (IntPtr)place);

            Assert.Equal(expected, Bar(order, 10, 20, 30, 40));
            Assert.Equal(expected.Append(50), Bar(order, 50, 10, 20, 30, 40));   // a new one stands last
        }

        [Fact]
        public void The_order_is_kept_while_the_windows_are_on_another_desktop()
        {
            var order = new WindowOrder();
            Bar(order, 10, 20, 30);
            order.Move((IntPtr)30, (IntPtr)10);

            Assert.Equal(new[] { 40 }, Bar(order, 40));

            Assert.Equal(new[] { 30, 10, 20 }, Bar(order, 10, 20, 30));
        }

        [Fact]
        public void A_window_that_closes_during_a_drag_does_no_harm()
        {
            var order = new WindowOrder();
            Bar(order, 10, 20, 30);
            order.For(new[] { (IntPtr)10, (IntPtr)20, (IntPtr)30 }, h => h != (IntPtr)30);   // 30 closed

            order.Move((IntPtr)10, (IntPtr)30);
            order.Move((IntPtr)30, (IntPtr)10);

            Assert.Equal(new[] { 10, 20 }, Bar(order, 10, 20));
        }
    }
}
