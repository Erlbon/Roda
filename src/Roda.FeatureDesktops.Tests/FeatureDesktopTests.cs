using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Interop;
using Roda.Common;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    /// <summary>The Media list as Roda ships it: the profiles of kind "media" in the folder beside the program.</summary>
    internal static class ShippedMedia
    {
        public static Roda.Ai.ProfileStore Store() =>
            Roda.Ai.ProfileStore.Load(System.IO.Path.Combine(AppContext.BaseDirectory, Roda.Ai.ProfileStore.FolderName));

        public static IFeatureProgram[] Programs => new IFeatureProgram[] { new ProfilePrograms(FeatureKinds.Media, Store) };

        public static IReadOnlyList<KindProgram> List => new ProfilePrograms(FeatureKinds.Media, Store).List();
    }

    // 1988A: the Media list was a fixed list in code; it is now profile files. The old list is kept here as data, so the
    // same programs are still in the Media room.
    public class MediaProfileTests
    {
        private static readonly (string Name, string[] Files, string[] AppIds, string[] Sites)[] Before =
        {
            ("Spotify", new[] { "Spotify.exe" }, new[] { "SpotifyAB.SpotifyMusic_zpdnekdrzrea0" }, new string[0]),
            ("Apple Music", new[] { "AppleMusic.exe" }, new[] { "AppleInc.AppleMusicWin_nzyj5cx40ttqa" }, new string[0]),
            ("Tidal", new[] { "TIDAL.exe" }, new string[0], new string[0]),
            ("Deezer", new[] { "Deezer.exe" }, new string[0], new string[0]),
            ("AIMP", new[] { "AIMP.exe" }, new string[0], new string[0]),
            ("foobar2000", new[] { "foobar2000.exe" }, new string[0], new string[0]),
            ("MusicBee", new[] { "MusicBee.exe" }, new string[0], new string[0]),
            ("Aeri", new[] { "ytm-rs.exe" }, new string[0], new string[0]),
            ("VLC", new[] { "vlc.exe" }, new string[0], new string[0]),
            ("Media Player", new[] { "Microsoft.Media.Player.exe" }, new[] { "Microsoft.ZuneMusic_8wekyb3d8bbwe" }, new string[0]),
            ("Windows Media Player Legacy", new[] { "wmplayer.exe" }, new string[0], new string[0]),
            ("Films and TV", new[] { "Video.UI.exe" }, new[] { "Microsoft.ZuneVideo_8wekyb3d8bbwe" }, new string[0]),
            ("MPC-HC", new[] { "mpc-hc64.exe", "mpc-hc.exe" }, new string[0], new string[0]),
            ("MPC-BE", new[] { "mpc-be64.exe", "mpc-be.exe" }, new string[0], new string[0]),
            ("mpv", new[] { "mpv.exe" }, new string[0], new string[0]),
            ("PotPlayer", new[] { "PotPlayerMini64.exe", "PotPlayerMini.exe" }, new string[0], new string[0]),
            ("Plex", new[] { "Plex.exe" }, new string[0], new string[0]),
            ("Jellyfin Media Player", new[] { "JellyfinMediaPlayer.exe" }, new string[0], new string[0]),
            ("Kodi", new[] { "kodi.exe" }, new string[0], new string[0]),
            ("IPTV Smarters Pro", new[] { "IPTVSmartersPro.exe" }, new string[0], new string[0]),
            ("IPTV Expert", new string[0], new[] { "30317JulienVermet.IPTVExpertPlayer-Smart4K_fm5hvxqdz8pr8" }, new string[0]),
            ("YouTube", new string[0], new string[0], new[] { "https://www.youtube.com/?feature=ytca" }),
            ("NRK TV", new string[0], new string[0], new[] { "https://tv.nrk.no/?utm_source=web_app_manifest" }),
            ("Netflix", new string[0], new string[0], new[] { "https://www.netflix.com/", "https://www.netflix.com/no/", "https://www.netflix.com/no-en/", "https://www.netflix.com/browse" }),
        };

        [Fact]
        public void The_shipped_profiles_hold_the_programs_the_fixed_list_held()
        {
            var now = ShippedMedia.List.Select(p => (p.Name, p.Files.ToArray(), p.AppIds.ToArray(), p.Sites.ToArray())).OrderBy(p => p.Name).ToArray();
            Assert.Equal(Before.OrderBy(p => p.Name).Select(p => p.Name), now.Select(p => p.Name));
            for (int i = 0; i < now.Length; i++)
            {
                (string Name, string[] Files, string[] AppIds, string[] Sites) was = Before.OrderBy(p => p.Name).ElementAt(i);
                Assert.Equal(was.Files, now[i].Item2);
                Assert.Equal(was.AppIds, now[i].Item3);
                Assert.Equal(was.Sites, now[i].Item4);
            }
        }

        [Fact]
        public void A_damaged_file_is_skipped_and_the_others_work_and_an_own_file_adds_a_program()
        {
            string shipped = System.IO.Path.Combine(AppContext.BaseDirectory, Roda.Ai.ProfileStore.FolderName);
            string own = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "roda-1988-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(own);
            try
            {
                System.IO.File.WriteAllText(System.IO.Path.Combine(own, "broken.json"), "{ \"id\": \"broken\", ");
                System.IO.File.WriteAllText(System.IO.Path.Combine(own, "musicplayer.json"),
                    "{ \"id\": \"musicplayer\", \"name\": \"My player\", \"kind\": \"media\", \"windows\": { \"programs\": [ \"myplayer.exe\" ] }, \"takes\": \"none\" }");
                System.IO.File.WriteAllText(System.IO.Path.Combine(own, "media-vlc.json"),
                    "{ \"id\": \"media-vlc\", \"name\": \"VLC\", \"kind\": \"media\", \"windows\": { \"programs\": [ \"vlc.exe\", \"vlc-next.exe\" ] }, \"takes\": \"none\" }");
                Roda.Ai.ProfileStore store = Roda.Ai.ProfileStore.Load(shipped, own);
                var media = new ProfilePrograms(FeatureKinds.Media, () => store);

                Assert.Single(store.Problems);
                Assert.True(media.Matches(@"C:\x\myplayer.exe", null));
                Assert.True(media.Matches(@"C:\x\vlc-next.exe", null));
                Assert.True(media.Matches(@"C:\x\AIMP.exe", null));
                Assert.Equal(Before.Length + 1, media.List().Count);
            }
            finally { System.IO.Directory.Delete(own, true); }
        }

        [Fact]
        public void A_media_profile_is_not_an_AI_client()
        {
            var ai = new ProfilePrograms(FeatureKinds.Ai, ShippedMedia.Store);
            Assert.False(ai.Matches(@"C:\Program Files\VideoLAN\VLC\vlc.exe", null));
            Assert.Contains("Claude", ai.List().Select(p => p.Name));
            Assert.DoesNotContain("VLC", ai.List().Select(p => p.Name));
        }
    }

    public class GameHoldTests
    {
        private static readonly DateTime Opened = new DateTime(2026, 12, 14, 14, 35, 0, DateTimeKind.Utc);

        [Fact]
        public void A_starting_game_that_moved_itself_away_is_due_back()
        {
            var hold = new Games.GameHold();
            hold.Start(1, Opened);
            hold.Start(2, Opened);
            hold.Start(3, Opened);
            var on = new Dictionary<long, string> { [1] = "MAIN", [2] = "games", [3] = null };   // 3 is minimised
            Assert.Equal(new[] { 1L }, hold.Strayed("GAMES", Opened.AddSeconds(6), w => on[w]));
        }

        [Fact]
        public void A_dragged_game_and_one_that_has_run_a_while_stay_where_they_are()
        {
            var hold = new Games.GameHold();
            hold.Start(1, Opened);
            hold.Release(1);
            hold.Start(2, Opened);
            Assert.Empty(hold.Strayed("GAMES", Opened.AddMinutes(1), w => "MAIN"));
        }
    }

    public class FeatureDesktopSetTests
    {
        private static readonly string[] Two = { "MON-A", "MON-B" };

        [Fact]
        public void Never_the_last_free_screen() // 1972A
        {
            var set = new FeatureDesktopSet();
            Assert.False(set.CanMake("MON-A", new[] { "MON-A" }));
            Assert.NotNull(set.Make("MON-B", "Dell", FeatureKinds.Media, Two));
            Assert.False(set.CanMake("MON-A", Two));
            Assert.True(set.CanMake("MON-A", new[] { "MON-A", "MON-B", "MON-C" }));
        }

        [Fact]
        public void Media_starts_with_one_large_and_a_strip() // 1987A
        {
            var set = new FeatureDesktopSet();
            FeatureDesktop d = set.Make("MON-B", "Dell", FeatureKinds.Media, Two);
            Assert.Equal(FeatureLayout.LargeWithStrip, d.Layout);
            Assert.Equal(FeatureLayout.Grid, FeatureKinds.DefaultLayout(FeatureKinds.Hardware));
            Assert.Equal(FeatureLayout.Front, FeatureKinds.DefaultLayout(FeatureKinds.Machine));
        }

        [Fact]
        public void Saved_and_read_back_by_monitor_id()
        {
            var set = new FeatureDesktopSet();
            FeatureDesktop d = set.Make("\\\\?\\DISPLAY#DEL4321#5&1", "Dell", FeatureKinds.Media, new[] { "\\\\?\\DISPLAY#DEL4321#5&1", "MON-A" });
            d.HideBars = true;
            FeatureDesktopSet back = FeatureDesktopSet.FromText(set.ToText());
            FeatureDesktop r = back.ForMonitor("\\\\?\\display#del4321#5&1");
            Assert.NotNull(r);
            Assert.True(r.HideBars);
            Assert.Equal(FeatureLayout.LargeWithStrip, r.Layout);
            Assert.Equal("Dell", r.MonitorName);
        }

        [Fact]
        public void A_broken_setting_gives_no_desktops()
        {
            Assert.Empty(FeatureDesktopSet.FromText("{not json").Desktops);
            Assert.Empty(FeatureDesktopSet.FromText("").Desktops);
            Assert.Single(FeatureDesktopSet.FromText("[{\"monitor\":\"X\"},{\"monitor\":\"x\"},{\"kind\":\"media\"}]").Desktops);
        }

        [Fact]
        public void An_unplugged_monitor_keeps_its_desktop_until_it_returns() // 1969B
        {
            var set = new FeatureDesktopSet();
            set.Make("MON-B", "Dell", FeatureKinds.Media, Two);
            Assert.Empty(set.Present(new[] { "MON-A" }));
            Assert.Single(set.Present(Two));
            Assert.Single(set.Desktops);
        }
    }

    public class LayoutTests
    {
        private static readonly Box Screen = new Box(1920, 0, 1920, 1080);

        [Fact]
        public void Bars_take_the_top_unless_hidden() // 1938D, 2152B
        {
            Assert.Equal(new Box(1920, 53, 1920, 1027), Layouts.ProgramArea(Screen, 53, false));
            Assert.Equal(Screen, Layouts.ProgramArea(Screen, 53, true));
        }

        [Fact]
        public void The_strip_runs_down_the_right_side_a_sixth_wide() // 2153B, with 2297A and 2301A
        {
            Box area = new Box(0, 0, 1920, 1080);
            LayoutPlan p = Layouts.Compute(FeatureLayout.LargeWithStrip, area, 4, StripSide.Side, 6);
            Assert.Equal(new Box(1600, 0, 320, 1080), p.Strip);
            Assert.Equal(new Box(0, 0, 1594, 1080), p.Large);   // 6 px before the strip
            Assert.Equal(3, p.Slots.Count);
            Assert.All(p.Slots, s => Assert.Equal(1600, s.Left));
            // 2297A: every window waits at the large place; the strip shows live pictures of the ones behind
            Assert.All(Layouts.Arrange(FeatureLayout.LargeWithStrip, area, 4), b => Assert.Equal(p.Large, b));
            Assert.Equal((1594, 896), Layouts.Fit(p.Large, 16, 9));
        }

        [Fact]
        public void Too_many_small_ones_share_the_height()
        {
            LayoutPlan p = Layouts.Compute(FeatureLayout.LargeWithStrip, new Box(0, 0, 1920, 1000), 11, StripSide.Side, 6);
            Assert.Equal(10, p.Slots.Count);
            Assert.Single(p.Slots.Select(x => x.Height).Distinct());
            Assert.True(p.Slots.Last().Bottom <= 1000);
            for (int i = 1; i < p.Slots.Count; i++) Assert.Equal(Layouts.Gap, p.Slots[i].Top - p.Slots[i - 1].Bottom);
        }

        [Fact]
        public void One_program_in_the_strip_layout_fills_the_area()
        {
            Box area = new Box(0, 29, 1920, 1051);
            Assert.Equal(area, Layouts.Arrange(FeatureLayout.LargeWithStrip, area, 1).Single());
        }

        [Fact]
        public void The_grid_tiles_cover_the_area_without_overlap() // the AI desktop's filled grid for every kind
        {
            Box area = new Box(0, 0, 1921, 1081);
            IReadOnlyList<Box> b = Layouts.Arrange(FeatureLayout.Grid, area, 5);
            Assert.Equal(5, b.Count);
            Assert.All(b, x => Assert.True(x.Left >= 0 && x.Top >= 0 && x.Right <= 1921 && x.Bottom <= 1081));
            for (int i = 0; i < 5; i++)
                for (int j = i + 1; j < 5; j++)
                    Assert.False(b[i].Left < b[j].Right && b[j].Left < b[i].Right && b[i].Top < b[j].Bottom && b[j].Top < b[i].Bottom);
            foreach (var row in b.GroupBy(x => x.Top))   // no empty cell: every row reaches across
                Assert.InRange(1921 - row.Max(x => x.Right), 0, 8);
        }

        [Fact]
        public void Front_gives_everyone_the_whole_area()
        {
            Box area = new Box(0, 0, 800, 600);
            Assert.All(Layouts.Arrange(FeatureLayout.Front, area, 3), x => Assert.Equal(area, x));
        }

        // 4260A
        [Fact]
        public void By_hand_a_new_window_takes_the_drawn_place_and_the_others_stay()
        {
            var area = new Box(0, 40, 1920, 1000);
            var here = new Box(100, 100, 800, 600);
            var drawn = new Box(1000, 200, 700, 500);
            var now = new DateTime(2026, 12, 25, 12, 0, 0);
            var hand = new HandPlaces();
            List<Box> Places(Box a, params long[] windows) => hand.For(windows, a, _ => here, _ => true, now);

            Assert.Equal(new[] { here }, Places(area, 1));   // in the room already when the layout was chosen
            hand.Draw(drawn, now);
            Assert.Equal(new[] { drawn, here }, Places(area, 2, 1));
            hand.Draw(null, now);                            // Esc
            Assert.Equal(new[] { area, drawn, here }, Places(area, 3, 2, 1));
            hand.Draw(drawn, now);
            now += HandPlaces.Wait;                          // the program never came; the next one is not put there
            Assert.Equal(area, Places(area, 4).Single());
            Assert.Equal(new Box(500, 200, 700, 500), Places(new Box(0, 40, 1200, 700), 2).Single());   // a smaller screen
            var again = new Box(300, 300, 900, 600);
            hand.Move(1, again);                             // 4311A: only that window gets the new place
            Assert.Equal(new[] { again, drawn, area }, Places(area, 1, 2, 3));
            hand.Shift(50, 20);                              // 2531A: the room is a window and was moved
            Assert.Equal(new Box(350, 320, 900, 600), Places(new Box(50, 60, 1920, 1000), 1).Single());
        }

        // 2531A, 4386A: at 150 % the bar is 45 pixels and the edge 9
        [Fact]
        public void The_programs_of_a_room_in_a_window_lie_under_its_bar_and_leave_its_edges_free()
        {
            var work = new System.Drawing.Rectangle(0, 40, 1920, 1000);
            Assert.Equal(new System.Drawing.Rectangle(109, 145, 882, 646), RoomWindow.RoomOf(new System.Drawing.Rectangle(100, 100, 900, 700), work, false, 1.5));
            // maximised, Windows lays the window a little past the work area
            Assert.Equal(new System.Drawing.Rectangle(0, 70, 1920, 970), RoomWindow.RoomOf(new System.Drawing.Rectangle(-7, 33, 1934, 1014), work, true, 1));
        }

        [Fact]
        public void A_narrow_room_bar_shortens_the_longest_names_only()
        {
            Assert.Equal(double.PositiveInfinity, RoomBar.LongestName(new double[] { 40, 200 }, 240));
            Assert.Equal(80, RoomBar.LongestName(new double[] { 200, 40, 90 }, 200));
        }
    }

    [Collection("Application")]
    public class RoomWindowTests
    {
        // 4391A: a window that swallowed the close stayed for ever, and Roda could not end
        [Fact]
        public void To_close_a_room_in_a_window_asks_first_and_then_its_window_goes() => DataRoomTests.OnSta(() =>
        {
            DataRoomTests.UseTheme();
            var seen = new List<string>();
            var room = new RoomWindow(new FeatureDesktop { Kind = FeatureKinds.Media }, new System.Windows.Controls.Border());
            room.Closed += (s, e) => seen.Add("gone");
            room.CloseAsked += x => { seen.Add("asked"); x.End(); };
            new System.Windows.Interop.WindowInteropHelper(room).EnsureHandle();
            room.Close();
            System.Windows.Threading.Dispatcher.CurrentDispatcher.Invoke(() => { }, System.Windows.Threading.DispatcherPriority.Background);
            Assert.Equal(new[] { "asked", "gone" }, seen);
        });
    }

    [Collection("Application")]
    public class GameLibraryPlaceTests
    {
        private const int WM_WINDOWPOSCHANGING = 0x0046, GW_HWNDPREV = 3, GW_OWNER = 4;
        private const uint SWP_NOSIZE = 1, SWP_NOMOVE = 2, SWP_NOACTIVATE = 0x10;

        // 30 Dec 2026: each move back down was itself a change of order, so the library moved again without end and Roda froze
        [Fact]
        public void The_library_moves_back_down_only_when_a_window_lies_under_it() => DataRoomTests.OnSta(() =>
        {
            DataRoomTests.UseTheme();
            using var desktop = new HwndSource(new HwndSourceParameters("desktop") { WindowStyle = 0 });
            using var other = new HwndSource(new HwndSourceParameters("other") { WindowStyle = 0 });
            IntPtr own = Roda.Interop.TheDesktop.Own;
            Roda.Interop.TheDesktop.Own = desktop.Handle;
            var library = new Games.GameLibraryWindow(new FeatureDesktop { Kind = FeatureKinds.Games });
            try
            {
                SetWindowPos(desktop.Handle, new IntPtr(1) /* HWND_BOTTOM */, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
                IntPtr hwnd = new WindowInteropHelper(library).EnsureHandle();
                library.Place(new System.Drawing.Rectangle(0, 0, 800, 600));
                int moves = 0;
                HwndSource.FromHwnd(hwnd).AddHook((IntPtr w, int msg, IntPtr wp, IntPtr lp, ref bool handled) =>
                {
                    if (msg == WM_WINDOWPOSCHANGING) moves++;
                    return IntPtr.Zero;
                });

                library.StayAtBottom();
                Assert.Equal(0, moves);

                SetWindowPos(other.Handle, hwnd, 0, 0, 0, 0, SWP_NOSIZE | SWP_NOMOVE | SWP_NOACTIVATE);
                library.StayAtBottom();
                Assert.Equal(1, moves);
                // only the library's hidden owner between it and the desktop: the other window is above again
                Assert.Equal(GetWindow(hwnd, GW_OWNER), GetWindow(desktop.Handle, GW_HWNDPREV));
                Assert.Equal(hwnd, GetWindow(GetWindow(hwnd, GW_OWNER), GW_HWNDPREV));
            }
            finally
            {
                library.Close();
                Roda.Interop.TheDesktop.Own = own;
            }
        });

        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    }

    public class WindowRuleTests
    {
        private sealed class Prog : IFeatureProgram
        {
            public string Kind { get; set; } = FeatureKinds.Media;
            public string File { get; set; }
            public string AppId { get; set; }
            public bool Matches(string programPath, string appId) =>
                (File != null && programPath != null && string.Equals(System.IO.Path.GetFileName(programPath), File, StringComparison.OrdinalIgnoreCase))
                || (AppId != null && string.Equals(appId, AppId, StringComparison.OrdinalIgnoreCase));
        }

        private static readonly FeatureDesktop Media = new FeatureDesktop { MonitorId = "MON-B", Kind = FeatureKinds.Media };
        private static readonly FeatureDesktop[] Present = { Media };
        private static readonly IFeatureProgram[] Programs =
        {
            new Prog { File = "Spotify.exe" },
            new Prog { AppId = "Chrome._crx_youtube" },
        };

        private static WindowDecision D(WindowFacts w, WindowEvent e, string dragStart = null) =>
            WindowRule.Decide(w, e, Present, Programs, "MON-A", dragStart);

        [Fact]
        public void A_stranger_opening_on_the_media_screen_goes_to_the_last_screen() // 1963B
        {
            WindowDecision d = D(new WindowFacts { ProgramPath = @"C:\Windows\notepad.exe", MonitorId = "MON-B" }, WindowEvent.Opened);
            Assert.Equal(WindowVerdict.ToLastScreen, d.Verdict);
            Assert.Equal("MON-A", d.TargetMonitorId);
        }

        [Fact]
        public void A_streaming_site_app_goes_to_the_media_screen_and_an_ordinary_browser_window_stays() // 1962A
        {
            string youtube = "Chrome._crx_" + Roda.Common.SiteApps.AppId("https://www.youtube.com/?feature=ytca") + ".UserData.Default";
            IFeatureProgram[] media = ShippedMedia.Programs;
            WindowDecision app = WindowRule.Decide(new WindowFacts { ProgramPath = @"C:\Chrome\chrome.exe", AppId = youtube, MonitorId = "MON-A" },
                WindowEvent.Opened, Present, media, "MON-A");
            Assert.Equal(WindowVerdict.ToFeatureScreen, app.Verdict);
            Assert.Equal("MON-B", app.TargetMonitorId);
            WindowDecision web = WindowRule.Decide(new WindowFacts { ProgramPath = @"C:\Chrome\chrome.exe", AppId = "Chrome", MonitorId = "MON-A" },
                WindowEvent.Opened, Present, media, "MON-A");
            Assert.Equal(WindowVerdict.Stay, web.Verdict);
        }

        [Fact]
        public void The_screen_last_worked_on_that_is_a_room_now_or_gone_is_not_where_strangers_go() // 1963B
        {
            string[] connected = { "MON-C", "MON-A", "MON-B" };
            Assert.Equal("MON-A", WindowRule.FreeMonitor(connected, Present, "MON-A"));
            Assert.Equal("MON-C", WindowRule.FreeMonitor(connected, Present, "MON-B"));   // the room
            Assert.Equal("MON-C", WindowRule.FreeMonitor(connected, Present, "MON-X"));   // unplugged

            string free = WindowRule.FreeMonitor(new[] { "MON-B" }, Present, "MON-A");   // only the room's screen is left
            Assert.Equal(WindowVerdict.Stay, WindowRule.Decide(new WindowFacts { ProgramPath = "notepad.exe", MonitorId = "MON-B" },
                WindowEvent.Opened, Present, Programs, free).Verdict);
        }

        [Fact]
        public void With_one_screen_a_desktop_can_be_a_room_and_only_while_it_is_shown() // 2353A
        {
            Guid second = Guid.NewGuid();
            string[] one = { "MON-A" };
            var set = new FeatureDesktopSet();
            FeatureDesktop room = set.MakeOnDesktop(second, "MON-A", FeatureKinds.Media);
            WindowVerdict Opening(string program) => WindowRule.Decide(new WindowFacts { ProgramPath = program, MonitorId = "MON-A" }, WindowEvent.Opened,
                set.Present(one).ToList(), Programs, WindowRule.FreeMonitor(one, set.Present(one).ToList(), "MON-A")).Verdict;

            Assert.Null(set.ForMonitor("MON-A"));   // the first desktop is shown
            Assert.Equal(WindowVerdict.Stay, Opening("notepad.exe"));

            set.ShownDesktop = second;
            Assert.Same(room, set.ForMonitor("MON-A"));
            Assert.Equal(WindowVerdict.ToOrdinaryDesktop, Opening("notepad.exe"));
            Assert.Equal(WindowVerdict.Stay, Opening("Spotify.exe"));

            set.ShownDesktop = Guid.NewGuid();
            Assert.Empty(set.Present(one));
        }

        [Fact]
        public void Rooms_on_desktops_are_kept_with_their_desktop_and_never_take_the_main_screen() // 2353A
        {
            Guid second = Guid.NewGuid(), third = Guid.NewGuid();
            var set = new FeatureDesktopSet();
            set.Make("MON-B", "Side", FeatureKinds.Web, new[] { "MON-A", "MON-B" }, "MON-A");
            set.MakeOnDesktop(second, "MON-A", FeatureKinds.Games);
            set.MakeOnDesktop(third, "MON-A", FeatureKinds.Media);
            Assert.Null(set.MakeOnDesktop(second, "MON-A", FeatureKinds.Data));

            string text = set.ToText();
            Assert.DoesNotContain("MON-A", text);   // an older Roda would make a room of the whole main screen
            FeatureDesktopSet again = FeatureDesktopSet.FromText(text);
            again.MainScreenIs("MON-C");
            Assert.Equal(new[] { FeatureKinds.Web, FeatureKinds.Games, FeatureKinds.Media }, again.Desktops.Select(d => d.Kind));
            Assert.Null(again.ForMonitor("MON-C"));
            again.ShownDesktop = third;
            Assert.Equal(FeatureKinds.Media, again.ForMonitor("MON-C").Kind);
            Assert.Equal(FeatureKinds.Web, again.ForMonitor("MON-B").Kind);
        }

        [Fact]
        public void A_room_in_a_window_takes_its_kinds_programs_and_leaves_the_others_where_they_are() // 2531A, 4389A
        {
            var set = new FeatureDesktopSet();
            FeatureDesktop screen = set.Make("MON-B", "Side", FeatureKinds.Media, new[] { "MON-A", "MON-B" }, "MON-A");
            FeatureDesktop window = set.MakeInWindow(FeatureKinds.Media, new RoomPlace { Monitor = "MON-A", Left = 10, Top = 20, Width = 800, Height = 600 });
            Assert.Null(set.MakeInWindow(FeatureKinds.Media, new RoomPlace()));

            FeatureDesktopSet again = FeatureDesktopSet.FromText(set.ToText());
            Assert.Equal((10, 20, 800, 600), (again.InWindow("media").Window.Left, again.InWindow("media").Window.Top, again.InWindow("media").Window.Width, again.InWindow("media").Window.Height));
            Assert.Null(again.ForMonitor("MON-A"));   // the screen it stands on is no room

            WindowDecision Decide(string program, string on, WindowEvent what, params FeatureDesktop[] here) =>
                WindowRule.Decide(new WindowFacts { ProgramPath = program, MonitorId = on }, what, here, Programs, "MON-A");
            Assert.Equal(window.MonitorId, Decide("Spotify.exe", "MON-A", WindowEvent.Opened, window).TargetMonitorId);
            Assert.Equal(WindowVerdict.Stay, Decide("notepad.exe", "MON-A", WindowEvent.Opened, window).Verdict);
            // the kind has the other screen too: what is in the window stays in it
            Assert.Equal(WindowVerdict.Stay, Decide("Spotify.exe", window.MonitorId, WindowEvent.Opened, screen, window).Verdict);
            Assert.Equal(WindowVerdict.Stay, Decide("Spotify.exe", window.MonitorId, WindowEvent.Moved, screen, window).Verdict);
        }

        [Fact]
        public void A_stranger_dragged_there_goes_back_to_where_the_drag_began() // 1963B
        {
            WindowDecision d = D(new WindowFacts { ProgramPath = "notepad.exe", MonitorId = "MON-B" }, WindowEvent.Moved, "MON-C");
            Assert.Equal(WindowVerdict.BackToDragStart, d.Verdict);
            Assert.Equal("MON-C", d.TargetMonitorId);
        }

        [Fact]
        public void A_media_program_started_elsewhere_opens_on_the_media_screen() // 2151A
        {
            WindowDecision d = D(new WindowFacts { ProgramPath = @"C:\Users\x\Spotify.exe", MonitorId = "MON-A" }, WindowEvent.Opened);
            Assert.Equal(WindowVerdict.ToFeatureScreen, d.Verdict);
            Assert.Equal("MON-B", d.TargetMonitorId);
        }

        [Theory] // 4324A: Git GUI runs in wish.exe, like every other Tcl program
        [InlineData(@"""C:\Program Files\Git\ucrt64\bin\wish.exe"" ""C:\Program Files\Git\ucrt64\libexec\git-core\git-gui"" --", @"C:\Program Files\Git\ucrt64\libexec\git-core\git-gui")]
        [InlineData(@"wish C:/Git/ucrt64/libexec/git-core/git-gui -- blame git-gui.sh", "C:/Git/ucrt64/libexec/git-core/git-gui")]
        [InlineData(@"""C:\Tcl\bin\wish86.exe"" ""C:\My tools\clock.tcl"" ""C:\Git\git-gui""", @"C:\My tools\clock.tcl")]
        [InlineData(@"""C:\Tcl\bin\wish86.exe"" clock.tcl", null)]
        [InlineData(@"""C:\Tcl\bin\wish86.exe""", null)]
        [InlineData(null, null)]
        public void A_Tcl_program_goes_by_its_script(string commandLine, string script) =>
            Assert.Equal(script, Native.TclScript(commandLine));

        [Fact]
        public void A_site_app_is_known_by_its_app_id_not_by_the_browser() // 1962A
        {
            Assert.Equal(WindowVerdict.ToFeatureScreen,
                D(new WindowFacts { ProgramPath = "chrome.exe", AppId = "Chrome._crx_youtube", MonitorId = "MON-A" }, WindowEvent.Opened).Verdict);
            Assert.Equal(WindowVerdict.ToLastScreen,
                D(new WindowFacts { ProgramPath = "chrome.exe", AppId = "Chrome", MonitorId = "MON-B" }, WindowEvent.Opened).Verdict);
        }

        [Fact]
        public void The_programs_own_windows_and_dialogs_stay()
        {
            Assert.Equal(WindowVerdict.Stay, D(new WindowFacts { ProgramPath = "spotify.exe", MonitorId = "MON-B" }, WindowEvent.Opened).Verdict);
            Assert.Equal(WindowVerdict.Stay, D(new WindowFacts
            {
                ProgramPath = @"C:\Windows\explorer.exe", OwnerProgramPath = "Spotify.exe", MonitorId = "MON-B",
            }, WindowEvent.Opened).Verdict);
        }

        [Fact]
        public void Roda_and_other_screens_are_left_alone()
        {
            Assert.Equal(WindowVerdict.Stay, D(new WindowFacts { IsRodaWindow = true, MonitorId = "MON-B" }, WindowEvent.Opened).Verdict);
            Assert.Equal(WindowVerdict.Stay, D(new WindowFacts { ProgramPath = "notepad.exe", MonitorId = "MON-A" }, WindowEvent.Opened).Verdict);
            Assert.Equal(WindowVerdict.Stay, D(new WindowFacts { ProgramPath = "spotify.exe", MonitorId = "MON-A" }, WindowEvent.Moved).Verdict);
        }

        [Fact]
        public void Without_a_present_media_desktop_nothing_moves() // 1969B
        {
            WindowDecision d = WindowRule.Decide(new WindowFacts { ProgramPath = "spotify.exe", MonitorId = "MON-A" },
                WindowEvent.Opened, Array.Empty<FeatureDesktop>(), Programs, "MON-A");
            Assert.Equal(WindowVerdict.Stay, d.Verdict);
        }
    }

    public class OnePlayerTests
    {
        [Fact]
        public void Only_the_media_screens_players_are_paused() // 1991B, 2155A
        {
            var spotify = new PlayerFacts { SourceAppId = "Spotify", Playing = true, OnMediaScreen = true };
            var nrk = new PlayerFacts { SourceAppId = "msedge._crx_nrk", Playing = true, OnMediaScreen = true };
            var work = new PlayerFacts { SourceAppId = "msedge", Playing = true, OnMediaScreen = false };
            var paused = new PlayerFacts { SourceAppId = "vlc", Playing = false, OnMediaScreen = true };

            IReadOnlyList<PlayerFacts> p = OnePlayer.ToPause(nrk, new[] { spotify, nrk, work, paused });
            Assert.Equal(new[] { spotify }, p);
            Assert.Empty(OnePlayer.ToPause(work, new[] { spotify, nrk, work }));
        }

        [Fact]
        public void A_desktop_players_app_id_is_its_file_name() // 2155A
        {
            Assert.True(OnePlayer.Belongs("vlc.exe", @"C:\Program Files\VideoLAN\VLC\vlc.exe", ShippedMedia.Programs));
            Assert.True(OnePlayer.Belongs("Spotify", @"D:\Apps\Spotify\Spotify.exe", ShippedMedia.Programs));
            Assert.False(OnePlayer.Belongs("vlc.exe", @"C:\Program Files\AIMP\AIMP.exe", ShippedMedia.Programs));
        }

        [Fact]
        public void A_store_players_app_id_comes_from_the_media_list() // 2155A
        {
            Assert.True(OnePlayer.Belongs("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", @"C:\Program Files\WindowsApps\SpotifyAB\Spotify.exe", ShippedMedia.Programs));
            Assert.False(OnePlayer.Belongs("SpotifyAB.SpotifyMusic_zpdnekdrzrea0!Spotify", @"C:\Program Files\AIMP\AIMP.exe", ShippedMedia.Programs));
            Assert.False(OnePlayer.Belongs(null, @"C:\Program Files\AIMP\AIMP.exe", ShippedMedia.Programs));
        }

        [Fact]
        public void A_windows_player_is_the_one_playing_then_the_one_paused_and_never_another_programs() // 4265A
        {
            var paused = new Roda.Common.MediaSession { AppId = "Chrome", Paused = true };
            var playing = new Roda.Common.MediaSession { AppId = "Chrome", Playing = true };
            var stopped = new Roda.Common.MediaSession { AppId = "vlc.exe" };
            var all = new[] { paused, playing, stopped };

            Assert.Same(playing, Roda.Common.MediaSession.OfWindow(all, "Chrome", @"C:\x\chrome.exe"));
            Assert.Same(paused, Roda.Common.MediaSession.OfWindow(new[] { paused, stopped }, "chrome", @"C:\x\browser.exe"));
            Assert.Null(Roda.Common.MediaSession.OfWindow(all, null, @"C:\x\vlc.exe"));   // stopped: nothing to press
            Assert.Null(Roda.Common.MediaSession.OfWindow(all, "", ""));
            Assert.Null(Roda.Common.MediaSession.OfWindow(all, "Notepad", @"C:\x\notepad.exe"));
        }

        [Fact]
        public void A_player_belongs_to_the_screen_of_its_window_and_without_one_to_the_screen_given() // 1927A
        {
            var windows = new[]   // topmost first
            {
                new Roda.Common.PlayerWindow("Chrome", @"C:\x\chrome.exe", "Mail - Google Chrome", "left", "Google Chrome"),
                new Roda.Common.PlayerWindow("Chrome", @"C:\x\chrome.exe", "Take Five - Video - Google Chrome", "right", "Google Chrome"),
                new Roda.Common.PlayerWindow(null, @"C:\y\firefox.exe", "News", "right", "Firefox"),
            };
            var players = Roda.Common.NowPlaying.Place(new[]
            {
                new Roda.Common.MediaSession { AppId = "Chrome", Title = "Take Five", Playing = true },
                new Roda.Common.MediaSession { AppId = "Chrome", Title = "Another tab", Paused = true },
                new Roda.Common.MediaSession { AppId = "308046B0AF4A39CB", Paused = true },   // the id Firefox gives: only Windows' list says whose it is
                new Roda.Common.MediaSession { AppId = "vlc.exe", Title = "So What", Playing = true },
                new Roda.Common.MediaSession { AppId = "stopped.exe" },
            }, windows, "main", id => id == "308046B0AF4A39CB" ? ("Firefox", @"C:\Y\firefox.exe") : (null, null));

            Assert.Equal(new[] { ("right", "Google Chrome", "Take Five"), ("left", "Google Chrome", "Another tab"), ("right", "Firefox", "Firefox"), ("main", "vlc", "So What") },
                players.Select(p => (p.Screen, p.Program, p.Title)));
        }

        [Fact]
        public void A_screen_shows_its_own_player_the_one_playing_first_and_keeps_the_one_just_paused() // 1927A
        {
            Roda.Common.NowPlaying Player(string id, bool playing, string screen = "main") =>
                new Roda.Common.NowPlaying(new Roda.Common.MediaSession { AppId = id, Playing = playing, Paused = !playing }, screen, id);
            var paused = Player("a", false);
            var alsoPaused = Player("b", false);
            var playing = Player("c", true);

            Assert.Same(playing, Roda.Common.NowPlaying.On(new[] { paused, playing }, "main", lastAppId: "a"));
            Assert.Same(paused, Roda.Common.NowPlaying.On(new[] { paused, playing }, "main", lastAppId: "a", stay: true));   // its flyout is open
            Assert.Same(alsoPaused, Roda.Common.NowPlaying.On(new[] { paused, alsoPaused }, "main", lastAppId: "b"));
            Assert.Same(paused, Roda.Common.NowPlaying.On(new[] { paused, alsoPaused }, "main", lastAppId: "gone", stay: true));
            Assert.Null(Roda.Common.NowPlaying.On(new[] { paused, playing }, "other"));
        }
    }

    public class EfficiencyTests
    {
        private static readonly IntPtr A = new IntPtr(1), B = new IntPtr(2), C = new IntPtr(3);
        private static readonly IntPtr[] Three = { A, B, C };

        [Fact]
        public void Front_keeps_only_the_one_in_front_at_full_speed() // 1991B
            => Assert.Equal(new[] { B }, FeatureDesktopHost.FullSpeed(FeatureLayout.Front, Three, B, A));

        [Fact]
        public void The_strip_layout_keeps_the_large_one_at_full_speed() // 1991B
            => Assert.Equal(new[] { A }, FeatureDesktopHost.FullSpeed(FeatureLayout.LargeWithStrip, Three, B, A));

        [Fact]
        public void In_the_grid_every_program_is_seen_so_none_is_slowed() // 1991B
            => Assert.Equal(Three, FeatureDesktopHost.FullSpeed(FeatureLayout.Grid, Three, B, A));

        [Fact]
        public void No_window_means_none_at_full_speed()
            => Assert.Empty(FeatureDesktopHost.FullSpeed(FeatureLayout.Front, Array.Empty<IntPtr>(), IntPtr.Zero, IntPtr.Zero));

        private static NotedScreen Noted(string monitor, int n, int left, int top = 0, bool main = false) =>
            new NotedScreen { Monitor = monitor, DeviceName = @"\\.\DISPLAY" + n, Bounds = new Box(left, top, 1920, 1080), Main = main };

        [Fact]
        public void A_session_makes_a_desktop_of_each_screen_but_the_main_one_left_to_right() // 2870A
        {
            var noted = new List<NotedScreen> { Noted("MAIN", 1, 0, main: true), Noted("RIGHT", 3, 1920), Noted("LEFT", 2, -1920) };
            // the session's own screen takes the main screen's name and has no EDID: the main one is still not "present"
            var session = new List<ScreenId> { new ScreenId { DeviceName = @"\\.\DISPLAY1" } };
            var plan = SessionScreens.ToFold(noted, session);
            Assert.Equal(new[] { "LEFT", "RIGHT" }, plan.Select(p => p.Screen.Monitor));
            Assert.Equal(new[] { "Left screen", "Right screen" }, plan.Select(p => p.Name));

            // with numbers at the PC (2340A) the desktops come in that order
            noted[1].Number = 2;
            noted[2].Number = 3;
            Assert.Equal(new[] { "RIGHT", "LEFT" }, SessionScreens.ToFold(noted, session).Select(p => p.Screen.Monitor));
        }

        [Fact]
        public void Two_screens_on_one_side_are_numbered_and_a_screen_still_there_stays() // 2870A
        {
            var noted = new List<NotedScreen>
            {
                Noted("MAIN", 1, 0, main: true), Noted("FAR", 2, 3840), Noted("NEAR", 3, 1920), Noted("TOP", 4, 0, top: -1080),
            };
            var now = new List<ScreenId> { new ScreenId { Monitor = "TOP", DeviceName = @"\\.\DISPLAY1" } };
            var plan = SessionScreens.ToFold(noted, now);
            Assert.Equal(new[] { "Right screen 1", "Right screen 2" }, plan.Select(p => p.Name));
            Assert.Equal("NEAR", plan[0].Screen.Monitor);
        }

        [Fact]
        public void The_note_from_before_the_screens_changed_is_kept() // 2870A: windows move before the session says so
        {
            var note = new SteadyNote<string>();
            DateTime t = new DateTime(2026, 1, 1);
            DateTime At(double seconds) => t.AddSeconds(seconds);
            note.Offer("three", () => "first", At(0));
            note.Offer("three", () => "as at the PC", At(3));
            note.Offer("three", () => "already moved", At(6));   // moved before the screen list changed
            Assert.True(note.Offer("one", () => "collapsed", At(9)));
            Assert.True(note.Offer("other", () => "collapsed", At(12)));
            Assert.False(note.Offer("other", () => "collapsed", At(22)));
            Assert.Equal("as at the PC", note.Current);
            note.Offer("other", () => "a monitor really unplugged", At(43));
            Assert.Equal("a monitor really unplugged", note.Current);
        }

        [Fact]
        public void Only_what_Windows_left_behind_goes_back_to_a_screen_that_returned()
        {
            NotedScreen main = Noted("MAIN", 1, 0, main: true), right = Noted("RIGHT", 2, 1920);
            right.WasAway = true;
            Assert.True(SessionScreens.LeftBehind(right, main, wasMinimised: false, isMinimised: false));
            Assert.True(SessionScreens.LeftBehind(right, right, wasMinimised: false, isMinimised: true));
            Assert.False(SessionScreens.LeftBehind(right, right, wasMinimised: false, isMinimised: false));   // Windows put it back
            Assert.False(SessionScreens.LeftBehind(right, right, wasMinimised: true, isMinimised: true));
            // a game that minimises itself and gives the screen its size back: that screen was there all the time
            Assert.False(SessionScreens.LeftBehind(main, main, wasMinimised: false, isMinimised: true));
        }

        [Fact]
        public void What_a_session_did_survives_a_restart() // 2870A
        {
            var folded = new FoldedScreens { Desktops = { Guid.NewGuid() } };
            folded.Windows.Add(new MovedWindow { Window = 0x1234, Process = 42, From = Guid.NewGuid(), ShowCmd = 3, Left = -1900, Right = -100 });
            FoldedScreens back = FoldedScreens.Parse(folded.ToText());
            Assert.Equal(folded.Desktops, back.Desktops);
            Assert.Equal(folded.Windows[0].From, back.Windows[0].From);
            Assert.Equal(-1900, back.Windows[0].Left);
            Assert.Null(FoldedScreens.Parse(""));
        }

        /// <summary>Five administrator consoles on the Code screen gave five alerts (26 Dec 2026).</summary>
        [Fact]
        public void Windows_that_cannot_be_moved_share_one_note_per_room_and_reason()
        {
            const string code = "feature-desktop-cannot-move:Code:admin", media = "feature-desktop-cannot-move:Media:admin", refused = "feature-desktop-cannot-move:Code";
            var windows = new UnmovableWindows();
            var panel = new Dictionary<string, (string Title, string Message)>();
            int news = 0;
            void Tell() => windows.Tell((k, t, m) => { news++; panel[k] = (t, m); }, (k, t, m) => { if (panel.ContainsKey(k)) panel[k] = (t, m); }, k => panel.Remove(k));

            windows.Add(new IntPtr(1), "Administrator: Windows PowerShell", "Code", true);
            windows.Add(new IntPtr(2), "Administrator: Windows PowerShell", "Code", true);
            windows.Add(new IntPtr(3), "Administrator: Windows PowerShell ISE", "Code", true);
            Tell();
            Tell();
            Assert.Equal(1, news);
            Assert.Equal("3 windows stay on the Code screen", panel[code].Title);
            string[] lines = panel[code].Message.Split('\n');
            Assert.StartsWith("They run as administrator", lines[0]);
            Assert.Equal(new[] { "\"Administrator: Windows PowerShell\" (2)", "\"Administrator: Windows PowerShell ISE\"" }, lines.Skip(1));

            // another room and another reason are different things
            windows.Add(new IntPtr(4), "Administrator: Task Manager", "Media", true);
            windows.Add(new IntPtr(5), "Stubborn", "Code", false);
            Tell();
            Assert.Equal(new[] { code, media, refused }.OrderBy(k => k), panel.Keys.OrderBy(k => k));
            Assert.Equal("\"Stubborn\" stays on the Code screen", panel[refused].Title);

            // one closed: the note names what is left, and is not news
            news = 0;
            windows.Keep(h => h != new IntPtr(3));
            Tell();
            Assert.Equal("2 windows stay on the Code screen", panel[code].Title);

            // dismissed: it stays away when another closes, and comes back for a new window
            panel.Remove(code);
            windows.Keep(h => h != new IntPtr(2));
            Tell();
            Assert.False(panel.ContainsKey(code));
            Assert.Equal(0, news);
            windows.Add(new IntPtr(6), "Administrator: cmd", "Code", true);
            Tell();
            Assert.Equal("2 windows stay on the Code screen", panel[code].Title);

            windows.Keep(_ => false);
            Tell();
            Assert.Empty(panel);
        }
        /// <summary>Netflix and NRK TV stood on their heads in the Media room (test VM, 26 Dec 2026).</summary>
        [Theory]
        [InlineData(2)]    // from the bottom up
        [InlineData(-2)]   // from the top down
        public void An_icon_is_the_right_way_up_whichever_way_Windows_stores_its_rows(int height)
        {
            var header = new BitmapHeader { Size = 40, Width = 1, Height = height, Planes = 1, BitCount = 32 };
            IntPtr bitmap = CreateDIBSection(IntPtr.Zero, ref header, 0, out IntPtr bits, IntPtr.Zero, 0);
            try
            {
                const int red = unchecked((int)0xFFFF0000), blue = unchecked((int)0xFF0000FF);
                System.Runtime.InteropServices.Marshal.WriteInt32(bits, 0, height > 0 ? blue : red);   // red is the top row of the picture
                System.Runtime.InteropServices.Marshal.WriteInt32(bits, 4, height > 0 ? red : blue);

                var rows = new int[2];
                ProgramFinder.WithAlpha(bitmap).CopyPixels(rows, 4, 0);
                Assert.Equal(new[] { red, blue }, rows);
            }
            finally { DeleteObject(bitmap); }
        }

        [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
        private struct BitmapHeader
        {
            public int Size, Width, Height;
            public short Planes, BitCount;
            public int Compression, SizeImage, XPelsPerMeter, YPelsPerMeter, ClrUsed, ClrImportant;
        }

        [System.Runtime.InteropServices.DllImport("gdi32.dll")]
        private static extern IntPtr CreateDIBSection(IntPtr dc, ref BitmapHeader header, int usage, out IntPtr bits, IntPtr section, int offset);
        [System.Runtime.InteropServices.DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr obj);
    }
}
