using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    /// <summary>The see-through steps (1879B): Off, Light, Medium, Strong.</summary>
    public enum SeeThroughStep
    {
        Off = 0,
        Light = 1,
        Medium = 2,
        Strong = 3
    }

    /// <summary>
    /// Roda addition (6 Dec 2026, 1875B 1876A 1879B 1891B 1892C): the rules behind following Windows' light/dark mode
    /// and the see-through setting, without WPF or the registry, so the tests can reach them.
    /// </summary>
    public static class ThemeModes
    {
        /// <summary>
        /// The theme to save when Windows is light or dark: the matching list's theme (ThemeWhenLight, ThemeWhenDark).
        /// A list never set (null) holds Light or Dark. Returned as the name to write (ThemeNames.ToSaved).
        /// </summary>
        public static string ThemeFor(bool windowsLight, string themeWhenDark, string themeWhenLight, bool peBuild)
        {
            string display = windowsLight ? WhenLight(themeWhenLight) : WhenDark(themeWhenDark);
            return ThemeNames.ToSaved(display, peBuild);
        }

        /// <summary>The "when Windows is dark" list's theme, by its list name (null = Dark).</summary>
        public static string WhenDark(string saved) =>
            string.IsNullOrWhiteSpace(saved) ? ThemeNames.Dark : ThemeNames.ToDisplay(saved);

        /// <summary>The "when Windows is light" list's theme, by its list name (null = Light).</summary>
        public static string WhenLight(string saved) =>
            string.IsNullOrWhiteSpace(saved) ? ThemeNames.Light : ThemeNames.ToDisplay(saved);

        /// <summary>The theme (its list name) Roda as the shell starts in, before the theme service is there to choose it
        /// (4323A): by the time of day (2033A), by Windows' mode, or the saved one.</summary>
        public static string AsShellStarts(Settings settings, bool? windowsLight, DateTime now)
        {
            bool? light = DayCycle.IsOn(settings.BarsFollowDay, asShell: true) ? DayCycle.IsLight(DayCycle.ShareAt(now))
                : settings.FollowWindowsMode ? windowsLight : null;
            if (light == null) return ThemeNames.ToDisplay(settings.Theme);
            return light.Value ? WhenLight(settings.ThemeWhenLight) : WhenDark(settings.ThemeWhenDark);
        }

        /// <summary>
        /// The names for the two lists from the theme list: the light themes (ThemeNames.IsLight) go in the "when
        /// light" list, every other theme in the "when dark" list.
        /// </summary>
        public static List<string> DarkList(IEnumerable<string> themes) => themes.Where(t => !ThemeNames.IsLight(t)).ToList();

        public static List<string> LightList(IEnumerable<string> themes) => themes.Where(ThemeNames.IsLight).ToList();

        /// <summary>
        /// True when the saved theme should change: Roda follows Windows (or the light/dark switch was used, 1892C)
        /// and the matching list's theme is not the one in use. Comparing list names keeps an old saved name
        /// ("Default") as it is when it already stands for the right theme.
        /// </summary>
        public static bool NeedsChange(string savedTheme, string wanted) =>
            !string.Equals(ThemeNames.ToDisplay(savedTheme), ThemeNames.ToDisplay(wanted), StringComparison.OrdinalIgnoreCase);

        // --- See-through (1879B 1891B) ---------------------------------------------------------------------------

        /// <summary>
        /// The see-through step of a theme. The setting SeeThroughSteps holds one "name=Step" pair per theme the step
        /// was changed for, separated by ";" (names as saved, so old names until Ianitor pins). A theme not in it starts
        /// at its own step: Glass at Strong, every other theme at Off (1891B).
        /// </summary>
        public static SeeThroughStep StepFor(string seeThroughSteps, string theme)
        {
            string display = ThemeNames.ToDisplay(theme);
            foreach (var pair in Pairs(seeThroughSteps))
            {
                if (string.Equals(pair.Key, display, StringComparison.OrdinalIgnoreCase)) return pair.Value;
            }
            return StartStep(display);
        }

        /// <summary>The step's name in the language shown. Its own texts ("See-through step Light"), because the plain word "Light"
        /// is the light theme's in the texts file, and "lys" is not "a little see-through". A language with none shows the English name.</summary>
        public static string StepName(SeeThroughStep step) =>
            Localization.AutoTranslate.Exact("See-through step " + step) ?? step.ToString();

        /// <summary>The step a theme starts at (1885A 1891B): Glass at Strong, the others at Off.</summary>
        public static SeeThroughStep StartStep(string theme) =>
            string.Equals(ThemeNames.ToDisplay(theme), ThemeNames.Glass, StringComparison.OrdinalIgnoreCase)
                ? SeeThroughStep.Strong
                : SeeThroughStep.Off;

        /// <summary>The setting's new text with the theme's step changed; the other themes' pairs stay as they are.</summary>
        public static string WithStep(string seeThroughSteps, string theme, SeeThroughStep step, bool peBuild)
        {
            string display = ThemeNames.ToDisplay(theme);
            var pairs = Pairs(seeThroughSteps)
                .Where(p => !string.Equals(p.Key, display, StringComparison.OrdinalIgnoreCase))
                .ToList();
            pairs.Add(new KeyValuePair<string, SeeThroughStep>(display, step));
            return string.Join(";", pairs.Select(p => ThemeNames.ToSaved(p.Key, peBuild) + "=" + p.Value));
        }

        /// <summary>How much of the surface's colour is kept at a step (1 = solid).</summary>
        public static double Opacity(SeeThroughStep step)
        {
            switch (step)
            {
                case SeeThroughStep.Light: return 0.85;
                case SeeThroughStep.Medium: return 0.7;
                case SeeThroughStep.Strong: return 0.5;
                default: return 1.0;
            }
        }

        /// <summary>4338A: a surface that may lie over something light keeps at least this much of its colour, so Glass's text can be
        /// read over a white page (7.9 to 1, the grey 4.7).</summary>
        public const double Firm = 0.77;

        /// <summary>The menus and the open panels, which lie over any window, are always <paramref name="firm"/>; the bars while a dark
        /// theme has a light wallpaper behind them.</summary>
        public static double Opacity(SeeThroughStep step, bool firm) => firm ? Math.Max(Opacity(step), Firm) : Opacity(step);

        /// <summary>
        /// 1880A: blur is drawn behind the four surfaces only while they are see-through and "Blur behind"
        /// (EnableMenuBarBlur) is on. Never in the PE build (1890B's rule: WPF draws on the CPU there).
        /// </summary>
        public static bool BlurOn(SeeThroughStep step, bool blurBehind, bool peBuild) =>
            !peBuild && blurBehind && step != SeeThroughStep.Off;

        private static IEnumerable<KeyValuePair<string, SeeThroughStep>> Pairs(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) yield break;
            foreach (string part in text.Split(';'))
            {
                int eq = part.LastIndexOf('=');
                if (eq <= 0) continue;
                string name = part.Substring(0, eq).Trim();
                if (name.Length == 0) continue;
                if (!Enum.TryParse(part.Substring(eq + 1).Trim(), true, out SeeThroughStep step) ||
                    !Enum.IsDefined(typeof(SeeThroughStep), step))
                {
                    continue;
                }
                yield return new KeyValuePair<string, SeeThroughStep>(ThemeNames.ToDisplay(name), step);
            }
        }
    }
}
