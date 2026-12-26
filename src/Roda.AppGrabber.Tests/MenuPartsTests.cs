// Roda addition (11 Dec 2026): what the Programs menu leaves out (ProgramFilter) and what it shows on top (TopPrograms).
// Files go only to a fresh temp folder; the paths are never touched on disk.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Roda.AppGrabber;
using Xunit;

namespace Roda.AppGrabber.Tests
{
    [Collection("ProgramSorter files")]
    public class MenuPartsTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "roda-appgrabber-tests-" + Guid.NewGuid().ToString("N"));

        public MenuPartsTests()
        {
            Directory.CreateDirectory(_dir);
            ProgramSorter.DataFolder = _dir;
        }

        public void Dispose()
        {
            ProgramSorter.DataFolder = null;
            try { Directory.Delete(_dir, true); } catch { }
        }

        private static ApplicationInfo App(string name, string target, string arguments = "", string folder = "") => new ApplicationInfo
        {
            Name = name,
            Path = @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\" + (folder == "" ? "" : folder + @"\") + name + ".lnk",
            Target = target,
            Arguments = arguments
        };

        private static readonly HashSet<string> None = new HashSet<string>();

        [Theory]
        [InlineData(@"C:\Windows\notepad.exe", @"C:\Program Files\Foo\copying", ProgramFilter.TextFile)]
        [InlineData(@"C:\Windows\notepad.exe", "", null)]
        [InlineData(@"C:\Windows\System32\rundll32.exe", "\"C:\\x.ax\",OpenConfiguration", ProgramFilter.Panel)]
        [InlineData(@"C:\WINDOWS\system32\net.exe", "start foo-server", ProgramFilter.Command)]
        [InlineData(@"C:\Program Files\Paint.NET\paintdotnet.exe", "", null)]
        [InlineData(@"%windir%\system32\cmd.exe", "/k vcvars64.bat", null)]
        [InlineData(@"C:\Program Files\Foo\foo.exe", "-big", null)]
        public void What_is_not_a_program_has_a_reason(string target, string arguments, string reason) =>
            Assert.Equal(reason, ProgramFilter.ReasonFor(App("Foo", target, arguments)));

        [Fact]
        public void The_same_program_listed_twice_is_shown_once()
        {
            var vlc = App("VLC media player", @"C:\VLC\vlc.exe", "", "VideoLAN");
            var skinned = App("VLC media player skinned", @"C:\vlc\VLC.exe", "-Iskins", "VideoLAN");
            var other = App("Other", @"C:\Other\other.exe");
            var found = ProgramFilter.Find(new[] { skinned, vlc, other }, None);
            Assert.Equal(new[] { ProgramSorter.KeyOf(skinned) }, found.Keys);
            Assert.Equal(ProgramFilter.Duplicate, found.Values.Single());
        }

        [Fact]
        public void Programs_run_by_the_same_host_are_not_the_same_program()
        {
            var found = ProgramFilter.Find(new[]
            {
                App("IDLE", @"C:\Python312\pythonw.exe", "idle.pyw"), App("Viewer", @"C:\Python312\pythonw.exe", "view.pyw"),
                App("Hyper-V Manager", @"C:\Windows\System32\mmc.exe", "virtmgmt.msc"), App("Policy", @"C:\Windows\System32\mmc.exe", "gpedit.msc"),
                App("Notes", @"C:\Roda\Roda.exe", "/web-app \"https://notes.puter.com/\" \"Notes\""), App("Chess", @"C:\Roda\Roda.exe", "/web-app \"https://chess.example/\" \"Chess\"")   // 3910C
            }, None);
            Assert.Empty(found);
        }

        [Fact]
        public void What_the_user_put_back_stays_in()
        {
            var text = App("history", @"C:\Windows\notepad.exe", @"C:\x\history.txt");
            Assert.Single(ProgramFilter.Find(new[] { text }, None));
            Assert.Empty(ProgramFilter.Find(new[] { text }, new HashSet<string> { ProgramSorter.KeyOf(text) }));
        }

        [Fact]
        public void The_files_are_written_and_read_back()
        {
            ProgramFilter.WriteLeftOut(new Dictionary<string, string> { [@"c:\a b.lnk"] = ProgramFilter.Panel });
            Assert.Equal(ProgramFilter.Panel, ProgramFilter.ReadLeftOut()[@"c:\a b.lnk"]);
            ProgramFilter.WriteKept(new[] { "k" });
            Assert.Equal(new[] { "k" }, ProgramFilter.ReadKept());

            var choices = new TopChoices();
            choices.Add("one");
            choices.Add("two");
            choices.Remove("one");
            choices.Save();
            TopChoices back = TopChoices.Read();
            Assert.Equal(new[] { "two" }, back.Added);
            Assert.Equal(new[] { "one" }, back.Removed);
        }

        [Fact]
        public void The_top_holds_the_taskbar_then_the_desktop_each_program_once()
        {
            var fox = App("Fox", @"C:\Fox\fox.exe");
            var pad = App("Pad", @"C:\Pad\pad.exe");
            var zed = App("Zed", @"C:\Zed\zed.exe");
            var menu = new[] { fox, pad, zed };
            var bar = new[] { App("Zed pinned", @"C:\ZED\zed.exe") };
            var desk = new[]
            {
                App("Pad", @"C:\Pad\pad.exe"), App("Fox", @"C:\Fox\fox.exe", "--start"), App("Zed", @"C:\Zed\zed.exe"),
                App("Restart Windows", @"C:\Windows\System32\shutdown.exe", "/r /t 5"), App("Stop server", @"C:\Windows\System32\net.exe", "stop x")
            };
            Assert.Equal(new[] { zed, fox, pad }, TopPrograms.Choose(bar, desk, menu, new TopChoices()));
        }

        [Fact]
        public void The_edit_mode_adds_to_the_top_and_takes_away()
        {
            var fox = App("Fox", @"C:\Fox\fox.exe");
            var pad = App("Pad", @"C:\Pad\pad.exe");
            var hidden = App("Hidden", @"C:\Hidden\hidden.exe");
            hidden.IsHidden = true;
            var menu = new[] { fox, pad, hidden };
            var choices = new TopChoices();
            choices.Remove(ProgramSorter.KeyOf(fox));
            choices.Add(ProgramSorter.KeyOf(pad));
            choices.Add(ProgramSorter.KeyOf(hidden));
            Assert.Equal(new[] { pad }, TopPrograms.Choose(new[] { App("Fox", @"C:\Fox\fox.exe") }, new ApplicationInfo[0], menu, choices));

            choices.Add(ProgramSorter.KeyOf(fox));   // put back by hand
            Assert.Contains(fox, TopPrograms.Choose(new ApplicationInfo[0], new ApplicationInfo[0], menu, choices));
        }

        [Fact]
        public void A_program_removed_from_the_menu_stays_off_the_top_while_its_desktop_shortcut_is_there()
        {
            // "Remove from list" hides the menu's entry; the installed copy and the desktop shortcut must not bring it back
            var entry = App("MPC-HC x64", @"C:\MPC-HC\mpc-hc64.exe", "", "MPC-HC x64");
            entry.IsHidden = true;
            var desktop = new[] { new ApplicationInfo { Name = "MPC-HC x64", Path = @"C:\Users\u\Desktop\MPC-HC x64.lnk", Target = @"C:\MPC-HC\mpc-hc64.exe" } };
            Assert.Empty(TopPrograms.Choose(new ApplicationInfo[0], desktop, new[] { entry }, new TopChoices()));
        }

        [Fact]
        public void The_taskbar_order_is_found_in_Windows_own_data()
        {
            byte[] data = new byte[] { 1, 2, 3 }.Concat(Encoding.Unicode.GetBytes("Zed.lnk..Fox.lnk")).ToArray();
            Assert.True(WindowsPins.Place(data, "Zed.lnk") < WindowsPins.Place(data, "Fox.lnk"));
            Assert.Equal(int.MaxValue, WindowsPins.Place(data, "Pad.lnk"));
            Assert.Equal(int.MaxValue, WindowsPins.Place(null, "Zed.lnk"));
        }

        // ---- 878: how often a program is started ----

        [Fact]
        public void Each_start_is_counted_for_that_program_only_and_kept_in_the_file()
        {
            var word = App("Word", @"C:\Office\word.exe");
            var calc = App("Calc", @"C:\Windows\calc.exe");
            LaunchCounts.Record(word);
            LaunchCounts.Record(word);
            LaunchCounts.Record(calc);
            Assert.Equal(2, LaunchCounts.OwnCount(word));
            Assert.Equal(1, LaunchCounts.OwnCount(calc));
            Assert.Equal(0, LaunchCounts.OwnCount(App("Never", @"C:\x\never.exe")));
            string[] lines = File.ReadAllLines(Path.Combine(_dir, "programs-used.txt"));
            Assert.Equal("2\t" + ProgramSorter.KeyOf(word), lines[0]);   // the most started first
            Assert.Equal(2, lines.Length);
        }

        // ---- 1629B: what was picked for the letters typed ----

        [Fact]
        public void A_pick_is_found_again_for_related_letters_and_the_latest_pick_comes_first()
        {
            var pad = App("Notepad", @"C:\Windows\notepad.exe");
            var plus = App("Notepad++", @"C:\Npp\npp.exe");
            SearchPicks.Record(" No ", pad);
            Assert.Equal(new[] { ProgramSorter.KeyOf(pad) }, SearchPicks.PickedFor("n"));
            Assert.Equal(new[] { ProgramSorter.KeyOf(pad) }, SearchPicks.PickedFor("NO"));
            Assert.Equal(new[] { ProgramSorter.KeyOf(pad) }, SearchPicks.PickedFor("not"));
            Assert.Empty(SearchPicks.PickedFor("x"));
            SearchPicks.Record("no", plus);
            Assert.Equal(new[] { ProgramSorter.KeyOf(plus), }, SearchPicks.PickedFor("n"));   // same letters: the new pick replaces the old
            SearchPicks.Record("notep", pad);
            Assert.Equal(new[] { ProgramSorter.KeyOf(pad), ProgramSorter.KeyOf(plus) }, SearchPicks.PickedFor("no"));
            Assert.Equal("notep\t" + ProgramSorter.KeyOf(pad), File.ReadAllLines(Path.Combine(_dir, "search-picks.txt"))[0]);   // kept for the next start
        }

        [Fact]
        public void Only_the_newest_picks_are_kept()
        {
            for (int i = 0; i < SearchPicks.Max + 5; i++) SearchPicks.Record("a" + i, App("P" + i, @"C:\p\p" + i + ".exe"));
            string[] lines = File.ReadAllLines(Path.Combine(_dir, "search-picks.txt"));
            Assert.Equal(SearchPicks.Max, lines.Length);
            Assert.StartsWith("a" + (SearchPicks.Max + 4) + "\t", lines[0]);
            Assert.DoesNotContain(lines, l => l.StartsWith("a0\t"));
        }

        [Fact]
        public void A_Windows_count_is_read_from_the_value_name_and_data_with_the_known_folder_filled_in()
        {
            byte[] data = new byte[72];
            BitConverter.GetBytes(5u).CopyTo(data, 4);
            string name = UserAssistCounts.Rot13(@"{6D809377-6AF0-444B-8957-A3773F02200E}\Mozilla Firefox\firefox.exe");
            Assert.True(UserAssistCounts.TryParse(name, data, id => @"C:\Program Files", out string path, out int runs));
            Assert.Equal(@"c:\program files\mozilla firefox\firefox.exe", path);
            Assert.Equal(5, runs);

            // a Store app is named by its id, no folder
            Assert.True(UserAssistCounts.TryParse(UserAssistCounts.Rot13("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App"), data, id => null, out path, out runs));
            Assert.Equal("microsoft.windowscalculator_8wekyb3d8bbwe!app", path);
        }

        [Fact]
        public void Windows_count_of_a_file_many_entries_share_is_not_counted_for_each_of_them()
        {
            var counts = new Dictionary<string, int> { [@"c:\roda\roda.exe"] = 40, [@"c:\fox\fox.exe"] = 3 };
            Assert.Equal(0, UserAssistCounts.CountFor(App("Notes", @"C:\Roda\Roda.exe"), counts));   // a web app
            Assert.Equal(3, UserAssistCounts.CountFor(App("Fox", @"C:\Fox\fox.exe"), counts));
        }

        // ---- 4320A: Most used ----

        [Fact]
        public void Most_used_holds_six_programs_most_started_first_and_none_never_started_or_uninstalled()
        {
            ApplicationInfo Installed(string name)
            {
                string file = Path.Combine(_dir, name + ".exe");
                File.WriteAllText(file, "");
                return new ApplicationInfo { Name = name, Path = file, Target = file };
            }
            var apps = new[] { "A2", "B9", "C1", "D0", "E5", "F2", "G7", "H3", "Gone8" }.Select(Installed).ToList();
            File.Delete(apps[8].Path);

            List<ApplicationInfo> used = TopPrograms.MostUsed(apps, a => a.Name[^1] - '0');
            Assert.Equal(new[] { "B9", "G7", "E5", "H3", "A2", "F2" }, used.Select(a => a.Name));
            Assert.Empty(TopPrograms.MostUsed(apps, a => 0));
        }

        [Fact]
        public void A_Windows_value_with_no_starts_an_unknown_folder_or_too_little_data_is_not_a_count()
        {
            byte[] none = new byte[72];
            byte[] some = new byte[72];
            BitConverter.GetBytes(3u).CopyTo(some, 4);
            string name = UserAssistCounts.Rot13(@"{6D809377-6AF0-444B-8957-A3773F02200E}\a\b.exe");
            Assert.False(UserAssistCounts.TryParse(name, none, id => @"C:\x", out _, out _));
            Assert.False(UserAssistCounts.TryParse(name, some, id => null, out _, out _));
            Assert.False(UserAssistCounts.TryParse(name, new byte[16], id => @"C:\x", out _, out _));
            Assert.False(UserAssistCounts.TryParse(name, null, id => @"C:\x", out _, out _));
        }
    }
}
