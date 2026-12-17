// Roda addition (8 Dec 2026, 2372A 2374A 2380B 2381C): the layers of the sorting, first sure answer wins.
using System;
using System.Linq;
using Roda.AppGrabber;
using Xunit;

namespace Roda.AppGrabber.Tests
{
    public class ClassifierTests
    {
        [Theory]
        [InlineData("AudioVideo;Audio;Player;GTK;", "AudioVideo", "Player")]
        [InlineData("Audio;", "AudioVideo", "Audio")]
        [InlineData("WebBrowser", "Network", "WebBrowser")]
        [InlineData("Qt;KDE;System;FileTools;FileManager;", "System", "FileTools")]
        [InlineData("Utility;TextEditor;", "Utility", "TextEditor")]
        [InlineData("Office;", "Office", null)]
        public void A_categories_list_gives_the_first_main_and_the_first_finer(string list, string main, string finer)
        {
            CategoryPick pick = FreedesktopCategories.FromList(list, "test");
            Assert.Equal(main, pick.Main);
            Assert.Equal(finer, pick.Finer);
        }

        [Fact]
        public void Toolkits_and_unknown_names_place_nothing()
        {
            Assert.Null(FreedesktopCategories.FromList("GTK;Qt;KDE;X-Something;", "test"));
            Assert.Null(FreedesktopCategories.FromList("", "test"));
        }

        [Theory]
        [InlineData("Mozilla Firefox (x64 en-US)", "mozilla firefox")]
        [InlineData("GIMP 2.10.36", "gimp")]
        [InlineData("Notepad++ 8.6", "notepad++")]
        [InlineData("Microsoft® Word™ 2016", "microsoft word")]
        [InlineData("VLC media player", "vlc media player")]
        [InlineData("7-Zip File Manager", "7-zip file manager")]
        public void Names_are_normalised(string name, string expected) => Assert.Equal(expected, ProgramTable.Normalize(name));

        private static ProgramTable Table(string lines)
        {
            var t = new ProgramTable();
            t.AddLines(lines.Replace("|", "\t"));
            return t;
        }

        [Fact]
        public void The_table_matches_exe_store_name_and_the_longest_leading_name()
        {
            var t = Table("exe:foo.exe|Graphics;Viewer|hand\nstore:Vendor.App|Game|hand\nvisual studio|Development;IDE|hand\nvisual studio installer|Settings;PackageManager|hand\nfirefox|Network;WebBrowser|hand");
            Assert.Equal("Graphics;Viewer", t.Lookup(new[] { "Anything" }, "FOO.EXE", null));
            Assert.Equal("Game", t.Lookup(new string[0], null, "vendor.app"));
            Assert.Equal("Development;IDE", t.Lookup(new[] { "Visual Studio 2022" }, null, null));
            Assert.Equal("Settings;PackageManager", t.Lookup(new[] { "Visual Studio Installer" }, null, null));
            Assert.Equal("Network;WebBrowser", t.Lookup(new[] { "Firefox Private Browsing" }, null, null));
            Assert.Null(t.Lookup(new[] { "Firefoxen" }, null, null));
            Assert.Equal("Vendor.App", ProgramTable.StorePackageOf("Vendor.App_8wekyb3d8bbwe!App"));
        }

        [Fact]
        public void The_layers_are_tried_in_order()
        {
            var table = Table("exe:tool.exe|Office;Spreadsheet|hand\nmytool|Office;Spreadsheet|hand");
            var regs = new WindowsRegistrations();
            regs.Add(@"C:\Programs\tool.exe", "Network;WebBrowser");

            // 0. the program's own file wins over everything
            var own = new ProgramFacts { Name = "MyTool", TargetPath = @"C:\Programs\tool.exe", OwnCategories = "Graphics;RasterGraphics;" };
            Assert.Equal("Graphics", ProgramClassifier.Classify(own, regs, table).Main);
            Assert.Equal("own file", ProgramClassifier.Classify(own, regs, table).Layer);

            // 1. Windows' registration wins over the table
            var registered = new ProgramFacts { Name = "MyTool", TargetPath = @"C:\Programs\tool.exe" };
            Assert.Equal("Network", ProgramClassifier.Classify(registered, regs, table).Main);

            // 2. the table
            var known = new ProgramFacts { Name = "MyTool", TargetPath = @"C:\Other\tool.exe" };
            Assert.Equal("Office", ProgramClassifier.Classify(known, regs, table).Main);
            Assert.Equal("table", ProgramClassifier.Classify(known, regs, table).Layer);

            // 3. the words
            var described = new ProgramFacts { Name = "Zork Ultra", FileDescription = "A text editor for people", TargetPath = @"C:\z\zork.exe" };
            CategoryPick words = ProgramClassifier.Classify(described, regs, table);
            Assert.Equal("Utility", words.Main);
            Assert.Equal("TextEditor", words.Finer);
            Assert.Equal("words", words.Layer);

            // nothing places it
            Assert.Null(ProgramClassifier.Classify(new ProgramFacts { Name = "Qwxz" }, regs, table));
        }

