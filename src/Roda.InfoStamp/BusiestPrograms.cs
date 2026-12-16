// Roda addition (16 Dec 2026, 3182A). Licensed under the Apache License 2.0.
// The CPU and RAM item's hover list: the busiest programs by CPU and by memory. Two readings of the running processes a
// second or so apart give each program's CPU share; processes of one program (many Chrome processes) count together.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;

namespace Roda.InfoStamp
{
    public readonly record struct ProcessSample(int Id, string Name, long CpuTicks, ulong Bytes);

    public readonly record struct ProgramUse(string Name, double Cpu, ulong Bytes);

    public static class BusiestPrograms
    {
        /// <summary>Every process Windows lets us read (a protected one is left out), with its CPU time so far and its working set.</summary>
        public static List<ProcessSample> Take()
        {
            var list = new List<ProcessSample>();
            foreach (Process p in Process.GetProcesses())
            {
                using (p)
                {
                    try
                    {
                        if (p.Id <= 4) continue;   // Idle and System
                        list.Add(new ProcessSample(p.Id, p.ProcessName, p.TotalProcessorTime.Ticks, (ulong)p.WorkingSet64));
                    }
                    catch (Exception e) when (e is InvalidOperationException || e is System.ComponentModel.Win32Exception)
                    {
                        // protected, or gone while we looked
                    }
                }
            }
            return list;
        }

        /// <summary>
        /// The programs by CPU (share of the whole machine, 0 to 1, between the two readings) and by memory now. A process
        /// that was not in the first reading has no CPU share yet.
        /// </summary>
        public static (List<ProgramUse> ByCpu, List<ProgramUse> ByMemory) Top(
            IReadOnlyList<ProcessSample> before, IReadOnlyList<ProcessSample> after, TimeSpan elapsed, int processors, int count)
        {
            var then = before.ToDictionary(s => s.Id, s => s.CpuTicks);
            double machineTicks = Math.Max(1, elapsed.Ticks) * Math.Max(1, processors);
            var programs = after
                .GroupBy(s => s.Name, StringComparer.OrdinalIgnoreCase)
                .Select(g => new ProgramUse(
                    g.Key,
                    g.Sum(s => then.TryGetValue(s.Id, out long t) ? Math.Max(0, s.CpuTicks - t) : 0) / machineTicks,
                    (ulong)g.Sum(s => (long)s.Bytes)))
                .ToList();
            return (programs.Where(p => p.Cpu > 0).OrderByDescending(p => p.Cpu).Take(count).ToList(),
                    programs.OrderByDescending(p => p.Bytes).Take(count).ToList());
        }
    }
}
