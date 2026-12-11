// Roda addition (11 Dec 2026, 1629B; Erlend: "Screen brightness can also go here. And airplane mode"). Licensed under
// the Apache License 2.0, like the rest of this tree. The Windows side of the search fields' "bri 60" and
// "airplane on" commands (the rules are Roda.Common.QuickCommands).

using System;
using System.Collections.Generic;
using System.Management;
using System.Runtime.InteropServices;
using ManagedShell.Common.Logging;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The brightness of every screen that lets a program set it: a laptop's own screen through WMI (as Windows' own
    /// slider does), and external monitors through DDC/CI (the monitor's own setting, over the cable; most monitors
    /// allow it, some have it switched off in their menu). Slow on external monitors (a tenth of a second or more
    /// each), so call it off the UI thread.
    /// </summary>
    public static class ScreenBrightness
    {
        /// <summary>Sets every screen it can to <paramref name="percent"/> (0 to 100); returns how many it set.</summary>
        public static int Set(int percent)
        {
            percent = Math.Max(0, Math.Min(100, percent));
            return SetBuiltIn(percent) + SetExternal(percent);
        }

        private static int SetBuiltIn(int percent)
        {
            int done = 0;
            try
            {
                var scope = new ManagementScope(@"\\.\root\WMI");
                using var searcher = new ManagementObjectSearcher(scope, new SelectQuery("WmiMonitorBrightnessMethods"));
                foreach (ManagementObject m in searcher.Get())
                {
                    using (m)
                    {
                        m.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)percent });
                        done++;
                    }
                }
            }
            catch (Exception ex)
            {
                // a desktop PC has no such screen: WMI says "not supported"
                ShellLogger.Info("Brightness: no built-in screen to set (" + ex.Message + ")");
            }
            return done;
        }

        private static int SetExternal(int percent)
        {
            int done = 0;
            var monitors = new List<IntPtr>();
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr h, IntPtr dc, ref RECT r, IntPtr data) =>
            {
                monitors.Add(h);
                return true;
            }, IntPtr.Zero);

            foreach (IntPtr monitor in monitors)
            {
                if (!GetNumberOfPhysicalMonitorsFromHMONITOR(monitor, out uint count) || count == 0) continue;
                var physical = new PHYSICAL_MONITOR[count];
                if (!GetPhysicalMonitorsFromHMONITOR(monitor, count, physical)) continue;
                try
                {
                    foreach (PHYSICAL_MONITOR p in physical)
                    {
                        // a laptop's own screen answers no here, so it is not set twice
                        if (!GetMonitorBrightness(p.hPhysicalMonitor, out uint min, out uint _, out uint max) || max <= min)
                            continue;
                        uint value = min + (uint)Math.Round((max - min) * percent / 100.0);
                        if (SetMonitorBrightness(p.hPhysicalMonitor, value)) done++;
                    }
                }
                catch (Exception ex)
                {
                    ShellLogger.Info("Brightness: a monitor did not answer (" + ex.Message + ")");
                }
                finally
                {
                    DestroyPhysicalMonitors(count, physical);
                }
            }
            return done;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
        }

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetNumberOfPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, out uint count);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetPhysicalMonitorsFromHMONITOR(IntPtr hMonitor, uint count, [Out] PHYSICAL_MONITOR[] monitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool DestroyPhysicalMonitors(uint count, PHYSICAL_MONITOR[] monitors);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetMonitorBrightness(IntPtr monitor, out uint min, out uint current, out uint max);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool SetMonitorBrightness(IntPtr monitor, uint brightness);
    }

    /// <summary>
    /// Airplane mode, switched the way the switch in Windows' quick settings does it: through Windows' radio manager
    /// (RadioManagementAPI). Windows does not document it, so every call may fail; the caller then opens Windows' own
    /// airplane mode page. UI thread (the manager is a COM object).
    /// </summary>
    public static class AirplaneMode
    {
        /// <summary>Whether airplane mode is on; null when Windows does not say.</summary>
        public static bool? IsOn()
        {
            IRadioManager manager = null;
            try
            {
                manager = (IRadioManager)new RadioManagementApi();
                if (manager.GetSystemRadioState(out int radiosOn, out int _, out int _) != 0) return null;
                return radiosOn == 0;   // the radios are on when airplane mode is off
            }
            catch (Exception ex)
            {
                ShellLogger.Info("Airplane mode: could not read it (" + ex.Message + ")");
                return null;
            }
            finally
            {
                if (manager != null) Marshal.ReleaseComObject(manager);
            }
        }

        /// <summary>Turns airplane mode on or off; false when Windows would not.</summary>
        public static bool Set(bool on)
        {
            IRadioManager manager = null;
            try
            {
                manager = (IRadioManager)new RadioManagementApi();
                int hr = manager.SetSystemRadioState(on ? 0 : 1);
                if (hr != 0) ShellLogger.Warning($"Airplane mode: Windows said 0x{hr:X8}");
                return hr == 0;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Airplane mode: could not switch it (" + ex.Message + ")");
                return false;
            }
            finally
            {
                if (manager != null) Marshal.ReleaseComObject(manager);
            }
        }

        [ComImport, Guid("581333F6-28DB-41BE-BC7A-FF201F12F3F6")]
        private class RadioManagementApi { }

        [ComImport, Guid("DB3AFBFB-08E6-46C6-AA70-BF9A34C30AB7"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IRadioManager
        {
            [PreserveSig] int IsRMSupported(out uint supported);
            [PreserveSig] int GetUIRadioInstances([MarshalAs(UnmanagedType.IUnknown)] out object instances);
            [PreserveSig] int GetSystemRadioState(out int radiosOn, out int policy, out int changeReason);
            [PreserveSig] int SetSystemRadioState(int radiosOn);
            [PreserveSig] int Refresh();
            [PreserveSig] int OnHardwareSliderChange(int a, int b);
        }
    }
}
