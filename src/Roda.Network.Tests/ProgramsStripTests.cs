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
    }
}
