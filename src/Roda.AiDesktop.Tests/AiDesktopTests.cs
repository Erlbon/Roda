using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using Roda.Ai;
using Roda.AiDesktop;
using Xunit;

namespace Roda.AiDesktop.Tests
{
    public class LayoutTests
    {
        private static readonly Size Wide = new Size(2752, 1152);    // Erlend's wide screen (2.39:1)
        private static readonly Size Laptop = new Size(1646, 1029);  // 1.6:1
        private static readonly Rectangle WideArea = new Rectangle(0, 52, 2752, 1100);

        [Fact]
        public void Strip_goes_to_the_side_on_a_screen_wider_than_16_by_9()
        {
            Assert.Equal(StripSide.Side, Layouts.Resolve(StripSide.Auto, Wide));
            Assert.Equal(StripSide.Bottom, Layouts.Resolve(StripSide.Auto, Laptop));
            Assert.Equal(StripSide.Bottom, Layouts.Resolve(StripSide.Auto, new Size(1920, 1080)));
            Assert.Equal(StripSide.Bottom, Layouts.Resolve(StripSide.Bottom, Wide));
            Assert.Equal(StripSide.Side, Layouts.Resolve(StripSide.Side, Laptop));
        }

        [Fact]
        public void One_window_fills_the_area_in_every_layout()
        {
            foreach (AiLayout l in Enum.GetValues(typeof(AiLayout)))
            {
                var r = Layouts.Compute(WideArea, 1, l, StripSide.Auto, Wide);
                Assert.Equal(WideArea, l == AiLayout.Grid ? r.Tiles.Single() : r.Large);
                Assert.Empty(r.Slots);
            }
        }

        [Fact]
        public void Large_and_strip_side_by_side_on_the_wide_screen()
        {
            var r = Layouts.Compute(WideArea, 4, AiLayout.LargeStrip, StripSide.Auto, Wide);
            Assert.Equal(StripSide.Side, r.SideUsed);
            Assert.Equal(WideArea.Height, r.Large.Height);
            Assert.Equal(WideArea.Right, r.Strip.Right);
            Assert.True(r.Large.Right + Layouts.Gap <= r.Strip.Left);
            Assert.Equal(3, r.Slots.Count);
            Assert.All(r.Slots, s => Assert.True(r.Strip.Contains(s)));
            for (int i = 1; i < r.Slots.Count; i++) Assert.False(r.Slots[i].IntersectsWith(r.Slots[i - 1]));
        }

        [Fact]
        public void Strip_along_the_bottom_on_the_laptop()
        {
            var area = new Rectangle(0, 52, 1646, 977);
            var r = Layouts.Compute(area, 3, AiLayout.LargeStrip, StripSide.Auto, Laptop);
            Assert.Equal(StripSide.Bottom, r.SideUsed);
            Assert.Equal(area.Width, r.Large.Width);
            Assert.Equal(area.Bottom, r.Strip.Bottom);
            Assert.Equal(2, r.Slots.Count);
            Assert.All(r.Slots, s => Assert.True(r.Strip.Contains(s)));
        }

        [Fact]
        public void Grid_tiles_fill_every_row_inside_the_area()
        {
            foreach (var (area, screen) in new[] { (WideArea, Wide), (new Rectangle(0, 52, 1646, 977), Laptop) })
                for (int n = 2; n <= 9; n++)
                {
                    var r = Layouts.Compute(area, n, AiLayout.Grid, StripSide.Auto, screen);
                    Assert.Equal(n, r.Tiles.Count);
                    Assert.Single(r.Tiles.Select(t => t.Height).Distinct());
                    Assert.All(r.Tiles, t => Assert.True(area.Contains(t), $"{n}: {t}"));
                    for (int i = 0; i < n; i++)
                        for (int j = i + 1; j < n; j++) Assert.False(r.Tiles[i].IntersectsWith(r.Tiles[j]));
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
            var r = Layouts.Compute(WideArea, 4, AiLayout.Grid, StripSide.Auto, Wide);
            Rectangle last = r.Tiles[3];
            Assert.Equal(WideArea.Left, last.Left);
            Assert.InRange(WideArea.Right - last.Right, 0, 8);
        }

        [Fact]
        public void Two_windows_on_a_wide_screen_sit_side_by_side_in_the_grid()
        {
            var r = Layouts.Compute(WideArea, 2, AiLayout.Grid, StripSide.Auto, Wide);
            Assert.Equal(r.Tiles[0].Top, r.Tiles[1].Top);
        }

        [Fact]
        public void A_clipped_tab_row_goes_above_the_place()
        {
            var place = new Rectangle(10, 100, 800, 600);
            Assert.Equal(place, Layouts.WithCutAbove(place, 0));
            var moved = Layouts.WithCutAbove(place, 56);
            Assert.Equal(new Rectangle(10, 44, 800, 656), moved);
            Assert.Equal(place.Bottom, moved.Bottom);   // what is left below the cut fills the place exactly
        }

        [Fact]
        public void Fit_keeps_the_proportions_and_centres()
        {
            var fit = Layouts.Fit(new Size(2000, 1000), new Rectangle(0, 0, 200, 200));
            Assert.Equal(new Rectangle(0, 50, 200, 100), fit);
        }

        [Fact]
        public void Layout_names_parse_with_the_AI_default()
        {
            Assert.Equal(AiLayout.Grid, Layouts.Parse("grid"));
            Assert.Equal(AiLayout.LargeStrip, Layouts.Parse(null));
            Assert.Equal(AiLayout.LargeStrip, Layouts.Parse("nonsense"));
            Assert.Equal(StripSide.Auto, Layouts.ParseSide(""));
            Assert.Equal(StripSide.Bottom, Layouts.ParseSide("Bottom"));
        }
    }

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
}
