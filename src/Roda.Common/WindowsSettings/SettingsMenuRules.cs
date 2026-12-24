// Roda addition (7 Dec 2026, 2043C, 2044A, 2047A). Licensed under the Apache License 2.0, like the rest of this tree.
// The Settings menu's rules without WPF: which lines show on this PC, the search line's filter and the pins.

using System;
using System.Collections.Generic;
using System.Linq;
using Roda.Common.Localization;

namespace Roda.Common.WindowsSettings
{
    /// <summary>What Roda could find out about the PC's hardware (2044A). A part Roda cannot tell about is not in
    /// Known, and pages needing it stay shown.</summary>
    public readonly struct PcParts
    {
        public PcPart Known { get; }
        public PcPart Has { get; }

        public PcParts(PcPart known, PcPart has)
        {
            Known = known;
            Has = has & known;
        }

        /// <summary>Nothing known: every page shows.</summary>
        public static PcParts Unknown => new PcParts(PcPart.None, PcPart.None);

        /// <summary>The last reading of the PC's parts, made in the background by the Settings menu; Unknown until it
        /// has been read. The searches (881) use it too, so a Battery page is not offered on a PC without one.</summary>
        public static PcParts Last { get; set; } = Unknown;

        /// <summary>False only where Roda knows the PC lacks a part the page needs.</summary>
        public bool Shows(SettingsPage page)
        {
            if (page == null) return false;
            PcPart missing = page.Needs & Known & ~Has;
            return missing == PcPart.None;
        }
    }

    public sealed class SettingsSearchHit
    {
        public SettingsPage Page { get; set; }
        /// <summary>0: the name starts with the text; 1: a word of the name does; 2: the name holds it; 3: an extra word
        /// or a parent's name matches.</summary>
        public int Rank { get; set; }
    }

    /// <summary>Who a row or box of the Settings menu is for, as marked in its Edit mode.</summary>
    public enum RowLevel { User, Expert, None }

    public static class SettingsMenuRules
    {
        /// <summary>The id of the Classic box, which holds Control Panel and Windows tools.</summary>
        public const string ClassicId = "classic";

        public static RowLevel LevelOf(string[] expert, string[] never, string id) =>
            IsListed(never, id) ? RowLevel.None : IsListed(expert, id) ? RowLevel.Expert : RowLevel.User;

        /// <summary>Where a click on a row's toggle goes: User, Expert, None and round again.</summary>
        public static RowLevel Next(RowLevel level) => (RowLevel)(((int)level + 1) % 3);

        public static (string[] Expert, string[] Never) SetLevel(string[] expert, string[] never, string id, RowLevel level)
        {
            string[] With(string[] ids, bool listed) => IsListed(ids, id) == listed ? ids ?? Array.Empty<string>() : Toggle(ids, id);
            return (With(expert, level == RowLevel.Expert), With(never, level == RowLevel.None));
        }

        public static bool IsShown(RowLevel level, bool expertView) =>
            level == RowLevel.User || (level == RowLevel.Expert && expertView);

        /// <summary>A page marked None, itself or through a row or box above it.</summary>
        private static bool NeverShown(SettingsPage page, string[] never)
        {
            for (SettingsPage p = page; p != null; p = p.Parent)
            {
                if (IsListed(never, p.Id)) return true;
                if ((p.Kind == SettingsPageKind.ControlPanel || p.Kind == SettingsPageKind.WindowsTools) && IsListed(never, ClassicId)) return true;
            }
            return false;
        }

        /// <summary>The lines of a submenu that show on this PC: hidden pages and groups left with nothing are left out.</summary>
        public static IEnumerable<SettingsPage> Visible(IEnumerable<SettingsPage> pages, PcParts parts)
        {
            foreach (SettingsPage p in pages)
            {
                if (!parts.Shows(p)) continue;
                if (p.Kind == SettingsPageKind.Group && p.Children.Count > 0 && !Visible(p.Children, parts).Any()) continue;
                yield return p;
            }
        }

