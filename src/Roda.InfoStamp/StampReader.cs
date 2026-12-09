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
    /// ReadLoad (7 Dec 2026, 2337A 2338B) is the third pace: the CPU's load, the memory and the temperatures, every 5 seconds.
    /// </summary>
    public sealed class StampReader : IDisposable
    {
        private readonly string _programData;
        private readonly string _rodaVersion, _rodaVersionFull;
        private readonly TempReader _temps = new TempReader();
        private bool _onceDone;
        private string _domain, _caption, _cpu, _graphics;
        private int? _cores, _threads;
        private ulong? _installed, _vram;
        private long _lastIdle, _lastBusy;

        public StampReader(string rodaVersion, string rodaVersionFull = null)
            : this(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData), rodaVersion, rodaVersionFull) { }

        public StampReader(string programData, string rodaVersion, string rodaVersionFull = null)
        {
            _programData = programData;
            _rodaVersion = rodaVersion;
            _rodaVersionFull = rodaVersionFull;
        }

        /// <summary>
        /// 2337A, 2338B: every 5 seconds, what moves: how busy the CPU was since the last call, the memory, and the
        /// temperatures (TempReader). Cheap: two Windows counters, and a sensor program's readings only where one runs.
        /// </summary>
        public void ReadLoad(StampFacts f)
        {
            Try(() => f.CpuLoad = CpuLoadSinceLast());
            Try(() => ReadMemory(f));
            Try(() => _temps.Read(f));
            f.GpuMemoryTotalBytes = _vram;
            Try(() => f.GpuMemoryUsedBytes = _vram.HasValue ? VideoMemoryUsed() : null);
        }

        /// <summary>
        /// The graphics card's own memory in use: Windows' GPU Adapter Memory counter (no driver tool, no administrator),
        /// the adapter that uses the most (the others are the CPU's built-in graphics or the remote session's).
        /// </summary>
        private static ulong? VideoMemoryUsed()
        {
            ulong best = 0;
            bool any = false;
            using var s = new ManagementObjectSearcher("SELECT DedicatedUsage FROM Win32_PerfRawData_GPUPerformanceCounters_GPUAdapterMemory");
            foreach (ManagementObject o in s.Get())
            {
                any = true;
                ulong used = Convert.ToUInt64(o["DedicatedUsage"] ?? 0UL);
                if (used > best) best = used;
            }
            return any ? best : null;
        }

        /// <summary>
        /// The size of the card's own memory, from its driver's entry in the display class (HardwareInformation.qwMemorySize,
        /// older drivers HardwareInformation.MemorySize), the entry whose DriverDesc is the graphics card's name.
        /// </summary>
        private static ulong? VideoMemorySize(string graphics)
        {
            if (string.IsNullOrEmpty(graphics)) return null;
            using RegistryKey cls = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Control\Class\{4d36e968-e325-11ce-bfc1-08002be10318}");
            if (cls == null) return null;
            foreach (string sub in cls.GetSubKeyNames())
            {
                try
                {
                    using RegistryKey k = cls.OpenSubKey(sub);
                    if (!string.Equals((k?.GetValue("DriverDesc") as string)?.Trim(), graphics.Trim(), StringComparison.OrdinalIgnoreCase)) continue;
                    ulong size = Bytes(k.GetValue("HardwareInformation.qwMemorySize")) ?? Bytes(k.GetValue("HardwareInformation.MemorySize")) ?? 0;
                    if (size > 0) return size;
                }
                catch (Exception) { }
            }
            return null;
        }

        private static ulong? Bytes(object v) => v switch
        {
            long l when l > 0 => (ulong)l,
            int i when i != 0 => (uint)i,
            byte[] b when b.Length >= 8 => BitConverter.ToUInt64(b, 0),
            byte[] b when b.Length >= 4 => BitConverter.ToUInt32(b, 0),
            _ => null,
        };

        public void Dispose() => _temps.Dispose();

        public void ReadQuick(StampFacts f)
        {
            f.HostName = Environment.MachineName;
            f.UserDomain = Environment.UserDomainName;
            f.UserName = Environment.UserName;
            f.SessionName = Environment.GetEnvironmentVariable("SESSIONNAME");
            Try(() => f.RemoteSession = GetSystemMetrics(SM_REMOTESESSION) != 0);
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
            f.CpuCores = _cores;
            f.CpuThreads = _threads;
            f.MemoryInstalledBytes = _installed;
            f.Graphics = _graphics;
            f.RodaVersion = _rodaVersion;
            f.RodaVersionFull = _rodaVersionFull;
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

            // 2336A: the physical drives, and which drive each letter is on (Windows' storage classes; no administrator)
            var letterOnDrive = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var drives = new List<DriveFact>();
            Try(() =>
            {
                var scope = new ManagementScope(@"root\Microsoft\Windows\Storage");
                using (var pd = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DeviceId, FriendlyName, Size, HealthStatus FROM MSFT_PhysicalDisk")))
                {
                    foreach (ManagementObject o in pd.Get())
                    {
                        if (!int.TryParse(o["DeviceId"] as string, out int number)) continue;
                        drives.Add(new DriveFact(number, (o["FriendlyName"] as string ?? "").Trim(), Convert.ToUInt64(o["Size"] ?? 0UL), HealthWord(o["HealthStatus"])));
                    }
                }
                using var parts = new ManagementObjectSearcher(scope, new ObjectQuery("SELECT DiskNumber, DriveLetter FROM MSFT_Partition"));
                foreach (ManagementObject o in parts.Get())
                {
                    char letter = o["DriveLetter"] switch { char c => c, ushort u => (char)u, _ => '\0' };
                    if (letter == '\0' || letter == ' ') continue;
                    letterOnDrive[letter + ":"] = Convert.ToInt32(o["DiskNumber"]);
                }
            });
            // a drive found earlier keeps the temperature LibreHardwareMonitor gave it until the next reading
            foreach (DriveFact d in drives)
                d.Temperature = f.Drives?.FirstOrDefault(x => x.Number == d.Number && x.Name == d.Name)?.Temperature;
            f.Drives = drives;
            Try(() => f.Disks = DriveInfo.GetDrives()
                .Where(d => d.DriveType == DriveType.Fixed && d.IsReady)
                .Select(d =>
                {
                    string name = d.Name.TrimEnd('\\');
                    return new DiskLine(name, (ulong)d.TotalFreeSpace, (ulong)d.TotalSize, letterOnDrive.TryGetValue(name, out int n) ? n : (int?)null);
                }).ToList());
        }

        /// <summary>MSFT_PhysicalDisk.HealthStatus: 0 Healthy, 1 Warning, 2 Unhealthy, else not known.</summary>
        private static string HealthWord(object status)
        {
            try
            {
                return Convert.ToInt32(status) switch { 0 => "Healthy", 1 => "Warning", 2 => "Unhealthy", _ => null };
            }
            catch (Exception) { return null; }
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
            Try(() => _vram = VideoMemorySize(_graphics));
            Try(() => _cpu = (Registry.GetValue(@"HKEY_LOCAL_MACHINE\HARDWARE\DESCRIPTION\System\CentralProcessor\0", "ProcessorNameString", "") as string ?? "").Trim());
            Try(() =>
            {
                int cores = 0, threads = 0;
                using var p = new ManagementObjectSearcher("SELECT NumberOfCores, NumberOfLogicalProcessors FROM Win32_Processor");
                foreach (ManagementObject o in p.Get())
                {
                    cores += Convert.ToInt32(o["NumberOfCores"] ?? 0);
                    threads += Convert.ToInt32(o["NumberOfLogicalProcessors"] ?? 0);
                }
                if (cores > 0) _cores = cores;
                if (threads > 0) _threads = threads;
            });
            Try(() =>
            {
                if (GetPhysicallyInstalledSystemMemory(out ulong kb) && kb > 0) _installed = kb * 1024;
            });
        }

        /// <summary>The share of the time the CPU was busy since the last call (GetSystemTimes); null on the first call.</summary>
        private double? CpuLoadSinceLast()
        {
            if (!GetSystemTimes(out long idle, out long kernel, out long user)) return null;
            long busy = kernel + user - idle;   // kernel time includes the idle time
            long dIdle = idle - _lastIdle, dBusy = busy - _lastBusy;
            bool first = _lastIdle == 0 && _lastBusy == 0;
            _lastIdle = idle;
            _lastBusy = busy;
            if (first || dIdle + dBusy <= 0) return null;
            return (double)dBusy / (dIdle + dBusy);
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
                // 2329A: virtual machines' adapters are not how anyone reaches the PC
                if (StampRows.IsVirtualAdapter(n.Name, n.Description)) continue;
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

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetPhysicallyInstalledSystemMemory(out ulong kilobytes);

        private const int SM_REMOTESESSION = 0x1000;

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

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
