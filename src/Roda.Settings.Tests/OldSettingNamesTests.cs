using System.IO;
using Roda.Common;
using Xunit;
using RodaSettings = Roda.Common.Settings;

namespace Roda.Settings.Tests
{
    // 1869A (6 Dec 2026): settings.json names without a product name. A file from before the rename, or one written by
    // Ianitor's builder, still carries the old names; Roda reads them into the new settings and writes only the new ones.
    public class OldSettingNamesTests
    {
        private const string OldFile = "{\"Theme\":\"Default\",\"DesktopBackgroundType\":\"cairoImageWallpaper\"," +
            "\"CairoBackgroundImagePath\":\"X:\\\\Windows\\\\Web\\\\Ianitor\\\\desktop.png\",\"CairoBackgroundImageStyle\":3," +
            "\"EnableCairoMenuHotKey\":false,\"CairoMenuHotKey\":[\"Win\",\"Alt\",\"R\"]}";

        [Fact]
        public void An_old_file_loads_into_the_new_names_and_saves_without_the_old_ones()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, OldFile);

            var sf = new SettingsFile<RodaSettings>(file, new RodaSettings());
            RodaSettings s = sf.Settings;

            Assert.Equal("imageWallpaper", s.DesktopBackgroundType);
            Assert.Equal(Path.Combine("X:" + Path.DirectorySeparatorChar + "Windows", "Web", "Ianitor", "desktop.png"), s.BackgroundImagePath);
            Assert.Equal(3, s.BackgroundImageStyle);
            Assert.False(s.EnableMenuHotKey);
            Assert.Equal(new[] { "Win", "Alt", "R" }, s.MenuHotKey);

            sf.Settings = s;   // saves
            string saved = File.ReadAllText(file);
            Assert.DoesNotContain("Cairo", saved, System.StringComparison.OrdinalIgnoreCase);
            Assert.Contains("\"BackgroundImagePath\"", saved);
            Assert.Contains("\"MenuHotKey\"", saved);
            Assert.Contains("\"imageWallpaper\"", saved);
        }

        [Fact]
        public void The_new_names_load_as_they_are()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, "{\"BackgroundImageStyle\":2,\"EnableMenuHotKey\":false,\"DesktopBackgroundType\":\"imageWallpaper\"}");

            RodaSettings s = new SettingsFile<RodaSettings>(file, new RodaSettings()).Settings;

            Assert.Equal(2, s.BackgroundImageStyle);
            Assert.False(s.EnableMenuHotKey);
            Assert.Equal("imageWallpaper", s.DesktopBackgroundType);
        }

        [Fact]
        public void A_removed_setting_in_an_old_file_does_not_stop_the_rest_loading_and_is_dropped_on_save()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, "{\"FoldersOpenDesktopOverlay\":false,\"BackgroundImageStyle\":2}");

            var sf = new SettingsFile<RodaSettings>(file, new RodaSettings());

            Assert.Equal(2, sf.Settings.BackgroundImageStyle);
            sf.Settings = sf.Settings;
            Assert.DoesNotContain("FoldersOpenDesktopOverlay", File.ReadAllText(file));
        }
    }
}
