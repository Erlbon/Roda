// Roda addition (7 Dec 2026, 1933A, 1934B, 1943A, 1947A, 1949A). Licensed under the Apache License 2.0.
// Pure helpers: no WMI, no registry, no processes. Tested in Roda.Machines.Tests.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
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

        /// <summary>2114A, 2562A, 2563A, 2566A, 2567A, 2934B: the text of Roda's own .rdp file for a computer.
        /// Keeps other lines Remote Desktop Connection wrote; updates address, user name, global RdpDefaults (2934B),
        /// and per-computer device/screen/RD Gateway choices. Passwords are never written.</summary>
        public static string RdpFileText(string existing, string address, string user, RdpDefaults defaults = null) =>
            RdpFileText(existing, address, user, null, null, null, defaults);

        public static string RdpFileText(
            string existing,
            string address,
            string user,
            RemoteDeviceOptions devices,
            RemoteScreenOptions screens = null,
            RemoteGateway rdGateway = null,
            RdpDefaults defaults = null)
        {
            static bool IsManagedDeviceLine(string line) =>
                line.StartsWith("redirectclipboard:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("audiomode:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("audiocapturemode:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("redirectprinters:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("redirectsmartcards:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("drivestoredirect:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("devicestoredirect:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("authentication level:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("enablecredsspsupport:", StringComparison.OrdinalIgnoreCase);

            static bool IsManagedScreenLine(string line) =>
                line.StartsWith("use multimon:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("selectedmonitors:", StringComparison.OrdinalIgnoreCase);

            static bool IsManagedGatewayLine(string line) =>
                line.StartsWith("gatewayhostname:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("gatewayusagemethod:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("gatewayprofileusagemethod:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("gatewaycredentialssource:", StringComparison.OrdinalIgnoreCase)
                || line.StartsWith("gatewaybrokeringtype:", StringComparison.OrdinalIgnoreCase);

            var lines = new List<string>();
            var ownedByDefaults = defaults?.Lines().Select(l => l.Substring(0, l.IndexOf(':'))).ToList() ?? new List<string>();
            if (!string.IsNullOrEmpty(existing))
            {
                foreach (var raw in existing.Replace("\r\n", "\n").Split('\n'))
                {
                    var line = raw.Replace("\0", "");
                    if (line.Length == 0) continue;
                    if (line.StartsWith("full address:", StringComparison.OrdinalIgnoreCase)) continue;
                    if (line.StartsWith("username:", StringComparison.OrdinalIgnoreCase)) continue;
                    if (line.StartsWith("password", StringComparison.OrdinalIgnoreCase)) continue;
                    if (devices != null && IsManagedDeviceLine(line)) continue;
                    if (screens != null && IsManagedScreenLine(line)) continue;
                    if (rdGateway != null && IsManagedGatewayLine(line)) continue;
                    if (ownedByDefaults.Any(k => line.StartsWith(k + ":", StringComparison.OrdinalIgnoreCase))) continue;
                    lines.Add(line);
                }
            }
            if (defaults != null) lines.AddRange(defaults.Lines());
            lines.Insert(0, "full address:s:" + address);
            string who = string.IsNullOrWhiteSpace(user) ? defaults?.UserName() : user;
            if (!string.IsNullOrWhiteSpace(who)) lines.Insert(1, "username:s:" + who);
            if (devices != null)
            {
                lines.RemoveAll(IsManagedDeviceLine);
                lines.Add("enablecredsspsupport:i:1");
                lines.Add("authentication level:i:2");
                lines.Add("redirectclipboard:i:" + (devices.Clipboard ? "1" : "0"));
                lines.Add("audiomode:i:" + (devices.AudioPlayback ? "0" : "2"));
                lines.Add("audiocapturemode:i:" + (devices.Microphone ? "1" : "0"));
                lines.Add("redirectprinters:i:" + (devices.Printers ? "1" : "0"));
                lines.Add("redirectsmartcards:i:" + (devices.SmartCards ? "1" : "0"));
                string drives = devices.Drives != null && devices.Drives.Count > 0
                    ? string.Join(";", devices.Drives.Where(d => !string.IsNullOrWhiteSpace(d))) + ";"
                    : "";
                lines.Add("drivestoredirect:s:" + drives);
                lines.Add("devicestoredirect:s:" + (devices.Usb ? "*" : ""));
            }
            if (screens != null)
            {
                lines.RemoveAll(IsManagedScreenLine);
                string mode = (screens.Mode ?? "this").Trim().ToLowerInvariant();
                if (mode == "all")
                {
                    lines.Add("use multimon:i:1");
                }
                else if (mode == "selected")
                {
                    string csv = screens.SelectedMonitorsCsv();
                    lines.Add("use multimon:i:" + (csv.Length > 0 ? "1" : "0"));
                    if (csv.Length > 0) lines.Add("selectedmonitors:s:" + csv);
                }
                else
                {
                    lines.Add("use multimon:i:0");
                }
            }
            if (rdGateway != null && rdGateway.IsRdGateway && !string.IsNullOrWhiteSpace(rdGateway.Host))
            {
                lines.RemoveAll(IsManagedGatewayLine);
                string gwHost = rdGateway.Host.Trim();
                if (rdGateway.Port > 0 && rdGateway.Port != 443 && !gwHost.Contains(':')) gwHost += ":" + rdGateway.Port;
                lines.Add("gatewayhostname:s:" + gwHost);
                lines.Add("gatewayusagemethod:i:1");
                lines.Add("gatewayprofileusagemethod:i:1");
                lines.Add("gatewaycredentialssource:i:4");
                lines.Add("gatewaybrokeringtype:i:0");
            }
            return string.Join("\r\n", lines) + "\r\n";
        }

        private static readonly string[] ReservedFileNames =
        {
            "CON", "PRN", "AUX", "NUL", "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        /// <summary>The file name of Roda's own .rdp file for a computer (10 Dec 2026): its name in Roda's list, else
        /// its address. Remote Desktop Connection shows the file's name in its title and on the taskbar, so a file named
        /// after the id showed as "ba042b8ada114...". Characters a file name cannot hold become "_".</summary>
        public static string RdpFileName(RemoteComputer pc)
        {
            string name = !string.IsNullOrWhiteSpace(pc?.Name) ? pc.Name : pc?.Address ?? "";
            var invalid = System.IO.Path.GetInvalidFileNameChars();
            var sb = new StringBuilder(name.Length);
            foreach (char c in name.Trim()) sb.Append(Array.IndexOf(invalid, c) >= 0 ? '_' : c);
            string safe = sb.ToString();
            if (safe.Length > 80) safe = safe.Substring(0, 80);
            safe = safe.TrimEnd('.', ' ');
            if (safe.Trim('_').Length == 0) safe = MachinesText.L("Remote computer");
            if (ReservedFileNames.Contains(safe, StringComparer.OrdinalIgnoreCase)) safe += "_";
            return safe + ".rdp";
        }

        /// <summary>True when a Remote Desktop Connection command line is connected to this computer: it opened one of
        /// Roda's own .rdp files for it (anything under <paramref name="rdpFolder"/> named by its id, the old
        /// "&lt;id&gt;.rdp" included), the .rdp file it came from, or "/v:" with its address.</summary>
        public static bool RdpCommandLineMatches(string commandLine, RemoteComputer pc, string rdpFolder)
        {
            if (string.IsNullOrEmpty(commandLine) || pc == null) return false;
            if (!string.IsNullOrEmpty(rdpFolder) && !string.IsNullOrEmpty(pc.Id))
            {
                string own = System.IO.Path.Combine(rdpFolder, pc.Id);
                int at = commandLine.IndexOf(own, StringComparison.OrdinalIgnoreCase);
                if (at >= 0)
                {
                    int after = at + own.Length;
                    // "<id>\name.rdp" or "<id>.rdp", not another id that starts with this one
                    if (after < commandLine.Length && (commandLine[after] == '\\' || commandLine[after] == '/' || commandLine[after] == '.')) return true;
                }
            }
            if (!string.IsNullOrWhiteSpace(pc.RdpFile) && commandLine.IndexOf(pc.RdpFile, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrWhiteSpace(pc.Address))
            {
                var v = new Regex(@"(^|\s)/v:""?" + Regex.Escape(pc.Address.Trim()) + @"""?(\s|$)", RegexOptions.IgnoreCase);
                if (v.IsMatch(commandLine)) return true;
            }
            return false;
        }

        /// <summary>True when an ssh command line connects to this computer: its arguments are the ones Roda gives
        /// ssh for it (<see cref="SshTarget"/>), spaces and case ignored.</summary>
        public static bool SshCommandLineMatches(string commandLine, RemoteComputer pc)
        {
            if (string.IsNullOrWhiteSpace(commandLine) || pc == null) return false;
            string rest = commandLine.TrimStart();
            if (rest.StartsWith("\""))
            {
                int end = rest.IndexOf('"', 1);
                rest = end < 0 ? "" : rest.Substring(end + 1);
            }
            else
            {
                int space = rest.IndexOfAny(new[] { ' ', '\t' });
                rest = space < 0 ? "" : rest.Substring(space);
            }
            static string Squash(string s) => Regex.Replace(s ?? "", @"\s+", " ").Trim();
            return string.Equals(Squash(rest), Squash(SshTarget(pc)), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The "[-J jump] user@host -p port" or alias that Windows' ssh is given (2567A).</summary>
        public static string SshTarget(RemoteComputer pc, RemoteGateway jump = null)
        {
            string baseTarget;
            if (!string.IsNullOrWhiteSpace(pc.SshAlias))
            {
                baseTarget = pc.SshAlias;
            }
            else
            {
                string target = string.IsNullOrWhiteSpace(pc.User) ? pc.Address : pc.User + "@" + pc.Address;
                baseTarget = pc.Port > 0 && pc.Port != 22 ? target + " -p " + pc.Port : target;
            }
            if (jump != null && jump.IsSshJump && !string.IsNullOrWhiteSpace(jump.Host))
                return "-J " + SshTunnel.FormatJumpSpec(jump) + " " + baseTarget;
            return baseTarget;
        }

        /// <summary>One entry per protocol and address: later duplicates (same protocol, address and user) are
        /// dropped, case ignored.</summary>
        public static List<RemoteComputer> Distinct(IEnumerable<RemoteComputer> computers) =>
            computers.Where(c => c != null && !string.IsNullOrWhiteSpace(c.Address))
                     .GroupBy(c => (c.Protocol.ToLowerInvariant(), c.Address.ToLowerInvariant(), (c.User ?? "").ToLowerInvariant()))
                     .Select(g => g.First()).ToList();
    }
}
