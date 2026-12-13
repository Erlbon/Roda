// Roda addition (7 Dec 2026, 1810C, 1811B, 1943A, WSL's Connect). Licensed under the Apache License 2.0.
// Opens Windows' own programs: Windows Terminal (wt.exe) with wsl.exe or ssh.exe, Remote Desktop Connection
// (mstsc.exe) and Windows Sandbox (wsb.exe). Roda shows no passwords and stores none.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Roda.Machines
{
    public static class Terminal
    {
        /// <summary>wt.exe (an app execution alias in WindowsApps), or null when Windows Terminal is not there.</summary>
        public static string WindowsTerminal()
        {
            string alias = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Microsoft", "WindowsApps", "wt.exe");
            return File.Exists(alias) ? alias : null;
        }

        /// <summary>Runs a console program in a new Windows Terminal tab titled <paramref name="title"/>, or in a
        /// console window of its own when Windows Terminal is missing.</summary>
        public static void Open(string title, string program, string arguments)
        {
            string wt = WindowsTerminal();
            if (wt != null)
            {
                string safeTitle = (title ?? "").Replace("\"", "'").Replace(";", ",");
                Process.Start(new ProcessStartInfo(wt, $"-w new new-tab --title \"{safeTitle}\" {program} {arguments}") { UseShellExecute = true });
            }
            else
            {
                Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = true });
            }
        }

        /// <summary>Runs a program hidden and returns what it wrote (stdout), read with the given encoding.</summary>
        public static string Capture(string program, string arguments, Encoding encoding, int timeoutMs = 8000)
        {
            try
            {
                using var p = Process.Start(new ProcessStartInfo(program, arguments)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = encoding,
                });
                var output = p.StandardOutput.ReadToEndAsync();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    return null;
                }
                return output.Result;
            }
            catch
            {
                return null;
            }
        }
    }

    public static class Wsl
    {
        public static string WslPath => Path.Combine(Environment.SystemDirectory, "wsl.exe");

        /// <summary>The distributions, from the registry (no process starts, nothing wakes up), with their state from
        /// "wsl --list --running --quiet". Reading only.</summary>
        public static List<Machine> ReadMachines()
        {
            var list = new List<Machine>();
            try
            {
                using var lxss = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Lxss");
                if (lxss == null) return list;
                foreach (var sub in lxss.GetSubKeyNames())
                {
                    using var key = lxss.OpenSubKey(sub);
                    string name = key?.GetValue("DistributionName") as string;
                    if (string.IsNullOrWhiteSpace(name)) continue;
                    list.Add(new Machine
                    {
                        Id = "wsl:" + name.ToLowerInvariant(),
                        Kind = MachineKind.Wsl,
                        InternalName = name,
                        State = MachineState.Off,
                        Hidden = WslParse.BelongsToAnotherProgram(name),
                    });
                }
            }
            catch
            {
                return list;
            }

            if (list.Count > 0 && File.Exists(WslPath))
            {
                // wsl.exe writes UTF-16 unless WSL_UTF8 is set
                var running = WslParse.Names(Terminal.Capture(WslPath, "--list --running --quiet", Encoding.Unicode));
                foreach (var m in list)
                {
                    if (running.Contains(m.InternalName, StringComparer.OrdinalIgnoreCase)) m.State = MachineState.Running;
                }
            }
            return list.OrderBy(m => m.InternalName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>WSL's Connect: Windows Terminal with the distribution, in its home folder. Starts it if stopped.</summary>
        public static void Connect(Machine m) =>
            Terminal.Open(m.DisplayName, "wsl.exe", $"-d {m.InternalName} --cd ~");

        /// <summary>Stops one distribution ("wsl --terminate"); the others keep running.</summary>
        public static void Stop(Machine m) =>
            Terminal.Capture(WslPath, $"--terminate {m.InternalName}", Encoding.Unicode, 20000);

        /// <summary>Its files in Explorer (\\wsl.localhost\name).</summary>
        public static void OpenFiles(Machine m) =>
            Process.Start(new ProcessStartInfo(@"\\wsl.localhost\" + m.InternalName) { UseShellExecute = true });
    }

    /// <summary>1943A: Windows Sandbox through wsb.exe (Windows 11 24H2 and later), shown only when the feature is on.</summary>
    public static class Sandbox
    {
        public static string WsbPath => Path.Combine(Environment.SystemDirectory, "wsb.exe");
        public static string SandboxExe => Path.Combine(Environment.SystemDirectory, "WindowsSandbox.exe");

        /// <summary>The feature is on when Windows Sandbox's own program is there, and wsb with it.</summary>
        public static bool IsAvailable() => File.Exists(SandboxExe) && File.Exists(WsbPath);

        public static Machine Read()
        {
            var ids = SandboxParse.Ids(Terminal.Capture(WsbPath, "list", Encoding.UTF8));
            return new Machine
            {
                Id = "sandbox",
                Kind = MachineKind.Sandbox,
                InternalName = "Windows Sandbox",
                State = ids.Count > 0 ? MachineState.Running : MachineState.Off,
                Engine = null,   // its line names itself; not counted as an engine for the 1947A tags
            };
        }

        public static List<string> RunningIds() => SandboxParse.Ids(Terminal.Capture(WsbPath, "list", Encoding.UTF8));

        /// <summary>Starts a sandbox and returns its id (null on failure).</summary>
        public static string Start() => SandboxParse.Ids(Terminal.Capture(WsbPath, "start", Encoding.UTF8, 120000)).FirstOrDefault();

        public static void Connect(string id) =>
            Process.Start(new ProcessStartInfo(WsbPath, $"connect --id {id}") { UseShellExecute = false, CreateNoWindow = true });

        public static void Stop(string id) => Terminal.Capture(WsbPath, $"stop --id {id}", Encoding.UTF8, 60000);
    }

    public static class Remote
    {
        public static string MstscPath => Path.Combine(Environment.SystemDirectory, "mstsc.exe");

        /// <summary>Where Roda keeps its own .rdp files (2114A); set by the host (beside machines.json).</summary>
        public static string RdpFolder { get; set; }

        /// <summary>1810C step 1: Windows' own Remote Desktop Connection. An .rdp file in Documents it came from is
        /// opened as it is; otherwise Roda's own .rdp file for the computer (2114A: address and user name from Roda's
        /// list, no password; the rest is whatever Remote Desktop Connection saved there).</summary>
        public static void ConnectRdp(RemoteComputer pc, RemoteGateway gateway = null, string addressOverride = null)
        {
            if (string.IsNullOrEmpty(addressOverride) && !string.IsNullOrWhiteSpace(pc.RdpFile) && File.Exists(pc.RdpFile))
            {
                Process.Start(new ProcessStartInfo(MstscPath, "\"" + pc.RdpFile + "\"") { UseShellExecute = true });
                return;
            }
            if (!string.IsNullOrEmpty(RdpFolder))
            {
                string file = WriteOwnRdpFile(pc, gateway, addressOverride);
                Process.Start(new ProcessStartInfo(MstscPath, "\"" + file + "\"") { UseShellExecute = true });
                return;
            }
            Process.Start(new ProcessStartInfo(MstscPath, "/v:" + (addressOverride ?? pc.Address)) { UseShellExecute = true });
        }

        /// <summary>Writes Roda's own .rdp file for a computer and returns its path. 10 Dec 2026: a folder per computer
        /// (its id), the file named after the computer, because Remote Desktop Connection shows the file's name in its
        /// title and on the taskbar ("ba042b8ada114..." before). The file under an earlier name (the computer was
        /// renamed), or the old "&lt;id&gt;.rdp" beside the folders, gives its settings and goes.</summary>
        public static string WriteOwnRdpFile(RemoteComputer pc, RemoteGateway gateway = null, string addressOverride = null)
        {
            string folder = Path.Combine(RdpFolder, pc.Id);
            Directory.CreateDirectory(folder);
            string file = Path.Combine(folder, RemoteParse.RdpFileName(pc));
            var older = new List<string>();
            string existing = File.Exists(file) ? File.ReadAllText(file) : null;
            foreach (var other in Directory.GetFiles(folder, "*.rdp").Append(Path.Combine(RdpFolder, pc.Id + ".rdp")))
            {
                if (string.Equals(other, file, StringComparison.OrdinalIgnoreCase) || !File.Exists(other)) continue;
                existing ??= File.ReadAllText(other);
                older.Add(other);
            }
            // mstsc writes its .rdp files as UTF-16; reading takes either, writing keeps UTF-16
            File.WriteAllText(
                file,
                RemoteParse.RdpFileText(existing, addressOverride ?? pc.Address, pc.User, pc.Devices, pc.Screens, gateway),
                Encoding.Unicode);
            foreach (var other in older)
            {
                try { File.Delete(other); } catch { }
            }
            return file;
        }

        /// <summary>Roda's own .rdp file goes with the computer when it is removed from the list.</summary>
        public static void ForgetRdpFile(RemoteComputer pc)
        {
            try
            {
                if (string.IsNullOrEmpty(RdpFolder) || string.IsNullOrWhiteSpace(pc?.Id)) return;
                string folder = Path.Combine(RdpFolder, pc.Id);
                if (Directory.Exists(folder)) Directory.Delete(folder, true);
                string old = Path.Combine(RdpFolder, pc.Id + ".rdp");
                if (File.Exists(old)) File.Delete(old);
            }
            catch
            {
            }
        }

        // ---- open connections (10 Dec 2026: the menu shows which computers have a window open) ----

        /// <summary>Marks each remote computer that has a Remote Desktop Connection (mstsc) or ssh process connected to
        /// it on this PC: state Running and <see cref="Machine.ConnectionProcessId"/>. Reads only the command lines of
        /// this PC's own mstsc.exe and ssh.exe; the remote computer is never contacted.</summary>
        public static void MarkOpenConnections(IList<Machine> remote)
        {
            if (remote == null || remote.Count == 0) return;
            List<(int pid, string commandLine)> mstsc = remote.Any(m => m.Kind == MachineKind.Rdp) ? Running("mstsc") : new List<(int, string)>();
            List<(int pid, string commandLine)> ssh = remote.Any(m => m.Kind == MachineKind.Ssh) ? Running("ssh") : new List<(int, string)>();
            foreach (var m in remote)
            {
                if (m.Remote == null) continue;
                var hit = m.Kind == MachineKind.Ssh
                    ? ssh.FirstOrDefault(p => RemoteParse.SshCommandLineMatches(p.commandLine, m.Remote))
                    : mstsc.FirstOrDefault(p => RemoteParse.RdpCommandLineMatches(p.commandLine, m.Remote, RdpFolder));
                if (hit.pid == 0) continue;
                m.ConnectionProcessId = hit.pid;
                m.State = MachineState.Running;
            }
        }

        /// <summary>Brings an open Remote Desktop window to the front (restored if minimised). False when there is no
        /// window to show (an SSH session sits in a Windows Terminal tab, which Roda cannot pick out).</summary>
        public static bool ShowConnection(Machine m)
        {
            if (m == null || m.ConnectionProcessId == 0 || m.Kind != MachineKind.Rdp) return false;
            try
            {
                using var p = Process.GetProcessById(m.ConnectionProcessId);
                if (!string.Equals(p.ProcessName, "mstsc", StringComparison.OrdinalIgnoreCase)) return false;
                IntPtr hwnd = p.MainWindowHandle;
                if (hwnd == IntPtr.Zero) return false;
                if (NativeMethods.IsIconic(hwnd)) NativeMethods.ShowWindow(hwnd, NativeMethods.SW_RESTORE);
                return NativeMethods.SetForegroundWindow(hwnd);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>A process's command line, or null when it cannot be read.</summary>
        public static string CommandLineOf(int pid) => NativeMethods.CommandLineOf(pid);

        private static List<(int pid, string commandLine)> Running(string processName)
        {
            var list = new List<(int, string)>();
            Process[] found;
            try { found = Process.GetProcessesByName(processName); } catch { return list; }
            foreach (var p in found)
            {
                using (p)
                {
                    string cmd = NativeMethods.CommandLineOf(p.Id);
                    if (!string.IsNullOrEmpty(cmd)) list.Add((p.Id, cmd));
                }
            }
            return list;
        }

        /// <summary>1811B, 2567A: Windows' own ssh in Windows Terminal, with optional -J jump host.</summary>
        public static void ConnectSsh(RemoteComputer pc, RemoteGateway jump = null) =>
            Terminal.Open(string.IsNullOrWhiteSpace(pc.Name) ? pc.Address : pc.Name, "ssh.exe", RemoteParse.SshTarget(pc, jump));

        public static void Connect(RemoteComputer pc, RemoteGateway gateway = null)
        {
            if (pc.Kind == MachineKind.Ssh) ConnectSsh(pc, gateway);
            else ConnectRdp(pc, gateway);
        }
    }

    internal static class NativeMethods
    {
        public const int SW_RESTORE = 9;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const int ProcessCommandLineInformation = 60;   // Windows 8.1 and later

        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] public static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("ntdll.dll")] private static extern int NtQueryInformationProcess(IntPtr process, int infoClass, IntPtr info, int length, out int returnLength);

        /// <summary>Another process's command line (null when it cannot be read, for example an elevated one).</summary>
        public static string CommandLineOf(int pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                NtQueryInformationProcess(h, ProcessCommandLineInformation, IntPtr.Zero, 0, out int need);
                if (need <= 0 || need > 1 << 20) need = 8192;
                IntPtr buf = Marshal.AllocHGlobal(need);
                try
                {
                    if (NtQueryInformationProcess(h, ProcessCommandLineInformation, buf, need, out _) != 0) return null;
                    // UNICODE_STRING: Length (bytes), MaximumLength, then the pointer at IntPtr.Size
                    int bytes = (ushort)Marshal.ReadInt16(buf);
                    IntPtr text = Marshal.ReadIntPtr(buf, IntPtr.Size);
                    return text == IntPtr.Zero ? null : Marshal.PtrToStringUni(text, bytes / 2);
                }
                finally
                {
                    Marshal.FreeHGlobal(buf);
                }
            }
            catch
            {
                return null;
            }
            finally
            {
                CloseHandle(h);
            }
        }
    }
}
