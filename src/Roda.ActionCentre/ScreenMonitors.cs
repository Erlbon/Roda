// Roda addition (15 Dec 2026, 3131). Licensed under the Apache License 2.0, like the rest of this tree.
// Every screen that lets a program read and set its brightness, one by one: a laptop's own screen through WMI, external
// monitors through DDC/CI. How each is read and set, the second way of reaching a monitor that has no "brightness" in
// its capabilities (VCP code 0x10) and the one retry of a failed DDC talk follow Monitorian (MIT, see
// THIRD-PARTY-NOTICES.md). Slow on external monitors (a tenth of a second or more each): call it off the UI thread.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Management;
using System.Runtime.InteropServices;
using ManagedShell.Common.Logging;

namespace Roda.ActionCentre
{
    public sealed class ScreenMonitor
    {
        /// <summary>Stable while the screens stay as they are; give it back to <see cref="ScreenMonitors.Set(string,int)"/>.</summary>
        public string Id { get; init; }
        public string Name { get; init; }
        public bool BuiltIn { get; init; }
        public int Percent { get; init; }
    }

    public static class ScreenMonitors
    {
        private const string BuiltInPrefix = "wmi:";

        public static int ToPercent(uint min, uint current, uint max) =>
            max <= min ? 0 : (int)Math.Round(100.0 * (Math.Min(Math.Max(current, min), max) - min) / (max - min));

        public static uint ToRaw(uint min, uint max, int percent) =>
            min + (uint)Math.Round((max - min) * Math.Min(Math.Max(percent, 0), 100) / 100.0);

        /// <summary>Each screen that answers, with its level now.</summary>
        public static List<ScreenMonitor> Read()
        {
            var found = new List<ScreenMonitor>();
            foreach ((string instance, int percent) in ReadBuiltIn())
                found.Add(new ScreenMonitor { Id = BuiltInPrefix + instance, Name = "Built-in screen", BuiltIn = true, Percent = percent });
            ForEachExternal((id, name, handle) =>
            {
                if (TryGet(handle, out _, out uint current, out uint min, out uint max))
                    found.Add(new ScreenMonitor { Id = id, Name = name, Percent = ToPercent(min, current, max) });
                return true;
            }, ReadModels());
            return found;
        }

        // ---- the screens' own names (as Spoke-Sincere reads them: WmiMonitorID, matched by the screen's device id) ----

        // The three letters each maker has in its screens, for the makers Sincere knows.
        private static readonly Dictionary<string, string> Makers = new Dictionary<string, string>
        {
            ["ACR"] = "Acer", ["ACI"] = "ASUS", ["AUS"] = "ASUS", ["AOC"] = "AOC", ["APP"] = "Apple", ["AUO"] = "AU Optronics", ["BNQ"] = "BenQ", ["BOE"] = "BOE", ["CMN"] = "Innolux", ["DEL"] = "Dell",
            ["EIZ"] = "EIZO", ["ENC"] = "EIZO", ["FUS"] = "Fujitsu", ["GBT"] = "Gigabyte", ["GSM"] = "LG", ["HPN"] = "HP", ["HWP"] = "HP", ["HSD"] = "HannStar", ["IVM"] = "iiyama", ["LEN"] = "Lenovo",
            ["LGD"] = "LG Display", ["MED"] = "Medion", ["MSI"] = "MSI", ["NEC"] = "NEC", ["PHL"] = "Philips", ["SAM"] = "Samsung", ["SDC"] = "Samsung Display", ["SHP"] = "Sharp", ["SNY"] = "Sony",
            ["VSC"] = "ViewSonic",
        };

        /// <summary>Maker and model, as the screen says them. Some screens put the maker in the model's name, some do not.</summary>
        public static string ModelName(string maker, string model)
        {
            string known = Makers.TryGetValue(maker.ToUpperInvariant(), out string name) ? name : maker;
            if (known.Length > 0 && (model + " ").StartsWith(known + " ", StringComparison.OrdinalIgnoreCase)) model = model.Substring(known.Length).Trim();
            return (known + " " + model).Trim();
        }

