// Roda addition (7 Dec 2026). The owner: "please finish translation or set default language to english for testing. this
// half-norwegian version is driving me nuts". These tests fail when a text Roda shows has no Norwegian, so the mix of
// English and Norwegian cannot creep back in.
//
// How to fix a failure: add the English text, exactly as the code writes it ({0}, {1} for the holes of a $"..."
// string), with its Norwegian to the "nb_NO" table in src/Roda.Common/Localization/texts.json. If the text is not
// shown to the user as prose (a log line, a name, a value compared in code, search keywords), add it to the "_keep"
// table instead, with a short reason as its value ("name", "log", "compared", "keywords", "fragment").
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Roda.Common;
using Roda.Common.Localization;
using Xunit;

namespace Roda.Settings.Tests
{
    // Same collection as AutoTranslateRunTests: both switch the shared AutoTranslate.LanguageShown, so they must not run
    // at the same time (in parallel this class set en_US while the window test waited, and its texts stayed English).
    [Collection("Language shown")]
    public class LanguageTests
    {
        private static readonly Lazy<Dictionary<string, Dictionary<string, string>>> Tables = new(() =>
        {
            using Stream s = typeof(DisplayString).Assembly.GetManifestResourceStream("Roda.Common.Localization.texts.json");
            Assert.NotNull(s);
            return JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(s);
        });

        private static Dictionary<string, string> Norwegian => Tables.Value["nb_NO"];
        private static Dictionary<string, string> Keep => Tables.Value.TryGetValue("_keep", out var k) ? k : new Dictionary<string, string>();

        [Fact]
        public void Every_DisplayString_text_has_Norwegian()
        {
            var missing = Language.en_US.Keys
                .Where(k => !Language.nb_NO.ContainsKey(k) && !(Norwegian.TryGetValue(k, out string v) && !string.IsNullOrEmpty(v)))
                .OrderBy(k => k).ToList();
            Assert.True(missing.Count == 0, "DisplayString keys with no Norwegian (add them to nb_NO in texts.json):\n" + string.Join("\n", missing));
        }

        [Fact]
        public void Texts_follow_the_language_Roda_started_in_not_the_saved_setting()
        {
            string before = AutoTranslate.LanguageShown;
            try
            {
                AutoTranslate.LanguageShown = "nb_NO";
                Assert.Equal("Innstillinger", AutoTranslate.Text("Settings"));
                Assert.Equal("Innstillinger", DisplayString.Translate("Settings"));
                Assert.Equal("Gjennomsiktighet:", AutoTranslate.Text("See-through:"));
                AutoTranslate.LanguageShown = "en_US";
                Assert.Equal("Settings", AutoTranslate.Text("Settings"));
            }
            finally { AutoTranslate.LanguageShown = before; }
        }

        [Fact]
        public void A_text_can_be_had_in_a_named_language_whatever_language_is_shown()
        {
            string before = AutoTranslate.LanguageShown;
            try
            {
                AutoTranslate.LanguageShown = "en_US";
                Assert.Equal("Roda starter på nytt på dette språket når du trykker Begynn å bruke Roda.", DisplayString.In("nb_NO", "sSetup_LanguageAtStart"));
                AutoTranslate.LanguageShown = "nb_NO";
                Assert.Equal("Roda restarts in this language when you press Start using Roda.", DisplayString.In("en_US", "sSetup_LanguageAtStart"));
                Assert.Equal("Roda starter på nytt på dette språket når du trykker Begynn å bruke Roda.", DisplayString.sSetup_LanguageAtStart);
            }
            finally { AutoTranslate.LanguageShown = before; }
        }

        [Fact]
        public void The_see_through_steps_have_their_own_Norwegian_and_English_stays_English()
        {
            string before = AutoTranslate.LanguageShown;
            try
            {
                AutoTranslate.LanguageShown = "nb_NO";
                Assert.Equal(new[] { "Av", "Lett", "Middels", "Sterk" }, Enum.GetValues(typeof(SeeThroughStep)).Cast<SeeThroughStep>().Select(ThemeModes.StepName));
                AutoTranslate.LanguageShown = "en_US";
                Assert.Equal(new[] { "Off", "Light", "Medium", "Strong" }, Enum.GetValues(typeof(SeeThroughStep)).Cast<SeeThroughStep>().Select(ThemeModes.StepName));
            }
            finally { AutoTranslate.LanguageShown = before; }
        }

