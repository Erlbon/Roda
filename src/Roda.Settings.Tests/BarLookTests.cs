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
            return File.ReadAllText(SrcPath(parts));
        }

        private static string SrcPath(params string[] parts)
        {
            string dir = AppContext.BaseDirectory;
            while (dir != null && !File.Exists(Path.Combine(dir, "Roda.sln")) && !Directory.Exists(Path.Combine(dir, "Roda.Taskbar")))
                dir = Path.GetDirectoryName(dir);
            Assert.NotNull(dir);
            return Path.Combine(dir, Path.Combine(parts));
        }

        // 2720 2721 (11 Dec 2026): Roda's typeface is Jost, for text and titles. Erlend: "2720: Jost · 2721: same as text".
        [Fact]
        public void Rodas_typeface_is_Jost_and_ships_with_Roda_2720()
        {
            string theme = Src("Roda", "Themes", "Default.xaml");
            Assert.Contains("<FontFamily x:Key=\"GlobalFontFamily\">pack://application:,,,/Roda.Common;component/Fonts/#Jost,", theme);
            Assert.Contains("<FontFamily x:Key=\"DialogFontFamily\">pack://application:,,,/Roda.Common;component/Fonts/#Jost,", theme);
            Assert.DoesNotContain("Calibri", Src("Roda.Taskbar", "RodaBar.xaml"));
            Assert.Contains("<Resource Include=\"Fonts\\Jost-*.ttf\" />", Src("Roda.Common", "Roda.Common.csproj"));
            foreach (string weight in new[] { "Light", "Regular", "Medium", "SemiBold", "Bold", "Italic" })
                Assert.True(File.Exists(SrcPath("Roda.Common", "Fonts", "Jost-" + weight + ".ttf")), weight);
            Assert.Contains("SIL Open Font License", Src("Roda.Common", "Fonts", "Jost-OFL.txt"));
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
    }
}
