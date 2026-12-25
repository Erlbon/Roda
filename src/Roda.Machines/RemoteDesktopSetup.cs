// Roda addition (13 Dec 2026, roadmap 3aq, slice 2: 2934B, 2927A plus RDP, 2929D). Licensed under the Apache License 2.0,
// like the rest of this tree. "We need to quickly configure RDP inbound and outbound accesses from this menu."
// Inbound: Windows' own Remote Desktop (the switch, the port, who may come in, which networks it listens on, who is
// connected). Outbound: the defaults every Remote Desktop entry uses. Changing Windows' setting needs administrator
// rights: one elevated PowerShell run, which Windows' own box asks about first.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.Principal;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Roda.Machines
{
    /// <summary>What every outgoing Remote Desktop entry uses unless it was opened from an .rdp file of its own.
    /// Nothing is written into the entries' files until the setup window has been saved once.</summary>
    public sealed class RdpDefaults
    {
        /// <summary>True once the setup window has saved; until then entries keep what Remote Desktop Connection holds.</summary>
        public bool Set { get; set; }
        public string User { get; set; }
        public string Domain { get; set; }
        public bool FullScreen { get; set; } = true;
        public bool AllMonitors { get; set; }
        public bool Clipboard { get; set; } = true;
        public bool Drives { get; set; }
        public bool Printers { get; set; }

        /// <summary>"DOMAIN\user", or the user alone, or null.</summary>
        public string UserName() =>
            !Set || string.IsNullOrWhiteSpace(User) ? null : string.IsNullOrWhiteSpace(Domain) ? User.Trim() : Domain.Trim() + "\\" + User.Trim();

        /// <summary>The .rdp lines these defaults stand for (the user name line is made by <see cref="UserName"/>).</summary>
        public IEnumerable<string> Lines()
        {
            if (!Set) yield break;
            yield return "screen mode id:i:" + (FullScreen ? 2 : 1);
            yield return "use multimon:i:" + (AllMonitors ? 1 : 0);
            yield return "redirectclipboard:i:" + (Clipboard ? 1 : 0);
            yield return "redirectdrives:i:" + (Drives ? 1 : 0);
            yield return "redirectprinters:i:" + (Printers ? 1 : 0);
        }
    }

    public sealed class RemoteDesktopState
    {
        public bool IsAdministrator { get; set; }

        /// <summary>Windows Home cannot host Remote Desktop; it can only connect out.</summary>
        public bool IsHome { get; set; }

        /// <summary>False when Windows has no Remote Desktop settings at all (WinPE).</summary>
        public bool Present { get; set; }

        public bool On { get; set; }
        public int Port { get; set; } = 3389;
        public List<string> Accounts { get; set; } = new List<string>();
        public List<string> Connected { get; set; } = new List<string>();
        public bool Domain { get; set; }
        public bool Private { get; set; }
        public bool Public { get; set; }

        /// <summary>The firewall lets only Tailscale's addresses in.</summary>
        public bool TailnetOnly { get; set; }

        /// <summary>2574A: the firewall lets only the local network and Tailscale (LocalSubnet + 100.64.0.0/10) in.</summary>
        public bool LocalAndTailnet { get; set; }

        /// <summary>2574A: Network Level Authentication (UserAuthentication=1) is required.</summary>
        public bool NlaRequired { get; set; } = true;

        public bool CanHost => Present && !IsHome;
    }

    public sealed class RemoteDesktopChange
    {
        public bool On { get; set; }
        public int OldPort { get; set; } = 3389;
        public int Port { get; set; } = 3389;
        public List<string> AddAccounts { get; set; } = new List<string>();
        public List<string> RemoveAccounts { get; set; } = new List<string>();
        public bool Domain { get; set; }
        public bool Private { get; set; } = true;
        public bool Public { get; set; }
        public bool TailnetOnly { get; set; }

        /// <summary>2574A: restrict firewall to local network + Tailscale (LocalSubnet,100.64.0.0/10).</summary>
        public bool LocalAndTailnet { get; set; }
    }

    public static class RemoteDesktopSetup
    {
        /// <summary>Tailscale's address range (100.64.0.0/10).</summary>
        public const string TailnetRange = "100.64.0.0/10";

        /// <summary>2574A: local subnet plus Tailscale's address range.</summary>
        public const string LocalAndTailnetRange = "LocalSubnet,100.64.0.0/10";

        private const string RemoteDesktopUsersSid = "S-1-5-32-555";

        // "Remote Desktop" in Windows' firewall, by the group's own name, which no language changes
        private const string FirewallGroup = "@FirewallAPI.dll,-28752";

        public static bool IsHomeEdition(string editionId) => editionId is "Core" or "CoreN" or "CoreSingleLanguage" or "CoreCountrySpecific";

        public static bool ValidAccount(string name) => name != null && Regex.IsMatch(name, @"^[\p{L}\p{N} ._@$\\-]{1,104}$");

        public static RemoteDesktopState Read()
        {
            var state = new RemoteDesktopState();
            using (var identity = WindowsIdentity.GetCurrent()) state.IsAdministrator = new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator);
            state.IsHome = IsHomeEdition(Registry.GetValue(@"HKEY_LOCAL_MACHINE\SOFTWARE\Microsoft\Windows NT\CurrentVersion", "EditionID", null) as string);
            var (on, port) = WindowsRemoteDesktop.Read();
            state.Present = on != null;
            state.On = on == true;
            state.Port = port;
            state.NlaRequired = (Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp", "UserAuthentication", 1) as int? ?? 1) == 1;
            if (!state.CanHost) return state;

            string reading = RunPowerShell(
                "$rules = @(Get-NetFirewallRule -Group '" + FirewallGroup + "' | Where-Object { $_.Enabled -eq 'True' }); " +
                "'PROFILE=' + (($rules | ForEach-Object { $_.Profile }) -join ','); " +
                "'REMOTE=' + (($rules | Get-NetFirewallAddressFilter | ForEach-Object { $_.RemoteAddress }) -join ','); " +
                "Get-LocalGroupMember -SID " + RemoteDesktopUsersSid + " | ForEach-Object { 'ACCOUNT=' + $_.Name }");
            ParseReading(reading, state);
            state.Connected = ParseConnected(Terminal.Capture(Path.Combine(Environment.SystemDirectory, "quser.exe"), "", Encoding.UTF8, 8000));
            return state;
        }

        /// <summary>The firewall and group lines of <see cref="Read"/>'s script into the state.</summary>
        public static void ParseReading(string reading, RemoteDesktopState state)
        {
            foreach (var raw in (reading ?? "").Split('\n'))
            {
                string line = raw.Trim();
                if (line.StartsWith("PROFILE=", StringComparison.Ordinal))
                {
                    string profiles = line.Substring(8);
                    bool any = profiles.IndexOf("Any", StringComparison.OrdinalIgnoreCase) >= 0;
                    state.Domain = any || profiles.IndexOf("Domain", StringComparison.OrdinalIgnoreCase) >= 0;
                    state.Private = any || profiles.IndexOf("Private", StringComparison.OrdinalIgnoreCase) >= 0;
                    state.Public = any || profiles.IndexOf("Public", StringComparison.OrdinalIgnoreCase) >= 0;
                }
                else if (line.StartsWith("REMOTE=", StringComparison.Ordinal))
                {
                    var addresses = line.Substring(7).Split(',', StringSplitOptions.RemoveEmptyEntries).Select(a => a.Trim()).ToList();
                    state.TailnetOnly = addresses.Count > 0 && addresses.All(a => string.Equals(a, TailnetRange, StringComparison.OrdinalIgnoreCase));
                    state.LocalAndTailnet = !state.TailnetOnly
                        && addresses.Count > 0
                        && addresses.All(a => string.Equals(a, TailnetRange, StringComparison.OrdinalIgnoreCase) || string.Equals(a, "LocalSubnet", StringComparison.OrdinalIgnoreCase))
                        && addresses.Any(a => string.Equals(a, "LocalSubnet", StringComparison.OrdinalIgnoreCase))
                        && addresses.Any(a => string.Equals(a, TailnetRange, StringComparison.OrdinalIgnoreCase));
                }
                else if (line.StartsWith("ACCOUNT=", StringComparison.Ordinal))
                {
                    state.Accounts.Add(line.Substring(8));
                }
            }
        }

        /// <summary>The user names of the remote sessions in "quser" output: the first word of each line below the
        /// header, without the mark for the line of the account running the command. The person at the PC's own screen
        /// (session "console") is not a connection into it.</summary>
        public static List<string> ParseConnected(string quser)
        {
            var names = new List<string>();
            var lines = (quser ?? "").Replace("\r", "").Split('\n').Where(l => l.Trim().Length > 0).Skip(1);
            foreach (var line in lines)
            {
                var words = line.TrimStart('>', ' ').Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (words.Length > 1 && string.Equals(words[1], "console", StringComparison.OrdinalIgnoreCase)) continue;
                string name = words.FirstOrDefault();
                if (name != null && !names.Contains(name, StringComparer.OrdinalIgnoreCase)) names.Add(name);
            }
            return names;
        }

        /// <summary>The PowerShell that makes the change. Names are checked first: the script runs with administrator
        /// rights, so nothing but plain account names may be put into it.</summary>
        public static string BuildScript(RemoteDesktopChange c)
        {
            var bad = c.AddAccounts.Concat(c.RemoveAccounts).FirstOrDefault(a => !ValidAccount(a));
            if (bad != null) throw new ArgumentException("An account name Roda cannot give to Windows: " + bad);
            if (c.Port < 1 || c.Port > 65535) throw new ArgumentException("The port is a number from 1 to 65535.");
            var profiles = new List<string>();
            if (c.Domain) profiles.Add("Domain");
            if (c.Private) profiles.Add("Private");
            if (c.Public) profiles.Add("Public");
            if (c.On && profiles.Count == 0) throw new ArgumentException("Pick at least one kind of network.");

            var s = new StringBuilder();
            s.AppendLine("$ErrorActionPreference = 'Stop'");
            s.AppendLine(@"$ts = 'HKLM:\SYSTEM\CurrentControlSet\Control\Terminal Server'");
            s.AppendLine("Set-ItemProperty -Path $ts -Name fDenyTSConnections -Value " + (c.On ? 0 : 1));
            s.AppendLine(@"Set-ItemProperty -Path ""$ts\WinStations\RDP-Tcp"" -Name PortNumber -Value " + c.Port);
            if (c.On)
            {
                // 2574A: always require Network Level Authentication when Remote Desktop is enabled
                s.AppendLine(@"Set-ItemProperty -Path ""$ts\WinStations\RDP-Tcp"" -Name UserAuthentication -Value 1");
            }
            foreach (var a in c.AddAccounts) s.AppendLine("Add-LocalGroupMember -SID " + RemoteDesktopUsersSid + " -Member '" + a + "'");
            foreach (var a in c.RemoveAccounts) s.AppendLine("Remove-LocalGroupMember -SID " + RemoteDesktopUsersSid + " -Member '" + a + "'");
            s.AppendLine("$rules = Get-NetFirewallRule -Group '" + FirewallGroup + "'");
            if (c.OldPort != c.Port)
            {
                s.AppendLine("foreach ($r in $rules) { $f = $r | Get-NetFirewallPortFilter; if ($f.LocalPort -eq '" + c.OldPort + "') { $f | Set-NetFirewallPortFilter -LocalPort " + c.Port + " } }");
            }
            if (c.On)
            {
                string remoteAddr = c.TailnetOnly ? TailnetRange : c.LocalAndTailnet ? LocalAndTailnetRange : "Any";
                s.AppendLine("$rules | Set-NetFirewallRule -Profile " + string.Join(",", profiles) + " -RemoteAddress " + remoteAddr);
                s.AppendLine("$rules | Enable-NetFirewallRule");
            }
            else
            {
                s.AppendLine("$rules | Disable-NetFirewallRule");
            }
            return s.ToString();
        }

        /// <summary>Makes the change with administrator rights; Windows' own box asks first. False when it was
        /// cancelled or failed.</summary>
        public static bool Apply(RemoteDesktopChange change) => RunAsAdministrator(BuildScript(change)) == 0;

        internal const int StillRunning = -2;

        // PowerShell looks for a command in PATH before it loads the module that has it, and both PATH and PSModulePath can name
        // folders the user can write to: a program there would run with administrator rights
        public const string OnlyWindowsCommands = "$env:PATH = [Environment]::SystemDirectory\n$env:PSModulePath = \"$PSHOME\\Modules\"\n";

        /// <summary>Runs a script in Windows' own PowerShell with administrator rights and gives its exit code: -1 when it could
        /// not start, <see cref="StillRunning"/> when it did not end in a minute, null when Windows' box was answered No.</summary>
        internal static int? RunAsAdministrator(string script)
        {
            string encoded = Convert.ToBase64String(Encoding.Unicode.GetBytes(OnlyWindowsCommands + script));
            try
            {
                using var p = Process.Start(new ProcessStartInfo(Remote.PowerShellPath, "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + encoded)
                { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
                return p == null ? -1 : p.WaitForExit(60000) ? p.ExitCode : StillRunning;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                return ex.NativeErrorCode == 1223 ? null : -1;   // ERROR_CANCELLED: the administrator box was cancelled
            }
        }

        private static string RunPowerShell(string script)
        {
            return Terminal.Capture(Remote.PowerShellPath,new[] { "-NoProfile", "-NonInteractive", "-EncodedCommand", Convert.ToBase64String(Encoding.Unicode.GetBytes(script)) }, Encoding.UTF8, 20000);
        }
    }
}
