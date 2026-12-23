using System.IO;
using Roda.Common;
using Xunit;
using RodaSettings = Roda.Common.Settings;

namespace Roda.Settings.Tests
{
    // 1873C 1883B 1884A 1889A (6 Dec 2026): the theme list's new names, the old names in settings.json, and the
    // menu bar's brand. Until Ianitor pins a RodaPE built after this change, Roda reads every old name and writes only
    // old names for Dark and Light, as with the setting names (OldSettingNamesTests).
    public class ThemeNamesTests
    {
        [Theory]
        [InlineData("Default", "Dark")]
        [InlineData("Cairo", "Dark")]
        [InlineData("Ianitor", "Dark")]
        [InlineData("Fade", "Dark")]
        [InlineData("Flat", "Dark")]
        [InlineData("Flat Accent", "Dark")]
        [InlineData("White", "Dark")]
        [InlineData("MiniMeow", "Dark")]
        [InlineData("", "Dark")]
        [InlineData(null, "Dark")]
        [InlineData("Ianitor Light", "Light")]
        [InlineData("ianitor light", "Light")]
        [InlineData("Ianitor Light.xaml", "Light")]
        [InlineData("Dark", "Dark")]
        [InlineData("Light", "Light")]
        [InlineData("Glass", "Glass")]
        [InlineData("metal dark", "Metal Dark")]
        [InlineData("Metal Light", "Metal Light")]
        [InlineData("My Own", "My Own")]
        public void An_old_or_new_saved_name_is_read_as_its_theme(string saved, string theme)
        {
            Assert.Equal(theme, ThemeNames.ToDisplay(saved));
        }

        [Theory]
        [InlineData("Dark", false, "Default")]
        [InlineData("Dark", true, "Ianitor")]
        [InlineData("Light", false, "Ianitor Light")]
        [InlineData("Light", true, "Ianitor Light")]
        [InlineData("Glass", false, "Glass")]
        [InlineData("Metal Light", true, "Metal Light")]
        [InlineData("Metal Dark", false, "Metal Dark")]
        [InlineData("My Own", false, "My Own")]
        public void Dark_and_Light_are_written_under_their_old_names_until_Ianitor_pins(string theme, bool pe, string saved)
        {
            Assert.True(ThemeNames.WriteOldNames);
            Assert.Equal(saved, ThemeNames.ToSaved(theme, pe));
            Assert.Equal(theme, ThemeNames.ToDisplay(saved));   // and read back as the same theme
        }

        [Fact]
        public void Ianitors_scripts_still_see_light_only_for_Light()
        {
            // Ianitor's scripts take "Theme" == "Ianitor Light" for light and anything else for dark
            foreach (string theme in ThemeNames.Own)
            {
                bool ianitorSeesLight = ThemeNames.ToSaved(theme, true) == "Ianitor Light";
                Assert.Equal(theme == ThemeNames.Light, ianitorSeesLight);
            }
        }

        [Fact]
        public void The_list_has_Roda_s_themes_in_order_each_once_and_no_Default()
        {
            var files = new[] { "Metal Dark", "Light", "Glass", "Dark", "Metal Light", "Wood Dark", "Wood Light", "Ianitor", "Ianitor Light",
                                "Flat", "Default", "Zebra", "Apple" };
            Assert.Equal(new[] { "Dark", "Light", "Glass", "Metal Light", "Metal Dark", "Wood Light", "Wood Dark", "Apple", "Zebra" },
                ThemeNames.ListFromFiles(files));
        }

        [Fact]
        public void Dark_is_listed_even_without_its_file()
        {
            Assert.Equal(new[] { "Dark", "Light" }, ThemeNames.ListFromFiles(new[] { "Light" }));
        }

        [Fact]
        public void The_light_themes_are_Light_Metal_Light_and_Wood_Light()
        {
            Assert.True(ThemeNames.IsLight("Ianitor Light"));
            Assert.True(ThemeNames.IsLight("Metal Light"));
            Assert.True(ThemeNames.IsLight("Wood Light"));
            Assert.False(ThemeNames.IsLight("Default"));
            Assert.False(ThemeNames.IsLight("Glass"));
            Assert.False(ThemeNames.IsLight("Metal Dark"));
            Assert.False(ThemeNames.IsLight("Wood Dark"));
        }

