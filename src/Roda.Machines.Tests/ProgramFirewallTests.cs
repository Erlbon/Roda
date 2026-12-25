// Roda addition (25 Dec 2026, card 4275B): what the Firewall window's switches show and which rule of Roda's own they make, on
// made-up rules. Nothing here changes a firewall: the script that runs with administrator rights is run as an ordinary user,
// with the four firewall commands swapped for ones that only write down what they were given.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using Roda.Machines;
using Xunit;

namespace Roda.Machines.Tests
{
    public class ProgramFirewallTests
    {
        private const string Game = @"D:\Games\Old game\game.exe";
        private const NetworkKinds Home = NetworkKinds.Private;

        private static string Rule(string action, string direction, string more) => $"v2.33|Action={action}|Active=TRUE|Dir={direction}|{more}|Name=a rule|";

        private static ProgramFirewall Firewall(NetworkKinds now, params string[] rules) => Firewall(now, new FirewallProfile(NetworkKinds.All), rules);

        private static ProgramFirewall Firewall(NetworkKinds now, FirewallProfile set, params string[] rules) =>
            new ProgramFirewall(rules.Select(r => FirewallRule.Parse(r, fromPolicy: false)).Where(r => r != null).ToList(),
                new[] { NetworkKinds.Domain, NetworkKinds.Private, NetworkKinds.Public }.Select(k => set with { Kind = k }).ToList(), now, null);

        /// <summary>The firewall after a change, as Windows would have it.</summary>
        private static ProgramFirewall After(ProgramFirewall before, FirewallChange change)
        {
            var rules = before.Rules.Where(r => !(r.Ours && r.Incoming == change.Incoming && r.IsFor(change.Program))).ToList();
            if (change.Action != FirewallAction.Clear)
                rules.Add(new FirewallRule("ours", change.Incoming, change.Action == FirewallAction.Allow, change.Kinds, true, true, change.Program, false, false, true, false));
            return before with { Rules = rules };
        }

        [Theory]
        [InlineData(FirewallAnswer.Yes, "Out")]                                                                                       // no rule: out is open
        [InlineData(FirewallAnswer.No, "In")]                                                                                         // no rule: in is shut
        [InlineData(FirewallAnswer.No, "Out", "Block|App=" + Game)]
        [InlineData(FirewallAnswer.No, "Out", "Block|App=" + Game, "Allow|App=" + Game)]                                              // a block wins
        [InlineData(FirewallAnswer.No, "Out", "Block|Protocol=6|App=" + Game, "Block|Protocol=17|App=" + Game)]                       // the pair Windows' own box makes
        [InlineData(FirewallAnswer.Part, "Out", "Block|Protocol=6|App=" + Game)]
        [InlineData(FirewallAnswer.Part, "Out", "Block|Protocol=6|RPort=80|App=" + Game)]
        [InlineData(FirewallAnswer.No, "Out", "Block|Profile=Private")]                                                               // for every program
        [InlineData(FirewallAnswer.Yes, "Out", "Block|Profile=Public|App=" + Game)]                                                   // another kind of network
        [InlineData(FirewallAnswer.Yes, "Out", "Block|App=" + Game + "|Svc=Spooler", "Block|AppPkgId=S-1-15-2", "Block|App=D:\\b.exe")]  // not this program's
        [InlineData(FirewallAnswer.Yes, "In", "Allow|Protocol=6|Edge=TRUE|App=" + Game)]
        [InlineData(FirewallAnswer.Part, "In", "Allow|Protocol=6|LPort=8080|App=" + Game)]
        [InlineData(FirewallAnswer.Part, "In", "Allow|SomethingNew=1|App=" + Game)]                                                   // a condition Roda does not know
        [InlineData(FirewallAnswer.Part, "In", "Block|App=" + Game, "ByPass|RMauth=O:LSD:|App=" + Game)]                              // gets past a block
        [InlineData(FirewallAnswer.No, "In", "Allow|Protocol=6|LPort=8080")]                                                          // said above the list instead
        public void A_switch_shows_what_the_rules_come_to(FirewallAnswer expected, string direction, params string[] rules)
        {
            var firewall = Firewall(Home, rules.Select(r => Rule(r.Split('|')[0], direction, string.Join("|", r.Split('|').Skip(1)))).ToArray());
            Assert.Equal(expected, firewall.Answer(Game.ToUpperInvariant(), direction == "In"));
        }

