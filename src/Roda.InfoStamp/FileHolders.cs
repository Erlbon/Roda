// Roda addition (25 Dec 2026, card 918). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Roda.InfoStamp
{
    public sealed record FileHolder(RunningTask Task, EndRisk Risk, bool IsExplorer);

    /// <summary>The programs that keep a file from being deleted or moved. Windows' Restart Manager names them; it is only asked, never
    /// told to end or restart anything. It answers for files, not for folders.</summary>
    public static class FileHolders
    {
        private const uint Delete = 0x00010000;
        private const uint ShareAll = 7;
        private const uint OpenExisting = 3;
        private const uint OpenReparsePoint = 0x00200000;
        private const int SharingViolation = 32;
        private const int MoreData = 234;
        private const int SessionKeyLength = 33;
        private const int RmService = 3;
        private const int RmExplorer = 4;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode, Pack = 4)]
        private struct RmProcessInfo
        {
            public int Pid;
            public long Started;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 256)] public string AppName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string ServiceName;
            public int ApplicationType;
            public uint Status;
            public int SessionId;
            [MarshalAs(UnmanagedType.Bool)] public bool Restartable;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)] private static extern int RmStartSession(out uint session, int flags, StringBuilder key);
        [DllImport("rstrtmgr.dll", CharSet = CharSet.Unicode)]
        private static extern int RmRegisterResources(uint session, uint files, string[] paths, uint applications, IntPtr application, uint services, IntPtr service);
        [DllImport("rstrtmgr.dll")] private static extern int RmGetList(uint session, out uint needed, ref uint count, [In, Out] RmProcessInfo[] list, out uint rebootReasons);
        [DllImport("rstrtmgr.dll")] private static extern int RmEndSession(uint session);

        /// <summary>Does a program stop this file from being deleted (or moved)? Quick; <see cref="Of"/>, which names the programs, is not.</summary>
        public static bool Stopped(string file, bool delete)
        {
            if (Refused(file)) return true;
            // a running program's own file can be opened for deleting and can be moved, but Windows does not delete it
            return delete && Path.GetExtension(file).Equals(".exe", StringComparison.OrdinalIgnoreCase)
                && TaskList.Take().Any(t => t.Name.Equals(Path.GetFileNameWithoutExtension(file), StringComparison.OrdinalIgnoreCase) && RunsFrom(t, file));
        }

        private static bool RunsFrom(RunningTask task, string file) => string.Equals(TaskFiles.Of(task.Pid), file, StringComparison.OrdinalIgnoreCase);

        /// <summary>Asks Windows for the file as a delete or a move does, and changes nothing.</summary>
        private static bool Refused(string file)
        {
            using SafeFileHandle handle = CreateFile(file, Delete, ShareAll, IntPtr.Zero, OpenExisting, OpenReparsePoint, IntPtr.Zero);
            return handle.IsInvalid && Marshal.GetLastWin32Error() == SharingViolation;
        }

        /// <summary>The programs that hold the stopped files; empty when Windows does not say who.</summary>
        public static List<FileHolder> Of(string[] files)
        {
            var holders = new List<FileHolder>();
            List<RunningTask> tasks = TaskList.Take();
            foreach (RmProcessInfo info in Ask(files).DistinctBy(i => i.Pid))
            {
                RunningTask task = tasks.Find(t => t.Pid == info.Pid && t.Started == DateTime.FromFileTime(info.Started));
                if (task == null) continue;   // it ended in the meantime
                task.Title = info.AppName;
                EndRisk risk = TaskActions.Classify(task, Environment.ProcessId);
                if (info.ApplicationType == RmService && risk == EndRisk.Normal) risk = EndRisk.System;   // a service of the user's own session
                holders.Add(new FileHolder(task, risk, info.ApplicationType == RmExplorer));
            }
            // files that are only stopped because they run: who else reads them is not in the way
            return files.Any(Refused) ? holders : holders.Where(h => files.Any(f => RunsFrom(h.Task, f))).ToList();
        }

        private static RmProcessInfo[] Ask(string[] files)
        {
            uint session;
            try
            {
                if (RmStartSession(out session, 0, new StringBuilder(SessionKeyLength)) != 0) return Array.Empty<RmProcessInfo>();
            }
            catch (DllNotFoundException)
            {
                return Array.Empty<RmProcessInfo>();   // Windows PE has no Restart Manager
            }
            try
            {
                if (RmRegisterResources(session, (uint)files.Length, files, 0, IntPtr.Zero, 0, IntPtr.Zero) != 0) return Array.Empty<RmProcessInfo>();
                var list = new RmProcessInfo[8];
                while (true)
                {
                    uint count = (uint)list.Length;
                    int result = RmGetList(session, out uint needed, ref count, list, out _);
                    if (result == 0) return list.AsSpan(0, (int)count).ToArray();
                    if (result != MoreData) return Array.Empty<RmProcessInfo>();
                    list = new RmProcessInfo[needed];
                }
            }
            finally
            {
                RmEndSession(session);
            }
        }
    }
}
