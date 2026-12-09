// Roda addition (7 Dec 2026, 1810C, 1811B, 1943A, WSL's Connect). Licensed under the Apache License 2.0.
// Opens Windows' own programs: Windows Terminal (wt.exe) with wsl.exe or ssh.exe, Remote Desktop Connection
// (mstsc.exe) and Windows Sandbox (wsb.exe). Roda shows no passwords and stores none.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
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
        public static void ConnectRdp(RemoteComputer pc)
        {
            if (!string.IsNullOrWhiteSpace(pc.RdpFile) && File.Exists(pc.RdpFile))
            {
                Process.Start(new ProcessStartInfo(MstscPath, "\"" + pc.RdpFile + "\"") { UseShellExecute = true });
                return;
            }
            if (!string.IsNullOrEmpty(RdpFolder))
            {
                Directory.CreateDirectory(RdpFolder);
                string file = Path.Combine(RdpFolder, pc.Id + ".rdp");
                string existing = File.Exists(file) ? File.ReadAllText(file) : null;
                // mstsc writes its .rdp files as UTF-16; reading takes either, writing keeps UTF-16
                File.WriteAllText(file, RemoteParse.RdpFileText(existing, pc.Address, pc.User), Encoding.Unicode);
                Process.Start(new ProcessStartInfo(MstscPath, "\"" + file + "\"") { UseShellExecute = true });
                return;
            }
            Process.Start(new ProcessStartInfo(MstscPath, "/v:" + pc.Address) { UseShellExecute = true });
        }

        /// <summary>Roda's own .rdp file goes with the computer when it is removed from the list.</summary>
        public static void ForgetRdpFile(RemoteComputer pc)
        {
            try
            {
                if (string.IsNullOrEmpty(RdpFolder)) return;
                string file = Path.Combine(RdpFolder, pc.Id + ".rdp");
                if (File.Exists(file)) File.Delete(file);
            }
            catch
            {
            }
        }

        /// <summary>1811B: Windows' own ssh in Windows Terminal.</summary>
        public static void ConnectSsh(RemoteComputer pc) =>
            Terminal.Open(string.IsNullOrWhiteSpace(pc.Name) ? pc.Address : pc.Name, "ssh.exe", RemoteParse.SshTarget(pc));

        public static void Connect(RemoteComputer pc)
        {
            if (pc.Kind == MachineKind.Ssh) ConnectSsh(pc);
            else ConnectRdp(pc);
        }
    }
}