        [Fact]
        public void Every_text_Roda_shows_has_Norwegian()
        {
            string src = SourceFolder();
            var missing = new SortedDictionary<string, string>(StringComparer.Ordinal);
            foreach (var (text, where) in SourceTexts.Find(src))
            {
                if (Norwegian.TryGetValue(text, out string nb) && !string.IsNullOrEmpty(nb)) continue;
                if (Keep.ContainsKey(text)) continue;
                missing.TryAdd(text, where);
            }
            Assert.True(missing.Count == 0,
                $"{missing.Count} text(s) in the code have no Norwegian. Add each to \"nb_NO\" in src/Roda.Common/Localization/texts.json " +
                "(or to \"_keep\" when it is not shown as prose):\n" +
                string.Join("\n", missing.Select(m => $"{m.Value}: {JsonSerializer.Serialize(m.Key)}")));
        }

        // AutoTranslate looks at a text again when its size changes, so a Norwegian word that is an English text too was translated
        // twice: Wednesday's head in the month view became On and then På (24 Dec 2026).
        [Fact]
        public void No_Norwegian_text_is_translated_again()
        {
            string[] keptInTheMonthView = { "We", "Th" };   // ClockMonthView.Show
            var twice = Norwegian.Where(t => !keptInTheMonthView.Contains(t.Key) && Norwegian.TryGetValue(t.Value, out string again) && again != t.Value)
                .Select(t => $"{t.Key} -> {t.Value} -> {Norwegian[t.Value]}").ToList();
            Assert.True(twice.Count == 0, "Set AutoTranslate.Keep where these are shown, or choose another word:\n" + string.Join("\n", twice));
        }

        // 2377A (8 Dec 2026): the Programs menu's category names are in categories.tsv, not in the code, so the scan
        // above does not see them. Each main and finer category needs Norwegian, under its English or under its own
        // key ("Programs menu category: Sleep") where the English already means something else in Roda.
        [Fact]
        public void Every_programs_menu_category_has_Norwegian()
        {
            string tsv = Path.Combine(SourceFolder(), "Roda.AppGrabber", "Categories", "categories.tsv");
            var missing = new List<string>();
            foreach (string line in File.ReadAllLines(tsv))
            {
                if (line.Length == 0 || line.StartsWith("#")) continue;
                string[] cols = line.Split('\t');
                if (cols.Length < 5 || (cols[1] != "main" && cols[1] != "finer")) continue;
                string english = cols[4];
                bool own = Norwegian.TryGetValue("Programs menu category: " + english, out string o) && !string.IsNullOrEmpty(o);
                bool plain = Norwegian.TryGetValue(english, out string p) && !string.IsNullOrEmpty(p);
                if (!own && !plain) missing.Add($"{cols[0]}: {english}");
            }
            Assert.True(missing.Count == 0, "Programs-menu categories with no Norwegian (add them to nb_NO in texts.json):\n" + string.Join("\n", missing));
        }

        [Fact]
        public void A_category_with_its_own_key_does_not_take_the_other_meaning()
        {
            Assert.Equal("Hvilemodus", TextsFile.Lookup("nb_NO", "Sleep"));
            Assert.Equal("Søvn", TextsFile.Lookup("nb_NO", "Programs menu category: Sleep"));
            Assert.Equal("Logg", TextsFile.Lookup("nb_NO", "History"));
            Assert.Equal("Historie", TextsFile.Lookup("nb_NO", "Programs menu category: History"));
            Assert.Null(TextsFile.Lookup("nb_NO", "Programs menu category: Tools"));
        }

        [Fact]
        public void Every_Norwegian_text_keeps_the_holes_of_its_English()
        {
            var holes = new Regex(@"\{(\d+)(?::[^{}]*)?\}");
            // a DisplayString key (sAbout_Copyright) is checked against its English in Language.cs
            string English(string key) => Language.en_US.TryGetValue(key, out string en) ? en : key;
            var wrong = Norwegian
                .Where(kv => !string.IsNullOrEmpty(kv.Value))
                .Where(kv => !holes.Matches(English(kv.Key)).Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x)
                    .SequenceEqual(holes.Matches(kv.Value).Select(m => m.Groups[1].Value).Distinct().OrderBy(x => x)))
                .Select(kv => kv.Key).ToList();
            Assert.True(wrong.Count == 0, "Norwegian texts whose {0} places differ from the English:\n" + string.Join("\n", wrong));
        }

