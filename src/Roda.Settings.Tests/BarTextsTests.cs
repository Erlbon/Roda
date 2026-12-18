// Roda addition (10 Dec 2026, worklist W1). The menu bar, the window bar, the status panel and the program panel
// must show their words in the chosen language. The tests in LanguageTests.cs fail when a text has no Norwegian; these
// fail when a word is put together in a way that the tables cannot reach.
//
// Why: a text such as "On " + name is looked up as one text, "On Desktop 2", which no table holds. Written as
// $"On {name}", it is found as "On {0}" and translated. Do not glue words to values with +; use $"...".
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;
using Roda.Common;
using Roda.Common.Localization;
using Xunit;

namespace Roda.Settings.Tests
{
    public class BarTextsTests
    {
        /// <summary>The parts of Roda that make up the shell's bars and panels.</summary>
        internal static readonly string[] BarParts = { "Roda.MenuBar", "Roda.MenuBarExtensions", "Roda.Taskbar", "Roda.ActionCentre" };

        private static readonly Regex UiAssignment = new(@"\b(Text|Header|Content|ToolTip|Title|Message|SetName|SetHelpText|ShowStatus|Line|Flash)\b\s*[=(,]");
        // A literal with words next to a +. A literal that starts a line of its own ("\nClick for networks.") is fine:
        // the tables translate a text line by line.
        private static readonly Regex GluedWords = new(@"""(?!\\n)[^""]*[A-Za-z][^""]*""\s*\+|\+\s*""(?!\\n)[^""]*[A-Za-z][^""]*""");

        [Fact]
        public void Words_in_the_bars_are_not_glued_to_values_with_plus()
        {
            var glued = new List<string>();
            foreach (var (file, lines) in BarSources())
            {
                for (int i = 0; i < lines.Length; i++)
                {
                    string st = lines[i].Trim();
                    if (st.StartsWith("//") || st.StartsWith("*") || st.StartsWith("/*")) continue;
                    string code = StripComment(lines[i]);
                    if (UiAssignment.IsMatch(code) && GluedWords.IsMatch(code))
                        glued.Add($"{file}:{i + 1}: {st}");
                }
            }
            Assert.True(glued.Count == 0,
                "A text in a bar is put together with +, so no language table can translate it. Write it as $\"On {name}\" and add " +
                "\"On {0}\" to nb_NO in texts.json:\n" + string.Join("\n", glued));
        }

