using Roda.MenuBar;
using Xunit;

namespace Roda.Network.Tests
{
    /// <summary>The strip of icons on top of the Programs menu, on a screen too narrow for three columns (1024 x 768 at 150 percent).</summary>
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
        public void Lines_are_counted_by_the_width_the_strip_has()
        {
            double Height(int tiles, int used) => ProgramsMenu.TopHeightFor(tiles, used, Room, false);

            Assert.Equal(Height(1, 0), Height(7, 0));   // seven icons fit
            Assert.True(Height(8, 0) > Height(7, 0));
            Assert.True(ProgramsMenu.OnOneLine(4, 3, Room));
            Assert.False(ProgramsMenu.OnOneLine(4, 4, Room));
            Assert.True(Height(4, 4) > Height(4, 3));
        }

        [Fact]
        public void The_strip_scrolls_with_the_list_only_on_a_screen_too_low_for_both()
        {
            const double programs = 44 + 46, install = programs + 84;
            bool TooLow(double screen, double height, double around, int icons)
            {
                double width = ProgramsMenu.TopWidthFor(3, screen - 40);
                return ProgramsMenu.IsTooLow(screen, height, width, around, ProgramsMenu.TopHeightFor(icons, 0, width, false));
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
