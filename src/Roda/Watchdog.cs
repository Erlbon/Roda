// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Card 482 (question 455C, 2 Dec 2026): a way back when Roda dies at logon. Desktop build only.
//
// When Roda starts as the logon shell, it first starts a second copy of Roda.exe as a watchdog ("/watchdog=<pid>").
// The watchdog has no window and only waits for the shell copy to end:
//  - exit code 1 (Roda ended on purpose, see RodaApplication.OnExit) or Windows shutting down / signing out: done;
//    any other code is not on purpose (ExitCodes, 12 Dec 2026: "gave up" and "restarting" no longer give 1);
//  - Roda restarted itself (for example after a render-thread failure) and the new copy is there: watch that one;
//  - another shell took over (someone started Explorer): done;
//  - otherwise Roda crashed: start Roda again once, or watch the copy Windows has already started (AutoRestartShell);
//    if it dies again within a minute, start Explorer as the shell for the rest of the session and say why.
// Holding Shift while you sign in starts Explorer instead of Roda (for a build that will not start at all).

#if !RODAPE
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Roda.Common;

namespace Roda
{
    internal static class Watchdog
    {
        private const string WatchdogArg = "/watchdog=";
        private const string MutexName = "Roda.Watchdog";
        private static readonly TimeSpan TakeOverWait = TimeSpan.FromSeconds(5);
        private const int IntentionalExitCode = ExitCodes.Intentional;

        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int nIndex);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int MessageBoxW(IntPtr hWnd, string text, string caption, uint type);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);
        [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle, uint ms);
        [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(IntPtr handle, out uint code);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
        [DllImport("kernel32.dll")] private static extern bool TerminateProcess(IntPtr handle, uint code);
        private const uint PROCESS_TERMINATE = 0x0001;
        private const uint SYNCHRONIZE = 0x00100000;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint INFINITE = 0xFFFFFFFF;
        private const int VK_SHIFT = 0x10;
        private const int SM_SHUTTINGDOWN = 0x2000;
        private const uint MB_OK_ICONWARNING_TOPMOST = 0x00000030 | 0x00040000;

        private static string ExePath => Environment.ProcessPath ?? Process.GetCurrentProcess().MainModule?.FileName;

        private static string ExplorerPath => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");

        private static bool HasArg(string[] args, string name) =>
            args.Any(a => a.TrimStart('/', '-').StartsWith(name + "=true", StringComparison.OrdinalIgnoreCase));

        /// <summary>The watchdog's own entry point: true when this process is the watchdog (Main then returns
        /// exitCode at once and never builds Roda's host).</summary>
        internal static bool TryRunAsWatchdog(string[] args, out int exitCode)
        {
            exitCode = 0;
            string arg = args.FirstOrDefault(a => a.StartsWith(WatchdogArg, StringComparison.OrdinalIgnoreCase));
            if (arg == null) return false;
            if (!int.TryParse(arg.Substring(WatchdogArg.Length), out int pid)) return true;
            exitCode = Run(pid);
            return true;
        }

        /// <summary>This sign-in had a watchdog before this start: Windows (AutoRestartShell) started Roda again,
        /// without /restart=true, after a restart or a crash (card 2821).</summary>
        internal static bool StartedAgain { get; private set; }

        /// <summary>Called first in Main of a normal start: the Shift escape, then the watchdog's start.
        /// True means "stop here" (Explorer was started instead of Roda).</summary>
        internal static bool BeforeShellStart(string[] args)
        {
            // Only a logon start: no shell yet, not a restart of Roda, not forced either way on the command line.
            if (GetShellWindow() != IntPtr.Zero || HasArg(args, "restart") || HasArg(args, "noshell")) return false;

            if ((GetAsyncKeyState(VK_SHIFT) & 0x8000) != 0)
            {
                Log("Shift held at logon: Explorer started instead of Roda.");
                StartExplorer();
                return true;
            }

            if (Mutex.TryOpenExisting(MutexName, out Mutex watching))
            {
                watching.Dispose();
                StartedAgain = true;
                return false;
            }

            try
            {
                string exe = ExePath;
                if (!string.IsNullOrEmpty(exe))
                {
                    Process.Start(new ProcessStartInfo(exe, WatchdogArg + Environment.ProcessId) { UseShellExecute = false });
                }
            }
            catch (Exception ex)
            {
                Log($"Could not start the watchdog: {ex.Message}");
            }
            return false;
        }

        private static int Run(int pid)
        {
            using var mutex = new Mutex(true, MutexName, out bool first);
            if (!first) return 0;   // one watchdog per session

            // The Win32 handle, opened at once: .NET's Process.ExitCode only works for a process it started itself
            // (found in the laptop test, 2 Dec 2026), and the handle keeps the exit code readable after the end.
            IntPtr shell = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (shell == IntPtr.Zero) return 0;

            var rule = new WatchdogRule();
            while (true)
            {
                WaitForSingleObject(shell, INFINITE);
                long endedMs = Environment.TickCount64;
                bool gotCode = GetExitCodeProcess(shell, out uint exitCode);
                CloseHandle(shell);
                shell = IntPtr.Zero;
                if (!gotCode)
                {
                    Log("Could not read Roda's exit code; the watchdog stops.");
                    return 0;
                }
                int code = unchecked((int)exitCode);

                if (GetSystemMetrics(SM_SHUTTINGDOWN) != 0) return 0;
                if (code == IntentionalExitCode) return 0;

                int other = WaitForOtherRoda(TakeOverWait);
                if (GetSystemMetrics(SM_SHUTTINGDOWN) != 0) return 0;

                bool handedOver = code == ExitCodes.Restarting || code == ExitCodes.PlaceTaken;
                WatchdogStep step = rule.AfterEnd(handedOver, other != 0, endedMs);
                if (step == WatchdogStep.Follow)
                {
                    if (!handedOver) Log($"Roda ended unexpectedly (exit code 0x{code:X8}): it has already been started again.");
                    shell = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, false, other);
                    if (shell == IntPtr.Zero) return 0;
                    continue;
                }
                if (other != 0) End(other);   // Explorer is next, and cannot become the shell beside a running Roda

                // 1807A: Roda ended without tidying up and no new Roda takes over (one that restarted itself keeps
                // Explorer's taskbar hidden, and its own note holds the setting): give the taskbar its setting back
                if (TaskbarNote.PutBackAfterCrash()) Log("Explorer's taskbar setting put back after Roda's unexpected end.");

                if (GetShellWindow() != IntPtr.Zero) return 0;   // another shell (Explorer) is running

                string crashNote = Path.Combine(RodaPaths.LogsFolder, "rodape-crash.txt");
                if (step == WatchdogStep.Explorer)
                {
                    Log($"Roda ended again (exit code 0x{code:X8}) within a minute: Explorer started for this session.");
                    StartExplorer();
                    MessageBoxW(IntPtr.Zero,
                        "Roda stopped twice within a minute, so Explorer has been started for the rest of this session.\r\n\r\n" +
                        "The crash note is here:\r\n" + crashNote + "\r\n\r\nRoda starts again at your next sign-in. " +
                        "To start Explorer instead, hold Shift while you sign in.",
                        "Roda", MB_OK_ICONWARNING_TOPMOST);
                    return 0;
                }

                Log($"Roda ended unexpectedly (exit code 0x{code:X8}): starting it again.");
                try
                {
                    // /restart=true: no second run of the startup programs, and no second watchdog
                    using var started = Process.Start(new ProcessStartInfo(ExePath, "/restart=true") { UseShellExecute = false });
                    if (started == null) throw new InvalidOperationException("no process");
                    shell = OpenProcess(SYNCHRONIZE | PROCESS_QUERY_LIMITED_INFORMATION, false, started.Id);
                    if (shell == IntPtr.Zero) throw new InvalidOperationException("no handle to the new copy");
                }
                catch (Exception ex)
                {
                    Log($"Could not start Roda again ({ex.Message}): Explorer started.");
                    StartExplorer();
                    return 0;
                }
            }
        }

        /// <summary>
        /// A Roda that restarted itself, waiting up to the given time; 0 when none came.
        /// 12 Dec 2026, card 2822 (finding A7): only the process that holds Roda's single-instance name and runs from
        /// the watchdog's own folder. Before, any process named Roda in the session was taken for it, so a copy that
        /// only passes a message on (/ctl, /quit, /ai-state, /add-apk) could be followed instead; when that copy
        /// ended with 1 the watchdog stopped and no shell was left. Those copies never hold the name (/quit takes it
        /// for an instant, so the same holder must be seen twice running). The name lives in this session, so its
        /// holder does too.
        /// </summary>
        private static int WaitForOtherRoda(TimeSpan wait)
        {
            long untilMs = Environment.TickCount64 + (long)wait.TotalMilliseconds;
            int self = Environment.ProcessId;
            int seen = 0;
            do
            {
                int owner = MutexOwner.ProcessId(Program.MutexName);
                int real = MutexOwner.RealInstance(owner, self, owner == 0 ? null : MutexOwner.ProgramPath(owner), ExePath);
                if (real != 0 && real == seen) return real;
                seen = real;
                Thread.Sleep(250);
            } while (Environment.TickCount64 < untilMs);
            return 0;
        }

        // With the "on purpose" code: after any other, Windows starts Roda once more
        private static void End(int pid)
        {
            IntPtr process = OpenProcess(SYNCHRONIZE | PROCESS_TERMINATE, false, pid);
            if (process == IntPtr.Zero) return;
            if (TerminateProcess(process, IntentionalExitCode)) WaitForSingleObject(process, (uint)TakeOverWait.TotalMilliseconds);
            CloseHandle(process);
        }

        private static void StartExplorer()
        {
            try
            {
                // With no shell window, Explorer started without arguments becomes the shell (taskbar and desktop).
                using var p = Process.Start(new ProcessStartInfo(ExplorerPath) { UseShellExecute = false });
            }
            catch (Exception ex)
            {
                Log($"Could not start Explorer: {ex.Message}");
            }
        }

        private static void Log(string line)
        {
            try
            {
                Directory.CreateDirectory(RodaPaths.LogsFolder);
                string path = Path.Combine(RodaPaths.LogsFolder, "roda-watchdog.txt");
                var info = new FileInfo(path);
                if (info.Exists && info.Length > 64 * 1024) File.Move(path, path + ".old", true);
                File.AppendAllText(path, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss} {line}{Environment.NewLine}");
            }
            catch { }
        }
    }
}
#endif