        [Fact]
        public void Texts_the_bars_build_at_runtime_are_translated()
        {
            string nb(string english) => TextsFile.Translate("nb_NO", english);
            Assert.Equal("Åpne vinduer: 8", nb("Open windows: 8"));
            Assert.Equal("Skrivebord 2", nb("Desktop 2"));
            Assert.Equal("Lukk alle 3 vinduer", nb("Close all 3 windows"));
            Assert.Equal("Varsler (3)", nb("Alerts (3)"));
            Assert.Equal("4 holdt tilbake; hastevarsler vises fortsatt", nb("4 held back; urgent alerts still show"));
            Assert.Equal("3 Windows-oppdateringer venter", nb("3 Windows updates are waiting"));
            Assert.Equal("Gå til skrivebord 4", nb("Go to desktop 4"));
            Assert.Equal("i går", nb("yesterday"));
            Assert.Equal("Skrivebord 2 (skrivebord 2 av 3). Bruk musehjulet her for å bytte skrivebord.",
                nb("Skrivebord 2 (desktop 2 of 3). Turn the mouse wheel here to change desktop."));
            // 10 Dec 2026: the clock alert, one sentence per unit and one line per part
            Assert.Equal("Klokken går 1 t 2 min feil mot tidsserveren time.windows.com.\nWindows' siste tidssynkronisering mislyktes:\n"
                         + "Maskinen synkroniserte ikke fordi ingen tidsdata var tilgjengelige.",
                nb("The clock is 1 h 2 min off from the time server time.windows.com.\nWindows' last time sync failed:\n"
                   + "The computer did not resync because no time data was available."));
            Assert.Equal("Klokken går 4 min 5 s feil mot tidsserveren pool.ntp.org.", nb("The clock is 4 min 5 s off from the time server pool.ntp.org."));
            Assert.Equal("Tjenesten er ikke startet. (w32tm /resync, kode 0x80070426)", nb("Tjenesten er ikke startet. (w32tm /resync, code 0x80070426)"));
            // 10 Dec 2026 (2637B): the counts on the timer block's Counts tab (ClockCount.Value) and the line under each
            Assert.Equal("18 dager", nb("18 days"));
            Assert.Equal("1 dag", nb("1 day"));
            Assert.Equal("5 dager siden", nb("5 days since"));
            Assert.Equal("7 arbeidsdager", nb("7 working days"));
            Assert.Equal("3 arbeidsdager siden", nb("3 working days since"));
            Assert.Equal("2 d 4 t 10 min", nb("2 d 4 h 10 min"));
            Assert.Equal("4 t 10 min siden", nb("4 h 10 min since"));
            Assert.Equal("45 min siden", nb("45 min since"));
            Assert.Equal("i dag", nb("today"));
            Assert.Equal("2026-12-24 · hvert år · arbeidsdager", nb("2026-12-24 · every year · working days"));
            Assert.Equal("2026-12-24 18:00 · hvert år", nb("2026-12-24 18:00 · every year"));
            Assert.Equal("Jul: 18 dager", nb("Jul: 18 days"));       // Settings' list writes the name in front
            Assert.Equal("Siste 7 dager", nb("Last 7 days"));         // a text of its own still wins over "{0} days"
            // the count window's title and its time box's note were English (live try, 10 Dec 2026)
            Assert.Equal("Nedtelling", nb("Count-down"));
            Assert.Equal("Opptelling", nb("Count-up"));
            Assert.Equal("(valgfritt)", nb("(optional)"));
        }

        private static readonly HashSet<string> Clickable = new() { "Button", "ToggleButton", "RepeatButton", "CheckBox", "RadioButton", "MenuItem" };

        // W2: Narrator reads a button by its name. A button that shows only a drawing has no name unless the XAML gives
        // one (AutomationProperties.Name) or at least a tooltip (AccessibleNames uses the tooltip as the name at run time).
        [Fact]
        public void Every_button_in_the_bars_XAML_has_words_for_a_screen_reader()
        {
            string src = SourceFolder();
            XNamespace wpf = "http://schemas.microsoft.com/winfx/2006/xaml/presentation";
            var nameless = new List<string>();
            foreach (string part in BarParts)
                foreach (string file in Directory.EnumerateFiles(Path.Combine(src, part), "*.xaml", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(src, file).Replace('\\', '/');
                    if (rel.Contains("/obj/") || rel.Contains("/bin/")) continue;
                    XDocument doc = XDocument.Load(file, LoadOptions.SetLineInfo);
                    foreach (XElement e in doc.Descendants().Where(x => x.Name.Namespace == wpf && Clickable.Contains(x.Name.LocalName)))
                    {
                        if (!e.HasAttributes && !e.HasElements) continue;   // an empty placeholder item
                        if (HasWords(e, wpf)) continue;
                        nameless.Add($"{rel}:{((IXmlLineInfo)e).LineNumber}: <{e.Name.LocalName} {(string)e.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml")) ?? (string)e.Attribute("Name")}>");
                    }
                }
            Assert.True(nameless.Count == 0,
                "These buttons or menu items have no words for a screen reader. Add AutomationProperties.Name=\"...\" (English, as the code writes it, with its " +
                "Norwegian in texts.json) or a ToolTip:\n" + string.Join("\n", nameless));
        }

