using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Management;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32;

namespace Roda.InfoStamp
{
    /// <summary>
    /// Reads the stamp's facts from Windows, in two paces (2021B): ReadQuick for what changes often (uptime, memory, the
    /// network, Tailscale, Remote Desktop) and ReadSlow for the rest (disks, W11PPI's files, restart pending, the
    /// patch task; Windows, the domain, the CPU and graphics once). Every part is guarded: what cannot be read is left
    /// unknown. Reads only; changes nothing. Call it off the UI thread (WMI and the Task Scheduler can take a moment).
    /// </summary>
    public sealed class StampReader
    {
        private readonly string _programData;
        private readonly string _rodaVersion;
        private bool _onceDone;
        private string _domain, _caption, _cpu, _graphics;

        public StampReader(string rodaVersion)
            : this(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), rodaVersion) { }

        public StampReader(string programData, string rodaVersion)
        {
            _programData = programData;
            _rodaVersion = rodaVersion;
        }

        public void ReadQuick(StampFacts f)
        {
            f.HostName = Environment.MachineName;
            f.UserDomain = Environment.UserDomainName;
            f.UserName = Environment.UserName;
            f.SessionName = Environment.GetEnvironmentVariable("SESSIONNAME");
            f.Uptime = TimeSpan.FromMilliseconds(Environment.TickCount64);
            Try(() => ReadMemory(f));
            Try(() => ReadNetwork(f));
            Try(() =>
            {
                f.RdpDeny = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server", "fDenyTSConnections", null) as int?;
                f.RdpPort = Registry.GetValue(@"HKEY_LOCAL_MACHINE\SYSTEM\CurrentControlSet\Control\Terminal Server\WinStations\RDP-Tcp", "PortNumber", 3389) as int? ?? 3389;
            });
        }

        public void ReadSlow(StampFacts f)
        {
            if (!_onceDone)
            {
                Try(ReadOnce);
                _onceDone = true;
            }
            f.DomainOrWorkgroup = _domain;
            f.WindowsCaption = _caption;
            f.Cpu = _cpu;
            f.Graphics = _graphics;
            f.RodaVersion = _rodaVersion;
            Try(() =>
            {
                using RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
                f.WindowsDisplayVersion = k?.GetValue("DisplayVersion") as string ?? "";
                f.WindowsBuild = k?.GetValue("CurrentBuildNumber") as string ?? "";
            });

            string w = W11ppiHandover.W11ppiFolder(_programData);
            f.W11ppiPresent = Directory.Exists(w);
            f.AccessGuardJson = ReadText(Path.Combine(w, "access-guard.status.json"));
            f.InitialPasswordsJson = ReadText(Path.Combine(w, "initial-passwords.json"));
            f.PasswordLastSet.Clear();
            foreach (string name in W11ppiStatus.InitialPasswordNames(f.InitialPasswordsJson))
                f.PasswordLastSet[name] = PasswordLastSet(name);
            f.PatchStatusJson = ReadText(Path.Combine(w, "patch-status.json"));
            f.HealthEventsJson = ReadText(Path.Combine(w, "health-events.json"));
            f.HealthDisksJson = ReadText(Path.Combine(w, "health-disks.json"));
            if (f.W11ppiPresent)
            {
                TaskInfo patch = TaskInfo.Read("W11PPI-PatchWindow");
                f.PatchTaskExists = patch.Exists;
                f.PatchNextRun = patch.NextRun;
            }
            else
            {
                f.PatchTaskExists = false;
                f.PatchNextRun = null;
            }

            Try(() => f.RestartPending = RestartPending());
            Try(() => f.Disks = DriveInfo.GetDrives()
                .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
                .Select(d => new DiskLine(d.Name.TrimEnd('\\'), (ulong)d.TotalFreeSpace, (ulong)d.TotalSize)).ToList());
        }

        // ------------------------------------------------------------------ parts