        /// <summary>3002A: the categories that get a box of their own: every top-level page that has pages under it, in Windows'
        /// order. Home (only a link), Control Panel and Windows tools (the Classic box, 3082B) are not among them.</summary>
        public static IEnumerable<SettingsPage> BoxCategories(IEnumerable<SettingsPage> roots, PcParts parts) =>
            Visible(roots, parts).Where(p => p.Kind != SettingsPageKind.ControlPanel && p.Kind != SettingsPageKind.WindowsTools && p.Children.Count > 0);

        /// <summary>3080A: a category that has a page of its own besides its pages gets "Overview" as its first line.</summary>
        public static bool HasOverview(SettingsPage category) =>
            category.Kind == SettingsPageKind.WindowsSettings && category.Target != null && category.Children.Count > 0;

        // ---- folded (3085B) and hidden boxes ----

        public static bool IsListed(string[] ids, string id) =>
            (ids ?? Array.Empty<string>()).Contains(id, StringComparer.OrdinalIgnoreCase);

        public static string[] Toggle(string[] ids, string id) =>
            IsListed(ids, id)
                ? ids.Where(f => !string.Equals(f, id, StringComparison.OrdinalIgnoreCase)).ToArray()
                : (ids ?? Array.Empty<string>()).Concat(new[] { id }).ToArray();

        /// <summary>The fewest and the most columns for the chosen number; anything but 1-4 is Auto: two, up to four
        /// when the screen's height needs them.</summary>
        public static (int Least, int Most) ColumnRange(int chosen) => chosen >= 1 && chosen <= 4 ? (chosen, chosen) : (2, 4);

        /// <summary>
        /// The search line's filter (2043C): every page that opens something, by its name (in English and as the menu shows
        /// it) and by Roda's extra words; every word typed must match. Best first: names that start with the text, then a word of the name, then the
        /// name anywhere, then the extra words and the parents' names. Groups are left out (they open nothing).
        /// </summary>
        public static List<SettingsSearchHit> Search(IEnumerable<SettingsPage> roots, string text, PcParts parts, int max = 40, string[] never = null)
        {
            var hits = new List<SettingsSearchHit>();
            string query = (text ?? "").Trim();
            if (query.Length == 0) return hits;
            string[] terms = query.ToLowerInvariant().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach (SettingsPage page in Shown(roots, parts))
            {
                if (page.Kind == SettingsPageKind.Group || NeverShown(page, never)) continue;
                int worst = -1;
                foreach (string term in terms)
                {
                    int r = RankOf(page, term);
                    if (r < 0) { worst = -1; break; }
                    worst = Math.Max(worst, r);
                }
                if (worst < 0) continue;
                // one link, one line (a page reached two ways shows once)
                if (!seen.Add(page.Target ?? page.Id)) continue;
                hits.Add(new SettingsSearchHit { Page = page, Rank = worst });
            }
            return hits
                .Select((h, i) => (h, i))
                .OrderBy(x => x.h.Rank)
                .ThenBy(x => AutoTranslate.Text(x.h.Page.Name).Length)
                .ThenBy(x => x.i)
                .Select(x => x.h)
                .Take(max)
                .ToList();
        }

        /// <summary>881: what the Programs search and the search box offer: the Windows Settings pages (ms-settings: links)
        /// the Settings menu's search would find, best first. Control Panel applets and Windows tools are left out: they
        /// are read from Windows only when the Settings menu has been opened, so the answer would depend on that.</summary>
        public static List<SettingsPage> SearchLinks(IEnumerable<SettingsPage> roots, string text, PcParts parts, int max) =>
            Search(roots, text, parts, int.MaxValue)
                .Select(h => h.Page)
                .Where(p => p.Kind == SettingsPageKind.WindowsSettings && p.Target != null)
                .Take(max)
                .ToList();

        private static IEnumerable<SettingsPage> Shown(IEnumerable<SettingsPage> pages, PcParts parts)
        {
            foreach (SettingsPage p in pages)
            {
                if (!parts.Shows(p)) continue;
                yield return p;
                foreach (SettingsPage c in Shown(p.Children, parts)) yield return c;
            }
        }

