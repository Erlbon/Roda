using System;
using System.IO;
using System.Linq;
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

        [Theory]
        [InlineData("docker-desktop", true)]
        [InlineData("Docker-Desktop-Data", true)]
        [InlineData("podman-machine-default", true)]
        [InlineData("rancher-desktop", true)]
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
            const string text = "Host *\n  ForwardAgent no\n\nHost homelab nas\n  HostName 192.168.1.20\n  User erl\n  Port 2222\n\nHost gh-*\n  User git\n\nHost=work\n    HostName = work.example.org\n";
            var hosts = RemoteParse.SshConfig(text);
            Assert.Equal(new[] { "homelab", "nas", "work" }, hosts.Select(h => h.Name));
            Assert.All(hosts.Take(2), h => { Assert.Equal("192.168.1.20", h.Address); Assert.Equal("erl", h.User); Assert.Equal(2222, h.Port); });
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
            Assert.Equal("Homeserver3 (Tailscale).rdp", RemoteParse.RdpFileName(new RemoteComputer { Name = "Homeserver3 (Tailscale)", Address = "100.64.0.1" }));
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

        [Fact]
        public void EngineTagsOnlyWithTwoEngines()
        {
            var hv = new Machine { Kind = MachineKind.HyperV, Engine = "Hyper-V" };
            var sb = new Machine { Kind = MachineKind.Sandbox, Engine = "Windows Sandbox" };
            var wsl = new Machine { Kind = MachineKind.Wsl };
            Assert.False(EngineTags.ShowTags(new[] { hv, wsl }));
            Assert.True(EngineTags.ShowTags(new[] { hv, sb }));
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
        [Fact]
        public void SavesAndLoadsWithoutPasswordsAndDropsEmptyFolders()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-machines-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                string file = Path.Combine(dir, "machines.json");
                var store = new MachinesStore(file);
                store.Update(d =>
                {
                    d.Computers.Add(new RemoteComputer { Name = "Work PC", Address = "work.example", User = "me" });
                    d.Folders.Add("Work");
                    d.Folders.Add("work");
                    d.FolderOf["remote:" + d.Computers[0].Id] = "Work";
                    d.FolderOf["wsl:ubuntu"] = "Gone";
                    d.RodaNames["wsl:ubuntu"] = "Linux";
                });
                var again = MachinesStore.Load(file);
                Assert.Single(again.Computers);
                Assert.Single(again.Folders);
                Assert.False(again.FolderOf.ContainsKey("wsl:ubuntu"));
                Assert.DoesNotContain("password", File.ReadAllText(file), StringComparison.OrdinalIgnoreCase);

                var store2 = new MachinesStore(file);
                var remote = store2.RemoteMachines();
                var wsl = new Machine { Id = "wsl:ubuntu", Kind = MachineKind.Wsl, InternalName = "Ubuntu" };
                store2.Apply(remote.Append(wsl));
                Assert.Equal("Work PC", remote[0].DisplayName);
                Assert.Equal("me@work.example", remote[0].InternalName);
                Assert.Equal("Work", remote[0].Folder);
                Assert.Equal("Linux", wsl.DisplayName);
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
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
            }
            finally
            {
                Directory.Delete(dir, true);
            }
        }
    }
}
