// Roda addition (new file, 26 Dec 2026, card 2596A). Licensed under the Apache License 2.0.
// The two rules the Programs menu and the program panel share: which programs there are, once each, and which of them a
// typed search finds.

using System;
using System.Collections.Generic;
using System.Linq;
using Roda.Common;

namespace Roda.AppGrabber
{
    public static class ProgramList
    {
        /// <summary>Every program there is, once: the menu's own entries, then the installed programs it has none of.
        /// What <paramref name="leftOut"/> names is not a program of its own and is left out.</summary>
        public static List<ApplicationInfo> Every(CategoryList categories, IEnumerable<ApplicationInfo> installed, ISet<string> leftOut)
        {
            var seen = new HashSet<string>(leftOut, StringComparer.Ordinal);
            return categories
                .Where(c => c.Type == AppCategoryType.Uncategorized || c.Type == AppCategoryType.Standard && c.ShowInMenu)
                .SelectMany(c => c)
                .Concat(installed.Where(a => !a.IsHelper))
                .Where(a => seen.Add(ProgramSorter.KeyOf(a)))
                .ToList();
        }

        /// <summary>Not hidden in the menu's edit mode, nor by a hidden group or heading.</summary>
        public static bool IsShown(ApplicationInfo app) =>
            !app.IsHidden && (app.Category == null || !app.Category.IsHidden && !app.Category.HidesByHeading(app));

        /// <summary>The programs whose name has a word that each typed word starts (card 879), the ones that start with
        /// what was typed first, then the most started (card 878), then A to Z. The menu's own entries are looked in
        /// first so a program is found as the menu names it.</summary>
        public static List<ApplicationInfo> Find(CategoryList categories, IEnumerable<ApplicationInfo> findable, string query, int max)
        {
            query = (query ?? "").Trim();
            string[] words = query.Split((char[])null, StringSplitOptions.RemoveEmptyEntries);
            if (words.Length == 0) return new List<ApplicationInfo>();
            var entries = categories
                .Where(c => c.Type == AppCategoryType.Standard || c.Type == AppCategoryType.Uncategorized)
                .SelectMany(c => c);
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            return entries.Concat(findable)
                .Where(a => NameMatch.EachWordStartsAWord(a?.Name, words))
                .Where(a => seen.Add(a.Name + "|" + (a.Target ?? a.Path)))
                .OrderBy(a => a.IsHelper ? 1 : 0)
                .ThenBy(a => a.Name.StartsWith(query, StringComparison.CurrentCultureIgnoreCase) ? 0 : 1)
                .ThenByDescending(LaunchCounts.Count)
                .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                .Take(max)
                .ToList();
        }
    }
}
