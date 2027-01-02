using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using Roda.Machines;
using Xunit;

namespace Roda.Machines.Tests
{
    public class ParsingTests
    {
        [Theory]
        [InlineData(2, MachineState.Running)]
        [InlineData(3, MachineState.Off)]
        [InlineData(6, MachineState.Saved)]
        [InlineData(32770, MachineState.Starting)]
        [InlineData(32773, MachineState.Saving)]
        [InlineData(32774, MachineState.Stopping)]
        [InlineData(32768, MachineState.Paused)]
        [InlineData(1, MachineState.Unknown)]
        public void HyperVStateMapping(int enabled, MachineState expected) =>
            Assert.Equal(expected, HyperVStates.FromEnabledState(enabled));

        [Fact]
        public void WslNamesSkipBlankLinesNulsAndMessages()
        {
            var names = WslParse.Names("Ubuntu\r\n\0docker-desktop\r\n\r\nThere are no running distributions.\r\n");
            Assert.Equal(new[] { "Ubuntu", "docker-desktop" }, names);
        }

        [Fact]
        public void WslRunningForIsTheMachinesUptimeLessTheStartOfTheDistributionsInit()
        {
            // read from a running distribution: uptime 152873.50 s, init started 500 ticks (5 s) after the machine
            string text = "152873.50 2432908.41\n1 (init(docker-des) S 0 0 0 0 -1 4194560 173 139 0 5 9 33 0 2 20 0 2 0 500 3256320 565 1844 2917184\n";
            Assert.Equal(TimeSpan.FromSeconds(152868.5), WslParse.RunningFor(text));
            Assert.Null(WslParse.RunningFor("There is no distribution with the supplied name."));
            Assert.Null(WslParse.RunningFor(""));
        }

        [Theory]
        [InlineData("docker-desktop", true)]
        [InlineData("Docker-Desktop-Data", true)]
        [InlineData("podman-machine-default", true)]
        [InlineData("rancher-desktop", true)]
        [InlineData("kiri", true)]
        [InlineData("Ubuntu", false)]
        [InlineData("docker-desktop-mine", false)]
        public void OtherProgramsDistributionsAreHidden(string name, bool hidden) =>
            Assert.Equal(hidden, WslParse.BelongsToAnotherProgram(name));

        [Fact]
        public void SandboxIdsFromWsbOutput()
        {
            var ids = SandboxParse.Ids("Windows Sandbox environment started successfully:\nId: 5b4e3c2a-1d0f-4e8a-9b7c-6a5d4e3f2b1a\n");
            Assert.Equal(new[] { "5b4e3c2a-1d0f-4e8a-9b7c-6a5d4e3f2b1a" }, ids);
            Assert.Empty(SandboxParse.Ids(""));
        }

        [Fact]
        public void SshConfigHostsWithoutWildcards()
        {
            const string text = "Host *\n  ForwardAgent no\n\nHost homelab nas\n  HostName 192.0.2.20\n  User alice\n  Port 2222\n\nHost gh-*\n  User git\n\nHost=work\n    HostName = work.example.org\n";
            var hosts = RemoteParse.SshConfig(text);
            Assert.Equal(new[] { "homelab", "nas", "work" }, hosts.Select(h => h.Name));
            Assert.All(hosts.Take(2), h => { Assert.Equal("192.0.2.20", h.Address); Assert.Equal("alice", h.User); Assert.Equal(2222, h.Port); });
            Assert.Equal("work.example.org", hosts[2].Address);
            Assert.Equal("ssh", hosts[2].Protocol);
            Assert.Equal("work", RemoteParse.SshTarget(hosts[2]));   // opened by its alias, so the config applies
        }

        [Fact]
        public void SshTargetWithoutAlias()
        {
            Assert.Equal("me@host -p 2200", RemoteParse.SshTarget(new RemoteComputer { Protocol = "ssh", Address = "host", User = "me", Port = 2200 }));
            Assert.Equal("host", RemoteParse.SshTarget(new RemoteComputer { Protocol = "ssh", Address = "host", Port = 22 }));
        }

        // 10 Dec 2026: Remote Desktop Connection showed "ba042b8ada114..." on the taskbar: the .rdp file was named by id
        [Fact]
        public void RdpFileIsNamedAfterTheComputer()
        {
            Assert.Equal("Server1 (Tailscale).rdp", RemoteParse.RdpFileName(new RemoteComputer { Name = "Server1 (Tailscale)", Address = "100.64.0.1" }));
            Assert.Equal("100.64.0.1_3390.rdp", RemoteParse.RdpFileName(new RemoteComputer { Address = "100.64.0.1:3390" }));
            Assert.Equal("Work_Lab_ PC.rdp", RemoteParse.RdpFileName(new RemoteComputer { Name = "Work/Lab: PC", Address = "x" }));
            Assert.Equal("CON_.rdp", RemoteParse.RdpFileName(new RemoteComputer { Name = "CON", Address = "x" }));
            Assert.Equal("Remote computer.rdp", RemoteParse.RdpFileName(new RemoteComputer { Name = "???", Address = "" }));
            Assert.Equal("Server.rdp", RemoteParse.RdpFileName(new RemoteComputer { Name = "Server. ", Address = "x" }));
        }

        [Fact]
        public void RdpCommandLineMatchesOwnFileFileItCameFromAndAddress()
        {
            string folder = @"C:\Code\Roda\remote";
            var pc = new RemoteComputer { Id = "ba042b8ada11", Name = "Home", Address = "100.64.0.1" };
            Assert.True(RemoteParse.RdpCommandLineMatches(@"""C:\Windows\system32\mstsc.exe"" ""C:\Code\Roda\remote\ba042b8ada11\Home.rdp""", pc, folder));
            Assert.True(RemoteParse.RdpCommandLineMatches(@"""C:\Windows\system32\mstsc.exe"" ""C:\Code\Roda\remote\ba042b8ada11.rdp""", pc, folder));   // the old name
            Assert.False(RemoteParse.RdpCommandLineMatches(@"""C:\Windows\system32\mstsc.exe"" ""C:\Code\Roda\remote\ba042b8ada119\Other.rdp""", pc, folder));
            Assert.True(RemoteParse.RdpCommandLineMatches(@"mstsc.exe /v:100.64.0.1", pc, folder));
            Assert.True(RemoteParse.RdpCommandLineMatches(@"mstsc.exe /v:100.64.0.1 /f", pc, folder));
            Assert.False(RemoteParse.RdpCommandLineMatches(@"mstsc.exe /v:100.64.0.10", pc, folder));
            Assert.False(RemoteParse.RdpCommandLineMatches(@"""C:\Windows\system32\mstsc.exe""", pc, folder));

            var fromFile = new RemoteComputer { Id = "1", Address = "work", RdpFile = @"C:\Code\Docs\Work.rdp" };
            Assert.True(RemoteParse.RdpCommandLineMatches(@"mstsc.exe ""C:\Code\Docs\Work.rdp""", fromFile, folder));
        }

