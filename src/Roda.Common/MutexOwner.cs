// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2822 (finding A7 in docs/shell-robustness.md): which process holds a named mutex, and where a
// process runs from. The watchdog uses both to tell the real Roda from the short-lived copies of Roda.exe that only
// pass a message on (/ctl, /quit, /ai-state, /add-apk): those never hold Roda's single-instance name.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;

namespace Roda.Common
{
    public static class MutexOwner
    {
        private const uint SYNCHRONIZE = 0x00100000;
        private const uint MUTANT_QUERY_STATE = 0x0001;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const int MutantOwnerInformation = 1;

        [StructLayout(LayoutKind.Sequential)]
        private struct ClientId
        {
            public IntPtr UniqueProcess;
            public IntPtr UniqueThread;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr OpenMutexW(uint access, bool inherit, string name);

        [DllImport("ntdll.dll")]
        private static extern int NtQueryMutant(IntPtr handle, int infoClass, out ClientId info, int length, IntPtr returnLength);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, int pid);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageNameW(IntPtr process, uint flags, StringBuilder name, ref int size);

        [DllImport("kernel32.dll")]
        private static extern bool GetExitCodeProcess(IntPtr process, out uint code);

        [DllImport("kernel32.dll")]
        private static extern bool CloseHandle(IntPtr handle);

        private const uint STILL_ACTIVE = 259;

        /// <summary>
        /// The id of the process whose thread holds the mutex right now. 0 when there is no such mutex, nobody holds
        /// it (made but not taken, or let go), or Windows will not say. Never throws.
        /// </summary>
        public static int ProcessId(string mutexName)
        {
            IntPtr handle = IntPtr.Zero;
            try
            {
                handle = OpenMutexW(SYNCHRONIZE | MUTANT_QUERY_STATE, false, mutexName);
                if (handle == IntPtr.Zero) return 0;
                int status = NtQueryMutant(handle, MutantOwnerInformation, out ClientId owner, Marshal.SizeOf<ClientId>(), IntPtr.Zero);
                return status == 0 ? (int)owner.UniqueProcess.ToInt64() : 0;
            }
            catch (Exception)
            {
                return 0;
            }
            finally
            {
                if (handle != IntPtr.Zero) CloseHandle(handle);
            }
        }

        /// <summary>The full path of a running process's program; null when it has ended or may not be asked.</summary>
        public static string ProgramPath(int processId)
        {
            IntPtr process = IntPtr.Zero;
            try
            {
                process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
                if (process == IntPtr.Zero) return null;
                var name = new StringBuilder(1024);
                int size = name.Capacity;
                return QueryFullProcessImageNameW(process, 0, name, ref size) ? name.ToString(0, size) : null;
            }
            catch (Exception)
            {
                return null;
            }
            finally
            {
                if (process != IntPtr.Zero) CloseHandle(process);
            }
        }

        /// <summary>True for a process that has been ended, also while Windows has not let go of it yet. 1 Jan 2027: a
        /// Roda the watchdog had ended stayed for minutes, in a call to a drive that did not answer, and held the
        /// single-instance name all the while. False for a process that runs, is not there or may not be asked.</summary>
        public static bool HasEnded(int processId)
        {
            IntPtr process = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, processId);
            if (process == IntPtr.Zero) return false;
            try { return GetExitCodeProcess(process, out uint code) && code != STILL_ACTIVE; }
            finally { CloseHandle(process); }
        }

        /// <summary>True when both programs lie in the same folder (the program's name may differ). False for a
        /// path that is missing or cannot be read as one.</summary>
        public static bool SameFolder(string programPath, string otherProgramPath)
        {
            if (string.IsNullOrWhiteSpace(programPath) || string.IsNullOrWhiteSpace(otherProgramPath)) return false;
            try
            {
                string a = Path.GetDirectoryName(Path.GetFullPath(programPath));
                string b = Path.GetDirectoryName(Path.GetFullPath(otherProgramPath));
                return a != null && b != null && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is PathTooLongException)
            {
                return false;
            }
        }

        /// <summary>
        /// The watchdog's rule: the process that holds the single-instance name is taken for Roda only when it is not
        /// the asker itself and its program lies in the asker's own folder. 0 otherwise.
        /// </summary>
        public static int RealInstance(int ownerId, int selfId, string ownerProgramPath, string selfProgramPath)
        {
            if (ownerId == 0 || ownerId == selfId) return 0;
            return SameFolder(ownerProgramPath, selfProgramPath) ? ownerId : 0;
        }
    }
}