        [Fact]
        public void Windows_own_folders_are_sure_and_rescue_is_System()
        {
            var table = new ProgramTable();
            var admin = new ProgramFacts { Name = "Odd Name", Folders = new[] { "Administrative Tools" } };
            Assert.Equal("System", ProgramClassifier.Classify(admin, null, table).Main);
            Assert.Equal("folder", ProgramClassifier.Classify(admin, null, table).Layer);

            var kits = new ProgramFacts { Name = "WinDbg (X64)", Folders = new[] { "Windows Kits", "Debugging Tools for Windows (X64)" } };
            Assert.Equal("Development", ProgramClassifier.Classify(kits, null, table).Main);

            var rescue = new ProgramFacts { Name = "Boot Rescue Kit" };
            Assert.Equal("System", ProgramClassifier.Classify(rescue, null, table).Main);
            var repair = new ProgramFacts { Name = "Startup Repair" };
            Assert.Equal("System", ProgramClassifier.Classify(repair, null, table).Main);
        }

        [Fact]
        public void File_and_link_types_give_a_sure_answer_only_when_clear()
        {
            Assert.Equal("Network;WebBrowser", WindowsRegistrations.FromFileTypes(new[] { ".htm", ".pdf" }, new[] { "http", "https" }));
            Assert.Equal("Network;Email", WindowsRegistrations.FromFileTypes(new string[0], new[] { "mailto" }));
            Assert.Equal("AudioVideo;Player", WindowsRegistrations.FromFileTypes(new[] { ".mp3", ".mkv", ".flac" }, null));
            Assert.Equal("Office;Spreadsheet", WindowsRegistrations.FromFileTypes(new[] { ".xlsx", ".ods", ".txt" }, null));
            Assert.Null(WindowsRegistrations.FromFileTypes(new[] { ".txt" }, null));
            Assert.Equal(@"C:\Program Files\A\a.exe", WindowsRegistrations.ExeOfCommand("\"C:\\Program Files\\A\\a.exe\" -osint -url \"%1\""));
            Assert.Equal(@"C:\B\b.exe", WindowsRegistrations.ExeOfCommand(@"C:\B\b.exe %1"));
        }

        [Theory]
        [InlineData("Uninstall Foo", @"C:\Start\Foo\Uninstall Foo.lnk", @"C:\Program Files\Foo\unins000.exe", true)]
        [InlineData("Foo Help", @"C:\Start\Foo\Foo Help.lnk", @"C:\Program Files\Foo\foo.chm", true)]
        [InlineData("Readme", @"C:\Start\Foo\Readme.lnk", @"C:\Program Files\Foo\readme.txt", true)]
        [InlineData("Foo on the Web", @"C:\Start\Foo\Foo on the Web.url", "", true)]
        [InlineData("Foo Licence", @"C:\Start\Foo\Foo Licence.lnk", @"C:\Program Files\Foo\licence.rtf", true)]
        [InlineData("Python 3.12 Module Docs (64-bit)", @"C:\Start\Python 3.12\Python 3.12 Module Docs (64-bit).lnk", @"C:\Python312\python.exe", true)]
        [InlineData("Sample Desktop Apps", @"C:\Start\Kits\Sample Desktop Apps.lnk", @"C:\Kits\Shortcuts\DesktopAppsSamples.url", true)]
        [InlineData("Foo Website", @"C:\Start\Foo\Foo Website.lnk", @"C:\Program Files\Foo\foo.exe", true)]
        [InlineData("WinHTTrack Website Copier", @"C:\Start\WinHTTrack\WinHTTrack Website Copier.lnk", @"C:\Program Files\WinHTTrack\WinHTTrack.exe", false)]
        [InlineData("Foo", @"C:\Start\Foo\Foo.lnk", @"C:\Program Files\Foo\foo.exe", false)]
        [InlineData("Go back to Explorer", @"C:\Start\Roda\Go back to Explorer.lnk", @"C:\Programs\Roda\Roda.exe", true)]
        [InlineData("Roda", @"C:\Start\Roda\Roda.lnk", @"C:\Programs\Roda\Roda.exe", false)]
        [InlineData("Visual Studio Installer", @"C:\Start\VS\Visual Studio Installer.lnk", @"C:\Program Files\VS\setup.exe", false)]
        [InlineData("Get Help", "appx:Microsoft.GetHelp_8wekyb3d8bbwe!App", "Microsoft.GetHelp_8wekyb3d8bbwe!App", false)]
        public void Shortcuts_that_are_not_programs_are_helpers(string name, string path, string target, bool helper) =>
            Assert.Equal(helper, ProgramClassifier.IsHelper(name, path, target));

