// Roda addition (18 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using ManagedShell.Common.Helpers;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>4400A: the lowest line of a menu or window that leans on someone else's work, always in the same words: "Built on
    /// Monitorian by emoacht", or "Built on libpurple and ffmpeg". Each project's name is a link to its page. Roda's own Spokes
    /// get no line.</summary>
    public class CreditLine : TextBlock
    {
        /// <summary>One to three names from <see cref="Project.Groups"/>, with ", " between.</summary>
        public string Credit { get; set; }

        /// <summary>What a press on a name does, for a window that tells more itself (Garrio's About); null opens the project's page.</summary>
        public Action Opens { get; set; }

        public CreditLine()
        {
            FontSize = RodaFonts.NoteSize;
            TextWrapping = TextWrapping.Wrap;
            SetResourceReference(ForegroundProperty, "RodaBarText");
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            Loaded += (s, e) => Fill();
        }

        /// <summary>The line's pieces in the order the chosen language puts them, each with its link or null. The pattern is
        /// one text in the language tables, so a language may put the maker first.</summary>
        public static List<(string Text, string Url)> Pieces(string pattern, params (string Text, string Url)[] holes) =>
            Regex.Split(pattern, @"(\{\d\})").Where(part => part.Length > 0)
                .Select(part => Regex.IsMatch(part, @"^\{\d\}$") ? holes[part[1] - '0'] : (part, null)).ToList();

        private void Fill()
        {
            if (Inlines.Count > 0) return;
            var projects = Credit.Split(", ").Select(Project.Named).ToArray();
            var pieces = projects.Length == 1
                ? Pieces(AutoTranslate.Text("Built on {0} by {1}"), (projects[0].Name, projects[0].Url), (AutoTranslate.Text(projects[0].By), null))
                : Pieces(AutoTranslate.Text(projects.Length == 2 ? "Built on {0} and {1}" : "Built on {0}, {1} and {2}"), projects.Select(p => (p.Name, p.Url)).ToArray());
            foreach ((string text, string url) in pieces)
            {
                if (url == null) { Inlines.Add(new Run(text)); continue; }
                var link = new Hyperlink(new Run(text)) { ToolTip = Opens == null ? url : null };
                Action open = Opens ?? (() => ShellHelper.StartProcess(url));
                link.SetResourceReference(TextElement.ForegroundProperty, "RodaBarAmber");
                // when the mouse is released, as FlyoutFrame.OnRelease: a pressed link takes the mouse, and the menu round it closes first
                link.PreviewMouseLeftButtonDown += (s, e) => e.Handled = true;
                link.PreviewMouseLeftButtonUp += (s, e) => { e.Handled = true; open(); };
                link.Click += (s, e) => open();
                Inlines.Add(link);
            }
        }
    }
}
