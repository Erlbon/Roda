// Roda addition (10 Dec 2026, cards 2610C, 2611A). What the desktop button in the middle of the menu bar draws.
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Roda.VirtualDesktops.Tests
{
    public class DesktopButtonLogicTests
    {
        private static List<DesktopInfo> Desktops(int count, int current, params string[] names)
        {
            var list = new List<DesktopInfo>();
            for (int i = 1; i <= count; i++)
                list.Add(new DesktopInfo { Id = Guid.NewGuid(), Number = i, IsCurrent = i == current, Name = i <= names.Length ? names[i - 1] : "" });
            return list;
        }

        [Fact]
        public void Each_other_desktop_has_a_dot_on_the_side_where_it_lies() // 2610C
        {
            DesktopButtonModel m = DesktopButtonLogic.Build(Desktops(5, 3));
            Assert.Equal(new[] { 1, 2 }, m.Left.Select(d => d.Number));
            Assert.Equal(new[] { 4, 5 }, m.Right.Select(d => d.Number));
            Assert.Equal(3, m.Number);
            Assert.Equal(5, m.Total);
        }

        [Fact]
        public void The_first_desktop_has_dots_on_the_right_only_and_the_last_on_the_left_only() // 2610C
        {
            DesktopButtonModel first = DesktopButtonLogic.Build(Desktops(3, 1));
            Assert.Empty(first.Left);
            Assert.Equal(2, first.Right.Count);
            Assert.False(first.CanGoPrevious);
            Assert.True(first.CanGoNext);

            DesktopButtonModel last = DesktopButtonLogic.Build(Desktops(3, 3));
            Assert.Equal(2, last.Left.Count);
            Assert.Empty(last.Right);
            Assert.True(last.CanGoPrevious);
            Assert.False(last.CanGoNext);
        }

        [Fact]
        public void The_only_desktop_has_no_dots_and_no_arrows() // 2610C
        {
            DesktopButtonModel m = DesktopButtonLogic.Build(Desktops(1, 1));
            Assert.Empty(m.Left);
            Assert.Empty(m.Right);
            Assert.False(m.CanGoPrevious);
            Assert.False(m.CanGoNext);
        }

        [Fact]
        public void A_dots_tooltip_names_its_desktop() // 2610C
        {
            DesktopButtonModel m = DesktopButtonLogic.Build(Desktops(3, 2, "Mail", "Writing", "Games"));
            Assert.Equal("Go to Mail", DesktopButtonLogic.DotTip(m.Left[0].DisplayName));
            Assert.Equal("Go to Games", DesktopButtonLogic.DotTip(m.Right[0].DisplayName));
            Assert.Equal("Writing", m.DisplayName);
            Assert.Equal(3, m.Right[0].Number);   // a click goes to this number's desktop
        }

        [Fact]
        public void With_many_desktops_the_dots_nearest_the_coin_stay() // 2610C
        {
            DesktopButtonModel m = DesktopButtonLogic.Build(Desktops(30, 15), 4);
            Assert.Equal(new[] { 11, 12, 13, 14 }, m.Left.Select(d => d.Number));
            Assert.Equal(new[] { 16, 17, 18, 19 }, m.Right.Select(d => d.Number));
            Assert.Equal(10, m.HiddenLeft);
            Assert.Equal(11, m.HiddenRight);
        }

        [Fact]
        public void A_long_name_is_cut_and_the_full_one_kept() // 2610C
        {
            DesktopButtonModel m = DesktopButtonLogic.Build(Desktops(2, 1, "A very long desktop name indeed"));
            Assert.Equal("A very long desktop name indeed", m.DisplayName);
            Assert.EndsWith("…", m.ShortName);
            Assert.True(m.ShortName.Length <= 18);
        }

        [Fact]
        public void The_name_part_shows_the_program_in_front_else_the_desktops_name() // 3160A
        {
            Assert.Equal("Claude", DesktopButtonLogic.NameText(" Claude ", "Work"));
            Assert.Equal("Work", DesktopButtonLogic.NameText(null, "Work"));
            Assert.Equal("Work", DesktopButtonLogic.NameText("  ", "Work"));
        }

        [Fact]
        public void No_current_desktop_means_no_button() // 2610C
        {
            Assert.Null(DesktopButtonLogic.Build(Desktops(3, 0)));
            Assert.Null(DesktopButtonLogic.Build(null));
            Assert.Null(DesktopButtonLogic.Build(new List<DesktopInfo>()));
        }

        [Fact]
        public void The_wheel_goes_down_for_next_and_up_for_previous() // 2611A
        {
            Assert.Equal(+1, DesktopButtonLogic.WheelStep(-120));
            Assert.Equal(-1, DesktopButtonLogic.WheelStep(120));
            // the ends do not wrap round (Windows does not either)
            Assert.Equal(-1, DesktopLogic.Step(0, DesktopButtonLogic.WheelStep(120), 4));
            Assert.Equal(-1, DesktopLogic.Step(3, DesktopButtonLogic.WheelStep(-120), 4));
            Assert.Equal(1, DesktopLogic.Step(0, DesktopButtonLogic.WheelStep(-120), 4));
        }
    }
}
