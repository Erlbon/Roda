// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 25 Dec 2026: the startup programs start once per sign-in, whoever is the shell. Windows' own shells mark what they have
// started with two keys that are gone after a sign-out; Roda reads and sets the same two.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Roda.Common
{
    public static class StartupOnce
    {
        internal const string SessionsKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\";
        internal const string RunKeysMark = "RunStuffHasBeenRun";   // the Run and RunOnce keys and the Store apps' startup tasks
        internal const string FoldersMark = "StartupHasBeenRun";    // the two Startup folders
        private static readonly TimeSpan HostWait = TimeSpan.FromMinutes(1);

        // The app host sets its mark long before it starts anything: 10 to 18 s in the VM, and 35 s for Explorer, which does
        // the same, on a full PC. Under the minute of "Keep Roda as your shell?", after which nothing is to start again.
        private static readonly TimeSpan HostStartsWithin = TimeSpan.FromSeconds(45);

        /// <summary>Starts what nobody has started yet in this session. Waits up to a minute: Windows' app host starts the Run
        /// keys itself, some seconds after it came up, and the Store apps' tasks with them, which Roda cannot.</summary>
        public static void Run(Action everything, Action foldersOnly)
        {
            Run(Registry.CurrentUser, ThisSession, () => WindowsAppsHost.IsUp, HostWait, everything, foldersOnly);
        }

        /// <summary>Windows' app host was ended. When it had hardly set its mark, the Run keys are left to the next shell: a
        /// program that starts twice is better than one that never does.</summary>
        internal static void HostEnded() => HostEnded(Registry.CurrentUser, ThisSession, HostStartsWithin);

        internal static void HostEnded(RegistryKey user, string session, TimeSpan startsWithin)
        {
            using (RegistryKey mark = user.OpenSubKey(session + "\\" + RunKeysMark))
            {
                if (mark == null || RegQueryInfoKey(mark.Handle, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, out long set) != 0
                    || DateTime.UtcNow - DateTime.FromFileTimeUtc(set) >= startsWithin) return;
            }
            user.DeleteSubKey(session + "\\" + RunKeysMark, false);
        }

        internal static void Run(RegistryKey user, string session, Func<bool> hostIsUp, TimeSpan hostWait, Action everything, Action foldersOnly)
        {
            var waited = Stopwatch.StartNew();
            while (hostIsUp() && !IsMarked(user, session, RunKeysMark) && waited.Elapsed < hostWait) Thread.Sleep(250);

            bool folders = Mark(user, session, FoldersMark);
            if (Mark(user, session, RunKeysMark)) everything();   // with the folders again when the host was ended too early
            else if (folders) foldersOnly();
        }

        private static string ThisSession
        {
            get
            {
                using var me = Process.GetCurrentProcess();
                return SessionsKey + me.SessionId;
            }
        }

        private static bool IsMarked(RegistryKey user, string session, string mark)
        {
            using RegistryKey key = user.OpenSubKey(session + "\\" + mark);
            return key != null;
        }

        /// <summary>True for the first one only. Volatile, as Windows' own: session numbers come back after a restart.</summary>
        private static bool Mark(RegistryKey user, string session, string mark)
        {
            if (IsMarked(user, session, mark)) return false;
            user.CreateSubKey(session + "\\" + mark, true, RegistryOptions.Volatile).Dispose();
            return true;
        }

        [DllImport("advapi32.dll", EntryPoint = "RegQueryInfoKeyW")]
        private static extern int RegQueryInfoKey(SafeRegistryHandle key, nint className, nint classLength, nint reserved, nint subKeys,
            nint longestSubKey, nint longestClass, nint values, nint longestName, nint longestValue, nint security, out long lastWritten);
    }
}
