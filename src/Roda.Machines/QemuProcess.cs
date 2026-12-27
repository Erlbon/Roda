// Roda addition (10 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Starts QEMU so that it outlives Roda: out of any job Roda sits in (CREATE_BREAKAWAY_FROM_JOB, where the job allows
// it), with no console window, its working folder the machine's folder, and what it prints going to qemu.log there.
// Machines keep running when Roda closes or restarts (settled 10 Dec 2026).
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32.SafeHandles;

namespace Roda.Machines
{
    public static class QemuProcess
    {
        /// <summary>Starts <paramref name="exe"/> with <paramref name="args"/> in <paramref name="folder"/>; what it
        /// prints is added to <paramref name="logFile"/>. Returns the process id.</summary>
        public static int StartDetached(string exe, IList<string> args, string folder, string logFile)
        {
            string commandLine = Quote(exe) + " " + string.Join(" ", args.Select(Quote));
            var sa = new SECURITY_ATTRIBUTES { nLength = Marshal.SizeOf<SECURITY_ATTRIBUTES>(), bInheritHandle = 1 };
            using SafeFileHandle log = CreateFile(logFile, FILE_APPEND_DATA, FILE_SHARE_READ | FILE_SHARE_WRITE | FILE_SHARE_DELETE, ref sa, OPEN_ALWAYS, FILE_ATTRIBUTE_NORMAL, IntPtr.Zero);
            if (log.IsInvalid) throw new Win32Exception(Marshal.GetLastWin32Error(), "qemu.log: " + logFile);

            // only the log handle is passed on (a handle list): another inheritable handle of Roda's at this moment, such
            // as the pipe of a wsl.exe Roda is reading, must not stay open in a QEMU that runs for days
            IntPtr logHandle = log.DangerousGetHandle();
            IntPtr size = IntPtr.Zero;
            InitializeProcThreadAttributeList(IntPtr.Zero, 1, 0, ref size);
            IntPtr attributes = Marshal.AllocHGlobal(size);
            IntPtr handles = Marshal.AllocHGlobal(IntPtr.Size);
            try
            {
                if (!InitializeProcThreadAttributeList(attributes, 1, 0, ref size)) throw new Win32Exception(Marshal.GetLastWin32Error());
                Marshal.WriteIntPtr(handles, logHandle);
                if (!UpdateProcThreadAttribute(attributes, 0, (IntPtr)PROC_THREAD_ATTRIBUTE_HANDLE_LIST, handles, (IntPtr)IntPtr.Size, IntPtr.Zero, IntPtr.Zero))
                {
                    throw new Win32Exception(Marshal.GetLastWin32Error());
                }
                var si = new STARTUPINFOEX();
                si.StartupInfo.cb = Marshal.SizeOf<STARTUPINFOEX>();
                si.StartupInfo.dwFlags = STARTF_USESTDHANDLES;
                si.StartupInfo.hStdInput = IntPtr.Zero;
                si.StartupInfo.hStdOutput = logHandle;
                si.StartupInfo.hStdError = logHandle;
                si.lpAttributeList = attributes;

                // QEMU's own folder first on PATH, so the DLLs beside it are the ones it loads
                string env = Environment(Path.GetDirectoryName(exe));
                uint flags = CREATE_NO_WINDOW | CREATE_UNICODE_ENVIRONMENT | CREATE_NEW_PROCESS_GROUP | EXTENDED_STARTUPINFO_PRESENT;
                if (!Start(commandLine, flags | CREATE_BREAKAWAY_FROM_JOB, env, folder, ref si, out var pi))
                {
                    int error = Marshal.GetLastWin32Error();
                    // a job that does not allow breaking away refuses with "access denied": start it inside then
                    if (error != 5 || !Start(commandLine, flags, env, folder, ref si, out pi))
                    {
                        var why = new Win32Exception(Marshal.GetLastWin32Error());
                        throw new InvalidOperationException(MachinesText.L("QEMU did not start: {0}", why.Message), why);
                    }
                }
                CloseHandle(pi.hThread);
                CloseHandle(pi.hProcess);
                return pi.dwProcessId;
            }
            finally
            {
                DeleteProcThreadAttributeList(attributes);
                Marshal.FreeHGlobal(attributes);
                Marshal.FreeHGlobal(handles);
            }
        }

        private static bool Start(string commandLine, uint flags, string env, string folder, ref STARTUPINFOEX si, out PROCESS_INFORMATION pi)
        {
            var cmd = new StringBuilder(commandLine);
            IntPtr block = Marshal.StringToHGlobalUni(env);
            try
            {
                return CreateProcess(null, cmd, IntPtr.Zero, IntPtr.Zero, true, flags, block, folder, ref si, out pi);
            }
            finally
            {
                Marshal.FreeHGlobal(block);
            }
        }

        private static string Environment(string qemuFolder)
        {
            var vars = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (System.Collections.DictionaryEntry e in System.Environment.GetEnvironmentVariables()) vars[(string)e.Key] = (string)e.Value;
            vars.TryGetValue("PATH", out string path);
            vars["PATH"] = qemuFolder + ";" + path;
            var sb = new StringBuilder();
            foreach (var kv in vars) sb.Append(kv.Key).Append('=').Append(kv.Value).Append('\0');
            sb.Append('\0');
            return sb.ToString();
        }

