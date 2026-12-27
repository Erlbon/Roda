// Roda addition (8 Dec 2026, 2383A-2389A): the Programs menu's edit mode: what is hidden and how it is saved, the
// "often removed" list, finding a program's uninstall entry, and the finer categories of "Change category". Files go
// only to a fresh temp folder; the paths in the uninstall tests are never touched on disk.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.AppGrabber;
using Xunit;

namespace Roda.AppGrabber.Tests
{
    // shares ProgramSorter.DataFolder with SorterTests, so the two never run at the same time
    [Collection("ProgramSorter files")]
    public class EditModeTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "roda-appgrabber-tests-" + Guid.NewGuid().ToString("N"));

        public EditModeTests()
        {
            Directory.CreateDirectory(_dir);
            ProgramSorter.DataFolder = _dir;
        }

        public void Dispose()
        {
            ProgramSorter.DataFolder = null;
            try { Directory.Delete(_dir, true); } catch { }
        }

        private static ApplicationInfo Store(string name, string aumid) =>
            new ApplicationInfo { Name = name, Path = "appx:" + aumid, Target = aumid, AllowRunAsAdmin = false };

        private static ApplicationInfo App(string name, string target) =>
            new ApplicationInfo { Name = name, Path = @"C:\Start Menu\Programs\" + name + ".lnk", Target = target };

        [Fact]
        public void Hidden_programs_groups_and_finer_categories_are_saved_and_read_back()
        {
            var list = new CategoryList(true);
            var net = new Category("Network", true) { IsHidden = true };
            net.HiddenFiner.Add("WebBrowser");
            net.HiddenFiner.Add("Chat");
            list.Add(net);
            var office = new Category("Office", true);
            list.Add(office);
            office.Add(Store("Pad", "Pad.Pad_abc!App"));
            var hiddenOne = Store("Fox", "Fox.Fox_abc!App");
            hiddenOne.IsHidden = true;
            hiddenOne.SubCategory = "WebBrowser";
            net.Add(hiddenOne);

            string file = Path.Combine(_dir, "AppConfig.xml");
            list.Serialize(file);
            CategoryList back = CategoryList.Deserialize(file);

            Category net2 = back.GetCategory("Network");
            Assert.True(net2.IsHidden);
            Assert.Equal(new[] { "Chat", "WebBrowser" }, net2.HiddenFiner.OrderBy(x => x));
            Assert.True(net2.Single().IsHidden);
            Assert.Equal("WebBrowser", net2.Single().SubCategory);
            Category office2 = back.GetCategory("Office");
            Assert.False(office2.IsHidden);
            Assert.Empty(office2.HiddenFiner);
            Assert.False(office2.Single().IsHidden);
        }

        [Fact]
        public void A_heading_hides_the_programs_under_it_including_later_ones()
        {
            var list = new CategoryList(true);
            var cat = new Category("Network", true);
            list.Add(cat);
            var browser = App("Fox", @"C:\Programs\Fox\fox.exe");
            browser.SubCategory = "WebBrowser";
            var chat = App("Talk", @"C:\Programs\Talk\talk.exe");
            chat.SubCategory = "Chat";
            cat.Add(browser);
            cat.Add(chat);

            cat.HiddenFiner.Add("webbrowser");   // case ignored
            Assert.True(cat.HidesByHeading(browser));
            Assert.False(cat.HidesByHeading(chat));

            cat.IsHidden = true;
            var later = App("Later", @"C:\Programs\Later\later.exe");
            cat.Add(later);
            Assert.True(cat.HidesByHeading(later));
            Assert.False(later.IsHidden);          // its own tick is untouched
            later.IsGroupHidden = cat.HidesByHeading(later);
            Assert.False(later.IsShownInMenu);
        }

        [Fact]
        public void A_drag_into_Uncategorized_is_recorded_and_kept_there()
        {
            var list = new CategoryList(true);
            var app = App("Zed", @"C:\Programs\Zed\zed.exe");
            ProgramSorter.RecordMove(app, "Uncategorized");
            var picks = new Func<ApplicationInfo, CategoryPick>(a => FreedesktopCategories.FromList("Development;IDE", "test"));
            ProgramSorter.SortAll(list, new[] { app }, picks, ProgramSorter.ReadMoves());
            Assert.Same(list.GetSpecialCategory(AppCategoryType.Uncategorized), app.Category);
            Assert.DoesNotContain(list, c => c.Type == AppCategoryType.Standard && c.Name == "Uncategorized");
        }

        [Fact]
        public void The_shipped_often_removed_list_keeps_Win11Debloats_notice_and_matches_by_package_name()
        {
            string text = FreedesktopCategories.ReadResource("often-removed.tsv");
            Assert.Contains("MIT License", text);
            Assert.Contains("Copyright (c) 2020 Raphire", text);
            Assert.Contains("Permission is hereby granted, free of charge", text);

            OftenRemoved list = OftenRemoved.Shipped;
            Assert.True(list.Count > 50);
            Assert.True(list.Matches(Store("Solitaire", "Microsoft.MicrosoftSolitaireCollection_8wekyb3d8bbwe!App")));
            Assert.True(list.Matches(Store("Candy", "king.com.CandyCrushSaga_kgqvnymyfvs32!App")));
            Assert.False(list.Matches(Store("Calculator", "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App")));   // only offered by Win11Debloat
            Assert.False(list.Matches(Store("Terminal", "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App")));
            Assert.True(list.Matches(App("Skype", @"C:\Programs\Skype\Skype.exe")));
            Assert.False(list.Matches(App("Skyper", @"C:\Programs\Skyper\Skyper.exe")));
        }

        [Fact]
        public void A_package_name_comes_from_the_store_apps_id()
        {
            Assert.Equal("Microsoft.BingNews", OftenRemoved.PackageNameOf("Microsoft.BingNews_8wekyb3d8bbwe!App"));
            Assert.Null(OftenRemoved.PackageNameOf(@"C:\x\y.exe"));
            Assert.Null(OftenRemoved.PackageNameOf(""));
            // a made-up app of Windows' own, with a resource part in its package's name, and another app whose name begins the same
            Assert.True(ProgramUninstaller.IsPackageOf("Made.Up_1.2.3.4_neutral_neutral_abc123", "Made.Up_abc123!App"));
            Assert.True(ProgramUninstaller.IsPackageOf("Made.Up_1.2.3.4_x64__abc123", "Made.Up_abc123!App"));
            Assert.False(ProgramUninstaller.IsPackageOf("Made.Up.Too_1.2.3.4_x64__abc123", "Made.Up_abc123!App"));
        }

        private static readonly List<UninstallEntry> Entries = new List<UninstallEntry>
        {
            new UninstallEntry { KeyName = "Git_is1", DisplayName = "Git", Publisher = "The Git Development Community",
                                 UninstallString = "\"C:\\Programs\\Git\\unins000.exe\"", InstallLocation = "C:\\Programs\\Git\\" },
            new UninstallEntry { KeyName = "O365", DisplayName = "Microsoft 365 Apps for enterprise - en-us", Publisher = "Microsoft Corporation",
                                 UninstallString = "\"C:\\Programs\\Common\\OfficeClickToRun.exe\" scenario=install", InstallLocation = "C:\\Programs\\Microsoft Office" },
            new UninstallEntry { KeyName = "{11111111-2222-3333-4444-555555555555}", DisplayName = "Pad Editor", Publisher = "Pad Ltd",
                                 UninstallString = "MsiExec.exe /X{11111111-2222-3333-4444-555555555555}", IsMsi = true,
                                 DisplayIcon = "C:\\Programs\\Pad\\pad.exe,0" },
            new UninstallEntry { KeyName = "Lone", DisplayName = "Lone Tool", Publisher = "Lone", UninstallString = "C:\\Programs\\Lone\\remove.exe" },
        };

        [Fact]
        public void A_program_is_matched_to_its_entry_by_name_or_by_folder()
        {
            var bash = App("Git Bash", @"C:\Programs\Git\git-bash.exe");
            var cmd = App("Git CMD", @"C:\Programs\Git\git-cmd.exe");
            var pad = App("Pad", @"C:\Programs\Pad\pad.exe");
            var lone = App("Lone Tool", @"C:\Elsewhere\lone.exe");
            var stray = App("Stray", @"C:\Nowhere\stray.exe");
            var all = new[] { bash, cmd, pad, lone, stray };

            UninstallMatch m = UninstallFinder.Find(bash, Entries, all);
            Assert.Equal("Git", m.Entry.DisplayName);
            Assert.False(m.IsPartOfPackage);   // "Git Bash" and "Git" share a word: Git's own entry

            Assert.Equal("Pad Editor", UninstallFinder.Find(pad, Entries, all).Entry.DisplayName);   // the icon's folder
            Assert.Equal("Lone Tool", UninstallFinder.Find(lone, Entries, all).Entry.DisplayName);   // by name
            Assert.Null(UninstallFinder.Find(stray, Entries, all));
            Assert.Null(UninstallFinder.Find(Store("Fox", "Fox.Fox_abc!App"), Entries, all));
        }

        [Fact]
        public void A_program_inside_a_larger_package_is_said_so()
        {
            var lync = App("Skype for Business", @"C:\Programs\Microsoft Office\root\Office16\lync.exe");
            var word = App("Word", @"C:\Programs\Microsoft Office\root\Office16\WINWORD.EXE");
            var excel = App("Excel", @"C:\Programs\Microsoft Office\root\Office16\EXCEL.EXE");
            UninstallMatch m = UninstallFinder.Find(lync, Entries, new[] { lync, word, excel });
            Assert.True(m.IsPartOfPackage);
            Assert.Equal("Microsoft 365 Apps for enterprise - en-us", m.Entry.DisplayName);
            Assert.Equal(new[] { "Excel", "Word" }, m.OtherPrograms);

            // alone in its folder, it is the program's own entry after all
            Assert.False(UninstallFinder.Find(lync, Entries, new[] { lync }).IsPartOfPackage);
        }

        [Fact]
        public void Uninstall_commands_are_split_and_product_codes_found()
        {
            Assert.Equal(("C:\\Programs\\Git\\unins000.exe", ""), UninstallFinder.SplitCommand("\"C:\\Programs\\Git\\unins000.exe\""));
            Assert.Equal(("C:\\Program Files\\Lone\\remove.exe", "/S /x"),
                UninstallFinder.SplitCommand("C:\\Program Files\\Lone\\remove.exe /S /x", f => f == "C:\\Program Files\\Lone\\remove.exe"));
            Assert.Equal(("MsiExec.exe", "/X{1}"), UninstallFinder.SplitCommand("MsiExec.exe /X{1}", f => false));
            Assert.Equal(("rundll32", "x.dll,Remove"), UninstallFinder.SplitCommand("rundll32 x.dll,Remove", f => false));

            Assert.Equal("{11111111-2222-3333-4444-555555555555}", UninstallFinder.ProductCodeOf(Entries[2]));
            Assert.Equal("{11111111-2222-3333-4444-555555555555}",
                UninstallFinder.ProductCodeOf(new UninstallEntry { KeyName = "Pad", UninstallString = "MsiExec.exe /I{11111111-2222-3333-4444-555555555555}" }));
            Assert.Null(UninstallFinder.ProductCodeOf(Entries[0]));
        }

        [Fact]
        public void Registry_paths_lose_quotes_and_icon_numbers()
        {
            Assert.Equal("C:\\Programs\\Pad\\pad.exe", UninstallFinder.CleanPath("\"C:\\Programs\\Pad\\pad.exe\",0"));
            Assert.Equal("C:\\Programs\\Pad\\pad.exe", UninstallFinder.CleanPath("C:\\Programs\\Pad\\pad.exe,-101"));
            Assert.Null(UninstallFinder.CleanPath("  "));
            Assert.True(UninstallFinder.IsTooBroad(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)));
            Assert.True(UninstallFinder.IsTooBroad("C:\\"));
            Assert.False(UninstallFinder.IsTooBroad("C:\\Programs\\Pad"));
        }

        [Fact]
        public void Names_are_related_when_they_share_a_real_word()
        {
            Assert.True(UninstallFinder.NamesRelated("Git Bash", "Git"));
            Assert.True(UninstallFinder.NamesRelated("Mozilla Firefox", "Mozilla Firefox (x64 en-US)"));
            Assert.False(UninstallFinder.NamesRelated("Skype for Business", "Microsoft 365 Apps for enterprise - en-us"));
            Assert.False(UninstallFinder.NamesRelated("Word", "Microsoft Office Professional Plus 2019"));
        }

        [Fact]
        public void Change_category_lists_the_finer_categories_of_each_column()
        {
            var finer = FreedesktopCategories.FinerOf("Network").Select(c => c.Code).ToList();
            Assert.Contains("WebBrowser", finer);
            Assert.DoesNotContain("Network", finer);
            var av = FreedesktopCategories.FinerOf("AudioVideo").Select(c => c.Code).ToList();
            Assert.Contains("Audio", av);
            Assert.Contains("Video", av);
            Assert.DoesNotContain(FreedesktopCategories.FinerOf("Network"), c => c.Kind == CategoryKind.Ignore);
        }

        // 26 Dec 2026: the program panel no longer shows pins; a config that has them still loads, and the program stays in its group
        [Fact]
        public void A_saved_config_with_pins_still_loads_and_the_pinned_program_stays_in_its_group()
        {
            var list = new CategoryList(true);
            var system = new Category("System", true);
            list.Add(system);
            system.Add(App("File Explorer", @"C:\Windows\explorer.exe"));
            list.GetSpecialCategory(AppCategoryType.QuickLaunch).Add(App("File Explorer", @"C:\Windows\explorer.exe"));
            string file = Path.Combine(_dir, "AppConfig.xml");
            list.Serialize(file);

            CategoryList back = CategoryList.Deserialize(file);

            Assert.Equal("File Explorer", back.GetCategory("System").Single().Name);
            Assert.Equal("File Explorer", back.GetSpecialCategory(AppCategoryType.QuickLaunch).Single().Name);
        }
    }
}
