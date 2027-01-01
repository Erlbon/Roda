// Roda addition (23 Dec 2026, roadmap 3r). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using Xunit;

namespace Roda.Machines.Tests
{
    /// <summary>Who is connected to this PC: from Windows' TCP table to the bars. Addresses are from the documentation ranges.</summary>
    public class IncomingTests
    {
        private static readonly Dictionary<int, string> Programs = new Dictionary<int, string>
        {
            [4] = "System", [10] = "svchost", [20] = "filezilla-server", [30] = "com.docker.backend", [40] = "jellyfin", [50] = "sshd", [60] = "Quadrum",
        };

        private static TcpEntry Listen(int port, int pid, string on = "0.0.0.0") => new TcpEntry(true, IPAddress.Parse(on), port, IPAddress.Any, pid);
        private static TcpEntry From(string remote, int port, int pid) => new TcpEntry(false, IPAddress.Parse("192.168.1.2"), port, IPAddress.Parse(remote), pid);

        private static Machine Container(string name, int port, string project = null, string address = "0.0.0.0") => new Machine
        {
            Id = "container:" + name, Kind = MachineKind.Container, InternalName = name, State = MachineState.Running, Engine = "Docker",
            Container = new ContainerInfo { Project = project, Ports = { new ContainerPort(address, port, 80) } },
        };

        private static IncomingReading Read(MachinesSnapshot snap, params TcpEntry[] table) =>
            Incoming.Read(table, pid => Programs.GetValueOrDefault(pid), new HashSet<IPAddress> { IPAddress.Parse("192.168.1.2") }, snap ?? new MachinesSnapshot(), new[] { "Media", "Photos" });

        [Fact]
        public void EachServiceInUseIsOneBarAndThoseThatReachThePcComeFirst()
        {
            var snap = new MachinesSnapshot
            {
                Containers = { Container("music", 9000), Container("peers", 2234) },
                IncomingSessions = { new IncomingSession { SessionId = 3, UserName = "ann", ClientName = "laptop", ClientAddress = "192.168.1.9" } },
            };
            var table = new List<TcpEntry> { Listen(445, 4), Listen(21, 20), Listen(9000, 30), Listen(2234, 30), Listen(8096, 40), From("192.168.1.9", 445, 4), From("192.168.1.9", 445, 4), From("192.168.1.7", 9000, 30), From("203.0.113.5", 21, 20) };
            table.AddRange(Enumerable.Range(1, 65).Select(i => From("198.51.100." + i, 2234, 30)));
            var bars = Incoming.Bars(Read(snap, table.ToArray()));
            Assert.Equal(new[]
            {
                ("Remote Desktop", "ann from laptop", true), ("Shared folders", "laptop", true),   // the name it gave Remote Desktop
                ("FTP", "203.0.113.5", true), ("Containers", "music: 1 device, peers: 65 devices", false),
            }, bars.Select(b => (b.Title, b.Text, b.IsControl)));
            Assert.Equal(3, bars[0].SessionId);
        }

        [Fact]
        public void QuadrumTellsWhoIsInAndOneOfThemCanBeDisconnected()
        {
            static QuadrumVisitor Visitor(int id, string name) => new QuadrumVisitor(false, id, name, "::ffff:192.168.1." + id, new DateTime(2026, 12, 30, 21, 5, 0), true);
            var table = new[] { Listen(39481, 60), From("192.168.1.7", 39481, 60), From("192.168.1.8", 39481, 60) };
            IncomingReading With(QuadrumSharing sharing) =>
                Incoming.Read(table, pid => Programs[pid], new HashSet<IPAddress>(), new MachinesSnapshot(), new string[0], () => sharing);

            var one = With(new QuadrumSharing(true, true, new List<QuadrumVisitor> { Visitor(7, "anna-pc") }));   // .8 still waits to be let in
            var bar = Incoming.Bars(one).Single();
            Assert.Equal(("Quadrum", "anna-pc", true, 7), (bar.Title, bar.Text, bar.IsControl, bar.Visitor.Id));
            Assert.Equal("192.168.1.7", one.Uses.Single().Devices.Single().Address);

            var two = Incoming.Bars(With(new QuadrumSharing(true, true, new List<QuadrumVisitor> { Visitor(7, "anna-pc"), Visitor(8, "bo-pc") }))).Single();
            Assert.Equal(("anna-pc and 1 more", null), (two.Text, two.Visitor));

            var old = Incoming.Bars(With(new QuadrumSharing(false, false, new List<QuadrumVisitor>()))).Single();   // a Quadrum that cannot tell
            Assert.Equal(("192.168.1.7 and 1 more", null), (old.Text, old.Visitor));
            Assert.Null(Read(null, Listen(8096, 40)).Sharing);
        }

