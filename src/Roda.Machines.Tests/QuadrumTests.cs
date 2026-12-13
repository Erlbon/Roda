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
    }
}
