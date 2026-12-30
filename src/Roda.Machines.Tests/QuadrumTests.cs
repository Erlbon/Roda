// Roda addition (13 Dec 2026, Spoke-Quadrum Slice 1: 2560A, 2579A, 2633A, 2910A-2915A).
// Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Threading.Tasks;
using Roda.Machines;
using Roda.Common.Spokes;
using Xunit;

namespace Roda.Machines.Tests
{
    public sealed class QuadrumTests
    {
        [Theory]
        [InlineData("10.0.0.5", 0, "10.0.0.5", 5900)]
        [InlineData("10.0.0.5:5905", 0, "10.0.0.5", 5905)]
        [InlineData("10.0.0.5:2", 0, "10.0.0.5", 5902)]
        [InlineData("10.0.0.5::5910", 0, "10.0.0.5", 5910)]
        [InlineData("[::1]:5901", 0, "::1", 5901)]
        [InlineData("lab.local", 5907, "lab.local", 5907)]
        [InlineData("fd7a:115c:a1e0::1", 0, "fd7a:115c:a1e0::1", 5900)]
        [InlineData("2001:db8::", 0, "2001:db8::", 5900)]
        public void ParseHostPort_HandlesStandardVncForms(string address, int explicitPort, string expectedHost, int expectedPort)
        {
            var (host, port) = QuadrumLauncher.ParseHostPort(address, explicitPort);
            Assert.Equal(expectedHost, host);
            Assert.Equal(expectedPort, port);
        }

        [Fact]
        public void RemoteComputer_VncProtocolMapsToVncKind()
        {
            var pc = new RemoteComputer { Protocol = "vnc", Name = "Lab", Address = "10.0.0.8:5901" };
            Assert.Equal(MachineKind.Vnc, pc.Kind);

            var store = new MachinesStore(null);
            store.Update(d => d.Computers.Add(pc));
            var machines = store.RemoteMachines();
            Assert.Single(machines);
            Assert.Equal(MachineKind.Vnc, machines[0].Kind);
            Assert.True(machines[0].IsRemote);
            Assert.Equal("VNC", MachineSearch.KindWord(machines[0]));
        }

        [Fact]
        public void ExitAlert_NormalCloseReturnsNull_UnexpectedExitOffersReconnect()
        {
            var m = new Machine { Id = "remote:1", Kind = MachineKind.Vnc, InternalName = "Home Lab" };
            bool retried = false;

            Assert.Null(QuadrumLauncher.ExitAlert(m, QuadrumLauncher.NormalCloseExitCode, () => retried = true));

            var lost = QuadrumLauncher.ExitAlert(m, QuadrumLauncher.ConnectionLostExitCode, () => retried = true);
            Assert.NotNull(lost);
            Assert.True(lost.IsFailure);
            Assert.Equal("Reconnect", lost.ActionText);
            Assert.Contains("dropped", lost.Message);
            lost.Action();
            Assert.True(retried);
        }

        [Fact]
        public void ThemeToken_MatchesMetalLightAndDark()
        {
            Assert.Equal("metal-light", QuadrumLauncher.ThemeToken("Metal Light"));
            Assert.Equal("metal-light", QuadrumLauncher.ThemeToken("Light"));
            Assert.Equal("dark", QuadrumLauncher.ThemeToken("Dark"));
            Assert.Equal("dark", QuadrumLauncher.ThemeToken("Metal Dark"));
        }

        [Fact]
        public void QemuCommandLine_AddsLoopbackVncWhenVncPortIsSet()
        {
            var cfg = new QemuMachineConfig { Name = "Ubuntu", Firmware = "older", MemoryMb = 2048, Processors = 2 };
            var args = QemuCommandLine.Build(cfg, "C:\\Machines\\Ubuntu", new QemuRunOptions { Whpx = false, VncPort = 5912 });
            int idx = args.IndexOf("-vnc");
            Assert.True(idx >= 0 && idx + 1 < args.Count);
            Assert.Equal("127.0.0.1:12", args[idx + 1]);
        }

