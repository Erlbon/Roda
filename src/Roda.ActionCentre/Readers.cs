using System;
using System.Collections.Generic;
using System.Linq;
using ManagedShell.Common.Logging;
using Microsoft.Win32;

namespace Roda.ActionCentre
{
    /// <summary>Whether Windows waits for a restart: an update, or a part of Windows that was turned on.</summary>
    public static class Restarts
    {
        public static bool Pending()
        {
            try
            {
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\WindowsUpdate\Auto Update\RebootRequired"))
                    if (k != null) return true;
                using (RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Component Based Servicing\RebootPending"))
                    if (k != null) return true;
            }
            catch { }
            return false;
        }
    }

    /// <summary>
    /// CPU temperature without admin rights or a driver: Windows' thermal zone counter (Kelvin) through WMI. This is the
    /// ACPI thermal zone, which many laptops report as one low, slow number and not the CPU package; a true CPU reading
    /// needs a hardware driver (LibreHardwareMonitor, admin). Returns null when Windows has no such counter.
    /// </summary>
    internal static class CpuTemperature
    {
        public static double? TryRead()
        {
            try
            {
                using (var searcher = new System.Management.ManagementObjectSearcher(
                    "SELECT Temperature FROM Win32_PerfFormattedData_Counters_ThermalZoneInformation"))
                {
                    double? max = null;
                    foreach (System.Management.ManagementBaseObject o in searcher.Get())
                    {
                        double c = Convert.ToDouble(o["Temperature"]) - 273.15;
                        if (c > -50 && c < 150 && (!max.HasValue || c > max.Value)) max = c;
                    }
                    return max;
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Action centre: CPU temperature not available: " + ex.Message);
                return null;
            }
        }
    }

    /// <summary>Windows Update state through the Windows Update Agent (COM, late bound, no admin needed to read).</summary>
    internal static class WindowsUpdateReader
    {
        private const int ResultSucceeded = 2;
        private const int ResultFailed = 4;
        private static readonly TimeSpan FailureWindow = TimeSpan.FromDays(7);

        public static UpdateFacts? TryRead()
        {
            try
            {
                var f = new UpdateFacts { RebootRequired = Restarts.Pending() };

                Type t = Type.GetTypeFromProgID("Microsoft.Update.Session");
                if (t == null) return f;
                dynamic session = Activator.CreateInstance(t);
                dynamic searcher = session.CreateUpdateSearcher();

                dynamic found = searcher.Search("IsInstalled=0 and IsHidden=0 and Type='Software'");
                f.WaitingCount = (int)found.Updates.Count;

                // Failed: the newest history entry for a title failed, within the last week
                int total = (int)searcher.GetTotalHistoryCount();
                int n = Math.Min(total, 40);
                var newest = new Dictionary<string, (DateTime when, int result)>();
                if (n > 0)
                {
                    dynamic history = searcher.QueryHistory(0, n);
                    for (int i = 0; i < (int)history.Count; i++)
                    {
                        dynamic h = history[i];
                        string title = (string)h.Title ?? "";
                        DateTime when = (DateTime)h.Date;
                        int result = (int)h.ResultCode;
                        if (result != ResultSucceeded && result != ResultFailed) continue;
                        if (!newest.TryGetValue(title, out var old) || when > old.when)
                            newest[title] = (when, result);
                    }
                }
                var failed = newest.Where(kv => kv.Value.result == ResultFailed && DateTime.Now - kv.Value.when.ToLocalTime() < FailureWindow)
                                   .OrderByDescending(kv => kv.Value.when).FirstOrDefault();
                if (failed.Key != null) f.FailedTitle = failed.Key;
                return f;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Action centre: Windows Update check failed: " + ex.Message);
                return null;
            }
        }
    }
}
