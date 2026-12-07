// Roda addition (7 Dec 2026, 1933A, 1934B, 1943A, 1947A, 1949A). Licensed under the Apache License 2.0.
// Pure helpers: no WMI, no registry, no processes. Tested in Roda.Machines.Tests.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.RegularExpressions;

namespace Roda.Machines
{
    public static class HyperVStates
    {
        /// <summary>Msvm_ComputerSystem.EnabledState (and the v2 extended values) to the menu's state.</summary>
        public static MachineState FromEnabledState(int enabledState) => enabledState switch
        {
            2 => MachineState.Running,
            3 => MachineState.Off,
            4 => MachineState.Stopping,       // shutting down
            6 => MachineState.Saved,          // enabled but offline
            9 => MachineState.Paused,         // quiesce
            10 => MachineState.Starting,
            32768 => MachineState.Paused,
            32769 => MachineState.Saved,
            32770 => MachineState.Starting,
            32773 => MachineState.Saving,
            32774 => MachineState.Stopping,
            32776 => MachineState.Paused,     // pausing
            32777 => MachineState.Starting,   // resuming
            32779 => MachineState.Saved,      // fast saved
            32780 => MachineState.Saving,     // fast saving
            _ => MachineState.Unknown,
        };

        /// <summary>RequestStateChange values (root\virtualization\v2).</summary>
        public const int RequestStart = 2;
        public const int RequestTurnOff = 3;
        public const int RequestSave = 6;
    }

    public static class WslParse
    {
        /// <summary>Distributions that belong to other programs (1949A). A name matches exactly or by its prefix
        /// ending in "-" ("podman-machine-default").</summary>
        public static readonly string[] KnownOtherPrograms =
        {
            "docker-desktop", "docker-desktop-data", "rancher-desktop", "rancher-desktop-data", "podman-machine-",
        };