        private static int RankOf(SettingsPage page, string term)
        {
            int name = NameRank(page, term);
            if (name < 3) return name;
            if (page.Words.Any(w => w.Contains(term))) return 3;
            for (SettingsPage p = page.Parent; p != null; p = p.Parent)
            {
                if (NameRank(p, term) < 3) return 3;
            }
            return -1;
        }

        /// <summary>The better of the English name and the one on the screen; 3 when neither holds the text.</summary>
        private static int NameRank(SettingsPage page, string term) =>
            Math.Min(NameRank(page.Name, term), NameRank(AutoTranslate.Text(page.Name), term));

        private static int NameRank(string name, string term)
        {
            name = name.ToLowerInvariant();
            if (name.StartsWith(term, StringComparison.Ordinal)) return 0;
            if (name.Split(' ', '&', '-', ',', '(').Any(w => w.StartsWith(term, StringComparison.Ordinal))) return 1;
            return name.Contains(term) ? 2 : 3;
        }

        // ---- pins (2047A) ----

        /// <summary>Adds the id at the end of the pins; nothing changes when it is pinned already.</summary>
        public static string[] Pin(string[] pins, string id)
        {
            pins = pins ?? Array.Empty<string>();
            if (string.IsNullOrEmpty(id) || pins.Contains(id, StringComparer.OrdinalIgnoreCase)) return pins;
            return pins.Concat(new[] { id }).ToArray();
        }

        public static string[] Unpin(string[] pins, string id) =>
            (pins ?? Array.Empty<string>()).Where(p => !string.Equals(p, id, StringComparison.OrdinalIgnoreCase)).ToArray();

        public static bool IsPinned(string[] pins, string id) =>
            (pins ?? Array.Empty<string>()).Contains(id, StringComparer.OrdinalIgnoreCase);

        /// <summary>Moves a pin before another (drag to order); beforeId null or unknown puts it last.</summary>
        public static string[] MoveBefore(string[] pins, string id, string beforeId)
        {
            var list = (pins ?? Array.Empty<string>()).ToList();
            int from = list.FindIndex(p => string.Equals(p, id, StringComparison.OrdinalIgnoreCase));
            if (from < 0 || string.Equals(id, beforeId, StringComparison.OrdinalIgnoreCase)) return pins;
            string moved = list[from];
            list.RemoveAt(from);
            int to = beforeId == null ? -1 : list.FindIndex(p => string.Equals(p, beforeId, StringComparison.OrdinalIgnoreCase));
            if (to < 0) list.Add(moved); else list.Insert(to, moved);
            return list.ToArray();
        }

        /// <summary>A pin dragged onto another pinned line: before it, or after it when let go on its lower half.</summary>
        public static string[] DropPin(string[] pins, string draggedId, string targetId, bool lowerHalf)
        {
            pins = pins ?? Array.Empty<string>();
            if (string.Equals(draggedId, targetId, StringComparison.OrdinalIgnoreCase)) return pins;
            if (!lowerHalf) return MoveBefore(pins, draggedId, targetId);
            var rest = pins.Where(p => !string.Equals(p, draggedId, StringComparison.OrdinalIgnoreCase)).ToList();
            int i = rest.FindIndex(p => string.Equals(p, targetId, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return pins;
            return MoveBefore(pins, draggedId, i + 1 < rest.Count ? rest[i + 1] : null);
        }

        /// <summary>The pinned lines in pin order; ids that no longer resolve (an applet this Windows lost) are skipped.</summary>
        public static List<SettingsPage> PinnedPages(string[] pins, Func<string, SettingsPage> resolve, PcParts parts)
        {
            var list = new List<SettingsPage>();
            foreach (string id in pins ?? Array.Empty<string>())
            {
                SettingsPage p = resolve(id);
                if (p != null && parts.Shows(p) && !list.Contains(p)) list.Add(p);
            }
            return list;
        }
    }
}
