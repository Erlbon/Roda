// Roda addition (new file, 7 Dec 2026, 2144A). Licensed under the Apache License 2.0.
// How Roda remembers a screen (a room's, the status panel's): by the monitor's own id from its EDID (maker, model and
// serial number), so it is the same screen when the cable moves to another port; the screen's name (\\.\DISPLAY2) is
// only a fallback, for monitors whose EDID cannot be read or that are two of the same with no serial.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Roda.Common
{
    public sealed class ScreenId
    {
        /// <summary>\\.\DISPLAY2</summary>
        public string DeviceName { get; set; }
        /// <summary>From the EDID, or null.</summary>
        public string Monitor { get; set; }
    }

    public static class ScreenKey
    {
        public static ScreenId IdOf(string deviceName) => new ScreenId { DeviceName = deviceName, Monitor = MonitorId(deviceName) };

        /// <summary>The monitor id (from its EDID) of the screen with this device name (\\.\DISPLAY2), or null.</summary>
        private static string MonitorId(string deviceName)
        {
            try
            {
                var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
                if (!EnumDisplayDevices(deviceName, 0, ref dd, EDD_GET_DEVICE_INTERFACE_NAME)) return null;
                string path = RegistryPath(dd.DeviceID);
                if (path == null) return null;
                using RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + path + @"\Device Parameters");
                return FromEdid(k?.GetValue("EDID") as byte[]);
            }
            catch (Exception) { return null; }
        }

        private const uint EDD_GET_DEVICE_INTERFACE_NAME = 1;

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

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string device, uint index, ref DISPLAY_DEVICE dd, uint flags);

        /// <summary>The setting's text: "monitor|devicename" (either part may be empty).</summary>
        public static string Format(ScreenId s) => s == null ? null : (s.Monitor ?? "") + "|" + (s.DeviceName ?? "");

        public static ScreenId Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            int bar = text.LastIndexOf('|');
            if (bar < 0) return new ScreenId { DeviceName = text.Trim() };
            string monitor = text.Substring(0, bar).Trim(), name = text.Substring(bar + 1).Trim();
            return new ScreenId { Monitor = monitor.Length == 0 ? null : monitor, DeviceName = name.Length == 0 ? null : name };
        }

        /// <summary>The screen now that the stored one is: the one monitor with its id; else the screen with its
        /// name, unless that screen is another known monitor; else null (the AI screen is not plugged in).</summary>
        public static string Find(ScreenId stored, IReadOnlyList<ScreenId> screens)
        {
            if (stored == null || screens == null) return null;
            if (stored.Monitor != null)
            {
                var same = screens.Where(s => string.Equals(s.Monitor, stored.Monitor, StringComparison.OrdinalIgnoreCase)).ToList();
                if (same.Count == 1) return same[0].DeviceName;
                if (same.Count > 1)
                    return same.FirstOrDefault(s => string.Equals(s.DeviceName, stored.DeviceName, StringComparison.OrdinalIgnoreCase))?.DeviceName
                           ?? same[0].DeviceName;
            }
            var byName = screens.FirstOrDefault(s => string.Equals(s.DeviceName, stored.DeviceName, StringComparison.OrdinalIgnoreCase));
            if (byName == null) return null;
            // the name now belongs to another monitor we can tell apart: that is not the AI screen
            if (stored.Monitor != null && byName.Monitor != null) return null;
            return byName.DeviceName;
        }

        /// <summary>A monitor's id from its EDID: maker, model and serial number (bytes 8-15), and the serial text
        /// from a 0xFF descriptor when it has one. Null when the bytes are not an EDID.</summary>
        public static string FromEdid(byte[] edid)
        {
            if (edid == null || edid.Length < 128) return null;
            byte[] header = { 0x00, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0xFF, 0x00 };
            for (int i = 0; i < 8; i++) if (edid[i] != header[i]) return null;
            var sb = new StringBuilder();
            for (int i = 8; i < 16; i++) sb.Append(edid[i].ToString("X2"));
            for (int d = 54; d <= 108; d += 18)
            {
                if (edid[d] == 0 && edid[d + 1] == 0 && edid[d + 3] == 0xFF)
                {
                    string serial = Encoding.ASCII.GetString(edid, d + 5, 13).Split('\n')[0].Trim();
                    if (serial.Length > 0) sb.Append('-').Append(serial);
                    break;
                }
            }
            return sb.ToString();
        }

        /// <summary>The registry path under HKLM\SYSTEM\CurrentControlSet\Enum of a monitor's device id as
        /// EnumDisplayDevices gives it ("\\?\DISPLAY#GSM5B09#5&amp;1a2b&amp;0&amp;UID4353#{guid}" gives
        /// "DISPLAY\GSM5B09\5&amp;1a2b&amp;0&amp;UID4353"), or null.</summary>
        public static string RegistryPath(string deviceId)
        {
            if (string.IsNullOrEmpty(deviceId)) return null;
            string s = deviceId.StartsWith(@"\\?\", StringComparison.Ordinal) ? deviceId.Substring(4) : deviceId;
            string[] parts = s.Split('#');
            if (parts.Length < 3 || parts[0].Length == 0 || parts[1].Length == 0 || parts[2].Length == 0) return null;
            return parts[0] + @"\" + parts[1] + @"\" + parts[2];
        }
    }
}
