// Roda addition (11 Dec 2026, 1629B; the owner: "Screen brightness can also go here. And airplane mode"). Licensed under
// the Apache License 2.0, like the rest of this tree. The Windows side of the search fields' "bri 60" and
// "airplane on" commands (the rules are Roda.Common.QuickCommands).

using System;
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
            return ScreenMonitors.Set(percent);
        }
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
