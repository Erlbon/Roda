// Roda addition (11 Dec 2026, 2720 2721). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Windows.Media;

namespace Roda.Common
{
    /// <summary>Roda's typeface for text drawn in code: Jost (SIL Open Font License), built into Roda.Common, the same as
    /// the themes' GlobalFontFamily. Segoe UI and Tahoma stay behind it only for characters Jost lacks.</summary>
    public static class RodaFonts
    {
        public const string Family = "pack://application:,,,/Roda.Common;component/Fonts/#Jost, Segoe UI, Tahoma";

        public static readonly FontFamily Text = new FontFamily(Family);

        // Roda addition (11 Dec 2026, 2725). Erlend: "2725: Atkinson Hyperlegible Next" ("I think that is a sensible
        // approach"). Jost's round letters blur at small sizes (its I and l are the same plain stroke), so text at
        // SmallMax and below uses Atkinson Hyperlegible Next, built so I, l and 1 and 0 and O can't be mixed up. The same
        // as the themes' SmallFontFamily.
        public const double SmallMax = 11;

        public const string SmallFamily = "pack://application:,,,/Roda.Common;component/Fonts/#Atkinson Hyperlegible Next, Segoe UI, Tahoma";

        public static readonly FontFamily Small = new FontFamily(SmallFamily);

        // Roda addition (20 Dec 2026, 3904A). Erlend: "3904A": Atkinson Hyperlegible Mono for terminals and code, built into
        // Roda.Common. Cascadia Mono and Consolas stay behind it only for characters it lacks.
        public const string MonoFamily = "pack://application:,,,/Roda.Common;component/Fonts/#Atkinson Hyperlegible Mono, Cascadia Mono, Consolas";

        public static readonly FontFamily Mono = new FontFamily(MonoFamily);

        // Roda addition (24 Dec 2026, 4270A): Noto Emoji in its thinnest weight, the emoji panel's line pictures. The file, not a
        // FontFamily: WPF's text engine cannot draw this font's emoji above U+FFFF, so Emoji.EmojiGlyphs draws them by glyph.
        public const string EmojiFile = "pack://application:,,,/Roda.Common;component/Fonts/NotoEmoji-Light.ttf";
    }
}