        [Fact]
        public void SeveralDevicesAreOneBarWithoutDisconnect()
        {
            var snap = new MachinesSnapshot { IncomingSessions = { new IncomingSession { SessionId = 3, UserName = "ann", ClientName = "a" }, new IncomingSession { SessionId = 4, UserName = "bo", ClientName = "b" } } };
            var bar = Incoming.Bars(Read(snap)).Single();
            Assert.Equal("ann from a and 1 more", bar.Text);
            Assert.Equal(0, bar.SessionId);
        }

        [Fact]
        public void OnlyConnectionsFromOutsideToAPortThatListensCount()
        {
            var reading = Read(null, Listen(445, 4), Listen(8096, 40), Listen(135, 10), Listen(7000, 40, "127.0.0.1"),
                From("127.0.0.1", 8096, 40), From("192.168.1.2", 445, 4),   // this PC itself
                From("::ffff:192.168.1.2", 445, 4),
                From("203.0.113.5", 51000, 40),                             // a connection that this PC made
                From("192.168.1.7", 135, 10));                              // Windows' own
            Assert.Empty(reading.Uses);
            Assert.Equal(new[] { IncomingKind.SharedFolders, IncomingKind.Programs }, reading.Open.Select(d => d.Kind));
            Assert.Equal("Media, Photos", reading.Open[0].Part);
            Assert.Equal(new[] { 8096 }, reading.Open[1].Ports);   // not the one that answers this PC only
        }

        [Fact]
        public void AnFtpServersDataConnectionCountsThoughItsPortNoLongerListens() =>
            Assert.Equal(IncomingKind.Ftp, Read(null, Listen(21, 20), From("192.168.1.7", 50123, 20)).Uses.Single().Kind);

        [Fact]
        public void AContainerIsNamedAsItsLineIsAndOneForThisPcOnlyIsNotOpen()
        {
            var snap = new MachinesSnapshot { Containers = { Container("photos-server", 2283, "photos"), Container("photos-db", 5432, "photos"), Container("test", 2293, null, "127.0.0.1") } };
            var reading = Read(snap, Listen(2283, 30), Listen(2293, 30, "127.0.0.1"), From("192.168.1.7", 2283, 30));
            Assert.Equal("photos", reading.Uses.Single().Part);
            Assert.Equal("photos", reading.Open.Single().Part);
        }

        [Fact]
        public void ATailscaleNameWinsAndTheSameDeviceOverTwoAddressesIsOne()
        {
            var peer = new TailscalePeer { HostName = "laptop", Addresses = { "100.64.0.9" } };
            var snap = new MachinesSnapshot { TailscalePeers = new List<TailscalePeer> { peer }, IncomingSessions = { new IncomingSession { UserName = "ann", ClientName = "LAPTOP", TailscalePeerName = "laptop", ClientAddress = "192.168.1.9" } } };
            var use = Read(snap, Listen(445, 4), From("100.64.0.9", 445, 4), From("192.168.1.9", 445, 4)).Uses.Single(u => u.Kind == IncomingKind.SharedFolders);
            Assert.Equal("laptop", use.Devices.Single().Shown);
        }

        [Theory]
        [InlineData("192.168.1.7", false)]
        [InlineData("172.20.0.3", false)]
        [InlineData("172.40.0.3", true)]
        [InlineData("100.64.0.9", false)]
        [InlineData("100.128.0.9", true)]
        [InlineData("::ffff:10.0.0.1", false)]
        [InlineData("fe80::1", false)]
        [InlineData("fd7a::1", false)]
        [InlineData("2001:db8::1", true)]
        public void AnAddressIsPublicOrNot(string address, bool expected) => Assert.Equal(expected, Incoming.IsPublic(IPAddress.Parse(address)));

