// Roda addition (new file, 7 Dec 2026, 1991B). Licensed under the Apache License 2.0.
// Programs on a feature screen that are behind the one in front (layout Front), or in the strip (layout One large with
// a strip), run in Windows' efficiency mode: idle priority and the power-saving quality of service, as Task Manager's
// "Efficiency mode" sets them. They are never frozen, and get full speed back as soon as they come forward, leave the
// screen, the screen stops being a feature desktop, or Roda stops. In the grid every program is seen, so none is slowed.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using ManagedShell.Common.Logging;

namespace Roda.FeatureDesktops
{
    public sealed partial class FeatureDesktopHost
    {
        /// <summary>Process ids slowed by Roda, with the priority class each had before.</summary>
        private readonly Dictionary<uint, uint> _slowed = new Dictionary<uint, uint>();

        [StructLayout(LayoutKind.Sequential)]
        private struct PROCESS_POWER_THROTTLING_STATE { public uint Version, ControlMask, StateMask; }

        private const int ProcessPowerThrottling = 4;
        private const uint PROCESS_POWER_THROTTLING_EXECUTION_SPEED = 1;
        private const uint IDLE_PRIORITY_CLASS = 0x40;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool SetProcessInformation(IntPtr process, int infoClass, ref PROCESS_POWER_THROTTLING_STATE info, int size);

        [DllImport("kernel32.dll", SetLastError = true)] private static extern uint GetPriorityClass(IntPtr process);
        [DllImport("kernel32.dll", SetLastError = true)] private static extern bool SetPriorityClass(IntPtr process, uint priority);

        /// <summary>The windows that keep full speed on a desktop: the one in front (Front), the large one (strip
        /// layout), or all of them (Grid, by hand).</summary>
        public static IEnumerable<IntPtr> FullSpeed(FeatureLayout layout, IReadOnlyList<IntPtr> laidOut, IntPtr front, IntPtr large)
        {
            switch (layout)
            {
                case FeatureLayout.Grid:
                case FeatureLayout.ByHand: return laidOut;
                case FeatureLayout.LargeWithStrip: return large == IntPtr.Zero ? Array.Empty<IntPtr>() : new[] { large };
                default: return front == IntPtr.Zero ? Array.Empty<IntPtr>() : new[] { front };
            }
        }

        /// <summary>1991B, the AI desktop's rule for every kind (Throttle.Plan): a process is slowed only when every
        /// window it shows, on any screen, waits behind the large one of a feature desktop. So a browser that also has a
        /// window in use elsewhere is never slowed. Roda itself never is.</summary>
        private void Efficiency(List<IntPtr> top, ISet<long> behind)
        {
            var visible = top.Where(w => !Native.IsIconic(w)).Select(w => ((int)ProcessOf(w), w.ToInt64())).ToList();
            HashSet<int> plan = Throttle.Plan(visible, behind.ToList(), Environment.ProcessId);
            SetEfficiency(new HashSet<uint>(plan.Select(p => (uint)p)));
            foreach (var (pid, window) in visible)
                if (_slowed.TryGetValue((uint)pid, out uint before)) Native.SetProp(new IntPtr(window), SpeedNote, new IntPtr(before));
        }

        /// <summary>Sets efficiency mode on the processes in <paramref name="slow"/> and gives full speed back to every
        /// other process Roda slowed. A process with one window at full speed is not slowed.</summary>
        private void SetEfficiency(ISet<uint> slow)
        {
            foreach (uint pid in _slowed.Keys.Where(p => !slow.Contains(p)).ToList()) FullSpeedBack(pid);
            foreach (uint pid in slow)
            {
                if (_slowed.ContainsKey(pid) || pid == (uint)Environment.ProcessId) continue;
                IntPtr h = Native.OpenProcess(Native.PROCESS_SET_INFORMATION | Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
                if (h == IntPtr.Zero) continue;   // runs as administrator, or is gone: left as it is
                try
                {
                    uint before = GetPriorityClass(h);
                    var state = new PROCESS_POWER_THROTTLING_STATE
                    {
                        Version = 1,
                        ControlMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                        StateMask = PROCESS_POWER_THROTTLING_EXECUTION_SPEED,
                    };
                    bool eco = SetProcessInformation(h, ProcessPowerThrottling, ref state, Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
                    bool idle = before != 0 && SetPriorityClass(h, IDLE_PRIORITY_CLASS);
                    if (eco || idle) _slowed[pid] = before;
                }
                finally { Native.CloseHandle(h); }
            }
        }

        private void FullSpeedBack(uint pid)
        {
            if (!_slowed.TryGetValue(pid, out uint before)) return;
            _slowed.Remove(pid);
            PutSpeedBack(pid, before);
        }

        private static void PutSpeedBack(uint pid, uint before)
        {
            EnumWindows((w, p) => { if (ProcessOf(w) == pid) Native.RemoveProp(w, SpeedNote); return true; }, IntPtr.Zero);
            IntPtr h = Native.OpenProcess(Native.PROCESS_SET_INFORMATION | Native.PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return;   // gone
            try
            {
                // back to Windows deciding, as before Roda touched it
                var state = new PROCESS_POWER_THROTTLING_STATE { Version = 1, ControlMask = 0, StateMask = 0 };
                SetProcessInformation(h, ProcessPowerThrottling, ref state, Marshal.SizeOf<PROCESS_POWER_THROTTLING_STATE>());
                if (before != 0 && GetPriorityClass(h) == IDLE_PRIORITY_CLASS) SetPriorityClass(h, before);
            }
            catch (Exception ex) { ShellLogger.Warning("Feature desktops: full speed back for " + pid + ": " + ex.Message); }
            finally { Native.CloseHandle(h); }
        }

        private void AllFullSpeedBack()
        {
            foreach (uint pid in _slowed.Keys.ToList()) FullSpeedBack(pid);
        }

        private static uint ProcessOf(IntPtr hwnd)
        {
            Native.GetWindowThreadProcessId(hwnd, out uint pid);
            return pid;
        }
    }
}
