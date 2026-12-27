using System;
using System.Linq;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    // Roda addition (7 Dec 2026): the third slice's rules (2165A, 2190B, 2191A).
    public class ThirdSliceTests
    {
        private static readonly string[] Three = { "MON-A", "MON-B", "MON-C" };

        [Fact]
        public void Never_the_main_screen() // 2165A
        {
            var set = new FeatureDesktopSet();
            Assert.Equal("not the main screen", set.WhyNot("MON-A", Three, "MON-A"));
            Assert.Null(set.Make("MON-A", "Main", FeatureKinds.Media, Three, "MON-A"));
            Assert.Null(set.WhyNot("MON-B", Three, "MON-A"));
        }

        [Fact]
        public void The_last_free_screen_says_why() // 1972A
        {
            var set = new FeatureDesktopSet();
            Assert.NotNull(set.Make("MON-B", "Dell", FeatureKinds.Media, new[] { "MON-A", "MON-B" }, "MON-A"));
            Assert.Equal("already a room", set.WhyNot("MON-B", new[] { "MON-A", "MON-B" }, "MON-A"));
            Assert.Equal("not the last free screen", set.WhyNot("MON-C", new[] { "MON-B", "MON-C" }));
        }

        [Fact]
        public void A_program_is_its_process_and_all_it_started() // 2191A
        {
            var tree = ProgramFigures.Tree(10, new (uint, uint)[] { (10, 1), (11, 10), (12, 11), (13, 10), (20, 1), (21, 20) });
            Assert.Equal(new uint[] { 10, 11, 12, 13 }, new System.Collections.Generic.SortedSet<uint>(tree));
        }

        [Fact]
        public void A_list_other_than_Media_finds_its_programs_too() // 11 Dec 2026: the AI list never found any
        {
            var ci = System.StringComparer.OrdinalIgnoreCase;
            var links = new System.Collections.Generic.Dictionary<string, string>(ci) { ["no-such-ai.exe"] = @"C:\Ai\no-such-ai.exe" };
            var packages = new System.Collections.Generic.Dictionary<string, string>(ci) { ["Claude_pzs8sxrjxfjjc"] = "Claude" };
            var found = ProgramFinder.Find(new[]
            {
                new KindProgram(FeatureKinds.Ai, "One", "no-such-ai.exe"),
                new KindProgram(FeatureKinds.Ai, "Claude", "no-such-claude.exe") { AppIds = new[] { "Claude_pzs8sxrjxfjjc" } },
                new KindProgram(FeatureKinds.Ai, "Missing", "no-such-other.exe"),
            }, links, packages);
            Assert.Equal(2, found.Count);
            Assert.Equal(@"C:\Ai\no-such-ai.exe", found[0].Path);
            Assert.Equal("Claude_pzs8sxrjxfjjc!Claude", found[1].AppUserModelId);
        }

        [Fact]
        public void A_site_app_is_found_by_its_shortcut_and_started_from_it() // 1962A
        {
            var ci = System.StringComparer.OrdinalIgnoreCase;
            var none = new System.Collections.Generic.Dictionary<string, string>(ci);
            var siteLinks = new System.Collections.Generic.Dictionary<string, string>(ci) { ["agimnkijcaahngcdmfeangaknmldooml"] = @"C:\Start\YouTube.lnk" };
            var found = ProgramFinder.Find(ShippedMedia.List.Where(p => p.Sites.Count > 0), none, none, siteLinks);
            Assert.Equal("YouTube", Assert.Single(found).Program.Name);
            Assert.Equal(@"C:\Start\YouTube.lnk", found[0].ShellName);
        }

        [Fact]
        public void A_site_app_that_Edge_made_a_Windows_package_of_is_found_and_started_by_its_id() // 1962A
        {
            var none = new System.Collections.Generic.Dictionary<string, string>();
            var packages = new System.Collections.Generic.Dictionary<string, string> { ["Claude_pzs8sxrjxfjjc"] = "Claude", ["www.youtube.com-54E21B02_pd8mbgmqs65xy"] = "App" };
            var found = ProgramFinder.Find(new[] { new KindProgram(FeatureKinds.Media, "YouTube") { Sites = new[] { "https://www.youtube.com/?feature=ytca" } } }, none, packages);
            Assert.Equal("www.youtube.com-54E21B02_pd8mbgmqs65xy!App", Assert.Single(found).AppUserModelId);
        }

        [Fact]
        public void A_rooms_wallpaper_does_not_wait_for_the_Start_menu_to_be_read() => DataRoomTests.OnSta(() =>   // 26 Dec 2026: the window thread read it at every change of screens
        {
            var list = new[] { new KindProgram(FeatureKinds.Media, "One", "no-such-player.exe") };
            var links = new System.Collections.Generic.Dictionary<string, string> { ["no-such-player.exe"] = @"C:\Players\no-such-player.exe" };
            var none = new System.Collections.Generic.Dictionary<string, string>();
            using var go = new System.Threading.ManualResetEventSlim();
            using var told = new System.Threading.ManualResetEventSlim();
            var (look, last) = (ProgramFinder.Look, ProgramFinder.Last);
            ProgramFinder.LookedAgain += told.Set;
            try
            {
                ProgramFinder.Last = null;
                ProgramFinder.Look = () => { go.Wait(); return new ProgramFinder.OnThisPc(links, none, none, DateTime.UtcNow); };

                var unknown = ProgramFinder.Known(list);   // back while the look has not ended
                Assert.Null(unknown);
                Assert.False(SaysNone(unknown));
                Assert.True(SaysNone(Array.Empty<InstalledProgram>()));

                go.Set();
                Assert.True(told.Wait(10_000));
                Assert.Equal("One", Assert.Single(ProgramFinder.Known(list)).Program.Name);
            }
            finally
            {
                go.Set();
                ProgramFinder.LookedAgain -= told.Set;
                (ProgramFinder.Look, ProgramFinder.Last) = (look, last);
            }
        });

        private static bool SaysNone(System.Collections.Generic.IReadOnlyList<InstalledProgram> programs) =>
            DataRoomTests.Words(FeatureWallpaper.Page(new FeatureDesktop { Kind = FeatureKinds.Media }, programs, _ => { })).Any(w => w.StartsWith("No program"));

        [Fact]
        public void A_loop_in_the_parents_ends_the_walk()
        {
            var tree = ProgramFigures.Tree(5, new (uint, uint)[] { (5, 6), (6, 5) });
            Assert.Equal(2, tree.Count);
        }

        [Fact]
        public void Processor_is_a_share_of_the_whole_PC()
        {
            Assert.Equal(25, ProgramFigures.CpuPercent(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(1), 4), 3);
            Assert.Equal(0, ProgramFigures.CpuPercent(TimeSpan.FromSeconds(1), TimeSpan.Zero, 4));
            Assert.Equal("0.3 %", ProgramFigures.Processor(0.31));
            Assert.Equal("12 %", ProgramFigures.Processor(12.4));
            Assert.Equal("…", ProgramFigures.Processor(null));
        }

        [Fact]
        public void Memory_reads_as_megabytes_or_gigabytes()
        {
            Assert.Equal("184 MB", ProgramFigures.Memory(184UL * 1024 * 1024));
            Assert.Equal("1.5 GB", ProgramFigures.Memory(1536UL * 1024 * 1024));
        }

        [Fact]
        public void The_state_line_says_where_and_what() // 2190B
        {
            Assert.Equal("In the strip, efficiency mode · paused", ProgramFigures.StateLine(new ProgramState { Layout = FeatureLayout.LargeWithStrip, Slowed = true, Playing = false }));
            Assert.Equal("Large · playing", ProgramFigures.StateLine(new ProgramState { Layout = FeatureLayout.LargeWithStrip, Large = true, Playing = true }));
            Assert.Equal("Behind, efficiency mode", ProgramFigures.StateLine(new ProgramState { Layout = FeatureLayout.Front, Slowed = true }));
            Assert.Equal("In the grid", ProgramFigures.StateLine(new ProgramState { Layout = FeatureLayout.Grid }));
            Assert.Equal("Minimised", ProgramFigures.StateLine(new ProgramState { Minimised = true }));
            Assert.Equal("On another screen", ProgramFigures.StateLine(new ProgramState { OnThisScreen = false }));
        }
    }
}
