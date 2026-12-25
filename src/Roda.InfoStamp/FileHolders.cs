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
    public sealed record FileHolder(RunningTask Task, EndRisk Risk);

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
        private const int RmCritical = 1000;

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

        /// <summary>Who stops this file from being deleted (or moved); empty when nobody does, and when Windows does not say who.</summary>
        public static List<FileHolder> Stopping(string file, bool delete)
        {
            if (Refused(file)) return Of(file);
            // a running program's own file can be opened for deleting and can be moved, but Windows does not delete it
            if (delete && Path.GetExtension(file).Equals(".exe", StringComparison.OrdinalIgnoreCase))
                return Of(file).Where(h => string.Equals(TaskFiles.Of(h.Task.Pid), file, StringComparison.OrdinalIgnoreCase)).ToList();
            return new List<FileHolder>();
        }

        /// <summary>Asks Windows for the file as a delete or a move does, and changes nothing.</summary>
        private static bool Refused(string file)
        {
            using SafeFileHandle handle = CreateFile(file, Delete, ShareAll, IntPtr.Zero, OpenExisting, OpenReparsePoint, IntPtr.Zero);
            return handle.IsInvalid && Marshal.GetLastWin32Error() == SharingViolation;
        }

        private static List<FileHolder> Of(string file)
        {
            var holders = new List<FileHolder>();
            List<RunningTask> tasks = TaskList.Take();
            foreach (RmProcessInfo info in Ask(file))
            {
                RunningTask task = tasks.Find(t => t.Pid == info.Pid && t.Started == DateTime.FromFileTime(info.Started));
                if (task == null) continue;   // it ended in the meantime
                task.Title = info.AppName;
                EndRisk risk = TaskActions.Classify(task, Environment.ProcessId);
                // Windows calls the program that asks critical too
                holders.Add(new FileHolder(task, info.ApplicationType == RmCritical && risk != EndRisk.Roda ? EndRisk.Core : risk));
            }
            return holders;
        }

        private static RmProcessInfo[] Ask(string file)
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
                if (RmRegisterResources(session, 1, new[] { file }, 0, IntPtr.Zero, 0, IntPtr.Zero) != 0) return Array.Empty<RmProcessInfo>();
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