        /// <summary>The screen's id in WMI, DISPLAY\ACR049E\5&amp;1a2b, from its device interface path, \\?\DISPLAY#ACR049E#5&amp;1a2b#{...}.</summary>
        public static string WmiKey(string interfacePath) => string.Join("\\", interfacePath.TrimStart('\\', '?', '.').Split('#').Take(3));

        /// <summary>Every screen's model name by WMI instance (DISPLAY\ACR049E\5&amp;1a2b_0). Windows' own description of a DDC
        /// monitor is "Generic PnP Monitor".</summary>
        private static Dictionary<string, string> ReadModels()
        {
            var models = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            try
            {
                using var searcher = new ManagementObjectSearcher(new ManagementScope(@"\\.\root\WMI"), new SelectQuery("WmiMonitorID"));
                foreach (ManagementObject m in searcher.Get())
                    using (m)
                    {
                        string model = Letters(m["UserFriendlyName"]);
                        if (model.Length > 0) models[(string)m["InstanceName"]] = ModelName(Letters(m["ManufacturerName"]), model);
                    }
            }
            catch (Exception ex)
            {
                ShellLogger.Info("Brightness: the monitors' own names are not readable (" + ex.Message + ")");
            }
            return models;
        }

        private static string Letters(object codes) =>
            codes is ushort[] a ? new string(a.TakeWhile(c => c != 0).Select(c => (char)c).ToArray()).Trim() : "";

        /// <summary>Sets every screen it can; returns how many it set.</summary>
        public static int Set(int percent)
        {
            int done = 0;
            foreach (string instance in InstanceNames("WmiMonitorBrightnessMethods"))
                if (SetBuiltIn(instance, percent)) done++;
            ForEachExternal((id, name, handle) => { if (SetExternal(handle, percent)) done++; return true; });
            return done;
        }

        /// <summary>Sets one screen, by its <see cref="ScreenMonitor.Id"/>.</summary>
        public static bool Set(string id, int percent)
        {
            if (id.StartsWith(BuiltInPrefix, StringComparison.Ordinal)) return SetBuiltIn(id.Substring(BuiltInPrefix.Length), percent);
            bool done = false;
            ForEachExternal((found, name, handle) =>
            {
                if (found != id) return true;
                done = SetExternal(handle, percent);
                return false;
            });
            return done;
        }

        // ---- the laptop's own screen (WMI, as Windows' own slider does it) ----

        private static List<(string, int)> ReadBuiltIn()
        {
            var list = new List<(string, int)>();
            try
            {
                using var searcher = new ManagementObjectSearcher(new ManagementScope(@"\\.\root\WMI"), new SelectQuery("WmiMonitorBrightness"));
                foreach (ManagementObject m in searcher.Get())
                    using (m)
                        if (m["Active"] is true) list.Add(((string)m["InstanceName"], Convert.ToInt32(m["CurrentBrightness"])));
            }
            catch (Exception ex)
            {
                // a desktop PC has no such screen: WMI says "not supported"
                ShellLogger.Info("Brightness: no built-in screen to read (" + ex.Message + ")");
            }
            return list;
        }

        private static List<string> InstanceNames(string wmiClass)
        {
            var names = new List<string>();
            try
            {
                using var searcher = new ManagementObjectSearcher(new ManagementScope(@"\\.\root\WMI"), new SelectQuery(wmiClass));
                foreach (ManagementObject m in searcher.Get())
                    using (m) names.Add((string)m["InstanceName"]);
            }
            catch (Exception ex)
            {
                ShellLogger.Info("Brightness: no built-in screen to set (" + ex.Message + ")");
            }
            return names;
        }

        private static bool SetBuiltIn(string instance, int percent)
        {
            try
            {
                using var searcher = new ManagementObjectSearcher(new ManagementScope(@"\\.\root\WMI"), new SelectQuery("WmiMonitorBrightnessMethods"));
                foreach (ManagementObject m in searcher.Get())
                    using (m)
                    {
                        if ((string)m["InstanceName"] != instance) continue;
                        m.InvokeMethod("WmiSetBrightness", new object[] { (uint)1, (byte)Math.Min(Math.Max(percent, 0), 100) });
                        return true;
                    }
            }
            catch (Exception ex)
            {
                ShellLogger.Info("Brightness: the built-in screen did not take it (" + ex.Message + ")");
            }
            return false;
        }

