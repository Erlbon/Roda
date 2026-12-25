// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 19 Dec 2026: Windows' own ShellAppRuntime.exe lets Settings and other Windows apps open where Explorer is not the
// shell. It has to hold the shell window before anything else does (it ends with code 2 otherwise), so Roda as the
// shell starts it first and goes on as the shell without that window. Every "is another shell here?" question therefore
// asks this class, not GetShellWindow alone.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using Microsoft.Win32.SafeHandles;

namespace Roda.Common
{
    public static class WindowsAppsHost
    {
        private const string ProcessName = "ShellAppRuntime";
        private static readonly TimeSpan StartWait = TimeSpan.FromSeconds(10);
        private static readonly TimeSpan StayedUp = TimeSpan.FromMinutes(1);
        private static readonly TimeSpan ExplorerWait = TimeSpan.FromSeconds(30);
        private const string Coming = @"Local\Roda.ExplorerComing";
        private static Process _watched;

        /// <summary>True when a shell other than Roda and the component is there (Explorer).</summary>
        public static bool AnotherShell()
        {
            IntPtr shell = GetShellWindow();
            if (shell == IntPtr.Zero) return false;
            using Process owner = Owner(shell);
            return IsAnotherShell(owner?.ProcessName);
        }

        /// <param name="ownerName">The process that holds the shell window, or null when it could not be read.</param>
        public static bool IsAnotherShell(string ownerName) =>
            !ProcessName.Equals(ownerName, StringComparison.OrdinalIgnoreCase);

        /// <summary>True when the component holds the shell window.</summary>
        public static bool IsUp
        {
            get
            {
                using Process host = Holder();
                return host != null;
            }
        }

        /// <summary>False only where Roda is the shell and the component is not up.</summary>
        public static bool SettingsCanOpen => !EnvironmentHelper.IsAppRunningAsShell || IsUp;

        /// <summary>Starts the component and waits until it holds the shell window. Null when it does, else why not.
        /// From then on it is started again if it ends on its own.</summary>
        public static string Start()
        {
            string why = BringUp();
            if (why == null) Watch();
            return why;
        }

        private static string BringUp()
        {
            if (IsUp) return null;
            try
            {
                string exe = Path.Combine(Environment.SystemDirectory, ProcessName + ".exe");
                using Process started = Process.Start(new ProcessStartInfo(exe) { UseShellExecute = false });
                var waited = Stopwatch.StartNew();
                while (true)
                {
                    if (IsUp) return null;
                    if (started.HasExited) return $"{ProcessName} ended with code {started.ExitCode}";
                    if (waited.Elapsed > StartWait) return $"{ProcessName} did not take the shell window within {StartWait.TotalSeconds:0} s";
                    Thread.Sleep(50);
                }
            }
            catch (Win32Exception ex) { return $"{ProcessName} could not be started: {ex.Message}"; }   // not on this Windows
        }

        /// <summary>Ends the component, has Explorer started in its place and waits until Explorer holds the shell
        /// window; false when it did not. A Roda that starts meanwhile must leave that window alone (ExplorerIsComing).</summary>
        public static bool HandOver(Action startExplorer)
        {
            using var coming = new EventWaitHandle(false, EventResetMode.ManualReset, Coming);
            Stop();
            return Comes(startExplorer, AnotherShell, ExplorerWait);
        }

        internal static bool Comes(Action start, Func<bool> isThere, TimeSpan wait)
        {
            start();
            var waited = Stopwatch.StartNew();
            while (!isThere())
            {
                if (waited.Elapsed > wait) return false;
                Thread.Sleep(50);
            }
            return true;
        }

        /// <summary>True while Explorer is on its way to the shell window.</summary>
        public static bool ExplorerIsComing
        {
            get
            {
                if (!EventWaitHandle.TryOpenExisting(Coming, out EventWaitHandle coming)) return false;
                coming.Dispose();
                return true;
            }
        }

        /// <summary>What did not go well in the last Stop, or null. For the caller's own log: Roda's is not open yet at either call.</summary>
        public static string StopProblem { get; private set; }

        /// <summary>Ends the component. Needed before Explorer starts: while another process holds the shell window,
        /// Explorer opens a file window instead of becoming the shell.</summary>
        public static void Stop()
        {
            _watched = null;
            using Process host = Holder();
            if (host == null) return;
            try
            {
                TerminateProcess(host.SafeHandle, 1);   // after any other code (Kill gives -1) Windows starts the PC's shell again: Roda, beside Explorer
                host.WaitForExit(5000);
            }
            catch (Exception ex) when (ex is Win32Exception || ex is InvalidOperationException) { }   // already ending
            StopProblem = StartupOnce.HostEnded();
        }

        private static void Watch()
        {
            Process host = Holder();
            if (host == null) return;
            var up = Stopwatch.StartNew();
            _watched = host;
            host.Exited += (_, _) =>
            {
                // not while Windows is ending the session, and not one that cannot stay up
                if (_watched != host || GetSystemMetrics(SM_SHUTTINGDOWN) != 0 || up.Elapsed < StayedUp) return;
                string why = Start();
                ShellLogger.Warning($"Windows apps: {ProcessName} ended; " + (why ?? "started again."));
            };
            host.EnableRaisingEvents = true;
        }

        // the component's process when it holds the shell window
        private static Process Holder()
        {
            IntPtr shell = GetShellWindow();
            Process owner = shell == IntPtr.Zero ? null : Owner(shell);
            if (owner == null || !IsAnotherShell(owner.ProcessName)) return owner;
            owner.Dispose();
            return null;
        }

        private static Process Owner(IntPtr window)
        {
            GetWindowThreadProcessId(window, out uint pid);
            try { return Process.GetProcessById((int)pid); }
            catch (ArgumentException) { return null; }   // ended meanwhile
        }

        private const int SM_SHUTTINGDOWN = 0x2000;

        [DllImport("kernel32.dll")] private static extern bool TerminateProcess(SafeProcessHandle process, uint exitCode);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern IntPtr GetShellWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
    }
}
