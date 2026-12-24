// Roda addition (7 Dec 2026, 2041C-2047A). Licensed under the Apache License 2.0, like the rest of this tree.
// One line of the Settings menu: a Windows Settings category or page, a Control Panel applet or a Windows tool. Kept
// free of WPF so the smart search box (1923B) and the tests can read the same list.

using System;
using System.Collections.Generic;
using Roda.Common.Localization;

namespace Roda.Common.WindowsSettings
{
    /// <summary>What a line opens.</summary>
    public enum SettingsPageKind
    {
        /// <summary>A Windows Settings page or category, opened with its ms-settings: link.</summary>
        WindowsSettings,
        /// <summary>A group of lines with no page of its own (Privacy and security, App permissions).</summary>
        Group,
        /// <summary>The Control Panel submenu (2045A); its lines are read from this Windows when it opens.</summary>
        ControlPanel,
        /// <summary>One Control Panel applet; Target is its shell: address.</summary>
        ControlPanelApplet,
        /// <summary>The Windows tools submenu (2046A); its lines are read from this Windows when it opens.</summary>
        WindowsTools,
        /// <summary>One administrative tool; Target is the file to open (.msc, .exe or .lnk).</summary>
        WindowsTool,
    }

    /// <summary>Hardware a page needs (2044A). The page is hidden only where Roda can tell the PC lacks it.</summary>
    [Flags]
    public enum PcPart
    {
        None = 0,
        Battery = 1,
        Touchpad = 2,
        Pen = 4,
        Touch = 8,
        WiFi = 16,
        Bluetooth = 32,
        Cellular = 64,
    }

    public sealed class SettingsPage
    {
        /// <summary>Stable id, saved in the pins (2047A): the link without "ms-settings:" for a page, a word for a
        /// category, "cp:" or "tool:" and a name for the lines read from Windows.</summary>
        public string Id { get; set; }
        public string Name { get; set; }
        /// <summary>The name in the language Roda shows.</summary>
        public string ShownName => AutoTranslate.Text(Name);
        /// <summary>ms-settings: link, shell: address or file; null for a group with no page of its own.</summary>
        public string Target { get; set; }
        public SettingsPageKind Kind { get; set; } = SettingsPageKind.WindowsSettings;
        /// <summary>Roda's own extra words for the search line (2043C), lower case.</summary>
        public string[] Words { get; set; } = Array.Empty<string>();
        public PcPart Needs { get; set; }
        /// <summary>Segoe Fluent Icons glyph, top-level categories only (2051A).</summary>
        public string Glyph { get; set; }
        public List<SettingsPage> Children { get; } = new List<SettingsPage>();
        /// <summary>Set when the list is built; null at the top level.</summary>
        public SettingsPage Parent { get; internal set; }

        public bool HasChildren => Children.Count > 0
            || Kind == SettingsPageKind.ControlPanel || Kind == SettingsPageKind.WindowsTools;

        /// <summary>True for lines that open Windows Settings (greyed while Roda is the logon shell, 2049A).</summary>
        public bool NeedsWindowsSettings
        {
            get
            {
                for (SettingsPage p = this; p != null; p = p.Parent)
                {
                    if (p.Kind == SettingsPageKind.ControlPanel || p.Kind == SettingsPageKind.ControlPanelApplet
                        || p.Kind == SettingsPageKind.WindowsTools || p.Kind == SettingsPageKind.WindowsTool)
                    {
                        return false;
                    }
                }
                return true;
            }
        }

        /// <summary>"System, Display", in the language Roda shows: where the page lives, for a search result.</summary>
        public string Path
        {
            get
            {
                var names = new List<string>();
                for (SettingsPage p = Parent; p != null; p = p.Parent) names.Insert(0, p.ShownName);
                return string.Join(", ", names);
            }
        }

        public override string ToString() => Name;
    }
}
