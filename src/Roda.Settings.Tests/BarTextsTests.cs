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
            // 25 Dec 2026: Roda's sentences around a name out of the user's data; the name stays as it is
            Assert.Equal("Play (kjører)", nb("Play (running)"));
            Assert.Equal("Lukk dette vinduet", nb("Close this window"));   // it was taken for "Close {0}"
            Assert.Equal("Venstre skjerm 2", nb("Left screen 2"));
            Assert.Equal("Varsler (3)", nb("Alerts (3)"));
            Assert.Equal("4 holdt tilbake; hastevarsler vises fortsatt", nb("4 held back; urgent alerts still show"));
            Assert.Equal("3 Windows-oppdateringer venter", nb("3 Windows updates are waiting"));
            Assert.Equal("Gå til skrivebord 4", nb("Go to desktop 4"));
            Assert.Equal("i går", nb("yesterday"));
            Assert.Equal("5 vinduer blir værende på Code-skjermen", nb("5 windows stay on the Code screen"));
            Assert.Equal("Windows lot ikke Roda flytte dem. Dra dem til en annen skjerm eller minimer dem; rommets vinduer ligger foran dem så lenge.\n\"Settings\" (2)",
                nb("Windows did not let Roda move them. Drag them to another screen or minimise them; the room's windows stay in front of them meanwhile.\n\"Settings\" (2)"));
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
            // 25 Dec 2026: the clock's answers in the search box; their dates are in Norwegian before the look-up
            Assert.Equal("23 dager til 24 desember 2026 (3 uker 2 dager)", nb("23 days until 24 desember 2026 (3 weeks 2 days)"));
            Assert.Equal("6 dager siden 25 november 2026", nb("6 days since 25 november 2026"));
            Assert.Equal("24 desember 2025 var for 342 dager siden (48 uker 6 dager)", nb("24 desember 2025 was 342 days ago (48 weeks 6 days)"));
            Assert.Equal("2 desember 2026 er om 1 dag", nb("2 desember 2026 is in 1 day"));
            Assert.Equal("fredag 25 desember 2026, uke 52", nb("fredag 25 desember 2026, week 52"));
            Assert.Equal("Legg til oppgaven: kjøp melk (frist i dag)", nb("Add the task: kjøp melk (due today)"));
            Assert.Equal("for 3 t siden", nb("3 h ago"));       // the clipboard's lines
            Assert.Equal("én gang", nb("once"));                // under an alarm
        }

        private static readonly HashSet<string> Clickable = new() { "Button", "ToggleButton", "RepeatButton", "CheckBox", "RadioButton", "MenuItem" };
        private static readonly XNamespace X = "http://schemas.microsoft.com/winfx/2006/xaml";
        private static readonly XNamespace[] Wpf = { "http://schemas.microsoft.com/winfx/2006/xaml/presentation", "http://schemas.microsoft.com/netfx/2007/xaml/presentation" };

        // W2: Narrator reads a button by its name. A button that shows only a drawing has no name unless the XAML gives
        // one (AutomationProperties.Name) or at least a tooltip (AccessibleNames uses the tooltip as the name at run time).
        [Fact]
        public void Every_button_in_the_bars_XAML_has_words_for_a_screen_reader()
        {
            string src = SourceFolder();
            var nameless = new List<string>();
            foreach (string part in BarParts)
                foreach (string file in Directory.EnumerateFiles(Path.Combine(src, part), "*.xaml", SearchOption.AllDirectories))
                {
                    string rel = Path.GetRelativePath(src, file).Replace('\\', '/');
                    if (rel.Contains("/obj/") || rel.Contains("/bin/")) continue;
                    XDocument doc = XDocument.Load(file, LoadOptions.SetLineInfo);
                    foreach (XElement e in doc.Descendants().Where(x => Wpf.Contains(x.Name.Namespace) && Clickable.Contains(x.Name.LocalName)))
                    {
                        if (!e.HasElements && e.Attributes().All(a => a.Value == "")) continue;   // an empty placeholder item
                        if (HasWords(e)) continue;
                        nameless.Add($"{rel}:{((IXmlLineInfo)e).LineNumber}: <{e.Name.LocalName} {(string)e.Attribute(X + "Name") ?? (string)e.Attribute("Name")}>");
                    }
                }
            Assert.True(nameless.Count == 0,
                "These buttons or menu items have no words for a screen reader. Add AutomationProperties.Name=\"...\" (English, as the code writes it, with its " +
                "Norwegian in texts.json). Words count by themselves only where one text is all the button holds, and a ToolTip only where it has no words:\n" + string.Join("\n", nameless));
        }

        [Theory]
        [InlineData("<Button Content='Close'/>", true)]
        [InlineData("<Button><TextBlock Text='Close'/></Button>", true)]
        [InlineData("<Button ToolTip='Close (Esc)'><Path/></Button>", true)]
        [InlineData("<Button ToolTip='Close (Esc)'><StackPanel><Path/><TextBlock Text='Close'/></StackPanel></Button>", false)]
        [InlineData("<Button AutomationProperties.Name='Close'><StackPanel><Path/><TextBlock Text='Close'/></StackPanel></Button>", true)]
        [InlineData("<Button ToolTip='Close'>r</Button>", false)]   // a cross, in a font of signs
        [InlineData("<MenuItem><MenuItem.Header><StackPanel><Path/><TextBlock Text='Files'/></StackPanel></MenuItem.Header><MenuItem Header='New'/></MenuItem>", false)]
        public void Words_beside_an_icon_are_no_name(string xaml, bool named) =>
            Assert.Equal(named, HasWords(XDocument.Parse($"<Grid xmlns='{Wpf[0]}'>{xaml}</Grid>").Root.Elements().Single()));

        private static bool HasWords(XElement e)
        {
            if (HasName(e)) return true;
            // buttons whose words the code sets (PanelWindow: "Dismiss all", "History" / "< Back to alerts"), or the tooltip of a
            // drawing (what the network and the volume are now); the name then is that text
            string name = (string)e.Attribute(X + "Name") ?? (string)e.Attribute("Name");
            if (name is "ClearButton" or "HistoryLink" or "NetworkMenuItem" or "miOpenVolume") return true;

            string label = e.Name.LocalName == "MenuItem" ? "Header" : "Content";
            XElement asChild = e.Elements().FirstOrDefault(c => c.Name.LocalName.EndsWith("." + label));
            XElement holder = asChild ?? (label == "Content" ? e : null);   // what else stands in a menu item is the menu under it
            string text = (string)e.Attribute(label) ?? string.Concat(holder?.Nodes().OfType<XText>().Select(t => t.Value) ?? Array.Empty<string>()).Trim();
            if (text.StartsWith("{") && text != "{Binding}") return true;
            int letters = text.StartsWith("{") ? 0 : text.Count(char.IsLetterOrDigit);
            if (letters > 0) return letters > 1;   // one alone is a drawing in a font of signs, and it is read as that letter

            List<XElement> content = holder?.Elements().Where(c => !c.Name.LocalName.Contains('.')).ToList() ?? new();
            static bool IsText(XElement x) => Wpf.Contains(x.Name.Namespace) && x.Name.LocalName is "TextBlock" or "Label" or "AccessText" or "Run";
            if (content.Count == 1 && IsText(content[0])) return true;
            if (content.SelectMany(c => c.DescendantsAndSelf()).Any(IsText)) return false;
            // the content is another control that carries its own words (a menu item holding a ProgramsMenu control)
            if (content.SelectMany(c => c.DescendantsAndSelf()).Any(d => !Wpf.Contains(d.Name.Namespace))) return true;
            return e.Attribute("ToolTip") != null || e.Elements().Any(c => c.Name.LocalName.EndsWith(".ToolTip"));
        }

        /// <summary>A name given in the element itself, or by a style of the same file.</summary>
        private static bool HasName(XElement e)
        {
            const string Name = "AutomationProperties.Name";
            if (e.Attribute(Name) != null || e.Elements().Any(c => c.Name.LocalName == Name)) return true;
            if (e.Elements().Any(c => c.Name.LocalName == "Setter" && (string)c.Attribute("Property") == Name)) return true;
            Match style = Regex.Match((string)e.Attribute(e.Name.LocalName == "Style" ? "BasedOn" : "Style") ?? "", @"^\{StaticResource (\w+)\}$");
            return style.Success && e.Document.Descendants().Any(s => s.Name.LocalName == "Style" && (string)s.Attribute(X + "Key") == style.Groups[1].Value && HasName(s));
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
            var entry = Project.Named("Monitorian");
            (string, string)[] holes = { (entry.Name, entry.Url), (entry.By, null) };
            Assert.Equal(new[] { ("Built on ", null), ("Monitorian", entry.Url), (" by ", null), ("emoacht", null) },
                CreditLine.Pieces("Built on {0} by {1}", holes).ToArray());
            Assert.Equal("Bygd på {0} av {1}", TextsFile.Translate("nb_NO", "Built on {0} by {1}"));
            // a language may put the author first; the link stays on the project
            Assert.Equal(new[] { ("emoacht", null), (" sitt ", null), ("Monitorian", entry.Url) },
                CreditLine.Pieces("{1} sitt {0}", holes).ToArray());
        }

        [Fact]
        public void Everyone_in_the_notices_and_the_list_of_parts_is_named_in_the_window()   // 4401A
        {
            var projects = Project.Groups.SelectMany(g => g.Projects).ToList();
            var names = projects.Select(p => p.Name).ToList();
            Assert.Equal(names.Distinct().Count(), names.Count);
            string notices = File.ReadAllText(Path.Combine(SourceFolder(), "..", "THIRD-PARTY-NOTICES.md"));
            foreach (Match m in Regex.Matches(notices, @"(?m)^## (?!Spoke-)(.+?) \("))
            {
                string name = m.Groups[1].Value;
                if (name.StartsWith("Wood textures")) name = "Poly Haven";
                // "SDL3", "Devolutions.MsRdpEx" and "Microsoft.Web.WebView2" are the packages' names
                Assert.True(projects.Any(p => name.Contains(p.Name)), name + " is in the notices, but not in projects.json");
            }
            string[] own = { "dossier", "east-delta", "wallpapers" };
            foreach (var part in Roda.Common.Spokes.SpokeList.BuiltInList().Where(p => p.Kind != Roda.Common.Spokes.PartKind.Spoke && !own.Contains(p.Id)))
                Assert.True(projects.Any(p => p.Part == part.Id), part.Id + " is a part, but no project in projects.json has it");
            foreach (string text in Project.Groups.Select(g => g.Title).Concat(projects.Select(p => p.What)).Concat(projects.Select(p => p.By).Where(by => by.StartsWith("the "))))
                Assert.True(TextsFile.Lookup("nb_NO", text) != null, text + " has no Norwegian");
        }

        [Fact]
        public void Every_credit_line_names_a_project_on_the_list()   // 4400A
        {
            string src = SourceFolder();
            var rx = new Regex(@"(?:Credit\s?=\s?|LibraryArea\.\w+ => )(.*?)(?=, [A-Z]\w+ = |[;}\r\n])");
            var lines = Directory.EnumerateFiles(src, "*.*", SearchOption.AllDirectories)
                .Where(f => f.EndsWith(".cs") || f.EndsWith(".xaml")).Where(f => !f.Contains(Path.DirectorySeparatorChar + "obj" + Path.DirectorySeparatorChar) && !f.Contains(".Tests"))
                .Select(File.ReadAllText).Where(t => t.Contains("CreditLine"))
                .SelectMany(t => rx.Matches(t)).SelectMany(m => Regex.Matches(m.Groups[1].Value, "\"([^\"]+)\"").Take(m.Value.StartsWith("Credit=") ? 1 : 9)).Select(m => m.Groups[1].Value).ToList();
            Assert.True(lines.Count > 15, $"only {lines.Count} credit lines found");
            foreach (string name in lines.SelectMany(l => l.Split(", "))) Assert.Equal(name, Project.Named(name).Name);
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
