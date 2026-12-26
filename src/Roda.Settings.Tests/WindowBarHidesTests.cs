// Roda addition (25 Dec 2026, 867): the window bar hides only for somebody who chose it since it can.
using System.Drawing;
using System.IO;
using ManagedShell.AppBar;
using Roda.Common;
using Xunit;
using RodaSettings = Roda.Common.Settings;

namespace Roda.Settings.Tests
{
    public class WindowBarHidesTests
    {
        [Theory]
        [InlineData(1)]   // over the windows
        [InlineData(2)]   // hides by itself
        public void A_choice_from_before_the_bar_could_hide_is_forgotten_and_a_new_one_is_kept(int old)
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, "{\"TaskbarMode\":" + old + ",\"TaskbarEdge\":1}");

            var sf = new SettingsFile<RodaSettings>(file, new RodaSettings());
            Assert.Equal(0, sf.Settings.TaskbarMode);
            Assert.Equal(AppBarEdge.Top, sf.Settings.TaskbarEdge);   // the rest of the file is read

            sf.Settings.TaskbarMode = 2;
            sf.Settings = sf.Settings;   // saves
            Assert.Equal(2, new SettingsFile<RodaSettings>(file, new RodaSettings()).Settings.TaskbarMode);
        }

        [Fact]
        public void A_window_reaches_the_bar_only_by_more_than_a_hair()   // 933
        {
            var bar = new Rectangle(0, 1040, 1920, 40);   // bottom edge of a 1920 x 1080 screen

            Assert.True(AppBars.Reaches(bar, new Rectangle(-8, 0, 1936, 1088)));   // maximised
            Assert.True(AppBars.Reaches(bar, new Rectangle(100, 500, 800, 560)));   // moved over the bar
            Assert.False(AppBars.Reaches(bar, new Rectangle(100, 500, 800, 540)));   // ends where the bar begins
            Assert.False(AppBars.Reaches(bar, new Rectangle(100, 500, 800, 542)));   // one pixel in: still no
            Assert.False(AppBars.Reaches(bar, new Rectangle(1920, 0, 1920, 1080)));   // on the screen beside
        }

        [Fact]
        public void The_pointer_runs_past_an_edge_only_where_another_screen_lies_beyond_it()
        {
            var main = new Rectangle(0, 0, 1920, 1080);
            var beside = new Rectangle(1920, 200, 2560, 1440);   // lower than the main screen, but not under it
            var under = new Rectangle(1000, 1080, 1920, 1080);   // under a part of it

            Assert.True(AppBars.PointerStopsAt(AppBarEdge.Bottom, main, new[] { main, beside }));
            Assert.False(AppBars.PointerStopsAt(AppBarEdge.Bottom, main, new[] { main, under }));
            Assert.True(AppBars.PointerStopsAt(AppBarEdge.Top, main, new[] { main, under }));
            Assert.False(AppBars.PointerStopsAt(AppBarEdge.Top, under, new[] { main, under }));
        }
    }
}
