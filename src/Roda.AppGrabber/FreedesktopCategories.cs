// Roda addition (new file, 8 Dec 2026, cards 2370C-2382C). Licensed under the Apache License 2.0.
// The Programs menu's categories are freedesktop.org's (Desktop Menu Specification 1.1, appendix A), as they are; each
// also carries a DDC number. The list is Categories\categories.tsv, built into this assembly. Reading rules (decided
// 8 Dec 2026): toolkit categories (GTK, Qt, KDE...) are ignored; a program is shown once, under its first main
// category; Audio and Video are shown in AudioVideo's column; where freedesktop and DDC disagree, freedesktop decides.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;

namespace Roda.AppGrabber
{
    public enum CategoryKind { Main, Finer, Ignore }

    /// <summary>One freedesktop category, as categories.tsv gives it.</summary>
    public sealed class CategoryInfo
    {
        public string Code { get; init; }
        public CategoryKind Kind { get; init; }
        /// <summary>For a main category: the menu column it is shown in. For a finer one: the main categories it
        /// belongs under, the first used when a program names no main category.</summary>
        public string[] Columns { get; init; } = Array.Empty<string>();
        public string Ddc { get; init; }
        /// <summary>The name Roda shows, in English (translated like the rest of Roda; 2377A).</summary>
        public string English { get; init; }
        /// <summary>The classification text (layer 3): words and phrases, lowercase.</summary>
        public string[] Words { get; init; } = Array.Empty<string>();
        /// <summary>The line's place in the file: the menu's order.</summary>
        public int Order { get; init; }
    }

    /// <summary>What a program is sorted into: a main category (the menu column) and, if known, a finer one.</summary>
    public sealed class CategoryPick
    {
        public string Main { get; init; }
        public string Finer { get; init; }
        /// <summary>Which layer gave the answer (for the log): own file, Windows, folder, table, words, moved.</summary>
        public string Layer { get; init; }

        public override string ToString() => Finer == null ? $"{Main} ({Layer})" : $"{Main};{Finer} ({Layer})";
    }

    public static class FreedesktopCategories
    {
        private static readonly Lazy<Dictionary<string, CategoryInfo>> _all = new Lazy<Dictionary<string, CategoryInfo>>(
            () => Parse(ReadResource("categories.tsv")));

        public static IReadOnlyDictionary<string, CategoryInfo> All => _all.Value;

        /// <summary>The category with this freedesktop name (case ignored), or null.</summary>
        public static CategoryInfo Get(string code)
        {
            if (string.IsNullOrWhiteSpace(code)) return null;
            return _all.Value.TryGetValue(code.Trim(), out CategoryInfo info) ? info : null;
        }

        /// <summary>True when the name is a main category's column (the names the Programs menu's groups get).</summary>
        public static bool IsColumn(string code) => Get(code) is CategoryInfo c && c.Kind == CategoryKind.Main && c.Columns.FirstOrDefault() == c.Code;

        /// <summary>The menu's columns in order (AudioVideo, Development, ...).</summary>
        public static IEnumerable<CategoryInfo> Columns() =>
            _all.Value.Values.Where(c => c.Kind == CategoryKind.Main && c.Columns.FirstOrDefault() == c.Code).OrderBy(c => c.Order);

        /// <summary>Roda addition (8 Dec 2026, 2389A): the finer categories shown under a column (for "Change
        /// category"), in the menu's order: Audio and Video under AudioVideo, and every finer one that names it.</summary>
        public static IEnumerable<CategoryInfo> FinerOf(string column) =>
            _all.Value.Values.Where(c => c.Kind != CategoryKind.Ignore && !string.Equals(c.Code, column, StringComparison.OrdinalIgnoreCase) &&
                                         c.Columns.Contains(column, StringComparer.OrdinalIgnoreCase))
                             .OrderBy(c => c.Order);

        /// <summary>The start of a category's own key in texts.json. Used where the English word already has another
        /// meaning in Roda ("Sleep" is the power state "Hvilemodus", "History" a list's "Logg"): the key
        /// "Programs menu category: Sleep" holds the category's word instead (2377A, 8 Dec 2026).</summary>
        public const string OwnKeyPrefix = "Programs menu category: ";

