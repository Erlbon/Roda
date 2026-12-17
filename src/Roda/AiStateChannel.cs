// Roda addition (new file, 7 Dec 2026, 1977A). Licensed under the Apache License 2.0.
// "Roda.exe /ai-state <session|-> <working|waiting|done|ended> [client=<id>] [name=<text>] [cwd=<folder>]": an AI
// client's hook reports its session's state to the running Roda. The format is in docs/ai-client-profiles.md.
// A pipe of its own, which takes only these messages: not the control channel (1804A), and on without Developer tools.
// Only this Windows user in this Windows session can open it (PipeOptions.CurrentUserOnly, the session id in the name).
// One line of JSON in, nothing back. The command never fails a hook: with no Roda running it ends quietly with 0.
// "Waiting for you" is also an action-centre alert, taken away when the session moves on. Never in RodaPE.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Roda.Ai;

namespace Roda
{
    internal static class AiStateChannel
    {
        internal static string PipeName => "Roda.AiState." + Process.GetCurrentProcess().SessionId;
        private const int MaxLine = 8192;
        private static readonly TimeSpan ReadLimit = TimeSpan.FromSeconds(5);

        // ---- the client half: Roda.exe /ai-state ... ----

        /// <summary>True when the command line is /ai-state. exitCode: 0 sent, or no Roda running (quiet, so a hook
        /// never fails); 1 the words are not a state message (the usage is printed).</summary>
        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            // Git Bash (MSYS), which Claude Code runs hooks in, turns "/ai-state" into "C:/Program Files/Git/ai-state":
            // that still counts, so a hook can never start a whole Roda by mistake (found 7 Dec 2026). The profiles
            // write "--ai-state", which every shell leaves alone.
            int at = Array.FindIndex(args, a => a.TrimStart('/', '-').Equals("ai-state", StringComparison.OrdinalIgnoreCase)
                || (a.Length > 9 && a.EndsWith("/ai-state", StringComparison.OrdinalIgnoreCase) && a.Contains(':')));
            if (at < 0) return false;

            AiStateMessage m;
            try
            {
                m = AiStateMessage.FromArgs(args.Skip(at + 1).ToArray(), ReadStdin);
            }
            catch (FormatException ex)
            {
                AttachConsole(ATTACH_PARENT_PROCESS);
                try { Console.Error.WriteLine(ex.Message); Console.Error.Flush(); } catch { }
                exitCode = 1;
                return true;
            }

            // no Roda listening: end at once (a hook runs after every tool; it must not wait for a pipe that is not there)
            if (!PipeExists())
            {
                Thread.Sleep(60);   // Roda may be between two connections: look once more
                if (!PipeExists()) return true;
            }

