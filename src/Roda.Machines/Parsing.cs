// Roda addition (7 Dec 2026, 1933A, 1934B, 1943A, 1947A, 1949A). Licensed under the Apache License 2.0.
// Pure helpers: no WMI, no registry, no processes. Tested in Roda.Machines.Tests.
using System;
using System.Collections.Generic;
using System.Globalization;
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
            "docker-desktop", "docker-desktop-data", "rancher-desktop", "rancher-desktop-data", "podman-machine-", "kiri",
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

        /// <summary>2924C: how long a distribution has run, from "cat /proc/uptime /proc/1/stat" run in it: the Linux
        /// machine's uptime less the start of the distribution's own init (process 1, in ticks of 100 a second).
        /// WSL 2's distributions share one machine, so its uptime alone would be wrong. Null when the text is not that.</summary>
        public static TimeSpan? RunningFor(string output)
        {
            if (string.IsNullOrWhiteSpace(output)) return null;
            string[] lines = output.Replace("\0", "").Split('\n');
            string[] uptime = lines[0].Split(' ', StringSplitOptions.RemoveEmptyEntries);
            string stat = lines.Skip(1).FirstOrDefault(l => l.StartsWith("1 ("));
            int close = stat?.LastIndexOf(')') ?? -1;
            if (uptime.Length == 0 || close < 0) return null;
            // after the name: state is field 3, the start is field 22
            string[] fields = stat.Substring(close + 1).Split(' ', StringSplitOptions.RemoveEmptyEntries);
            if (fields.Length < 20 || !double.TryParse(uptime[0], NumberStyles.Float, CultureInfo.InvariantCulture, out double up)
                || !long.TryParse(fields[19], NumberStyles.None, CultureInfo.InvariantCulture, out long ticks)) return null;
            double seconds = up - ticks / 100.0;
            return seconds >= 0 ? TimeSpan.FromSeconds(seconds) : null;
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

        /// <summary>The address, user name, 2562A device choices, and 2563A screens of an .rdp file. Any password
        /// line is always ignored (1810C, 2571A).</summary>
        public static RemoteComputer RdpFile(string text, string name) =>
            RdpFileWithGateway(text, name, out _);

        public static RemoteComputer RdpFileWithGateway(string text, string name, out string gatewayHost)
        {
            gatewayHost = null;
            if (string.IsNullOrEmpty(text)) return null;
            string address = null, user = null;
            RemoteDeviceOptions devices = null;
            RemoteScreenOptions screens = null;
            bool sawMultiMon = false;

            foreach (var raw in text.Split('\n'))
            {
                var line = raw.Trim().Replace("\0", "");
                if (line.StartsWith("full address:s:", StringComparison.OrdinalIgnoreCase)) address = line.Substring(15).Trim();
                else if (line.StartsWith("username:s:", StringComparison.OrdinalIgnoreCase)) user = line.Substring(11).Trim();
                else if (line.StartsWith("gatewayhostname:s:", StringComparison.OrdinalIgnoreCase))
                {
                    string gw = line.Substring(18).Trim();
                    if (!string.IsNullOrWhiteSpace(gw)) gatewayHost = gw;
                }
                else if (line.StartsWith("redirectclipboard:i:", StringComparison.OrdinalIgnoreCase))
                {
                    devices ??= new RemoteDeviceOptions();
                    devices.Clipboard = line.Substring(20).Trim() != "0";
                }
                else if (line.StartsWith("audiomode:i:", StringComparison.OrdinalIgnoreCase))
                {
                    devices ??= new RemoteDeviceOptions();
                    devices.AudioPlayback = line.Substring(12).Trim() == "0";
                }
                else if (line.StartsWith("audiocapturemode:i:", StringComparison.OrdinalIgnoreCase))
                {
                    devices ??= new RemoteDeviceOptions();
                    devices.Microphone = line.Substring(19).Trim() == "1";
                }
                else if (line.StartsWith("redirectprinters:i:", StringComparison.OrdinalIgnoreCase))
                {
                    devices ??= new RemoteDeviceOptions();
                    devices.Printers = line.Substring(19).Trim() == "1";
                }
                else if (line.StartsWith("redirectsmartcards:i:", StringComparison.OrdinalIgnoreCase))
                {
                    devices ??= new RemoteDeviceOptions();
                    devices.SmartCards = line.Substring(21).Trim() == "1";
                }
                else if (line.StartsWith("drivestoredirect:s:", StringComparison.OrdinalIgnoreCase))
                {
                    string val = line.Substring(19).Trim();
                    if (!string.IsNullOrEmpty(val))
                    {
                        devices ??= new RemoteDeviceOptions();
                        devices.Drives = val.Split(new[] { ';' }, StringSplitOptions.RemoveEmptyEntries)
                            .Select(d => d.Trim())
                            .Where(d => d.Length >= 1 && d != "*")
                            .ToList();
                    }
                }
                else if (line.StartsWith("devicestoredirect:s:", StringComparison.OrdinalIgnoreCase))
                {
                    devices ??= new RemoteDeviceOptions();
                    devices.Usb = !string.IsNullOrWhiteSpace(line.Substring(20));
                }
                else if (line.StartsWith("use multimon:i:", StringComparison.OrdinalIgnoreCase))
                {
                    sawMultiMon = line.Substring(15).Trim() == "1";
                    screens ??= new RemoteScreenOptions();
                    if (sawMultiMon && screens.Mode == "this") screens.Mode = "all";
                }
                else if (line.StartsWith("selectedmonitors:s:", StringComparison.OrdinalIgnoreCase))
                {
                    var picked = new List<int>();
                    foreach (string tok in line.Substring(19).Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                    {
                        if (int.TryParse(tok.Trim(), out int idx) && idx >= 0) picked.Add(idx);
                    }
                    if (picked.Count > 0)
                    {
                        screens ??= new RemoteScreenOptions();
                        screens.Mode = "selected";
                        screens.MonitorIndices = picked;
                    }
                }
            }
            if (string.IsNullOrWhiteSpace(address)) return null;
            return new RemoteComputer
            {
                Protocol = "rdp",
                Name = string.IsNullOrWhiteSpace(name) ? address : name,
                Address = address,
                User = string.IsNullOrWhiteSpace(user) ? null : user,
                Devices = devices,
                Screens = screens,
            };
        }

        /// <summary>2576A: parses <c>qwinsta.exe /server:&lt;host&gt;</c> output into active/disconnected user sessions.</summary>
        public static List<(int Id, string UserName, string SessionName, string State)> ParseQwinstaSessions(string output)
        {
            var list = new List<(int, string, string, string)>();
            if (string.IsNullOrWhiteSpace(output)) return list;
            foreach (var raw in output.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.TrimStart('>', ' ').TrimEnd();
                if (line.Length == 0) continue;
                var parts = Regex.Split(line, @"\s+");
                if (parts.Length < 3) continue;
                // Format with session name: [sessionName] [userName] [id] [state] ...
                // Format without user (services/console idle): [sessionName] [id] [state]
                for (int i = 1; i < Math.Min(parts.Length - 1, 3); i++)
                {
                    if (!int.TryParse(parts[i], out int id) || id <= 0) continue;
                    string sessionName = parts[0];
                    string user = i == 2 ? parts[1] : "";
                    string state = parts[i + 1];
                    if (string.Equals(sessionName, "services", StringComparison.OrdinalIgnoreCase)) continue;
                    if (!string.IsNullOrWhiteSpace(user))
                        list.Add((id, user, sessionName, state));
                    break;
                }
            }
            return list;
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

        /// <summary>The computer a Remote Desktop Connection's command line goes to: after "/v:", or the "full address" in the
        /// .rdp file it names (read by <paramref name="readFile"/>); null when it says neither.</summary>
        public static string RdpAddress(string commandLine, Func<string, string> readFile)
        {
            if (string.IsNullOrWhiteSpace(commandLine)) return null;
            var v = Regex.Match(commandLine, @"(?:^|\s)/v:(?:""([^""]+)""|(\S+))", RegexOptions.IgnoreCase);
            if (v.Success) return v.Groups[1].Success ? v.Groups[1].Value : v.Groups[2].Value;
            var file = Regex.Match(commandLine, @"""([^""]+\.rdp)""|(\S+\.rdp)(?:\s|$)", RegexOptions.IgnoreCase);
            if (!file.Success) return null;
            string text = readFile(file.Groups[1].Success ? file.Groups[1].Value : file.Groups[2].Value);
            var address = Regex.Match(text ?? "", @"^full address:s:(.+?)\s*$", RegexOptions.IgnoreCase | RegexOptions.Multiline);
            return address.Success ? address.Groups[1].Value.Trim() : null;
        }

        /// <summary>The host of an ssh command line ("ssh.exe -p 22 me@nas" gives "nas"); null when it has none.</summary>
        public static string SshHost(string commandLine)
        {
            var words = Regex.Matches(commandLine ?? "", @"""[^""]*""|\S+").Select(m => m.Value.Trim('"')).Skip(1).ToList();
            for (int i = 0; i < words.Count; i++)
            {
                string w = words[i];
                if (!w.StartsWith("-")) return w.Substring(w.LastIndexOf('@') + 1);
                if (w.Length == 2 && "BbcDEeFIiJLlmOopQRSWw".IndexOf(w[1]) >= 0) i++;   // these take a value of their own
            }
            return null;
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