        [Fact]
        public void How_the_firewall_itself_is_set_counts_before_the_rules()
        {
            string letsIn = Rule("Allow", "In", "App=" + Game);
            var all = new FirewallProfile(NetworkKinds.All);

            var off = Firewall(Home, all with { On = false }, Rule("Block", "Out", "App=" + Game));
            Assert.Equal(FirewallAnswer.Yes, off.Answer(Game, false));
            Assert.Null(off.Plan(Game, false, on: false));                                    // a rule stops nothing while it is off

            var shut = Firewall(Home, all with { NothingIn = true }, letsIn);
            Assert.Equal(FirewallAnswer.No, shut.Answer(Game, true));
            Assert.Null(shut.Plan(Game, true, on: true));

            var company = Firewall(Home, all with { LocalRules = false }, letsIn);
            Assert.Equal(FirewallAnswer.No, company.Answer(Game, true));
            Assert.Null(company.Plan(Game, true, on: true));
            var theirs = company with { Rules = new[] { FirewallRule.Parse(letsIn, fromPolicy: true) } };
            Assert.Equal(FirewallAnswer.Yes, theirs.Answer(Game, true));
        }

        [Theory]
        [InlineData("Out")]
        [InlineData("In", "Allow|Profile=Private|App=" + Game)]
        [InlineData("In", "Allow|Protocol=6|LPort=8080|App=" + Game, "Block|Protocol=17|App=" + Game)]
        public void Off_and_on_again_leaves_the_programs_own_rules_as_they_were(string direction, params string[] rules)
        {
            bool incoming = direction == "In";
            var before = Firewall(Home, rules.Select(r => Rule(r.Split('|')[0], direction, string.Join("|", r.Split('|').Skip(1)))).ToArray());

            var off = before.Plan(Game, incoming, on: false);
            Assert.Equal(new FirewallChange(Game, incoming, FirewallAction.Block, NetworkKinds.All), off);
            var shut = After(before, off);
            Assert.Equal(NetworkKinds.None, shut.OpenOn(Game, incoming));

            var on = shut.Plan(Game, incoming, on: true);
            Assert.Equal(FirewallAction.Clear, on.Action);
            Assert.Equal(before.Rules, After(shut, on).Rules);
        }

        [Fact]
        public void Let_in_is_only_for_the_kinds_of_network_it_was_switched_on_at()
        {
            var home = Firewall(Home);
            var letIn = home.Plan(Game, true, on: true);
            Assert.Equal(new FirewallChange(Game, true, FirewallAction.Allow, Home), letIn);

            var cafe = After(home, letIn) with { Now = NetworkKinds.Public };
            Assert.Equal(FirewallAnswer.No, cafe.Answer(Game, true));
            var there = cafe.Plan(Game, true, on: true);
            Assert.Equal(NetworkKinds.Private | NetworkKinds.Public, there.Kinds);             // home keeps what it had
            Assert.Equal(FirewallAction.Clear, After(cafe, there).Plan(Game, true, on: false).Action);
        }

        [Fact]
        public void Someone_elses_block_cannot_be_switched_on_and_is_named()
        {
            var firewall = Firewall(Home, Rule("Block", "In", "App=" + Game));
            Assert.Null(firewall.Plan(Game, true, on: true));
            Assert.Equal("a rule", firewall.BlockedBy(Game, true));
            Assert.Null(firewall.BlockedBy(Game, false));
        }

        [Fact]
        public void There_is_one_line_per_program_file()
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            var firewall = Firewall(Home,
                Rule("Allow", "In", @"App=d:\firefox\FIREFOX.exe"), Rule("Allow", "In", "Protocol=6|App=" + Game), Rule("Allow", "In", "Protocol=17|App=" + Game),
                Rule("Allow", "In", @"App=%SystemRoot%\system32\msra.exe"), Rule("Allow", "In", @"App=C:\Program Files\WindowsApps\Teams_1.0\ms-teams.exe"),
                Rule("Allow", "In", @"App=D:\gone.exe"), Rule("Block", "Out", @"App=D:\gone too.exe|EmbedCtxt=" + ProgramFirewall.Group),
                Rule("Allow", "In", "App=System"), Rule("Allow", "In", @"App=\\server\share\a.exe"));

            var lines = firewall.Programs(new[] { ("Firefox", @"D:\Firefox\firefox.exe"), ("Firefox, private", @"D:\Firefox\firefox.exe"), ("Steam", @"D:\Steam\steam.exe") },
                path => !path.Contains("gone"), path => "file: " + path.Split('\\').Last());