        [Fact]
        public void RemoteComputer_QuadrumProtocolMapsToQuadrumKindAndParsesDefaultPort()
        {
            var pc = new RemoteComputer { Protocol = "quadrum", Name = "Home PC", Address = "100.64.0.12" };
            Assert.Equal(MachineKind.Quadrum, pc.Kind);

            var store = new MachinesStore(null);
            store.Update(d => d.Computers.Add(pc));
            var machines = store.RemoteMachines();
            Assert.Single(machines);
            Assert.Equal(MachineKind.Quadrum, machines[0].Kind);
            Assert.True(machines[0].IsRemote);
            Assert.Equal("Quadrum", MachineSearch.KindWord(machines[0]));

            var (host, port) = QuadrumLauncher.ParseHostPort(pc.Address, pc.Port, 39481);
            Assert.Equal("100.64.0.12", host);
            Assert.Equal(39481, port);

            // Non-VNC default ports must not shift small port numbers by +5900
            var (rdpHost, rdpPort) = QuadrumLauncher.ParseHostPort("10.0.0.9:3390", 0, 3389);
            Assert.Equal("10.0.0.9", rdpHost);
            Assert.Equal(3390, rdpPort);
        }

        [Theory]
        [InlineData(false, true)]
        [InlineData(true, true)]
        [InlineData(false, false)]
        public void WhatAnswers_TellsQuadrumFromRemoteDesktop(bool quadrum, bool rdp)
        {
            var onQuadrum = new TcpListener(IPAddress.Loopback, 0);
            var onRdp = new TcpListener(IPAddress.Loopback, 0);
            onQuadrum.Start();
            onRdp.Start();
            int quadrumPort = ((IPEndPoint)onQuadrum.LocalEndpoint).Port, rdpPort = ((IPEndPoint)onRdp.LocalEndpoint).Port;
            if (!quadrum) onQuadrum.Stop();
            if (!rdp) onRdp.Stop();
            try { Assert.Equal((quadrum, rdp), QuadrumLauncher.WhatAnswers("127.0.0.1", quadrumPort, rdpPort)); }
            finally { onQuadrum.Stop(); onRdp.Stop(); }
        }

        [Theory]
        [InlineData(true)]
        [InlineData(false)]
        public async Task AnswersThroughTunnel_SeesThatTheFarEndRefused(bool farEndThere)
        {
            var tunnel = new TcpListener(IPAddress.Loopback, 0);
            tunnel.Start();
            var accepted = tunnel.AcceptTcpClientAsync();
            if (!farEndThere) _ = accepted.ContinueWith(t => t.Result.Close());
            try { Assert.Equal(farEndThere, QuadrumLauncher.AnswersThroughTunnel(((IPEndPoint)tunnel.LocalEndpoint).Port)); }
            finally { tunnel.Stop(); (await accepted).Dispose(); }
        }

        [Fact]
        public void RdpFileText_Writes2562ADeviceChoicesAnd2566ANlaAndDropsPasswords()
        {
            var devices = new RemoteDeviceOptions
            {
                Clipboard = true,
                AudioPlayback = false,
                Microphone = true,
                Printers = true,
                SmartCards = false,
                Usb = true,
                Drives = new List<string> { "C:", "D:" },
            };

            string existing = "screen mode id:i:2\r\npassword 51:b:deadbeef\r\nredirectclipboard:i:0\r\n";
            string text = RemoteParse.RdpFileText(existing, "office.local", "alex", devices);

            Assert.Contains("full address:s:office.local", text);
            Assert.Contains("username:s:alex", text);
            Assert.Contains("screen mode id:i:2", text);
            Assert.DoesNotContain("password 51", text);
            Assert.Contains("enablecredsspsupport:i:1", text);
            Assert.Contains("authentication level:i:2", text);
            Assert.Contains("redirectclipboard:i:1", text);
            Assert.DoesNotContain("redirectclipboard:i:0", text);
            Assert.Contains("audiomode:i:2", text);
            Assert.Contains("audiocapturemode:i:1", text);
            Assert.Contains("redirectprinters:i:1", text);
            Assert.Contains("redirectsmartcards:i:0", text);
            Assert.Contains("drivestoredirect:s:C:;D:;", text);
            Assert.Contains("devicestoredirect:s:*", text);
        }