        private void ReadOnce()
        {
            Try(() =>
            {
                using var cs = new ManagementObjectSearcher("SELECT PartOfDomain, Domain FROM Win32_ComputerSystem");
                foreach (ManagementObject o in cs.Get())
                {
                    bool partOf = o["PartOfDomain"] is bool b && b;
                    string domain = o["Domain"] as string ?? "";
                    _domain = partOf ? domain : "workgroup " + domain;
                    break;
                }
            });
            Try(() =>
            {
                using var os = new ManagementObjectSearcher("SELECT Caption FROM Win32_OperatingSystem");
                foreach (ManagementObject o in os.Get()) { _caption = (o["Caption"] as string ?? "").Trim(); break; }
            });
            Try(() =>
            {
                using var vc = new ManagementObjectSearcher("SELECT Name FROM Win32_VideoController");
                foreach (ManagementObject o in vc.Get())
                {
                    string name = o["Name"] as string ?? "";
                    if (name.Length == 0 || name.Contains("Basic") || name.Contains("Remote") || name.Contains("Mirror")) continue;
                    _graphics = name.Trim();
                    break;
                }
            });
            Try(() => _cpu = (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string ?? "").Trim());
        }

        private static void ReadNetwork(StampFacts f)
        {
            var lines = new List<NetLine>();
            string tailscale = null;
            foreach (NetworkInterface n in NetworkInterface.GetAllNetworkInterfaces())
            {
                if (n.OperationalStatus != OperationalStatus.Up || n.NetworkInterfaceType == NetworkInterfaceType.Loopback) continue;
                IPInterfaceProperties p = n.GetIPProperties();
                string ip = p.UnicastAddresses.Where(a => a.Address.AddressFamily == AddressFamily.InterNetwork)
                    .Select(a => a.Address.ToString()).FirstOrDefault();
                if (ip == null) continue;
                // Tailscale has its own row
                if (n.Description.IndexOf("Tailscale", StringComparison.OrdinalIgnoreCase) >= 0 || n.Name.IndexOf("Tailscale", StringComparison.OrdinalIgnoreCase) >= 0)
                {
                    tailscale = ip;
                    continue;
                }
                string gw = p.GatewayAddresses.Where(g => g.Address.AddressFamily == AddressFamily.InterNetwork && !g.Address.ToString().Equals("0.0.0.0"))
                    .Select(g => g.Address.ToString()).FirstOrDefault();
                lines.Add(new NetLine(n.Name, ip, gw));
            }
            // adapters with a way out (a gateway) first, as those are the addresses to reach the PC by
            f.Networks = lines.OrderBy(l => string.IsNullOrEmpty(l.Gateway) ? 1 : 0).ToList();
            f.TailscaleInstalled = tailscale != null || TailscaleInstalled();
            f.TailscaleAddress = tailscale;
        }

        private static bool TailscaleInstalled()
        {
            foreach (Environment.SpecialFolder sf in new[] { Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86 })
            {
                string pf = Environment.GetFolderPath(sf);
                if (!string.IsNullOrEmpty(pf) && File.Exists(Path.Combine(pf, "Tailscale", "tailscale.exe"))) return true;
            }
            return false;
        }

        private static bool RestartPending()
        {
            if (KeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending")) return true;
            if (KeyExists(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired")) return true;
            using RegistryKey sm = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Session Manager");
            return sm?.GetValue("PendingFileRenameOperations") is string[] ops && ops.Length > 0;
        }

        private static bool KeyExists(string path)
        {
            using RegistryKey k = Registry.LocalMachine.OpenSubKey(path);
            return k != null;
        }

        private static string ReadText(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllText(path) : null;
            }
            catch (Exception) { return null; }
        }

        private static void Try(Action a)
        {
            try { a(); } catch (Exception) { }
        }

        // ------------------------------------------------------------------ Windows calls

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

        private static void ReadMemory(StampFacts f)
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            if (!GlobalMemoryStatusEx(ref m)) return;
            f.MemoryTotalBytes = m.ullTotalPhys;
            f.MemoryFreeBytes = m.ullAvailPhys;
        }

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int NetUserGetInfo(string server, string user, int level, out IntPtr buffer);

        [DllImport("netapi32.dll")]
        private static extern int NetApiBufferFree(IntPtr buffer);

        /// <summary>When a local account's password was last set (USER_INFO_1's password age), or null.</summary>
        private static DateTime? PasswordLastSet(string user)
        {
            IntPtr buf = IntPtr.Zero;
            try
            {
                if (NetUserGetInfo(null, user, 1, out buf) != 0 || buf == IntPtr.Zero) return null;
                // USER_INFO_1: name, password (pointers), then password_age in seconds
                int ageSeconds = Marshal.ReadInt32(buf, 2 * IntPtr.Size);
                return DateTime.Now.AddSeconds(-ageSeconds);
            }
            catch (Exception) { return null; }
            finally
            {
                if (buf != IntPtr.Zero) NetApiBufferFree(buf);
            }
        }
    }
}
