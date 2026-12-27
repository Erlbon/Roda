// Roda addition (8 Dec 2026, 2375B 2376C 2378B 2379A 2382C): placing programs into the menu's groups, the one-time
// re-sort, the record of hand moves, and the packing of the menu's columns. Files go only to a fresh temp folder.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.AppGrabber;
using Roda.Common;
using Xunit;

namespace Roda.AppGrabber.Tests
{
    // shares ProgramSorter.DataFolder with EditModeTests (8 Dec 2026), so the two never run at the same time
    [Collection("ProgramSorter files")]
    public class SorterTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "roda-appgrabber-tests-" + Guid.NewGuid().ToString("N"));

        public SorterTests()
        {
            Directory.CreateDirectory(_dir);
            ProgramSorter.DataFolder = _dir;
        }

        public void Dispose()
        {
            ProgramSorter.DataFolder = null;
            try { Directory.Delete(_dir, true); } catch { }
        }

        private static ApplicationInfo App(string name) =>
            new ApplicationInfo { Name = name, Path = @"C:\Start Menu\Programs\" + name + ".lnk", Target = @"C:\Programs\" + name + ".exe" };

        private static Func<ApplicationInfo, CategoryPick> Picks(Dictionary<string, string> byName) =>
            app => byName.TryGetValue(app.Name, out string list) ? FreedesktopCategories.FromList(list, "test") : null;

        [Fact]
        public void The_first_run_puts_each_program_in_its_category_and_the_rest_in_Uncategorized()
        {
            var list = new CategoryList(true);
            var apps = new[] { App("Fox"), App("Pad"), App("Zed"), new ApplicationInfo { Name = "Uninstall Fox", Path = @"C:\x\u.lnk", Target = @"C:\x\unins000.exe", IsHelper = true } };
            var picks = Picks(new Dictionary<string, string> { { "Fox", "Network;WebBrowser" }, { "Pad", "Utility;TextEditor" } });

            int added = ProgramSorter.SortAll(list, apps, picks, new Dictionary<string, string>());

            Assert.Equal(3, added);
            Assert.Contains(apps[0], list.GetCategory("Network"));
            Assert.Equal("WebBrowser", apps[0].SubCategory);
            Assert.Contains(apps[1], list.GetCategory("Utility"));
            Assert.Contains(apps[2], list.GetSpecialCategory(AppCategoryType.Uncategorized));
            Assert.DoesNotContain(list.FlatList, a => a.IsHelper);
            // the groups are made in the menu's order: Network before Utility
            var names = list.Where(c => c.Type == AppCategoryType.Standard).Select(c => c.Name).ToList();
            Assert.True(names.IndexOf("Network") < names.IndexOf("Utility"));
        }

        [Fact]
        public void A_new_program_goes_to_its_category_with_the_dot_and_only_an_unplaced_one_to_New()
        {
            var list = new CategoryList(true);
            var old = App("Old");
            ProgramSorter.SortAll(list, new[] { old }, Picks(new Dictionary<string, string> { { "Old", "Office" } }), null);
            var seen = new HashSet<string> { ProgramSorter.KeyOf(old) };

            var fresh = App("Fresh");
            var odd = App("Odd");
            int added = ProgramSorter.PlaceNew(list, new[] { old, fresh, odd }, seen,
                Picks(new Dictionary<string, string> { { "Fresh", "Graphics;Viewer" } }), null);

            Assert.Equal(2, added);
            Assert.True(fresh.IsNew);
            Assert.Contains(fresh, list.GetCategory("Graphics"));
            Assert.Contains(odd, list.GetCategory(ProgramSorter.NewGroupName));
            Assert.False(old.IsNew);

            // the first time on a PC with a list already: only noted
            Assert.Equal(0, ProgramSorter.PlaceNew(list, new[] { App("Later") }, null, Picks(new Dictionary<string, string>()), null));
        }

        // 26 Dec 2026, a VM with Ubuntu: removed Linux programs came back after a restart, and "Linux (Ubuntu)" had become "Linux (WSL)"
        [Fact]
        public void A_removed_Linux_program_leaves_the_saved_list_and_one_that_stays_knows_its_system()
        {
            ApplicationInfo Linux(string name, string arguments) =>
                new ApplicationInfo { Name = name, Path = @"C:\Start Menu\Programs\Ubuntu\" + name + ".lnk", Target = @"C:\Program Files\WSL\wslg.exe", Arguments = arguments };
            var list = new CategoryList(true);
            ApplicationInfo gedit = Linux("gedit", null), gimp = Linux("GIMP", null), windows = App("Pad");
            ProgramSorter.SortAll(list, new[] { gedit, gimp, windows }, Picks(new Dictionary<string, string>()), null);

            Assert.Equal(1, ProgramSorter.FollowInstalled(list, new[] { Linux("gedit", "-d Ubuntu --cd ~ -- gedit") }));

            Assert.Equal(new[] { gedit, windows }, list.FlatList);
            Assert.Equal("Linux (Ubuntu)", gedit.KindTag);
        }

        // 27 Dec 2026: Roda.exe, which Garrio's line starts, is still there when Garrio is removed
        [Fact]
        public void Garrio_is_a_chat_program_and_leaves_the_saved_list_when_it_is_removed()
        {
            var list = new CategoryList(true);
            var garrio = new ApplicationInfo { Name = "Garrio", Path = @"C:\Start Menu\Programs\Roda\Garrio.lnk", Target = @"C:\Roda\Desktop\Roda.exe", Arguments = "/garrio" };
            Assert.False(ProgramClassifier.IsHelper(garrio.Name, garrio.Path, garrio.Target));
            Assert.Null(ProgramFilter.ReasonFor(garrio));
            Assert.Equal("Network", ProgramClassifier.Classify(ProgramFacts.Read(garrio), null, ProgramTable.Shipped).Main);
            ProgramSorter.SortAll(list, new[] { garrio }, Picks(new Dictionary<string, string>()), null);

            Assert.Equal(0, ProgramSorter.FollowInstalled(list, new[] { garrio }));
            Assert.Equal(1, ProgramSorter.FollowInstalled(list, new ApplicationInfo[0]));
            Assert.Empty(list.FlatList);
        }

        [Fact]
        public void The_re_sort_moves_the_old_groups_and_keeps_the_users_own_groups_and_hand_moves()
        {
            var list = new CategoryList(true);
            var accessories = new Category("Accessories");
            var mine = new Category("Rescue: Repair");
            var newGroup = new Category(ProgramSorter.NewGroupName);
            list.Add(accessories);
            list.Add(mine);
            list.Add(newGroup);
            var calc = App("Calc");
            var keep = App("Keep");
            var unknown = App("Unknown");
            var handMoved = App("HandMoved");
            var brandNew = App("BrandNew");
            accessories.Add(calc);
            accessories.Add(unknown);
            accessories.Add(handMoved);
            mine.Add(keep);
            newGroup.Add(brandNew);

            var picks = Picks(new Dictionary<string, string>
            {
                { "Calc", "Utility;Calculator" }, { "Keep", "Game" }, { "HandMoved", "Office" }, { "BrandNew", "Network;Chat" }
            });
            var moves = new Dictionary<string, string> { { ProgramSorter.KeyOf(handMoved), "Accessories" } };

            ProgramSorter.ResortOnce(list, picks, moves);

            Assert.Contains(calc, list.GetCategory("Utility"));
            Assert.Equal("Calculator", calc.SubCategory);
            Assert.Contains(unknown, list.GetSpecialCategory(AppCategoryType.Uncategorized));
            Assert.Contains(keep, mine);                       // a group named by the user is left alone
            Assert.Contains(handMoved, accessories);           // a hand move is never undone
            Assert.Contains(brandNew, list.GetCategory("Network"));
            Assert.Null(list.GetCategory(ProgramSorter.NewGroupName));   // emptied old groups go
            Assert.NotNull(list.GetCategory("Accessories"));             // still holds the hand-moved one
        }

        [Fact]
        public void The_re_sort_takes_links_that_are_not_programs_out_of_the_menu()
        {
            var list = new CategoryList(true);
            var development = new Category("Development");
            list.Add(development);
            var sample = new ApplicationInfo { Name = "Sample Desktop Apps", Path = @"C:\Start Menu\Programs\Sample Desktop Apps.lnk", Target = @"C:\Kits\Shortcuts\DesktopAppsSamples.url" };
            var studio = App("Studio");
            development.Add(sample);
            development.Add(studio);

            ProgramSorter.ResortOnce(list, Picks(new Dictionary<string, string> { { "Studio", "Development;IDE" } }), null,
                app => ProgramClassifier.IsHelper(app.Name, app.Path, app.Target));

            Assert.DoesNotContain(sample, list.FlatList);
            Assert.Contains(studio, list.GetCategory("Development"));
        }

        [Fact]
        public void Hand_moves_and_the_re_sort_mark_are_kept_in_files()
        {
            var app = App("Thing");
            ProgramSorter.RecordMove(app, "My tools");
            Assert.Equal("My tools", ProgramSorter.ReadMoves()[ProgramSorter.KeyOf(app)]);
            ProgramSorter.RenameMoves("My tools", "Tools of mine");
            Assert.Equal("Tools of mine", ProgramSorter.ReadMoves()[ProgramSorter.KeyOf(app)]);

            Assert.False(ProgramSorter.IsResorted());
            ProgramSorter.MarkResorted();
            Assert.True(ProgramSorter.IsResorted());
        }

        [Fact]
        public void The_finer_category_and_the_dot_are_saved_with_the_list()
        {
            string exe = Path.Combine(_dir, "a.exe");
            File.WriteAllText(exe, "");
            var list = new CategoryList(true);
            var app = new ApplicationInfo { Name = "A", Path = exe, Target = exe, SubCategory = "Viewer", IsNew = true };
            ProgramSorter.MainGroup(list, "Graphics").Add(app);
            string file = Path.Combine(_dir, "AppConfig.xml");
            list.Serialize(file);

            var back = CategoryList.Deserialize(file).GetCategory("Graphics").Single();
            Assert.Equal("Viewer", back.SubCategory);
            Assert.True(back.IsNew);
        }

        [Fact]
        public void Columns_are_the_fewest_that_fit_and_filled_evenly_in_order()
        {
            var heights = new double[] { 100, 300, 200, 150, 250 };
            Assert.Single(ColumnPacker.Pack(heights, 2000, 5));

            var two = ColumnPacker.Pack(heights, 600, 5);
            Assert.Equal(2, two.Count);
            Assert.Equal(new[] { 0, 1, 2, 3, 4 }, two.SelectMany(c => c).ToArray());
            Assert.True(two.Max(c => c.Sum(i => heights[i])) <= 600);

            // nothing fits: as many columns as allowed
            Assert.Equal(3, ColumnPacker.Pack(heights, 50, 3).Count);
            Assert.Empty(ColumnPacker.Pack(new double[0], 500, 3));

            // 3000: a menu that asks for two columns gets two, even when one would fit
            Assert.Equal(2, ColumnPacker.Pack(heights, 2000, 5, minColumns: 2).Count);
            Assert.Single(ColumnPacker.Pack(new double[] { 100 }, 2000, 5, minColumns: 2));

            // 4220: wider before taller: a new column at half the height, or at the tallest block
            Assert.Equal(500, ColumnPacker.WideRoom(heights, 1000));
            Assert.Equal(300, ColumnPacker.WideRoom(heights, 400));
            Assert.Equal(250, ColumnPacker.WideRoom(heights, 250));
        }
    }
}
