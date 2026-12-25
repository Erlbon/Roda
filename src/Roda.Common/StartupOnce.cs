// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 25 Dec 2026: the startup programs start once per sign-in, whoever is the shell. Windows' own shells mark what they have
// started with two keys that are gone after a sign-out; Roda reads and sets the same two.
using System;
using System.Diagnostics;
using System.Threading;
using Microsoft.Win32;

namespace Roda.Common
{
    public static class StartupOnce
    {
        internal const string SessionsKey = @"Software\Microsoft\Windows\CurrentVersion\Explorer\SessionInfo\";
        internal const string RunKeysMark = "RunStuffHasBeenRun";   // the Run and RunOnce keys and the Store apps' startup tasks
        internal const string FoldersMark = "StartupHasBeenRun";    // the two Startup folders
        private static readonly TimeSpan HostWait = TimeSpan.FromMinutes(1);

        /// <summary>Starts what nobody has started yet in this session. Waits up to a minute: Windows' app host starts the Run
        /// keys itself, some seconds after it came up, and the Store apps' tasks with them, which Roda cannot.</summary>
        public static void Run(Action everything, Action foldersOnly)
        {
            using var me = Process.GetCurrentProcess();
            Run(Registry.CurrentUser, SessionsKey + me.SessionId, () => WindowsAppsHost.IsUp, HostWait, everything, foldersOnly);
        }

        internal static void Run(RegistryKey user, string session, Func<bool> hostIsUp, TimeSpan hostWait, Action everything, Action foldersOnly)
        {
            var waited = Stopwatch.StartNew();
            while (hostIsUp() && !IsMarked(user, session, RunKeysMark) && waited.Elapsed < hostWait) Thread.Sleep(250);

            if (!Mark(user, session, FoldersMark)) return;
            if (Mark(user, session, RunKeysMark)) everything();
            else foldersOnly();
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
    }
}
