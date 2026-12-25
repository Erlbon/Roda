// Roda addition (11 Dec 2026, 2720 2721). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows.Media;

namespace Roda.Common
{
    /// <summary>Roda's typeface for text drawn in code: Jost (SIL Open Font License), built into Roda.Common, the same as
    /// the themes' GlobalFontFamily. Segoe UI and Tahoma stay behind it only for characters Jost lacks.</summary>
    public static class RodaFonts
    {
        // given apart from the names: as part of a name made in code WPF does not find it, and uses Segoe UI without a word
        private static readonly Uri Folder = new Uri("pack://application:,,,/Roda.Common;component/Fonts/");

        public static readonly FontFamily Text = new FontFamily(Folder, "./#Jost, Segoe UI, Tahoma");

        // Roda addition (11 Dec 2026, 2725). The owner: "2725: Atkinson Hyperlegible Next" ("I think that is a sensible
        // approach"). Jost's round letters blur at small sizes (its I and l are the same plain stroke), so text at
        // SmallMax and below uses Atkinson Hyperlegible Next, built so I, l and 1 and 0 and O can't be mixed up. The same
        // as the themes' SmallFontFamily.
        public const double SmallMax = 11;

        public static readonly FontFamily Small = new FontFamily(Folder, "./#Atkinson Hyperlegible Next, Segoe UI, Tahoma");

        // Roda addition (20 Dec 2026, 3904A). The owner: "3904A": Atkinson Hyperlegible Mono for terminals and code, built into
        // Roda.Common. Cascadia Mono and Consolas stay behind it only for characters it lacks.
        public static readonly FontFamily Mono = new FontFamily(Folder, "./#Atkinson Hyperlegible Mono, Cascadia Mono, Consolas");

        // Roda addition (24 Dec 2026, 4270A): Noto Emoji in its thinnest weight, the emoji panel's line pictures. The file, not a
        // FontFamily: WPF's text engine cannot draw this font's emoji above U+FFFF, so Emoji.EmojiGlyphs draws them by glyph.
        public const string EmojiFile = "pack://application:,,,/Roda.Common;component/Fonts/NotoEmoji-Light.ttf";
    }
}
