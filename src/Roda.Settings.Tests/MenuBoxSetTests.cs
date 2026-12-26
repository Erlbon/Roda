// Roda addition (26 Dec 2026): how the user has set up the boxes of a top bar menu (MenuBoxSet.cs).
using System.Text.Json;
using Roda.Common;
using Xunit;
using RodaSettings = Roda.Common.Settings;

namespace Roda.Settings.Tests
{
    public class MenuBoxSetTests
    {
        private static readonly string[] All = { "a", "b", "c", "d" };

        private static MenuBoxSet Tasks(RodaSettings settings) => new MenuBoxSet(settings, "Tasks");

        [Fact]
        public void A_box_dropped_on_another_takes_its_place_whichever_way_it_came()
        {
            MenuBoxSet boxes = Tasks(new RodaSettings());
            Assert.Equal(All, boxes.InOrder(All));
            boxes.Move(All, "a", "c");
            Assert.Equal(new[] { "b", "c", "a", "d" }, boxes.InOrder(All));
            boxes.Move(All, "d", "b");
            Assert.Equal(new[] { "d", "b", "c", "a" }, boxes.InOrder(All));
        }

        [Fact]
        public void A_box_the_saved_order_does_not_name_stands_after_the_one_before_it() =>
            Assert.Equal(new[] { "c", "a", "b", "d" }, MenuBoxSet.InOrder(new[] { "c", "gone", "a", "d" }, All));

        [Fact]
        public void A_start_of_its_own_holds_each_time_and_a_fold_by_hand_only_until_the_menu_closes()
        {
            MenuBoxSet boxes = Tasks(new RodaSettings());
            boxes.StartAs("a", MenuBoxSet.Folded);
            Assert.False(boxes.IsFolded("a"));   // the box in front of the user does not change
            boxes.MenuClosed();
            Assert.True(boxes.IsFolded("a"));
            boxes.Fold("a", false);
            Assert.False(boxes.IsFolded("a"));
            boxes.MenuClosed();
            Assert.True(boxes.IsFolded("a"));

            boxes.Fold("b", true);   // as it was left
            boxes.MenuClosed();
            Assert.True(boxes.IsFolded("b"));
        }

        [Fact]
        public void What_is_chosen_is_there_after_a_restart_and_each_menu_has_its_own()
        {
            var settings = new RodaSettings();
            MenuBoxSet boxes = Tasks(settings);
            boxes.Move(All, "d", "a");
            boxes.TakeOff("b", true);
            boxes.StartAs("c", MenuBoxSet.Folded);

            var again = JsonSerializer.Deserialize<RodaSettings>(JsonSerializer.Serialize(settings));
            boxes = Tasks(again);
            Assert.Equal(new[] { "d", "a", "b", "c" }, boxes.InOrder(All));   // the one taken off keeps its place
            Assert.True(boxes.IsOff("b"));
            Assert.True(boxes.IsFolded("c"));
            Assert.False(new MenuBoxSet(again, "Files").IsOff("b"));
        }

        [Fact]
        public void What_is_kept_for_a_box_follows_it_to_a_new_name()
        {
            var settings = new RodaSettings();
            MenuBoxSet boxes = Tasks(settings);
            boxes.Move(All, "d", "a");
            boxes.StartAs("d", MenuBoxSet.Folded);
            boxes.MenuClosed();
            boxes.Rename("d", "new");
            Assert.Equal(new[] { "new", "a", "b", "c" }, boxes.InOrder(new[] { "a", "b", "c", "new" }));
            Assert.True(boxes.IsFolded("new"));
        }
    }
}
