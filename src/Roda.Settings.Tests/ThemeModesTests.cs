using System;
using System.Text.Json;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Roda.Common;
using Xunit;
using RodaSettings = Roda.Common.Settings;

namespace Roda.Settings.Tests
{
    // 1875B 1876A 1879B 1880A 1891B 1892C (6 Dec 2026): following Windows' light/dark mode with two lists, and the
    // see-through step per theme. The lists and the steps are saved under the old names for Dark and Light until
    // Ianitor pins a RodaPE built after this change (ThemeNamesTests).
    public class ThemeModesTests
    {
        [Theory]
        [InlineData(false, null, null, false, "Default")]
        [InlineData(true, null, null, false, "Ianitor Light")]
        [InlineData(false, null, null, true, "Ianitor")]
        [InlineData(false, "Metal Dark", "Metal Light", false, "Metal Dark")]
        [InlineData(true, "Metal Dark", "Metal Light", false, "Metal Light")]
        [InlineData(false, "Glass", "Ianitor Light", false, "Glass")]
        [InlineData(false, "Default", "Ianitor Light", true, "Ianitor")]
        public void Windows_mode_picks_the_matching_lists_theme_saved_under_its_old_name(
            bool windowsLight, string whenDark, string whenLight, bool pe, string saved)
        {
            Assert.Equal(saved, ThemeModes.ThemeFor(windowsLight, whenDark, whenLight, pe));
        }

        [Fact]
        public void The_lists_split_the_themes_into_dark_and_light()
        {
            var themes = new[] { "Dark", "Light", "Glass", "Metal Light", "Metal Dark", "Wood Light", "Wood Dark", "My Own" };
            Assert.Equal(new[] { "Dark", "Glass", "Metal Dark", "Wood Dark", "My Own" }, ThemeModes.DarkList(themes));
            Assert.Equal(new[] { "Light", "Metal Light", "Wood Light" }, ThemeModes.LightList(themes));
        }

        [Theory]
        [InlineData("Default", "Default", false)]
        [InlineData("Default", "Ianitor", false)]   // both are Dark: the old saved name is kept as it is
        [InlineData("Ianitor Light", "Ianitor Light", false)]
        [InlineData("Default", "Ianitor Light", true)]
        [InlineData("Glass", "Default", true)]
        public void The_theme_changes_only_when_it_is_another_theme(string saved, string wanted, bool change)
        {
            Assert.Equal(change, ThemeModes.NeedsChange(saved, wanted));
        }

        [Theory]
        [InlineData(null, "Glass", SeeThroughStep.Strong)]
        [InlineData(null, "Dark", SeeThroughStep.Off)]
        [InlineData(null, "Ianitor Light", SeeThroughStep.Off)]
        [InlineData("Glass=Light", "Glass", SeeThroughStep.Light)]
        [InlineData("Default=Medium", "Dark", SeeThroughStep.Medium)]
        [InlineData("Ianitor=Medium", "Default", SeeThroughStep.Medium)]
        [InlineData("Ianitor Light=Strong;Glass=Off", "Light", SeeThroughStep.Strong)]
        [InlineData("Ianitor Light=Strong;Glass=Off", "Glass", SeeThroughStep.Off)]
        [InlineData("Glass=Nonsense;Metal Dark=", "Glass", SeeThroughStep.Strong)]
        [InlineData("garbage;;=Light", "Metal Dark", SeeThroughStep.Off)]
        public void Each_theme_keeps_its_own_see_through_step(string steps, string theme, SeeThroughStep step)
        {
            Assert.Equal(step, ThemeModes.StepFor(steps, theme));
        }

        [Fact]
        public void Changing_one_themes_step_keeps_the_others_and_writes_old_names()
        {
            string steps = ThemeModes.WithStep(null, "Light", SeeThroughStep.Medium, false);
            Assert.Equal("Ianitor Light=Medium", steps);
            steps = ThemeModes.WithStep(steps, "Dark", SeeThroughStep.Light, false);
            Assert.Equal("Ianitor Light=Medium;Default=Light", steps);
            steps = ThemeModes.WithStep(steps, "Light", SeeThroughStep.Off, false);
            Assert.Equal("Default=Light;Ianitor Light=Off", steps);
            Assert.Equal(SeeThroughStep.Light, ThemeModes.StepFor(steps, "Dark"));
            Assert.Equal(SeeThroughStep.Off, ThemeModes.StepFor(steps, "Ianitor Light"));
            Assert.Equal(SeeThroughStep.Strong, ThemeModes.StepFor(steps, "Glass"));
            Assert.Equal("Ianitor=Strong", ThemeModes.WithStep(null, "Dark", SeeThroughStep.Strong, true));
        }

