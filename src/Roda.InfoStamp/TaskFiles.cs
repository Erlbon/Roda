// Roda addition (23 Dec 2026, 4213, 4215). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Roda.InfoStamp
{
    /// <summary>Whose task it is; a group the person made has a key of its own (<see cref="OwnTaskGroup"/>).</summary>
    public static class TaskGroup
    {
        public const string Yours = "Yours", Roda = "Roda", Windows = "Windows";
    }

    /// <summary>The program file behind a task, and whose it is by where that file lies.</summary>
    public static class TaskFiles
    {
        private const int SystemProcessIdInformation = 88;
        private const int NameBytes = 65534;

        [StructLayout(LayoutKind.Sequential)]
        private struct ProcessIdInformation
        {
            public IntPtr Pid;
            public ushort Length, MaximumLength;
            public IntPtr Name;
        }

        [DllImport("ntdll.dll")] private static extern int NtQuerySystemInformation(int infoClass, ref ProcessIdInformation buffer, int length, out int returnLength);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int QueryDosDevice(string drive, StringBuilder device, int length);

        /// <summary>The task's program file; null for the tasks that have none (Windows' kernel, a virtual machine's memory).
        /// This question needs no access to the task, so protected tasks answer it too.</summary>
        public static string Of(int pid)
        {
            IntPtr buffer = Marshal.AllocHGlobal(NameBytes);
            try
            {
                var question = new ProcessIdInformation { Pid = (IntPtr)pid, MaximumLength = NameBytes, Name = buffer };
                if (NtQuerySystemInformation(SystemProcessIdInformation, ref question, Marshal.SizeOf<ProcessIdInformation>(), out _) != 0 || question.Name == IntPtr.Zero) return null;
                string file = Marshal.PtrToStringUni(question.Name, question.Length / 2);
                return file.StartsWith('\\') ? WithDrive(file) : null;
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        /// <summary>"\Device\HarddiskVolume5\Windows\explorer.exe" as "C:\Windows\explorer.exe".</summary>
        private static string WithDrive(string file)
        {
            foreach (string drive in Environment.GetLogicalDrives())
            {
                var device = new StringBuilder(260);
                if (QueryDosDevice(drive.TrimEnd('\\'), device, device.Capacity) != 0 && file.StartsWith(device + "\\", StringComparison.OrdinalIgnoreCase))
                    return drive + file.Substring(device.Length + 1);
            }
            return file;
        }

        /// <summary>Roda's are the programs in Roda's folders; Windows' are those in Windows' own folders and the tasks without a
        /// file; all others are the person's.</summary>
        public static string GroupOf(string file, IEnumerable<string> rodaFolders)
        {
            if (file == null) return TaskGroup.Windows;
            bool In(string folder) => file.StartsWith(folder.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase);
            if (rodaFolders.Any(In)) return TaskGroup.Roda;
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), shared = Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData);
            string system = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            bool windows = In(system) && !In(Path.Combine(system, "Temp"))   // installers run from there
                || In(Path.Combine(shared, "Microsoft", "Windows Defender"))
                || file.StartsWith(Path.Combine(programs, "Windows "), StringComparison.OrdinalIgnoreCase)   // Windows Defender, Windows NT
                || file.StartsWith(Path.Combine(programs, "WindowsApps", "Microsoft.Windows"), StringComparison.OrdinalIgnoreCase);
            return windows ? TaskGroup.Windows : TaskGroup.Yours;
        }
    }
}