            (m.Hwnd, m.Pid) = FindSessionWindow();
            try
            {
                using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.Out, PipeOptions.CurrentUserOnly);
                pipe.Connect(1500);
                var w = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
                w.WriteLine(m.ToJson());
                pipe.WaitForPipeDrain();
            }
            catch (Exception ex) when (ex is TimeoutException || ex is IOException || ex is UnauthorizedAccessException) { }
            return true;
        }

        /// <summary>Whether Roda's pipe is there, without opening a connection (File.Exists on a pipe connects, and
        /// would use up a listening pipe with an empty message).</summary>
        private static bool PipeExists()
        {
            if (WaitNamedPipe(@"\\.\pipe\" + PipeName, 1)) return true;
            return Marshal.GetLastWin32Error() != ERROR_FILE_NOT_FOUND;   // busy: it is there
        }

        private const int ERROR_FILE_NOT_FOUND = 2;
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "WaitNamedPipeW")]
        private static extern bool WaitNamedPipe(string name, uint timeoutMs);

        private static string ReadStdin()
        {
            if (!Console.IsInputRedirected) return null;   // never wait on a keyboard
            var buffer = new char[64 * 1024];
            int n = Console.In.ReadBlock(buffer, 0, buffer.Length);
            return new string(buffer, 0, n);
        }

        /// <summary>The window the session runs in. Up the line of parent processes, for each one: its console window
        /// when that is a visible one (a classic console), the window that owns it when it is a pseudo console (a
        /// Windows Terminal tab; SessionWindowRule), else a visible top-level window with a title that it owns (Windows
        /// Terminal, the Claude app, an editor). Explorer and Roda itself are skipped. Each parent's console is asked,
        /// not only the first one's: Claude Code runs its hooks with a hidden console of their own, so the terminal's
        /// console is the one of claude.exe further up (found 7 Dec 2026 with real hooks in Windows Terminal).</summary>
        private static (long hwnd, int pid) FindSessionWindow()
        {
            try
            {
                Dictionary<int, int> parents = ParentTable();
                var windows = TopWindowsByProcess();
                int pid = Environment.ProcessId;
                var seen = new HashSet<int>();
                int me = pid;
                while (parents.TryGetValue(pid, out int parent) && parent > 4 && seen.Add(parent))
                {
                    pid = parent;
                    IntPtr chosen = ConsoleWindowOf(pid);
                    if (chosen != IntPtr.Zero)
                    {
                        GetWindowThreadProcessId(chosen, out uint cpid);
                        return (chosen.ToInt64(), (int)cpid);
                    }
                    if (windows.TryGetValue(pid, out IntPtr hwnd) && !IsSkipped(pid, me)) return (hwnd.ToInt64(), pid);
                }
            }
            catch { }
            return (0, 0);
        }

        /// <summary>The window to record for a process's console, or zero when it has none worth recording.</summary>
        private static IntPtr ConsoleWindowOf(int pid)
        {
            if (!AttachConsole(pid)) return IntPtr.Zero;
            IntPtr console = GetConsoleWindow();
            FreeConsole();
            if (console == IntPtr.Zero) return IntPtr.Zero;
            var cls = new StringBuilder(64);
            GetClassName(console, cls, cls.Capacity);
            IntPtr owner = GetAncestor(console, GA_ROOTOWNER);
            bool hasOwner = owner != IntPtr.Zero && owner != console;
            return SessionWindowRule.Choose(cls.ToString(), IsWindowVisible(console), hasOwner, hasOwner && IsWindowVisible(owner)) switch
            {
                ConsoleChoice.Console => console,
                ConsoleChoice.Owner => owner,
                _ => IntPtr.Zero,
            };
        }

        private static bool IsSkipped(int pid, int me)
        {
            try
            {
                using var p = Process.GetProcessById(pid);
                string name = p.ProcessName;
                return name.Equals("explorer", StringComparison.OrdinalIgnoreCase)
                    || name.Equals("Roda", StringComparison.OrdinalIgnoreCase);
            }
            catch { return true; }
        }

        private static Dictionary<int, int> ParentTable()
        {
            var table = new Dictionary<int, int>();
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap == INVALID_HANDLE_VALUE) return table;
            try
            {
                var e = new PROCESSENTRY32 { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32>() };
                if (Process32First(snap, ref e))
                    do { table[(int)e.th32ProcessID] = (int)e.th32ParentProcessID; } while (Process32Next(snap, ref e));
            }
            finally { CloseHandle(snap); }
            return table;
        }

        /// <summary>The first visible, unowned top-level window with a title of each process.</summary>
        private static Dictionary<int, IntPtr> TopWindowsByProcess()
        {
            var map = new Dictionary<int, IntPtr>();
            EnumWindows((h, _) =>
            {
                if (IsWindowVisible(h) && GetWindow(h, GW_OWNER) == IntPtr.Zero && GetWindowTextLength(h) > 0)
                {
                    GetWindowThreadProcessId(h, out uint pid);
                    if (!map.ContainsKey((int)pid)) map[(int)pid] = h;
                }
                return true;
            }, IntPtr.Zero);
            return map;
        }

        // ---- the server half, inside the running Roda ----

        private static Thread _thread;
        private static Timer _sweep;
        private static readonly Dictionary<string, Guid> _waitingAlerts = new Dictionary<string, Guid>();

        /// <summary>Starts listening. dispatch runs an action on Roda's window thread.</summary>
        internal static void Listen(Action<Action> dispatch)
        {
            if (_thread != null) return;
            AiHub.Sessions.Changed += OnChanged;
            _thread = new Thread(() => Serve(dispatch)) { IsBackground = true, Name = "Roda AI states" };
            _thread.Start();
            // a session whose window closed without an "ended" leaves the menu bar
            _sweep = new Timer(_ => dispatch(() => AiHub.Sessions.RemoveClosed(h => IsWindow(new IntPtr(h)))), null, 15000, 15000);
            ManagedShell.Common.Logging.ShellLogger.Info($"AiState: listening on pipe {PipeName}.");
        }

        private static void Serve(Action<Action> dispatch)
        {
            while (true)
            {
                try
                {
                    var pipe = new NamedPipeServerStream(PipeName, PipeDirection.In, NamedPipeServerStream.MaxAllowedServerInstances,
                        PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);
                    try { pipe.WaitForConnection(); }
                    catch { pipe.Dispose(); throw; }
                    // read on the pool, so the next pipe is waiting at once (hooks can come close together)
                    ThreadPool.QueueUserWorkItem(async _ =>
                    {
                        try
                        {
                            using (pipe)
                            using (var limit = new CancellationTokenSource(ReadLimit))   // a client that connects and sends nothing
                            {
                                AiStateMessage m = AiStateMessage.FromJson(await ReadLine(pipe, limit.Token));
                                dispatch(() => AiHub.Sessions.Apply(m, DateTime.Now));
                            }
                        }
                        catch (Exception ex)
                        {
                            ManagedShell.Common.Logging.ShellLogger.Warning($"AiState: {ex.Message}");
                        }
                    });
                }
                catch (Exception ex)
                {
                    ManagedShell.Common.Logging.ShellLogger.Warning($"AiState: {ex.Message}");
                    Thread.Sleep(500);
                }
            }
        }

        private static async System.Threading.Tasks.Task<string> ReadLine(Stream s, CancellationToken cancel)
        {
            var bytes = new List<byte>();
            var one = new byte[1];
            while (await s.ReadAsync(one, 0, 1, cancel) == 1 && one[0] != '\n' && bytes.Count < MaxLine) bytes.Add(one[0]);
            return Encoding.UTF8.GetString(bytes.ToArray()).TrimEnd('\r');
        }

        /// <summary>On the window thread: "waiting for you" becomes an action-centre alert, and goes when the session
        /// moves on or ends.</summary>
        private static void OnChanged(AiStateChange c)
        {
            var host = Roda.ActionCentre.ActionCentreHost.Instance;
            string key = "ai-waiting:" + (c.Session.Client ?? "") + ":" + c.Session.Id;
            if (c.StoppedWaiting && _waitingAlerts.TryGetValue(key, out Guid id))
            {
                _waitingAlerts.Remove(key);
                host?.Center.Dismiss(id);
            }
            if (c.StartedWaiting && host != null)
            {
                long hwnd = c.Session.Hwnd;
                var alert = host.Center.Post(new Roda.ActionCentre.Alert
                {
                    Key = key,
                    Source = "AI",
                    Group = AiHub.Profiles.Find(c.Session.Client)?.Name ?? c.Session.Client ?? "AI",
                    Title = c.Session.Name + " is waiting for you",
                    Message = (AiHub.Profiles.Find(c.Session.Client)?.Name ?? c.Session.Client ?? "An AI session") + " needs an answer.",
                    Colour = Roda.ActionCentre.AlertColour.Blue,
                    ActionText = hwnd != 0 ? "Show it" : null,
                    Act = hwnd != 0 ? () => BringForward(hwnd) : null,
                });
                if (alert != null) _waitingAlerts[key] = alert.Id;
            }
        }

        /// <summary>Brings a session's window forward (restored if it was minimised).</summary>
        internal static void BringForward(long hwnd)
        {
            var h = new IntPtr(hwnd);
            if (!IsWindow(h)) return;
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            SetForegroundWindow(h);
        }

        // ---- Win32 ----

        private const int ATTACH_PARENT_PROCESS = -1;
        private const uint TH32CS_SNAPPROCESS = 0x2;
        private const uint GW_OWNER = 4;
        private const int SW_RESTORE = 9;
        private static readonly IntPtr INVALID_HANDLE_VALUE = new IntPtr(-1);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PROCESSENTRY32
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }

        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);

        [DllImport("kernel32.dll")] private static extern bool AttachConsole(int pid);
        [DllImport("kernel32.dll")] private static extern bool FreeConsole();
        [DllImport("kernel32.dll")] private static extern IntPtr GetConsoleWindow();
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32FirstW")] private static extern bool Process32First(IntPtr snap, ref PROCESSENTRY32 e);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, EntryPoint = "Process32NextW")] private static extern bool Process32Next(IntPtr snap, ref PROCESSENTRY32 e);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc cb, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr h, uint cmd);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr h, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder name, int max);
        private const uint GA_ROOTOWNER = 3;
        [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
    }
}
#endif