        [Fact]
        public void Texts_with_places_and_lines_are_translated()
        {
            var table = new Dictionary<string, string>
            {
                ["{0} min ago"] = "for {0} min siden",
                ["Close"] = "Lukk",
                ["Signed in at {0} on {1:d}"] = "Logget på kl. {0} den {1:d}",
                [" A copy is kept as {0}."] = " En kopi er lagret som {0}.",   // a sentence that follows another
            };
            Assert.Equal("for 3 min siden", TextsFile.TranslateForTest(table, "3 min ago"));
            Assert.Equal("Logget på kl. 10:00 den 7.12.2026", TextsFile.TranslateForTest(table, "Signed in at 10:00 on 7.12.2026"));
            Assert.Equal("  Lukk ", TextsFile.TranslateForTest(table, "  Close "));
            Assert.Equal(" En kopi er lagret som a.bak.", TextsFile.TranslateForTest(table, " A copy is kept as a.bak."));
            Assert.Equal("Lukk\nPaint", TextsFile.TranslateForTest(table, "Close\nPaint"));
            Assert.Equal("Paint", TextsFile.TranslateForTest(table, "Paint"));
        }

        [Theory]
        [InlineData("ScummVM closed before the game started. Error code: 0x00000001.", "ScummVM lukket seg før spillet startet. Feilkode: 0x00000001.")]
        [InlineData("ares closed before the game started. Error code: 0xC0000005.", "ares lukket seg før spillet startet. Feilkode: 0xC0000005.")]
        [InlineData("ares closed before the game started. Error code: 0x00000001. ares says: No BIOS.", "ares lukket seg før spillet startet. Feilkode: 0x00000001. ares sier: No BIOS.")]
        [InlineData(@"The list of your games is damaged: C:\Roda\library.json", @"Listen over spillene dine er skadet: C:\Roda\library.json")]
        public void Why_a_game_did_not_start_is_said_in_Norwegian(string english, string norwegian) =>
            Assert.Equal(norwegian, TextsFile.Translate("nb_NO", english));

        [Fact]
        public void Every_text_with_places_in_every_language_makes_a_pattern()
        {
            foreach (var table in Tables.Value.Where(t => t.Key != "_keep").Select(t => t.Value))
                TextsFile.TranslateForTest(table, "probe");
        }

        [Fact]
        public void English_is_left_alone()
        {
            Assert.Equal("Close", TextsFile.Translate("en_US", "Close"));
            Assert.Equal("Close", TextsFile.Translate("en_GB", "Close"));
        }

