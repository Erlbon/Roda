// Roda addition (new file, 7 Dec 2026, 1991B, 2190B, 2191A). Licensed under the Apache License 2.0.
// Memory and processor use of a program on a feature desktop's bar, shown while the pointer rests on it. A program is
// the window's process and every process it started, added up, as Task Manager's group line (2191A). Memory is the
// private working set (Task Manager's "Memory" column); processor is a share of the whole PC. Read only while the
// box is shown, once a second.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Runtime.InteropServices;

namespace Roda.FeatureDesktops
{
    /// <summary>Where a program on the bar is and what it does (2190B), for the second line of the hover box.</summary>
    public sealed class ProgramState
    {
        public FeatureLayout Layout { get; set; }
        public bool OnThisScreen { get; set; } = true;
        public bool Minimised { get; set; }
        public bool Large { get; set; }
        public bool Front { get; set; }
        public bool Slowed { get; set; }
        /// <summary>True playing, false paused, null not a player Windows' media controls know of.</summary>
        public bool? Playing { get; set; }
    }

    public static class ProgramFigures
    {
        /// <summary>The process and all its descendants. Pairs are (process id, parent id); a loop in the pairs (a
        /// parent id reused by Windows) ends the walk instead of hanging it.</summary>
        public static HashSet<uint> Tree(uint root, IEnumerable<(uint Pid, uint Parent)> processes)
        {
            var children = new Dictionary<uint, List<uint>>();
            foreach (var (pid, parent) in processes)
            {
                if (pid == 0 || pid == parent) continue;
                if (!children.TryGetValue(parent, out List<uint> list)) children[parent] = list = new List<uint>();
                list.Add(pid);
            }
            var found = new HashSet<uint>();
            if (root == 0) return found;
            var todo = new Stack<uint>();
            todo.Push(root);
            while (todo.Count > 0)
            {
                uint p = todo.Pop();
                if (!found.Add(p)) continue;
                if (children.TryGetValue(p, out List<uint> kids))
                    foreach (uint k in kids) todo.Push(k);
            }
            return found;
        }

        /// <summary>Processor use as a share of the whole PC, in percent.</summary>
        public static double CpuPercent(TimeSpan cpuUsed, TimeSpan wallTime, int processors)
        {
            if (wallTime <= TimeSpan.Zero || processors <= 0 || cpuUsed < TimeSpan.Zero) return 0;
            return Math.Min(100, cpuUsed.TotalMilliseconds / (wallTime.TotalMilliseconds * processors) * 100);
        }

        public static string Memory(ulong bytes)
        {
            double mb = bytes / (1024.0 * 1024.0);
            if (mb >= 1024) return (mb / 1024).ToString("0.0", CultureInfo.InvariantCulture) + " GB";
            return Math.Round(mb).ToString("0", CultureInfo.InvariantCulture) + " MB";
        }

        public static string Processor(double? percent)
        {
            if (percent == null) return "…";
            double p = percent.Value;
            return (p < 10 ? p.ToString("0.0", CultureInfo.InvariantCulture) : Math.Round(p).ToString("0", CultureInfo.InvariantCulture)) + " %";
        }

        /// <summary>The line under the figures: where it is and its state (2190B).</summary>
        public static string StateLine(ProgramState s)
        {
            string where;
            if (!s.OnThisScreen) where = "On another screen";
            else if (s.Minimised) where = "Minimised";
            else if (s.Layout == FeatureLayout.Grid) where = "In the grid";
            else if (s.Layout == FeatureLayout.LargeWithStrip) where = s.Large ? "Large" : "In the strip";
            else where = s.Front ? "In front" : "Behind";
            var parts = new List<string> { where + (s.Slowed ? ", efficiency mode" : "") };
            if (s.Playing == true) parts.Add("playing");
            else if (s.Playing == false) parts.Add("paused");
            return string.Join(" · ", parts);
        }
    }

    /// <summary>Reads the figures. Keeps the last processor reading of each process, so the share is over the time
    /// since the last reading; the first reading of a program has no share yet.</summary>
    public sealed class FigureReader
    {
        private readonly Dictionary<uint, (long Cpu, DateTime At)> _last = new Dictionary<uint, (long, DateTime)>();

