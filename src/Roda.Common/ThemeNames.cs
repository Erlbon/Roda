using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>
    /// Roda addition (6 Dec 2026, 1873C 1883B 1884A): the theme names. The list shows Dark, Light, Glass, Metal Light and
    /// Metal Dark (the file Themes\&lt;name&gt;.xaml). settings.json still holds the old names: a saved Default, Cairo,
    /// Ianitor or one of the five deleted themes (Fade, Flat, Flat Accent, White, MiniMeow) is Dark, a saved
    /// "Ianitor Light" is Light. Until Ianitor pins a RodaPE built after this change, Dark is written as "Default"
    /// ("Ianitor" in the PE build, the name Ianitor's own sticks carry) and Light as "Ianitor Light": Ianitor's scripts
    /// take any Theme other than "Ianitor Light" for dark. Glass and the Metal pair are written as they are.
    /// No WPF here. RodaFind (Spoke-Aliquid, since 11 Dec 2026) keeps its own copy of everything from "Dark" down, in
    /// Spokes/Spoke-Aliquid/src/Aliquid.Find/ThemeNames.cs; ThemeNamesCopyTests fails until a change here is copied there.
    /// </summary>
    public static class ThemeNames
    {
        public const string Dark = "Dark";
        public const string Light = "Light";
        public const string Glass = "Glass";
        public const string MetalLight = "Metal Light";
        public const string MetalDark = "Metal Dark";
        public const string WoodLight = "Wood Light";
        public const string WoodDark = "Wood Dark";

        /// <summary>Roda's own themes, in the list's order.</summary>
        public static readonly string[] Own = { Dark, Light, Glass, MetalLight, MetalDark, WoodLight, WoodDark };

        /// <summary>The light themes: Windows' own parts go light under them, and they belong in the "when light" list.</summary>
        public static readonly string[] LightOnes = { Light, MetalLight, WoodLight };

        // Until Ianitor pins a RodaPE built after this change (memory: old-setting-names-until-ianitor-pin), Dark and
        // Light are written under their old names. Set to false in the release that follows that pin.
        public const bool WriteOldNames = true;

        private const string OldDefault = "Default";
        private const string OldIanitor = "Ianitor";
        private const string OldIanitorLight = "Ianitor Light";

        private static readonly HashSet<string> OldDarkNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            OldDefault, "Cairo", OldIanitor, "Fade", "Flat", "Flat Accent", "White", "MiniMeow"
        };

        /// <summary>The theme a saved name stands for (the name in the list and the file's name).</summary>
        public static string ToDisplay(string saved)
        {
            string name = (saved ?? "").Trim();
            if (name.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 5);
            if (name.Length == 0 || OldDarkNames.Contains(name)) return Dark;
            if (string.Equals(name, OldIanitorLight, StringComparison.OrdinalIgnoreCase)) return Light;
            string own = Own.FirstOrDefault(o => string.Equals(o, name, StringComparison.OrdinalIgnoreCase));
            return own ?? name;
        }

        /// <summary>The name to write to settings.json for a theme picked in the list.</summary>
        public static string ToSaved(string display, bool peBuild)
        {
            string name = ToDisplay(display);
            if (WriteOldNames)
            {
                if (name == Dark) return peBuild ? OldIanitor : OldDefault;
                if (name == Light) return OldIanitorLight;
            }
            return name;
        }

        /// <summary>True for a theme in the light group (Light, Metal Light, Wood Light).</summary>
        public static bool IsLight(string nameOrSaved)
        {
            string name = ToDisplay(nameOrSaved);
            return LightOnes.Contains(name);
        }

        /// <summary>
        /// 1889A: the name on the menu bar's left-most button with the doorway, or null for Roda's own button (the wheel
        /// and "Roda"). A name in the MenuBrandText setting wins; empty means Roda's button. The bridge, PE build only:
        /// while Ianitor has not written the setting (null) and the saved theme is "Ianitor" or "Ianitor Light", the PE
        /// keeps "IanitorPE" as before. The bridge goes once Ianitor writes the setting.
        /// </summary>
        public static string BrandFor(string menuBrandText, string savedTheme, bool peBuild)
        {
            if (menuBrandText != null) return menuBrandText.Trim().Length == 0 ? null : menuBrandText.Trim();
            if (!peBuild) return null;
            string saved = (savedTheme ?? "").Trim();
            if (string.Equals(saved, OldIanitor, StringComparison.OrdinalIgnoreCase) ||
                string.Equals(saved, OldIanitorLight, StringComparison.OrdinalIgnoreCase))
            {
                return "IanitorPE";
            }
            return null;
        }

        /// <summary>
        /// The list's names from the theme files found (file names without .xaml): Roda's own first in their order,
        /// then any other theme file in name order. Old names (a stale Ianitor.xaml, Default.xaml) fold into their new
        /// theme, so each theme shows once.
        /// </summary>
        public static List<string> ListFromFiles(IEnumerable<string> fileNames)
        {
            var found = new HashSet<string>(fileNames.Select(ToDisplay), StringComparer.OrdinalIgnoreCase);
            var list = Own.Where(found.Contains).ToList();
            if (!list.Contains(Dark)) list.Insert(0, Dark);   // Dark is the base layer: it is there even without a file
            list.AddRange(found.Where(n => !Own.Contains(n, StringComparer.OrdinalIgnoreCase))
                .OrderBy(n => n, StringComparer.OrdinalIgnoreCase));
            return list;
        }
    }
}
