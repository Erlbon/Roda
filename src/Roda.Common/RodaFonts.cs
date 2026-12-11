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
    }
}
