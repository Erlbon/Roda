using System;
using System.Linq;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class TitleNumbersTests
    {
        private static int[] Bar(TitleNumbers numbers, params (int Window, string Title)[] windows) =>
            numbers.For(windows.Select(w => ((IntPtr)w.Window, w.Title)).ToList(), h => true);

        [Fact]
        public void Only_windows_that_share_a_title_are_numbered()
        {
            Assert.Equal(new[] { 1, 0, 2 }, Bar(new TitleNumbers(), (10, "This PC"), (20, "Notepad"), (30, "This PC")));
        }

        [Fact]
        public void A_window_keeps_its_number_when_others_close_and_open()
        {
            var numbers = new TitleNumbers();
            Bar(numbers, (10, "This PC"), (20, "This PC"), (30, "This PC"));
            bool Open(IntPtr h) => h != (IntPtr)10;

            var left = numbers.For(new[] { ((IntPtr)20, "This PC"), ((IntPtr)30, "This PC") }, Open);
            var again = numbers.For(new[] { ((IntPtr)20, "This PC"), ((IntPtr)30, "This PC"), ((IntPtr)40, "This PC") }, Open);

            Assert.Equal(new[] { 2, 3 }, left);
            Assert.Equal(new[] { 2, 3, 1 }, again);
        }

        [Fact]
        public void A_window_left_out_for_a_while_comes_back_with_its_number()
        {
            var numbers = new TitleNumbers();
            Bar(numbers, (10, "This PC"), (20, "This PC"));

            Assert.Equal(new[] { 0 }, Bar(numbers, (20, "This PC")));   // the other is on another desktop
            Assert.Equal(new[] { 2, 1 }, Bar(numbers, (20, "This PC"), (10, "This PC")));
        }

        [Fact]
        public void A_window_that_changes_title_is_numbered_afresh()
        {
            var numbers = new TitleNumbers();
            Bar(numbers, (10, "This PC"), (20, "This PC"));

            Assert.Equal(new[] { 0, 0 }, Bar(numbers, (10, "Downloads"), (20, "This PC")));
            Assert.Equal(new[] { 1, 2 }, Bar(numbers, (10, "Downloads"), (30, "Downloads")));
        }
    }
}
