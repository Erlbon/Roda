// Roda addition (new file, 7 Dec 2026, 2144A). Licensed under the Apache License 2.0.
// How Roda remembers which screen is the AI screen: by the monitor's own id from its EDID (maker, model and serial
// number), so it stays the AI screen when the cable moves to another port; the screen's name (\\.\DISPLAY2) is only a
// fallback, for monitors whose EDID cannot be read or that are two of the same with no serial. Plain C#, tested; the
// caller reads the EDID from the registry.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

namespace Roda.FeatureDesktops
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

    public static class Throttle
    {
        /// <summary>1991B: the processes to put in efficiency mode: those whose every visible top-level window is one
        /// of the windows waiting behind (never a process with a window anyone can see, such as a browser that also
        /// runs a site app, and never Roda itself).</summary>
        public static HashSet<int> Plan(IEnumerable<(int Pid, long Hwnd)> visibleWindows, ICollection<long> behind, int self)
        {
            var result = new HashSet<int>();
            foreach (var g in visibleWindows.GroupBy(w => w.Pid))
            {
                if (g.Key == self || g.Key <= 4) continue;
                if (g.All(w => behind.Contains(w.Hwnd))) result.Add(g.Key);
            }
            return result;
        }
    }
}
