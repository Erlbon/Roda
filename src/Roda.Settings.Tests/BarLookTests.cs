// Roda addition (10 Dec 2026, the UX review, questions 2590-2595). Small guards for what Erlend decided about the look of
// the bars, so a later change does not quietly bring the old look back.
using System;
using System.IO;
using Xunit;

namespace Roda.Settings.Tests
{
    public class BarLookTests
    {
        private static string Src(params string[] parts)
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Roda.sln")) && !Directory.Exists(Path.Combine(dir, "Roda.Taskbar")))
                dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            return File.ReadAllText(Path.Combine(dir, Path.Combine(parts)));
        }

        [Fact]
        public void The_window_bar_has_no_italics_2595A()
        {
            string xaml = Src("Roda.Taskbar", "RodaBar.xaml");
            Assert.DoesNotContain("Italic", xaml);   // a minimised window is dimmed, never slanted
        }

        [Fact]
        public void The_window_count_is_not_orange_2593B()
        {
            string xaml = Src("Roda.Taskbar", "RodaBar.xaml");
            int at = xaml.IndexOf("x:Name=\"txtCount\"", StringComparison.Ordinal);
            Assert.True(at > 0);
            string tag = xaml.Substring(at, xaml.IndexOf("/>", at, StringComparison.Ordinal) - at);
            Assert.DoesNotContain("RodaBarAmber", tag);
        }

        [Fact]
        public void The_Roda_wheel_on_the_menu_bar_is_not_orange_2593A()
        {
            string cs = Src("Roda.MenuBar", "BarIcons.cs");
            int at = cs.IndexOf("public static void MakeWheelButton", StringComparison.Ordinal);
            Assert.True(at > 0, "the wheel button");
            string body = cs.Substring(at, cs.IndexOf("StyleButton(", at, StringComparison.Ordinal) - at);
            Assert.DoesNotContain("RodaAccent", body);   // the wheel takes the bar's text colour (2593A, 10 Dec 2026)
        }

        [Fact]
        public void The_close_cross_on_a_window_button_shows_only_on_hover_or_when_active_2591A()
        {
            string xaml = Src("Roda.Taskbar", "RodaBar.xaml");
            int at = xaml.IndexOf("x:Name=\"close\" AutomationProperties.Name=\"Close window\" Margin=\"4,0,0,0\"", StringComparison.Ordinal);
            Assert.True(at > 0, "the entry's close button");
            string button = xaml.Substring(at, xaml.IndexOf("</Button>", at, StringComparison.Ordinal) - at);
            Assert.Contains("Value=\"Collapsed\"", button);
            Assert.Contains("IsMouseOver", button);
            Assert.Contains("Value=\"Active\"", button);
        }

        // Roda addition (11 Dec 2026). Erlend: "it only took the folders, but not the system menus ... When hovering, they
        // should have depth". The flat buttons follow a new template (a theme loaded again) and are raised on hover.
        [Fact]
        public void Flat_buttons_stay_flat_after_a_theme_reload_and_are_raised_on_hover_2590A()
        {
            string cs = Src("Roda.Common", "FlatMenuButton.cs");
            Assert.Contains("SetBinding(WatchedTemplateProperty", cs);
            Assert.Contains("\"MenuHeaderButtonRaised\"", cs);
            Assert.Contains("\"MenuHeaderButtonSunken\"", cs);
            Assert.DoesNotContain("\"MenuHeaderHoverBackground\"", cs);   // the old flat hover fill
        }

        [Theory]
        [InlineData("Default.xaml")]
        [InlineData("Light.xaml")]
        [InlineData("Glass.xaml")]
        [InlineData("Metal Light.xaml")]
        [InlineData("Metal Dark.xaml")]
        public void Every_theme_has_its_own_raised_and_pushed_in_button(string theme)
        {
            string xaml = Src("Roda", "Themes", theme);
            Assert.Contains("x:Key=\"MenuHeaderButtonRaised\"", xaml);
            Assert.Contains("x:Key=\"MenuHeaderButtonSunken\"", xaml);
        }
    }
}
