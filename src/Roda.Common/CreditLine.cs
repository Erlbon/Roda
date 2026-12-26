// Roda addition (18 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using ManagedShell.Common.Helpers;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>The project and author behind code that a feature has taken from elsewhere: "Based on Monitorian by emoacht",
    /// the project's name a link to its page. The names are the ones in THIRD-PARTY-NOTICES.md (the licence's copyright line,
    /// and the "Source:" address), which a test keeps in step. A feature that mixes borrowed and own code names only the
    /// borrowed part; Roda's own Spokes get no line.</summary>
    public class CreditLine : TextBlock
    {
        public sealed record Entry(string Project, string Owner, string Url);

        public static readonly IReadOnlyDictionary<string, Entry> Entries = new Dictionary<string, Entry>
        {
            ["Monitorian"] = new("Monitorian", "emoacht", "https://github.com/emoacht/Monitorian"),
            ["WattsLeft"] = new("WattsLeft", "rcheong", "https://github.com/veloxity343/WattsLeft"),
            ["OpenLogi.net"] = new("OpenLogi.net", "LoxSmoke", "https://github.com/loxsmoke/openlogi-net"),
            ["SyncClipboard"] = new("SyncClipboard", "JericX", "https://github.com/Jeric-X/SyncClipboard"),
            ["QRCoder"] = new("QRCoder", "Raffael Herrmann, Shane Krueger", "https://github.com/Shane32/QRCoder"),
            ["PowerPlanHub"] = new("PowerPlanHub", "neonekki", "https://github.com/neonekki/PowerPlanHub"),
            ["DisplayProfileManager"] = new("DisplayProfileManager", "zac15987", "https://github.com/zac15987/DisplayProfileManager"),
            ["WSA-Next"] = new("WSA-Next", "Marek Wesołowski", "https://github.com/wesmar/wsa-next"),
        };

        /// <summary>A key of <see cref="Entries"/>.</summary>
        public string Credit { get; set; }

        public CreditLine()
        {
            FontSize = RodaFonts.NoteSize;
            TextWrapping = TextWrapping.Wrap;
            SetResourceReference(ForegroundProperty, "RodaBarText");
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            Loaded += (s, e) => Fill();
        }

        /// <summary>The line's pieces in the order the chosen language puts them: text, or the project, or the owner. The
        /// pattern is one text in the language tables, so a language may put the owner first.</summary>
        public static List<(string Text, bool IsProject)> Pieces(string pattern, Entry entry)
        {
            var pieces = new List<(string, bool)>();
            foreach (string part in Regex.Split(pattern, @"(\{0\}|\{1\})"))
            {
                if (part == "{0}") pieces.Add((entry.Project, true));
                else if (part == "{1}") pieces.Add((entry.Owner, false));
                else if (part.Length > 0) pieces.Add((part, false));
            }
            return pieces;
        }

        private void Fill()
        {
            if (Inlines.Count > 0 || !Entries.TryGetValue(Credit ?? "", out Entry entry)) return;
            foreach ((string text, bool isProject) in Pieces(AutoTranslate.Text("Based on {0} by {1}"), entry))
            {
                if (!isProject) { Inlines.Add(new Run(text)); continue; }
                var link = new Hyperlink(new Run(text)) { ToolTip = entry.Url };
                link.SetResourceReference(TextElement.ForegroundProperty, "RodaBarAmber");
                link.Click += (s, e) => ShellHelper.StartProcess(entry.Url);
                Inlines.Add(link);
            }
        }
    }
}
