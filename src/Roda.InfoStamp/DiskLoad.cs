// Roda addition (21 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Ported from NABIZ (MIT, copyright (c) 2026 Alperen, https://github.com/Alperendmr/NABIZ-Advanced-Task-Manager),
// Hardware.cs, class DiskPdh: the notice is in THIRD-PARTY-NOTICES.md. Comments translated and the code trimmed.
// How busy the busiest physical disk is, from Windows' performance counters (pdh.dll): active time = 100 - idle time.

using System;
using System.Runtime.InteropServices;

namespace Roda.InfoStamp
{
    public static class DiskLoad
    {
        [StructLayout(LayoutKind.Explicit)]
        private struct FmtValue
        {
            [FieldOffset(0)] public uint CStatus;
            [FieldOffset(8)] public double Double;
        }

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhOpenQuery(string source, IntPtr user, out IntPtr query);

        [DllImport("pdh.dll", CharSet = CharSet.Unicode)]
        private static extern uint PdhAddEnglishCounter(IntPtr query, string path, IntPtr user, out IntPtr counter);

        [DllImport("pdh.dll")]
        private static extern uint PdhCollectQueryData(IntPtr query);

        [DllImport("pdh.dll", EntryPoint = "PdhGetFormattedCounterArrayW", CharSet = CharSet.Unicode)]
        private static extern uint PdhGetFormattedCounterArray(IntPtr counter, uint format, ref int size, ref int count, IntPtr buffer);

        private const uint PdhFmtDouble = 0x200;
        private const uint PdhMoreData = 0x800007D2;

        private static IntPtr _query, _counter;
        private static bool _failed;

        /// <summary>The share (0 to 1) of the last reading's time that the busiest physical disk was active; null when Windows
        /// gives no reading (the first call only opens the query, a counter needs two readings).</summary>
        public static double? ActiveMax()
        {
            if (_failed) return null;
            try
            {
                if (_query == IntPtr.Zero)
                {
                    // LiberNT loads the counter DLLs anew for each reading and keeps memory for every such load (its
                    // ntdll never frees a thread's old TLS vector): a reference held here keeps them loaded.
                    foreach (string dll in new[] { "perfos.dll", "perfdisk.dll", "perfproc.dll", "perfctrs.dll" })
                        NativeLibrary.TryLoad(dll, typeof(DiskLoad).Assembly, DllImportSearchPath.System32, out _);
                    if (PdhOpenQuery(null, IntPtr.Zero, out _query) != 0
                        || PdhAddEnglishCounter(_query, @"\PhysicalDisk(*)\% Idle Time", IntPtr.Zero, out _counter) != 0)
                    {
                        _failed = true;
                        return null;
                    }
                    PdhCollectQueryData(_query);
                    return null;
                }
                if (PdhCollectQueryData(_query) != 0) return null;
                int size = 0, count = 0;
                if (PdhGetFormattedCounterArray(_counter, PdhFmtDouble, ref size, ref count, IntPtr.Zero) != PdhMoreData || size <= 0) return null;
                IntPtr buffer = Marshal.AllocHGlobal(size);
                try
                {
                    if (PdhGetFormattedCounterArray(_counter, PdhFmtDouble, ref size, ref count, buffer) != 0) return null;
                    const int itemSize = 24;   // name pointer (with padding) + PDH_FMT_COUNTERVALUE (16 bytes, 8-aligned)
                    double? best = null;
                    for (int i = 0; i < count; i++)
                    {
                        IntPtr item = buffer + i * itemSize;
                        if ((Marshal.PtrToStringUni(Marshal.ReadIntPtr(item)) ?? "") == "_Total") continue;
                        var value = Marshal.PtrToStructure<FmtValue>(item + 8);
                        if (value.CStatus > 1) continue;   // 0 and 1 are valid data
                        double active = 1 - Math.Min(100, Math.Max(0, value.Double)) / 100;
                        best = best.HasValue ? Math.Max(best.Value, active) : active;
                    }
                    return best;
                }
                finally
                {
                    Marshal.FreeHGlobal(buffer);
                }
            }
            catch (Exception e) when (e is DllNotFoundException || e is EntryPointNotFoundException || e is AccessViolationException)
            {
                _failed = true;
                return null;
            }
        }
    }
}