        /// <summary>One argument quoted the way CreateProcess's C runtime reads it back.</summary>
        public static string Quote(string arg)
        {
            if (string.IsNullOrEmpty(arg)) return "\"\"";
            if (arg.IndexOfAny(new[] { ' ', '\t', '"' }) < 0) return arg;
            var sb = new StringBuilder("\"");
            int backslashes = 0;
            foreach (char ch in arg)
            {
                if (ch == '\\') { backslashes++; continue; }
                if (ch == '"') sb.Append('\\', backslashes * 2 + 1).Append('"');
                else sb.Append('\\', backslashes).Append(ch);
                backslashes = 0;
            }
            sb.Append('\\', backslashes * 2).Append('"');
            return sb.ToString();
        }

        /// <summary>True when process <paramref name="pid"/> runs and its program is <paramref name="exeName"/>
        /// (a qemu.pid left by a machine that ended may name a process that is now something else), and it was started at
        /// <paramref name="startedAt"/> when that is known.</summary>
        public static bool IsRunning(int pid, string exeName = "qemu-system-x86_64", DateTime? startedAt = null)
        {
            if (pid <= 0) return false;
            try
            {
                using var p = System.Diagnostics.Process.GetProcessById(pid);
                return !p.HasExited && (exeName == null || p.ProcessName.StartsWith(exeName, StringComparison.OrdinalIgnoreCase))
                    && (startedAt == null || (p.StartTime.ToUniversalTime() - startedAt.Value.ToUniversalTime()).Duration() < TimeSpan.FromMinutes(1));
            }
            catch
            {
                return false;
            }
        }

        /// <summary>The memory the process holds now, in bytes (2924C), or 0.</summary>
        public static long WorkingSet(int pid)
        {
            try
            {
                using var p = System.Diagnostics.Process.GetProcessById(pid);
                return p.WorkingSet64;
            }
            catch
            {
                return 0;
            }
        }

        /// <summary>The process id in qemu.pid, or 0.</summary>
        public static int ReadPid(string pidFile)
        {
            try
            {
                if (!File.Exists(pidFile)) return 0;
                using var fs = new FileStream(pidFile, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
                using var r = new StreamReader(fs);
                return int.TryParse(r.ReadToEnd().Trim(), out int pid) ? pid : 0;
            }
            catch
            {
                return 0;
            }
        }

        // ---- the window ----

        /// <summary>Brings the process's main window to the front; false when it has none.</summary>
        public static bool ShowWindowOf(int pid)
        {
            IntPtr found = IntPtr.Zero;
            EnumWindows((h, _) =>
            {
                GetWindowThreadProcessId(h, out uint owner);
                if (owner == pid && IsWindowVisible(h) && GetWindow(h, GW_OWNER) == IntPtr.Zero && GetWindowTextLength(h) > 0)
                {
                    found = h;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            if (found == IntPtr.Zero) return false;
            if (IsIconic(found)) ShowWindow(found, SW_RESTORE);
            SetForegroundWindow(found);
            return true;
        }

        private const uint CREATE_BREAKAWAY_FROM_JOB = 0x01000000;
        private const uint CREATE_NO_WINDOW = 0x08000000;
        private const uint CREATE_UNICODE_ENVIRONMENT = 0x00000400;
        private const uint CREATE_NEW_PROCESS_GROUP = 0x00000200;
        private const int STARTF_USESTDHANDLES = 0x00000100;
        private const uint FILE_APPEND_DATA = 0x0004;
        private const uint FILE_SHARE_READ = 1, FILE_SHARE_WRITE = 2, FILE_SHARE_DELETE = 4;
        private const uint OPEN_ALWAYS = 4;
        private const uint FILE_ATTRIBUTE_NORMAL = 0x80;
        private const uint GW_OWNER = 4;
        private const int SW_RESTORE = 9;

        [StructLayout(LayoutKind.Sequential)]
        private struct SECURITY_ATTRIBUTES { public int nLength; public IntPtr lpSecurityDescriptor; public int bInheritHandle; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct STARTUPINFO
        {
            public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
            public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
            public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct STARTUPINFOEX { public STARTUPINFO StartupInfo; public IntPtr lpAttributeList; }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        private const uint EXTENDED_STARTUPINFO_PRESENT = 0x00080000;
        private const int PROC_THREAD_ATTRIBUTE_HANDLE_LIST = 0x00020002;

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool CreateProcess(string app, StringBuilder commandLine, IntPtr processAttributes, IntPtr threadAttributes,
            bool inheritHandles, uint flags, IntPtr environment, string folder, ref STARTUPINFOEX si, out PROCESS_INFORMATION pi);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool InitializeProcThreadAttributeList(IntPtr list, int count, int flags, ref IntPtr size);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool UpdateProcThreadAttribute(IntPtr list, uint flags, IntPtr attribute, IntPtr value, IntPtr size, IntPtr previous, IntPtr returnSize);

        [DllImport("kernel32.dll")]
        private static extern void DeleteProcThreadAttributeList(IntPtr list);

        [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern SafeFileHandle CreateFile(string name, uint access, uint share, ref SECURITY_ATTRIBUTES sa, uint disposition, uint flags, IntPtr template);

        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextLength(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
    }
}
