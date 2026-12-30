using System;
using System.Linq;
using Xunit;

namespace Roda.VirtualDesktops.Tests
{
    public class DesktopLogicTests
    {
        [Fact]
        public void Registry_list_is_ids_one_after_the_other()
        {
            Guid a = Guid.NewGuid(), b = Guid.NewGuid();
            byte[] bytes = a.ToByteArray().Concat(b.ToByteArray()).ToArray();
            Assert.Equal(new[] { a, b }, DesktopLogic.ParseIds(bytes));
            Assert.Empty(DesktopLogic.ParseIds(null));
            Assert.Empty(DesktopLogic.ParseIds(new byte[0]));
            Assert.Single(DesktopLogic.ParseIds(a.ToByteArray().Concat(new byte[7]).ToArray()));   // a broken tail is left out
        }

        [Fact]
        public void Other_programs_windows_go_to_the_ordinary_desktop_shown_or_shown_last() // 2346A, 2353A
        {
            DesktopInfo one = new() { Id = Guid.NewGuid() }, two = new() { Id = Guid.NewGuid() }, machine = new() { Id = Guid.NewGuid(), IsCurrent = true };
            var all = new[] { one, two, machine };
            bool Taken(Guid id) => id == machine.Id;
            Assert.Same(two, DesktopLogic.Ordinary(all, Taken, two.Id));
            Assert.Same(one, DesktopLogic.Ordinary(all, Taken, machine.Id));   // it was ordinary then
            (one.IsCurrent, machine.IsCurrent) = (true, false);
            Assert.Same(one, DesktopLogic.Ordinary(all, Taken, two.Id));
            Assert.Null(DesktopLogic.Ordinary(new[] { machine }, Taken, null));
        }

        [Fact]
        public void A_desktop_without_a_name_is_desktop_n() // 1847C
        {
            Assert.Equal("Desktop 3", DesktopLogic.DisplayName("", 3));
            Assert.Equal("Desktop 3", DesktopLogic.DisplayName("   ", 3));
            Assert.Equal("Writing", DesktopLogic.DisplayName(" Writing ", 3));
            Assert.Equal("Desktop 2", new DesktopInfo { Number = 2 }.DisplayName);
        }

        [Fact]
        public void Long_names_are_cut_on_the_bar() // 1848A+B
        {
            Assert.Equal("Work", DesktopLogic.ShortName("Work"));
            string s = DesktopLogic.ShortName("A very long desktop name indeed", 18);
            Assert.Equal(18, s.Length);
            Assert.EndsWith("…", s);
        }

        [Fact]
        public void Window_counts_read_well() // 2197B
        {
            Assert.Equal("no windows", DesktopLogic.WindowCountText(0));
            Assert.Equal("1 window", DesktopLogic.WindowCountText(1));
            Assert.Equal("5 windows", DesktopLogic.WindowCountText(5));
        }

        [Fact]
        public void Stepping_stops_at_the_ends() // 2197B wheel, 2198B keys
        {
            Assert.Equal(1, DesktopLogic.Step(0, +1, 3));
            Assert.Equal(-1, DesktopLogic.Step(2, +1, 3));
            Assert.Equal(-1, DesktopLogic.Step(0, -1, 3));
            Assert.Equal(1, DesktopLogic.Step(2, -1, 3));
            Assert.Equal(-1, DesktopLogic.Step(-1, +1, 3));
            Assert.Equal(-1, DesktopLogic.Step(0, +1, 0));
        }

        [Fact]
        public void A_closed_desktops_windows_go_left_or_for_the_first_right()
        {
            Assert.Equal(1, DesktopLogic.FallbackFor(2, 3));
            Assert.Equal(1, DesktopLogic.FallbackFor(0, 3));
            Assert.Equal(-1, DesktopLogic.FallbackFor(0, 1));   // the only desktop cannot be closed
            Assert.Equal(-1, DesktopLogic.FallbackFor(5, 3));
        }

        [Fact]
        public void Closing_asks_only_when_windows_are_on_it() // 2197B
        {
            Assert.Null(DesktopLogic.CloseQuestion("Work", 0, "Main"));
            Assert.Equal("Close \"Work\"? Its 1 window moves to \"Main\".", DesktopLogic.CloseQuestion("Work", 1, "Main"));
            Assert.Equal("Close \"Work\"? Its 3 windows move to \"Main\".", DesktopLogic.CloseQuestion("Work", 3, "Main"));
        }

        [Fact]
        public void Signature_changes_with_name_and_current()
        {
            var a = new[] { new DesktopInfo { Id = Guid.Empty, Number = 1, IsCurrent = true } };
            var b = new[] { new DesktopInfo { Id = Guid.Empty, Number = 1, IsCurrent = false } };
            var c = new[] { new DesktopInfo { Id = Guid.Empty, Number = 1, IsCurrent = true, Name = "X" } };
            Assert.NotEqual(DesktopLogic.Signature(a), DesktopLogic.Signature(b));
            Assert.NotEqual(DesktopLogic.Signature(a), DesktopLogic.Signature(c));
        }

        [Fact]
        public void Shapes_have_as_many_corners_as_the_number() // 1827A
        {
            for (int n = 3; n <= 12; n++) Assert.Equal(n, DesktopLogic.ShapePoints(n, 10, 10, 9).Count);
            Assert.Empty(DesktopLogic.ShapePoints(2, 10, 10, 9));
            Assert.Equal(12, DesktopLogic.CornersFor(12));
            Assert.Equal(1, DesktopLogic.CornersFor(13));
            Assert.Equal(1, DesktopLogic.CornersFor(1));
        }

        [Fact]
        public void Triangle_points_up_and_square_has_a_flat_top()
        {
            var tri = DesktopLogic.ShapePoints(3, 10, 10, 9);
            Assert.Equal(10, tri[0].X, 3);
            Assert.Equal(1, tri[0].Y, 3);
            var sq = DesktopLogic.ShapePoints(4, 10, 10, 9);
            Assert.Equal(sq[0].Y, sq[3].Y, 3);   // two corners share the top edge
            Assert.True(sq.All(p => p.X >= 1 && p.X <= 19 && p.Y >= 1 && p.Y <= 19));
        }

        [Fact]
        public void Reach_text_names_the_build() // 2196A
        {
            Assert.Contains("26200", DesktopLogic.ReachText(DesktopReach.Full, 26200));
            Assert.Contains("not available yet", DesktopLogic.ReachText(DesktopReach.Limited, 22000));
            Assert.Contains("Explorer", DesktopLogic.ReachText(DesktopReach.None, 26200));
            Assert.True(DesktopLogic.KnownBuild(26200));
            Assert.False(DesktopLogic.KnownBuild(22631));
        }
    }
}