        // ---- external monitors (DDC/CI) ----

        /// <summary>Walks every physical monitor, calling <paramref name="visit"/> (id, description, handle) until it returns false.
        /// The handles are closed afterwards. With <paramref name="models"/> (from <see cref="ReadModels"/>), the description is the
        /// screen's own model name where it has one.</summary>
        private static void ForEachExternal(Func<string, string, IntPtr, bool> visit, Dictionary<string, string> models = null)
        {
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
                var info = new MONITORINFOEX { cbSize = Marshal.SizeOf<MONITORINFOEX>() };
                string device = GetMonitorInfo(monitor, ref info) ? info.szDevice : monitor.ToString();
                bool more = true;
                try
                {
                    for (int i = 0; i < physical.Length && more; i++)
                        more = visit($"ddc:{device}#{i}", models == null ? physical[i].szPhysicalMonitorDescription : ModelOf(models, device, i, physical[i].szPhysicalMonitorDescription), physical[i].hPhysicalMonitor);
                }
                catch (Exception ex)
                {
                    ShellLogger.Info("Brightness: a monitor did not answer (" + ex.Message + ")");
                }
                finally
                {
                    DestroyPhysicalMonitors(count, physical);
                }
                if (!more) return;
            }
        }

        private static string ModelOf(Dictionary<string, string> models, string device, int index, string description)
        {
            var screen = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
            if (!EnumDisplayDevices(device, (uint)index, ref screen, EddGetDeviceInterfaceName)) return description;
            string key = WmiKey(screen.DeviceID) + "_";
            foreach (KeyValuePair<string, string> model in models)
                if (model.Key.StartsWith(key, StringComparison.OrdinalIgnoreCase)) return model.Value;
            return description;
        }

        private const byte Luminance = 0x10;

        /// <summary>Reads a monitor's brightness: the high-level call first; a monitor that does not take it may still answer
        /// the raw brightness code, so that is tried next (twice, as a first DDC talk sometimes fails). A laptop's own screen
        /// answers neither, so it is not listed twice.</summary>
        private static bool TryGet(IntPtr handle, out bool highLevel, out uint current, out uint min, out uint max)
        {
            highLevel = GetMonitorBrightness(handle, out min, out current, out max) && max > min;
            if (highLevel) return true;
            min = 0;
            for (int attempt = 0; attempt < 2; attempt++)
                if (GetVCPFeatureAndVCPFeatureReply(handle, Luminance, out _, out current, out max) && max > 0) return true;
            return false;
        }

        private static bool SetExternal(IntPtr handle, int percent)
        {
            if (!TryGet(handle, out bool highLevel, out _, out uint min, out uint max)) return false;
            uint value = ToRaw(min, max, percent);
            if (highLevel) return SetMonitorBrightness(handle, value);
            for (int attempt = 0; attempt < 2; attempt++)
                if (SetVCPFeature(handle, Luminance, value)) return true;
            return false;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct MONITORINFOEX
        {
            public int cbSize;
            public RECT rcMonitor, rcWork;
            public uint dwFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string szDevice;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct PHYSICAL_MONITOR
        {
            public IntPtr hPhysicalMonitor;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string szPhysicalMonitorDescription;
        }

        private const uint EddGetDeviceInterfaceName = 1;

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct DISPLAY_DEVICE
        {
            public int cb;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string DeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceString;
            public int StateFlags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceID;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string DeviceKey;
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool EnumDisplayDevices(string device, uint index, ref DISPLAY_DEVICE info, uint flags);

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdc, ref RECT rect, IntPtr data);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr clip, MonitorEnumProc callback, IntPtr data);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool GetMonitorInfo(IntPtr monitor, ref MONITORINFOEX info);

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

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool GetVCPFeatureAndVCPFeatureReply(IntPtr monitor, byte code, out int type, out uint current, out uint max);

        [DllImport("dxva2.dll", SetLastError = true)]
        private static extern bool SetVCPFeature(IntPtr monitor, byte code, uint value);
    }
}
