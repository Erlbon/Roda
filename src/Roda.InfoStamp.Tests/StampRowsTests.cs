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
        private const ulong GiB = 1UL << 30;

        private static StampFacts Pc() => new StampFacts
        {
            HostName = "WORKSTATION",
            DomainOrWorkgroup = "workgroup WORKGROUP",
            UserDomain = "WORKSTATION",
            UserName = "alex",
            SessionName = "Console",
            WindowsCaption = "Microsoft Windows 11 IoT Enterprise LTSC",
            WindowsDisplayVersion = "24H2",
            WindowsBuild = "26200",
            Uptime = new TimeSpan(0, 7, 12, 30),
            Networks = new List<NetLine> { new NetLine("Ethernet", "192.0.2.20", "192.0.2.1") },
            TailscaleInstalled = true,
            TailscaleAddress = "100.64.0.33",
            RdpDeny = 0,
            RdpPort = 3389,
            MemoryTotalBytes = 32UL * GiB - 300UL * 1024 * 1024,
            MemoryFreeBytes = 20UL * GiB,
            MemoryInstalledBytes = 32UL * GiB,
            Cpu = " Intel(R) Core(TM) i7-8700 CPU @ 3.20GHz ",
            CpuCores = 6,
            CpuThreads = 12,
            CpuLoad = 0.123,
            Graphics = "NVIDIA GeForce RTX 3060",
            Disks = new List<DiskLine> { new DiskLine("C:", 21 * GiB, 237 * GiB, 1), new DiskLine("D:", 400 * GiB, 1000 * GiB, 0) },
            Drives = new List<DriveFact> { new DriveFact(0, "WDC WD10EZEX", 1000204886016, "Healthy"), new DriveFact(1, "Samsung SSD 970 EVO 250GB", 250059350016, "Healthy") },
            RodaVersion = "0.4.605",
            RodaVersionFull = "0.4.605+b12c0edb60",
        };

        private static StampRow Row(List<StampRow> rows, string key) => rows.FirstOrDefault(r => r.Key == key);

        [Fact]
        public void Rows_come_in_their_groups_in_order()
        {
            List<StampRow> rows = StampRows.Build(Pc(), Now, pe: false);
            Assert.Equal(new[] { "windows", "uptime", "roda", "network", "tailscale", "rdp", "cpu", "memory", "graphics", "disks", "disks", "disks", "disks" },
                rows.Select(r => r.Key).ToArray());
            Assert.Equal(new[] { "This PC", "Reach", "Load", "Storage" }, rows.Select(r => r.Group).Distinct().ToArray());
            Assert.DoesNotContain(rows, r => r.Label == "Updated");     // live, so no "Updated" row
        }

        [Fact]
        public void The_header_has_the_user_and_says_only_a_remote_session()
        {
            StampFacts f = Pc();
            Assert.Equal("WORKSTATION · alex", StampRows.Title(f, null));
            f.RemoteSession = true;
            Assert.Equal("WORKSTATION · alex, remotely connected", StampRows.Title(f, null));
            f.UserDomain = "CORP";
            f.UserName = "anna";
            Assert.Equal("WORKSTATION · CORP\\anna, remotely connected", StampRows.Title(f, null));
            Assert.Equal("WORKSTATION", StampRows.Title(f, new[] { "user" }));
        }

        [Fact]
        public void Domain_or_a_named_workgroup_but_not_the_default()
        {
            Assert.Null(StampRows.DomainRow("workgroup WORKGROUP"));
            StampRow w = StampRows.DomainRow("workgroup HOME");
            Assert.Equal("Workgroup", w.Label);
            Assert.Equal("HOME", w.Value);
            StampRow d = StampRows.DomainRow("corp.example");
            Assert.Equal("Domain", d.Label);
            Assert.Equal("corp.example", d.Value);
        }

        [Fact]
        public void Windows_says_its_edition_version_and_build()
            => Assert.Equal("11 IoT Enterprise LTSC 24H2 (26200)", Row(StampRows.Build(Pc(), Now, false), "windows").Value);

        [Theory]
        [InlineData(0, 7, 12, "7 h 12 min, since 14:18")]
        [InlineData(0, 0, 5, "5 min, since 21:25")]
        [InlineData(3, 4, 40, "3 d 4 h, since Thu 3 Dec 16:50")]
        [InlineData(2, 0, 10, "2 d, since Fri 4 Dec 21:20")]
        public void Uptime_leaves_out_zero_parts_and_todays_date(int d, int h, int m, string text)
            => Assert.Equal(text, StampRows.UptimeText(new TimeSpan(d, h, m, 0), Now));

        [Fact]
        public void Restart_pending_shows_only_when_pending()
        {
            StampFacts f = Pc();
            Assert.Null(Row(StampRows.Build(f, Now, false), "restartpending"));
            f.RestartPending = true;
            StampRow r = Row(StampRows.Build(f, Now, false), "restartpending");
            Assert.Equal("pending (will not restart by itself)", r.Value);
            Assert.Equal(StampLevel.Warn, r.Level);
        }

        [Fact]
        public void Roda_shows_the_version_and_copies_the_full_one()
        {
            StampRow r = Row(StampRows.Build(Pc(), Now, false), "roda");
            Assert.Equal("0.4.605", r.Value);
            Assert.Equal("0.4.605+b12c0edb60", r.CopyText);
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

        [Theory]
        [InlineData("vEthernet (Default Switch)", "Hyper-V Virtual Ethernet Adapter", true)]
        [InlineData("vEthernet (WSL)", "Hyper-V Virtual Ethernet Adapter #2", true)]
        [InlineData("Ethernet 3", "VirtualBox Host-Only Ethernet Adapter", true)]
        [InlineData("Ethernet", "Realtek PCIe GbE Family Controller", false)]
        [InlineData("Wi-Fi", "Intel(R) Wi-Fi 6 AX201 160MHz", false)]
        public void Virtual_adapters_are_left_out_of_network(string name, string description, bool isVirtual)
            => Assert.Equal(isVirtual, StampRows.IsVirtualAdapter(name, description));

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

        [Theory]
        [InlineData("AMD Ryzen 5 PRO 4650G with Radeon Graphics", 6, 12, "AMD Ryzen 5 PRO 4650G, 6 cores / 12 threads")]
        [InlineData("AMD Ryzen 7 3700X 8-Core Processor", 8, 16, "AMD Ryzen 7 3700X, 8 cores / 16 threads")]
        [InlineData("Intel(R) Core(TM) i7-8700 CPU @ 3.20GHz", 6, 12, "Intel Core i7-8700, 6 cores / 12 threads")]
        [InlineData("12th Gen Intel(R) Core(TM) i5-1235U", 10, 12, "12th Gen Intel Core i5-1235U, 10 cores / 12 threads")]
        [InlineData("Intel(R) Celeron(R) N4020 CPU @ 1.10GHz", 2, 2, "Intel Celeron N4020, 2 cores")]
        [InlineData("", null, null, "?")]
        public void Cpu_name_is_trimmed_and_has_its_cores(string name, int? cores, int? threads, string text)
            => Assert.Equal(text, StampRows.CpuText(name, cores, threads));

        [Fact]
        public void Cpu_and_memory_have_a_figure_and_a_bar()
        {
            List<StampRow> rows = StampRows.Build(Pc(), Now, false);
            StampRow cpu = Row(rows, "cpu");
            Assert.Equal("12 %", cpu.Figure);
            Assert.Equal(StampBar.Fill, cpu.Bar);
            Assert.Equal(0.123, cpu.BarValue.Value, 3);
            StampRow mem = Row(rows, "memory");
            Assert.Equal("12 GB used of 32 GB", mem.Value);   // of the installed 32, not the 31.7 Windows can use
            Assert.Equal("37 %", mem.Figure);
            Assert.Equal(StampLevel.Normal, mem.Level);
        }

        [Fact]
        public void A_busy_cpu_or_full_memory_is_yellow_and_no_reading_has_no_bar()
        {
            StampFacts f = Pc();
            f.CpuLoad = 0.95;
            f.MemoryFreeBytes = 1 * GiB;
            List<StampRow> rows = StampRows.Build(f, Now, false);
            Assert.Equal(StampLevel.Warn, Row(rows, "cpu").Level);
            Assert.Equal(StampLevel.Warn, Row(rows, "memory").Level);
            f.CpuLoad = null;
            StampRow cpu = Row(StampRows.Build(f, Now, false), "cpu");
            Assert.Null(cpu.Figure);
            Assert.Null(cpu.BarValue);
        }

        [Fact]
        public void Temperatures_are_lines_under_the_cpu_and_the_graphics_card()
        {
            StampFacts f = Pc();
            Assert.Null(Row(StampRows.Build(f, Now, false), "temperature"));   // no sensor program, no CPU line
            f.CpuTemperature = 48.4;
            f.GpuTemperature = 86;
            List<StampRow> rows = StampRows.Build(f, Now, false);
            Assert.Equal(new[] { "cpu", "temperature", "memory", "graphics", "temperature" }, rows.Where(r => r.Group == "Load").Select(r => r.Key).ToArray());
            List<StampRow> t = rows.Where(r => r.Key == "temperature").ToList();
            Assert.Equal("48 °C", t[0].Figure);
            Assert.True(t[0].Sub);
            Assert.Equal(StampBar.Heat, t[0].Bar);
            Assert.Equal(StampLevel.Warn, t[1].Level);   // from 85 °C
            Assert.DoesNotContain(StampRows.Visible(rows, StampRows.HiddenKinds("temperature")), r => r.Key == "temperature");
        }

        [Fact]
        public void Storage_puts_each_drive_with_its_volumes_under_it()
        {
            string health = "{ \"disks\": [ { \"name\": \"WDC WD10EZEX\", \"temperature\": 33, \"problems\": [] }, { \"name\": \"Samsung SSD 970 EVO 250GB\", \"temperature\": 0, \"problems\": [] } ] }";
            StampFacts f = Pc();
            f.HealthDisksJson = health;
            List<StampRow> s = StampRows.Build(f, Now, false).Where(r => r.Group == "Storage").ToList();
            // the drive with C: comes first, whatever its number
            Assert.Equal(new[] { "Samsung 250 GB", "C:", "WDC 1 TB", "D:" }, s.Select(r => r.Label).ToArray());
            Assert.Equal("healthy", s[0].Value);           // the Samsung reports no temperature (0 in W11PPI's file)
            Assert.Equal("healthy, 33 °C", s[2].Value);
            Assert.False(s[0].Sub);
            Assert.True(s[1].Sub);
            Assert.Equal("21 GB free of 237 GB", s[1].Value);
            Assert.Equal("9 %", s[1].Figure);
            Assert.Equal(StampLevel.Warn, s[1].Level);     // under 10 % free
            Assert.Equal(0.91, s[1].BarValue.Value, 2);    // the bar shows how full it is
            Assert.DoesNotContain(s, r => r.Value.Contains("drive(s)"));
        }

        [Fact]
        public void A_drive_with_problems_is_red_and_a_drive_Windows_warns_about_is_yellow()
        {
            string health = "{ \"disks\": [ { \"name\": \"WDC WD10EZEX\", \"problems\": [ \"wear 92%\", \"hot\" ] } ] }";
            List<StampRow> s = StampRows.Storage(
                new List<DriveFact> { new DriveFact(0, "WDC WD10EZEX", 1000204886016, "Healthy"), new DriveFact(1, "KINGSTON SA400", 480103981056, "Warning") },
                new List<DiskLine>(), W11ppiStatus.HealthDisks(health));
            Assert.Equal("wear 92%, hot", s[0].Value);
            Assert.Equal(StampLevel.Bad, s[0].Level);
            Assert.Equal("Kingston 480 GB", s[1].Label);
            Assert.Equal("warning", s[1].Value);
            Assert.Equal(StampLevel.Warn, s[1].Level);
        }

        [Fact]
        public void Without_the_drive_list_the_volumes_stand_alone()
        {
            List<StampRow> s = StampRows.Storage(null, new List<DiskLine> { new DiskLine("C:", 100 * GiB, 200 * GiB) },
                W11ppiStatus.HealthDisks("{ \"disks\": [ { \"name\": \"Samsung 840\", \"problems\": [ \"hot\" ] } ] }"));
            Assert.Equal("C:", s[0].Label);
            Assert.False(s[0].Sub);
            Assert.Equal("Samsung 840", s[1].Label);
            Assert.Equal(StampLevel.Bad, s[1].Level);
        }

        [Theory]
        [InlineData("KINGSTON SFYRS1000G", 1000204886016UL, "Kingston 1 TB")]
        [InlineData("Samsung SSD 840 EVO 500GB", 500107862016UL, "Samsung 500 GB")]
        [InlineData("ST2000DM008-2FR102", 2000398934016UL, "ST2000DM008-2FR102 2 TB")]
        [InlineData("WDC WD15EARS", 1500301910016UL, "WDC 1.5 TB")]
        public void Drive_label_is_maker_and_size(string model, ulong size, string label)
            => Assert.Equal(label, StampRows.DriveLabel(model, size));

        [Fact]
        public void RodaPE_shows_only_its_kinds()
        {
            List<StampRow> rows = StampRows.Build(Pc(), Now, pe: true);
            Assert.Equal(new[] { "network", "tailscale", "cpu", "memory", "graphics", "disks" }, rows.Select(r => r.Key).Distinct().ToArray());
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
        public void A_whole_group_can_be_ticked_off_and_on()
        {
            string s = StampRows.WithKinds("disks", StampRows.KindsOf("Reach"), false);
            Assert.Equal("network,tailscale,rdp,accessguard,disks", s);
            Assert.Equal("disks", StampRows.WithKinds(s, StampRows.KindsOf("Reach"), true));
        }

        [Fact]
        public void A_toggle_on_a_half_ticked_group_ticks_all_its_rows_on()
        {
            List<string> reach = StampRows.KindsOf("Reach").ToList();
            string half = StampRows.WithKind(null, reach[0], false);
            // WPF's next state for a half tick is off, yet all the rows must come on
            Assert.True(StampRows.GroupShownAfterToggle(half, reach, false));
            Assert.False(StampRows.GroupShownAfterToggle(null, reach, false));
            Assert.True(StampRows.GroupShownAfterToggle(StampRows.WithKinds(null, reach, false), reach, true));
        }

        [Fact]
        public void Every_kind_has_a_name_a_unique_key_and_a_known_group()
        {
            Assert.Equal(StampRows.Kinds.Count, StampRows.Kinds.Select(k => k.Key).Distinct().Count());
            Assert.All(StampRows.Kinds, k => Assert.False(string.IsNullOrWhiteSpace(k.Name)));
            Assert.All(StampRows.Kinds.Where(k => k.Key != "user"), k => Assert.Contains(k.Group, StampRows.Groups));
        }

        [Fact]
        public void W11ppis_rows_sit_where_one_looks_for_them_and_no_W11PPI_heading()
        {
            var f = new StampFacts
            {
                Uptime = TimeSpan.FromHours(2),
                RdpDeny = 0,
                RdpPort = 3389,
                AccessGuardJson = "{ \"lastRun\": \"2026-12-06T21:20:00\", \"mode\": \"repair\" }",
                HealthEventsJson = "{ \"unexpected_count\": 2, \"last_unexpected\": \"2026-12-05T17:50:33\", \"disk_error_count\": 1, \"last_disk_error\": \"2026-12-05T17:00:00\" }",
                PatchTaskExists = true,
            };
            List<StampRow> rows = StampRows.Build(f, Now, false);
            Assert.DoesNotContain("W11PPI", rows.Select(r => r.Group));
            Assert.Equal(new[] { "uptime", "restarts" }, rows.Where(r => r.Group == "This PC").Select(r => r.Key).ToArray());
            int rdp = rows.FindIndex(r => r.Key == "rdp");
            Assert.Equal("accessguard", rows[rdp + 1].Key);
            Assert.Equal("Reach", rows[rdp + 1].Group);
            Assert.Equal("diskerrors", rows.Last(r => r.Group == "Storage").Key);
            Assert.Equal("Updates", rows.Single(r => r.Key == "patch").Label);
            Assert.Equal("Security", rows.Last().Group);
            // the groups come in one run each, as the stamp draws its headings
            string[] order = rows.Select(r => r.Group).Where(g => g.Length > 0).ToArray();
            Assert.Equal(order.Distinct().ToArray(), order.Where((g, i) => i == 0 || order[i - 1] != g).ToArray());
        }

        [Fact]
        public void Video_memory_is_a_line_under_graphics_with_a_bar()
        {
            const ulong gib = 1024UL * 1024 * 1024;
            StampRow r = StampRows.VideoMemoryRow(8 * gib, 1397968896);
            Assert.Equal("video memory 1.3 GB used of 8 GB", r.Value);
            Assert.Equal("16 %", r.Figure);
            Assert.True(r.Sub);
            Assert.Equal(StampBar.Fill, r.Bar);
            Assert.Equal(StampLevel.Normal, r.Level);
            Assert.Equal(StampLevel.Warn, StampRows.VideoMemoryRow(8 * gib, 15 * gib / 2).Level);
            Assert.Equal("video memory 12 GB used of 24 GB", StampRows.VideoMemoryRow(24 * gib, 12 * gib).Value);
            Assert.Null(StampRows.VideoMemoryRow(null, 5));
            Assert.Null(StampRows.VideoMemoryRow(8 * gib, null));

            var f = new StampFacts { Graphics = "AMD Radeon RX 6600", GpuMemoryTotalBytes = 8 * gib, GpuMemoryUsedBytes = gib, GpuTemperature = 54 };
            List<StampRow> rows = StampRows.Build(f, new DateTime(2026, 12, 7, 20, 0, 0), pe: false);
            int g = rows.FindIndex(x => x.Key == "graphics");
            Assert.Equal("vram", rows[g + 1].Key);
            Assert.Equal("temperature", rows[g + 2].Key);
        }
    }
}
