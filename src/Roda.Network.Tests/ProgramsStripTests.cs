using System.Linq;
using Roda.MenuBar;
using Xunit;

namespace Roda.Network.Tests
{
    /// <summary>The boxes of the Programs menu: those with icons, on a screen too narrow for three columns (1024 x 768 at 150
    /// percent), and the order the user gave them.</summary>
    public class ProgramsStripTests
    {
        private const double Room = 1024 / 1.5 - 40;

        [Fact]
        public void The_strip_is_never_wider_than_the_menu_can_be()
        {
            Assert.Equal(Room, ProgramsMenu.TopWidthFor(2, Room));
            Assert.Equal(ProgramsMenu.TopWidthFor(3, 1880), ProgramsMenu.TopWidthFor(2, 1880));   // with room for it: three columns, as before
        }

        [Fact]
        public void Boxes_with_icons_share_a_line_while_they_fit_and_fill_it()
        {
            Assert.Equal(ProgramsMenu.TilesHeight(1, Room), ProgramsMenu.TilesHeight(7, Room));   // seven icons fit
            Assert.True(ProgramsMenu.TilesHeight(8, Room) > ProgramsMenu.TilesHeight(7, Room));

            Assert.Equal(2, Assert.Single(ProgramsMenu.LinesFor(new[] { 4, 3 }, Room)).Count);
            Assert.Equal(new[] { 1, 1 }, ProgramsMenu.LinesFor(new[] { 4, 4 }, Room).Select(line => line.Count));
            foreach (int[] boxes in new[] { new[] { 1 }, new[] { 4, 3 }, new[] { 30, 2, 0, 6 } })
                Assert.All(ProgramsMenu.LinesFor(boxes, Room), line => Assert.Equal(Room, line.Sum(), 6));
        }

        [Fact]
        public void A_box_the_saved_order_does_not_name_stands_after_the_one_before_it()
        {
            string[] all = { "*icons", "*used", "Games", "Office", "Uncategorized" };

            Assert.Equal(all, ProgramsMenu.InOrder(new string[0], all));
            Assert.Equal(new[] { "Office", "*icons", "*used", "Games", "Uncategorized" },
                ProgramsMenu.InOrder(new[] { "Office", "Deleted", "*icons", "*used", "Uncategorized" }, all));
        }

        [Fact]
        public void The_strip_scrolls_with_the_list_only_on_a_screen_too_low_for_both()
        {
            const double programs = 44 + 46, install = programs + 84;
            bool TooLow(double screen, double height, double around, int icons)
            {
                double width = ProgramsMenu.TopWidthFor(3, screen - 40);
                return ProgramsMenu.IsTooLow(screen, height, width, around, ProgramsMenu.TilesHeight(icons, width) + 60);   // 60: the box around them
            }

            Assert.True(TooLow(1024 / 1.5, 768 / 1.5, install, 13));
            Assert.True(TooLow(1024 / 1.5, 768 / 1.5, programs, 10));
            foreach (double scale in new[] { 1, 1.25, 1.5 })
            {
                Assert.False(TooLow(1920 / scale, 1080 / scale, install, 13));
                Assert.False(TooLow(1920 / scale, 1080 / scale, programs, 13));
            }
            Assert.False(TooLow(1366, 768, install, 13));
        }
    }
}