            Assert.Equal(new[] { ("file: game.exe", false), ("Firefox", false), ("gone too.exe", false), ("Steam", false), ("file: msra.exe", true) }, lines.Select(l => (l.Name, l.OfWindows)));
            Assert.Equal(windows + @"\system32\msra.exe", lines[^1].Path, ignoreCase: true);
        }

        // ---- the script that runs with administrator rights ----

        // the real commands need administrator rights; a function is found before a command of the same name
        private const string Pretend = """
            function Get-NetFirewallRule($Group) {
                [pscustomobject]@{ InstanceID = 'out'; Direction = 'Outbound' }
                [pscustomobject]@{ InstanceID = 'in'; Direction = 'Inbound' }
                [pscustomobject]@{ InstanceID = 'other program'; Direction = 'Outbound' }
                [Console]::WriteLine("looked in: $Group")
            }
            function Get-NetFirewallApplicationFilter {
                foreach ($id in 'out', 'in', 'not in our group') { [pscustomobject]@{ InstanceID = $id; Program = $PATH.ToUpperInvariant() } }
                [pscustomobject]@{ InstanceID = 'other program'; Program = 'D:\other.exe' }
            }
            function New-NetFirewallRule($DisplayName, $Group, $Direction, $Action, $Program, $Profile) { [Console]::WriteLine("made: $DisplayName; $Group; $Direction; $Action; $Program; $($Profile -join '+')") }
            function Remove-NetFirewallRule { process { [Console]::WriteLine("removed: $($_.InstanceID)") } }

            """;

        private static string[] Run(FirewallChange change) => Run(Pretend + ProgramFirewall.Script(change));

        private static string[] Run(string script, string folderInPath = null)
        {
            script = "[Console]::OutputEncoding = [Text.Encoding]::UTF8\n" + script;
            var start = new ProcessStartInfo(Remote.PowerShellPath, "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 };
            if (folderInPath != null) start.Environment["PATH"] += ";" + folderInPath;
            using var p = Process.Start(start);
            string said = p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            return said.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries).Append("exit: " + p.ExitCode).ToArray();
        }

        [Fact]
        public void The_script_makes_our_rule_and_takes_away_only_our_old_one_for_that_program_and_direction()
        {
            const string odd = @"D:\Baldur's Gate; $(exit 7) `n 'é\spill.exe";
            Assert.Equal(new[] { "looked in: Roda programs", $"made: Roda: spill.exe; Roda programs; Outbound; Block; {odd}; Any", "removed: out", "exit: 0" },
                Run(new FirewallChange(odd, false, FirewallAction.Block, NetworkKinds.All)));
            Assert.Equal(new[] { "looked in: Roda programs", $"made: Roda: game.exe; Roda programs; Inbound; Allow; {Game}; Private+Public", "removed: in", "exit: 0" },
                Run(new FirewallChange(Game, true, FirewallAction.Allow, NetworkKinds.Private | NetworkKinds.Public)));
            Assert.Equal(new[] { "looked in: Roda programs", "removed: out", "exit: 0" }, Run(new FirewallChange(Game, false, FirewallAction.Clear, NetworkKinds.All)));
        }

        [Fact]
        public void A_program_named_as_a_firewall_command_in_the_users_PATH_is_not_run()
        {
            string folder = Directory.CreateTempSubdirectory("roda-path-").FullName;
            try
            {
                File.WriteAllText(Path.Combine(folder, "Get-NetFirewallApplicationFilter.cmd"), "@echo off");
                const string which = "[Console]::WriteLine((Get-Command Get-NetFirewallApplicationFilter).CommandType)";
                Assert.Equal("Application", Run(which, folder)[0]);
                Assert.Equal("Function", Run(RemoteDesktopSetup.OnlyWindowsCommands + which, folder)[0]);
            }
            finally { Directory.Delete(folder, true); }
        }

        [Theory]
        [InlineData("Any")]
        [InlineData("System")]
        [InlineData(@"game.exe")]
        [InlineData(@"D:\*")]
        [InlineData(@"%TEMP%\a.exe")]
        [InlineData(@"\\server\share\a.exe")]
        [InlineData("D:\\a.exe\n")]
        [InlineData(@"D:\a.exe|Action=Allow")]
        public void The_script_refuses_what_is_not_one_program_on_a_drive(string path) =>
            Assert.Equal(new[] { "exit: 2" }, Run(new FirewallChange(path, true, FirewallAction.Allow, NetworkKinds.All)));
    }
}
