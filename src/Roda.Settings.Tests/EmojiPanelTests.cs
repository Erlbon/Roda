// Roda addition (24 Dec 2026, 4270A): what the emoji panel finds, which emoji its font draws as one picture, and its recent list.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Media;
using Roda.Common.Emoji;
using Xunit;

namespace Roda.Settings.Tests
{
    public class EmojiPanelTests
    {
        // the font file itself: EmojiGlyphs.Load reads it as a resource of the running program, which a test run has not got
        private static readonly EmojiGlyphs Glyphs = FontFromSource();

        [Fact]
        public void Kaffe_and_coffee_both_find_the_cup()
        {
            EmojiCatalog catalog = EmojiCatalog.Load(Glyphs.CanDraw);
            Assert.Equal("\u2615", catalog.Search("kaffe").First().Text);
            Assert.Equal("\u2615", catalog.Search("coffee").First().Text);
        }

        [Fact]
        public void A_whole_word_comes_before_the_start_of_one_and_every_typed_word_must_match()
        {
            string en = """
                [{"hexcode":"1F60D","unicode":"\uD83D\uDE0D","label":"heart eyes","group":0,"order":1,"tags":["love"]},
                 {"hexcode":"1F493","unicode":"\uD83D\uDC93","label":"heartbeat","group":0,"order":2,"tags":[]},
                 {"hexcode":"2764-FE0F","unicode":"\u2764\uFE0F","label":"red heart","group":0,"order":3,"tags":["love"]},
                 {"hexcode":"1F3FB","unicode":"\uD83C\uDFFB","label":"light skin tone","group":2,"order":4,"tags":[]}]
                """;
            string nb = """
                [{"hexcode":"1F60D","unicode":"\uD83D\uDE0D","label":"hjerteøyne","group":0,"order":1,"tags":["kjærlighet"]},
                 {"hexcode":"1F493","unicode":"\uD83D\uDC93","label":"hjerteslag","group":0,"order":2,"tags":[]},
                 {"hexcode":"2764-FE0F","unicode":"\u2764\uFE0F","label":"rødt hjerte","group":0,"order":3,"tags":["kjærlighet"]},
                 {"hexcode":"1F3FB","unicode":"\uD83C\uDFFB","label":"lys hudtone","group":2,"order":4,"tags":[]}]
                """;
            EmojiCatalog catalog = EmojiCatalog.Parse(Stream(nb), Stream(en), _ => true);

            Assert.Equal(3, catalog.All.Count);   // the skin tone is no emoji of its own
            Assert.Equal(new[] { "\uD83D\uDE0D", "\u2764\uFE0F", "\uD83D\uDC93" }, catalog.Search("heart").Select(e => e.Text));
            Assert.Equal(new[] { "\u2764\uFE0F" }, catalog.Search("rødt love").Select(e => e.Text));
            Assert.Equal(new[] { "\uD83D\uDE0D", "\u2764\uFE0F" }, catalog.Search("kjærlighet").Select(e => e.Text));
            Assert.Empty(catalog.Search("  "));
        }

        [Fact]
        public void Flags_keycaps_and_joined_emoji_are_one_picture_and_what_has_none_is_left_out()
        {
            Assert.True(Glyphs.TryGlyph("\U0001F1F3\U0001F1F4", out ushort norway));                  // flag of Norway
            Assert.True(Glyphs.TryGlyph("\U0001F1F3", out ushort letterN));
            Assert.NotEqual(letterN, norway);
            Assert.True(Glyphs.CanDraw("1\uFE0F\u20E3"));                                              // keycap 1
            Assert.True(Glyphs.CanDraw("\U0001F468\u200D\U0001F469\u200D\U0001F467\u200D\U0001F466")); // family
            Assert.True(Glyphs.CanDraw("\u2764\uFE0F"));                                               // a character and the emoji selector

            Assert.False(Glyphs.CanDraw("\U0001F1F3\U0001F1F3"));                                      // two letters that are no flag
            EmojiCatalog catalog = EmojiCatalog.Load(Glyphs.CanDraw);
            Assert.DoesNotContain(catalog.All, e => e.Text == "\U0001F1F3\U0001F1F3");
            Assert.Contains(catalog.InGroup(9), e => e.Text == "\U0001F1F3\U0001F1F4");
        }

        [Fact]
        public void The_emoji_picked_last_come_first_once_and_the_list_stops_at_its_limit()
        {
            string folder = Path.Combine(Path.GetTempPath(), "roda-emoji-" + Guid.NewGuid().ToString("N"));
            string file = Path.Combine(folder, "emoji-recent.txt");
            try
            {
                Assert.Empty(EmojiRecent.Read(file));
                EmojiRecent.Add(file, "a");
                EmojiRecent.Add(file, "b");
                EmojiRecent.Add(file, "a");
                Assert.Equal(new[] { "a", "b" }, EmojiRecent.Read(file));

                for (int i = 0; i < EmojiRecent.Max + 5; i++) EmojiRecent.Add(file, "e" + i);
                Assert.Equal(EmojiRecent.Max, EmojiRecent.Read(file).Count);
                Assert.Equal("e" + (EmojiRecent.Max + 4), EmojiRecent.Read(file)[0]);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }

        private static MemoryStream Stream(string json) => new(Encoding.UTF8.GetBytes(json));

        private static EmojiGlyphs FontFromSource()
        {
            var dir = new DirectoryInfo(AppContext.BaseDirectory);
            while (dir != null && !File.Exists(Path.Combine(dir.FullName, "Roda.sln"))) dir = dir.Parent;
            string file = Path.Combine(dir?.FullName ?? throw new InvalidOperationException("Roda.sln not found"), "Roda.Common", "Fonts", "NotoEmoji-Light.ttf");
            return new EmojiGlyphs(new GlyphTypeface(new Uri(file)), File.ReadAllBytes(file));
        }
    }
}
