// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 19 Dec 2026, card 2827: what a hung Roda was doing, saved by the watchdog before it ends it.
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace Roda.Common
{
    public static class HangDump
    {
        private const int Keep = 3;
        private const int Attempts = 10;

        // DataSegs, HandleData, UnloadedModules, PrivateReadWriteMemory, FullMemoryInfo, ThreadInfo: a smaller dump
        // does not show the managed stacks
        private const uint DumpType = 0x1 | 0x4 | 0x20 | 0x200 | 0x800 | 0x1000;

        [DllImport("dbghelp.dll", SetLastError = true)]
        private static extern bool MiniDumpWriteDump(IntPtr process, int processId, SafeFileHandle file, uint type,
            IntPtr exception, IntPtr userStream, IntPtr callback);

        /// <summary>Writes a dump of the process into the folder and returns its path; only the newest three stay.</summary>
        public static string Write(Process process, string folder, DateTime now)
        {
            Directory.CreateDirectory(folder);
            foreach (FileInfo old in new DirectoryInfo(folder).GetFiles("roda-hang-*.dmp").OrderByDescending(f => f.Name).Skip(Keep - 1))
                old.Delete();

            string path = Path.Combine(folder, $"roda-hang-{now:yyyyMMdd-HHmmss}.dmp");
            // Reading fails while the process is still starting, and can fail while it is busy: try again
            for (int attempt = 1; ; attempt++)
            {
                int error;
                using (FileStream file = File.Create(path))
                {
                    if (MiniDumpWriteDump(process.Handle, process.Id, file.SafeFileHandle, DumpType, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero)) return path;
                    error = Marshal.GetLastWin32Error();
                }
                if (attempt == Attempts)
                {
                    File.Delete(path);
                    throw new Win32Exception(error);
                }
                Thread.Sleep(200);
            }
        }
    }
}
