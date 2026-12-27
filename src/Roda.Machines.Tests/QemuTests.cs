// Tests for the QEMU machine kind's pure parts (10 Dec 2026): machine.json, the command line, the QMP client against a
// fake QEMU on a socket file in the test's own temp folder, snapshot lists, and the small rules. No QEMU is started and
// no window is shown.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Sockets;
using System.Text;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;
using Roda.Machines;
using Xunit;

namespace Roda.Machines.Tests
{
    public sealed class TempFolder : IDisposable
    {
        public TempFolder()
        {
            // short: a socket file's whole path must stay under 108 characters
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "rq" + Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try { Directory.Delete(Path, true); } catch { }
        }
    }

    public class QemuConfigTests
    {
        [Fact]
        public void DefaultsFollow2634C()
        {
            var c = new QemuMachineConfig { Name = "Test" };
            Assert.True(c.IsModern);
            Assert.Equal(4096, c.MemoryMb);
            Assert.Equal(2, c.Processors);
            Assert.True(c.HasNetwork);
            Assert.Equal("disk.qcow2", c.Disk);
        }

        [Fact]
        public void RoundTripsThroughJson()
        {
            var c = new QemuMachineConfig { Name = "Alpine", Guest = "windows", Firmware = "older", Cd = @"D:\iso\a,b.iso", BaseDisk = @"E:\vm\old.vmdk" };
            c.Ports.Add(new QemuPort { HostPort = 2222, GuestPort = 22 });
            c.SnapshotNames["roda-20261210-140000"] = "Before update";
            var back = QemuMachineConfig.FromJson(c.ToJson());
            Assert.Equal(c.Id, back.Id);
            Assert.Equal("Alpine", back.Name);
            Assert.True(back.IsWindows);
            Assert.False(back.IsModern);
            Assert.Equal(@"D:\iso\a,b.iso", back.Cd);
            Assert.Equal(@"E:\vm\old.vmdk", back.BaseDisk);
            Assert.Equal(2222, back.Ports.Single().HostPort);
            Assert.Equal("Before update", back.SnapshotNames["roda-20261210-140000"]);
        }

        [Fact]
        public void BrokenJsonGivesNull()
        {
            Assert.Null(QemuMachineConfig.FromJson("{ not json"));
            Assert.Null(QemuMachineConfig.FromJson("{\"id\":\"\"}"));
        }

        [Fact]
        public void OddValuesAreKeptInBounds()
        {
            var c = QemuMachineConfig.FromJson("{\"id\":\"x\",\"memoryMb\":1,\"processors\":0,\"disk\":\"\"}");
            Assert.Equal(128, c.MemoryMb);
            Assert.Equal(1, c.Processors);
            Assert.Equal("disk.qcow2", c.Disk);
        }

        [Fact]
        public void SaveAndLoadInAFolder()
        {
            using var t = new TempFolder();
            var c = new QemuMachineConfig { Name = "M" };
            c.Save(t.Path);
            Assert.True(File.Exists(System.IO.Path.Combine(t.Path, "machine.json")));
            Assert.False(File.Exists(System.IO.Path.Combine(t.Path, "machine.json.new")));
            Assert.Equal(c.Id, QemuMachineConfig.Load(t.Path).Id);
            Assert.Equal(System.IO.Path.Combine(t.Path, "disk.qcow2"), c.DiskPath(t.Path));
        }

        [Theory]
        [InlineData("2222 to 22", "tcp:2222->22")]
        [InlineData("tcp 2222 to 22, udp 5353 to 53", "tcp:2222->22|udp:5353->53")]
        [InlineData("8080:80; 2222->22", "tcp:8080->80|tcp:2222->22")]
        [InlineData("", "")]
        public void PortsAreRead(string text, string expected)
        {
            var ports = QemuMachineConfig.ParsePorts(text, out string problem);
            Assert.Null(problem);
            Assert.Equal(expected, string.Join("|", ports));
        }

        [Theory]
        [InlineData("22")]
        [InlineData("70000 to 22")]
        [InlineData("2222 to 22, 2222 to 23")]
        [InlineData("ssh to 22")]
        public void BadPortsSaySo(string text)
        {
            Assert.Null(QemuMachineConfig.ParsePorts(text, out string problem));
            Assert.False(string.IsNullOrEmpty(problem));
        }

        [Fact]
        public void PortsTextRoundTrips()
        {
            var ports = QemuMachineConfig.ParsePorts("2222 to 22, udp 5353 to 53", out _);
            Assert.Equal("tcp 2222 to 22, udp 5353 to 53", QemuMachineConfig.PortsText(ports));
            Assert.Equal(2, QemuMachineConfig.ParsePorts(QemuMachineConfig.PortsText(ports), out _).Count);
        }
    }