        [Fact]
        public void SshCommandLineMatchesTheTargetRodaGives()
        {
            var pc = new RemoteComputer { Protocol = "ssh", Address = "host", User = "me", Port = 2200 };
            Assert.True(RemoteParse.SshCommandLineMatches("ssh.exe me@host -p 2200", pc));
            Assert.True(RemoteParse.SshCommandLineMatches(@"""C:\Windows\System32\OpenSSH\ssh.exe""  ME@host  -p 2200", pc));
            Assert.False(RemoteParse.SshCommandLineMatches("ssh.exe me@host", pc));
            Assert.False(RemoteParse.SshCommandLineMatches("ssh.exe git@github.com git-upload-pack 'x'", pc));
            Assert.True(RemoteParse.SshCommandLineMatches("ssh.exe work", new RemoteComputer { Protocol = "ssh", Address = "w", SshAlias = "work" }));
        }

        [Fact]
        public void ReadsAProcessCommandLine()
        {
            string own = Remote.CommandLineOf(Environment.ProcessId);
            Assert.False(string.IsNullOrEmpty(own));
            Assert.Contains(System.Diagnostics.Process.GetCurrentProcess().ProcessName, own, StringComparison.OrdinalIgnoreCase);
            Assert.Null(Remote.CommandLineOf(-1));
        }

        [Fact]
        public void OwnRdpFileMovesToTheComputersName()
        {
            string temp = Path.Combine(Path.GetTempPath(), "roda-rdp-test-" + Guid.NewGuid().ToString("N"));
            string before = Remote.RdpFolder;
            try
            {
                Remote.RdpFolder = temp;
                Directory.CreateDirectory(temp);
                var pc = new RemoteComputer { Id = "abc", Name = "Old name", Address = "host1" };
                File.WriteAllText(Path.Combine(temp, "abc.rdp"), "full address:s:host1\r\nscreen mode id:i:2\r\n", System.Text.Encoding.Unicode);

                string first = Remote.WriteOwnRdpFile(pc);
                Assert.Equal(Path.Combine(temp, "abc", "Old name.rdp"), first);
                Assert.False(File.Exists(Path.Combine(temp, "abc.rdp")));   // the old id-named file is gone
                Assert.Contains("screen mode id:i:2", File.ReadAllText(first));   // its settings kept

                pc.Name = "New name";
                string second = Remote.WriteOwnRdpFile(pc);
                Assert.Equal(Path.Combine(temp, "abc", "New name.rdp"), second);
                Assert.False(File.Exists(first));
                Assert.Contains("screen mode id:i:2", File.ReadAllText(second));

                Remote.ForgetRdpFile(pc);
                Assert.False(Directory.Exists(Path.Combine(temp, "abc")));
            }
            finally
            {
                Remote.RdpFolder = before;
                try { Directory.Delete(temp, true); } catch { }
            }
        }

        [Fact]
        public void RdpFileAddressAndUserButNoPassword()
        {
            var pc = RemoteParse.RdpFile("screen mode id:i:2\r\nfull address:s:server.example:3390\r\nusername:s:DOMAIN\\me\r\npassword 51:b:0102\r\n", "Work");
            Assert.Equal("server.example:3390", pc.Address);
            Assert.Equal("DOMAIN\\me", pc.User);
            Assert.Equal("Work", pc.Name);
            Assert.Null(RemoteParse.RdpFile("username:s:me", "x"));
        }

        [Fact]
        public void RodasRdpFileKeepsMstscLinesAndNeverAPassword()
        {
            string first = RemoteParse.RdpFileText(null, "work.example", "me");
            Assert.Equal("full address:s:work.example\r\nusername:s:me\r\n", first);
            string later = RemoteParse.RdpFileText("full address:s:old\r\nusername:s:old\r\nscreen mode id:i:2\r\npassword 51:b:01\r\nuse multimon:i:1\r\n", "new.example", null);
            Assert.Equal("full address:s:new.example\r\nscreen mode id:i:2\r\nuse multimon:i:1\r\n", later);
        }

        [Fact]
        public void DistinctDropsRepeats()
        {
            var list = RemoteParse.Distinct(new[]
            {
                new RemoteComputer { Protocol = "rdp", Address = "Host1" },
                new RemoteComputer { Protocol = "rdp", Address = "host1" },
                new RemoteComputer { Protocol = "ssh", Address = "host1" },
            });
            Assert.Equal(2, list.Count);
        }
    }

    public class SearchAndNewMachineTests
    {
        private static Machine M(string name, string roda = null, bool hidden = false) =>
            new Machine { Id = "x:" + name, Kind = MachineKind.Rdp, InternalName = name, RodaName = roda, Hidden = hidden };

        [Fact]
        public void StartsWithBeforeWordBeforeContains()
        {
            var list = new[] { M("homework"), M("my-work-box"), M("Workstation"), M("work.example", "Work PC") };
            var found = MachineSearch.Match("work", list);
            Assert.Equal(new[] { "Work PC", "Workstation", "my-work-box", "homework" }, found.Select(m => m.DisplayName));
        }

        [Fact]
        public void TooShortOrHiddenFindsNothing()
        {
            Assert.Empty(MachineSearch.Match("w", new[] { M("work") }));
            Assert.Empty(MachineSearch.Match("dock", new[] { M("docker-desktop", hidden: true) }));
            Assert.Single(MachineSearch.Match("docker-desktop", new[] { M("docker-desktop", hidden: true) }));
        }

        [Fact]
        public void LabelSaysWhatOpens() =>
            Assert.Equal("Connect to Work PC (Remote Desktop)", MachineSearch.Label(M("work.example", "Work PC")));

        [Theory]
        [InlineData(@"D:\x\old.vhd", 1)]
        [InlineData(@"D:\x\new.VHDX", 2)]
        [InlineData(@"D:\x\ubuntu.iso", 2)]
        public void Generation(string file, int gen) => Assert.Equal(gen, NewMachine.GenerationFor(file));

        [Fact]
        public void NamesAndSecureBootGuess()
        {
            Assert.Equal("ubuntu (3)", NewMachine.SuggestName(@"D:\x\ubuntu.iso", new[] { "Ubuntu", "ubuntu (2)" }));
            Assert.Equal("Windows", NewMachine.GuessSecureBoot(@"D:\x\Win11_25H2.iso"));
            Assert.Equal("Linux", NewMachine.GuessSecureBoot(@"D:\x\debian-13.iso"));
        }
    }

    public sealed class ConvertDiskTests : IDisposable
    {
        private readonly string _dir = Directory.CreateTempSubdirectory("roda-convert-").FullName;

        public void Dispose() => Directory.Delete(_dir, true);

        // A batch file in qemu-img's place. cmd splits "subformat=dynamic" in two, so the disk is %8 and the output %9.
        private (string QemuImg, string Disk) StandIn(params string[] lines)
        {
            string qemuImg = Path.Combine(_dir, "qemu-img.cmd");
            File.WriteAllLines(qemuImg, lines.Prepend("@echo off"));
            string disk = Path.Combine(_dir, "old.qcow2");
            File.WriteAllText(disk, "disk");
            return (qemuImg, disk);
        }

        private IEnumerable<string> Files() => Directory.GetFiles(_dir).Select(Path.GetFileName).OrderBy(n => n);

        [Fact]
        public void TheVhdxIsThereOnlyOnceItIsWhole()
        {
            // fails if the .vhdx name is already taken while the converting goes on
            var (qemuImg, disk) = StandIn("echo whole>%9", "if exist \"%~dpn8.vhdx\" exit /b 1");
            string made = NewMachine.ConvertToVhdx(qemuImg, disk);
            Assert.Equal("whole", File.ReadAllText(made).Trim());
            Assert.Equal(new[] { "old.qcow2", "old.vhdx", "qemu-img.cmd" }, Files());
        }

        [Fact]
        public void AFailedConversionLeavesNoFileAndSaysWhy()
        {
            var (qemuImg, disk) = StandIn("echo half>%9", "echo No space left on device 1>&2", "exit /b 1");
            var error = Assert.Throws<InvalidOperationException>(() => NewMachine.ConvertToVhdx(qemuImg, disk));
            Assert.Contains("No space left on device", error.Message);
            Assert.Equal(new[] { "old.qcow2", "qemu-img.cmd" }, Files());
        }

        [Fact]
        public async Task AStoppedConversionLeavesNoFile()
        {
            var (qemuImg, disk) = StandIn("echo half>%9", "ping -n 60 127.0.0.1 >nul");
            using var stop = new CancellationTokenSource();
            var converting = Task.Run(() => NewMachine.ConvertToVhdx(qemuImg, disk, stop.Token));
            while (Files().Count() < 3 && !converting.IsCompleted) await Task.Delay(50);   // until it has begun writing
            stop.Cancel();
            await Assert.ThrowsAsync<OperationCanceledException>(() => converting.WaitAsync(TimeSpan.FromSeconds(20)));
            Assert.Equal(new[] { "old.qcow2", "qemu-img.cmd" }, Files());
        }
    }

    public class TextTests
    {
        [Fact]
        public void TranslationAndItsFallbacks()
        {
            var before = MachinesText.Translate;
            try
            {
                MachinesText.Translate = s => s == "Save" ? "Lagre" : s == "Connect to {0} ({1})" ? "Koble til {0}" : s == "Bad {0}" ? "Feil {1}" : s;
                Assert.Equal("Lagre", MachinesText.L("Save"));
                Assert.Equal("Koble til PC", MachinesText.L("Connect to {0} ({1})", "PC", "SSH"));
                Assert.Equal("Bad x", MachinesText.L("Bad {0}", "x"));   // a translation whose places do not fit
                MachinesText.Translate = s => throw new InvalidOperationException();
                Assert.Equal("Save", MachinesText.L("Save"));
            }
            finally
            {
                MachinesText.Translate = before;
            }
        }
    }

    public class AlertRuleTests
    {
        private static Machine Vm(MachineState s) => new Machine { Id = "hyperv:1", Kind = MachineKind.HyperV, InternalName = "Test", State = s };
        private static readonly DateTime T0 = new DateTime(2026, 12, 7, 9, 0, 0);

        [Fact]
        public void FirstReadingNeverAlerts()
        {
            var rule = new MachineAlertRule();
            Assert.Empty(rule.Update(new[] { Vm(MachineState.Off) }, T0));
        }

        [Fact]
        public void StoppedOnItsOwnAlerts()
        {
            var rule = new MachineAlertRule();
            rule.Update(new[] { Vm(MachineState.Running) }, T0);
            var alerts = rule.Update(new[] { Vm(MachineState.Off) }, T0.AddSeconds(5));
            Assert.Single(alerts);
            Assert.Contains("stopped", alerts[0].Title);
        }

        [Fact]
        public void StoppedByRodaDoesNotAlert()
        {
            var rule = new MachineAlertRule();
            rule.Update(new[] { Vm(MachineState.Running) }, T0);
            rule.NoteRequest("hyperv:1", MachineState.Off, T0.AddSeconds(1));
            Assert.Empty(rule.Update(new[] { Vm(MachineState.Stopping) }, T0.AddSeconds(3)));
            Assert.Empty(rule.Update(new[] { Vm(MachineState.Off) }, T0.AddSeconds(9)));
        }

        [Fact]
        public void SaveFromRodaWithOffOnTheWayDoesNotAlert()
        {
            // live test, 7 Dec 2026: Running, then a reading of Off while saving, then Saved
            var rule = new MachineAlertRule();
            rule.Update(new[] { Vm(MachineState.Running) }, T0);
            rule.NoteRequest("hyperv:1", MachineState.Saved, T0.AddSeconds(1));
            Assert.Empty(rule.Update(new[] { Vm(MachineState.Saving) }, T0.AddSeconds(3)));
            Assert.Empty(rule.Update(new[] { Vm(MachineState.Off) }, T0.AddSeconds(6)));
            Assert.Empty(rule.Update(new[] { Vm(MachineState.Saved) }, T0.AddSeconds(9)));
        }

        [Fact]
        public void OldRequestNoLongerExplains()
        {
            var rule = new MachineAlertRule();
            rule.Update(new[] { Vm(MachineState.Running) }, T0);
            rule.NoteRequest("hyperv:1", MachineState.Saved, T0);
            Assert.Single(rule.Update(new[] { Vm(MachineState.Saved) }, T0.AddMinutes(10)));
        }

        [Fact]
        public void SavedOnItsOwnAndFailedStartAlert()
        {
            var rule = new MachineAlertRule();
            rule.Update(new[] { Vm(MachineState.Running) }, T0);
            Assert.Contains("saved", rule.Update(new[] { Vm(MachineState.Saved) }, T0.AddSeconds(5)).Single().Title);

            var rule2 = new MachineAlertRule();
            rule2.Update(new[] { Vm(MachineState.Starting) }, T0);
            Assert.True(rule2.Update(new[] { Vm(MachineState.Off) }, T0.AddSeconds(5)).Single().IsFailure);
        }

        [Fact]
        public void WslNeverAlerts()
        {
            var rule = new MachineAlertRule();
            var d = new Machine { Id = "wsl:ubuntu", Kind = MachineKind.Wsl, State = MachineState.Running };
            rule.Update(new[] { d }, T0);
            d.State = MachineState.Off;
            Assert.Empty(rule.Update(new[] { d }, T0.AddSeconds(10)));
        }
    }

    public class StoreTests
    {
        [Theory] // 2346A
        [InlineData("hyperv:1", "vmconnect", true)]
        [InlineData("hyperv:1", "WindowsTerminal", false)]
        [InlineData("hyperv:1", "notepad", false)]
        [InlineData("wsl:ubuntu", "WindowsTerminal", true)]
        [InlineData("wsl:ubuntu", "msrdc", true)]
        [InlineData("wsl:ubuntu", "notepad", false)]
        [InlineData("wsl:ubuntu", null, false)]
        public void OnlyAMachinesOwnWindowsStayOnItsDesktop(string machine, string program, bool stays) =>
            Assert.Equal(stays, MachineDesktop.Keeps(machine, program));

        [Fact]
        public void AMachinesDesktopClosesWithItAndFollowsItsNameUntilRenamed() // 1849A, 4392A
        {
            var kept = new MachineDesktop { Name = "Build server" };
            var m = new Machine { Id = "hyperv:1", Kind = MachineKind.HyperV, InternalName = "build01", State = MachineState.Off, RodaName = "Build server" };
            Assert.Null(kept.Next("Build server", m, justOpened: true));   // Connect is starting it
            Assert.Equal("close", kept.Next("Build server", m, justOpened: false));
            m.State = MachineState.Running;
            Assert.Null(kept.Next("Build server", m, false));
            m.RodaName = "Builder";
            Assert.Equal("rename", kept.Next("Build server", m, false));
            Assert.Null(kept.Next("My own name", m, false));
            m.State = MachineState.Unknown;   // a reading that failed closes nothing
            Assert.Null(kept.Next("My own name", m, false));
        }

        [Fact]
        public void SavesAndLoadsWithoutPasswordsAndKeepsTags()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-machines-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                string file = Path.Combine(dir, "machines.json");
                var store = new MachinesStore(file);
                store.Update(d =>
                {
                    d.Computers.Add(new RemoteComputer { Name = "Work PC", Address = "work.example", User = "me" });
                    d.Tags["remote:" + d.Computers[0].Id] = new List<string> { "Work" };
                    d.Tags["wsl:ubuntu"] = new List<string>();
                    d.RodaNames["wsl:ubuntu"] = "Linux";
                });
                var again = MachinesStore.Load(file);
                Assert.Single(again.Computers);
                Assert.Single(again.Tags);
                Assert.DoesNotContain("password", File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);

                var store2 = new MachinesStore(file);
                var remote = store2.RemoteMachines();
                var wsl = new Machine { Id = "wsl:ubuntu", Kind = MachineKind.Wsl, InternalName = "Ubuntu" };
                store2.Apply(remote.Append(wsl));
                Assert.Equal("Work PC", remote[0].DisplayName);
                Assert.Equal("me@work.example", remote[0].InternalName);
                Assert.Equal(new[] { "Work" }, remote[0].Tags);
                Assert.Equal("Linux", wsl.DisplayName);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void AnOldFileWithFoldersLoadsWithTagsInstead()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-machines-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "machines.json");
                File.WriteAllText(file, "{\"Folders\":[\"Work\",\"Empty\"],\"FolderOf\":{\"wsl:ubuntu\":\"Work\",\"hyperv:1\":\"Work\"},\"Tags\":{\"wsl:ubuntu\":[\"lab\"]}}");
                var data = MachinesStore.Load(file);
                Assert.Empty(data.Folders);
                Assert.Empty(data.FolderOf);
                Assert.Equal(new[] { "lab", "Work" }, data.Tags["wsl:ubuntu"]);
                Assert.Equal(new[] { "Work" }, data.Tags["hyperv:1"]);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void TheProgramSearchPassesOverAFolderWindowsKeepsClosed()
        {
            // Program Files\WindowsApps threw out of the Machines menu (log of 13 Dec 2026); here a folder we may not list
            string dir = Path.Combine(Path.GetTempPath(), "roda-machines-tests-" + Guid.NewGuid().ToString("N"));
            var locked = Directory.CreateDirectory(Path.Combine(dir, "a-locked"));
            Directory.CreateDirectory(Path.Combine(dir, "b-open", "app"));
            File.WriteAllText(Path.Combine(dir, "b-open", "app", "tool.exe"), "");
            var me = System.Security.Principal.WindowsIdentity.GetCurrent().User;
            var deny = new System.Security.AccessControl.FileSystemAccessRule(me, System.Security.AccessControl.FileSystemRights.ListDirectory,
                                                                              System.Security.AccessControl.AccessControlType.Deny);
            var rules = locked.GetAccessControl();
            rules.AddAccessRule(deny);
            locked.SetAccessControl(rules);
            try
            {
                Assert.Equal(Path.Combine(dir, "b-open", "app", "tool.exe"), ClientPrograms.FindUnder(dir, new[] { "*/*" }, "tool.exe"));
            }
            finally
            {
                rules.RemoveAccessRule(deny);
                locked.SetAccessControl(rules);
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void BrokenFileStartsEmpty()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-machines-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "machines.json");
                File.WriteAllText(file, "{ not json");
                Assert.Empty(MachinesStore.Load(file).Computers);
                Assert.Equal("{ not json", File.ReadAllText(file + ".bad"));
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void A_file_that_is_locked_at_start_is_not_saved_over_with_an_empty_list()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-machines-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "machines.json");
                var seed = new MachinesStore(file);
                seed.Update(d => d.QemuFolders.Add("D:\\vm"));
                MachinesStore locked;
                using (new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.None))
                {
                    locked = new MachinesStore(file);
                    locked.Update(d => d.Pinned.Add("a"));   // must not write an empty list over the real file
                }
                locked.Update(d => d.Pinned.Add("b"));
                string saved = File.ReadAllText(file);
                Assert.Contains("vm", saved);   // the machine list read at the second try is kept
                Assert.Contains("\"b\"", saved);
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }

    public class PanelModelTests
    {
        private static Machine M(MachineKind kind, string name, MachineState state = MachineState.Off, params string[] tags) =>
            new Machine { Id = kind + ":" + name, Kind = kind, InternalName = name, State = state, Tags = tags.ToList() };

        private static MachinesSnapshot Snap() => new MachinesSnapshot
        {
            HyperV = HyperVAvailability.Ready,
            WhpxOn = false,
            RemoteDesktopOn = true,
            RemoteDesktopPort = 3390,
            VirtualMachines = { M(MachineKind.HyperV, "Win11", MachineState.Running) },
            QemuMachines = { M(MachineKind.Qemu, "Debian", MachineState.Saved, "Work") },
            Wsl = { M(MachineKind.Wsl, "Ubuntu", MachineState.Running), new Machine { Id = "wsl:docker", Kind = MachineKind.Wsl, InternalName = "docker-desktop", Hidden = true } },
            Remote = { M(MachineKind.Rdp, "Office PC", MachineState.Unknown, "Work"), M(MachineKind.Ssh, "Pi") },
        };

        private static PanelView View(MachinesSnapshot snap, PanelQuery q = null) => MachinesPanelModel.Build(snap, new MachinesData(), q);

        [Fact]
        public void EachKindOfThingGetsItsOwnBoxAndEveryEngineIsOneList()
        {
            var view = View(Snap());
            Assert.Equal(new[] { PanelBoxKind.VirtualMachines, PanelBoxKind.Outgoing }, view.Boxes.Select(b => b.Kind));
            var vms = view.Boxes[0].Lines.Select(l => (l.Machine.InternalName, l.Live ?? l.Marks.Single())).ToList();   // what runs says its engine on its second line
            Assert.Equal(new[] { ("Win11", "Hyper-V"), ("Debian", "QEMU"), ("Ubuntu", "WSL") }, vms);
            Assert.Equal(new[] { "RDP", "SSH" }, view.Boxes[1].Lines.Select(l => l.Marks.Single()));
            Assert.Contains(view.Tools, l => l.Tool == PanelTool.SwitchOnWhpx && l.IsFix);   // QEMU machines, no Hypervisor Platform
        }

        [Fact]
        public void AnotherProgramsDistributionIsLeftOutUntilAskedFor()
        {
            Assert.Equal(1, View(Snap()).HiddenCount);
            Assert.DoesNotContain(View(Snap()).Boxes[0].Lines, l => l.Machine.Hidden);
            Assert.Contains(View(Snap(), new PanelQuery { ShowHidden = true }).Boxes[0].Lines, l => l.Machine.Hidden);
        }

        [Fact]
        public void WhatRunsHasShowOnItsLineAndTheRestHasNot()
        {
            var lines = View(Snap()).Boxes[0].Lines.ToDictionary(l => l.Machine.InternalName);
            Assert.Contains(LineButton.Show, lines["Win11"].Buttons);
            Assert.Contains(LineButton.Show, lines["Ubuntu"].Buttons);
            Assert.DoesNotContain(LineButton.Show, lines["Debian"].Buttons);   // saved, not running
        }

        [Fact]
        public void ASearchOrATagNarrowsTheLines()
        {
            var bySearch = View(Snap(), new PanelQuery { Search = "ssh" });
            Assert.Equal(new[] { "Pi" }, bySearch.Boxes.Single().Lines.Select(l => l.Machine.InternalName));

            var byTag = View(Snap(), new PanelQuery { Tag = "work" });
            Assert.Equal(new[] { "Debian", "Office PC" }, byTag.Boxes.SelectMany(b => b.Lines).Select(l => l.Machine.InternalName));
            Assert.Equal(new[] { "Work" }, byTag.AllTags);
        }

        // 24 Dec 2026: Enter took the first line, whatever was typed
        [Fact]
        public void EnterTakesTheMachineWhoseNameFitsTheSearchBest()
        {
            var snap = new MachinesSnapshot { VirtualMachines = { M(MachineKind.HyperV, "Old Debian"), M(MachineKind.HyperV, "Debian test"), M(MachineKind.HyperV, "Debian") } };
            string Best(string typed) => MachinesPanelModel.BestMatch(View(snap, new PanelQuery { Search = typed }), typed)?.Machine.InternalName;
            Assert.Equal("Debian", Best("debian"));
            Assert.Equal("Debian test", Best("debian t"));
            Assert.Equal("Old Debian", Best("old"));
            Assert.Null(Best("zebra"));
            Assert.Null(Best(""));   // nothing typed: Enter starts nothing
        }

        [Fact]
        public void ASearchOpensAFoldedBoxItFindsSomethingIn()
        {
            PanelQuery Query(string typed) => new PanelQuery { Search = typed, IsFolded = k => k == PanelBoxKind.Outgoing };
            Assert.True(View(Snap(), Query("")).Boxes.Single(b => b.Kind == PanelBoxKind.Outgoing).Folded);
            Assert.False(View(Snap(), Query("pi")).Boxes.Single().Folded);
        }

        [Fact]
        public void TheBoxesStandInTheUsersOrderAndASearchFindsInOneTakenOff()
        {
            PanelQuery Query(string typed) => new PanelQuery { Search = typed, Boxes = new[] { PanelBoxKind.Outgoing } };
            Assert.Equal(new[] { PanelBoxKind.Outgoing }, View(Snap(), Query("")).Boxes.Select(b => b.Kind));
            Assert.Equal(new[] { PanelBoxKind.VirtualMachines }, View(Snap(), Query("debian")).Boxes.Select(b => b.Kind));
            var both = new PanelQuery { Boxes = new[] { PanelBoxKind.Outgoing, PanelBoxKind.VirtualMachines } };
            Assert.Equal(both.Boxes, View(Snap(), both).Boxes.Select(b => b.Kind));
        }

        [Fact]
        public void AToZIsOneSortedList()
        {
            var view = View(Snap(), new PanelQuery { AtoZ = true });
            Assert.Equal(new[] { PanelBoxKind.All }, view.Boxes.Select(b => b.Kind));
            Assert.Equal(new[] { "Debian", "Office PC", "Pi", "Ubuntu", "Win11" }, view.Boxes[0].Lines.Select(l => l.Machine.InternalName));
        }

        [Fact]
        public void WithNeitherEngineTheToolsSayWhatMachinesNeedAndOfferRodasQemu()
        {
            var view = View(new MachinesSnapshot { HyperV = HyperVAvailability.NotInstalled });
            var tools = view.Boxes.Single();
            Assert.Equal(PanelBoxKind.Tools, tools.Kind);
            Assert.Contains(tools.Lines, l => l.Tool == PanelTool.RodaQemu && l.IsFix);
            Assert.DoesNotContain(tools.Lines, l => l.Tool == PanelTool.SwitchOnWhpx);
        }

        [Fact]
        public void TheViewChangesItsSignatureOnlyWhenWhatIsShownChanges()
        {
            var snap = Snap();
            string before = View(snap).Signature;
            Assert.Equal(before, View(snap).Signature);
            snap.VirtualMachines[0].State = MachineState.Off;
            Assert.NotEqual(before, View(snap).Signature);
        }

        [Fact]
        public void BoxesFillThreeColumnsEachNextBoxUnderTheShortestOne()
        {
            PanelBox Box(int lines) => new PanelBox { Lines = Enumerable.Range(0, lines).Select(_ => new PanelLine()).ToList() };
            var boxes = new[] { Box(8), Box(2), Box(1), Box(3) };
            var columns = MachinesPanelModel.Columns(boxes);
            Assert.Equal(3, columns.Count);
            Assert.Equal(new[] { boxes[0] }, columns[0]);
            Assert.Equal(new[] { boxes[1] }, columns[1]);
            Assert.Equal(new[] { boxes[2], boxes[3] }, columns[2]);
        }

        [Fact]
        public void TagsAreTrimmedAndNeverTwiceWhateverTheCase()
        {
            Assert.Equal(new[] { "Work", "home lab" }, PanelTags.Parse(" Work, home lab ,, work"));
            Assert.Empty(PanelTags.Parse("  "));
        }

        [Fact]
        public void ToolsHoldTheRemoteDesktopSetupAndOnlyTheMultiProtocolProgramsFound()
        {
            var view = MachinesPanelModel.Build(new MachinesSnapshot(), new MachinesData(), new PanelQuery { ProgramsFound = new HashSet<string> { "mobaxterm", "putty" } });
            var tools = view.Tools;
            Assert.Equal(new[] { "mobaxterm" }, tools.Where(l => l.Tool == PanelTool.Program).Select(l => l.ProgramId));
        }
    }

    // Slice 3 (13 Dec 2026): Containers, the Tailscale box, running time and memory, folding boxes.
    public class SliceThreeTests
    {
        private const string TailnetJson = @"{""BackendState"":""Running"",""Self"":{""HostName"":""this-pc"",""Online"":true},
            ""Peer"":{""a"":{""HostName"":""nas"",""DNSName"":""nas.example.ts.net."",""OS"":""linux"",""Online"":true,""TailscaleIPs"":[""100.64.0.5"",""fd7a::5""]},
                      ""b"":{""HostName"":""laptop"",""DNSName"":""laptop.example.ts.net."",""OS"":""windows"",""Online"":false,""TailscaleIPs"":[""100.64.0.9""]}}}";

        private static Machine Wsl(string name, int version) =>
            new Machine { Id = "wsl:" + name, Kind = MachineKind.Wsl, InternalName = name, State = MachineState.Off, WslVersion = version };

        private static Machine Remote(string address, string protocol = "ssh") =>
            new Machine { Id = "remote:" + address, Kind = protocol == "rdp" ? MachineKind.Rdp : MachineKind.Ssh, InternalName = address, Remote = new RemoteComputer { Protocol = protocol, Name = address, Address = address } };

        private static List<PanelLine> Computers(PanelView view) => view.Boxes.Single(b => b.Kind == PanelBoxKind.Outgoing).Lines.Where(l => l.Machine != null || l.Peer != null).ToList();

        [Fact]
        public void WslOneSitsWithTheContainersAndWslTwoStaysAVirtualMachine()
        {
            var snap = new MachinesSnapshot { Wsl = { Wsl("old", 1), Wsl("new", 2) } };
            var view = MachinesPanelModel.Build(snap, new MachinesData(), null);
            Assert.Equal(new[] { "new" }, view.Boxes.Single(b => b.Kind == PanelBoxKind.VirtualMachines).Lines.Select(l => l.Machine.InternalName));
            var container = view.Boxes.Single(b => b.Kind == PanelBoxKind.Containers).Lines.Single();
            Assert.Equal("old", container.Machine.InternalName);
            Assert.Equal("WSL 1", container.Marks.Single());
        }

        [Fact]
        public void ImportDropsThisPcsOwnDomainFromTheUserNameButNotAnotherDomain()
        {
            Assert.Equal("Owner", RemoteImport.WithoutOwnDomain(Environment.UserDomainName + @"\Owner"));
            Assert.Equal("Owner", RemoteImport.WithoutOwnDomain(Environment.MachineName + @"\Owner"));
            Assert.Equal(@"OTHER\Owner", RemoteImport.WithoutOwnDomain(@"OTHER\Owner"));
            Assert.Equal("Owner", RemoteImport.WithoutOwnDomain("Owner"));
        }

        [Fact]
        public void TwoSavedComputersThatAreOneTailscalePeerReadAsOneLineUnlessHiddenAreShown()
        {
            var snap = new MachinesSnapshot
            {
                TailscalePeers = Tailscale.ParsePeers(TailnetJson),
                Remote = { Remote("100.64.0.5", "rdp"), Remote("nas.example.ts.net", "rdp"), Remote("laptop", "ssh") },
            };
            snap.Remote[0].Remote.User = @"DOMAIN\me";   // a different user name does not keep it a second line
            var view = MachinesPanelModel.Build(snap, new MachinesData(), new PanelQuery { ShowOffline = true });
            Assert.Equal(new[] { "nas.example.ts.net", "laptop" }, Computers(view).Select(l => l.Machine.Remote.Address));   // the named one stays
            view = MachinesPanelModel.Build(snap, new MachinesData(), new PanelQuery { ShowHidden = true, ShowOffline = true });
            Assert.Equal(3, Computers(view).Count);
        }

        [Fact]
        public void TheTailnetIsReadAndAStoppedOrSignedOutTailscaleGivesNothing()
        {
            var peers = Tailscale.ParsePeers(TailnetJson);
            Assert.Equal(new[] { "nas", "laptop" }, peers.Select(p => p.HostName));   // online first
            Assert.Equal("nas.example.ts.net", peers[0].DnsName);
            Assert.False(peers[1].Online);
            Assert.Null(Tailscale.ParsePeers(@"{""BackendState"":""NeedsLogin"",""Peer"":{}}"));
            Assert.Null(Tailscale.ParsePeers("not json"));
            Assert.Null(Tailscale.ParsePeers(null));
        }

        // 4258A: files go only to one's own machines, whatever the others are called
        [Fact]
        public void OnlyMachinesOfTheSameOwnerAreMine()
        {
            var peers = Tailscale.ParsePeers(@"{""BackendState"":""Running"",""Self"":{""UserID"":7001},""Peer"":{
                ""a"":{""HostName"":""laptop"",""DNSName"":""laptop.example.ts.net."",""UserID"":7001,""Online"":true,""TaildropTarget"":1,""TailscaleIPs"":[""100.64.0.5""]},
                ""b"":{""HostName"":""laptop"",""DNSName"":""laptop-1.other.ts.net."",""UserID"":7002,""Online"":true,""TaildropTarget"":1,""TailscaleIPs"":[""100.64.0.6""]},
                ""c"":{""HostName"":""server"",""UserID"":7001,""Tags"":[""tag:shared""],""Online"":true,""TailscaleIPs"":[""100.64.0.7""]},
                ""d"":{""HostName"":""unknown"",""Online"":true,""TailscaleIPs"":[""100.64.0.8""]},
                ""e"":{""HostName"":""tv"",""UserID"":7001,""Online"":true,""TaildropTarget"":7,""TailscaleIPs"":[""100.64.0.9""]}}}");
            Assert.Equal(new[] { "100.64.0.5", "100.64.0.9" }, peers.Where(p => p.Mine).Select(p => p.Addresses[0]));
            Assert.Equal(new[] { true, false }, peers.Where(p => p.Mine).Select(p => p.TakesFiles));
            Assert.DoesNotContain(Tailscale.ParsePeers(TailnetJson), p => p.Mine);   // no owner given: not taken for one's own
        }

        [Theory]
        [InlineData("100.64.0.5", "100.64.0.5:")]
        [InlineData("fd7a::5", "[fd7a::5]:")]
        public async Task AFileGoesToTailscaleAsOneArgumentAndAFailureIsToldInItsWords(string address, string target)
        {
            const string path = @"D:\Papers\-Kari's blåbær, 100% ""sure"".txt";
            var peer = new TailscalePeer { HostName = "laptop", Addresses = { address } };
            string[] sent = null;
            var answer = (true, "");
            Task<(string name, string error)> Send() => Tailscale.SendFileAsync(peer, path, default, (args, timeout, cancel) => { sent = args.ToArray(); return Task.FromResult(answer); });

            Assert.Null((await Send()).error);
            Assert.Equal(new[] { "file", "cp", path, target }, sent);
            answer = (false, "# warning: laptop is not replying; trying anyway\ncan't send to laptop: peer is offline\n");
            Assert.Equal((null, "can't send to laptop: peer is offline"), await Send());
        }

        [Theory]
        [InlineData("nas", true)]
        [InlineData("NAS:2222", true)]
        [InlineData("nas.example.ts.net", true)]
        [InlineData("100.64.0.5", true)]
        [InlineData("nas2", false)]
        [InlineData("", false)]
        public void ASavedAddressIsAPeerByNameOrAddress(string saved, bool expected)
        {
            Assert.Equal(expected, Tailscale.ParsePeers(TailnetJson)[0].Matches(saved));
        }

        // TailRemote (13 Dec 2026): its page over Tailscale, on the MagicDNS name its certificate is made for
        [Theory]
        [InlineData("laptop", "https://laptop.example.ts.net:7443/")]
        [InlineData("nas.example.ts.net", "https://nas.example.ts.net:7443/")]
        [InlineData("https://nas.example.ts.net:7443/", "https://nas.example.ts.net:7443/")]
        [InlineData("100.64.0.5:8443", "https://100.64.0.5:8443/")]
        [InlineData("elsewhere", "https://elsewhere:7443/")]
        public void ATailRemoteEntryOpensItsPageOnTheTailnetName(string address, string expected)
        {
            var pc = new RemoteComputer { Protocol = "tailremote", Address = address };
            Assert.Equal(MachineKind.TailRemote, pc.Kind);
            Assert.Equal(expected, ClientPrograms.TailRemoteLink(pc, Tailscale.ParsePeers(TailnetJson)));
        }

        [Theory]
        [InlineData("https://nas.example.ts.net:7443/?token=secret")]   // LAN mode's token: Roda keeps no secrets
        [InlineData("http://192.168.1.20:7444/")]
        [InlineData("file:///C:/Windows/System32/calc.exe")]
        [InlineData("")]
        public void ATailRemoteEntryWithATokenOrAnotherKindOfLinkIsRefused(string address)
        {
            Assert.Throws<ArgumentException>(() => ClientPrograms.TailRemoteLink(new RemoteComputer { Protocol = "tailremote", Address = address }, null));
        }

        [Fact]
        public void ATailRemoteEntryIsAnOutgoingLineWithItsMark()
        {
            var m = new Machine { Id = "remote:tr", Kind = MachineKind.TailRemote, InternalName = "Studio Mac", Remote = new RemoteComputer { Protocol = "tailremote", Name = "Studio Mac", Address = "studio" } };
            var line = MachinesPanelModel.Build(new MachinesSnapshot { Remote = { m } }, new MachinesData(), null)
                .Boxes.Single(b => b.Kind == PanelBoxKind.Outgoing).Lines.Single();
            Assert.Equal("TailRemote", line.Marks.Single());
        }

        // The owner, 23 Dec 2026: "where do we show the remote connections we are connected to?"
        [Fact]
        public void OtherComputersAreGroupedByConnectedReachableAndSavedAndTheOfflineOnesAreFolded()
        {
            var peers = Tailscale.ParsePeers(TailnetJson);
            var open = Remote("office", "rdp");
            open.ConnectionProcessId = 42;
            open.ConnectedSince = DateTime.Now.AddMinutes(-42.5);
            var snap = new MachinesSnapshot { TailscalePeers = peers, Remote = { Remote("elsewhere"), Remote("nas"), open } };
            var box = MachinesPanelModel.Build(snap, new MachinesData(), null).Boxes.Single(b => b.Kind == PanelBoxKind.Outgoing);
            Assert.Equal(new[] { "You are connected to", "office", "Can be reached", "nas", "Saved", "elsewhere", "Show offline ones (1)" }, box.Lines.Select(l => l.Text ?? l.Machine.InternalName));
            Assert.Equal(3, box.Count);   // captions are not computers

            var lines = box.Lines.Where(l => l.Machine != null).ToDictionary(l => l.Machine.InternalName);
            Assert.True(lines["office"].On);
            Assert.Equal("Remote Desktop, 42 min", lines["office"].Live);
            Assert.Contains(LineButton.Show, lines["office"].Buttons);
            Assert.True(lines["nas"].IsRing && lines["nas"].On == null);   // online is not connected
            Assert.Contains("Tailscale", lines["nas"].Marks);
            Assert.False(lines["elsewhere"].HasDot);   // Roda does not know whether it is on

            var all = Computers(MachinesPanelModel.Build(snap, new MachinesData(), new PanelQuery { ShowOffline = true }));
            Assert.False(all.Single(l => l.Peer?.HostName == "laptop").On);
        }

        [Fact]
        public void AnOpenWindowToATailscaleComputerThatIsNotSavedShowsAsConnected()
        {
            var peers = Tailscale.ParsePeers(TailnetJson);
            peers[0].OpenConnection = new Machine { Kind = MachineKind.Rdp, ConnectionProcessId = 7, Remote = new RemoteComputer { Protocol = "rdp" } };
            var line = Computers(MachinesPanelModel.Build(new MachinesSnapshot { TailscalePeers = peers }, new MachinesData(), null)).Single();
            Assert.True(line.On);
            Assert.Equal("Remote Desktop", line.Live);
            Assert.Equal(new[] { LineButton.Show }, line.Buttons);
        }

        [Fact]
        public void OfTwoSavedEntriesForOneComputerTheConnectedOneIsKept()
        {
            var byAddress = Remote("100.64.0.5", "rdp");
            byAddress.ConnectionProcessId = 9;
            var snap = new MachinesSnapshot { TailscalePeers = Tailscale.ParsePeers(TailnetJson), Remote = { Remote("nas", "rdp"), byAddress } };
            Assert.True(Computers(MachinesPanelModel.Build(snap, new MachinesData(), null)).Single(l => l.Machine != null).On);
        }

        [Theory]
        [InlineData(@"""C:\Windows\system32\mstsc.exe"" /v:nas", "nas")]
        [InlineData(@"mstsc.exe /f /v:""nas:3390"" /admin", "nas:3390")]
        [InlineData(@"""C:\Windows\system32\mstsc.exe"" ""C:\some folder\x.rdp""", "pc.example")]
        [InlineData(@"mstsc.exe", null)]
        public void TheAddressOfARemoteDesktopWindowIsReadFromItsCommandLineOrItsFile(string commandLine, string expected)
        {
            Assert.Equal(expected, RemoteParse.RdpAddress(commandLine, f => f.EndsWith(@"some folder\x.rdp") ? "screen mode id:i:2\r\nfull address:s:pc.example\r\n" : null));
        }

        [Theory]
        [InlineData("ssh.exe nas", "nas")]
        [InlineData(@"""C:\Windows\System32\OpenSSH\ssh.exe"" -J me@jump -p 2222 me@nas", "nas")]
        [InlineData("ssh -v nas uptime", "nas")]
        [InlineData("ssh -V", null)]
        public void TheHostOfAnSshSessionIsReadFromItsCommandLine(string commandLine, string expected)
        {
            Assert.Equal(expected, RemoteParse.SshHost(commandLine));
        }

        [Fact]
        public void NoComputersWithoutTailscaleOrWhenATagNarrowsThePanelAndASearchFindsAnOfflineOne()
        {
            Assert.DoesNotContain(MachinesPanelModel.Build(new MachinesSnapshot(), new MachinesData(), null).Boxes, b => b.Kind == PanelBoxKind.Outgoing);
            var snap = new MachinesSnapshot { TailscalePeers = Tailscale.ParsePeers(TailnetJson) };
            Assert.Empty(MachinesPanelModel.Build(snap, new MachinesData(), new PanelQuery { Tag = "Work" }).Boxes);
            var found = MachinesPanelModel.Build(snap, new MachinesData(), new PanelQuery { Search = "lapt" });
            Assert.Equal("laptop", Computers(found).Single().Peer.HostName);
        }

        [Fact]
        public void AFoldedBoxIsMarkedAndTakesNoRoomInTheColumns()
        {
            var snap = new MachinesSnapshot { Wsl = { Wsl("new", 2), Wsl("other", 2) }, Remote = { Remote("a"), Remote("b"), Remote("c") } };
            var view = MachinesPanelModel.Build(snap, new MachinesData(), new PanelQuery { IsFolded = k => k == PanelBoxKind.Outgoing });
            Assert.True(view.Boxes.Single(b => b.Kind == PanelBoxKind.Outgoing).Folded);
            Assert.False(view.Boxes.Single(b => b.Kind == PanelBoxKind.VirtualMachines).Folded);
            Assert.NotEqual(view.Signature, MachinesPanelModel.Build(snap, new MachinesData(), null).Signature);
        }

        [Fact]
        public void RunningTextSaysHowLongAndHowMuchMemoryWhereKnown()
        {
            var now = new DateTime(2026, 12, 13, 12, 0, 0);
            Assert.Equal("up 5 min", RunningText.Of(new Machine { Started = now.AddMinutes(-5) }, now));
            Assert.Equal("up 2 h 5 min, 2 GB", RunningText.Of(new Machine { Started = now.AddMinutes(-125), MemoryBytes = 2_000_000_000 }, now));
            Assert.Equal("up 3 d 4 h", RunningText.Of(new Machine { Started = now.AddHours(-76) }, now));
            Assert.Equal("", RunningText.Of(new Machine(), now));
        }
    }

    // Slice 2 (13 Dec 2026): the New machine window's facts, the programs a computer opens with, and Remote Desktop setup.
    public class SliceTwoTests
    {
        [Theory]
        [InlineData("Win11_24H2_English_x64.iso", true)]
        [InlineData("windows 11 pro.iso", true)]
        [InlineData("Windows_10_22H2.iso", false)]
        [InlineData("ubuntu-24.04.iso", false)]
        public void AWindows11DiscIsRecognisedByItsName(string file, bool expected) => Assert.Equal(expected, DiskImage.LooksLikeWindows11(file));

        [Fact]
        public void AnImageOnANetworkShareIsNotInternal()
        {
            Assert.Equal(ImageStorage.Network, DiskImage.StorageOf(@"\\server\share\disk.qcow2"));
            Assert.Equal(ImageStorage.Internal, DiskImage.StorageOf(Path.Combine(Environment.SystemDirectory, "disk.qcow2")));
        }

        [Fact]
        public void TheLinksFileOnlyOffersWebPages()
        {
            var links = DiskImage.ParseLinks("[{\"name\":\"Ubuntu\",\"url\":\"https://ubuntu.com/download\"},{\"name\":\"Run\",\"url\":\"file:///c:/x.exe\"},{\"name\":\"\",\"url\":\"https://a.example\"}]");
            Assert.Equal(new[] { "Ubuntu" }, links.Select(l => l.Name));
            Assert.Empty(DiskImage.ParseLinks("not json"));
        }

        [Fact]
        public void TheShippedLinksFileCanBeRead() =>
            Assert.NotEmpty(DiskImage.LoadLinks(AppContext.BaseDirectory));

        [Fact]
        public void AComputerOpensWithItsOwnChoiceThenTheProtocolsDefaultThenWindowsOwn()
        {
            var data = new MachinesData();
            var ssh = new RemoteComputer { Protocol = "ssh", Address = "a.example" };
            Func<ClientProgram, bool> all = _ => true;
            Assert.Same(ClientPrograms.WindowsSsh, ClientPrograms.Choose(ssh, data, all));

            data.DefaultPrograms["ssh"] = "putty";
            Assert.Same(ClientPrograms.Putty, ClientPrograms.Choose(ssh, data, all));

            ssh.OpenWith = "ssh";
            Assert.Same(ClientPrograms.WindowsSsh, ClientPrograms.Choose(ssh, data, all));

            // a program that was uninstalled falls back instead of failing
            ssh.OpenWith = "putty";
            Assert.Same(ClientPrograms.WindowsSsh, ClientPrograms.Choose(ssh, data, p => p.IsWindowsOwn));
        }

        [Fact]
        public void PuttyAndSftpGetTheComputersPortAndUser()
        {
            var pc = new RemoteComputer { Protocol = "ssh", Address = "files.example", User = "me", Port = 2222 };
            Assert.Equal(new[] { "-ssh", "-P", "2222", "me@files.example" }, ClientPrograms.PuttyArguments(pc));
            Assert.Equal("sftp://me@files.example:2222/", ClientPrograms.SftpUrl(pc));
            pc.Port = 0;
            Assert.Equal("sftp://me@files.example/", ClientPrograms.SftpUrl(pc));
        }

        [Fact]
        public void AnAddressThatLooksLikeAnOptionIsNeverHandedToAProgram()
        {
            var pc = new RemoteComputer { Protocol = "ssh", Address = "-oProxyCommand=calc" };
            Assert.Throws<ArgumentException>(() => ClientPrograms.PuttyArguments(pc));
            Assert.Throws<ArgumentException>(() => ClientPrograms.SftpUrl(pc));
        }

        [Fact]
        public void RdpDefaultsFillWhatTheEntryDoesNotSayAndReplaceTheirOwnLines()
        {
            var defaults = new RdpDefaults { Set = true, User = "me", Domain = "CORP", FullScreen = false, Drives = true };
            string text = RemoteParse.RdpFileText("screen mode id:i:2\r\nsession bpp:i:32\r\n", "pc.example", null, defaults);
            Assert.Equal("full address:s:pc.example\r\nusername:s:CORP\\me\r\nsession bpp:i:32\r\nscreen mode id:i:1\r\nuse multimon:i:0\r\nredirectclipboard:i:1\r\nredirectdrives:i:1\r\nredirectprinters:i:0\r\n", text);
            // the entry's own user name wins over the default
            Assert.Contains("username:s:other\r\n", RemoteParse.RdpFileText(null, "pc.example", "other", defaults));
        }

        [Fact]
        public void RdpDefaultsDoNothingUntilTheSetupWindowHasSavedThem()
        {
            Assert.Equal("full address:s:pc.example\r\nscreen mode id:i:2\r\n", RemoteParse.RdpFileText("screen mode id:i:2\r\n", "pc.example", null, new RdpDefaults()));
        }

        [Theory]
        [InlineData("Core", true)]
        [InlineData("CoreSingleLanguage", true)]
        [InlineData("Professional", false)]
        [InlineData("Enterprise", false)]
        [InlineData(null, false)]
        public void WindowsHomeCannotHostRemoteDesktop(string edition, bool home) => Assert.Equal(home, RemoteDesktopSetup.IsHomeEdition(edition));

        [Fact]
        public void TheSetupReadsWhoIsConnectedAndWhatTheFirewallAllows()
        {
            var names = RemoteDesktopSetup.ParseConnected(" USERNAME              SESSIONNAME        ID  STATE   IDLE TIME  LOGON TIME\r\n>erlbon                console             1  Active      none   12.12.2026 00:33\r\n anna                  rdp-tcp#4           2  Active          .   12.12.2026 01:10\r\n");
            Assert.Equal(new[] { "anna" }, names);

            var state = new RemoteDesktopState();
            RemoteDesktopSetup.ParseReading("PROFILE=Domain, Private\r\nREMOTE=100.64.0.0/10,100.64.0.0/10\r\nACCOUNT=PC\\anna\r\n", state);
            Assert.True(state.Domain);
            Assert.True(state.Private);
            Assert.False(state.Public);
            Assert.True(state.TailnetOnly);
            Assert.Equal(new[] { "PC\\anna" }, state.Accounts);
        }

        [Fact]
        public void TheAdministratorScriptHoldsOnlyPlainAccountNames()
        {
            // the script runs with administrator rights: a quote must never get into it
            var evil = new RemoteDesktopChange { On = true, AddAccounts = { "x'; Remove-Item C:\\ -Recurse; '" } };
            Assert.Throws<ArgumentException>(() => RemoteDesktopSetup.BuildScript(evil));

            string script = RemoteDesktopSetup.BuildScript(new RemoteDesktopChange
            {
                On = true, OldPort = 3389, Port = 3390, Private = true, TailnetOnly = true, AddAccounts = { "PC\\anna" },
            });
            Assert.Contains("fDenyTSConnections -Value 0", script);
            Assert.Contains("PortNumber -Value 3390", script);
            Assert.Contains("Add-LocalGroupMember -SID S-1-5-32-555 -Member 'PC\\anna'", script);
            Assert.Contains("-Profile Private -RemoteAddress 100.64.0.0/10", script);
            Assert.Contains("-LocalPort 3390", script);
        }

        [Fact]
        public void SwitchingOffNeedsNoNetworkAndClosesTheFirewall()
        {
            string script = RemoteDesktopSetup.BuildScript(new RemoteDesktopChange { On = false, Private = false });
            Assert.Contains("fDenyTSConnections -Value 1", script);
            Assert.Contains("Disable-NetFirewallRule", script);
            Assert.Throws<ArgumentException>(() => RemoteDesktopSetup.BuildScript(new RemoteDesktopChange { On = true, Private = false }));
        }
    }

    public class SliceFourTests
    {
        private static Machine Entry(RemoteComputer pc) => new Machine { Id = "remote:" + pc.Id, Kind = pc.Kind, InternalName = pc.Address, Remote = pc };

        private static Machine Vm(string name, MachineState state) =>
            new Machine { Id = "hyperv:" + name, Kind = MachineKind.HyperV, InternalName = name, State = state };

        [Fact]
        public void ADatabaseAndAFileServerAreSavedEntriesInTheirOwnPlace()
        {
            var db = Entry(new RemoteComputer { Protocol = "postgresql", Name = "Orders", Address = "db.example" });
            var ftp = Entry(new RemoteComputer { Protocol = "sftp", Name = "Drop", Address = "files.example" });
            var rdp = Entry(new RemoteComputer { Protocol = "rdp", Name = "Office", Address = "pc.example" });
            Assert.Equal(MachineKind.Database, db.Kind);
            Assert.Equal(MachineKind.FileServer, ftp.Kind);
            Assert.True(db.IsRemote && ftp.IsRemote);
            Assert.False(db.IsRemoteComputer || ftp.IsRemoteComputer);
            Assert.True(rdp.IsRemoteComputer);

            var snap = new MachinesSnapshot { Remote = { db, ftp, rdp } };
            var view = MachinesPanelModel.Build(snap, new MachinesData(), null);
            var others = view.Boxes.Single().Lines;   // one box since 23 Dec 2026, and no captions when all are just saved
            Assert.Equal(new[] { db, ftp, rdp }, others.Select(l => l.Machine));
            Assert.Equal("SFTP", others.Single(l => l.Machine == ftp).Marks.Single());
            Assert.Equal("SQL Server", ServerProtocols.Mark("sqlserver"));
        }

        [Fact]
        public void APinnedMachineIsTheFirstInItsBoxWhetherItRunsOrNot()
        {
            var off = Vm("Lab", MachineState.Off);
            var running = Vm("Win11", MachineState.Running);
            var other = Vm("Spare", MachineState.Off);
            var rdp = Entry(new RemoteComputer { Protocol = "rdp", Name = "Office", Address = "pc.example" });
            var snap = new MachinesSnapshot { VirtualMachines = { running, other, off }, Remote = { rdp } };
            var data = new MachinesData { Pinned = { off.Id } };
            var lines = MachinesPanelModel.Build(snap, data, null).Boxes.Single(b => b.Kind == PanelBoxKind.VirtualMachines).Lines;
            Assert.Equal(new[] { "Lab", "Win11", "Spare" }, lines.Select(l => l.Machine.InternalName));
        }

        [Fact]
        public void SmallButtonsAppearOnlyWhereTheyWork()
        {
            var qemu = new Machine { Id = "qemu:d", Kind = MachineKind.Qemu, InternalName = "d", State = MachineState.Running, SpicePort = 5930, VncPort = 5901 };
            var off = new Machine { Id = "qemu:o", Kind = MachineKind.Qemu, InternalName = "o", State = MachineState.Off, SpicePort = 5930, VncPort = 5901 };
            var ssh = new Machine { Id = "remote:s", Kind = MachineKind.Ssh, InternalName = "s", Remote = new RemoteComputer { Protocol = "ssh", Address = "s" } };
            var rdp = new Machine { Id = "remote:r", Kind = MachineKind.Rdp, InternalName = "r", Remote = new RemoteComputer { Protocol = "rdp", Address = "r" } };
            var snap = new MachinesSnapshot { QemuMachines = { qemu, off }, Remote = { ssh, rdp } };
            var lines = MachinesPanelModel.Build(snap, new MachinesData(), new PanelQuery { SpiceViewerFound = true }).Boxes.SelectMany(b => b.Lines).Where(l => l.Machine != null).ToDictionary(l => l.Machine.InternalName);
            Assert.Equal(new[] { LineButton.Show, LineButton.Screen, LineButton.Quadrum }, lines["d"].Buttons);
            Assert.Empty(lines["o"].Buttons);
            Assert.Equal(new[] { LineButton.Files }, lines["s"].Buttons);
            Assert.Empty(lines["r"].Buttons);

            var noViewer = MachinesPanelModel.Build(snap, new MachinesData(), null).Boxes.SelectMany(b => b.Lines).Single(l => l.Machine == qemu);
            Assert.Equal(new[] { LineButton.Show, LineButton.Quadrum }, noViewer.Buttons);
        }

        [Fact]
        public void EachKindOfEntryGetsItsProgramsAndTheChosenOneWins()
        {
            Assert.Equal(new[] { "ssms", "dbeaver" }, ClientPrograms.For("sqlserver").Select(p => p.Id));
            Assert.Equal(new[] { "dbeaver" }, ClientPrograms.For("postgresql").Select(p => p.Id));
            Assert.Equal(new[] { "explorer" }, ClientPrograms.For("smb").Select(p => p.Id));
            Assert.Equal(new[] { "winscp" }, ClientPrograms.For("webdav").Select(p => p.Id));

            var pc = new RemoteComputer { Protocol = "sqlserver", Address = "db" };
            Func<ClientProgram, bool> both = p => true;
            Assert.Equal("ssms", ClientPrograms.Choose(pc, new MachinesData(), both).Id);
            Assert.Equal("dbeaver", ClientPrograms.Choose(pc, new MachinesData { DefaultPrograms = { ["sqlserver"] = "dbeaver" } }, both).Id);
            Assert.Equal("dbeaver", ClientPrograms.Choose(pc, new MachinesData(), p => p.Id == "dbeaver").Id);
            Assert.Null(ClientPrograms.Choose(pc, new MachinesData(), p => false));
        }

        [Fact]
        public void TheCommandLinesCarryNoPasswordAndRefuseAnythingUnsafe()
        {
            var pc = new RemoteComputer { Protocol = "sqlserver", Name = "Orders", Address = "db.example", Port = 1444, Path = "shop", User = "anna" };
            Assert.Equal(new[] { "-S", "db.example,1444", "-d", "shop", "-U", "anna" }, ClientPrograms.SsmsArguments(pc));
            Assert.Equal(new[] { "-S", "db.example" }, ClientPrograms.SsmsArguments(new RemoteComputer { Protocol = "sqlserver", Address = "db.example" }));

            var dbeaver = ClientPrograms.DbeaverArguments(pc);
            Assert.Equal("-con", dbeaver[0]);
            Assert.Contains("host=db.example|port=1444|database=shop|user=anna|name=Orders|connect=true", dbeaver[1]);
            Assert.DoesNotContain("password", dbeaver[1], StringComparison.OrdinalIgnoreCase);

            Assert.Throws<ArgumentException>(() => ClientPrograms.SsmsArguments(new RemoteComputer { Protocol = "sqlserver", Address = "db -x calc" }));
            Assert.Throws<ArgumentException>(() => ClientPrograms.DbeaverArguments(new RemoteComputer { Protocol = "postgresql", Address = "db", Path = "a|b" }));
        }

        [Fact]
        public void AFileServerBecomesALinkOrAShareAndKeepsItsFolder()
        {
            Assert.Equal("sftp://anna@files.example:2222/in/my%20docs",
                ClientPrograms.FileUrl(new RemoteComputer { Protocol = "sftp", Address = "files.example", Port = 2222, User = "anna", Path = "in/my docs" }));
            Assert.Equal("ftpes://files.example/", ClientPrograms.FileUrl(new RemoteComputer { Protocol = "ftps", Address = "files.example" }));
            Assert.Equal("https://dav.example/", ClientPrograms.FileUrl(new RemoteComputer { Protocol = "webdav", Address = "dav.example" }));
            Assert.Equal(@"\\nas\media\films", ClientPrograms.SharePath(new RemoteComputer { Protocol = "smb", Address = "nas", Path = "media/films" }));
            Assert.Equal(@"\\nas", ClientPrograms.SharePath(new RemoteComputer { Protocol = "smb", Address = "nas" }));
        }

        [Fact]
        public void AProgramIsFoundInAFolderWithAVersionInItsName()
        {
            string root = Path.Combine(Path.GetTempPath(), "roda-slice4-" + Guid.NewGuid().ToString("N"));
            try
            {
                string ide = Path.Combine(root, "Microsoft SQL Server Management Studio 21", "Common7", "IDE");
                Directory.CreateDirectory(ide);
                File.WriteAllText(Path.Combine(ide, "Ssms.exe"), "");
                var patterns = new[] { "Microsoft SQL Server Management Studio */Common7/IDE" };
                Assert.Equal(Path.Combine(ide, "Ssms.exe"), ClientPrograms.FindUnder(root, patterns, "Ssms.exe"));
                Assert.Null(ClientPrograms.FindUnder(root, new[] { "Nothing */Common7/IDE" }, "Ssms.exe"));
            }
            finally { if (Directory.Exists(root)) Directory.Delete(root, true); }
        }

        [Fact]
        public void ACitrixEntryIsOutgoingAndOpensOnlyAnIcaFileOrAWebAddress()
        {
            var ica = Entry(new RemoteComputer { Protocol = "ica", Name = "Work desktop", Address = "work.ica" });
            Assert.Equal(MachineKind.Ica, ica.Kind);
            Assert.True(ica.IsRemote);
            Assert.False(ica.IsRemoteComputer);
            var view = MachinesPanelModel.Build(new MachinesSnapshot { Remote = { ica } }, new MachinesData(), null);
            var line = view.Boxes.Single(b => b.Kind == PanelBoxKind.Outgoing).Lines.Single(l => l.Machine == ica);
            Assert.Equal("ICA", line.Marks.Single());

            Assert.Equal("work.ica", ClientPrograms.IcaTarget(new RemoteComputer { Address = " work.ica " }, f => f == "work.ica"));
            Assert.Equal("https://workspace.example/", ClientPrograms.IcaTarget(new RemoteComputer { Address = "https://workspace.example" }, f => false));
            Assert.Throws<FileNotFoundException>(() => ClientPrograms.IcaTarget(new RemoteComputer { Address = "gone.ICA" }, f => false));
            Assert.Throws<ArgumentException>(() => ClientPrograms.IcaTarget(new RemoteComputer { Address = "file:///etc/x" }, f => true));
            Assert.Throws<ArgumentException>(() => ClientPrograms.IcaTarget(new RemoteComputer { Address = "calc.exe" }, f => true));
        }

        [Fact]
        public void BoxColoursFollowTheChoiceAndFallBackToTheThemesOwn()
        {
            var data = new MachinesData();
            Assert.Null(BoxColourSet.Of(data, PanelBoxKind.Outgoing));   // a colour that says nothing reads as one that does
            Assert.Null(BoxColourSet.Of(data, PanelBoxKind.VirtualMachines));
            data.BoxColours["Outgoing"] = "rose";
            Assert.Equal("rose", BoxColourSet.Of(data, PanelBoxKind.Outgoing).Id);
            data.BoxColours["Outgoing"] = BoxColourSet.Default;
            Assert.Null(BoxColourSet.Of(data, PanelBoxKind.Outgoing));
            data.BoxColours["Outgoing"] = "gone";
            Assert.Null(BoxColourSet.Of(data, PanelBoxKind.Outgoing));

            // the Programs menu's boxes: the theme's own ground until a colour is chosen (2979B)
            Assert.Null(BoxColourSet.Named(data, BoxColourSet.ProgramsBox, null));
            data.BoxColours[BoxColourSet.ProgramsBox] = "teal";
            Assert.Equal("teal", BoxColourSet.Named(data, BoxColourSet.ProgramsBox, null).Id);
            data.BoxColours[BoxColourSet.ProgramsBox] = BoxColourSet.Default;
            Assert.Null(BoxColourSet.Named(data, BoxColourSet.ProgramsBox, null));
        }

        [Fact]
        public void PinsAndColoursSurviveASaveAndLoad()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-slice4-" + Guid.NewGuid().ToString("N"));
            try
            {
                string file = Path.Combine(dir, "machines.json");
                new MachinesStore(file).Update(d => { d.Pinned.Add("hyperv:Lab"); d.BoxColours["Tools"] = "teal"; d.Computers.Add(new RemoteComputer { Protocol = "sqlserver", Address = "db", Path = "shop" }); });
                var again = MachinesStore.Load(file);
                Assert.Equal(new[] { "hyperv:Lab" }, again.Pinned);
                Assert.Equal("teal", again.BoxColours["Tools"]);
                Assert.Equal("shop", again.Computers.Single().Path);
            }
            finally { if (Directory.Exists(dir)) Directory.Delete(dir, true); }
        }
    }

    // 1953B-1956A: the container programs and their containers
    public class ContainerTests
    {
        private static readonly ContainerProgram Kiri = new ContainerProgram { Name = "Kiri", Running = true, Pipe = "kiri" };

        // GET /containers/json as Docker, Podman and Kiri answer it
        private const string EngineJson = @"[
            {""Id"":""aaa111"",""Names"":[""/shop-web-1""],""Image"":""nginx"",""State"":""running"",""Labels"":{""com.docker.compose.project"":""shop""}},
            {""Id"":""bbb222"",""Names"":[""/shop-db-1""],""Image"":""postgres"",""State"":""exited"",""Labels"":{""com.docker.compose.project"":""shop""}},
            {""Id"":""ccc333"",""Names"":[""/scratch""],""Image"":""alpine"",""State"":""running"",""Labels"":{}}]";

        [Fact]
        public void EngineApiGivesNameStateImageAndComposeProject()
        {
            var list = ContainerParse.FromEngineApi(EngineJson, Kiri);
            Assert.Equal(new[] { "shop-web-1", "shop-db-1", "scratch" }, list.Select(m => m.InternalName));
            Assert.Equal(new[] { MachineState.Running, MachineState.Off, MachineState.Running }, list.Select(m => m.State));
            Assert.Equal(new[] { "shop", "shop", null }, list.Select(m => m.Container.Project));
            Assert.All(list, m => { Assert.Equal(MachineKind.Container, m.Kind); Assert.Equal("Kiri", m.Engine); Assert.Same(Kiri, m.Container.Program); });
            Assert.Equal("container:kiri:shop-web-1", list[0].Id);
        }

        [Fact]
        public void CommandLineJsonAsDockerPsWritesItAndAsAnArray()
        {
            var docker = new ContainerProgram { Name = "Docker (Ubuntu)" };
            var lines = ContainerParse.FromCli(
                "{\"ID\":\"ddd444\",\"Names\":\"api-1\",\"Image\":\"node\",\"State\":\"running\",\"Labels\":\"maintainer=x,com.docker.compose.project=api\"}\n" +
                "WARNING: not json\n" +
                "{\"ID\":\"eee555\",\"Names\":\"old\",\"Image\":\"busybox\",\"State\":\"exited\",\"Labels\":\"\"}\n", docker);
            Assert.Equal(new[] { "api-1", "old" }, lines.Select(m => m.InternalName));
            Assert.Equal(new[] { "api", null }, lines.Select(m => m.Container.Project));
            Assert.Equal("ddd444", lines[0].Container.Id);

            var array = ContainerParse.FromCli("[{\"ID\":\"fff666\",\"Names\":\"box\",\"State\":\"Running\",\"Labels\":{\"com.docker.compose.project\":\"p\"}}]", docker);
            Assert.Equal(MachineState.Running, array.Single().State);
            Assert.Equal("p", array.Single().Container.Project);
        }

        [Fact]
        public void AProgramThatIsMissingIsNotListedAndOneThatIsStoppedCanBeStarted()
        {
            // nothing installed, no pipes: no programs
            Assert.Empty(Containers.Find(new List<string>(), _ => false, false));

            // Kiri and Docker Desktop installed; Kiri's pipe is open, Docker Desktop's is not
            var found = Containers.Find(new List<string> { "kiri", "docker_engine" },
                path => path.EndsWith("kiri-win.exe") || path.EndsWith("Docker Desktop.exe"), false);
            Assert.Equal(new[] { "Docker Desktop", "Kiri" }, found.Select(p => p.Name));
            var desktop = found[0];
            Assert.False(desktop.Running);
            Assert.EndsWith("Docker Desktop.exe", desktop.StartExe);
            var kiri = found[1];
            Assert.True(kiri.Running);
            Assert.Equal("kiri", kiri.Pipe);
            Assert.Equal(new[] { "-H", "npipe:////./pipe/kiri", "start", "x" }, kiri.Args("start", "x"));
        }

        [Fact]
        public void PodmanByItsMachinePipeAndThePlainEngineOnlyWhileDockerdRuns()
        {
            var pipes = new List<string> { "podman-machine-default", "docker_engine" };
            Assert.Equal(new[] { "Podman" }, Containers.Find(pipes, _ => false, false).Select(p => p.Name));
            var both = Containers.Find(pipes, _ => false, true);
            Assert.Equal(new[] { "Podman", "Docker" }, both.Select(p => p.Name));
            Assert.Equal("podman-machine-default", both[0].Pipe);
            Assert.Null(both[0].StartExe);   // a pipe without podman.exe where Roda looks: nothing to start it with
        }

        [Fact]
        public void WslcPutsContainerBeforeItsCommandsButNotBeforeExec()
        {
            var wslc = Containers.Find(new List<string>(), path => path.EndsWith("wslc.exe"), false).Single();
            Assert.Equal("WSL containers", wslc.Name);
            Assert.Equal(new[] { "container", "stop", "x" }, wslc.Args("stop", "x"));
            Assert.Equal(new[] { "exec", "-i", "x" }, wslc.Args("exec", "-i", "x"));
        }

        [Theory]
        [InlineData("", false)]                                              // no docker in the distribution, or its engine is down
        [InlineData("Docker Desktop\n{\"ID\":\"a\",\"Names\":\"x\"}", false)] // Docker Desktop's WSL integration: not an engine of its own
        [InlineData("Ubuntu 24.04 LTS\n{\"ID\":\"a\",\"Names\":\"x\",\"State\":\"running\"}", true)]
        public void AWslDistributionCountsOnlyWithAnEngineOfItsOwn(string output, bool engine)
        {
            var list = Containers.WslEngine(output, new ContainerProgram { Name = "Docker (Ubuntu)" });
            Assert.Equal(engine, list != null);
            if (engine) Assert.Equal("x", list.Single().InternalName);
        }

        private static MachinesSnapshot Snapshot(params ContainerProgram[] programs)
        {
            var snap = new MachinesSnapshot { ContainerPrograms = programs.Prepend(Kiri).ToList() };
            snap.Containers = ContainerParse.FromEngineApi(EngineJson, Kiri);
            return snap;
        }

        private static List<PanelLine> Lines(MachinesSnapshot snap, PanelQuery q = null) =>
            MachinesPanelModel.Build(snap, new MachinesData(), q).Boxes.Single(b => b.Kind == PanelBoxKind.Containers).Lines;

        private static Machine Container(string name, MachineState state, string project = null, string status = null, ContainerProgram program = null, params ContainerPort[] ports) => new Machine
        {
            Id = "container:" + (program ?? Kiri).Name.ToLowerInvariant() + ":" + name, Kind = MachineKind.Container, InternalName = name, State = state, Engine = (program ?? Kiri).Name,
            Container = new ContainerInfo { Id = name, Project = project, Status = status, Program = program ?? Kiri, Ports = ports.ToList() },
        };

        [Fact]
        public void AKiriMachineIsWithTheVirtualMachinesByItsOwnNameAlsoWhenItIsOff()
        {
            const string json = @"[
                {""Id"":""a"",""Names"":[""/machine-dev""],""State"":""running"",""Labels"":{""dev.kiri.machine"":""dev"",""dev.kiri.machine.distro"":""ubuntu""}},
                {""Id"":""b"",""Names"":[""/machine-old""],""State"":""exited"",""Labels"":{""dev.kiri.machine"":""old"",""dev.kiri.machine.distro"":""custom""}},
                {""Id"":""c"",""Names"":[""/from-snapshot""],""State"":""running"",""Labels"":{""dev.kiri.machine"":""dev""}},
                {""Id"":""d"",""Names"":[""/machine-web""],""State"":""running"",""Labels"":{}}]";
            var snap = Of(ContainerParse.FromEngineApi(json, Kiri).ToArray());
            var boxes = MachinesPanelModel.Build(snap, new MachinesData(), null).Boxes;
            var vms = boxes.Single(b => b.Kind == PanelBoxKind.VirtualMachines).Lines;
            Assert.Equal(new[] { "dev", "old" }, vms.Select(l => l.Machine.DisplayName));
            Assert.Equal("Kiri, Ubuntu", vms[0].Live);
            Assert.Equal(new[] { LineButton.Show }, vms[0].Buttons);
            Assert.Equal(new[] { "Kiri" }, vms[1].Marks);
            Assert.Equal("container:kiri:machine-dev", vms[0].Machine.Id);   // as before 4470A: a name or tag set in Roda stays
            Assert.Equal(new[] { "from-snapshot", "machine-web" }, boxes.Single(b => b.Kind == PanelBoxKind.Containers).Lines.Select(l => l.Machine.DisplayName));
            Assert.Equal("Connect to old (Kiri)", MachineSearch.Label(vms[1].Machine));
        }

        private static MachinesSnapshot Of(params Machine[] containers) => new MachinesSnapshot { ContainerPrograms = { Kiri }, Containers = containers.ToList() };

        [Fact]
        public void AProjectIsOneLineThatSaysHowMuchOfItRunsAndOpensItsParts()
        {
            var shut = Lines(Snapshot());
            Assert.Equal(new[] { "scratch", "shop" }, shut.Select(l => l.Text ?? l.Machine.DisplayName));
            Assert.Equal("1 of 2 running", shut[1].Note);
            Assert.Equal(MachineState.Starting, shut[1].Project.Light);   // amber
            Assert.Null(shut[0].Note);

            var open = Lines(Snapshot(), new PanelQuery { OpenProjects = new HashSet<string> { shut[1].Project.Key } });
            Assert.Equal(new[] { "scratch", "shop", "db", "web" }, open.Select(l => l.Text ?? l.Machine.DisplayName));   // the stopped part too: it is what is missing
            Assert.All(open.Skip(2), l => Assert.True(l.IsPart));
            Assert.Equal(2, new PanelBox { Lines = open }.Count);   // the heading counts the lines, not the parts
        }

        [Fact]
        public void AProjectOfOneIsAPlainLineAndAllOfItRunningSaysNothing()
        {
            var lines = Lines(Of(Container("web_server", MachineState.Running, "site"), Container("a-1", MachineState.Running, "a"), Container("a-2", MachineState.Running, "a")));
            Assert.Equal(new[] { "a", "web_server" }, lines.Select(l => l.Text ?? l.Machine.DisplayName));
            Assert.Null(lines[0].Note);
            Assert.Equal(MachineState.Running, lines[0].Project.Light);
            Assert.Null(lines[1].Project);
        }

        [Fact]
        public void WhatIsAllOffIsBehindALineAndSaysForHowLong()
        {
            var snap = Of(Container("on", MachineState.Running), Container("old", MachineState.Off, "x", "Exited (0) 11 days ago"),
                Container("p-db-1", MachineState.Off, "p", "Exited (0) 6 months ago"), Container("p-web-1", MachineState.Off, "p", "Exited (1) 3 hours ago"));
            Assert.Equal(new[] { "on", "Show stopped ones (2)" }, Lines(snap).Select(l => l.Text ?? l.Machine.DisplayName));   // two lines, three containers
            var all = Lines(snap, new PanelQuery { ShowStoppedContainers = true });
            Assert.Equal(new[] { "old", "on", "p", "Hide stopped ones" }, all.Select(l => l.Text ?? l.Machine.DisplayName));
            Assert.Equal("off for 11 days", all[0].Note);
            Assert.Equal("off for 3 hours", all[2].Note);   // since the last of it stopped
            Assert.Equal(MachineState.Off, all[2].Project.Light);
        }

        [Fact]
        public void ASearchOpensTheProjectAndShowsWhatItFound()
        {
            Assert.Equal(new[] { "shop", "web" }, Lines(Snapshot(), new PanelQuery { Search = "web" }).Select(l => l.Text));
            Assert.Equal(new[] { "shop", "db", "web" }, Lines(Snapshot(), new PanelQuery { Search = "shop" }).Select(l => l.Text));
        }

        [Fact]
        public void AToZHasTheSameLinesWithTheOpenPartsUnderTheirProject()
        {
            string key = Lines(Snapshot()).Single(l => l.Project != null).Project.Key;
            var lines = MachinesPanelModel.Build(Snapshot(), new MachinesData(), new PanelQuery { AtoZ = true, OpenProjects = new HashSet<string> { key } }).Boxes.Single(b => b.Kind == PanelBoxKind.All).Lines;
            Assert.Equal(new[] { "scratch", "shop", "db", "web" }, lines.Select(l => l.Text ?? l.Machine.DisplayName));
        }

        [Fact]
        public void TwoProgramsWithTheSameNameSayWhichIsWhichAndOnlyThey()
        {
            var docker = new ContainerProgram { Name = "Docker Desktop", Running = true };
            var lines = Lines(Of(Container("web", MachineState.Running), Container("web", MachineState.Running, program: docker), Container("other", MachineState.Running, program: docker)));
            Assert.Equal(new[] { "other", "web (Docker Desktop)", "web (Kiri)" }, lines.Select(l => l.Text ?? l.Machine.DisplayName).OrderBy(t => t));
            Assert.All(lines, l => Assert.Empty(l.Marks));
        }

        [Fact]
        public void AStoppedProgramOffersStartAndNoContainerIsInTheBandNotEvenAPinnedOne()
        {
            var podman = new ContainerProgram { Name = "Podman", StartExe = "podman.exe" };
            var data = new MachinesData { Pinned = { "container:kiri:scratch" } };
            var view = MachinesPanelModel.Build(Snapshot(podman), data, null);
            var lines = view.Boxes.Single(b => b.Kind == PanelBoxKind.Containers).Lines;
            var start = lines.Single(l => l.Tool == PanelTool.StartContainerProgram);
            Assert.Equal("Start Podman", start.Text);
            Assert.Equal("Podman", start.ProgramId);
            Assert.Contains(lines, l => l.Text == "Podman: stopped");
        }

        [Theory]
        [InlineData("shop", "shop-web-1", "web")]
        [InlineData("shop", "shop-web-2", "web-2")]
        [InlineData("shop", "SHOP_db", "db")]
        [InlineData("shop", "cache", "cache")]
        [InlineData("shop", "shop-1", "1")]
        [InlineData("my.app", "my-app-web-1", "my-app-web-1")]
        public void APartIsNamedWithoutItsProject(string project, string name, string part) =>
            Assert.Equal(part, new ContainerProject { Name = project }.PartName(new Machine { InternalName = name }));

        [Theory]
        [InlineData("Exited (0) Less than a second ago", "off for less than a minute")]
        [InlineData("Exited (0) 45 seconds ago", "off for less than a minute")]
        [InlineData("Exited (137) About a minute ago", "off for 1 minute")]
        [InlineData("Exited (0) About an hour ago", "off for 1 hour")]
        [InlineData("Exited (143) 2 weeks ago", "off for 2 weeks")]
        [InlineData("Exited (143) 2 months ago", "off for 2 months")]
        [InlineData("Created", "never started")]
        [InlineData(null, "off")]
        public void TheProgramsWordsGiveHowLongItHasBeenOff(string status, string text) => Assert.Equal(text, OffTime.Text(status));

        [Fact]
        public void PortsAreReadFromTheApiAndFromTheCommandLine()
        {
            var api = ContainerParse.FromEngineApi(@"[{""Id"":""a"",""Names"":[""/a""],""State"":""running"",""Status"":""Up 3 hours"",""Ports"":[
                {""IP"":""0.0.0.0"",""PrivatePort"":80,""PublicPort"":8080,""Type"":""tcp""},{""PrivatePort"":6379,""Type"":""tcp""},{""IP"":""0.0.0.0"",""PrivatePort"":53,""PublicPort"":53,""Type"":""udp""}]}]", Kiri).Single();
            Assert.Equal(new[] { new ContainerPort("0.0.0.0", 8080, 80) }, api.Container.Ports);
            Assert.Equal("Up 3 hours", api.Container.Status);

            var cli = ContainerParse.FromCli("{\"ID\":\"b\",\"Names\":\"b\",\"State\":\"running\",\"Ports\":\"192.0.2.7:8101->8101/tcp, [::]:8100->8080/tcp, 0.0.0.0:6080-6081->6080-6081/tcp, 5432/tcp, 0.0.0.0:3483->3483/udp\"}", Kiri).Single();
            Assert.Equal(new[] { new ContainerPort("192.0.2.7", 8101, 8101), new ContainerPort("::", 8100, 8080), new ContainerPort("0.0.0.0", 6080, 6080), new ContainerPort("0.0.0.0", 6081, 6081) }, cli.Container.Ports);
        }

        [Fact]
        public void TheWebPageIsTheLikeliestPortThatAnswersOrTheAddressHeSet()
        {
            var m = Container("m", MachineState.Running, ports: new[] { new ContainerPort("0.0.0.0", 3483, 3483), new ContainerPort("192.0.2.7", 9000, 9000), new ContainerPort("::", 80, 80), new ContainerPort("0.0.0.0", 80, 80), new ContainerPort("0.0.0.0", 5432, 5432), new ContainerPort("0.0.0.0", 9443, 443) });
            Assert.Equal(new[] { "http://localhost/", "https://localhost:9443/", "http://192.0.2.7:9000/", "http://localhost:3483/" }, ContainerWeb.Candidates(m));
            Assert.Equal("http://192.0.2.7:9000/", ContainerWeb.Find(m, a => a.Contains("9000") || a.Contains("3483")));
            Assert.Null(ContainerWeb.Find(m, a => false));
            m.WebAddress = "http://media.example/";
            Assert.Equal("http://media.example/", ContainerWeb.Find(m, a => false));
            Assert.Empty(ContainerWeb.Candidates(Container("db", MachineState.Running, ports: new ContainerPort("0.0.0.0", 5432, 5432))));
        }

        [Theory]
        [InlineData("localhost:8080", "http://localhost:8080/")]
        [InlineData(" https://box.example/app ", "https://box.example/app")]
        [InlineData("file:///c:/x.exe", null)]
        [InlineData("", null)]
        public void OnlyAWebAddressIsKept(string typed, string kept) => Assert.Equal(kept, ContainerWeb.Clean(typed));

        [Fact]
        public void AProgramThatGoesAwayGivesOneAlertAfterAMinuteAndItGoesWhenTheProgramIsBack()
        {
            var rule = new ContainerProgramRule();
            var t = new DateTime(2026, 12, 23, 12, 0, 0);
            Assert.Null(rule.Note("Kiri", false, t));   // never seen running: nothing went away
            Assert.Null(rule.Note("Kiri", true, t));
            Assert.Null(rule.Note("Kiri", false, t.AddSeconds(10)));
            Assert.Null(rule.Note("Kiri", true, t.AddSeconds(30)));   // a restart
            Assert.Null(rule.Note("Kiri", false, t.AddSeconds(40)));
            Assert.Null(rule.Note("Kiri", false, t.AddSeconds(90)));
            var alert = rule.Note("Kiri", false, t.AddSeconds(100));
            Assert.Equal("Kiri is not running any more", alert.Title);
            Assert.Null(rule.Note("Kiri", false, t.AddSeconds(200)));   // one alert
            Assert.True(rule.Note("Kiri", true, t.AddSeconds(300)).Dismiss);

            rule.NoteStop("Kiri");   // Roda stops it: no alert this time, but the next time
            Assert.Null(rule.Note("Kiri", true, t.AddSeconds(310)));
            Assert.Null(rule.Note("Kiri", false, t.AddSeconds(320)));
            Assert.Null(rule.Note("Kiri", false, t.AddSeconds(500)));
            Assert.Null(rule.Note("Kiri", true, t.AddSeconds(600)));
            Assert.Null(rule.Note("Kiri", false, t.AddSeconds(610)));
            Assert.NotNull(rule.Note("Kiri", false, t.AddSeconds(700)));
        }

        [Fact]
        public void WhetherAProgramStillRunsIsUnknownRatherThanNoWhenItCannotBeSeen()
        {
            var engine = new ContainerProgram { Name = "Docker (Ubuntu)", Distribution = "Ubuntu" };
            Assert.True(Containers.StillRuns(Kiri, new[] { "kiri" }, null));
            Assert.False(Containers.StillRuns(Kiri, new[] { "other" }, null));
            Assert.Null(Containers.StillRuns(Kiri, new string[0], null));   // the pipes could not be listed
            Assert.Null(Containers.StillRuns(engine, new[] { "kiri" }, null));
            Assert.False(Containers.StillRuns(engine, new[] { "kiri" }, new string[0]));
            Assert.True(Containers.StillRuns(engine, new[] { "kiri" }, new[] { "Ubuntu" }));
        }

        [Fact]
        public void TheLauncherSaysStartForAStoppedContainer()
        {
            Assert.Equal("Open web (Kiri)", MachineSearch.Label(Container("web", MachineState.Running)));
            Assert.Equal("Start web (Kiri)", MachineSearch.Label(Container("web", MachineState.Off)));
        }
    }
}
