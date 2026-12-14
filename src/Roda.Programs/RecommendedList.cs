// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Capio.Engine.Managers;
using Capio.Engine.Managers.Chocolatey;
using Capio.Engine.Operations;
using Capio.Engine.Packages;
using Roda.AppGrabber;

namespace Roda.Programs
{
    /// <summary>One heading of the "Install programs" window and its programs.</summary>
    public sealed class RecommendedGroup
    {
        /// <summary>The Programs menu column (freedesktop main category), e.g. "Network".</summary>
        public string Column { get; init; }
        public string Heading { get; init; }
        public IReadOnlyList<ProgramEntry> Entries { get; init; }
    }

    /// <summary>
    /// Roda's recommended programs: recommended-programs.tsv, in Spoke-Capio's program-list format, grouped under the
    /// Programs menu's columns in the menu's order.
    /// </summary>
    public static class RecommendedList
    {
        public static IReadOnlyList<ProgramEntry> Read() => ProgramList.Parse(Lines());

        /// <summary>The licence column (the eighth; Spoke-Capio's reader ignores it) by the entry's <see cref="ProgramEntry.Line"/>.</summary>
        public static IReadOnlyDictionary<int, string> Licences()
        {
            var licences = new Dictionary<int, string>();
            List<string> lines = Lines();
            for (int i = 0; i < lines.Count; i++)
            {
                if (lines[i].Trim().Length == 0 || lines[i].TrimStart().StartsWith('#')) continue;
                string[] cells = lines[i].Split('\t');
                if (cells.Length > 7 && cells[7].Trim().Length > 0) licences[i + 1] = cells[7].Trim();
            }
            return licences;
        }

        /// <summary>False for freeware, proprietary and a line with no licence given: "Open source only" leaves those out.</summary>
        public static bool IsOpenSource(string licence) =>
            !string.IsNullOrEmpty(licence)
            && !licence.Equals("freeware", StringComparison.OrdinalIgnoreCase)
            && !licence.Equals("proprietary", StringComparison.OrdinalIgnoreCase);

        private static List<string> Lines()
        {
            using Stream s = typeof(RecommendedList).Assembly.GetManifestResourceStream("Roda.Programs.recommended-programs.tsv")
                ?? throw new InvalidOperationException("recommended-programs.tsv is missing from Roda.Programs.");
            using var reader = new StreamReader(s);
            var lines = new List<string>();
            string line;
            while ((line = reader.ReadLine()) != null) lines.Add(line);
            return lines;
        }

        /// <summary>By the column of each program's first category; unknown categories go under "Other" at the end.</summary>
        public static IReadOnlyList<RecommendedGroup> Group(IEnumerable<ProgramEntry> entries)
        {
            List<CategoryInfo> columns = FreedesktopCategories.Columns().ToList();
            int Order(string column)
            {
                int i = columns.FindIndex(c => string.Equals(c.Code, column, StringComparison.OrdinalIgnoreCase));
                return i < 0 ? int.MaxValue : i;
            }

            return entries
                .GroupBy(e => FreedesktopCategories.ColumnOf(e.Categories.FirstOrDefault()) ?? "", StringComparer.OrdinalIgnoreCase)
                .OrderBy(g => Order(g.Key))
                .Select(g => new RecommendedGroup
                {
                    Column = g.Key,
                    Heading = g.Key.Length == 0 ? ProgramsText.L("Other") : FreedesktopCategories.DisplayName(g.Key),
                    Entries = g.OrderBy(e => e.Name ?? e.Id ?? e.Choco, StringComparer.CurrentCultureIgnoreCase).ToList(),
                })
                .ToList();
        }

        /// <summary>
        /// The installed program that stands for this entry: its winget package, its Chocolatey package, or (when
        /// Chocolatey installed the program the winget id names) that Chocolatey package. Null when none is installed.
        /// </summary>
        public static string InstalledAs(ProgramEntry entry, ScanResult<InstalledPackage> installed)
        {
            if (entry == null || installed == null) return null;
            bool Is(PackageKey key, string source, string id) =>
                id != null && key.Source.Equals(source, StringComparison.OrdinalIgnoreCase) && key.Id.Equals(id, StringComparison.OrdinalIgnoreCase);

            InstalledPackage p = installed.Items.FirstOrDefault(i => Is(i.Key, entry.Source, entry.Id))
                ?? installed.Items.FirstOrDefault(i => Is(i.Key, ChocolateyManager.SourceName, entry.Choco));
            if (p != null) return p.InstalledVersion;
            HiddenProgram h = installed.Hidden.FirstOrDefault(x => Is(x.Key, entry.Source, entry.Id));
            return h == null ? null : h.ClaimedBy.Source + "/" + h.ClaimedBy.Id;
        }
    }
}
