// Roda addition (new file, 25 Dec 2026, card 4275B). Licensed under the Apache License 2.0, like the rest of this tree.
// What Windows' own firewall lets each program do, and the one rule of Roda's own that a switch in the Firewall window makes
// or takes away. Everything is read as an ordinary user. A switch works by a rule in the group "Roda programs", so taking that
// away leaves the program as it was. Of anyone else's rules only one kind is touched, after a question (card 4312A): one that
// blocks this program and nothing else is turned off, never deleted, and turned on again when the switch goes off. Which rules
// those are stands in the registry where only administrators can write. Script() is all that runs with administrator rights.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Roda.Machines
{
    /// <summary>The kinds of network a rule can be for, with the numbers Windows' firewall uses.</summary>
    [Flags]
    public enum NetworkKinds { None = 0, Domain = 1, Private = 2, Public = 4, All = 7 }

    /// <summary>Part: some of it gets through, because a rule names ports, addresses, users or something else of the kind.</summary>
    public enum FirewallAnswer { No, Part, Yes }

    public enum FirewallAction { Clear, Block, Allow }

    /// <summary>What a switch does: puts Roda's own rule for this program and direction there, or (Clear) takes it away.</summary>
    public sealed record FirewallChange(string Program, bool Incoming, FirewallAction Action, NetworkKinds Kinds)
    {
        /// <summary>The rules of others that have to go off first. The person is asked about these before the change is made.</summary>
        public IReadOnlyList<FirewallRule> TurnsOff { get; init; } = Array.Empty<FirewallRule>();

        /// <summary>The rules of others that Roda turned off and now turns on again.</summary>
        public IReadOnlyList<FirewallRule> TurnsBackOn { get; init; } = Array.Empty<FirewallRule>();
    }

    /// <summary>A program's line. OfWindows: it lies in the Windows folder.</summary>
    public sealed record FirewallProgram(string Name, string Path, bool OfWindows);

    /// <summary>How the firewall is set for one kind of network. LocalRules: false when a company policy lets only its own rules count.</summary>
    public sealed record FirewallProfile(NetworkKinds Kind, bool On = true, bool OutgoingOpen = true, bool IncomingOpen = false, bool NothingIn = false, bool LocalRules = true);

    /// <summary>A rule that is in force and can touch a program's own traffic. Program is null in a rule for every program.
    /// Limited: it names more than the program, the kind of network and TCP or UDP. Overrides: it lets computers that prove who
    /// they are past the rules that block.</summary>
    public sealed record FirewallRule(string Name, bool Incoming, bool Allow, NetworkKinds Kinds, bool Tcp, bool Udp, string Program, bool Limited, bool Overrides, bool Ours, bool FromPolicy)
    {
        /// <summary>What Windows tells rules apart by. Several rules can have the same <see cref="Name"/>.</summary>
        public string Id { get; init; }

        /// <summary>The whole rule in the form Windows keeps it in.</summary>
        public string Text { get; init; }

        /// <summary>The path holds a name that only Windows' firewall can fill in, so it matches no program here.</summary>
        public bool ProgramUnknown => Program?.Contains('%') == true;

        /// <summary>It blocks one program and nothing else, and no company policy made it.</summary>
        public bool CanBeTurnedOff => !Allow && !Limited && !Ours && !FromPolicy && Program != null && !ProgramUnknown;

        /// <summary>From the form Windows keeps rules in, also in a company policy ([MS-GPFAS] 2.2.2): "v2.33|Action=Block|Active=TRUE|Dir=Out|App=...|".
        /// Null for one that is switched off, is a service's or a Store app's, or is about neither TCP nor UDP.</summary>
        public static FirewallRule Parse(string text, bool fromPolicy, string id = null)
        {
            string action = null, direction = null, protocol = null, program = null, name = "", group = null;
            bool active = false, limited = false;
            NetworkKinds kinds = NetworkKinds.None;
            foreach (string part in text.Split('|', StringSplitOptions.RemoveEmptyEntries).Skip(1))
            {
                int at = part.IndexOf('=');
                string value = part.Substring(at + 1);
                switch (part.Substring(0, Math.Max(at, 0)))
                {
                    case "Action": action = value; break;
                    case "Active": active = value == "TRUE"; break;
                    case "Dir": direction = value; break;
                    case "Protocol": protocol = value; break;
                    case "Profile": kinds |= Enum.Parse<NetworkKinds>(value); break;
                    case "App": program = FullPath(value); break;
                    case "Name": name = value; break;
                    case "EmbedCtxt": group = value; break;
                    case "Svc" or "AppPkgId" or "PFN": return null;
                    case "Desc" or "Edge" or "Defer": break;
                    default: limited = true; break;
                }
            }
            if (!active || direction is not ("In" or "Out") || protocol is not (null or "6" or "17") || program == "System") return null;
            bool overrides = action == "ByPass";
            return new FirewallRule(name, direction == "In", action != "Block", kinds == NetworkKinds.None ? NetworkKinds.All : kinds, protocol != "17", protocol != "6",
                program, limited || overrides, overrides, !fromPolicy && group == ProgramFirewall.Group, fromPolicy) { Id = id, Text = text };
        }

        // The folders come from Windows itself: the environment is the person's own, and the firewall does not go by it.
        private static readonly (string Name, string Folder)[] Folders =
        {
            ("%SystemRoot%", Environment.GetFolderPath(Environment.SpecialFolder.Windows)),
            ("%windir%", Environment.GetFolderPath(Environment.SpecialFolder.Windows)),
            ("%SystemDrive%", Path.GetPathRoot(Environment.SystemDirectory).TrimEnd('\\')),
            ("%ProgramFiles%", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles)),
            ("%ProgramFiles(x86)%", Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)),
        };

        private static string FullPath(string path)
        {
            foreach ((string name, string folder) in Folders)
                if (path.StartsWith(name + "\\", StringComparison.OrdinalIgnoreCase)) return folder + path.Substring(name.Length);
            return path;
        }

        public bool IsFor(string program) => string.Equals(Program, program, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The firewall as it was when it was read. Now: the kinds of network the PC is on. OtherFirewall: the name of
    /// another maker's firewall that is on, or null.</summary>
    public sealed record ProgramFirewall(IReadOnlyList<FirewallRule> Rules, IReadOnlyList<FirewallProfile> Profiles, NetworkKinds Now, string OtherFirewall)
    {
        public const string Group = "Roda programs";

        /// <summary>The rules of others that Roda turned off and that are still off.</summary>
        public IReadOnlyList<FirewallRule> TurnedOff { get; init; } = Array.Empty<FirewallRule>();

        // a full path on a drive, with nothing in it that the firewall reads as anything but a name
        private const string LocalProgram = @"^[A-Za-z]:\\[^\x00-\x1f""*/:<>?|%]{1,1000}\z";

        public IEnumerable<FirewallProfile> ProfilesNow => Profiles.Where(p => Now.HasFlag(p.Kind));

        /// <summary>The rules for every program that open or close only some ports or addresses: no program's line can show them.</summary>
        public IEnumerable<FirewallRule> ForEveryProgramInPart => Rules.Where(r => r.Program == null && r.Limited);

        /// <summary>The rules that may be for any program, as Roda cannot tell which file they name.</summary>
        public IEnumerable<FirewallRule> ForUnknownPrograms => Rules.Where(r => r.ProgramUnknown);

        // ---- what the rules come to --------------------------------------------------------------------------------------

        /// <summary>What counts on the network the PC is on now.</summary>
        public FirewallAnswer Answer(string program, bool incoming)
        {
            var now = ProfilesNow.Select(p => AnswerOn(p, Rules, program, incoming)).ToList();
            return now.All(a => a == FirewallAnswer.No) ? FirewallAnswer.No : now.Contains(FirewallAnswer.Part) ? FirewallAnswer.Part : FirewallAnswer.Yes;
        }

        /// <summary>The kinds of network where at least some of it gets through.</summary>
        public NetworkKinds OpenOn(string program, bool incoming) => OpenOn(Rules, program, incoming);

        private NetworkKinds OpenOn(IEnumerable<FirewallRule> rules, string program, bool incoming) =>
            Profiles.Where(p => AnswerOn(p, rules, program, incoming) != FirewallAnswer.No).Aggregate(NetworkKinds.None, (all, p) => all | p.Kind);

        private static FirewallAnswer AnswerOn(FirewallProfile on, IEnumerable<FirewallRule> rules, string program, bool incoming)
        {
            if (!on.On) return FirewallAnswer.Yes;
            if (incoming && on.NothingIn) return FirewallAnswer.No;
            var these = Applying(on, rules, program, incoming).ToList();
            bool open = incoming ? on.IncomingOpen : on.OutgoingOpen;
            FirewallAnswer tcp = AnswerFor(these.Where(r => r.Tcp).ToList(), open), udp = AnswerFor(these.Where(r => r.Udp).ToList(), open);
            if (tcp == udp) return tcp;
            // let in over one of the two is let in; but a rule that blocks the other one is worth saying, and so is half a way out
            return incoming && tcp != FirewallAnswer.Part && udp != FirewallAnswer.Part && these.All(r => r.Allow) ? FirewallAnswer.Yes : FirewallAnswer.Part;
        }

        private static IEnumerable<FirewallRule> Applying(FirewallProfile on, IEnumerable<FirewallRule> rules, string program, bool incoming) =>
            rules.Where(r => r.Incoming == incoming && r.Kinds.HasFlag(on.Kind) && (r.FromPolicy || on.LocalRules) && (r.Program == null ? !r.Limited : r.IsFor(program)));

        private static FirewallAnswer AnswerFor(List<FirewallRule> rules, bool open)
        {
            if (rules.Any(r => !r.Allow && !r.Limited)) return rules.Any(r => r.Overrides) ? FirewallAnswer.Part : FirewallAnswer.No;
            open |= rules.Any(r => r.Allow && !r.Limited);
            if (open) return rules.Any(r => !r.Allow) ? FirewallAnswer.Part : FirewallAnswer.Yes;
            return rules.Any(r => r.Allow) ? FirewallAnswer.Part : FirewallAnswer.No;
        }

        // ---- what a switch does ------------------------------------------------------------------------------------------

        /// <summary>What turning the switch on or off takes, or null when Roda cannot do it: a rule that blocks wins over one that
        /// allows, not every such rule can be turned off, and a firewall that is off or a policy does not listen. Off is for every
        /// kind of network; on is for the kinds the PC is on now, so a program let in at home is not let in at a café.</summary>
        public FirewallChange Plan(string program, bool incoming, bool on)
        {
            var ours = Rules.Where(r => r.Ours && r.Incoming == incoming && r.IsFor(program)).ToList();
            var back = TurnedOff.Where(r => !on && r.Incoming == incoming && r.IsFor(program)).ToList();
            var others = Rules.Except(ours).Concat(back).ToList();
            NetworkKinds without = OpenOn(others, program, incoming);
            if (on ? (without & Now) != 0 : without == NetworkKinds.None) return new FirewallChange(program, incoming, FirewallAction.Clear, NetworkKinds.All) { TurnsBackOn = back };

            NetworkKinds kinds = on ? ours.Where(r => r.Allow).Aggregate(Now, (all, r) => all | r.Kinds) : NetworkKinds.All;
            NetworkKinds with = OpenOn(others.Append(new FirewallRule("", incoming, on, kinds, true, true, program, false, false, true, false)), program, incoming);
            if ((with & Now) != 0 == on) return new FirewallChange(program, incoming, on ? FirewallAction.Allow : FirewallAction.Block, kinds) { TurnsBackOn = back };

            var blocks = BlockedBy(program, incoming);
            if (!on || blocks.Count == 0 || !blocks.All(r => r.CanBeTurnedOff)) return null;
            return Without(blocks).Plan(program, incoming, on) is FirewallChange rest ? rest with { TurnsOff = blocks } : null;
        }

        /// <summary>The rules, not Roda's, that each keep the program shut on the network the PC is on now.</summary>
        public IReadOnlyList<FirewallRule> BlockedBy(string program, bool incoming) =>
            ProfilesNow.SelectMany(p => Applying(p, Rules, program, incoming)).Where(r => !r.Allow && !r.Limited && !r.Ours).Distinct().ToList();

        /// <summary>The other kinds of network where the program gets through as well once the change has turned rules off.</summary>
        public NetworkKinds OpensElsewhere(FirewallChange change) =>
            Without(change.TurnsOff).OpenOn(change.Program, change.Incoming) & ~OpenOn(change.Program, change.Incoming) & ~Now;

        /// <summary>After a change that failed: some of the rules of others did go off, or on again.</summary>
        public bool HasPartOf(FirewallChange change) =>
            change.TurnsOff.Any(r => TurnedOff.Any(t => t.Id == r.Id)) || change.TurnsBackOn.Any(r => Rules.Any(t => t.Id == r.Id));

        private ProgramFirewall Without(IReadOnlyList<FirewallRule> rules) => this with { Rules = Rules.Except(rules).ToList() };

        // ---- the list ----------------------------------------------------------------------------------------------------

        /// <summary>One line per program file: those in the Start menu, by its names, and those a rule names, by what the file
        /// calls itself. Left out: Store apps, and files that are gone unless Roda has a rule for them.</summary>
        public List<FirewallProgram> Programs(IEnumerable<(string Name, string Path)> startMenu, Func<string, bool> isThere, Func<string, string> nameOf)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows) + "\\";
            var lines = new Dictionary<string, FirewallProgram>(StringComparer.OrdinalIgnoreCase);
            var named = Rules.Where(r => r.Program != null).OrderByDescending(r => r.Ours);
            foreach ((string name, string path, bool ours) in startMenu.Select(s => (s.Name, s.Path, false)).Concat(named.Select(r => ((string)null, r.Program, r.Ours))))
            {
                if (lines.ContainsKey(path) || !Regex.IsMatch(path, LocalProgram) || path.Contains(@"\WindowsApps\", StringComparison.OrdinalIgnoreCase)) continue;
                bool there = isThere(path);
                if (there || ours) lines.Add(path, new FirewallProgram(name ?? (there ? nameOf(path) : Path.GetFileName(path)), path, path.StartsWith(windows, StringComparison.OrdinalIgnoreCase)));
            }
            return lines.Values.OrderBy(p => p.OfWindows).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        // ---- reading -----------------------------------------------------------------------------------------------------

        private const string LocalPolicy = @"SYSTEM\CurrentControlSet\Services\SharedAccess\Parameters\FirewallPolicy\";
        private const string LocalRules = LocalPolicy + "FirewallRules";

        // the rules Roda turned off, by their id, with their text from before; only the script writes here
        private const string Record = @"SOFTWARE\Roda\Firewall rules turned off";

        /// <summary>Reads the firewall; can take seconds, so never on the UI thread. The rules come from where Windows keeps them:
        /// its own answer about rules in force does not give their ports and addresses to an ordinary user.</summary>
        public static ProgramFirewall Read()
        {
            dynamic policy = Activator.CreateInstance(Type.GetTypeFromProgID("HNetCfg.FwPolicy2", true));
            var now = (NetworkKinds)(int)policy.CurrentProfileTypes;
            return new ProgramFirewall(null, ReadProfiles(), now == NetworkKinds.None ? NetworkKinds.All : now, ReadOtherFirewall()).WithRulesOf(Registry.LocalMachine);
        }

        /// <summary>The same firewall with the rules that stand in that registry.</summary>
        public ProgramFirewall WithRulesOf(RegistryKey machine)
        {
            var rules = RulesIn(machine, LocalRules, false) ?? throw new InvalidOperationException("Windows' firewall rules are not where they should be.");
            rules.AddRange(RulesIn(machine, @"SOFTWARE\Policies\Microsoft\WindowsFirewall\FirewallRules", true) ?? new List<FirewallRule>());   // group policy
            rules.AddRange(RulesIn(machine, LocalPolicy + @"Mdm\FirewallRules", true) ?? new List<FirewallRule>());                           // Intune and its like
            return this with { Rules = rules, TurnedOff = TurnedOffIn(machine) };
        }

        private static List<FirewallRule> RulesIn(RegistryKey machine, string path, bool fromPolicy)
        {
            using RegistryKey key = machine.OpenSubKey(path);
            return key?.GetValueNames().Select(n => FirewallRule.Parse((string)key.GetValue(n), fromPolicy, n)).Where(r => r != null).ToList();
        }

        /// <summary>The rules in the record that are still there, still off, and say what they said when Roda turned them off. A
        /// rule that somebody changed since is theirs again. The texts are not compared: Windows writes a newer version number.</summary>
        private static List<FirewallRule> TurnedOffIn(RegistryKey machine)
        {
            using RegistryKey record = machine.OpenSubKey(Record), rules = machine.OpenSubKey(LocalRules);
            var off = new List<FirewallRule>();
            foreach (string id in record?.GetValueNames() ?? Array.Empty<string>())
            {
                if (rules.GetValue(id) is not string now || !now.Contains("|Active=FALSE|")) continue;
                FirewallRule before = FirewallRule.Parse((string)record.GetValue(id), false, id), again = FirewallRule.Parse(now.Replace("|Active=FALSE|", "|Active=TRUE|"), false, id);
                if (before != null && again == before with { Text = again?.Text }) off.Add(again with { Text = now });
            }
            return off;
        }

        /// <summary>What is in force for each kind of network, a company policy counted in.</summary>
        private static List<FirewallProfile> ReadProfiles()
        {
            const int off = 0, allow = 2, block = 4;   // a direction can also be 0, "not set": out is open then, and in is shut
            var options = new System.Management.EnumerationOptions();
            options.Context.Add("PolicyStore", "ActiveStore");
            using var search = new ManagementObjectSearcher(new ManagementScope(@"\\.\root\StandardCimv2"), new ObjectQuery("SELECT * FROM MSFT_NetFirewallProfile"), options);
            return search.Get().Cast<ManagementObject>().Select(p =>
            {
                int Value(string name) => Convert.ToInt32(p[name]);
                return new FirewallProfile(Enum.Parse<NetworkKinds>((string)p["Name"]), Value("Enabled") != off, Value("DefaultOutboundAction") != block,
                    Value("DefaultInboundAction") == allow, Value("AllowInboundRules") == off, Value("AllowLocalFirewallRules") != off);
            }).ToList();
        }

        private static string ReadOtherFirewall()
        {
            const int on = 0x1000;
            try
            {
                using var search = new ManagementObjectSearcher(@"\\.\root\SecurityCenter2", "SELECT * FROM FirewallProduct");
                return search.Get().Cast<ManagementObject>().Where(p => (Convert.ToInt32(p["productState"]) & on) != 0).Select(p => (string)p["displayName"]).FirstOrDefault();
            }
            catch (ManagementException)
            {
                return null;   // Windows Server has no Security Center to ask
            }
        }

        // ---- the part with administrator rights --------------------------------------------------------------------------

        /// <summary>Makes the change; Windows' own box asks first. True when it was made, false when it failed, null when the answer was No.</summary>
        /// <exception cref="TimeoutException">The script is still at it after a minute.</exception>
        public static bool? Apply(FirewallChange change)
        {
            int? exit = RemoteDesktopSetup.RunAsAdministrator(Script(change));
            if (exit == RemoteDesktopSetup.StillRunning) throw new TimeoutException();
            return exit == null ? null : exit == 0;
        }

        /// <summary>The PowerShell that makes the change. The path goes in as data, never as code, and is checked again there. It
        /// touches rules of the group "Roda programs" for that path and direction, and the rules of others that the change names.
        /// Those go in as fingerprints of id and text: one that is not word for word what it was when the person was asked is not
        /// found, and then nothing at all is changed.</summary>
        public static string Script(FirewallChange change) =>
            "$path = [Text.Encoding]::Unicode.GetString([Convert]::FromBase64String('" + Convert.ToBase64String(Encoding.Unicode.GetBytes(change.Program)) + "'))\n" +
            "$allowed = '" + LocalProgram + "'\n" +
            "$group = '" + Group + "'\n" +
            "$direction = '" + (change.Incoming ? "Inbound" : "Outbound") + "'\n" +
            "$action = '" + change.Action + "'\n" +
            "$kinds = '" + (change.Kinds == NetworkKinds.All ? "Any" : change.Kinds.ToString().Replace(", ", "','")) + "'\n" +
            "$turnOff = @(" + Fingerprints(change.TurnsOff) + ")\n" +
            "$turnOn = @(" + Fingerprints(change.TurnsBackOn) + ")\n" +
            "$rulesKey = '" + LocalRules + "'\n" +
            "$recordKey = '" + Record + "'\n" +
            Body;

        private static string Fingerprints(IEnumerable<FirewallRule> rules) =>
            string.Join(",", rules.Select(r => "'" + Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(r.Id + "\n" + r.Text))) + "'"));

        private const string Body = """
            $ErrorActionPreference = 'Stop'
            if ($path -notmatch $allowed) { exit 2 }
            $others = @()
            if ($turnOff.Count + $turnOn.Count -gt 0) {
                $machine = [Microsoft.Win32.Registry]::LocalMachine
                $texts = $machine.OpenSubKey($rulesKey)
                $sha = [Security.Cryptography.SHA256]::Create()
                $ids = @($texts.GetValueNames() | Where-Object {
                    $print = [BitConverter]::ToString($sha.ComputeHash([Text.Encoding]::UTF8.GetBytes($_ + [char]10 + $texts.GetValue($_)))).Replace('-', '')
                    ($turnOff + $turnOn) -contains $print
                })
                # by the id itself: -Name would read a [ or a * in it as a pattern
                $others = @(Get-NetFirewallRule | Where-Object { $ids -contains $_.InstanceID })
                if ($others.Count -ne $turnOff.Count + $turnOn.Count) { exit 3 }
            }
            # all programs at once: asking rule by rule takes a fifth of a second each
            $forPath = @(Get-NetFirewallApplicationFilter | Where-Object { [string]::Equals($_.Program, $path, 'OrdinalIgnoreCase') } | ForEach-Object { $_.InstanceID })
            $old = @()
            try { $old = @(Get-NetFirewallRule -Group $group | Where-Object { $_.Direction -eq $direction -and $forPath -contains $_.InstanceID }) }
            catch { if ($_.CategoryInfo.Category -ne 'ObjectNotFound') { throw } }
            # first the rules of others: an Allow made before a block that then stays on would open the program on a later day
            foreach ($rule in $others) {
                $record = $machine.CreateSubKey($recordKey)
                if ($turnOff.Count -gt 0) {
                    $record.SetValue($rule.InstanceID, $texts.GetValue($rule.InstanceID))
                    $rule | Disable-NetFirewallRule
                } else {
                    $rule | Enable-NetFirewallRule
                    $record.DeleteValue($rule.InstanceID)
                }
            }
            if ($action -ne 'Clear') {
                $null = New-NetFirewallRule -DisplayName ('Roda: ' + [IO.Path]::GetFileName($path)) -Group $group -Direction $direction -Action $action -Program $path -Profile $kinds
            }
            foreach ($rule in $old) { $rule | Remove-NetFirewallRule }
            """;
    }
}