        public static bool BelongsToAnotherProgram(string name)
        {
            if (string.IsNullOrWhiteSpace(name)) return false;
            foreach (var known in KnownOtherPrograms)
            {
                if (known.EndsWith("-", StringComparison.Ordinal)
                    ? name.StartsWith(known, StringComparison.OrdinalIgnoreCase)
                    : string.Equals(name, known, StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        /// <summary>The names in the output of "wsl.exe --list --quiet" (or "--list --running --quiet"): one name a
        /// line, already decoded from wsl.exe's UTF-16. Stray NULs and blank lines are dropped. "There are no running
        /// distributions" style messages are not names: wsl prints them with spaces, which a distribution name cannot
        /// have.</summary>
        public static List<string> Names(string output)
        {
            var names = new List<string>();
            if (string.IsNullOrEmpty(output)) return names;
            foreach (var raw in output.Replace("\0", "").Split('\n'))
            {
                var line = raw.Trim().TrimStart('*').Trim();
                if (line.Length == 0 || line.Contains(' ')) continue;
                names.Add(line);
            }
            return names;
        }
    }

    public static class SandboxParse
    {
        private static readonly Regex Guid = new Regex(@"[0-9a-fA-F]{8}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{4}-[0-9a-fA-F]{12}");

        /// <summary>The sandbox ids in the output of "wsb list" or "wsb start".</summary>
        public static List<string> Ids(string output) =>
            string.IsNullOrEmpty(output) ? new List<string>() : Guid.Matches(output).Select(m => m.Value).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
    }

    public static class RemoteParse
    {
        /// <summary>Hosts in an OpenSSH config file (1934B): each "Host" line with a plain alias (no * ? or !) and its
        /// HostName, User and Port. Never reads keys or passwords.</summary>
        public static List<RemoteComputer> SshConfig(string text)
        {
            var result = new List<RemoteComputer>();
            if (string.IsNullOrEmpty(text)) return result;
            List<RemoteComputer> current = null;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim();
                if (line.Length == 0 || line.StartsWith("#")) continue;
                var (key, value) = SplitKeyValue(line);
                if (key == null) continue;
                switch (key.ToLowerInvariant())
                {
                    case "host":
                        current = new List<RemoteComputer>();
                        foreach (var alias in value.Split(new[] { ' ', '\t' }, StringSplitOptions.RemoveEmptyEntries))
                        {
                            if (alias.IndexOfAny(new[] { '*', '?', '!' }) >= 0) continue;
                            var pc = new RemoteComputer { Protocol = "ssh", Name = alias, Address = alias, SshAlias = alias };
                            current.Add(pc);
                            result.Add(pc);
                        }
                        break;
                    case "match":
                        current = null;
                        break;
                    case "hostname":
                        current?.ForEach(pc => pc.Address = value);
                        break;
                    case "user":
                        current?.ForEach(pc => pc.User = value);
                        break;
                    case "port":
                        if (int.TryParse(value, out var port)) current?.ForEach(pc => pc.Port = port);
                        break;
                }
            }
            return result;
        }

        private static (string key, string value) SplitKeyValue(string line)
        {
            int i = 0;
            while (i < line.Length && !char.IsWhiteSpace(line[i]) && line[i] != '=') i++;
            if (i == 0) return (null, null);
            string key = line.Substring(0, i);
            string value = line.Substring(i).TrimStart(' ', '\t', '=').Trim();
            if (value.Length >= 2 && value[0] == '"' && value[value.Length - 1] == '"') value = value.Substring(1, value.Length - 2);
            return (key, value);
        }

        /// <summary>The address and user name of an .rdp file ("full address:s:host", "username:s:user"). Any
        /// password line is ignored.</summary>
        public static RemoteComputer RdpFile(string text, string name)
        {
            if (string.IsNullOrEmpty(text)) return null;
            string address = null, user = null;
            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim().Replace("\0", "");
                if (line.StartsWith("full address:s:", StringComparison.OrdinalIgnoreCase)) address = line.Substring(15).Trim();
                else if (line.StartsWith("username:s:", StringComparison.OrdinalIgnoreCase)) user = line.Substring(11).Trim();
            }
            if (string.IsNullOrWhiteSpace(address)) return null;
            return new RemoteComputer { Protocol = "rdp", Name = name, Address = address, User = string.IsNullOrWhiteSpace(user) ? null : user };
        }

        /// <summary>2114A: the text of Roda's own .rdp file for a computer. An existing file keeps every line Remote
        /// Desktop Connection wrote (screens, size); only the address and user name lines are set from Roda's list.
        /// A password line is never written, and any found is dropped.</summary>
        public static string RdpFileText(string existing, string address, string user)
        {
            var lines = new List<string>();
            if (!string.IsNullOrEmpty(existing))
            {
                foreach (var raw in existing.Replace("\r\n", "\n").Split('\n'))
                {
                    var line = raw.Replace("\0", "");
                    if (line.Length == 0) continue;
                    if (line.StartsWith("full address:", StringComparison.OrdinalIgnoreCase)) continue;
                    if (line.StartsWith("username:", StringComparison.OrdinalIgnoreCase)) continue;
                    if (line.StartsWith("password", StringComparison.OrdinalIgnoreCase)) continue;
                    lines.Add(line);
                }
            }
            lines.Insert(0, "full address:s:" + address);
            if (!string.IsNullOrWhiteSpace(user)) lines.Insert(1, "username:s:" + user);
            return string.Join("\r\n", lines) + "\r\n";
        }

        /// <summary>The "user@host -p port" or alias that Windows' ssh is given.</summary>
        public static string SshTarget(RemoteComputer pc)
        {
            if (!string.IsNullOrWhiteSpace(pc.SshAlias)) return pc.SshAlias;
            string target = string.IsNullOrWhiteSpace(pc.User) ? pc.Address : pc.User + "@" + pc.Address;
            return pc.Port > 0 && pc.Port != 22 ? target + " -p " + pc.Port : target;
        }

        /// <summary>One entry per protocol and address: later duplicates (same protocol, address and user) are
        /// dropped, case ignored.</summary>
        public static List<RemoteComputer> Distinct(IEnumerable<RemoteComputer> computers) =>
            computers.Where(c => c != null && !string.IsNullOrWhiteSpace(c.Address))
                     .GroupBy(c => (c.Protocol.ToLowerInvariant(), c.Address.ToLowerInvariant(), (c.User ?? "").ToLowerInvariant()))
                     .Select(g => g.First()).ToList();
    }

    public static class EngineTags
    {
        /// <summary>1947A: the tag shows only when virtual machines of more than one engine are in the list.</summary>
        public static bool ShowTags(IEnumerable<Machine> machines) =>
            machines.Where(m => m.IsVirtual && !string.IsNullOrEmpty(m.Engine)).Select(m => m.Engine).Distinct().Count() > 1;
    }
}