        [Fact]
        public void ARowOfWindowsTableIsReadAndAClosingConnectionIsLeftOut()
        {
            byte[] row = { 5, 0, 0, 0, 192, 168, 1, 2, 0x01, 0xBD, 0, 0, 192, 168, 1, 9, 0xC0, 0x01, 0, 0, 4, 0, 0, 0 };
            Assert.Equal(new TcpEntry(false, IPAddress.Parse("192.168.1.2"), 445, IPAddress.Parse("192.168.1.9"), 4), Incoming.Entry(row, false));
            row[0] = 8;
            Assert.Null(Incoming.Entry(row, false));
        }

        [Fact]
        public void WhileTheMenuIsOpenABarKeepsItsPlaceAndANewOneComesLast()
        {
            static IncomingBar Bar(IncomingKind kind, string text) => new IncomingBar(kind, kind.ToString(), text);
            var list = new IncomingBarList();
            list.Update(new List<IncomingBar> { Bar(IncomingKind.SharedFolders, "a"), Bar(IncomingKind.Containers, "b") });
            var now = list.Update(new List<IncomingBar> { Bar(IncomingKind.RemoteDesktop, "c"), Bar(IncomingKind.Containers, "d") });
            Assert.Equal(new[] { ("a", true), ("d", false), ("c", false) }, now.Select(b => (b.Text, b.Ended)));
            list.Clear();   // the menu is opened again
            Assert.Equal(new[] { IncomingKind.RemoteDesktop }, list.Update(new List<IncomingBar> { Bar(IncomingKind.RemoteDesktop, "c") }).Select(b => b.Kind));
        }

        [Fact]
        public void ADeviceIsToldAboutOnceAndTheInternetOnceADay()
        {
            var rule = new NewDeviceRule();
            var known = new List<string> { "tv" };
            var day = new DateTime(2026, 12, 23, 10, 0, 0);
            List<string> Told(DateTime when, params string[] addresses)
            {
                var table = addresses.Select(a => From(a, 21, 20)).Prepend(Listen(21, 20)).ToArray();
                var told = rule.Check(Read(null, table), known, when, out var learned);
                known.AddRange(learned);
                return told.Select(t => t.device.Shown).ToList();
            }
            Assert.Equal(new[] { "192.168.1.7" }, Told(day, "192.168.1.7"));
            Assert.Empty(Told(day.AddMinutes(1), "192.168.1.7"));
            Assert.Equal(new[] { "203.0.113.5" }, Told(day, "203.0.113.5"));
            Assert.Empty(Told(day.AddHours(1), "203.0.113.6"));
            Assert.Equal(new[] { "203.0.113.6" }, Told(day.AddDays(1), "203.0.113.6"));
            Assert.Equal(new[] { "tv", "192.168.1.7" }, known);   // addresses on the internet are not kept
        }

        [Fact]
        public void StoppingADistributionTakesTheContainersInItDown()
        {
            Machine In(string program, string distribution, MachineState state = MachineState.Running) => new Machine { Kind = MachineKind.Container, State = state, Container = new ContainerInfo { Program = new ContainerProgram { Name = program, Distribution = distribution } } };
            var all = new[] { In("Docker Desktop", null), In("Docker Desktop", null, MachineState.Off), In("Docker (own)", "own") };
            Assert.Single(Containers.RunningIn(new Machine { InternalName = "own" }, all));
            Assert.Same(all[0], Containers.RunningIn(new Machine { InternalName = "docker-desktop" }, all).Single());
            Assert.Empty(Containers.RunningIn(new Machine { InternalName = "Ubuntu" }, all));
        }

        [Theory]
        [InlineData("{\"done\":true,\"linux\":\"ubuntu\",\"distro\":\"Ubuntu-24.04\"}", "Ubuntu-24.04")]
        [InlineData("{\"done\":true,\"linux\":\"kiri\",\"distro\":\"kiri\"}", "kiri")]
        [InlineData("{\"distro\":null}", "kiri")]
        [InlineData("not json", "kiri")]
        public void KirisContainersStopWithTheDistributionItsSetupChose(string setupJson, string distribution)
        {
            Assert.Equal(distribution, Containers.KiriDistribution(setupJson));
            var web = new Machine { Kind = MachineKind.Container, State = MachineState.Running, Container = new ContainerInfo { Program = new ContainerProgram { Name = "Kiri", Distribution = Containers.KiriDistribution(setupJson) } } };
            Assert.Single(Containers.RunningIn(new Machine { InternalName = distribution }, new[] { web }));
            Assert.Empty(Containers.RunningIn(new Machine { InternalName = "Debian" }, new[] { web }));
        }
    }
}
