// Roda addition (13 Dec 2026, Spoke-Quadrum Slice 1: 2560A, 2579A, 2633A, 2910A-2915A).
// Licensed under the Apache License 2.0, like the rest of this tree.
using System.Collections.Generic;
using Roda.Machines;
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
                Devices = new RemoteDeviceOptions { Clipboard = true, AudioPlayback = true, Printers = true },
            });

            Assert.Contains("\"protocol\": \"rdp\"", json);
            Assert.Contains("\"username\": \"alex\"", json);
            Assert.Contains("\"printers\": true", json);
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

            string tunnelArgs = SshTunnel.BuildTunnelArgs(54321, "10.20.0.8", 3389, jump);
            Assert.Contains("-L 127.0.0.1:54321:10.20.0.8:3389", tunnelArgs);
            Assert.Contains("-p 2222", tunnelArgs);
            Assert.Contains("ops@bastion.example", tunnelArgs);
        }
    }
}