        /// <summary>The name shown for a category, in the chosen language (English until a translation exists).</summary>
        public static string DisplayName(string code)
        {
            CategoryInfo c = Get(code);
            if (c == null) return code;
            try
            {
                return Roda.Common.Localization.AutoTranslate.Exact(OwnKeyPrefix + c.English)
                    ?? Roda.Common.Localization.AutoTranslate.Text(c.English);
            }
            catch { return c.English; }
        }

        /// <summary>
        /// Reads a freedesktop Categories list ("AudioVideo;Audio;Player;GTK;") into a pick: the first main category (as
        /// its column) and the first finer one. Toolkits and unknown names are skipped. With no main category the first
        /// finer one's own main is used. Audio and Video are shown in AudioVideo's column, as finer groups of their own
        /// when nothing finer is named. Null when nothing in the list is a known category.
        /// </summary>
        public static CategoryPick FromList(string list, string layer)
        {
            if (string.IsNullOrWhiteSpace(list)) return null;
            CategoryInfo main = null;
            CategoryInfo finer = null;
            foreach (string part in list.Split(new[] { ';', ',' }, StringSplitOptions.RemoveEmptyEntries))
            {
                CategoryInfo c = Get(part);
                if (c == null || c.Kind == CategoryKind.Ignore) continue;
                if (c.Kind == CategoryKind.Main) { if (main == null) main = c; }
                else if (finer == null) finer = c;
            }

            if (main == null && finer == null) return null;
            string column = main != null ? main.Columns.FirstOrDefault() ?? main.Code : ColumnOf(finer.Columns.FirstOrDefault());
            string finerCode = finer?.Code;
            if (finerCode == null && main != null && main.Code != column) finerCode = main.Code;   // Audio, Video
            if (column == null) return null;
            return new CategoryPick { Main = column, Finer = finerCode, Layer = layer };
        }

        /// <summary>The menu column of a category name: a main category's column, or a finer one's first main.</summary>
        public static string ColumnOf(string code)
        {
            for (int i = 0; i < 3 && code != null; i++)
            {
                CategoryInfo c = Get(code);
                if (c == null) return null;
                if (c.Kind == CategoryKind.Main) return c.Columns.FirstOrDefault() ?? c.Code;
                if (c.Kind == CategoryKind.Ignore) return null;
                code = c.Columns.FirstOrDefault();
            }
            return null;
        }

        internal static Dictionary<string, CategoryInfo> Parse(string text)
        {
            var all = new Dictionary<string, CategoryInfo>(StringComparer.OrdinalIgnoreCase);
            int order = 0;
            foreach (string raw in (text ?? "").Split('\n'))
            {
                string line = raw.TrimEnd('\r');
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] f = line.Split('\t');
                if (f.Length < 2) continue;
                CategoryKind kind = f[1].Trim().ToLowerInvariant() switch
                {
                    "main" => CategoryKind.Main,
                    "finer" => CategoryKind.Finer,
                    _ => CategoryKind.Ignore
                };
                string code = f[0].Trim();
                all[code] = new CategoryInfo
                {
                    Code = code,
                    Kind = kind,
                    Columns = f.Length > 2 ? f[2].Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries) : Array.Empty<string>(),
                    Ddc = f.Length > 3 ? f[3].Trim() : "",
                    English = f.Length > 4 && f[4].Trim().Length > 0 ? f[4].Trim() : code,
                    Words = f.Length > 5
                        ? f[5].Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries).Select(w => w.ToLowerInvariant()).ToArray()
                        : Array.Empty<string>(),
                    Order = order++
                };
            }
            return all;
        }

        /// <summary>A file of the Categories folder, built into this assembly; "" when it is not there.</summary>
        internal static string ReadResource(string fileName)
        {
            Assembly asm = typeof(FreedesktopCategories).Assembly;
            using Stream s = asm.GetManifestResourceStream("Roda.AppGrabber.Categories." + fileName);
            if (s == null) return "";
            using var reader = new StreamReader(s);
            return reader.ReadToEnd();
        }
    }
}
