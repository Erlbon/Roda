// Roda addition (new file, 16 Dec 2026, 2340A-2355C). Licensed under the Apache License 2.0.

using System;
using System.Linq;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class ScreenDesktopSetTests
    {
        private static HiddenWindow Hidden(ScreenDesktop d, long window) => new HiddenWindow { Window = window, Process = 7, Desktop = d.Id };

        [Fact]
        public void Screens_get_numbers_from_2_and_every_desktop_keeps_its_own()
        {
            var set = new ScreenDesktopSet();
            set.Sync(new[] { "left", "right" });

            Assert.Equal(2, set.ShownOn("left").Number);
            Assert.Equal(3, set.ShownOn("right").Number);

            Guid first = Guid.NewGuid(), second = Guid.NewGuid();
            Assert.Equal(new[] { 1, 4 }, set.WindowsNumbers(new[] { first, second }));
            Assert.Equal(5, set.Add("left").Number);   // 2342A: the lowest free number, and Windows' 4 is taken
            Assert.Equal(new[] { 1, 4 }, set.WindowsNumbers(new[] { first, second }));
        }

        [Fact]
        public void A_room_has_its_screens_own_number_and_no_desktops_in_use()
        {
            var set = new ScreenDesktopSet();
            set.Sync(new[] { "games", "plain", "ai" }, new[] { "games", "ai" });

            Assert.Equal(new[] { 2, 3, 4 }, new[] { "games", "plain", "ai" }.Select(s => set.ShownOn(s).Number));
            Assert.Equal(new[] { false, true, false }, new[] { "games", "plain", "ai" }.Select(s => set.Here(set.ShownOn(s))));
            Assert.Equal(new[] { 1, 5 }, set.WindowsNumbers(new[] { Guid.NewGuid(), Guid.NewGuid() }));
        }

        [Fact]
        public void The_numbers_come_back_after_another_screen_was_the_main_one_for_a_while()
        {
            var set = new ScreenDesktopSet();
            var screens = new[] { "a", "b", "c" };
            set.Sync(screens);

            set.Sync(new[] { "a", "b", "main" });   // as Windows does when a remote session ends
            set.Sync(screens);
            Assert.Equal(new[] { 2, 3, 4 }, screens.Select(s => set.ShownOn(s).Number));
        }

        [Fact]
        public void A_Windows_desktop_that_stands_for_a_screen_keeps_its_number_until_it_is_closed() // 2870A
        {
            var set = new ScreenDesktopSet();
            set.Sync(new[] { "left", "right" });
            Guid main = Guid.NewGuid(), left = Guid.NewGuid(), right = Guid.NewGuid();
            set.Windows[left] = 2;
            set.Windows[right] = 3;

            set = ScreenDesktopSet.FromText(set.ToText());   // Roda restarted in the session
            Assert.Equal(new[] { 1, 2, 3 }, set.WindowsNumbers(new[] { main, left, right }));
            Assert.Equal(new[] { 1 }, set.WindowsNumbers(new[] { main }));
            Assert.Empty(set.Windows);
        }

        [Fact]
        public void A_screen_that_goes_away_keeps_its_desktops_and_windows_for_its_return()
        {
            var set = new ScreenDesktopSet();
            set.Sync(new[] { "left", "right" });
            ScreenDesktop right = set.ShownOn("right"), second = set.Add("right");
            set.Shown["right"] = second.Id;
            set.Hidden.Add(Hidden(right, 100));

            set.Sync(new[] { "left" });
            Assert.False(set.Here(right));
            Assert.Equal(3, set.Add("left").Number);   // a screen that is not connected holds no number

            set.Sync(new[] { "left", "right" });
            Assert.Equal(second.Id, set.ShownOn("right").Id);
            Assert.Equal(right.Id, Assert.Single(set.Hidden).Desktop);
            Assert.Equal(new[] { 2, 4 }, set.Row("left").Select(d => d.Number));
            Assert.Equal(new[] { 3, 5 }, set.Row("right").Select(d => d.Number));
        }

        [Fact]
        public void Connected_screens_come_before_absent_ones_and_Windows_desktops()
        {
            Guid main = Guid.NewGuid(), second = Guid.NewGuid();
            var set = new ScreenDesktopSet();
            set.Sync(new[] { "office" });
            Assert.Equal(new[] { 1, 3 }, set.WindowsNumbers(new[] { main, second }));

            set.Sync(new[] { "portable" });
            Assert.Equal(2, set.ShownOn("portable").Number);
            Assert.Equal(new[] { 1, 3 }, set.WindowsNumbers(new[] { main, second }));

            set.Sync(new[] { "office", "portable" });
            Assert.Equal(new[] { 2, 3 }, new[] { "office", "portable" }.Select(s => set.ShownOn(s).Number));
            Assert.Equal(new[] { 1, 4 }, set.WindowsNumbers(new[] { main, second }));
        }

        [Fact]
        public void A_screen_keeps_its_number_when_the_desktop_that_had_it_moves_or_is_closed()
        {
            var set = new ScreenDesktopSet();
            set.Sync(new[] { "left", "right" });
            ScreenDesktop first = set.ShownOn("left"), other = set.Add("left");
            set.Show("left", other);
            set.Show("right", first);
            Assert.Equal(2, other.Number);
            Assert.Equal(new[] { 3, 4 }, set.Row("right").Select(d => d.Number));

            set.Close(set.Row("right")[0]);
            Assert.Equal(3, first.Number);
        }

        [Fact]
        public void A_desktop_picked_on_another_screen_moves_there_with_its_number()
        {
            var set = new ScreenDesktopSet();
            set.Sync(new[] { "left", "right" });
            set.Show("right", set.Add("left"));

            Assert.Equal(new[] { 2 }, set.Row("left").Select(d => d.Number));
            Assert.Equal(new[] { 3, 4 }, set.Row("right").Select(d => d.Number));
            Assert.Equal(4, set.ShownOn("right").Number);
        }

        [Fact]
        public void Closing_a_desktop_keeps_every_hidden_window_on_record()
        {
            var set = new ScreenDesktopSet();
            set.Sync(new[] { "left" });
            ScreenDesktop first = set.ShownOn("left");
            Assert.Null(set.AfterClosing("left"));   // the only one stays

            ScreenDesktop second = set.Add("left");
            set.Shown["left"] = second.Id;
            set.Hidden.Add(Hidden(first, 100));
            set.Close(second);

            Assert.Equal(first.Id, set.ShownOn("left").Id);
            Assert.Equal(first.Id, Assert.Single(set.Hidden).Desktop);
            Assert.Single(set.Desktops);
        }

        [Fact]
        public void A_desktop_that_is_not_shown_can_be_closed_and_its_windows_go_to_the_shown_one() // 3922D
        {
            var set = new ScreenDesktopSet();
            set.Sync(new[] { "left" });
            ScreenDesktop shown = set.ShownOn("left");
            ScreenDesktop other = set.Add("left");
            set.Hidden.Add(Hidden(other, 200));

            Assert.Equal(shown.Id, set.AfterClosing(other).Id);
            set.Close(other);

            Assert.Equal(shown.Id, set.ShownOn("left").Id);
            Assert.Equal(shown.Id, Assert.Single(set.Hidden).Desktop);
            Assert.Null(set.AfterClosing(shown));   // now the only one
        }

        [Fact]
        public void What_is_saved_brings_the_hidden_windows_back_after_a_restart()
        {
            var set = new ScreenDesktopSet();
            set.Sync(new[] { "left" });
            set.Hidden.Add(Hidden(set.Add("left"), 100));

            var read = ScreenDesktopSet.FromText(set.ToText());

            Assert.Equal(100, Assert.Single(read.Hidden).Window);
            Assert.Equal(set.ShownOn("left").Id, read.ShownOn("left").Id);
            Assert.Equal(new[] { 2, 3 }, read.Row("left").Select(d => d.Number));
            Assert.Empty(ScreenDesktopSet.FromText("not json").Desktops);
        }
    }
}
