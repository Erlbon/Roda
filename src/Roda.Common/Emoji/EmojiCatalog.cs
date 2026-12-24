// Roda addition (24 Dec 2026, 4270A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using Roda.Common.Localization;

namespace Roda.Common.Emoji
{
    /// <summary>One emoji of the panel: the text a program gets, its names and its search words in Norwegian and in English.</summary>
    public sealed record EmojiEntry(string Text, string NameNb, string NameEn, int Group, int Order, string[] LabelWords, string[] TagWords);

    /// <summary>The emoji of the panel (4270A) with the words to find them by, from Emojibase's compact data (MIT, in
    /// THIRD-PARTY-NOTICES.md): each emoji named in Norwegian and in English. A search looks in both languages at once, so
    /// "kaffe" and "coffee" both give the cup, whatever language Roda shows.</summary>
    public sealed class EmojiCatalog
    {
        public const int RecentGroup = -1;

        private static readonly (int Group, string Icon, string Name)[] TabList =
        {
            (RecentGroup, "🕒", "Recent"),
            (0, "😀", "Smileys and emotion"),
            (1, "👋", "People and body"),
            (3, "🐱", "Animals and nature"),
            (4, "🍔", "Food and drink"),
            (5, "🚗", "Travel and places"),
            (6, "⚽", "Activities"),
            (7, "💡", "Objects"),
            (8, "❤", "Symbols"),
            (9, "🏁", "Flags"),
        };

        /// <summary>The panel's tabs, in order: the emoji picked lately, then Emojibase's groups. Each has the emoji drawn on the tab
        /// and its name in both languages (the panel's foot shows both, as it does for an emoji; the Norwegian is in texts.json).
        /// Group 2 of Emojibase is skin tones and hair, which are no emoji of their own.</summary>
        public static readonly IReadOnlyList<(int Group, string Icon, string NameNb, string NameEn)> Tabs =
            TabList.Select(t => (t.Group, t.Icon, TextsFile.Lookup("nb_NO", t.Name) ?? t.Name, t.Name)).ToArray();

        public IReadOnlyList<EmojiEntry> All { get; }

        private readonly Dictionary<string, EmojiEntry> _byText = new();

        private EmojiCatalog(IReadOnlyList<EmojiEntry> all)
        {
            All = all;
            foreach (EmojiEntry e in all) _byText.TryAdd(e.Text, e);
        }

        /// <summary>The catalogue as built into Roda. <paramref name="canDraw"/> keeps out what the panel's font cannot draw.</summary>
        public static EmojiCatalog Load(Func<string, bool> canDraw)
        {
            var asm = typeof(EmojiCatalog).Assembly;
            using Stream nb = asm.GetManifestResourceStream("Roda.Common.Emoji.nb.compact.raw.json");
            using Stream en = asm.GetManifestResourceStream("Roda.Common.Emoji.en.compact.raw.json");
            return Parse(nb, en, canDraw);
        }

        public static EmojiCatalog Parse(Stream nb, Stream en, Func<string, bool> canDraw)
        {
            using JsonDocument nbDoc = JsonDocument.Parse(nb);
            using JsonDocument enDoc = JsonDocument.Parse(en);
            var nbByHex = nbDoc.RootElement.EnumerateArray().ToDictionary(e => e.GetProperty("hexcode").GetString());
            var all = new List<EmojiEntry>();
            foreach (JsonElement e in enDoc.RootElement.EnumerateArray())
            {
                // no group: the regional-indicator letters flags are made of; group 2: skin tones and hair
                if (!e.TryGetProperty("group", out JsonElement group) || group.GetInt32() == 2) continue;
                string text = e.GetProperty("unicode").GetString();
                if (!canDraw(text)) continue;
                nbByHex.TryGetValue(e.GetProperty("hexcode").GetString(), out JsonElement n);
                string nameNb = n.ValueKind == JsonValueKind.Object ? n.GetProperty("label").GetString() : e.GetProperty("label").GetString();
                string nameEn = e.GetProperty("label").GetString();
                var labels = Words(nameNb).Concat(Words(nameEn));
                var tags = Tags(e).Concat(n.ValueKind == JsonValueKind.Object ? Tags(n) : Enumerable.Empty<string>());
                all.Add(new EmojiEntry(text, nameNb, nameEn, group.GetInt32(), e.GetProperty("order").GetInt32(),
                    labels.Distinct().ToArray(), tags.Distinct().ToArray()));
            }
            return new EmojiCatalog(all.OrderBy(x => x.Order).ToList());
        }

        private static IEnumerable<string> Tags(JsonElement e) =>
            e.TryGetProperty("tags", out JsonElement tags) ? tags.EnumerateArray().SelectMany(t => Words(t.GetString())) : Enumerable.Empty<string>();

        private static IEnumerable<string> Words(string s) =>
            s.ToLowerInvariant().Split(new char[0], StringSplitOptions.RemoveEmptyEntries)
                .Select(w => w.Trim(':', ',', '.', '(', ')', '’', '\'', '“', '”', '"', '!', '&')).Where(w => w.Length > 0);

        public IEnumerable<EmojiEntry> InGroup(int group) => All.Where(e => e.Group == group);

        /// <summary>The emoji with these texts, in this order, as far as the catalogue has them.</summary>
        public IEnumerable<EmojiEntry> Of(IEnumerable<string> texts) =>
            texts.Where(_byText.ContainsKey).Select(t => _byText[t]);

        /// <summary>The emoji whose words each start with every word typed, best first. A word of the name counts before a
        /// search word, and a whole word before the start of one; of those, the one with the fewest words in its names comes
        /// first ("red heart" before "heart with arrow"), and the order of Unicode's own list settles the rest.</summary>
        public IEnumerable<EmojiEntry> Search(string query)
        {
            string[] typed = Words(query ?? "").ToArray();
            if (typed.Length == 0) return Enumerable.Empty<EmojiEntry>();
            return All
                .Select(e => (Entry: e, Rank: Rank(e, typed)))
                .Where(x => x.Rank >= 0)
                .OrderBy(x => x.Rank).ThenBy(x => x.Entry.LabelWords.Length).ThenBy(x => x.Entry.Order)
                .Select(x => x.Entry);
        }

        // 0 or more per typed word: 0 a whole word of a name, 1 the start of one, 2 and 3 the same in the search words; -1: no match
        private static int Rank(EmojiEntry e, string[] typed)
        {
            int rank = 0;
            foreach (string t in typed)
            {
                int best = Math.Min(Hit(e.LabelWords, t, 0), Hit(e.TagWords, t, 2));
                if (best == int.MaxValue) return -1;
                rank += best;
            }
            return rank;
        }

        private static int Hit(string[] words, string typed, int wholeWordRank) =>
            words.Contains(typed) ? wholeWordRank
            : words.Any(w => w.StartsWith(typed, StringComparison.Ordinal)) ? wholeWordRank + 1
            : int.MaxValue;
    }
}
