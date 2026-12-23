// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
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
    /// Roda's recommended programs: recommended-programs.tsv, in Spoke-Capio's program-list format
    /// (id, source, choco, categories, name, note, stamps) with a licence column, grouped under the
    /// Programs menu's columns in the menu's order.
    /// </summary>
    public static class RecommendedList
    {
        public static IReadOnlyList<ProgramEntry> Read() => Rows().Select(row =>
        {
            string Cell(int i) => i < row.Cells.Length && row.Cells[i].Trim().Length > 0 ? row.Cells[i].Trim() : null;
            string[] Several(int i) => (Cell(i) ?? "").Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
            return new ProgramEntry
            {
                Id = Cell(0),
                Source = Cell(1) ?? "winget",
                Choco = Cell(2),
                Categories = Several(3),
                Name = Cell(4),
                Note = Cell(5),
                Stamps = Several(6),
                Line = row.Line,
            };
        }).ToList();

        /// <summary>The licence column (the eighth) by the entry's <see cref="ProgramEntry.Line"/>.</summary>
        public static IReadOnlyDictionary<int, string> Licences()
        {
            var licences = new Dictionary<int, string>();
            foreach ((int line, string[] cells) in Rows())
                if (cells.Length > 7 && cells[7].Trim().Length > 0) licences[line] = cells[7].Trim();
            return licences;
        }

        /// <summary>False for freeware, proprietary and a line with no licence given: "Open source only" leaves those out.</summary>
        public static bool IsOpenSource(string licence) =>
            !string.IsNullOrEmpty(licence)
            && !licence.Equals("freeware", StringComparison.OrdinalIgnoreCase)
            && !licence.Equals("proprietary", StringComparison.OrdinalIgnoreCase);

        private static IEnumerable<(int Line, string[] Cells)> Rows()
        {
            using Stream s = typeof(RecommendedList).Assembly.GetManifestResourceStream("Roda.Programs.recommended-programs.tsv")
                ?? throw new InvalidOperationException("recommended-programs.tsv is missing from Roda.Programs.");
            using var reader = new StreamReader(s);
            string line;
            for (int number = 1; (line = reader.ReadLine()) != null; number++)
                if (line.Trim().Length > 0 && !line.TrimStart().StartsWith('#')) yield return (number, line.Split('\t'));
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
        public static string InstalledAs(ProgramEntry entry, CapioAnswer installed)
        {
            if (entry == null || installed == null) return null;
            bool Is(string source, string id, string wantedSource, string wantedId) =>
                wantedId != null && source.Equals(wantedSource, StringComparison.OrdinalIgnoreCase) && id.Equals(wantedId, StringComparison.OrdinalIgnoreCase);

            Package p = installed.Items.FirstOrDefault(i => Is(i.Source, i.Id, entry.Source, entry.Id))
                ?? installed.Items.FirstOrDefault(i => Is(i.Source, i.Id, CapioProgram.Chocolatey, entry.Choco));
            if (p != null) return p.InstalledVersion;
            HiddenProgram h = installed.Hidden.FirstOrDefault(x => Is(x.Source, x.Id, entry.Source, entry.Id));
            return h == null ? null : h.ClaimedBySource + "/" + h.ClaimedById;
        }
    }
}
