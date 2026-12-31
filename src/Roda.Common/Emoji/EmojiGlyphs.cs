// Roda addition (24 Dec 2026, 4270A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace Roda.Common.Emoji
{
    /// <summary>The pictures of the emoji panel (4270A): Noto Emoji in its thinnest weight, drawn in one colour by glyph.
    /// WPF's text engine shows every emoji above U+FFFF from this font as two empty boxes (tested 24 Dec 2026, .NET 10) and
    /// does not apply the font's ligatures, which make flags, keycaps and joined emoji. So a glyph is taken from the font's
    /// own character map, and for a sequence from the font's ligature table (GSUB type 4, read here), and drawn as a glyph
    /// run. An emoji the font cannot give a single picture for is not drawn, and the panel leaves it out.</summary>
    public sealed class EmojiGlyphs
    {
        private readonly GlyphTypeface _face;
        private readonly Dictionary<string, ushort> _ligatures;
        private readonly ushort _selector;   // U+FE0F, the emoji selector

        internal EmojiGlyphs(GlyphTypeface face, byte[] fontFile)
        {
            _face = face;
            _ligatures = ReadLigatures(fontFile);
            _selector = face.CharacterToGlyphMap[0xFE0F];
        }

        /// <summary>The font built into Roda.Common: Noto Emoji in its thinnest weight, the emoji panel's line pictures (4270A). By
        /// glyph, not as a FontFamily: WPF's text engine cannot draw this font's emoji above U+FFFF.</summary>
        public static EmojiGlyphs Load()
        {
            var uri = new Uri("pack://application:,,,/Roda.Common;component/Fonts/NotoEmoji-Light.ttf");
            using var file = new MemoryStream();
            using (Stream s = Application.GetResourceStream(uri).Stream) s.CopyTo(file);
            return new EmojiGlyphs(new GlyphTypeface(uri), file.ToArray());
        }

        /// <summary>The one glyph that is this emoji, or false when the font has none: a character it lacks, or a sequence it
        /// has no ligature for.</summary>
        public bool TryGlyph(string emoji, out ushort glyph)
        {
            glyph = 0;
            var glyphs = new List<ushort>();
            for (int i = 0; i < emoji.Length; i += char.IsSurrogatePair(emoji, i) ? 2 : 1)
            {
                if (!_face.CharacterToGlyphMap.TryGetValue(char.ConvertToUtf32(emoji, i), out ushort g)) return false;
                glyphs.Add(g);
            }
            if (glyphs.Count == 1) { glyph = glyphs[0]; return true; }
            // the font makes its ligatures with the emoji selector left out, or in
            if (_ligatures.TryGetValue(Key(glyphs), out glyph)) return true;
            if (_ligatures.TryGetValue(Key(glyphs.Where(g => g != _selector)), out glyph)) return true;
            // one character and the selector: the font has the one picture
            if (glyphs.Count == 2 && glyphs[1] == _selector) { glyph = glyphs[0]; return true; }
            return false;
        }

        public bool CanDraw(string emoji) => TryGlyph(emoji, out _);

        /// <summary>The picture as a shape, for an emoji that stands alone on a button; null when the font has none.</summary>
        public Geometry Outline(string emoji) => TryGlyph(emoji, out ushort glyph) ? _face.GetGlyphOutline(glyph, 32, 32) : null;

        /// <summary>Draws the glyph with its middle at <paramref name="middle"/>; <paramref name="size"/> is the font size, so
        /// the picture is about 1.27 times as wide and 1.17 times as high.</summary>
        public void Draw(DrawingContext dc, ushort glyph, Point middle, double size, Brush brush, double pixelsPerDip)
        {
            double advance = _face.AdvanceWidths[glyph] * size;
            var origin = new Point(middle.X - advance / 2, middle.Y + (_face.Baseline - _face.Height / 2) * size);
            dc.DrawGlyphRun(brush, new GlyphRun(_face, 0, false, size, (float)pixelsPerDip, new[] { glyph }, origin, new[] { advance },
                null, null, null, null, null, null));
        }

        private static string Key(IEnumerable<ushort> glyphs) => string.Join(",", glyphs);

        // The font's ligatures (GSUB lookups of type 4): the glyphs of a sequence, joined by commas, and the one glyph they make.
        private static Dictionary<string, ushort> ReadLigatures(byte[] f)
        {
            var ligatures = new Dictionary<string, ushort>();
            int gsub = -1;
            for (int i = 0, tables = U16(f, 4); i < tables; i++)
                if (f[12 + 16 * i] == 'G' && f[13 + 16 * i] == 'S' && f[14 + 16 * i] == 'U' && f[15 + 16 * i] == 'B') gsub = U32(f, 20 + 16 * i);
            if (gsub < 0) return ligatures;

            int lookupList = gsub + U16(f, gsub + 8);
            for (int i = 0, lookups = U16(f, lookupList); i < lookups; i++)
            {
                int lookup = lookupList + U16(f, lookupList + 2 + 2 * i);
                if (U16(f, lookup) != 4) continue;
                for (int s = 0, subtables = U16(f, lookup + 4); s < subtables; s++)
                {
                    int subtable = lookup + U16(f, lookup + 6 + 2 * s);
                    ushort[] first = Coverage(f, subtable + U16(f, subtable + 2));
                    for (int k = 0, sets = U16(f, subtable + 4); k < sets; k++)
                    {
                        int set = subtable + U16(f, subtable + 6 + 2 * k);
                        for (int j = 0, count = U16(f, set); j < count; j++)
                        {
                            int ligature = set + U16(f, set + 2 + 2 * j);
                            var sequence = new ushort[U16(f, ligature + 2)];
                            sequence[0] = first[k];
                            for (int c = 1; c < sequence.Length; c++) sequence[c] = (ushort)U16(f, ligature + 2 + 2 * c);
                            ligatures.TryAdd(Key(sequence), (ushort)U16(f, ligature));
                        }
                    }
                }
            }
            return ligatures;
        }

        // the glyphs a coverage table lists, in the order of their coverage index
        private static ushort[] Coverage(byte[] f, int at)
        {
            if (U16(f, at) == 1) return Enumerable.Range(0, U16(f, at + 2)).Select(i => (ushort)U16(f, at + 4 + 2 * i)).ToArray();
            var glyphs = new List<ushort>();
            for (int i = 0, ranges = U16(f, at + 2); i < ranges; i++)
                for (int g = U16(f, at + 4 + 6 * i); g <= U16(f, at + 6 + 6 * i); g++) glyphs.Add((ushort)g);
            return glyphs.ToArray();
        }

        private static int U16(byte[] f, int at) => (f[at] << 8) | f[at + 1];

        private static int U32(byte[] f, int at) => (f[at] << 24) | (f[at + 1] << 16) | (f[at + 2] << 8) | f[at + 3];
    }
}