    public class QemuOutsideTests
    {
        [Fact]
        public void ANamedQemuWithAVncScreenIsReadFromItsCommandLine()
        {
            var m = QemuOutside.FromCommandLine(4242, @"""C:\Q\qemu-system-x86_64.exe"" -name ""guest=ReactOS,debug-threads=on"" -m 2G -vnc 127.0.0.1:3,password=on", DateTime.Now.AddHours(-9), 1L << 30);
            Assert.Equal("ReactOS", m.InternalName);
            Assert.Equal(MachineKind.QemuOutside, m.Kind);
            Assert.Equal(MachineState.Running, m.State);
            Assert.Equal(4242, m.ProcessId);
            Assert.Equal(5903, m.VncPort);
        }

        [Fact]
        public void AQemuWithoutNameOrReadableCommandLineIsNamedByItsProcess()
        {
            Assert.Contains("4242", QemuOutside.FromCommandLine(4242, null, DateTime.Now, 0).InternalName);
            Assert.Contains("4242", QemuOutside.FromCommandLine(4242, "qemu-system-x86_64.exe -m 2G", DateTime.Now, 0).InternalName);
        }

        [Fact]
        public void ScreenPortsAreOnlyThoseOnThisPc()
        {
            Assert.Equal(0, QemuOutside.VncPortOf("unix:/tmp/v.sock"));
            Assert.Equal(0, QemuOutside.VncPortOf("none"));
            Assert.Equal(5900, QemuOutside.VncPortOf(":0"));
            Assert.Equal(5961, QemuOutside.SpicePortOf("addr=127.0.0.1,port=5961,disable-ticketing=on"));
        }
    }

    public class QemuCommandLineTests
    {
        private static string Line(QemuMachineConfig c, QemuRunOptions o = null) =>
            string.Join(" ", QemuCommandLine.Build(c, @"C:\Roda\Machines\M", o ?? new QemuRunOptions { UefiCode = @"C:\Q\share\edk2-x86_64-code.fd" }));

        private static string After(List<string> args, string option) => args[args.IndexOf(option) + 1];

        [Fact]
        public void ModernLinuxMachine()
        {
            var c = new QemuMachineConfig { Name = "Alpine" };
            var args = QemuCommandLine.Build(c, @"C:\Roda\Machines\Alpine", new QemuRunOptions { UefiCode = @"C:\Q\edk2-x86_64-code.fd" });
            Assert.Equal("q35,kernel-irqchip=off", After(args, "-machine"));
            Assert.Equal("whpx,hyperv=off", After(args, "-accel"));
            Assert.Equal("host,svm=off,vmx=off", After(args, "-cpu"));
            Assert.Equal("4096", After(args, "-m"));
            Assert.Equal("2", After(args, "-smp"));
            Assert.Equal("unix:qmp.sock,server=on,wait=off", After(args, "-qmp"));
            Assert.Equal("qemu.pid", After(args, "-pidfile"));
            Assert.Equal("gtk,window-close=off", After(args, "-display"));
            string all = string.Join(" ", args);
            Assert.Contains(@"if=pflash,format=raw,readonly=on,file=C:\Q\edk2-x86_64-code.fd", all);
            Assert.Contains("if=pflash,format=qcow2,file=uefi-vars.qcow2", all);
            Assert.Contains("virtio-blk-pci,drive=disk0,bootindex=1", all);
            Assert.Contains("virtio-net-pci,netdev=net0", all);
            Assert.DoesNotContain("-incoming", all);
            Assert.DoesNotContain("-spice", all);
            Assert.DoesNotContain("ich9-ahci", all);   // q35 has AHCI built in
        }

        [Fact]
        public void WindowsGuestOnDevicesWindowsKnows()
        {
            string all = Line(new QemuMachineConfig { Name = "Win", Guest = "windows", Cd = @"D:\win10.iso", DriverCd = @"C:\Roda\Drivers\virtio.iso" });
            Assert.Contains("ide-hd,drive=disk0,bus=ide.0,bootindex=1", all);
            Assert.Contains("ide-cd,drive=cd0,bus=ide.1,bootindex=2", all);
            Assert.Contains("ide-cd,drive=cd1,bus=ide.2", all);
            Assert.Contains("e1000e,netdev=net0", all);
            Assert.Contains("-rtc base=localtime", all);
            Assert.DoesNotContain("virtio", all.Replace("virtio.iso", ""));
        }

        [Fact]
        public void OlderSystemsUseBiosAndAnAhciController()
        {
            var args = QemuCommandLine.Build(new QemuMachineConfig { Name = "Old", Firmware = "older", Cd = @"D:\old.iso" }, @"C:\M", new QemuRunOptions());
            string all = string.Join(" ", args);
            Assert.Equal("pc,kernel-irqchip=off", After(args, "-machine"));
            Assert.DoesNotContain("pflash", all);
            Assert.Contains("ich9-ahci,id=ahci", all);
            Assert.Contains("ide-cd,drive=cd0,bus=ahci.1,bootindex=2", all);
        }

        [Fact]
        public void ModernWithoutFirmwareSaysSo() =>
            Assert.Throws<InvalidOperationException>(() => QemuCommandLine.Build(new QemuMachineConfig { Name = "M" }, @"C:\M", new QemuRunOptions()));

        [Fact]
        public void CommasInPathsAreDoubled()
        {
            string all = Line(new QemuMachineConfig { Name = "a,b", Cd = @"D:\x,y.iso" });
            Assert.Contains(@"file=D:\x,,y.iso,if=none,id=cd0", all);
            Assert.Contains("guest=a,,b,process=a,,b", all);
        }

        [Fact]
        public void PortsGoToThisPcOnly()
        {
            var c = new QemuMachineConfig { Name = "M" };
            c.Ports.Add(new QemuPort { HostPort = 2222, GuestPort = 22 });
            c.Ports.Add(new QemuPort { Protocol = "udp", HostPort = 5353, GuestPort = 53 });
            Assert.Contains("user,id=net0,hostfwd=tcp:127.0.0.1:2222-:22,hostfwd=udp:127.0.0.1:5353-:53", Line(c));
        }

        [Fact]
        public void NoNetwork()
        {
            string all = Line(new QemuMachineConfig { Name = "M", Network = "none" });
            Assert.Contains("-nic none", all);
            Assert.DoesNotContain("netdev", all);
        }

        [Fact]
        public void RestoreAndSpiceAndNoWhpx()
        {
            var args = QemuCommandLine.Build(new QemuMachineConfig { Name = "M" }, @"C:\M",
                new QemuRunOptions { UefiCode = "f.fd", Restore = true, SpicePort = 5930, Whpx = false });
            Assert.Equal("defer", After(args, "-incoming"));
            Assert.Equal("addr=127.0.0.1,port=5930,disable-ticketing=on", After(args, "-spice"));
            Assert.Equal("tcg", After(args, "-accel"));
            Assert.Equal("max", After(args, "-cpu"));
            Assert.Equal("q35", After(args, "-machine"));
        }

        [Fact]
        public void SameMachineSameLine() =>
            Assert.Equal(Line(new QemuMachineConfig { Id = "a", Name = "M" }), Line(new QemuMachineConfig { Id = "a", Name = "M" }));

        [Theory]
        [InlineData("disk.qcow2", "qcow2")]
        [InlineData(@"E:\a.VMDK", "vmdk")]
        [InlineData("a.vdi", "vdi")]
        [InlineData("a.vhdx", "vhdx")]
        [InlineData("a.vhd", "vpc")]
        [InlineData("a.img", "raw")]
        public void DiskFormats(string file, string format) => Assert.Equal(format, QemuCommandLine.DiskFormat(file));

        [Theory]
        [InlineData("a.qcow2", true, true, "qemu")]
        [InlineData("a.vmdk", true, true, "qemu")]
        [InlineData("a.vhdx", true, true, "hyperv")]
        [InlineData("a.iso", true, true, "hyperv")]
        [InlineData("a.iso", false, true, "qemu")]
        [InlineData("a.vhdx", false, true, "qemu")]
        [InlineData("a.qcow2", true, false, "hyperv")]
        public void RunWithPicksByFile_2637A(string file, bool hyperV, bool qemu, string engine) =>
            Assert.Equal(engine, QemuCommandLine.EngineFor(file, hyperV, qemu));

        [Theory]
        [InlineData(3653632L, 540672L)]
        [InlineData(1966080L, 131072L)]
        public void UefiStoreSizeFitsTheFirmware(long code, long vars) => Assert.Equal(vars, QemuCommandLine.UefiVarsSize(code));

        [Theory]
        [InlineData("plain", "plain")]
        [InlineData(@"C:\Program Files\qemu\q.exe", "\"C:\\Program Files\\qemu\\q.exe\"")]
        [InlineData("a \"b\"", "\"a \\\"b\\\"\"")]
        [InlineData(@"C:\a b\", "\"C:\\a b\\\\\"")]
        [InlineData("", "\"\"")]
        public void ArgumentsAreQuotedForCreateProcess(string arg, string quoted) => Assert.Equal(quoted, QemuProcess.Quote(arg));

        [Theory]
        [InlineData(0, 0, true)]
        [InlineData(1, 0, false)]
        [InlineData(0, 3, false)]
        public void ASavedStateIsOnlyGoodAgainWhenNoDiskWasWritten(int written, int trimmed, bool nothing)
        {
            string Disk(int w, int t) => "{\"device\":\"d\",\"stats\":{\"rd_operations\":9,\"wr_operations\":" + w + ",\"failed_wr_operations\":0,\"unmap_operations\":" + t + ",\"failed_unmap_operations\":0}}";
            Assert.Equal(nothing, Qemu.WroteNothing(JsonNode.Parse("[" + Disk(0, 0) + "," + Disk(written, trimmed) + "]")));
            Assert.False(Qemu.WroteNothing(JsonNode.Parse("[{\"device\":\"d\"}]")));   // an answer that does not say
        }

        [Fact]
        public void AProcessThatGotTheNumberOfAnEndedMachineIsNotThatMachine()
        {
            using var here = Process.GetCurrentProcess();
            Assert.True(QemuProcess.IsRunning(here.Id, null, here.StartTime.AddSeconds(2)));   // running.json is written just after the start
            Assert.False(QemuProcess.IsRunning(here.Id, null, here.StartTime.AddDays(-1)));
        }

        [Fact]
        public void FolderNamesAreSafe()
        {
            Assert.Equal("a-b-c", Qemu.FolderName("a/b:c", null));
            Assert.Equal("Machine", Qemu.FolderName("  ", null));
            using var t = new TempFolder();
            Directory.CreateDirectory(Path.Combine(t.Path, "Alpine"));
            Assert.Equal("Alpine (2)", Qemu.FolderName("Alpine", t.Path));
        }
    }

    public class QemuProbeTests
    {
        [Fact]
        public void VersionLine() =>
            Assert.Equal("11.1.93 (v11.2.0-rc3-26-g170cf07452-dirty)",
                QemuFinder.ParseVersion("QEMU emulator version 11.1.93 (v11.2.0-rc3-26-g170cf07452-dirty)\nCopyright (c) 2003-2026 Fabrice Bellard\n"));

        [Fact]
        public void HelpListsAreRead()
        {
            var accels = QemuFinder.Words("Accelerators supported in QEMU binary:\ntcg\nwhpx\n");
            Assert.Contains("whpx", accels);
            Assert.DoesNotContain("Accelerators supported in QEMU binary:", accels);
            var displays = QemuFinder.Words("Available display backend types:\nnone\ngtk\nsdl\nspice-app\n\nSome display backends support suboptions, which can be set with\n   -display backend,option=value\n");
            Assert.Contains("gtk", displays);
            Assert.Contains("spice-app", displays);
            Assert.DoesNotContain("dbus", displays);
        }

        [Fact]
        public void FirmwareIsFoundInADataFolder()
        {
            using var t = new TempFolder();
            string share = Path.Combine(t.Path, "share");
            Directory.CreateDirectory(share);
            File.WriteAllText(Path.Combine(share, "edk2-x86_64-code.fd"), "x");
            Assert.Equal(Path.Combine(share, "edk2-x86_64-code.fd"), QemuFinder.FindFirmware(t.Path, t.Path.Replace('\\', '/') + "/share/qemu-firmware\n" + t.Path.Replace('\\', '/') + "/share/\n"));
            Assert.Null(QemuFinder.FindFirmware(Path.Combine(t.Path, "none"), ""));
        }

        [Fact]
        public void LogErrorIsQemusOwnLine()
        {
            using var t = new TempFolder();
            string log = Path.Combine(t.Path, "qemu.log");
            File.WriteAllText(log, "---- old run ----\nqemu-system-x86_64.exe: old error\n---- 2026-12-10 Roda starts ----\ncmd\nqemu-system-x86_64.exe: -drive file=disk.qcow2: Could not open 'disk.qcow2'\n");
            Assert.Equal("-drive file=disk.qcow2: Could not open 'disk.qcow2'", Qemu.LastLogError(log));

            // a full path before the name, and a warning with "error" in it earlier (seen 10 Dec 2026)
            File.WriteAllText(log, "---- 2026-12-10 Roda starts ----\nC:\\Q\\qemu-system-x86_64.exe -name x\nrom: file kvmvapic.bin : error could not open\nC:\\Q\\qemu-system-x86_64.exe: failed to find romfile \"vgabios-stdvga.bin\"\n");
            Assert.Equal("failed to find romfile \"vgabios-stdvga.bin\"", Qemu.LastLogError(log));

            // WHPX refusing a restored processor writes "qemu: ..." (seen 10 Dec 2026)
            File.WriteAllText(log, "---- 2026-12-10 Roda starts (restoring saved.state) ----\nC:\\Q\\qemu-system-x86_64.exe -incoming file:saved.state\nqemu: WHPX: Unexpected VP exit code 5\n");
            Assert.Equal("WHPX: Unexpected VP exit code 5", Qemu.LastLogError(log));
        }

        // ReleasePackageIsTheWindowsZip moved with QemuRelease (10 Dec 2026, Spoke Manager): Roda's QEMU is a part now,
        // fetched by the shared release code; Roda.Settings.Tests/SpokeManagerTests.cs tests its asset pattern.
    }

    public class QemuManagerTests
    {
        private static Machine Machine(MachineState state, Action<QemuMachineConfig> tweak = null)
        {
            var c = new QemuMachineConfig { Name = "Test", MemoryMb = 4096, Processors = 2 };
            tweak?.Invoke(c);
            return new Machine { Kind = MachineKind.Qemu, Id = "qemu:" + c.Id, InternalName = "Test", Qemu = c, QemuFolder = "folder", State = state };
        }

        private static string[] Enabled(Machine m) => QemuManagerModel.Toolbar(m).Where(t => t.Enabled).Select(t => t.Tool.ToString()).OrderBy(x => x).ToArray();

        [Fact]
        public void ButtonsByState()
        {
            Assert.Equal(new[] { "Delete", "Settings", "Start", "TakeSnapshot" }, Enabled(Machine(MachineState.Off)));
            Assert.Equal(new[] { "Delete", "Settings", "Start", "StartFresh" }, Enabled(Machine(MachineState.Saved)));   // no snapshot of a saved machine
            Assert.Equal(new[] { "Save", "Settings", "Show", "ShutDown", "TakeSnapshot", "TurnOff" }, Enabled(Machine(MachineState.Running)));
            Assert.Equal(new[] { "Save", "Settings", "Show", "TakeSnapshot", "TurnOff" }, Enabled(Machine(MachineState.Paused)));   // a paused machine cannot shut down
            Assert.Equal(new[] { "Settings", "ShutDown" }, Enabled(Machine(MachineState.Starting)));
        }

        [Fact]
        public void StartingMachineIsStoppedNotShutDown()
        {
            Assert.Equal("Stop", QemuManagerModel.Tool(Machine(MachineState.Starting), QemuTool.ShutDown).Label);
            Assert.Equal("Shut down", QemuManagerModel.Tool(Machine(MachineState.Running), QemuTool.ShutDown).Label);
        }

        [Fact]
        public void SaveBlockedByQemuSaysWhy()
        {
            var m = Machine(MachineState.Running);
            m.SaveBlocked = "a device cannot be saved";
            var save = QemuManagerModel.Tool(m, QemuTool.Save);
            Assert.False(save.Enabled);
            Assert.Contains("a device cannot be saved", save.Why);
            Assert.False(QemuManagerModel.Tool(m, QemuTool.TakeSnapshot).Enabled);
        }

        [Fact]
        public void AddedFolderIsOnlyRemovedFromTheList()
        {
            var m = Machine(MachineState.Off);
            m.AddedFolder = true;
            Assert.Equal("Remove from list", QemuManagerModel.Tool(m, QemuTool.Delete).Label);
            Assert.False(QemuManagerModel.Tool(Machine(MachineState.Running), QemuTool.Delete).Enabled);   // never while it runs
        }

        [Fact]
        public void ShowOffersOnlyTheScreensThereAre()
        {
            var m = Machine(MachineState.Running);
            Assert.Equal(new[] { QemuScreen.QemuWindow }, QemuManagerModel.Screens(m, true));
            m.VncPort = 5901;
            m.SpicePort = 5930;
            Assert.Equal(new[] { QemuScreen.QemuWindow, QemuScreen.Quadrum, QemuScreen.Spice }, QemuManagerModel.Screens(m, true));
            Assert.Equal(new[] { QemuScreen.QemuWindow, QemuScreen.Quadrum }, QemuManagerModel.Screens(m, false));   // no SPICE viewer on this PC
            m.State = MachineState.Off;
            Assert.Empty(QemuManagerModel.Screens(m, true));
        }

        [Fact]
        public void SnapshotRules()
        {
            var withState = new QemuSnapshot { Tag = "a", Name = "a", VmStateSize = 100 };
            var diskOnly = new QemuSnapshot { Tag = "b", Name = "b" };
            Assert.True(QemuManagerModel.GoBack(Machine(MachineState.Running), withState).Enabled);
            Assert.False(QemuManagerModel.GoBack(Machine(MachineState.Running), diskOnly).Enabled);
            Assert.True(QemuManagerModel.GoBack(Machine(MachineState.Off), diskOnly).Enabled);
            Assert.False(QemuManagerModel.GoBack(Machine(MachineState.Saved), withState).Enabled);
            Assert.False(QemuManagerModel.DeleteSnapshot(Machine(MachineState.Saved)).Enabled);
            Assert.True(QemuManagerModel.DeleteSnapshot(Machine(MachineState.Running)).Enabled);
        }

        [Fact]
        public void SectionsReadTheMachineAndItsState()
        {
            var m = Machine(MachineState.Running, c =>
            {
                c.Guest = "windows";
                c.MemoryMb = 8192;
                c.Firmware = "older";
                c.Cd = "install.iso";
                c.Ports.Add(new QemuPort { HostPort = 2222, GuestPort = 22 });
            });
            m.VncPort = 5901;
            m.MemoryBytes = 3L * 1024 * 1024 * 1024;
            m.Started = new DateTime(2026, 12, 18, 10, 0, 0);
            m.Snapshots = new List<QemuSnapshot> { new QemuSnapshot { Name = "Before update", Taken = new DateTime(2026, 12, 17, 9, 30, 0) } };
            var sections = QemuManagerModel.Sections(m, new DateTime(2026, 12, 18, 12, 5, 0), false, true);

            string Value(string section, string label) => sections.Single(s => s.Title == section).Rows.Single(r => r.Label == label).Value;
            Assert.Equal(new[] { "General", "System", "Display", "Storage", "Network", "Snapshots" }, sections.Select(s => s.Title));
            Assert.StartsWith("Running, up 2 h 5 min", Value("General", "State"));
            Assert.Equal("Windows", Value("General", "System inside"));
            Assert.Equal("8 GB", Value("System", "Memory"));
            Assert.Equal("Older systems (BIOS)", Value("System", "Firmware"));
            Assert.Contains("5901", Value("Display", "Quadrum"));
            Assert.Equal("Not available", Value("Display", "SPICE"));
            Assert.Equal("install.iso", Value("Storage", "CD"));
            Assert.Equal("tcp 2222 to 22", Value("Network", "Ports passed through"));
            Assert.Equal("1 snapshot", Value("Snapshots", "Taken"));
            Assert.StartsWith("Before update", Value("Snapshots", "Newest"));
        }

        [Fact]
        public void SectionsOfAMachineThatIsOffAndWhoseSnapshotsAreNotRead()
        {
            var sections = QemuManagerModel.Sections(Machine(MachineState.Off), DateTime.Now, true, true);
            Assert.Equal("Powered off", sections[0].Rows.Single(r => r.Label == "State").Value);
            Assert.Equal("Shown when it runs", sections.Single(s => s.Title == "Display").Rows.Single(r => r.Label == "Quadrum").Value);
            Assert.Equal("Reading the snapshots...", sections.Single(s => s.Title == "Snapshots").Rows.Single(r => r.Label == "Taken").Value);

            // without qemu-img a machine that is off is never read: say so instead of "reading" for ever
            var noImg = QemuManagerModel.Sections(Machine(MachineState.Off), DateTime.Now, true, false);
            Assert.Equal("Roda's QEMU is needed to read them.", noImg.Single(s => s.Title == "Snapshots").Rows.Single(r => r.Label == "Taken").Value);
        }
    }

    public class QemuSnapshotTests
    {
        private const string Info = "{\"virtual-size\":68719476736,\"filename\":\"disk.qcow2\",\"format\":\"qcow2\",\"snapshots\":[" +
            "{\"icount\":0,\"vm-clock-nsec\":6123000000,\"name\":\"roda-20261209-193012\",\"date-sec\":1765305012,\"date-nsec\":0,\"vm-clock-sec\":6,\"id\":\"1\",\"vm-state-size\":138412032}," +
            "{\"vm-clock-nsec\":0,\"name\":\"off-one\",\"date-sec\":1765391412,\"date-nsec\":0,\"vm-clock-sec\":0,\"id\":\"2\",\"vm-state-size\":0}]}";

        [Fact]
        public void NewestFirstWithRodaNames()
        {
            var list = QemuSnapshots.FromImageInfo(JsonNode.Parse(Info), new Dictionary<string, string> { ["roda-20261209-193012"] = "Before update" });
            Assert.Equal(new[] { "off-one", "Before update" }, list.Select(s => s.Name));
            Assert.False(list[0].HasRunningState);
            Assert.True(list[1].HasRunningState);
            Assert.Equal("roda-20261209-193012", list[1].Tag);
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1765305012).LocalDateTime, list[1].Taken);
        }

        [Fact]
        public void NoSnapshots()
        {
            Assert.Empty(QemuSnapshots.FromImageInfo(JsonNode.Parse("{\"format\":\"qcow2\"}")));
            Assert.Empty(QemuSnapshots.FromImageInfo(null));
        }

        [Fact]
        public void FromQueryBlockTheDisk()
        {
            var qb = JsonNode.Parse("[{\"device\":\"cd0\",\"inserted\":{\"image\":{\"format\":\"raw\"}}},{\"device\":\"disk0\",\"inserted\":{\"image\":" + Info + "}}]");
            Assert.Equal(2, QemuSnapshots.FromImageInfo(QemuSnapshots.ImagesFromQueryBlock(qb).disk).Count);
            Assert.Null(QemuSnapshots.ImagesFromQueryBlock(JsonNode.Parse("[]")).disk);
        }

        [Fact]
        public void RunningStateKeptInTheUefiStoreCounts()
        {
            // savevm wrote the running state into pflash1 (uefi-vars.qcow2), the disk's entry says 0
            var disk = JsonNode.Parse("{\"snapshots\":[{\"name\":\"t1\",\"id\":\"1\",\"date-sec\":100,\"vm-state-size\":0}]}");
            var vars = JsonNode.Parse("{\"snapshots\":[{\"name\":\"t1\",\"id\":\"1\",\"date-sec\":100,\"vm-state-size\":5000},{\"name\":\"only-here\",\"id\":\"2\",\"date-sec\":200,\"vm-state-size\":1}]}");
            var list = QemuSnapshots.FromImages(disk, new[] { vars });
            Assert.Single(list);
            Assert.True(list[0].HasRunningState);
            var qb = JsonNode.Parse("[{\"device\":\"\",\"qdev\":\"pflash1\",\"inserted\":{\"image\":" + vars.ToJsonString() + "}},{\"device\":\"disk0\",\"inserted\":{\"image\":" + disk.ToJsonString() + "}},{\"device\":\"cd0\"}]");
            var (d, others) = QemuSnapshots.ImagesFromQueryBlock(qb);
            Assert.True(QemuSnapshots.FromImages(d, others)[0].HasRunningState);
        }

        [Fact]
        public void TagsAreUnique()
        {
            var now = new DateTime(2026, 12, 10, 14, 5, 12);
            Assert.Equal("roda-20261210-140512", QemuSnapshots.NewTag(now, null));
            Assert.Equal("roda-20261210-140512-2", QemuSnapshots.NewTag(now, new[] { "roda-20261210-140512" }));
        }

        [Fact]
        public void HmpSilenceIsSuccess()
        {
            Assert.Null(QemuSnapshots.HmpFailure(""));
            Assert.Null(QemuSnapshots.HmpFailure("\r\n"));
            Assert.Equal("Error: Device 'pflash1' is writable but does not support snapshots", QemuSnapshots.HmpFailure("Error: Device 'pflash1' is writable but does not support snapshots\r\n"));
        }

        [Theory]
        [InlineData("running", MachineState.Running)]
        [InlineData("paused", MachineState.Paused)]
        [InlineData("postmigrate", MachineState.Paused)]
        [InlineData("inmigrate", MachineState.Starting)]
        [InlineData("finish-migrate", MachineState.Saving)]
        [InlineData("shutdown", MachineState.Stopping)]
        [InlineData("odd", MachineState.Unknown)]
        public void QmpStatuses(string status, MachineState state) => Assert.Equal(state, QmpStates.FromStatus(status));
    }

    /// <summary>The QMP client against a fake QEMU: a Unix socket file in the test's temp folder.</summary>
    public class QmpClientTests
    {
        private static Task FakeQemu(string socketFile, Func<string, string> answer, int clients = 1)
        {
            var listener = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            listener.Bind(new UnixDomainSocketEndPoint(socketFile));
            listener.Listen(1);
            return Task.Run(() =>
            {
                using (listener)
                {
                    for (int i = 0; i < clients; i++)
                    {
                        using var s = listener.Accept();
                        void Send(string line) => s.Send(Encoding.UTF8.GetBytes(line + "\r\n"));
                        Send("{\"QMP\": {\"version\": {\"qemu\": {\"micro\": 93, \"minor\": 1, \"major\": 11}, \"package\": \"\"}, \"capabilities\": [\"oob\"]}}");
                        var buffer = new byte[4096];
                        var pending = new StringBuilder();
                        while (true)
                        {
                            int n;
                            try { n = s.Receive(buffer); } catch { break; }
                            if (n == 0) break;
                            pending.Append(Encoding.UTF8.GetString(buffer, 0, n));
                            string text;
                            while ((text = pending.ToString()).Contains('\n'))
                            {
                                int nl = text.IndexOf('\n');
                                pending.Remove(0, nl + 1);
                                var cmd = JsonNode.Parse(text.Substring(0, nl));
                                string command = (string)cmd["execute"];
                                if (command == "qmp_capabilities") { Send("{\"return\": {}}"); continue; }
                                // an event first, as QEMU may send one at any time
                                Send("{\"timestamp\": {\"seconds\": 1, \"microseconds\": 2}, \"event\": \"RESUME\"}");
                                Send(answer(cmd.ToJsonString()));
                            }
                        }
                    }
                }
            });
        }

        [Fact]
        public void AsksAndReadsAnswers()
        {
            using var t = new TempFolder();
            string sock = Path.Combine(t.Path, "qmp.sock");
            var server = FakeQemu(sock, cmd =>
                cmd.Contains("query-status") ? "{\"return\": {\"status\": \"running\", \"running\": true}}" :
                cmd.Contains("human-monitor-command") ? "{\"return\": \"Error: no snapshot\\r\\n\"}" :
                cmd.Contains("migrate") ? "{\"error\": {\"class\": \"GenericError\", \"desc\": \"State blocked\"}}" :
                "{\"return\": {}}");
            using (var q = QmpClient.Connect(sock, TimeSpan.FromSeconds(5)))
            {
                Assert.Equal("11.1.93", q.Version);
                Assert.Equal("running", (string)q.Execute("query-status")["status"]);
                Assert.Equal("Error: no snapshot\r\n", q.Hmp("loadvm x"));
                var ex = Assert.Throws<QmpException>(() => q.Execute("migrate", new JsonObject { ["uri"] = "file:saved.state" }));
                Assert.Equal("State blocked", ex.Message);
                Assert.Equal("GenericError", ex.ErrorClass);
            }
            Assert.True(server.Wait(5000));
        }

        [Fact]
        public void GoingBackReportsAMachineThatStopsRightAfter()
        {
            using var t = new TempFolder();
            File.WriteAllText(Path.Combine(t.Path, QemuMachineConfig.PidName), Environment.ProcessId.ToString());
            var asked = new List<string>();
            var server = FakeQemu(Path.Combine(t.Path, QemuMachineConfig.QmpName), cmd =>
            {
                lock (asked) asked.Add(cmd);
                return cmd.Contains("query-status") ? "{\"return\": {\"status\": \"paused\", \"running\": false}}" :
                    cmd.Contains("human-monitor-command") ? "{\"return\": \"\"}" :
                    "{\"return\": {}}";
            });
            var m = new Machine { Kind = MachineKind.Qemu, QemuFolder = t.Path, State = MachineState.Running };
            string failed = Qemu.GoBack(m, null, new QemuSnapshot { Tag = "roda-1", VmStateSize = 1 });
            Assert.Contains("paused", failed);
            Assert.True(server.Wait(5000));
            Assert.Contains("loadvm roda-1", asked[0]);
            Assert.Contains("cont", asked[1]);
        }

        [Fact]
        public void ASnapshotThatStopsTheMachineIsDeletedAndReported()
        {
            using var t = new TempFolder();
            new QemuMachineConfig { Name = "M" }.Save(t.Path);
            File.WriteAllText(Path.Combine(t.Path, QemuMachineConfig.PidName), Environment.ProcessId.ToString());
            string status = "running", deleted = null;
            var server = FakeQemu(Path.Combine(t.Path, QemuMachineConfig.QmpName), cmd =>
            {
                if (cmd.Contains("savevm")) status = "paused";
                if (cmd.Contains("delvm")) deleted = cmd;
                return cmd.Contains("query-status") ? "{\"return\": {\"status\": \"" + status + "\"}}" : "{\"return\": \"\"}";
            });
            var m = new Machine { Kind = MachineKind.Qemu, QemuFolder = t.Path, State = MachineState.Running };
            Assert.NotNull(Qemu.TakeSnapshot(m, null, "Before the update"));
            Assert.True(server.Wait(5000));
            Assert.Contains("delvm roda-", deleted);
            Assert.Empty(QemuMachineConfig.Load(t.Path).SnapshotNames);
        }

        [Fact]
        public void MachineStateFromTheFolder()
        {
            using var t = new TempFolder();
            var c = new QemuMachineConfig { Name = "M" };
            c.Save(t.Path);
            var m = new Machine { Id = "qemu:" + c.Id, Kind = MachineKind.Qemu, QemuFolder = t.Path, Qemu = c };
            Qemu.ReadState(m, null, false);
            Assert.Equal(MachineState.Off, m.State);
            File.WriteAllText(Path.Combine(t.Path, "saved.state"), "x");
            Qemu.ReadState(m, null, false);
            Assert.Equal(MachineState.Saved, m.State);
            // a qemu.pid naming a process that is not QEMU does not count as running
            File.WriteAllText(Path.Combine(t.Path, "qemu.pid"), Environment.ProcessId.ToString());
            Qemu.ReadState(m, null, false);
            Assert.Equal(MachineState.Saved, m.State);
        }
    }

    public class QemuSavedStateTests
    {
        [Fact]
        public async Task SavedStateTravelsThroughTheSocketBothWays()
        {
            using var t = new TempFolder();
            string sock = Path.Combine(t.Path, QemuMachineConfig.MigrationName);
            string source = Path.Combine(t.Path, "source.state");
            string copy = Path.Combine(t.Path, "copy.state");
            var bytes = new byte[5 * 1024 * 1024 + 123];
            new Random(7).NextBytes(bytes);
            File.WriteAllBytes(source, bytes);

            using var listener = Qemu.ListenOn(sock);
            var receive = Task.Run(() => Qemu.ReceiveState(listener, copy));
            Qemu.SendState(sock, source);

            Assert.Equal(bytes.Length, await receive);
            Assert.Equal(bytes, File.ReadAllBytes(copy));
        }

        [Fact]
        public void UsedSavedStateIsNeverRestoredAgain()
        {
            using var t = new TempFolder();
            string state = Path.Combine(t.Path, QemuMachineConfig.SavedStateName);
            string saved = Path.Combine(t.Path, QemuMachineConfig.SavedConfigName);
            string mark = Path.Combine(t.Path, Qemu.UsedMarkName);
            File.WriteAllText(state, "x");
            File.WriteAllText(saved, "{}");
            Assert.False(Qemu.CleanUsedState(t.Path));
            Assert.True(File.Exists(state));

            File.WriteAllText(mark, "used");
            Assert.True(Qemu.CleanUsedState(t.Path));
            Assert.False(File.Exists(state));
            Assert.False(File.Exists(saved));
            Assert.False(File.Exists(mark));
        }
    }

    // 2919A, 2920A, 2917A: a disk is run where it lies or copied in; deleting a machine never takes a disk it only ran in place.
    // The Roda folder is moved into a temp folder for the test, so it shares a collection with RodaDriveTests.
    [Collection("Roda drive")]
    public class QemuCreateAndDeleteTests
    {
        private static string Make(TempFolder t, bool copy, out string original)
        {
            RodaDrive.RootOverride = Path.Combine(t.Path, "roda");
            original = Path.Combine(t.Path, "elsewhere", "old.qcow2");
            Directory.CreateDirectory(Path.GetDirectoryName(original));
            File.WriteAllText(original, "disk");
            // an older (BIOS) machine from an existing disk starts no qemu-img
            return Qemu.Create(new QemuNewMachine { Name = "Old", File = original, CopyIn = copy, Modern = false }, new QemuInstall { Img = "unused" });
        }

        [Fact]
        public void ADiskIsRunWhereItLiesOrCopiedIntoTheMachinesFolder()
        {
            using var t = new TempFolder();
            try
            {
                string inPlace = Make(t, false, out string original);
                Assert.Equal(original, QemuMachineConfig.Load(inPlace).Disk);
                Assert.False(File.Exists(Path.Combine(inPlace, "old.qcow2")));

                string copied = Make(t, true, out _);
                Assert.Equal("old.qcow2", QemuMachineConfig.Load(copied).Disk);
                Assert.True(File.Exists(Path.Combine(copied, "old.qcow2")));
                Assert.True(File.Exists(original));
            }
            finally { RodaDrive.RootOverride = null; }
        }

        [Fact]
        public void DeletingAMachineNeverDeletesADiskItOnlyRanInPlace()
        {
            using var t = new TempFolder();
            try
            {
                string folder = Make(t, false, out string original);
                var machine = new Machine { Kind = MachineKind.Qemu, QemuFolder = folder, Qemu = QemuMachineConfig.Load(folder), State = MachineState.Off };

                var deletion = Qemu.DeletionOf(machine);
                Assert.Equal(original, deletion.DiskKeptAt);
                Qemu.Delete(deletion);
                Assert.False(Directory.Exists(folder));
                Assert.True(File.Exists(original));
            }
            finally { RodaDrive.RootOverride = null; }
        }

        [Fact]
        public void OnlyAStoppedMachineInRodasFolderCanBeDeleted()
        {
            using var t = new TempFolder();
            try
            {
                string folder = Make(t, true, out _);
                var machine = new Machine { Kind = MachineKind.Qemu, QemuFolder = folder, Qemu = QemuMachineConfig.Load(folder), State = MachineState.Running };
                Assert.Null(Qemu.DeletionOf(machine));

                machine.State = MachineState.Off;
                Assert.NotNull(Qemu.DeletionOf(machine));
                // a folder Roda did not make is only taken off the list, never deleted
                Assert.Null(Qemu.DeletionOf(new Machine { Kind = MachineKind.Qemu, QemuFolder = Path.Combine(t.Path, "elsewhere"), Qemu = machine.Qemu, State = MachineState.Off }));
            }
            finally { RodaDrive.RootOverride = null; }
        }

        [Fact]
        public void AMachineStartedWhileAQuestionWaitedIsNeitherDeletedNorGivenToQemuImg()
        {
            using var t = new TempFolder();
            Process standIn = null;
            try
            {
                string folder = Make(t, true, out _);
                var machine = new Machine { Kind = MachineKind.Qemu, QemuFolder = folder, Qemu = QemuMachineConfig.Load(folder), State = MachineState.Off };
                var deletion = Qemu.DeletionOf(machine);

                // the menu said "off"; before OK was pressed the machine was started: a process named like QEMU, pid in qemu.pid
                string exe = Path.Combine(t.Path, "qemu-system-x86_64.exe");
                File.Copy(Path.Combine(Environment.SystemDirectory, "ping.exe"), exe);
                standIn = Process.Start(new ProcessStartInfo(exe, "-n 60 127.0.0.1") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true });
                File.WriteAllText(Path.Combine(folder, QemuMachineConfig.PidName), standIn.Id.ToString());

                Assert.Throws<IOException>(() => Qemu.Delete(deletion));
                Assert.True(Directory.Exists(folder));
                Assert.NotNull(Qemu.GoBack(machine, null, new QemuSnapshot { Tag = "snap1" }));
                Assert.NotNull(Qemu.DeleteSnapshot(machine, null, new QemuSnapshot { Tag = "snap1" }));
                Assert.NotNull(Qemu.MakeWhole(machine, null));
            }
            finally
            {
                try { standIn?.Kill(); standIn?.WaitForExit(); } catch { }
                standIn?.Dispose();
                RodaDrive.RootOverride = null;
            }
        }
    }

    [Collection("Roda drive")]
    public class RodaDriveTests
    {
        [Fact]
        public void RootIsTheSystemDrivesRoot()
        {
            Assert.Null(RodaDrive.RootOverride);
            Assert.Equal(Roda.Places.RodaFolder.Root, RodaDrive.Root);   // C:\Roda, or the folder chosen in Settings (2773)
            Assert.Equal(Path.Combine(RodaDrive.Root, "Machines"), RodaDrive.Machines);
            Assert.Equal(Path.Combine(RodaDrive.Root, "QEMU"), RodaDrive.Qemu);
            Assert.Equal(Path.Combine(RodaDrive.Root, "Drivers"), RodaDrive.Drivers);
        }
    }
}