        private static bool HasWords(XElement e, XNamespace wpf)
        {
            string[] attrs = { "AutomationProperties.Name", "ToolTip", "Content", "Header", "Text" };
            if (attrs.Any(a => e.Attribute(a) != null)) return true;
            // a text, a tooltip or a name given as a child element (Button.ToolTip, MenuItem.Header)
            foreach (XElement child in e.Elements())
            {
                string n = child.Name.LocalName;
                if (n.EndsWith(".ToolTip") || n.EndsWith(".Content") || n.EndsWith(".Header")) return true;
            }
            // a TextBlock inside is its label, even when the code fills it in (btnUninstall's txtUninstall)
            if (e.Descendants().Any(d => d.Name.Namespace == wpf && d.Name.LocalName is "TextBlock" or "Label" or "AccessText" or "Run"))
                return true;
            // buttons whose words the code sets (PanelWindow: "Dismiss all", "History" / "< Back to alerts"); the name then
            // is that text
            string name = (string)e.Attribute(XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml")) ?? (string)e.Attribute("Name");
            if (name is "ClearButton" or "HistoryLink") return true;
            // the content is another control that carries its own words (a menu item holding a ProgramsMenu control)
            if (e.Descendants().Any(d => d.Name.Namespace != wpf)) return true;
            return false;
        }

        [Fact]
        public void Names_for_a_screen_reader_in_XAML_have_Norwegian()
        {
            string src = SourceFolder();
            var tables = JsonSerializer.Deserialize<Dictionary<string, Dictionary<string, string>>>(
                typeof(DisplayString).Assembly.GetManifestResourceStream("Roda.Common.Localization.texts.json"));
            var nb = tables["nb_NO"];
            var missing = new SortedSet<string>(StringComparer.Ordinal);
            var rx = new Regex(@"AutomationProperties\.(Name|HelpText)=""([^""{][^""]*)""");
            foreach (string part in BarParts)
                foreach (string file in Directory.EnumerateFiles(Path.Combine(src, part), "*.xaml", SearchOption.AllDirectories))
                {
                    if (file.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar)) continue;
                    foreach (Match m in rx.Matches(File.ReadAllText(file)))
                        if (!(nb.TryGetValue(m.Groups[2].Value, out string v) && !string.IsNullOrEmpty(v))) missing.Add(m.Groups[2].Value);
                }
            Assert.True(missing.Count == 0, "AutomationProperties texts with no Norwegian (add them to nb_NO in texts.json):\n" + string.Join("\n", missing));
        }

        [Fact]
        public void A_credit_line_names_the_project_and_its_author_in_the_languages_order()
        {
            var entry = CreditLine.Entries["Monitorian"];
            Assert.Equal(new[] { ("Based on ", false), ("Monitorian", true), (" by ", false), ("emoacht", false) },
                CreditLine.Pieces("Based on {0} by {1}", entry).ToArray());
            Assert.Equal("Basert på {0} av {1}", TextsFile.Translate("nb_NO", "Based on {0} by {1}"));
            // a language may put the author first; the link stays on the project
            Assert.Equal(new[] { ("emoacht", false), (" sitt ", false), ("Monitorian", true) },
                CreditLine.Pieces("{1} sitt {0}", entry).ToArray());
        }

        [Fact]
        public void Every_credit_line_matches_the_third_party_notices()
        {
            string notices = File.ReadAllText(Path.Combine(SourceFolder(), "..", "THIRD-PARTY-NOTICES.md"));
            foreach (var entry in CreditLine.Entries.Values)
            {
                Assert.Contains("Source: " + entry.Url, notices);
                foreach (string owner in entry.Owner.Split(", "))
                    Assert.Matches(@"Copyright \(c\) [\d-]+ " + Regex.Escape(owner), notices);
            }
        }

        internal static IEnumerable<(string File, string[] Lines)> BarSources()
        {
            string src = SourceFolder();
            foreach (string part in BarParts)
                foreach (string file in Directory.EnumerateFiles(Path.Combine(src, part), "*.cs", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(src, file).Replace('\\', '/');
                    if (rel.Contains("/obj/") || rel.Contains("/bin/")) continue;
                    yield return (rel, File.ReadAllLines(file));
                }
        }

        internal static string StripComment(string line)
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

        internal static string SourceFolder()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "Roda.sln"))) return d.FullName;
            throw new InvalidOperationException("Roda.sln not found above " + AppContext.BaseDirectory);
        }
    }
}