        [Fact]
        public void BuildSessionJson_SerializesRdpAndDevicesWithoutPasswords()
        {
            string json = QuadrumLauncher.BuildSessionJson(new QuadrumSessionFile
            {
                Protocol = "rdp",
                MachineId = "remote:42",
                Title = "Work PC",
                Host = "192.168.1.50",
                Port = 3389,
                Username = "alex",
                Theme = "metal-light",
                Devices = new RemoteDeviceOptions { Clipboard = true, VncClipboard = true, AudioPlayback = true, Printers = true },
            });

            Assert.Contains("\"protocol\": \"rdp\"", json);
            Assert.Contains("\"username\": \"alex\"", json);
            Assert.Contains("\"printers\": true", json);
            Assert.Contains("\"vncClipboard\": true", json);
            Assert.DoesNotContain("password", json, System.StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void RdpFileText_Writes2563AScreensAnd2567ARdGateway()
        {
            var screens = new RemoteScreenOptions { Mode = "selected", MonitorIndices = new List<int> { 2, 0 } };
            var gw = new RemoteGateway { Kind = "rdg", Name = "Office GW", Host = "rdg.company.example", User = "alex" };

            string text = RemoteParse.RdpFileText(
                "use multimon:i:0\r\ngatewayhostname:s:old.example\r\n",
                "work.internal",
                "alex",
                new RemoteDeviceOptions(),
                screens,
                gw);

            Assert.Contains("use multimon:i:1", text);
            Assert.Contains("selectedmonitors:s:0,2", text);
            Assert.Contains("gatewayhostname:s:rdg.company.example", text);
            Assert.Contains("gatewayusagemethod:i:1", text);
            Assert.Contains("gatewaycredentialssource:i:4", text);
            Assert.DoesNotContain("old.example", text);
        }

        [Fact]
        public void SshTargetAndTunnel_Support2567ASshJumpHost()
        {
            var jump = new RemoteGateway { Kind = "ssh-jump", Name = "Bastion", Host = "bastion.example", User = "ops", Port = 2222 };
            var sshPc = new RemoteComputer { Protocol = "ssh", Address = "10.20.0.5", User = "alex" };

            Assert.Equal("ops@bastion.example:2222", SshTunnel.FormatJumpSpec(jump));
            Assert.Equal("-J ops@bastion.example:2222 alex@10.20.0.5", RemoteParse.SshTarget(sshPc, jump));

            string tunnelArgs = string.Join(" ", SshTunnel.BuildTunnelArgs(54321, "10.20.0.8", 3389, jump));
            Assert.Contains("-L 127.0.0.1:54321:10.20.0.8:3389", tunnelArgs);
            Assert.Contains("-p 2222", tunnelArgs);
            Assert.EndsWith("-- ops@bastion.example", tunnelArgs);
        }

        [Fact]
        public void A_hostile_address_never_becomes_ssh_options()
        {
            var jump = new RemoteGateway { Host = "bastion.example", User = "ops", Port = 22 };
            Assert.Null(SshTunnel.BuildTunnelArgs(54321, "x -o ProxyCommand=calc", 3389, jump));
            Assert.Null(SshTunnel.BuildTunnelArgs(54321, "-oProxyCommand=calc", 3389, jump));
            Assert.Null(SshTunnel.BuildTunnelArgs(54321, "10.20.0.8", 3389, new RemoteGateway { Host = "a -o X=y", User = "ops" }));
            Assert.Null(SshTunnel.BuildTunnelArgs(54321, "10.20.0.8", 3389, new RemoteGateway { Host = "bastion.example", User = "o ps" }));
        }

        [Fact]
        public void WakeOnLan_ParsesFormatsAndBuilds102ByteMagicPacket()
        {
            Assert.True(WakeOnLan.TryParseMac("aa:bb:cc:dd:ee:01", out byte[] mac1));
            Assert.Equal("AA:BB:CC:DD:EE:01", WakeOnLan.FormatMac(mac1));

            Assert.True(WakeOnLan.TryParseMac("aa-bb-cc-dd-ee-01", out byte[] mac2));
            Assert.Equal(mac1, mac2);

            Assert.True(WakeOnLan.TryParseMac("aabbccddee01", out byte[] mac3));
            Assert.Equal(mac1, mac3);

            Assert.False(WakeOnLan.TryParseMac("00:00:00:00:00:00", out _));
            Assert.False(WakeOnLan.TryParseMac("FF:FF:FF:FF:FF:FF", out _));
            Assert.False(WakeOnLan.TryParseMac("not-a-mac", out _));

            byte[] packet = WakeOnLan.BuildMagicPacket(mac1);
            Assert.Equal(102, packet.Length);
            for (int i = 0; i < 6; i++) Assert.Equal(0xFF, packet[i]);
            for (int rep = 0; rep < 16; rep++)
            {
                for (int b = 0; b < 6; b++)
                    Assert.Equal(mac1[b], packet[6 + rep * 6 + b]);
            }

            string cmd = WakeOnLan.BuildRemoteSshWakeCommand(mac1);
            Assert.Contains("AA:BB:CC:DD:EE:01", cmd);
            Assert.Contains("AABBCCDDEE01", cmd);
        }

        [Fact]
        public void LanDiscovery_BuildsPtrQueryAndParsesCompressedMdnsResponse()
        {
            byte[] q = LanDiscovery.BuildMdnsPtrQuery("_rdp._tcp.local");
            Assert.True(q.Length > 16);
            // QDCOUNT = 1, trailing QTYPE = PTR (12), QCLASS = IN (1)
            Assert.Equal(1, (q[4] << 8) | q[5]);
            Assert.Equal(12, (q[q.Length - 4] << 8) | q[q.Length - 3]);
            Assert.Equal(1, (q[q.Length - 2] << 8) | q[q.Length - 1]);

            // Build a synthetic mDNS response with:
            // 1. PTR: _workstation._tcp.local -> lab-pc [00:11:22:33:44:55]._workstation._tcp.local (using compression pointer)
            // 2. SRV: lab-pc [00:11:22:33:44:55]._workstation._tcp.local -> lab-pc.local:3389
            // 3. A:   lab-pc.local -> 192.168.10.42
            using var ms = new System.IO.MemoryStream();
            void WriteLabels(params string[] labels)
            {
                foreach (var l in labels)
                {
                    byte[] b = System.Text.Encoding.UTF8.GetBytes(l);
                    ms.WriteByte((byte)b.Length);
                    ms.Write(b, 0, b.Length);
                }
                ms.WriteByte(0);
            }
            void WriteU16(int v) { ms.WriteByte((byte)(v >> 8)); ms.WriteByte((byte)(v & 0xFF)); }
            void WriteU32(uint v) { ms.WriteByte((byte)(v >> 24)); ms.WriteByte((byte)(v >> 16)); ms.WriteByte((byte)(v >> 8)); ms.WriteByte((byte)(v & 0xFF)); }

            // Header: ID=0, Flags=0x8400 (response), QD=0, AN=3, NS=0, AR=0
            ms.Write(new byte[] { 0, 0, 0x84, 0, 0, 0, 0, 3, 0, 0, 0, 0 }, 0, 12);

            int svcOffset = (int)ms.Position;
            WriteLabels("_workstation", "_tcp", "local");
            WriteU16(12); // PTR
            WriteU16(1);  // IN
            WriteU32(120);
            byte[] instLabel = System.Text.Encoding.UTF8.GetBytes("lab-pc [00:11:22:33:44:55]");
            WriteU16(1 + instLabel.Length + 2);
            int instOffset = (int)ms.Position;
            ms.WriteByte((byte)instLabel.Length);
            ms.Write(instLabel, 0, instLabel.Length);
            WriteU16(0xC000 | svcOffset); // pointer to _workstation._tcp.local

            // SRV record referencing instOffset
            WriteU16(0xC000 | instOffset);
            WriteU16(33); // SRV
            WriteU16(1);  // IN
            WriteU32(120);
            byte[] hostLabel = System.Text.Encoding.UTF8.GetBytes("lab-pc");
            byte[] localLabel = System.Text.Encoding.UTF8.GetBytes("local");
            int targetLen = 1 + hostLabel.Length + 1 + localLabel.Length + 1;
            WriteU16(6 + targetLen);
            WriteU16(0); // priority
            WriteU16(0); // weight
            WriteU16(3389); // port
            int targetOffset = (int)ms.Position;
            WriteLabels("lab-pc", "local");

            // A record referencing targetOffset
            WriteU16(0xC000 | targetOffset);
            WriteU16(1); // A
            WriteU16(1); // IN
            WriteU32(120);
            WriteU16(4);
            ms.Write(new byte[] { 192, 168, 10, 42 }, 0, 4);

            var found = LanDiscovery.ParseMdnsResponse(ms.ToArray());
            var pc = Assert.Single(found);
            Assert.Equal("lab-pc", pc.Name);
            Assert.Equal("192.168.10.42", pc.Address);
            Assert.Equal("rdp", pc.Protocol);
            Assert.Equal(3389, pc.Port);
            Assert.Equal("mDNS", pc.Source);
        }

        [Fact]
        public void RdpFileRoundTrip_PreservesDevicesDrivesScreensGatewayAndDropsPasswords()
        {
            var devices = new RemoteDeviceOptions
            {
                Clipboard = true,
                AudioPlayback = false,
                Microphone = true,
                Printers = true,
                SmartCards = true,
                Usb = true,
                Drives = new List<string> { "C:", "E:" },
            };
            var screens = new RemoteScreenOptions { Mode = "selected", MonitorIndices = new List<int> { 0, 2 } };
            var gw = new RemoteGateway { Kind = "rdg", Name = "CorpGW", Host = "rdg.example.net" };

            string exported = RemoteParse.RdpFileText(null, "winbox.local:3390", "alex", devices, screens, gw);
            Assert.DoesNotContain("password", exported, StringComparison.OrdinalIgnoreCase);

            // Simulate an imported .rdp file that also contains an encrypted password line — must never be kept
            string withPassword = exported + "\r\npassword 51:b:01000000D08C9DDF\r\n";
            var parsed = RemoteParse.RdpFileWithGateway(withPassword, "WinBox", out string gwHost);

            Assert.NotNull(parsed);
            Assert.Equal("WinBox", parsed.Name);
            Assert.Equal("winbox.local:3390", parsed.Address);
            Assert.Equal("alex", parsed.User);
            Assert.Equal("rdg.example.net", gwHost);
            Assert.NotNull(parsed.Devices);
            Assert.True(parsed.Devices.Clipboard);
            Assert.False(parsed.Devices.AudioPlayback);
            Assert.True(parsed.Devices.Microphone);
            Assert.True(parsed.Devices.Printers);
            Assert.True(parsed.Devices.SmartCards);
            Assert.True(parsed.Devices.Usb);
            Assert.Equal(new[] { "C:", "E:" }, parsed.Devices.Drives);
            Assert.NotNull(parsed.Screens);
            Assert.Equal("selected", parsed.Screens.Mode);
            Assert.Equal(new[] { 0, 2 }, parsed.Screens.MonitorIndices);
        }

        [Fact]
        public void ParseQwinstaSessions_ExtractsActiveAndDisconnectedUsers()
        {
            string sample =
                " SESSIONNAME       USERNAME                 ID  STATE   TYPE        DEVICE\r\n" +
                " services                                    0  Disc\r\n" +
                ">console           alice                     1  Active\r\n" +
                " rdp-tcp#12        bob                       3  Disc    rdpwd\r\n" +
                " rdp-tcp                                 65536  Listen\r\n";

            var sessions = RemoteParse.ParseQwinstaSessions(sample);
            Assert.Equal(2, sessions.Count);
            Assert.Equal((1, "alice", "console", "Active"), sessions[0]);
            Assert.Equal((3, "bob", "rdp-tcp#12", "Disc"), sessions[1]);
        }

        [Fact]
        public void ClientPrograms_IncludesSpokeQuadrumForRdp()
        {
            var rdpHandlers = ClientPrograms.For("rdp").Select(p => p.Id).ToList();
            Assert.Contains("mstsc", rdpHandlers);
            Assert.Contains("quadrum", rdpHandlers);
        }

        // a program that is one of Roda's own parts is added by Roda, never fetched by hand from a download page
        [Fact]
        public void ClientPrograms_RodasOwnPartsAreAddedByRoda()
        {
            var parts = SpokeList.BuiltInList();
            foreach (var program in ClientPrograms.Handlers.Concat(ClientPrograms.Several))
            {
                var part = parts.FirstOrDefault(p => p.Name == program.English);
                Assert.Equal(part?.Id, program.PartId);
                if (part != null) Assert.Null(program.DownloadUrl);
            }
            Assert.Equal("quadrum", ClientPrograms.SpokeQuadrum.PartId);
        }

        [Fact]
        public void IncomingSessions_ParsesWtsClientAddressesAndTailscalePeers()
        {
            byte[] ipv4 = new byte[20];
            ipv4[2] = 100; ipv4[3] = 64; ipv4[4] = 1; ipv4[5] = 42;
            Assert.Equal("100.64.1.42", IncomingSessions.ParseWtsClientAddress(2, ipv4));

            byte[] zeros = new byte[20];
            Assert.Equal("", IncomingSessions.ParseWtsClientAddress(2, zeros));

            byte[] ipv6 = new byte[20];
            ipv6[2] = 0xFD; ipv6[3] = 0x7A; ipv6[17] = 0x05;
            Assert.Equal("fd7a::5", IncomingSessions.ParseWtsClientAddress(23, ipv6));

            var peers = new List<TailscalePeer>
            {
                new TailscalePeer { HostName = "travel-laptop", DnsName = "travel-laptop.tail.ts.net", Addresses = new List<string> { "100.64.1.42" } }
            };
            var session = new IncomingSession
            {
                SessionId = 2,
                UserName = "alex",
                ClientName = "LAPTOP",
                ClientAddress = "100.64.1.42",
                TailscalePeerName = IncomingSessions.ResolveTailscalePeer("100.64.1.42", "LAPTOP", peers),
            };
            Assert.Equal("travel-laptop", session.TailscalePeerName);
            Assert.Equal("travel-laptop (100.64.1.42)", session.FromDisplay);
        }

        [Fact]
        public void IncomingSessions_ParsesAndDeduplicates30DayEventLogXml()
        {
            var peers = new List<TailscalePeer>
            {
                new TailscalePeer { HostName = "office-pc", Addresses = new List<string> { "100.64.9.10" } }
            };

            string rcmXml =
                "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>" +
                "<System><EventID>1149</EventID><TimeCreated SystemTime='2026-12-13T12:00:00.000Z'/></System>" +
                "<UserData><EventXML><Param1>alex</Param1><Param2>WORKPC</Param2><Param3>100.64.9.10</Param3></EventXML></UserData>" +
                "</Event>";

            string lsmXml =
                "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>" +
                "<System><EventID>21</EventID><TimeCreated SystemTime='2026-12-13T12:00:02.000Z'/></System>" +
                "<UserData><EventXML><User>WORKPC\\alex</User><Address>100.64.9.10</Address></EventXML></UserData>" +
                "</Event>" +
                "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>" +
                "<System><EventID>21</EventID><TimeCreated SystemTime='2026-12-13T12:05:00.000Z'/></System>" +
                "<UserData><EventXML><User>WORKPC\\alex</User><Address>LOCAL</Address></EventXML></UserData>" +
                "</Event>" +
                "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>" +
                "<System><EventID>25</EventID><TimeCreated SystemTime='2026-12-13T12:30:00.000Z'/></System>" +
                "<UserData><EventXML><User>WORKPC\\alex</User><Address>192.168.1.50</Address></EventXML></UserData>" +
                "</Event>";

            string secXml =
                "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>" +
                "<System><EventID>4625</EventID><TimeCreated SystemTime='2026-12-13T13:00:00.000Z'/></System>" +
                "<EventData><Data Name='LogonType'>10</Data><Data Name='TargetUserName'>intruder</Data><Data Name='TargetDomainName'>-</Data><Data Name='IpAddress'>::ffff:203.0.113.7</Data></EventData>" +
                "</Event>" +
                "<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'>" +
                "<System><EventID>4625</EventID><TimeCreated SystemTime='2026-12-13T13:01:00.000Z'/></System>" +
                "<EventData><Data Name='LogonType'>3</Data><Data Name='TargetUserName'>smbuser</Data><Data Name='TargetDomainName'>-</Data><Data Name='IpAddress'>192.168.1.9</Data></EventData>" +
                "</Event>";

            var all = new List<IncomingHistoryEntry>();
            all.AddRange(IncomingSessions.ParseEventLogXml(rcmXml, "rcm", peers));
            all.AddRange(IncomingSessions.ParseEventLogXml(lsmXml, "lsm", peers));
            all.AddRange(IncomingSessions.ParseEventLogXml(secXml, "security", peers));

            var merged = IncomingSessions.DeduplicateAndSortHistory(all);
            // Expect 3 entries: 13:00 Failed (LogonType 10 only), 12:30 Reconnected, 12:00 Connected (1149+21 deduped; LOCAL skipped)
            Assert.Equal(3, merged.Count);
            Assert.Equal(IncomingHistoryOutcome.Failed, merged[0].Outcome);
            Assert.Equal("intruder", merged[0].UserName);
            Assert.Equal("203.0.113.7", merged[0].SourceAddress);

            Assert.Equal(IncomingHistoryOutcome.Reconnected, merged[1].Outcome);
            Assert.Equal("192.168.1.50", merged[1].SourceAddress);

            Assert.Equal(IncomingHistoryOutcome.Connected, merged[2].Outcome);
            Assert.Equal("office-pc (100.64.9.10)", merged[2].FromDisplay);
        }

        [Fact]
        public void RemoteDesktopSetup_EnforcesNlaAndLocalPlusTailnetScope()
        {
            var state = new RemoteDesktopState();
            RemoteDesktopSetup.ParseReading("PROFILE=Private\r\nREMOTE=LocalSubnet,100.64.0.0/10\r\n", state);
            Assert.True(state.LocalAndTailnet);
            Assert.False(state.TailnetOnly);

            string script = RemoteDesktopSetup.BuildScript(new RemoteDesktopChange
            {
                On = true,
                Private = true,
                LocalAndTailnet = true,
            });
            Assert.Contains("UserAuthentication -Value 1", script);
            Assert.Contains("-RemoteAddress LocalSubnet,100.64.0.0/10", script);
        }
    }
}