        [Theory]
        // the setting wins wherever it is written
        [InlineData("IanitorPE", "Default", false, "IanitorPE")]
        [InlineData("IanitorPE", "Glass", true, "IanitorPE")]
        [InlineData("", "Ianitor", true, null)]        // written empty: Roda's own button
        [InlineData("  ", "Ianitor Light", true, null)]
        // the bridge: PE build, setting never written, an Ianitor theme saved
        [InlineData(null, "Ianitor", true, "IanitorPE")]
        [InlineData(null, "Ianitor Light", true, "IanitorPE")]
        [InlineData(null, "Default", true, null)]
        [InlineData(null, "Glass", true, null)]
        // the desktop build has no bridge
        [InlineData(null, "Ianitor", false, null)]
        [InlineData(null, "Ianitor Light", false, null)]
        public void The_menu_bar_brand_comes_from_MenuBrandText_with_the_PE_bridge(string setting, string theme, bool pe,
            string brand)
        {
            Assert.Equal(brand, ThemeNames.BrandFor(setting, theme, pe));
        }

        [Fact]
        public void An_unwritten_MenuBrandText_stays_out_of_settings_json()
        {
            using var t = new TempDir();
            string file = Path.Combine(t.Path, "settings.json");
            File.WriteAllText(file, "{\"Theme\":\"Ianitor Light\"}");

            var sf = new SettingsFile<RodaSettings>(file, new RodaSettings());
            Assert.Null(sf.Settings.MenuBrandText);
            Assert.Equal("Ianitor Light", sf.Settings.Theme);   // read as it is: the old name is kept on disk

            sf.Settings = sf.Settings;   // saves
            string saved = File.ReadAllText(file);
            Assert.DoesNotContain("MenuBrandText", saved);
            Assert.Contains("\"Ianitor Light\"", saved);

            File.WriteAllText(file, "{\"MenuBrandText\":\"IanitorPE\"}");
            Assert.Equal("IanitorPE", new SettingsFile<RodaSettings>(file, new RodaSettings()).Settings.MenuBrandText);
        }
    }

    // 11 Dec 2026: RodaFind moved to Spoke-Aliquid and keeps its own copy of the theme-name rules (it used to compile
    // Roda's file in as a link). Everything from "public const string Dark" to the end must stay the same in both.
    public class ThemeNamesCopyTests
    {
        private const string From = "        public const string Dark = \"Dark\";";

        [Fact]
        public void Spoke_Aliquid_has_the_same_theme_name_rules_as_Roda()
        {
            string src = SourceFolder();
            string roda = Rules(Path.Combine(src, "Roda.Common", "ThemeNames.cs"));
            string copy = Rules(Path.Combine(src, "..", "Spokes", "Spoke-Aliquid", "src", "Aliquid.Find", "ThemeNames.cs"));
            Assert.True(roda == copy, "Spokes/Spoke-Aliquid/src/Aliquid.Find/ThemeNames.cs differs from Roda.Common/ThemeNames.cs " +
                "from \"public const string Dark\" down: copy Roda's text there (RodaFind reads Roda's saved theme names)");
        }

        private static string Rules(string file)
        {
            Assert.True(File.Exists(file), file + " is missing (git submodule update --init)");
            string text = File.ReadAllText(file).Replace("\r\n", "\n");
            int at = text.IndexOf(From, System.StringComparison.Ordinal);
            Assert.True(at >= 0, "\"public const string Dark\" not found in " + file);
            return text.Substring(at);
        }

        private static string SourceFolder()
        {
            for (var d = new DirectoryInfo(System.AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "Roda.sln"))) return d.FullName;
            throw new System.InvalidOperationException("Roda.sln not found above " + System.AppContext.BaseDirectory);
        }
    }
}
