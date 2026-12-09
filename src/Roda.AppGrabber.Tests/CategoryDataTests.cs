// Roda addition (8 Dec 2026, 2372A 2373B 2377A). The category list and the table of known programs are data files built
// into Roda.AppGrabber; these tests keep them sound: every DDC number matches docs/programs-categories/freedesktop-ddc.md,
// every finer category has a main column, and every line of the table names known categories.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.AppGrabber;
using Xunit;

namespace Roda.AppGrabber.Tests
{
    public class CategoryDataTests
    {
        private static string RepoFolder()
        {
            for (var d = new DirectoryInfo(AppContext.BaseDirectory); d != null; d = d.Parent)
                if (File.Exists(Path.Combine(d.FullName, "src", "Roda.sln"))) return d.FullName;
            throw new InvalidOperationException("src/Roda.sln not found above " + AppContext.BaseDirectory);
        }

        [Fact]
        public void The_main_categories_are_freedesktops_in_the_menus_order()
        {
            var columns = FreedesktopCategories.Columns().Select(c => c.Code).ToList();
            Assert.Equal(new[] { "AudioVideo", "Development", "Education", "Game", "Graphics", "Network", "Office",
                                 "Science", "Settings", "System", "Utility", "HealthFitness" }, columns);
            Assert.Equal("AudioVideo", FreedesktopCategories.ColumnOf("Audio"));
            Assert.Equal("AudioVideo", FreedesktopCategories.ColumnOf("Video"));
        }

        [Fact]
        public void Every_category_has_an_English_name_and_the_DDC_number_of_the_docs()
        {
            string doc = File.ReadAllText(Path.Combine(RepoFolder(), "docs", "programs-categories", "freedesktop-ddc.md"));
            var ddc = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string line in doc.Split('\n'))
            {
                string[] cells = line.Split('|');
                if (cells.Length < 4) continue;
                string number = cells[2].Trim();
                if (number.Length == 0 || !char.IsDigit(number[0])) continue;
                foreach (string code in cells[1].Split(',')) ddc[code.Trim()] = number;
            }
            Assert.True(ddc.Count > 100, "the DDC table in the docs was not read");

            foreach (CategoryInfo c in FreedesktopCategories.All.Values.Where(c => c.Kind != CategoryKind.Ignore))
            {
                Assert.False(string.IsNullOrWhiteSpace(c.English), c.Code + " has no English name");
                Assert.True(ddc.TryGetValue(c.Code, out string expected), c.Code + " is not in freedesktop-ddc.md");
                Assert.Equal(expected, c.Ddc);
            }
        }

        [Fact]
        public void Every_finer_category_belongs_under_a_main_column()
        {
            foreach (CategoryInfo c in FreedesktopCategories.All.Values.Where(c => c.Kind == CategoryKind.Finer))
            {
                string column = FreedesktopCategories.ColumnOf(c.Code);
                Assert.True(column != null && FreedesktopCategories.IsColumn(column), c.Code + " has no main column");
            }
        }

        [Fact]
        public void Every_line_of_the_table_names_known_categories()
        {
            Assert.True(ProgramTable.Shipped.Count > 100);
            foreach (var line in ProgramTable.Shipped.Lines)
            {
                foreach (string code in line.Value.Split(';', StringSplitOptions.RemoveEmptyEntries))
                    Assert.True(FreedesktopCategories.Get(code) != null, $"{line.Key}: unknown category {code}");
                CategoryPick pick = FreedesktopCategories.FromList(line.Value, "table");
                Assert.True(pick != null && FreedesktopCategories.IsColumn(pick.Main), $"{line.Key}: {line.Value} gives no column");
            }
        }

        [Fact]
        public void Erlends_own_programs_are_in_the_table()
        {
            var t = ProgramTable.Shipped;
            Assert.Equal("System;FileTools;FileManager", t.Lookup(new[] { "Dossier" }, null, null));
            foreach (string name in new[] { "PhotoCraft", "WordCraft", "PdfCraft", "GridCraft", "ArtCraft", "uniTerm", "VMCreate" })
                Assert.NotNull(t.Lookup(new[] { name }, null, null));
        }
    }
}
