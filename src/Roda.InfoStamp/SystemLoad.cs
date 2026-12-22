// Roda addition (16 Dec 2026, 3184B). Licensed under the Apache License 2.0.
// One reader of the CPU's load and the memory, shared by the info stamp and the menu bar's CPU and RAM item: once a second
// while either asks for it (Acquire/Release), so the same two Windows calls are made in one place.

using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Roda.InfoStamp
{
    public sealed class SystemLoad
    {
        public static readonly SystemLoad Instance = new SystemLoad();

        private const int History = 60;

        private readonly object _lock = new object();
        private readonly double[] _cpu = new double[History], _memory = new double[History], _disk = new double[History];
        private int _users, _count, _next;
        private long _lastIdle, _lastBusy;
        private ulong _memoryTotal, _memoryUsed;
        private Timer _timer;

        /// <summary>Raised on a timer thread after each reading; a listener moves to its own thread.</summary>
        public event Action Changed;

        /// <summary>The share of the last second the CPU was busy (0 to 1), or null before the second reading.</summary>
        public double? Cpu
        {
            get { lock (_lock) return _count == 0 ? (double?)null : _cpu[(_next + History - 1) % History]; }
        }

        /// <summary>The mean over the last readings (up to the given number of seconds), or null before the second reading.</summary>
        public double? CpuAverage(int seconds)
        {
            lock (_lock)
            {
                int n = Math.Min(Math.Min(seconds, _count), History);
                if (n <= 0) return null;
                double sum = 0;
                for (int i = 1; i <= n; i++) sum += _cpu[(_next + History - i) % History];
                return sum / n;
            }
        }

        public ulong MemoryTotal { get { lock (_lock) return _memoryTotal; } }

        public ulong MemoryUsed { get { lock (_lock) return _memoryUsed; } }

        public void Acquire()
        {
            lock (_lock)
            {
                if (_users++ > 0) return;
                _count = 0;
                _next = 0;
                _lastIdle = _lastBusy = 0;
                _timer = new Timer(_ => Sample(), null, 0, 1000);
            }
        }

        public void Release()
        {
            lock (_lock)
            {
                if (_users == 0 || --_users > 0) return;
                _timer?.Dispose();
                _timer = null;
            }
        }

        /// <summary>The share of the time the CPU was busy between two readings of GetSystemTimes; null when no time passed.</summary>
        public static double? CpuShare(long idleBefore, long busyBefore, long idleNow, long busyNow)
        {
            long dIdle = idleNow - idleBefore, dBusy = busyNow - busyBefore;
            if (dIdle + dBusy <= 0) return null;
            return (double)dBusy / (dIdle + dBusy);
        }

        public static bool TryReadMemory(out ulong total, out ulong available)
        {
            var m = new MEMORYSTATUSEX { dwLength = (uint)Marshal.SizeOf<MEMORYSTATUSEX>() };
            bool ok = GlobalMemoryStatusEx(ref m);
            total = ok ? m.ullTotalPhys : 0;
            available = ok ? m.ullAvailPhys : 0;
            return ok;
        }

        /// <summary>The last readings of the CPU's busy share (0 to 1), oldest first, up to a minute.</summary>
        public double[] CpuHistory() => Copy(_cpu);

        /// <summary>The last readings of the share of the memory in use (0 to 1), oldest first.</summary>
        public double[] MemoryHistory() => Copy(_memory);

        /// <summary>The last readings of the busiest disk's active share (0 to 1), oldest first.</summary>
        public double[] DiskHistory() => Copy(_disk);

        private double[] Copy(double[] ring)
        {
            lock (_lock)
            {
                var copy = new double[_count];
                for (int i = 0; i < _count; i++) copy[i] = ring[(_next + History - _count + i) % History];
                return copy;
            }
        }

        private void Sample()
        {
            double disk = DiskLoad.ActiveMax() ?? 0;
            lock (_lock)
            {
                if (TryReadMemory(out ulong total, out ulong available))
                {
                    _memoryTotal = total;
                    _memoryUsed = total - available;
                }
                if (GetSystemTimes(out long idle, out long kernel, out long user))
                {
                    long busy = kernel + user - idle;   // kernel time includes the idle time
                    bool first = _lastIdle == 0 && _lastBusy == 0;
                    double? share = first ? null : CpuShare(_lastIdle, _lastBusy, idle, busy);
                    _lastIdle = idle;
                    _lastBusy = busy;
                    if (share.HasValue)
                    {
                        _cpu[_next] = share.Value;
                        _memory[_next] = _memoryTotal == 0 ? 0 : (double)_memoryUsed / _memoryTotal;
                        _disk[_next] = disk;
                        _next = (_next + 1) % History;
                        if (_count < History) _count++;
                    }
                }
            }
            Changed?.Invoke();
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct MEMORYSTATUSEX
        {
            public uint dwLength;
            public uint dwMemoryLoad;
            public ulong ullTotalPhys;
            public ulong ullAvailPhys;
            public ulong ullTotalPageFile;
            public ulong ullAvailPageFile;
            public ulong ullTotalVirtual;
            public ulong ullAvailVirtual;
            public ulong ullAvailExtendedVirtual;
        }

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GlobalMemoryStatusEx(ref MEMORYSTATUSEX buffer);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetSystemTimes(out long idle, out long kernel, out long user);
    }
}
