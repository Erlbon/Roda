// Roda addition (7 Dec 2026, Erlend: "it is mixing english and norwegian"). Licensed under the Apache License 2.0,
// like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Roda.Common.Localization
{
    /// <summary>texts.json, built into Roda.Common: one table per language ("nb_NO", "de_DE", ...). A table maps an
    /// English text, as the code writes it, to its translation; it may also hold a DisplayString key (sSomething)
    /// that the language's table in Language.cs lacks. Read once, the first time a text is asked for.</summary>
    internal static class TextsFile
    {
        private static readonly Lazy<Dictionary<string, Dictionary<string, string>>> _tables =
            new Lazy<Dictionary<string, Dictionary<string, string>>>(Load);

        /// <summary>The translation of <paramref name="text"/> for the Language setting, or null.</summary>
        public static string Lookup(string languageSetting, string text)
        {
            string code = CodeFor(languageSetting);
            if (code == null) return null;
            return _tables.Value.TryGetValue(code, out var table) && table.TryGetValue(text, out string found) && !string.IsNullOrEmpty(found)
                ? found
                : null;
        }

        /// <summary>Roda addition (7 Dec 2026): <paramref name="text"/> in the language of <paramref name="languageSetting"/>,
        /// or <paramref name="text"/> itself (the same instance) when there is no translation. Tries the whole text,
        /// then the text without its outer spaces, then the table's texts with {0}-style places (so "3 min ago" finds
        /// "{0} min ago"), then each line of a text of several lines.</summary>
        public static string Translate(string languageSetting, string text)
        {
            if (string.IsNullOrEmpty(text)) return text;
            string code = CodeFor(languageSetting);
            if (code == null || !_tables.Value.TryGetValue(code, out var table)) return text;
            return TranslateWith(table, Patterns(code, table), text) ?? text;
        }

        private static string TranslateWith(Dictionary<string, string> table, List<Pattern> patterns, string text)
        {
            if (table.TryGetValue(text, out string found) && !string.IsNullOrEmpty(found)) return found;

            string trimmed = text.Trim();
            if (trimmed.Length == 0) return null;
            if (trimmed.Length != text.Length)
            {
                string inner = TranslateWith(table, patterns, trimmed);
                if (inner == null) return null;
                int lead = text.IndexOf(trimmed, StringComparison.Ordinal);
                return text.Substring(0, lead) + inner + text.Substring(lead + trimmed.Length);
            }

            bool severalLines = text.IndexOf('\n') >= 0;
            foreach (Pattern p in patterns)
            {
                if (severalLines && p.OneLine) continue;
                if (p.Anchor != null && text.IndexOf(p.Anchor, StringComparison.Ordinal) < 0) continue;
                System.Text.RegularExpressions.Match m;
                try { m = p.Regex.Match(text); }
                catch (System.Text.RegularExpressions.RegexMatchTimeoutException) { continue; }
                if (!m.Success) continue;
                return Holes.Replace(p.Translation, h =>
                {
                    var g = m.Groups["h" + h.Groups[1].Value];
                    return g.Success ? g.Value : h.Value;
                });
            }

            if (text.IndexOf('\n') >= 0)
            {
                string[] lines = text.Split('\n');
                bool any = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i].TrimEnd('\r');
                    string t = line.Length == 0 ? null : TranslateWith(table, patterns, line);
                    if (t == null) continue;
                    lines[i] = t + (lines[i].EndsWith("\r") ? "\r" : "");
                    any = true;
                }
                return any ? string.Join("\n", lines) : null;
            }

            return null;
        }

        private sealed class Pattern
        {
            public System.Text.RegularExpressions.Regex Regex;
            public string Translation;
            /// <summary>Longest literal chunk between placeholders; fast pre-filter before running Regex.Match.</summary>
            public string Anchor;
            /// <summary>10 Dec 2026: the key is one line, so it may not match a text of several lines (its last hole
            /// swallowed the lines under it, which then stayed English); those go line by line.</summary>
            public bool OneLine;
        }

        private static string LongestAnchor(string key)
        {
            string best = null;
            int pos = 0;
            foreach (System.Text.RegularExpressions.Match m in Holes.Matches(key))
            {
                if (m.Index > pos)
                {
                    string chunk = key.Substring(pos, m.Index - pos);
                    if (best == null || chunk.Length > best.Length) best = chunk;
                }
                pos = m.Index + m.Length;
            }
            if (pos < key.Length)
            {
                string tail = key.Substring(pos);
                if (best == null || tail.Length > best.Length) best = tail;
            }
            return string.IsNullOrEmpty(best) ? null : best;
        }

        private static readonly System.Text.RegularExpressions.Regex Holes = new System.Text.RegularExpressions.Regex(@"\{(\d+)(?::[^{}]*)?\}");
        private static readonly Dictionary<string, List<Pattern>> _patterns = new Dictionary<string, List<Pattern>>();

        /// <summary>The table's texts with places, longest first; a text that is mostly places (fewer than four letters
        /// of its own) is left out, since it would match nearly anything.</summary>
        private static List<Pattern> Patterns(string code, Dictionary<string, string> table)
        {
            lock (_patterns)
            {
                if (_patterns.TryGetValue(code, out var list)) return list;
                list = BuildPatterns(table);
                _patterns[code] = list;
                return list;
            }
        }

        /// <summary>For the tests: <see cref="Translate"/> with a table of the test's own.</summary>
        internal static string TranslateForTest(Dictionary<string, string> table, string text) =>
            TranslateWith(table, BuildPatterns(table), text) ?? text;

        private static List<Pattern> BuildPatterns(Dictionary<string, string> table)
        {
            {
                var list = new List<Pattern>();
                var keys = new List<string>();
                foreach (var kv in table)
                    if (!string.IsNullOrEmpty(kv.Value) && Holes.IsMatch(kv.Key)) keys.Add(kv.Key);
                keys.Sort((a, b) => Holes.Replace(b, "").Length.CompareTo(Holes.Replace(a, "").Length));
                foreach (string key in keys)
                {
                    int letters = 0;
                    foreach (char c in Holes.Replace(key, "")) if (char.IsLetter(c)) letters++;
                    if (letters < 4) continue;
                    var seen = new HashSet<string>();
                    string rx = Holes.Replace(System.Text.RegularExpressions.Regex.Escape(key).Replace(@"\{", "{"), h =>
                        seen.Add(h.Groups[1].Value) ? "(?<h" + h.Groups[1].Value + ">.+?)" : "(?:.+?)");
                    try
                    {
                        list.Add(new Pattern
                        {
                            Regex = new System.Text.RegularExpressions.Regex(
                                "^" + rx + "$",
                                System.Text.RegularExpressions.RegexOptions.Singleline | System.Text.RegularExpressions.RegexOptions.CultureInvariant,
                                TimeSpan.FromMilliseconds(50)),
                            Translation = table[key],
                            Anchor = LongestAnchor(key),
                            OneLine = key.IndexOf('\n') < 0,
                        });
                    }
                    catch (ArgumentException)
                    {
                    }
                }
                return list;
            }
        }

        /// <summary>The table name for a Language setting, as pickTable chooses it; null for English or unknown.</summary>
        internal static string CodeFor(string languageSetting)
        {
            string l = (languageSetting ?? "").ToLowerInvariant().Replace('-', '_');
            if (l.StartsWith("zh_")) return l.StartsWith("zh_tw") ? "zh_TW" : "zh_CN";
            int cut = l.IndexOf('_');
            string prefix = cut > 0 ? l.Substring(0, cut) : l;
            return prefix switch
            {
                "fr" => "fr_FR",
                "it" => "it_IT",
                "pt" => "pt_BR",
                "sv" => "sv_SE",
                "cs" => "cs_CZ",
                "de" => "de_DE",
                "es" => "es_ES",
                "nb" => "nb_NO",
                "nl" => "nl_NL",
                "ru" => "ru_RU",
                "pl" => "pl_PL",
                "tr" => "tr_TR",
                "ko" => "ko_KR",
                "hu" => "hu_HU",
                "sl" => "sl_SI",
                _ => null,
            };
        }

        private static Dictionary<string, Dictionary<string, string>> Load()
        {
            try
            {
                using Stream s = typeof(TextsFile).Assembly.GetManifestResourceStream("Roda.Common.Localization.texts.json");
                if (s == null) return new Dictionary<string, Dictionary<string, string>>();
                return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(s)
                       ?? new Dictionary<string, Dictionary<string, string>>();
            }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning($"Translations: texts.json could not be read: {ex.Message}");
                return new Dictionary<string, Dictionary<string, string>>();
            }
        }
    }
}