        public (ulong Memory, double? Cpu) Read(uint rootPid)
        {
            HashSet<uint> tree = ProgramFigures.Tree(rootPid, Snapshot());
            ulong memory = 0;
            long cpuUsed = 0;
            double wallMs = 0;
            bool any = false;
            DateTime now = DateTime.UtcNow;
            foreach (uint pid in tree)
            {
                IntPtr h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION | PROCESS_VM_READ, false, pid);
                if (h == IntPtr.Zero) h = Native.OpenProcess(Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (h == IntPtr.Zero) continue;
                try
                {
                    var mc = new PROCESS_MEMORY_COUNTERS_EX2 { cb = (uint)Marshal.SizeOf<PROCESS_MEMORY_COUNTERS_EX2>() };
                    if (K32GetProcessMemoryInfo(h, ref mc, mc.cb)) memory += (ulong)mc.PrivateWorkingSetSize;
                    if (GetProcessTimes(h, out _, out _, out long kernel, out long user))
                    {
                        long cpu = kernel + user;
                        if (_last.TryGetValue(pid, out var before))
                        {
                            cpuUsed += Math.Max(0, cpu - before.Cpu);
                            wallMs = Math.Max(wallMs, (now - before.At).TotalMilliseconds);
                            any = true;
                        }
                        _last[pid] = (cpu, now);
                    }
                }
                finally { Native.CloseHandle(h); }
            }
            foreach (uint gone in _last.Keys.Where(p => !tree.Contains(p)).ToList()) _last.Remove(gone);
            double? share = any ? ProgramFigures.CpuPercent(TimeSpan.FromTicks(cpuUsed), TimeSpan.FromMilliseconds(wallMs), Environment.ProcessorCount) : null;
            return (memory, share);
        }

        public void Forget() => _last.Clear();

        private static List<(uint, uint)> Snapshot()
        {
            var list = new List<(uint, uint)>();
            IntPtr snap = CreateToolhelp32Snapshot(TH32CS_SNAPPROCESS, 0);
            if (snap == IntPtr.Zero || snap == new IntPtr(-1)) return list;
            try
            {
                var e = new PROCESSENTRY32W { dwSize = (uint)Marshal.SizeOf<PROCESSENTRY32W>() };
                if (Process32FirstW(snap, ref e))
                {
                    do list.Add((e.th32ProcessID, e.th32ParentProcessID));
                    while (Process32NextW(snap, ref e));
                }
            }
            finally { Native.CloseHandle(snap); }
            return list;
        }

        private const uint PROCESS_VM_READ = 0x0010;
        private const uint TH32CS_SNAPPROCESS = 0x2;

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_MEMORY_COUNTERS_EX2
        {
            public uint cb, PageFaultCount;
            public UIntPtr PeakWorkingSetSize, WorkingSetSize, QuotaPeakPagedPoolUsage, QuotaPagedPoolUsage,
                QuotaPeakNonPagedPoolUsage, QuotaNonPagedPoolUsage, PagefileUsage, PeakPagefileUsage, PrivateUsage,
                PrivateWorkingSetSize, SharedCommitUsage;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PROCESSENTRY32W
        {
            public uint dwSize, cntUsage, th32ProcessID;
            public IntPtr th32DefaultHeapID;
            public uint th32ModuleID, cntThreads, th32ParentProcessID;
            public int pcPriClassBase;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string szExeFile;
        }

        [DllImport("kernel32.dll")] private static extern bool K32GetProcessMemoryInfo(IntPtr process, ref PROCESS_MEMORY_COUNTERS_EX2 counters, uint size);
        [DllImport("kernel32.dll")] private static extern bool GetProcessTimes(IntPtr process, out long creation, out long exit, out long kernel, out long user);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint pid);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool Process32FirstW(IntPtr snap, ref PROCESSENTRY32W entry);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool Process32NextW(IntPtr snap, ref PROCESSENTRY32W entry);
    }
}
