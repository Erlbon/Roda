// Roda addition (25 Dec 2026, card 4275B): what the Firewall window's switches show and which rule of Roda's own they make, on
// made-up rules. Nothing here changes a firewall: the script that runs with administrator rights is run as an ordinary user,
// with the firewall commands swapped for ones that only write down what they were given, or that change made-up rules in a key
// of the test's own (card 4312A).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Text;
using Microsoft.Win32;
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
            Assert.Equal((FirewallAction.Block, NetworkKinds.All), (off.Action, off.Kinds));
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
            Assert.Equal((FirewallAction.Allow, Home), (letIn.Action, letIn.Kinds));

            var cafe = After(home, letIn) with { Now = NetworkKinds.Public };
            Assert.Equal(FirewallAnswer.No, cafe.Answer(Game, true));
            var there = cafe.Plan(Game, true, on: true);
            Assert.Equal(NetworkKinds.Private | NetworkKinds.Public, there.Kinds);             // home keeps what it had
            Assert.Equal(FirewallAction.Clear, After(cafe, there).Plan(Game, true, on: false).Action);
        }

        [Theory]
        [InlineData(1, "App=" + Game)]
        [InlineData(2, "Protocol=6|App=" + Game, "Protocol=17|App=" + Game)]                    // the pair Windows' own box makes: one name, two rules
        [InlineData(1, "App=" + Game, "Protocol=6|LPort=80|App=" + Game)]                       // a rule for one port does not keep it shut
        [InlineData(null, "Profile=Private")]                                                   // for every program
        [InlineData(null, "App=" + Game, "Profile=Private")]
        public void Someone_elses_block_goes_off_only_when_it_is_for_this_program_alone(int? turnedOff, params string[] blocks)
        {
            var firewall = Firewall(Home, blocks.Select(b => Rule("Block", "In", b)).ToArray());
            var change = firewall.Plan(Game, true, on: true);
            Assert.Equal(turnedOff, change?.TurnsOff.Count);
            if (change != null) Assert.Equal((FirewallAction.Allow, Home), (change.Action, change.Kinds));
        }

        [Fact]
        public void The_persons_own_environment_does_not_say_which_program_a_rule_is_for()
        {
            const string own = "RodaTestFolder", windows = "ProgramFiles(x86)";
            string before = Environment.GetEnvironmentVariable(windows), folder = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            try
            {
                Environment.SetEnvironmentVariable(own, @"D:\Games\Old game");
                Environment.SetEnvironmentVariable(windows, @"D:\Games\Old game");
                var firewall = Firewall(Home, Rule("Block", "In", $@"App=%{own}%\game.exe"), Rule("Block", "In", $@"App=%{windows}%\game.exe"));

                Assert.Empty(firewall.BlockedBy(Game, true));
                Assert.Single(firewall.BlockedBy(folder + @"\game.exe", true));
                Assert.False(Assert.Single(firewall.ForUnknownPrograms).CanBeTurnedOff);
            }
            finally
            {
                Environment.SetEnvironmentVariable(own, null);
                Environment.SetEnvironmentVariable(windows, before);
            }
        }

        [Fact]
        public void A_company_policys_block_stays()
        {
            string block = Rule("Block", "In", "App=" + Game);
            var firewall = Firewall(Home, block);
            firewall = firewall with { Rules = firewall.Rules.Append(FirewallRule.Parse(block, fromPolicy: true)).ToList() };
            Assert.Null(firewall.Plan(Game, true, on: true));
        }

        [Fact]
        public void A_rule_that_goes_off_can_open_other_kinds_of_network_too()
        {
            var firewall = Firewall(Home, Rule("Block", "In", "App=" + Game), Rule("Allow", "In", "Profile=Public|App=" + Game));
            Assert.Equal(NetworkKinds.Public, firewall.OpensElsewhere(firewall.Plan(Game, true, on: true)));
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

        private static string[] Run(FirewallChange change) => RunScript(Pretend + ProgramFirewall.Script(change));

        private static string[] RunScript(string script)
        {
            script = "[Console]::OutputEncoding = [Text.Encoding]::UTF8\n" + script;
            using var p = Process.Start(new ProcessStartInfo(Remote.PowerShellPath, "-NoProfile -NonInteractive -EncodedCommand " + Convert.ToBase64String(Encoding.Unicode.GetBytes(script)))
            { UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, StandardOutputEncoding = Encoding.UTF8 });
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

        // ---- rules of others, off and on again: the script against made-up rules in a key of the test's own ----

        private sealed class MadeUpWindows : IDisposable
        {
            private const string Rules = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\FirewallRules";

            // the firewall commands on those rules; what they do to a rule is written as Windows would, version number and all
            private const string Commands = """
                $made = $machine.OpenSubKey('RULES', $true)
                function Get-NetFirewallRule($Group) {
                    foreach ($id in $made.GetValueNames()) {
                        $text = $made.GetValue($id)
                        if ($Group -and -not $text.Contains("|EmbedCtxt=$Group|")) { continue }
                        [pscustomobject]@{ InstanceID = $id; Direction = $(if ($text.Contains('|Dir=In|')) { 'Inbound' } else { 'Outbound' }) }
                    }
                }
                function Get-NetFirewallApplicationFilter {
                    foreach ($id in $made.GetValueNames()) { [pscustomobject]@{ InstanceID = $id; Program = $(if ($made.GetValue($id) -match '\|App=([^|]*)') { $Matches[1] }) } }
                }
                function New-NetFirewallRule($DisplayName, $Group, $Direction, $Action, $Program, $Profile) {
                    $made.SetValue('{ours}', "v2.33|Action=$Action|Active=TRUE|Dir=$($Direction -replace 'bound')|App=$Program|Name=$DisplayName|EmbedCtxt=$Group|")
                }
                function Remove-NetFirewallRule { process { $made.DeleteValue($_.InstanceID) } }
                function Set-Active($id, $from, $to) { $made.SetValue($id, $made.GetValue($id).Replace("|Active=$from|", "|Active=$to|").Replace('v2.10|', 'v2.33|')) }
                function Disable-NetFirewallRule { process { Set-Active $_.InstanceID 'TRUE' 'FALSE' } }
                function Enable-NetFirewallRule { process { Set-Active $_.InstanceID 'FALSE' 'TRUE' } }

                """;

            private readonly string _path = @"Software\RodaTests-" + Guid.NewGuid().ToString("N");
            private readonly RegistryKey _machine, _rules;

            public MadeUpWindows(params (string Id, string Text)[] rules)
            {
                _machine = Registry.CurrentUser.CreateSubKey(_path);
                _rules = _machine.CreateSubKey(Rules);
                foreach ((string id, string text) in rules) this[id] = text;
            }

            public string this[string id]
            {
                get => (string)_rules.GetValue(id);
                set { if (value == null) _rules.DeleteValue(id); else _rules.SetValue(id, value); }
            }

            public string[] Ids => _rules.GetValueNames();

            public ProgramFirewall Read() => Firewall(Home).WithRulesOf(_machine);

            /// <summary>fails: a command that goes wrong here, in the way the text says.</summary>
            public string Apply(FirewallChange change, string fails = "")
            {
                const string machine = "[Microsoft.Win32.Registry]::LocalMachine";
                string own = $"[Microsoft.Win32.Registry]::CurrentUser.OpenSubKey('{_path}', $true)", script = ProgramFirewall.Script(change);
                return RunScript($"$machine = {own}\n" + Commands.Replace("RULES", Rules) + fails + "\n" + script.Replace(machine, own)).Last();
            }

            public void Dispose()
            {
                _rules.Dispose();
                _machine.Dispose();
                Registry.CurrentUser.DeleteSubKeyTree(_path);
            }
        }

        [Fact]
        public void Rules_of_others_go_off_by_their_id_and_come_back_as_they_were()
        {
            // the ids Windows' own box makes hold the program's path, so they can look like a pattern
            const string tcp = @"TCP Query User{1}D:\[a]*\game.exe", udp = @"UDP Query User{1}D:\[a]*\game.exe", other = "{other}", way = "{out}", port = "{port}";
            string old = Rule("Block", "In", "Protocol=6|App=" + Game).Replace("v2.33|", "v2.10|");
            using var windows = new MadeUpWindows((tcp, old), (udp, Rule("Block", "In", "Protocol=17|App=" + Game)), (other, Rule("Block", "In", @"App=D:\other.exe")),
                (way, Rule("Block", "Out", "App=" + Game)), (port, Rule("Block", "In", "Protocol=6|LPort=80|App=" + Game)));
            string[] untouched = { windows[other], windows[way], windows[port] };

            var on = windows.Read().Plan(Game, true, on: true);
            Assert.Equal("exit: 0", windows.Apply(on));
            Assert.All(new[] { tcp, udp }, id => Assert.Contains("|Active=FALSE|", windows[id]));
            Assert.Equal(untouched, new[] { windows[other], windows[way], windows[port] });
            Assert.NotEqual(FirewallAnswer.No, windows.Read().Answer(Game, true));

            var off = windows.Read().Plan(Game, true, on: false);
            Assert.Equal((FirewallAction.Clear, 2), (off.Action, off.TurnsBackOn.Count));
            Assert.Equal("exit: 0", windows.Apply(off));
            Assert.Equal(new[] { old.Replace("v2.10|", "v2.33|"), Rule("Block", "In", "Protocol=17|App=" + Game) }, new[] { windows[tcp], windows[udp] });
            Assert.Equal(5, windows.Ids.Length);
            Assert.Empty(windows.Read().TurnedOff);
        }

        [Theory]
        [InlineData(null)]                                                                      // gone
        [InlineData("Allow|Active=FALSE|Dir=In|App=" + Game)]                                   // turned round
        [InlineData("Block|Active=FALSE|Dir=In")]                                               // for every program now
        [InlineData("Block|Active=TRUE|Dir=In|Profile=Public|App=" + Game)]                     // on again, for something else
        public void A_rule_that_is_gone_or_changed_since_is_left_alone_and_the_switch_still_shuts(string now)
        {
            using var windows = new MadeUpWindows(("{a}", Rule("Block", "In", "App=" + Game)));
            Assert.Equal("exit: 0", windows.Apply(windows.Read().Plan(Game, true, on: true)));
            windows["{a}"] = now = now == null ? null : $"v2.33|Action={now}|Name=a rule|";

            var off = windows.Read().Plan(Game, true, on: false);
            Assert.Empty(off.TurnsBackOn);
            Assert.Equal("exit: 0", windows.Apply(off));
            Assert.Equal(now, windows["{a}"]);
            Assert.Equal(FirewallAnswer.No, windows.Read().Answer(Game, true));
        }

        [Theory]
        [InlineData("function Disable-NetFirewallRule { process { throw 'no' } }", 0)]
        [InlineData("function Disable-NetFirewallRule { process { if ($_.InstanceID -eq '{b}') { throw 'no' }; Set-Active $_.InstanceID 'TRUE' 'FALSE' } }", 1)]
        [InlineData("function New-NetFirewallRule { throw 'no' }", 2)]
        public void A_change_that_fails_leaves_no_Allow_behind_and_what_went_off_is_known(string fails, int wentOff)
        {
            using var windows = new MadeUpWindows(("{a}", Rule("Block", "In", "Protocol=6|App=" + Game)), ("{b}", Rule("Block", "In", "Protocol=17|App=" + Game)));
            var change = windows.Read().Plan(Game, true, on: true);

            Assert.Equal("exit: 1", windows.Apply(change, fails));
            Assert.Equal(new[] { "{a}", "{b}" }, windows.Ids.OrderBy(id => id));
            Assert.Equal(wentOff, windows.Read().TurnedOff.Count);
            Assert.Equal(wentOff > 0, windows.Read().HasPartOf(change));
        }

        [Fact]
        public void A_rule_Roda_did_not_turn_off_stays_off()
        {
            using var windows = new MadeUpWindows(("{a}", Rule("Block", "Out", "App=" + Game).Replace("=TRUE", "=FALSE")));
            Assert.Empty(windows.Read().Plan(Game, false, on: false).TurnsBackOn);
        }

        [Fact]
        public void Nothing_is_changed_when_a_rule_is_not_what_the_question_named()
        {
            using var windows = new MadeUpWindows(("{a}", Rule("Block", "In", "Protocol=6|App=" + Game)), ("{b}", Rule("Block", "In", "Protocol=17|App=" + Game)));
            var asked = windows.Read().Plan(Game, true, on: true);
            windows["{b}"] = Rule("Block", "In", "Protocol=17|App=" + Game).Replace("a rule", "another");
            string[] before = { windows["{a}"], windows["{b}"] };

            Assert.Equal("exit: 3", windows.Apply(asked));
            Assert.Equal(before, new[] { windows["{a}"], windows["{b}"] });
            Assert.Equal(2, windows.Ids.Length);
            Assert.Empty(windows.Read().TurnedOff);
        }
    }
}