        [Fact]
        public void The_steps_go_from_solid_to_half()
        {
            Assert.Equal(1.0, ThemeModes.Opacity(SeeThroughStep.Off));
            Assert.True(ThemeModes.Opacity(SeeThroughStep.Light) > ThemeModes.Opacity(SeeThroughStep.Medium));
            Assert.True(ThemeModes.Opacity(SeeThroughStep.Medium) > ThemeModes.Opacity(SeeThroughStep.Strong));
            Assert.Equal(0.5, ThemeModes.Opacity(SeeThroughStep.Strong));
        }

        // 4338A (25 Dec 2026): over a white page half a layer left Glass's text at 3.2 to 1
        [Theory]
        [InlineData(SeeThroughStep.Strong, 0.77)]
        [InlineData(SeeThroughStep.Light, 0.85)]
        [InlineData(SeeThroughStep.Off, 1.0)]
        public void What_may_lie_over_something_light_is_never_clearer_than_the_firm_step(SeeThroughStep step, double opacity) =>
            Assert.Equal(opacity, ThemeModes.Opacity(step, firm: true));

        [Theory]
        [InlineData("a white page", 255, 255, true)]
        [InlineData("a light sky along the top", 230, 40, true)]
        [InlineData("a dark picture", 40, 40, false)]
        [InlineData("a bright moon in the middle", 40, 255, false)]
        public void A_wallpaper_is_light_when_it_is_light_where_the_bars_lie(string what, byte top, byte middle, bool light)
        {
            const int width = 480, height = 270;
            var pixels = new byte[width * height * 4];
            for (int y = 0; y < height; y++)
                for (int x = 0; x < width; x++)
                {
                    bool inside = x > 100 && x < 380 && y > 60 && y < 210;
                    byte grey = y < 40 ? top : inside ? middle : Math.Min(top, middle);
                    for (int i = 0; i < 4; i++) pixels[(y * width + x) * 4 + i] = grey;
                }
            var picture = BitmapSource.Create(width, height, 96, 96, PixelFormats.Bgr32, null, pixels, width * 4);
            Assert.True(light == WallpaperLight.Of(new ImageBrush(picture)), what);
        }

        [Theory]
        [InlineData(SeeThroughStep.Off, true, false, false)]
        [InlineData(SeeThroughStep.Light, true, false, true)]
        [InlineData(SeeThroughStep.Strong, false, false, false)]
        [InlineData(SeeThroughStep.Strong, true, true, false)]
        public void Blur_only_while_see_through_and_blur_behind_is_on_and_never_in_the_PE(
            SeeThroughStep step, bool blurBehind, bool pe, bool blur)
        {
            Assert.Equal(blur, ThemeModes.BlurOn(step, blurBehind, pe));
        }

        // 4323A: the colour of the start screen, before the theme service chooses
        [Theory]
        [InlineData(null, true, null, 12, "Metal Light")]    // never set: the time of day goes before Windows' mode
        [InlineData(null, true, true, 20, "Metal Dark")]
        [InlineData(false, true, true, 20, "Metal Light")]
        [InlineData(false, true, null, 20, "Glass")]         // Windows has no mode
        [InlineData(false, false, true, 20, "Glass")]
        public void The_start_screen_knows_the_theme_the_shell_starts_in(bool? followDay, bool followWindows, bool? windowsLight, int hour, string theme)
        {
            var s = new RodaSettings { Theme = "Glass", ThemeWhenDark = "Metal Dark", ThemeWhenLight = "Metal Light", BarsFollowDay = followDay, FollowWindowsMode = followWindows };
            Assert.Equal(theme, ThemeModes.AsShellStarts(s, windowsLight, new System.DateTime(2026, 12, 25, hour, 0, 0)));
        }

        [Fact]
        public void New_settings_are_not_written_until_they_are_changed()
        {
            var s = new RodaSettings();
            string json = JsonSerializer.Serialize(s, new JsonSerializerOptions
            {
                DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
            });
            Assert.DoesNotContain("ThemeWhenDark", json);
            Assert.DoesNotContain("ThemeWhenLight", json);
            Assert.DoesNotContain("SeeThroughSteps", json);
            Assert.Contains("\"FollowWindowsMode\":false", json);
        }
    }
}