        [Theory]
        [InlineData("Uninstall", @"C:\Start Menu\Programs\AIMP\Uninstall.lnk", "Uninstall (AIMP)")]
        [InlineData("Uninstall", @"C:\Start Menu\Programs\FileZilla FTP Client\Uninstall.lnk", "Uninstall (FileZilla FTP Client)")]
        [InlineData("Uninstall", @"C:\Start Menu\Programs\K-Lite Codec Pack\Uninstall\Uninstall.lnk", "Uninstall (K-Lite Codec Pack)")]
        [InlineData("Readme", @"C:\Start Menu\Programs\Open-Shell\Readme.lnk", "Readme (Open-Shell)")]
        [InlineData("Uninstall CPU-Z", @"C:\Start Menu\Programs\CPUID\CPU-Z\Uninstall CPU-Z.lnk", "Uninstall CPU-Z")]
        [InlineData("Uninstall", @"C:\Start Menu\Programs\Uninstall.lnk", "Uninstall")]
        [InlineData("Uninstall", null, "Uninstall")]
        public void A_helper_says_which_program_it_belongs_to(string name, string path, string expected) =>
            Assert.Equal(expected, ProgramClassifier.HelperName(name, path));

        [Fact]
        public void A_desktop_file_states_its_own_categories()
        {
            Assert.Equal("Office;WordProcessor;", ProgramFacts.CategoriesLine(new[] { "[Desktop Entry]", "Name=Foo", "Categories = Office;WordProcessor;" }));
            Assert.Null(ProgramFacts.CategoriesLine(new[] { "[Desktop Entry]", "Name=Foo" }));

            string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "roda-appgrabber-tests-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(dir);
            try
            {
                string exe = System.IO.Path.Combine(dir, "foo.exe");
                System.IO.File.WriteAllText(exe, "");
                System.IO.File.WriteAllLines(System.IO.Path.Combine(dir, "foo.desktop"), new[] { "[Desktop Entry]", "Categories=Graphics;Photography;" });
                Assert.Equal("Graphics;Photography;", ProgramFacts.ReadOwnCategories(exe));
            }
            finally
            {
                System.IO.Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void The_Start_Menu_folders_are_read_from_the_shortcuts_path()
        {
            var folders = ProgramFacts.StartMenuFolders(@"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Windows Kits\Debugging Tools\WinDbg.lnk");
            Assert.Equal(new[] { "Windows Kits", "Debugging Tools" }, folders.ToArray());
            Assert.Empty(ProgramFacts.StartMenuFolders(@"C:\Users\x\AppData\Roaming\Microsoft\Windows\Start Menu\Programs\Foo.lnk"));
        }

        // 883: a shortcut that is not advertised, or is gone, gives no Windows Installer target (and no exception)
        [Fact]
        public void A_shortcut_that_is_not_advertised_has_no_installer_target()
        {
            string missing = System.IO.Path.Combine(System.IO.Path.GetTempPath(), Guid.NewGuid().ToString("N") + ".lnk");
            Assert.Null(AppGrabberService.ResolveAdvertisedShortcut(missing));
        }
    }
}
