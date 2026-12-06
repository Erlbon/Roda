using System;
using System.Collections.Generic;
using System.Linq;
using Roda.InfoStamp;
using Xunit;

namespace Roda.InfoStamp.Tests
{
    public class StampRowsTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 6, 21, 30, 0);

        private static StampFacts Pc() => new StampFacts
        {
            HostName = "ERBO2",
            DomainOrWorkgroup = "workgroup WORKGROUP",
            UserDomain = "ERBO2",
            UserName = "Erlend",
            SessionName = "Console",
            WindowsCaption = "Microsoft Windows 11 IoT Enterprise LTSC",
            WindowsDisplayVersion = "24H2",
            WindowsBuild = "26200",
            Uptime = new TimeSpan(0, 7, 12, 30),
            Networks = new List<NetLine> { new NetLine("Ethernet", "192.168.1.20", "192.168.1.1") },
            TailscaleInstalled = true,
            TailscaleAddress = "100.101.7.33",
            RdpDeny = 0,
            RdpPort = 3389,
            MemoryTotalBytes = 32UL * 1024 * 1024 * 1024,
            MemoryFreeBytes = 20UL * 1024 * 1024 * 1024,
            Cpu = " Intel(R) Core(TM) i7 ",
            Graphics = "NVIDIA GeForce RTX 3060",
            Disks = new List<DiskLine> { new DiskLine("C:", 21UL << 30, 237UL << 30), new DiskLine("D:", 400UL << 30, 1000UL << 30) },
            RodaVersion = "0.4 (build 2026-12-06)",
        };

        private static StampRow Row(List<StampRow> rows, string key) => rows.FirstOrDefault(r => r.Key == key);

        [Fact]
        public void Rows_come_in_W11PPIs_order_with_its_wording()
        {
            List<StampRow> rows = StampRows.Build(Pc(), Now, pe: false);
            Assert.Equal(new[] { "domain", "user", "windows", "uptime", "network", "tailscale", "rdp", "restartpending", "memory", "cpu", "graphics", "disks", "disks", "roda" },
                rows.Select(r => r.Key).ToArray());
            Assert.Equal("ERBO2\\Erlend   (Console)", Row(rows, "user").Value);
            Assert.Equal("Windows 11 IoT Enterprise LTSC 24H2  build 26200", Row(rows, "windows").Value);
            Assert.Equal("0d 7h 12m   (since 2026-12-06 14:17)", Row(rows, "uptime").Value);
            Assert.Equal("Ethernet: 192.168.1.20  gw 192.168.1.1", Row(rows, "network").Value);
            Assert.Equal("on, port 3389", Row(rows, "rdp").Value);
            Assert.Equal("12 GB used of 32 GB", Row(rows, "memory").Value);
            Assert.Equal("Intel(R) Core(TM) i7", Row(rows, "cpu").Value);
            Assert.Equal("C:  21 GB free of 237 GB  (8%)", Row(rows, "disks").Value);
            Assert.Equal(StampLevel.Warn, Row(rows, "disks").Level);   // under 10% free
            StampRow d = rows.Where(r => r.Key == "disks").Last();
            Assert.Equal("", d.Label);                                  // the second disk has no label of its own
            Assert.DoesNotContain(rows, r => r.Label == "Updated");     // live, so no "Updated" row
        }

        [Fact]
        public void No_W11PPI_files_no_W11PPI_rows()
        {
            List<StampRow> rows = StampRows.Build(Pc(), Now, false);
            foreach (string k in new[] { "accessguard", "passwords", "patch", "restarts", "diskerrors", "drivehealth" })
                Assert.Null(Row(rows, k));
        }

        [Fact]
        public void Remote_desktop_off_is_red_only_where_W11PPI_set_the_PC_up()
        {
            StampFacts f = Pc();
            f.RdpDeny = 1;
            Assert.Equal(StampLevel.Normal, Row(StampRows.Build(f, Now, false), "rdp").Level);
            f.W11ppiPresent = true;
            StampRow r = Row(StampRows.Build(f, Now, false), "rdp");
            Assert.Equal("OFF", r.Value);
            Assert.Equal(StampLevel.Bad, r.Level);
        }

        [Fact]
        public void No_network_is_red_and_link_local_says_so()
        {
            StampFacts f = Pc();
            f.Networks = new List<NetLine>();
            StampRow r = Row(StampRows.Build(f, Now, false), "network");
            Assert.Equal("NO NETWORK", r.Value);
            Assert.Equal(StampLevel.Bad, r.Level);

            f.Networks = new List<NetLine> { new NetLine("Wi-Fi", "169.254.3.4", null) };
            Assert.Equal("Wi-Fi: no address yet (169.254)", Row(StampRows.Build(f, Now, false), "network").Value);
        }

        [Fact]
        public void At_most_four_network_lines()
        {
            StampFacts f = Pc();
            f.Networks = Enumerable.Range(1, 6).Select(i => new NetLine("N" + i, "10.0.0." + i, null)).ToList();
            List<StampRow> net = StampRows.Build(f, Now, false).Where(r => r.Key == "network").ToList();
            Assert.Equal(4, net.Count);
            Assert.Equal("Network", net[0].Label);
            Assert.Equal("N2: 10.0.0.2", net[1].Value);
        }

        [Fact]
        public void Tailscale_without_an_address_is_yellow_and_absent_without_Tailscale()
        {
            StampFacts f = Pc();
            f.TailscaleAddress = null;
            StampRow r = Row(StampRows.Build(f, Now, false), "tailscale");
            Assert.Equal("installed, not connected", r.Value);
            Assert.Equal(StampLevel.Warn, r.Level);
            f.TailscaleInstalled = false;
            Assert.Null(Row(StampRows.Build(f, Now, false), "tailscale"));
        }

        [Fact]
        public void Restart_pending_is_yellow()
        {
            StampFacts f = Pc();
            f.RestartPending = true;
            StampRow r = Row(StampRows.Build(f, Now, false), "restartpending");
            Assert.Equal("YES (will not restart by itself)", r.Value);
            Assert.Equal(StampLevel.Warn, r.Level);
        }

        [Fact]
        public void RodaPE_shows_only_its_kinds()
        {
            List<StampRow> rows = StampRows.Build(Pc(), Now, pe: true);
            Assert.Equal(new[] { "network", "tailscale", "memory", "cpu", "graphics", "disks" }, rows.Select(r => r.Key).Distinct().ToArray());
        }

        [Fact]
        public void Ticked_off_kinds_are_hidden_with_all_their_lines()
        {
            List<StampRow> rows = StampRows.Build(Pc(), Now, false);
            List<StampRow> shown = StampRows.Visible(rows, StampRows.HiddenKinds("disks, CPU,nonsense"));
            Assert.DoesNotContain(shown, r => r.Key == "disks" || r.Key == "cpu");
            Assert.Contains(shown, r => r.Key == "memory");
        }

        [Fact]
        public void Ticking_kinds_writes_them_in_the_stamps_order()
        {
            string s = StampRows.WithKind(null, "disks", false);
            s = StampRows.WithKind(s, "domain", false);
            Assert.Equal("domain,disks", s);
            s = StampRows.WithKind(s, "domain", true);
            Assert.Equal("disks", s);
            Assert.Equal("", StampRows.WithKind(s, "disks", true));
        }

        [Fact]
        public void Every_kind_has_a_name_and_a_unique_key()
        {
            Assert.Equal(StampRows.Kinds.Count, StampRows.Kinds.Select(k => k.Key).Distinct().Count());
            Assert.All(StampRows.Kinds, k => Assert.False(string.IsNullOrWhiteSpace(k.Name)));
        }
    }
}