        internal static string SourceFolder()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "Roda.sln"))) return d.FullName;
            throw new InvalidOperationException("Roda.sln not found above " + AppContext.BaseDirectory);
        }
    }

    /// <summary>Finds the texts in Roda's source that look like words shown to the user: XAML Text, Header, Content,
    /// ToolTip, Title and Description values, and C# string literals that read as words, outside log, exception and
    /// comparison lines. A $"..." string has its holes turned into {0}, {1}, ...</summary>
    internal static class SourceTexts
    {
        private static readonly HashSet<string> SkipDirs = new(StringComparer.OrdinalIgnoreCase) { "obj", "bin", "Roda.Interop" };
        private static readonly Regex XamlAttr = new(@"\b(Text|Header|Content|ToolTip|Title|Description|PlaceholderText|Label)=""([^""{][^""]*)""");
        private static readonly Regex CsLiteral = new(@"(\$@|@\$|\$|@)?""((?:[^""\\]|\\.)*)""");
        private static readonly Regex NonUiLine = new(
            @"ShellLogger|Logger\.|StartupMarks\.|Debug\.|Trace\.|throw new|Exception\(|\[DllImport|nameof\(|Registry|RegistryKey|" +
            @"GetProcessesByName|ProcessStartInfo|Process\.Start|Environment\.|Path\.Combine|GetManifestResource|" +
            @"\bLog\(|\.Log\(|Console\.|Assert\.|\[Description\(|DependencyProperty\.Register|OnPropertyChanged|" +
            @"PropertyChanged\(|case ""|ControlException|Arg\(args|JsonPropertyName|\.Equals\(""|== ""|!= ""|StartsWith\(""|" +
            @"EndsWith\(""|Contains\(""|FindName\(|GetString\(|""pack:|Uri\(|Regex|\.Split\(|DisplayString\.|Translate\(|L\(\s*$|" +
            @"#region|#pragma|Interop|GetFolderPath|Settings\.Instance\.|ApplicationData|Keys\.");

        public static IEnumerable<(string Text, string Where)> Find(string src)
        {
            foreach (string file in Files(src))
            {
                string rel = Path.GetRelativePath(src, file).Replace('\\', '/');
                string[] lines = File.ReadAllLines(file);
                if (file.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase))
                {
                    for (int i = 0; i < lines.Length; i++)
                        foreach (Match m in XamlAttr.Matches(lines[i]))
                        {
                            string v = m.Groups[2].Value.Replace("&#x0a;", "\n").Replace("&amp;", "&").Replace("&quot;", "\"");
                            if (LooksLikeWords(v)) yield return (v, $"{rel}:{i + 1}");
                        }
                    continue;
                }

                bool inBlock = false;
                for (int i = 0; i < lines.Length; i++)
                {
                    string line = lines[i];
                    string st = line.Trim();
                    if (inBlock)
                    {
                        if (st.Contains("*/")) inBlock = false;
                        continue;
                    }
                    if (st.StartsWith("/*"))
                    {
                        inBlock = !st.Contains("*/");
                        continue;
                    }
                    if (st.StartsWith("//") || st.StartsWith("[") || st.StartsWith("using ")) continue;
                    if (NonUiLine.IsMatch(line) && !line.Contains("AutoTranslate.Text(")) continue;
                    line = WithoutTrailingComment(line);
                    foreach (Match m in CsLiteral.Matches(line))
                    {
                        string v = m.Groups[2].Value.Replace("\\\"", "\"").Replace("\\n", "\n");
                        if (m.Groups[1].Value.Contains('$')) v = Holes(v);
                        if (LooksLikeWords(v)) yield return (v, $"{rel}:{i + 1}");
                    }
                }
            }
        }

        private static IEnumerable<string> Files(string dir)
        {
            foreach (string f in Directory.GetFiles(dir))
            {
                string name = Path.GetFileName(f);
                if (name.EndsWith(".xaml", StringComparison.OrdinalIgnoreCase)) yield return f;
                else if (name.EndsWith(".cs", StringComparison.OrdinalIgnoreCase) && name != "Language.cs" && !name.EndsWith(".g.cs")) yield return f;
            }
            foreach (string d in Directory.GetDirectories(dir))
            {
                string name = Path.GetFileName(d);
                if (SkipDirs.Contains(name) || name.EndsWith(".Tests", StringComparison.OrdinalIgnoreCase) || name.StartsWith(".")) continue;
                foreach (string f in Files(d)) yield return f;
            }
        }

        /// <summary>The line up to a // comment that is not inside a string.</summary>
        private static string WithoutTrailingComment(string line)
        {
            bool inString = false;
            for (int i = 0; i < line.Length - 1; i++)
            {
                char c = line[i];
                if (inString && c == '\\') { i++; continue; }
                if (c == '"') inString = !inString;
                else if (!inString && c == '/' && line[i + 1] == '/') return line.Substring(0, i);
            }
            return line;
        }

        private static string Holes(string s)
        {
            int n = 0;
            return Regex.Replace(s, @"\{([^{}]+)\}", m =>
            {
                string[] fmt = m.Groups[1].Value.Split(':', 2);
                return "{" + (n++) + (fmt.Length > 1 ? ":" + fmt[1] : "") + "}";
            });
        }

        internal static bool LooksLikeWords(string s)
        {
            string t = s.Trim();
            if (t.Length < 2 || !Regex.IsMatch(t, "[A-Za-z]")) return false;
            if (Regex.IsMatch(t, @"\\\\|[A-Za-z]:\\|://|\.(exe|dll|json|xaml|png|ico|lnk|log|txt|xml|ps1|cpl|msc)\b|^\.|^#|^\{.*\}$", RegexOptions.IgnoreCase)) return false;
            if (Regex.IsMatch(t, @"^[A-Za-z_][A-Za-z0-9_]*(\.[A-Za-z_][A-Za-z0-9_]*)+$")) return false;
            if (Regex.IsMatch(t, "^[A-Z0-9_]+$")) return false;
            if (t.Contains('_') && !t.Contains(' ')) return false;
            if (!t.Contains(' '))
            {
                if (!Regex.IsMatch(t, @"^[A-Z][a-z]+(\.\.\.|…)?[.:!?]?$")) return false;
            }
            else if (!Regex.IsMatch(t, @"^[""'(\[«]?[A-Z0-9]") && !Regex.IsMatch(t, "[a-z]{2,} [a-z]{2,}"))
            {
                return false;
            }
            if (Regex.IsMatch(t, @"\{[A-Za-z_][^}]*\}") && !Regex.IsMatch(t, "[a-z]{3,} ")) return false;
            return true;
        }
    }
}
