// Roda addition (7 Dec 2026): the AI desktop's tests, moved into the shared base with its parts (2295A). The layouts
// are the AI desktop's for every kind now (1987A, 2297A, 2301A); the strip's side and size come from the kind.
using System;
using System.Collections.Generic;
using System.Linq;
#if !RODAPE
using Roda.Ai;
#endif
using Roda.Common;
using Roda.FeatureDesktops;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    /// <summary>4322A: the room a program's icon starts in, and that the user's own choice wins.</summary>
    public class IconRoomsTests
    {
        private static string Key(string path) => Roda.Common.TrayRailIcons.KeyOf(path, "Steam");   // the title never decides
        private static string Start(string path) => IconRooms.RoomOf("", Key(path), true);

        [Fact]
        public void Icons_start_in_the_room_of_their_program_and_the_others_in_the_main_tray()
        {
            Assert.Equal(FeatureKinds.Games, Start(@"D:\Steam\steam.exe"));
            Assert.Equal(FeatureKinds.Games, Start(@"D:\Epic Games\Launcher\Portal\Binaries\Win64\EpicGamesLauncher.exe"));
            Assert.Equal(FeatureKinds.Games, Start(@"D:\GOG Galaxy\GalaxyClient.exe"));
            Assert.Equal(FeatureKinds.Media, Start(@"D:\AIMP\AIMP.exe"));
            Assert.Equal(FeatureKinds.Media, Start(@"D:\Spotify\Spotify.exe"));
#if !RODAPE
            foreach (string file in new[] { "claude.exe", "ChatGPT.exe", "Copilot.exe", "copilotapp.exe", "GeminiAppLauncher.exe", "ollama app.exe", "Cursor.exe" })
                Assert.Equal(FeatureKinds.Ai, Start(@"D:\Any\" + file));
#endif
            foreach (string file in new[] { "Slack.exe", "ms-teams.exe", "OneDrive.exe", "Discord.exe", "vlc.exe", "LM Studio.exe" })
                Assert.Null(Start(@"D:\Any\" + file));
            Assert.Null(IconRooms.RoomOf("", Roda.Common.TrayRailIcons.KeyOf(null, "Steam"), true));
        }

        [Fact]
        public void A_choice_wins_also_the_main_tray_and_lasts_when_an_update_moves_the_program()
        {
            string old = Key(@"D:\WindowsApps\SpotifyAB.SpotifyMusic_1.0_x64\Spotify.exe"), updated = Key(@"D:\WindowsApps\SpotifyAB.SpotifyMusic_1.1_x64\Spotify.exe");
            string choices = IconRooms.With("", old, "");
            Assert.Equal("", IconRooms.RoomOf(choices, updated, true));
            choices = IconRooms.With(choices, updated, FeatureKinds.Web);
            Assert.Equal(FeatureKinds.Web, IconRooms.RoomOf(choices, old, true));
            Assert.Equal(FeatureKinds.Games, IconRooms.RoomOf(choices, Key(@"D:\Steam\steam.exe"), true));   // the others stay as they were
        }

        [Fact]
        public void Without_a_tray_list_only_the_users_own_choices_count()
        {
            string steam = Key(@"D:\Steam\steam.exe");
            Assert.Null(IconRooms.RoomOf("", steam, false));
            Assert.Equal(FeatureKinds.Media, IconRooms.RoomOf(IconRooms.With("", steam, FeatureKinds.Media), steam, false));
        }
    }

    public class FoldedLayoutTests
    {
        private const int WideW = 2752, WideH = 1152;       // the owner's wide screen (2.39:1)
        private const int LaptopW = 1646, LaptopH = 1029;   // 1.6:1
        private static readonly Box WideArea = new Box(0, 52, 2752, 1100);

        private static bool Inside(Box outer, Box inner) =>
            inner.Left >= outer.Left && inner.Top >= outer.Top && inner.Right <= outer.Right && inner.Bottom <= outer.Bottom;

        private static bool Overlap(Box a, Box b) =>
            a.Left < b.Right && b.Left < a.Right && a.Top < b.Bottom && b.Top < a.Bottom;

        private static LayoutPlan Ai(Box area, int n, FeatureLayout l, int w, int h) =>
            Layouts.Compute(l, area, n, FeatureKinds.DefaultStripSide(FeatureKinds.Ai), FeatureKinds.StripFraction(FeatureKinds.Ai), w, h);

        [Fact]
        public void Strip_goes_to_the_side_on_a_screen_wider_than_16_by_9()
        {
            Assert.Equal(StripSide.Side, Layouts.Resolve(StripSide.Auto, WideW, WideH));
            Assert.Equal(StripSide.Bottom, Layouts.Resolve(StripSide.Auto, LaptopW, LaptopH));
            Assert.Equal(StripSide.Bottom, Layouts.Resolve(StripSide.Auto, 1920, 1080));
            Assert.Equal(StripSide.Bottom, Layouts.Resolve(StripSide.Bottom, WideW, WideH));
            Assert.Equal(StripSide.Side, Layouts.Resolve(StripSide.Side, LaptopW, LaptopH));
        }

        [Fact]
        public void One_window_fills_the_area_in_every_layout()
        {
            foreach (FeatureLayout l in new[] { FeatureLayout.Front, FeatureLayout.Grid, FeatureLayout.LargeWithStrip })
            {
                var r = Ai(WideArea, 1, l, WideW, WideH);
                Assert.Equal(WideArea, l == FeatureLayout.Grid ? r.Tiles.Single() : r.Large);
                Assert.Empty(r.Slots);
            }
        }

        [Fact]
        public void Large_and_strip_side_by_side_on_the_wide_screen()
        {
            var r = Ai(WideArea, 4, FeatureLayout.LargeWithStrip, WideW, WideH);
            Assert.Equal(StripSide.Side, r.SideUsed);
            Assert.Equal(WideArea.Height, r.Large.Height);
            Assert.Equal(WideArea.Right, r.Strip.Right);
            Assert.True(r.Large.Right + Layouts.Gap <= r.Strip.Left);
            Assert.Equal((int)Math.Round(WideArea.Width / 5.0), r.Strip.Width);   // 2147C: a fifth
            Assert.Equal(3, r.Slots.Count);
            Assert.All(r.Slots, s => Assert.True(Inside(r.Strip, s)));
            for (int i = 1; i < r.Slots.Count; i++) Assert.False(Overlap(r.Slots[i], r.Slots[i - 1]));
        }

        [Fact]
        public void Strip_along_the_bottom_on_the_laptop()
        {
            var area = new Box(0, 52, 1646, 977);
            var r = Ai(area, 3, FeatureLayout.LargeWithStrip, LaptopW, LaptopH);
            Assert.Equal(StripSide.Bottom, r.SideUsed);
            Assert.Equal(area.Width, r.Large.Width);
            Assert.Equal(area.Bottom, r.Strip.Bottom);
            Assert.Equal(2, r.Slots.Count);
            Assert.All(r.Slots, s => Assert.True(Inside(r.Strip, s)));
        }

        [Fact]
        public void Grid_tiles_fill_every_row_inside_the_area()
        {
            foreach (var (area, w, h) in new[] { (WideArea, WideW, WideH), (new Box(0, 52, 1646, 977), LaptopW, LaptopH) })
                for (int n = 2; n <= 9; n++)
                {
                    var r = Ai(area, n, FeatureLayout.Grid, w, h);
                    Assert.Equal(n, r.Tiles.Count);
                    Assert.Single(r.Tiles.Select(t => t.Height).Distinct());
                    Assert.All(r.Tiles, t => Assert.True(Inside(area, t), $"{n}: {t}"));
                    for (int i = 0; i < n; i++)
                        for (int j = i + 1; j < n; j++) Assert.False(Overlap(r.Tiles[i], r.Tiles[j]));
                    // no empty corner: every row starts at the left edge and ends within a few pixels of the right one
                    foreach (var row in r.Tiles.GroupBy(t => t.Top))
                    {
                        Assert.Equal(area.Left, row.Min(t => t.Left));
                        Assert.InRange(area.Right - row.Max(t => t.Right), 0, 8);
                    }
                }
        }

        [Fact]
        public void Four_windows_on_the_wide_screen_leave_no_corner_empty()
        {
            var r = Ai(WideArea, 4, FeatureLayout.Grid, WideW, WideH);
            Box last = r.Tiles[3];
            Assert.Equal(WideArea.Left, last.Left);
            Assert.InRange(WideArea.Right - last.Right, 0, 8);
        }

        [Fact]
        public void Two_windows_on_a_wide_screen_sit_side_by_side_in_the_grid()
        {
            var r = Ai(WideArea, 2, FeatureLayout.Grid, WideW, WideH);
            Assert.Equal(r.Tiles[0].Top, r.Tiles[1].Top);
        }

        [Fact]
        public void A_clipped_tab_row_goes_above_the_place()
        {
            var place = new Box(10, 100, 800, 600);
            Assert.Equal(place, Layouts.WithCutAbove(place, 0));
            var moved = Layouts.WithCutAbove(place, 56);
            Assert.Equal(new Box(10, 44, 800, 656), moved);
            Assert.Equal(place.Bottom, moved.Bottom);   // what is left below the cut fills the place exactly
        }

        [Fact]
        public void Fit_keeps_the_proportions_and_centres()
        {
            Assert.Equal(new Box(0, 50, 200, 100), Layouts.FitPicture(2000, 1000, new Box(0, 0, 200, 200)));
        }

        [Fact]
        public void Each_kind_keeps_its_own_strip() // 2147C, 2153B
        {
            Assert.Equal(StripSide.Auto, FeatureKinds.DefaultStripSide(FeatureKinds.Ai));
            Assert.Equal(5, FeatureKinds.StripFraction(FeatureKinds.Ai));
            Assert.Equal(StripSide.Side, FeatureKinds.DefaultStripSide(FeatureKinds.Media));
            Assert.Equal(6, FeatureKinds.StripFraction(FeatureKinds.Media));
            var media = new FeatureDesktop { Kind = FeatureKinds.Media };
            Assert.Equal(StripSide.Side, media.StripSideInUse);
            media.Strip = StripSide.Bottom;
            Assert.Equal(StripSide.Bottom, media.StripSideInUse);
        }
    }
#if !RODAPE   // the AI sessions (Roda.Ai) are not in RodaPE
    public class BarIconTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 7, 12, 0, 0);

        private static AiSessions Sessions(params (string id, AiState state, long hwnd, int minutesAgo)[] list)
        {
            var s = new AiSessions(c => c == "claude-code" ? "Claude Code" : null);
            int i = 0;
            foreach (var (id, state, hwnd, ago) in list)
                s.Apply(new AiStateMessage { Session = id, Client = "claude-code", State = state, Hwnd = hwnd }, T0.AddMinutes(-ago).AddSeconds(i++));
            return s;
        }

        [Fact]
        public void Waiting_first_then_working_then_done_then_plain_windows()
        {
            var s = Sessions(("a", AiState.Done, 1, 1), ("b", AiState.Working, 2, 1), ("c", AiState.Waiting, 3, 1));
            var windows = new[] { new AiWindowInfo { Hwnd = 9, Client = "chatgpt", ClientName = "ChatGPT" }, new AiWindowInfo { Hwnd = 2, Client = "claude-code" } };
            var all = BarIcons.All(s.All, windows, T0, c => c == "claude-code" ? "Claude Code" : null);
            Assert.Equal(new[] { "c", "b", "a" }, all.Take(3).Select(i => i.Session.Id));
            Assert.Null(all[3].Session);
            Assert.Equal(9, all[3].Hwnd);
            Assert.Equal(4, all.Count);   // window 2 has a session, so no plain icon of its own
            Assert.Equal("Claude Code: waiting for you", all[0].Label);
            Assert.Equal("ChatGPT", all[3].Label);
        }

        [Fact]
        public void Done_dims_after_ten_minutes()
        {
            var s = Sessions(("old", AiState.Done, 1, 11), ("new", AiState.Done, 2, 9));
            var all = BarIcons.All(s.All, null, T0);
            Assert.True(all.Single(i => i.Session.Id == "old").Dim);
            Assert.False(all.Single(i => i.Session.Id == "new").Dim);
        }

        [Fact]
        public void At_most_six_and_the_rest_behind_plus_n()
        {
            var s = Sessions(Enumerable.Range(0, 8).Select(i => ("s" + i, i == 7 ? AiState.Waiting : AiState.Done, (long)i + 1, 1)).ToArray());
            var all = BarIcons.All(s.All, null, T0);
            var (shown, more) = BarIcons.Split(all);
            Assert.Equal(6, shown.Count);
            Assert.Equal(2, more);
            Assert.Equal("s7", shown[0].Session.Id);   // the waiting one is never hidden
        }
    }

#endif
    public class WindowOrderTests
    {
        [Fact]
        public void New_windows_go_behind_and_bring_takes_the_large_place()
        {
            var o = new WindowOrder();
            Assert.True(o.Add(1));
            Assert.True(o.Add(2));
            Assert.False(o.Add(2));
            Assert.Equal(1, o.Front);
            Assert.True(o.Bring(2));
            Assert.Equal(new long[] { 2, 1 }, o.All);
            Assert.False(o.Bring(2));
            Assert.False(o.Bring(7));
            Assert.Equal(new long[] { 1 }, o.Behind);
        }

        [Fact]
        public void A_new_window_already_in_front_is_not_put_behind() // Steam's settings vanished behind Steam
        {
            var o = new WindowOrder();
            o.Add(1);
            o.Add(2, inFront: true);
            Assert.Equal(new long[] { 2, 1 }, o.All);
        }

        [Fact]
        public void Keep_drops_closed_windows()
        {
            var o = new WindowOrder();
            o.Add(1); o.Add(2); o.Add(3);
            Assert.True(o.Keep(new HashSet<long> { 3, 1 }));
            Assert.Equal(new long[] { 1, 3 }, o.All);
            Assert.False(o.Keep(new HashSet<long> { 3, 1 }));
        }
    }

    public class ScreenKeyTests
    {
        private static byte[] Edid(byte serialByte, string serialText = null)
        {
            var e = new byte[128];
            byte[] header = { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00 };
            header.CopyTo(e, 0);
            e[8] = 0x1E; e[9] = 0x6D; e[10] = 0x09; e[11] = 0x5B; e[12] = serialByte;
            if (serialText != null)
            {
                e[54 + 3] = 0xFF;
                System.Text.Encoding.ASCII.GetBytes(serialText + "\n").CopyTo(e, 54 + 5);
            }
            return e;
        }

        [Fact]
        public void Edid_gives_maker_model_and_serial()
        {
            Assert.Equal("1E6D095B01000000", ScreenKey.FromEdid(Edid(1)));
            Assert.Equal("1E6D095B00000000-ABC123", ScreenKey.FromEdid(Edid(0, "ABC123")));
            Assert.Null(ScreenKey.FromEdid(new byte[128]));
            Assert.Null(ScreenKey.FromEdid(null));
        }

        [Fact]
        public void Format_and_parse_round_trip()
        {
            var id = new ScreenId { Monitor = "AB", DeviceName = @"\\.\DISPLAY2" };
            var back = ScreenKey.Parse(ScreenKey.Format(id));
            Assert.Equal("AB", back.Monitor);
            Assert.Equal(@"\\.\DISPLAY2", back.DeviceName);
            Assert.Null(ScreenKey.Parse("|" + @"\\.\DISPLAY3").Monitor);
            Assert.Null(ScreenKey.Parse(""));
        }

        [Fact]
        public void The_monitor_is_found_on_another_port()
        {
            var stored = new ScreenId { Monitor = "WIDE", DeviceName = @"\\.\DISPLAY2" };
            var now = new List<ScreenId>
            {
                new ScreenId { Monitor = "LAPTOP", DeviceName = @"\\.\DISPLAY1" },
                new ScreenId { Monitor = "WIDE", DeviceName = @"\\.\DISPLAY3" },
            };
            Assert.Equal(@"\\.\DISPLAY3", ScreenKey.Find(stored, now));
        }

        [Fact]
        public void Another_monitor_on_the_old_name_is_not_the_AI_screen()
        {
            var stored = new ScreenId { Monitor = "WIDE", DeviceName = @"\\.\DISPLAY2" };
            var now = new List<ScreenId> { new ScreenId { Monitor = "BEAMER", DeviceName = @"\\.\DISPLAY2" } };
            Assert.Null(ScreenKey.Find(stored, now));
            var unknown = new List<ScreenId> { new ScreenId { Monitor = null, DeviceName = @"\\.\DISPLAY2" } };
            Assert.Equal(@"\\.\DISPLAY2", ScreenKey.Find(stored, unknown));
        }

        [Fact]
        public void Two_alike_monitors_fall_back_to_the_name()
        {
            var stored = new ScreenId { Monitor = "SAME", DeviceName = @"\\.\DISPLAY3" };
            var now = new List<ScreenId>
            {
                new ScreenId { Monitor = "SAME", DeviceName = @"\\.\DISPLAY2" },
                new ScreenId { Monitor = "SAME", DeviceName = @"\\.\DISPLAY3" },
            };
            Assert.Equal(@"\\.\DISPLAY3", ScreenKey.Find(stored, now));
        }

        [Fact]
        public void Registry_path_from_the_device_id()
        {
            Assert.Equal(@"DISPLAY\GSM5B09\5&1a2b&0&UID4353",
                ScreenKey.RegistryPath(@"\\?\DISPLAY#GSM5B09#5&1a2b&0&UID4353#{e6f07b5f-ee97-4a90-b076-33f57bf4eaa7}"));
            Assert.Null(ScreenKey.RegistryPath("nonsense"));
        }
    }

    public class ThrottleTests
    {
        [Fact]
        public void Only_processes_whose_every_window_waits_behind()
        {
            var windows = new List<(int, long)> { (100, 1), (200, 2), (200, 3), (300, 4), (7, 5) };
            var behind = new HashSet<long> { 1, 2, 5 };
            var plan = Throttle.Plan(windows, behind, self: 7);
            Assert.Equal(new[] { 100 }, plan.OrderBy(p => p));   // 200 also has window 3 in view; 7 is Roda
        }
    }

    /// <summary>2295A: the screen key in the shared base, the AI desktop's old setting folded in, and a window an AI
    /// session reported from belonging to the AI kind.</summary>
    public class FoldTests
    {
        private static FeatureDesktopSet.ScreenNow Screen(string device, string edid, string oldPath) =>
            new FeatureDesktopSet.ScreenNow { Id = new ScreenId { DeviceName = device, Monitor = edid }, OldPath = oldPath };

        [Fact]
        public void An_old_device_path_is_rewritten_to_the_screen_key_once()
        {
            var set = FeatureDesktopSet.FromText("[{\"monitor\":\"PATH-B\",\"kind\":\"media\"}]");
            var screens = new[] { Screen("D1", "EDID-A", "PATH-A"), Screen("D2", "EDID-B", "PATH-B") };
            Assert.True(set.Rekey(screens));
            Assert.Equal("EDID-B|D2", set.Desktops.Single().MonitorId);
            Assert.False(set.Rekey(screens));   // nothing left to rewrite
        }

        [Fact]
        public void The_desktop_follows_its_monitor_to_another_port()
        {
            var set = FeatureDesktopSet.FromText("[{\"monitor\":\"EDID-B|D2\",\"kind\":\"ai\"}]");
            Assert.True(set.Rekey(new[] { Screen("D1", "EDID-B", "P1"), Screen("D3", "EDID-A", "P3") }));
            Assert.Equal("EDID-B|D1", set.Desktops.Single().MonitorId);
        }

        [Fact]
        public void Another_monitor_on_the_old_name_is_not_the_desktop()
        {
            var set = FeatureDesktopSet.FromText("[{\"monitor\":\"EDID-B|D2\",\"kind\":\"ai\"}]");
            Assert.False(set.Rekey(new[] { Screen("D1", "EDID-A", "P1"), Screen("D2", "EDID-C", "P2") }));
            Assert.Empty(set.Present(new[] { "EDID-A|D1", "EDID-C|D2" }));
        }

        [Fact]
        public void An_old_AI_screen_is_adopted_with_its_strip_side_and_saved()
        {
            var set = new FeatureDesktopSet();
            Assert.True(set.Adopt(new FeatureDesktop { MonitorId = "EDID-B|D2", Kind = FeatureKinds.Ai, Strip = StripSide.Bottom }));
            Assert.False(set.Adopt(new FeatureDesktop { MonitorId = "EDID-B|D2", Kind = FeatureKinds.Media }));
            FeatureDesktop back = FeatureDesktopSet.FromText(set.ToText()).Desktops.Single();
            Assert.Equal(FeatureKinds.Ai, back.Kind);
            Assert.Equal(StripSide.Bottom, back.StripSideInUse);
            Assert.Equal(StripSide.Auto, new FeatureDesktop { Kind = FeatureKinds.Ai }.StripSideInUse);
            Assert.DoesNotContain("stripSide", FeatureDesktopSet.FromText("[{\"monitor\":\"X\",\"kind\":\"media\"}]").ToText());
        }

        [Fact]
        public void A_terminal_with_an_AI_session_belongs_to_the_AI_screen() // 2298A
        {
            var ai = new FeatureDesktop { MonitorId = "AI", Kind = FeatureKinds.Ai };
            var terminal = new WindowFacts { ProgramPath = @"C:\Program Files\WindowsApps\WindowsTerminal.exe", MonitorId = "FREE", SessionKind = FeatureKinds.Ai };
            WindowDecision opened = WindowRule.Decide(terminal, WindowEvent.Opened, new[] { ai }, Array.Empty<IFeatureProgram>(), "FREE");
            Assert.Equal(WindowVerdict.ToFeatureScreen, opened.Verdict);
            Assert.Equal("AI", opened.TargetMonitorId);
            // dragged away by hand afterwards: it may stay there
            Assert.Equal(WindowVerdict.Stay, WindowRule.Decide(terminal, WindowEvent.Moved, new[] { ai }, Array.Empty<IFeatureProgram>(), "FREE", "AI").Verdict);
            // the same terminal without a session is a stranger on the AI screen
            var plain = new WindowFacts { ProgramPath = terminal.ProgramPath, MonitorId = "AI" };
            Assert.Equal(WindowVerdict.ToLastScreen, WindowRule.Decide(plain, WindowEvent.Opened, new[] { ai }, Array.Empty<IFeatureProgram>(), "FREE").Verdict);
        }

        [Fact]
        public void Every_kind_ends_its_menu_with_its_own_stop_line() // 2300A
        {
            Assert.Equal("Code", FeatureKinds.DisplayName(FeatureKinds.Ai));   // 11 Dec 2026: AI is called Code
            Assert.Equal("ai", FeatureKinds.Ai);   // the saved id stays, so a screen set up as AI is still found
            Assert.Equal("Stop using this screen for Code", FeatureKinds.StopText(FeatureKinds.Ai));
            Assert.Equal("Stop using this screen for Media", FeatureKinds.StopText(FeatureKinds.Media));
            Assert.Equal("Stop using this screen for Web page", FeatureKinds.StopText(FeatureKinds.Web));
        }
    }
}
