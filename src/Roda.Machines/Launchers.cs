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
using System.Threading;
using System.Threading.Tasks;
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

        private static string EscapeWtArg(string arg) =>
            (arg ?? "").Replace(";", "\\;");

        private static string QuoteArg(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "\"\"";
            if (!arg.Any(c => char.IsWhiteSpace(c) || c == '"')) return arg;
            var sb = new StringBuilder();
            sb.Append('"');
            int backslashes = 0;
            foreach (char c in arg)
            {
                if (c == '\\') { backslashes++; }
                else if (c == '"') { sb.Append('\\', backslashes * 2 + 1).Append('"'); backslashes = 0; }
                else { if (backslashes > 0) { sb.Append('\\', backslashes); backslashes = 0; } sb.Append(c); }
            }
            if (backslashes > 0) sb.Append('\\', backslashes * 2);
            sb.Append('"');
            return sb.ToString();
        }

        /// <summary>Runs a console program in a new Windows Terminal tab titled <paramref name="title"/>, or in a
        /// console window of its own when Windows Terminal is missing.</summary>
        public static void Open(string title, string program, string arguments)
        {
            string wt = WindowsTerminal();
            if (wt != null)
            {
                string safeTitle = (title ?? "").Replace("\"", "'").Replace(";", ",");
                string safeArgs = EscapeWtArg(arguments);
                using var p = Process.Start(new ProcessStartInfo(wt, $"-w new new-tab --title \"{safeTitle}\" {QuoteArg(program)} {safeArgs}") { UseShellExecute = true });
            }
            else
            {
                using var p = Process.Start(new ProcessStartInfo(program, arguments) { UseShellExecute = true });
            }
        }

        /// <summary>Runs a console program with an explicit argument list, safely escaping Windows Terminal delimiters.</summary>
        public static void Open(string title, string program, params string[] args)
        {
            string joined = string.Join(" ", (args ?? Array.Empty<string>()).Select(QuoteArg));
            Open(title, program, joined);
        }

        /// <summary>Runs a program hidden and returns what it wrote (stdout), read with the given encoding.</summary>
        public static string Capture(string program, string arguments, Encoding encoding, int timeoutMs = 8000) =>
            CaptureCore(new ProcessStartInfo(program, arguments), encoding, timeoutMs);

        /// <summary>Runs a program hidden with an explicit argument list and returns stdout.</summary>
        public static string Capture(string program, IEnumerable<string> arguments, Encoding encoding, int timeoutMs = 8000)
        {
            var psi = new ProcessStartInfo(program);
            foreach (string a in arguments ?? Array.Empty<string>()) psi.ArgumentList.Add(a);
            return CaptureCore(psi, encoding, timeoutMs);
        }

        /// <summary>Runs a program hidden with an explicit argument list: null when it ends well, otherwise why not
        /// (what it wrote to stderr, or that it did not start or did not end in time).</summary>
        public static string RunForError(string program, IEnumerable<string> arguments, int timeoutMs)
        {
            var psi = new ProcessStartInfo(program);
            foreach (string a in arguments) psi.ArgumentList.Add(a);
            var (code, _, error) = RunCore(psi, Encoding.UTF8, timeoutMs);
            if (code == 0) return null;
            if (code == null) return error;
            return string.IsNullOrWhiteSpace(error) ? MachinesText.L("{0} ended with code {1}.", Path.GetFileName(program), code) : error.Trim();
        }

        /// <summary>Runs a program hidden, by its full path: whether it ended well, and all it wrote, its errors last. No output when it
        /// did not start or did not end in time (Timeout.Infinite waits as long as it takes). A cancel ends the program.</summary>
        public static async Task<(bool ok, string output)> RunAsync(string program, IEnumerable<string> args, int timeoutMs, CancellationToken cancel)
        {
            try
            {
                var psi = new ProcessStartInfo(program)
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    StandardOutputEncoding = Encoding.UTF8,
                    StandardErrorEncoding = Encoding.UTF8,
                    WorkingDirectory = Path.GetDirectoryName(program),
                };
                foreach (string a in args) psi.ArgumentList.Add(a);
                using var p = Process.Start(psi);
                if (p == null) return (false, null);
                var output = p.StandardOutput.ReadToEndAsync(cancel);
                var error = p.StandardError.ReadToEndAsync(cancel);
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancel);
                timeout.CancelAfter(timeoutMs);
                try { await p.WaitForExitAsync(timeout.Token).ConfigureAwait(false); }
                catch (OperationCanceledException)
                {
                    try { p.Kill(true); } catch (InvalidOperationException) { }
                    cancel.ThrowIfCancellationRequested();
                    return (false, null);
                }
                string text = await output.ConfigureAwait(false) + await error.ConfigureAwait(false);
                return (p.ExitCode == 0, text);
            }
            catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is IOException || e is InvalidOperationException)
            {
                return (false, null);
            }
        }

        /// <summary>A program's own words for why it failed: the last line it wrote.</summary>
        public static string LastLine(string output) =>
            (output ?? "").Split('\n').Select(l => l.Trim()).LastOrDefault(l => l.Length > 0) ?? MachinesText.L("it did not say why");

        private static string CaptureCore(ProcessStartInfo psi, Encoding encoding, int timeoutMs)
        {
            var (code, output, _) = RunCore(psi, encoding, timeoutMs);
            return code == null ? null : output;
        }

        // code is null when the program did not start or did not end in time; error then says which
        private static (int? code, string output, string error) RunCore(ProcessStartInfo psi, Encoding encoding, int timeoutMs)
        {
            try
            {
                psi.UseShellExecute = false;
                psi.CreateNoWindow = true;
                psi.RedirectStandardOutput = true;
                psi.RedirectStandardError = true;
                psi.StandardOutputEncoding = encoding;
                using var p = Process.Start(psi);
                if (p == null) return (null, null, MachinesText.L("{0} did not start.", Path.GetFileName(psi.FileName)));
                var output = p.StandardOutput.ReadToEndAsync();
                var error = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(timeoutMs))
                {
                    try { p.Kill(); } catch { }
                    return (null, null, MachinesText.L("{0} did not answer in time.", Path.GetFileName(psi.FileName)));
                }
                return (p.ExitCode, output.GetAwaiter().GetResult(), error.GetAwaiter().GetResult());
            }
            catch (Exception ex)
            {
                return (null, null, ex.Message);
            }
        }
    }

    public static class Wsl
    {
        public static string WslPath => Path.Combine(Environment.SystemDirectory, "wsl.exe");

        /// <summary>The distributions that run now, or null when WSL does not answer; the question starts none.</summary>
        public static List<string> RunningNames() =>
            Terminal.Capture(WslPath, "--list --running --quiet", Encoding.Unicode) is string text ? WslParse.Names(text) : null;

        /// <summary>The distributions, from the registry: no process starts, nothing wakes up.</summary>
        public static List<Machine> Distributions()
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
                    if (key.GetValue("State") is 3) continue;   // still being installed: WSL lists it from the start (LxssDistributionStateInstalling)
                    list.Add(new Machine
                    {
                        Id = "wsl:" + name.ToLowerInvariant(),
                        Kind = MachineKind.Wsl,
                        InternalName = name,
                        State = MachineState.Off,
                        Hidden = WslParse.BelongsToAnotherProgram(name),
                        WslVersion = key.GetValue("Version") is int version ? version : 0,
                    });
                }
            }
            catch
            {
                return list;
            }
            return list.OrderBy(m => m.InternalName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>The distributions with their state from "wsl --list --running --quiet". Reading only.</summary>
        public static List<Machine> ReadMachines()
        {
            List<Machine> list = Distributions();
            if (list.Count > 0 && File.Exists(WslPath))
            {
                // wsl.exe writes UTF-16 unless WSL_UTF8 is set
                var running = WslParse.Names(Terminal.Capture(WslPath, "--list --running --quiet", Encoding.Unicode));
                foreach (var m in list)
                {
                    if (!running.Contains(m.InternalName, StringComparer.OrdinalIgnoreCase)) continue;
                    m.State = MachineState.Running;
                    // like the containers' reading, a command in a distribution that was running a moment ago; WSL 1 has no machine of its own
                    if (m.WslVersion == 2 && !m.Hidden
                        && WslParse.RunningFor(Terminal.Capture(WslPath, new[] { "-d", m.InternalName, "-e", "cat", "/proc/uptime", "/proc/1/stat" }, Encoding.UTF8, 4000)) is TimeSpan ran)
                        m.Started = DateTime.Now - ran;
                }
            }
            return list;
        }

        /// <summary>WSL's Connect: Windows Terminal with the distribution, in its home folder. Starts it if stopped.</summary>
        public static void Connect(Machine m) =>
            Terminal.Open(m.DisplayName, "wsl.exe", "-d", m.InternalName, "--cd", "~");

        /// <summary>Stops one distribution ("wsl --terminate"); the others keep running.</summary>
        public static void Stop(Machine m) =>
            Terminal.Capture(WslPath, new[] { "--terminate", m.InternalName }, Encoding.Unicode, 20000);

        /// <summary>Its files in Explorer (\\wsl.localhost\name).</summary>
        public static void OpenFiles(Machine m)
        {
            if (string.IsNullOrWhiteSpace(m?.InternalName) || m.InternalName.IndexOfAny(new[] { '\\', '/', ':' }) >= 0) return;
            using var p = Process.Start(new ProcessStartInfo(@"\\wsl.localhost\" + m.InternalName) { UseShellExecute = true });
        }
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

        public static void Connect(string id)
        {
            var psi = new ProcessStartInfo(WsbPath) { UseShellExecute = false, CreateNoWindow = true };
            psi.ArgumentList.Add("connect");
            psi.ArgumentList.Add("--id");
            psi.ArgumentList.Add(id);
            using var p = Process.Start(psi);
        }

        public static void Stop(string id) => Terminal.Capture(WsbPath, new[] { "stop", "--id", id }, Encoding.UTF8, 60000);
    }

    public static class Remote
    {
        public static string MstscPath => Path.Combine(Environment.SystemDirectory, "mstsc.exe");

        /// <summary>Windows' own PowerShell by full path, so a powershell.exe in another folder is never started, least of all elevated (card 3414).</summary>
        public static string PowerShellPath => Path.Combine(Environment.SystemDirectory, "WindowsPowerShell", "v1.0", "powershell.exe");

        /// <summary>Where Roda keeps its own .rdp files (2114A); set by the host (beside machines.json).</summary>
        public static string RdpFolder { get; set; }

        /// <summary>2934B: what every outgoing Remote Desktop entry uses unless it was opened from an .rdp file of its
        /// own; set by the host from the saved list.</summary>
        public static RdpDefaults Defaults { get; set; }

        /// <summary>1810C step 1: Windows' own Remote Desktop Connection. An .rdp file in Documents it came from is
        /// opened as it is; otherwise Roda's own .rdp file for the computer (2114A: address and user name from Roda's
        /// list, no password; the rest is whatever Remote Desktop Connection saved there).</summary>
        private static string SafeRdpSubfolder(string id)
        {
            if (string.IsNullOrEmpty(RdpFolder) || string.IsNullOrWhiteSpace(id)) return null;
            if (id.IndexOfAny(new[] { '\\', '/', ':', '*', '?' }) >= 0 || id == "." || id == "..") return null;
            string root = Path.GetFullPath(RdpFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar) + Path.DirectorySeparatorChar;
            string full = Path.GetFullPath(Path.Combine(RdpFolder, id));
            if (!full.StartsWith(root, StringComparison.OrdinalIgnoreCase)) return null;
            return full;
        }

        /// <summary><paramref name="onClosed"/> runs when mstsc ends (or at once when it did not start): the caller's SSH tunnel is closed there (card 3442).</summary>
        public static void ConnectRdp(RemoteComputer pc, RemoteGateway gateway = null, string addressOverride = null, Action onClosed = null)
        {
            var psi = new ProcessStartInfo(MstscPath) { UseShellExecute = false };
            if (string.IsNullOrEmpty(addressOverride) && !string.IsNullOrWhiteSpace(pc.RdpFile) && File.Exists(pc.RdpFile))
                psi.ArgumentList.Add(pc.RdpFile);
            else if (!string.IsNullOrEmpty(RdpFolder))
                psi.ArgumentList.Add(WriteOwnRdpFile(pc, gateway, addressOverride));
            else
                psi.ArgumentList.Add("/v:" + (addressOverride ?? pc.Address));
            Process p = null;
            try
            {
                p = Process.Start(psi);
                if (p == null) { onClosed?.Invoke(); return; }
                p.EnableRaisingEvents = true;
                p.Exited += (s, e) => { p.Dispose(); onClosed?.Invoke(); };
            }
            catch
            {
                p?.Dispose();
                onClosed?.Invoke();
                throw;
            }
        }

        /// <summary>Writes Roda's own .rdp file for a computer and returns its path. 10 Dec 2026: a folder per computer
        /// (its id), the file named after the computer, because Remote Desktop Connection shows the file's name in its
        /// title and on the taskbar ("ba042b8ada114..." before). The file under an earlier name (the computer was
        /// renamed), or the old "&lt;id&gt;.rdp" beside the folders, gives its settings and goes.</summary>
        public static string WriteOwnRdpFile(RemoteComputer pc, RemoteGateway gateway = null, string addressOverride = null)
        {
            string folder = SafeRdpSubfolder(pc?.Id)
                ?? throw new ArgumentException("Invalid remote computer identifier.", nameof(pc));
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
                RemoteParse.RdpFileText(existing, addressOverride ?? pc.Address, pc.User, pc.Devices, pc.Screens, gateway, Defaults),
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
                string folder = SafeRdpSubfolder(pc?.Id);
                if (folder == null) return;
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
                if (m.Remote == null || !m.IsRemoteComputer) continue;
                var hit = m.Kind == MachineKind.Ssh
                    ? ssh.FirstOrDefault(p => RemoteParse.SshCommandLineMatches(p.commandLine, m.Remote))
                    : mstsc.FirstOrDefault(p => RemoteParse.RdpCommandLineMatches(p.commandLine, m.Remote, RdpFolder));
                if (hit.pid == 0) continue;
                m.ConnectionProcessId = hit.pid;
                m.State = MachineState.Running;
            }
        }

        /// <summary>The same for the computers on the tailnet that are not saved by hand (23 Dec 2026): a window that no saved
        /// computer has, told by the address on its command line or in the .rdp file it was given.</summary>
        public static void MarkOpenPeers(IReadOnlyList<TailscalePeer> peers, IEnumerable<Machine> saved)
        {
            if (peers == null) return;
            foreach (var p in peers) p.OpenConnection = null;
            if (peers.Count == 0) return;
            var taken = saved.Where(m => m.IsConnected).Select(m => m.ConnectionProcessId).ToHashSet();
            void Mark(string process, MachineKind kind, Func<string, string> addressOf)
            {
                foreach (var (pid, commandLine) in Running(process).Where(p => !taken.Contains(p.pid)))
                {
                    string address = addressOf(commandLine);
                    var peer = address == null ? null : peers.FirstOrDefault(p => p.OpenConnection == null && p.Matches(address));
                    if (peer == null) continue;
                    peer.OpenConnection = new Machine
                    {
                        Id = "peer:" + peer.HostName, Kind = kind, InternalName = peer.HostName, State = MachineState.Running, ConnectionProcessId = pid,
                        Remote = new RemoteComputer { Protocol = kind == MachineKind.Rdp ? "rdp" : "ssh", Name = peer.HostName, Address = peer.Address },
                    };
                }
            }
            Mark("mstsc", MachineKind.Rdp, c => RemoteParse.RdpAddress(c, ReadRdp));
            Mark("ssh", MachineKind.Ssh, RemoteParse.SshHost);
        }

        private static string ReadRdp(string file)
        {
            try { return new FileInfo(file).Length < 1 << 20 ? File.ReadAllText(file) : null; }
            catch { return null; }
        }

        /// <summary>When the windows of the open connections were opened.</summary>
        public static void NoteSince(IEnumerable<Machine> connected)
        {
            foreach (var m in connected.Where(m => m != null && m.ConnectionProcessId != 0))
            {
                try
                {
                    using var p = Process.GetProcessById(m.ConnectionProcessId);
                    m.ConnectedSince = p.StartTime;
                }
                catch
                {
                    m.ConnectedSince = null;   // it has just ended, or Windows does not tell
                }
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

        /// <summary>The id of the process that started this one; 0 when it cannot be read.</summary>
        public static int ParentOf(int pid) => NativeMethods.ParentOf(pid);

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

        internal static bool IsSafeSshToken(string token) =>
            !string.IsNullOrWhiteSpace(token)
            && token[0] != '-'
            && !token.Any(c => char.IsWhiteSpace(c) || char.IsControl(c) || c == ';' || c == '"' || c == '\'');

        /// <summary>1811B, 2567A: Windows' own ssh in Windows Terminal, with optional -J jump host.</summary>
        public static void ConnectSsh(RemoteComputer pc, RemoteGateway jump = null)
        {
            if (pc == null) return;
            var args = new List<string>();
            if (jump != null && jump.IsSshJump && !string.IsNullOrWhiteSpace(jump.Host))
            {
                string spec = SshTunnel.FormatJumpSpec(jump);
                if (!IsSafeSshToken(spec)) return;
                args.Add("-J");
                args.Add(spec);
            }
            if (!string.IsNullOrWhiteSpace(pc.SshAlias))
            {
                if (!IsSafeSshToken(pc.SshAlias)) return;
                args.Add("--");
                args.Add(pc.SshAlias);
            }
            else
            {
                string addr = (pc.Address ?? "").Trim();
                if (!IsSafeSshToken(addr)) return;
                if (pc.Port > 0 && pc.Port != 22 && pc.Port <= 65535)
                {
                    args.Add("-p");
                    args.Add(pc.Port.ToString());
                }
                string dest = addr;
                if (!string.IsNullOrWhiteSpace(pc.User))
                {
                    string user = pc.User.Trim();
                    if (!IsSafeSshToken(user)) return;
                    dest = user + "@" + addr;
                }
                args.Add("--");
                args.Add(dest);
            }
            Terminal.Open(string.IsNullOrWhiteSpace(pc.Name) ? pc.Address : pc.Name, "ssh.exe", args.ToArray());
        }

        /// <summary>2576A: queries signed-in sessions on <paramref name="host"/> via Windows' <c>qwinsta.exe</c>.</summary>
        public static List<(int Id, string UserName, string SessionName, string State)> QueryShadowSessions(string host)
        {
            var (bare, _) = QuadrumLauncher.ParseHostPort(host, 0, 3389);
            if (string.IsNullOrWhiteSpace(bare) || !IsSafeSshToken(bare))
                return new List<(int, string, string, string)>();
            string qwinsta = Path.Combine(Environment.SystemDirectory, "qwinsta.exe");
            if (!File.Exists(qwinsta)) return new List<(int, string, string, string)>();
            string output = Terminal.Capture(qwinsta, new[] { "/server:" + bare }, Encoding.UTF8, 6000);
            return RemoteParse.ParseQwinstaSessions(output);
        }

        /// <summary>2576A: opens Windows' Remote Desktop shadow mode (<c>mstsc.exe /shadow</c>) to help the signed-in
        /// user. Always prompts the remote user for consent (never <c>/noConsentPrompt</c>).</summary>
        public static void ShadowRdp(RemoteComputer pc, int sessionId, bool control)
        {
            if (pc == null || string.IsNullOrWhiteSpace(pc.Address)) return;
            var psi = new ProcessStartInfo(MstscPath) { UseShellExecute = false };
            psi.ArgumentList.Add("/v:" + pc.Address.Trim());
            psi.ArgumentList.Add("/shadow:" + sessionId);
            if (control) psi.ArgumentList.Add("/control");
            psi.ArgumentList.Add("/prompt");
            using var p = Process.Start(psi);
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

        public static int ParentOf(int pid)
        {
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return 0;
            // PROCESS_BASIC_INFORMATION: six pointer-sized fields, the parent's id the last
            IntPtr buf = Marshal.AllocHGlobal(6 * IntPtr.Size);
            try
            {
                if (NtQueryInformationProcess(h, 0, buf, 6 * IntPtr.Size, out _) != 0) return 0;
                return (int)Marshal.ReadIntPtr(buf, 5 * IntPtr.Size);
            }
            finally
            {
                Marshal.FreeHGlobal(buf);
                CloseHandle(h);
            }
        }
    }
}
