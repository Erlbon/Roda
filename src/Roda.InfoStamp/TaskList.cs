// Roda addition (21 Dec 2026, cards 3960A-3968A). Licensed under the Apache License 2.0, like the rest of this tree.
// The task manager's readings: every running task with its parent, start time, private memory, CPU and disk use, and
// whether it has a window that does not answer. One call to NtQuerySystemInformation gives all of them for every task,
// protected ones too, without administrator rights; the managed Process class cannot give a parent or a start time for those.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace Roda.InfoStamp
{
    public sealed class RunningTask
    {
        public int Pid;
        public int ParentPid;
        public string Name = "";
        private string _title;
        /// <summary>What the program calls itself ("Google Chrome"); the task's name until someone has looked it up.</summary>
        public string Title { get => _title ?? Name; set => _title = value; }
        /// <summary>The program file; null when the task has none.</summary>
        public string File;
        /// <summary>The account the task runs as and the company its file names; null until read, and when Windows does not say.</summary>
        public string User, Publisher;
        public string Group = TaskGroup.Yours;
        /// <summary>When the task started (local time); null when Windows gives none.</summary>
        public DateTime? Started;
        public long CpuTicks;
        /// <summary>The private working set: the number Windows Task Manager shows as Memory.</summary>
        public ulong PrivateBytes;
        public int Threads;
        public int SessionId;
        /// <summary>Bytes read and written so far. Windows counts reads from its file cache and from pipes here too, so it is close to
        /// the disk use, not exactly it; its "other" bytes (network, device control) are left out.</summary>
        public ulong IoBytes;
        /// <summary>The share of the whole machine's CPU used since the last reading (0 to 1).</summary>
        public double CpuShare;
        public double DiskBytesPerSecond;
        public bool HasWindow;
        public bool NotResponding;
    }

    /// <summary>Reads the tasks; one instance keeps the last reading so the next one can give rates.</summary>
    public sealed class TaskSampler
    {
        private Dictionary<int, RunningTask> _before = new Dictionary<int, RunningTask>();
        private DateTime _beforeAt;

        public List<RunningTask> Read()
        {
            var tasks = TaskList.Take();
            var windows = TaskWindows.Read();
            DateTime at = DateTime.UtcNow;
            double seconds = (at - _beforeAt).TotalSeconds;
            long machineTicks = (long)(Math.Max(1, (at - _beforeAt).Ticks) * (double)Environment.ProcessorCount);
            foreach (RunningTask t in tasks)
            {
                t.HasWindow = windows.WithWindow.Contains(t.Pid);
                t.NotResponding = windows.NotResponding.Contains(t.Pid);
                if (_before.TryGetValue(t.Pid, out RunningTask then) && then.Started == t.Started && seconds > 0 && seconds < 30)
                {
                    t.CpuShare = Math.Min(1, Math.Max(0, (double)(t.CpuTicks - then.CpuTicks) / machineTicks));
                    if (t.IoBytes >= then.IoBytes) t.DiskBytesPerSecond = (t.IoBytes - then.IoBytes) / seconds;
                }
            }
            _before = new Dictionary<int, RunningTask>();
            foreach (RunningTask t in tasks) _before[t.Pid] = t;
            _beforeAt = at;
            return tasks;
        }
    }

    public static class TaskList
    {
        private const int SystemProcessInformation = 5;
        private const int InfoLengthMismatch = unchecked((int)0xC0000004);

        [DllImport("ntdll.dll")]
        private static extern int NtQuerySystemInformation(int infoClass, IntPtr buffer, int length, out int returnLength);

        /// <summary>Every task Windows reports, the idle process left out. A task's CPU and disk rates are not filled in here.</summary>
        public static List<RunningTask> Take()
        {
            int size = 1 << 20;
            IntPtr buffer = Marshal.AllocHGlobal(size);
            try
            {
                int status;
                while ((status = NtQuerySystemInformation(SystemProcessInformation, buffer, size, out int needed)) == InfoLengthMismatch)
                {
                    size = Math.Max(size * 2, needed + (1 << 16));
                    Marshal.FreeHGlobal(buffer);
                    buffer = Marshal.AllocHGlobal(size);
                }
                if (status != 0) throw new InvalidOperationException("NtQuerySystemInformation failed: 0x" + status.ToString("X"));
                return Parse(buffer);
            }
            finally
            {
                Marshal.FreeHGlobal(buffer);
            }
        }

        // SYSTEM_PROCESS_INFORMATION on x64 (offsets in bytes): 0 NextEntryOffset, 4 NumberOfThreads, 8 WorkingSetPrivateSize,
        // 32 CreateTime, 40 UserTime, 48 KernelTime, 56 ImageName (Length; the buffer pointer at 64), 80 UniqueProcessId,
        // 88 InheritedFromUniqueProcessId, 100 SessionId, 232 ReadTransferCount, 240 WriteTransferCount.
        private static List<RunningTask> Parse(IntPtr buffer)
        {
            var list = new List<RunningTask>();
            long offset = 0;
            while (true)
            {
                IntPtr entry = buffer + (int)offset;
                int pid = (int)Marshal.ReadIntPtr(entry, 80);
                if (pid != 0)
                {
                    int nameBytes = (ushort)Marshal.ReadInt16(entry, 56);
                    IntPtr nameAt = Marshal.ReadIntPtr(entry, 64);
                    string name = nameBytes > 0 ? Marshal.PtrToStringUni(nameAt, nameBytes / 2) : "System";
                    if (name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) name = name.Substring(0, name.Length - 4);
                    long created = Marshal.ReadInt64(entry, 32);
                    list.Add(new RunningTask
                    {
                        Pid = pid,
                        ParentPid = (int)Marshal.ReadIntPtr(entry, 88),
                        Name = name,
                        Started = created > 0 ? DateTime.FromFileTimeUtc(created).ToLocalTime() : (DateTime?)null,
                        CpuTicks = Marshal.ReadInt64(entry, 40) + Marshal.ReadInt64(entry, 48),
                        PrivateBytes = (ulong)Marshal.ReadInt64(entry, 8),
                        Threads = Marshal.ReadInt32(entry, 4),
                        SessionId = Marshal.ReadInt32(entry, 100),
                        IoBytes = (ulong)Marshal.ReadInt64(entry, 232) + (ulong)Marshal.ReadInt64(entry, 240),
                    });
                }
                int next = Marshal.ReadInt32(entry, 0);
                if (next == 0) break;
                offset += next;
            }
            return list;
        }
    }

    /// <summary>Which tasks have a window of their own (the kind a gentle end can ask to close), and which of those do not answer.</summary>
    public static class TaskWindows
    {
        public sealed class Result
        {
            public readonly HashSet<int> WithWindow = new HashSet<int>();
            public readonly HashSet<int> NotResponding = new HashSet<int>();
        }

        private delegate bool EnumProc(IntPtr window, IntPtr parameter);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr parameter);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr window);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr window, uint command);
        [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr window);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out int pid);
        [DllImport("user32.dll")] private static extern bool IsHungAppWindow(IntPtr window);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr window, int index);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindowAsync(IntPtr window, int command);
        [DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr window);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern void SwitchToThisWindow(IntPtr window, bool altTab);

        private const int SwRestore = 9;
        private const uint GwOwner = 4;
        private const int GwlExStyle = -20;
        private const long WsExToolWindow = 0x80;
        private const uint WmClose = 0x0010;

        private static void Each(Action<IntPtr, int> action)
        {
            EnumWindows((window, _) =>
            {
                if (IsWindowVisible(window) && GetWindow(window, GwOwner) == IntPtr.Zero && GetWindowTextLength(window) > 0
                    && (GetWindowLongPtr(window, GwlExStyle).ToInt64() & WsExToolWindow) == 0)
                {
                    GetWindowThreadProcessId(window, out int pid);
                    action(window, pid);
                }
                return true;
            }, IntPtr.Zero);
        }

        public static Result Read()
        {
            var result = new Result();
            Each((window, pid) =>
            {
                result.WithWindow.Add(pid);
                if (IsHungAppWindow(window)) result.NotResponding.Add(pid);
            });
            return result;
        }

        /// <summary>Puts the task in front of the other programs, with its minimised windows open, so that what it asks when it is
        /// told to close is seen. Windows lets only the program in front do this.</summary>
        public static void BringToFront(int pid)
        {
            bool first = true;   // the uppermost of its windows; from then on the task itself may put a window in front
            Each((window, owner) =>
            {
                if (owner != pid) return;
                if (IsIconic(window)) ShowWindowAsync(window, SwRestore);
                if (first && !SetForegroundWindow(GetLastActivePopup(window))) SwitchToThisWindow(window, true);
                first = false;
            });
        }

        /// <summary>Asks every window of the task to close, as its close button does; the number of windows asked.</summary>
        public static int AskToClose(int pid)
        {
            int asked = 0;
            Each((window, owner) =>
            {
                if (owner == pid && PostMessage(window, WmClose, IntPtr.Zero, IntPtr.Zero)) asked++;
            });
            return asked;
        }
    }
}
