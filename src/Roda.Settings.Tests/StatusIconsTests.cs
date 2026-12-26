// Roda addition (11 Dec 2026, the UX review's W8, the rest of card 2594A). The volume and search icons on the menu bar are
// drawn paths in the bar's text colour, not bitmaps; the volume keeps its four states.
using System;
using System.IO;
using System.Windows;
using System.Windows.Media;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class StatusIconsTests
    {
        private static string Src(params string[] parts)
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Roda.sln")) && !Directory.Exists(Path.Combine(dir, "Roda.Taskbar")))
                dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            return File.ReadAllText(Path.Combine(dir, Path.Combine(parts)));
        }

        [Theory]
        [InlineData(true, 0.8, VolumeState.Mute)]
        [InlineData(true, 0.0, VolumeState.Mute)]   // muted wins over level zero
        [InlineData(false, 0.0, VolumeState.Off)]
        [InlineData(false, 0.2, VolumeState.Low)]
        [InlineData(false, 0.49, VolumeState.Low)]
        [InlineData(false, 0.5, VolumeState.Full)]
        [InlineData(false, 1.0, VolumeState.Full)]
        public void The_volume_icon_keeps_its_mute_and_level_states_2594A(bool muted, double level, VolumeState expected)
        {
            Assert.Equal(expected, StatusIcons.StateFor(muted, level));
        }

        [Fact]
        public void Each_volume_state_has_its_own_drawing_that_parses_2594A()
        {
            var seen = new System.Collections.Generic.HashSet<string>();
            foreach (VolumeState s in Enum.GetValues(typeof(VolumeState)))
            {
                string data = StatusIcons.VolumePath(s);
                Assert.False(Geometry.Parse(data).Bounds.IsEmpty, s + " has no shape");
                Assert.True(seen.Add(data), s + " draws the same as another state");
            }
            Assert.False(Geometry.Parse(StatusIcons.Search).Bounds.IsEmpty);
        }

        [Fact]
        public void The_waves_grow_with_the_level_and_the_mute_has_a_cross_2594A()
        {
            double Width(VolumeState s) => Geometry.Parse(StatusIcons.VolumePath(s)).Bounds.Right;
            Assert.True(Width(VolumeState.Off) < Width(VolumeState.Low));
            Assert.True(Width(VolumeState.Low) < Width(VolumeState.Full));
            Assert.Contains("l5 5", StatusIcons.VolumePath(VolumeState.Mute));   // the cross
        }

        [Fact]
        public void The_drawings_stay_inside_the_grid_2594A()
        {
            foreach (VolumeState s in Enum.GetValues(typeof(VolumeState)))
            {
                Rect b = Geometry.Parse(StatusIcons.VolumePath(s)).Bounds;
                Assert.True(b.Left >= 0 && b.Top >= 0 && b.Right <= StatusIcons.Grid && b.Bottom <= StatusIcons.Grid, s + " " + b);
            }
            Rect q = Geometry.Parse(StatusIcons.Search).Bounds;
            Assert.True(q.Left >= 0 && q.Top >= 0 && q.Right <= StatusIcons.Grid && q.Bottom <= StatusIcons.Grid, "search " + q);
        }

        [Fact]
        public void The_icons_are_a_step_larger_than_the_16_DIP_bar_icons_2594A()
        {
            Assert.True(StatusIcons.BarSize >= 20);
            Assert.True(StatusIcons.BarSize <= 26, "the bar is 29 DIP high");
        }

        [Fact]
        public void The_bar_shows_the_volume_and_search_as_drawn_paths_in_the_text_colour_2594A()
        {
            foreach (string file in new[] { "Volume.xaml", "Search.xaml" })
            {
                string xaml = Src("Roda.MenuBarExtensions", file);
                Assert.DoesNotContain("<Image", xaml);   // no bitmap on the bar
                Assert.Contains("<Path", xaml);
                Assert.Contains("RelativeSource={RelativeSource AncestorType=MenuItem}", xaml);   // the menu bar's text colour
            }
            string cs = Src("Roda.MenuBarExtensions", "Volume.xaml.cs");
            // 887 and 888 (11 Dec 2026): the state is chosen by VolumeLogic.State (which uses StatusIcons.StateFor) from Windows' events
            Assert.Contains("StatusIcons.VolumePath", cs);
            Assert.Contains("VolumeSurface", cs);
            Assert.DoesNotContain("VolumeMuteIcon", cs);
            Assert.Contains("StatusIcons.StateFor", Src("Roda.Common", "VolumeLogic.cs"));
        }

        [Fact]
        public void The_front_program_menu_has_the_every_desktop_lines_2200A()
        {
            string cs = Src("Roda.MenuBar", "FrontProgramMenu.cs");
            Assert.Contains("DesktopMenuLines.Build", cs);
            string bar = Src("Roda.Taskbar", "RodaBar.xaml.cs");
            Assert.Contains("DesktopMenuLines.Build", bar);   // the two menus share one piece of code
            Assert.Contains("EveryDesktopLines.Build", Src("Roda.VirtualDesktops", "DesktopMenuLines.cs"));
        }
    }
}
