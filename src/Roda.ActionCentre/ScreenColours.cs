// Roda addition (24 Dec 2026, 4273A). Licensed under the Apache License 2.0, like the rest of this tree.
// The screens' colours as night light needs them: which screens are on the desktop, which of them are in HDR or wide
// colour, and each one's gamma ramp to read and to set. Windows only. Each call is quick, but a driver can take a tenth
// of a second to take a ramp: call it off the UI thread.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;

namespace Roda.ActionCentre
{
    /// <summary>A screen on the desktop: its Windows name (\\.\DISPLAY1), the name the person knows it by, and whether it is in
    /// HDR or wide colour. A warm ramp comes out wrong there (the colour turns a strong orange), so night light leaves it alone.</summary>
    public sealed record ScreenColour(string Device, string Name, bool Advanced);

    /// <summary>What night light asks of the screens. The real one is <see cref="WindowsScreenColours"/>; the tests give their own.</summary>
    public interface IScreenColours
    {
        /// <summary>The screens on the desktop now, or null when Windows does not say (a display change in progress). Never read
        /// null as "no screens".</summary>
        List<ScreenColour> Screens();

        /// <summary>The screen's ramp (<see cref="NightLight.RampLength"/> steps), or null when it does not answer.</summary>
        ushort[] Read(string device);

        /// <summary>False when the screen did not take the ramp.</summary>
        bool Write(string device, ushort[] ramp);
    }

    public sealed class WindowsScreenColours : IScreenColours
    {
        public List<ScreenColour> Screens()
        {
            uint paths = 0, modes = 0;
            PATH[] path = null;
            MODE[] mode = null;
            bool got = false;
            for (int attempt = 0; attempt < 3 && !got; attempt++)   // the set of screens can change between the two calls
            {
                if (GetDisplayConfigBufferSizes(QDC_ONLY_ACTIVE_PATHS, out paths, out modes) != 0) return null;
                path = new PATH[paths];
                mode = new MODE[modes];
                int result = QueryDisplayConfig(QDC_ONLY_ACTIVE_PATHS, ref paths, path, ref modes, mode, IntPtr.Zero);
                if (result != 0 && result != ERROR_INSUFFICIENT_BUFFER) return null;
                got = result == 0;
            }
            if (!got) return null;

            var found = new List<ScreenColour>();
            var seen = new HashSet<string>();
            for (int i = 0; i < paths; i++)
            {
                var source = new SOURCE_NAME { header = Header(1, Marshal.SizeOf<SOURCE_NAME>(), path[i].source.adapter, path[i].source.id) };
                if (DisplayConfigGetDeviceInfo(ref source) != 0 || string.IsNullOrEmpty(source.viewGdiDeviceName)) continue;
                if (!seen.Add(source.viewGdiDeviceName)) continue;   // two outputs showing the same picture are one screen
                var target = new TARGET_NAME { header = Header(2, Marshal.SizeOf<TARGET_NAME>(), path[i].target.adapter, path[i].target.id) };
                string name = DisplayConfigGetDeviceInfo(ref target) == 0 ? target.monitorFriendlyDeviceName : "";
                if (string.IsNullOrEmpty(name))
                    name = path[i].target.outputTechnology == OUTPUT_TECHNOLOGY_INTERNAL ? "Built-in screen" : "Screen " + NumberOf(source.viewGdiDeviceName);
                found.Add(new ScreenColour(source.viewGdiDeviceName, name, IsAdvanced(path[i].target)));
            }
            return found;
        }

        public ushort[] Read(string device)
        {
            IntPtr dc = CreateDC(device, device, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return null;
            try
            {
                var ramp = new ushort[NightLight.RampLength];
                return GetDeviceGammaRamp(dc, ramp) ? ramp : null;
            }
            finally { DeleteDC(dc); }
        }

        public bool Write(string device, ushort[] ramp)
        {
            IntPtr dc = CreateDC(device, device, null, IntPtr.Zero);
            if (dc == IntPtr.Zero) return false;
            try { return SetDeviceGammaRamp(dc, ramp); }
            finally { DeleteDC(dc); }
        }

        /// <summary>HDR or wide colour: the newer question first (Windows 11), the older one where it is not known.</summary>
        private static bool IsAdvanced(TARGET target)
        {
            var info2 = new ADVANCED_COLOR_2 { header = Header(15, Marshal.SizeOf<ADVANCED_COLOR_2>(), target.adapter, target.id) };
            if (DisplayConfigGetDeviceInfo(ref info2) == 0) return info2.activeColorMode != 0;
            var info = new ADVANCED_COLOR { header = Header(9, Marshal.SizeOf<ADVANCED_COLOR>(), target.adapter, target.id) };
            return DisplayConfigGetDeviceInfo(ref info) == 0 && (info.value & 2) != 0;
        }

        private static string NumberOf(string device)
        {
            int start = device.Length;
            while (start > 0 && char.IsDigit(device[start - 1])) start--;
            return device.Substring(start);
        }

        private static HEADER Header(int type, int size, LUID adapter, uint id) => new HEADER { type = type, size = (uint)size, adapter = adapter, id = id };

        private const uint QDC_ONLY_ACTIVE_PATHS = 2;
        private const int ERROR_INSUFFICIENT_BUFFER = 122;
        private const uint OUTPUT_TECHNOLOGY_INTERNAL = 0x80000000;

        [StructLayout(LayoutKind.Sequential)] private struct LUID { public uint low; public int high; }
        [StructLayout(LayoutKind.Sequential)] private struct SOURCE { public LUID adapter; public uint id; public uint modeIndex; public uint status; }
        [StructLayout(LayoutKind.Sequential)] private struct RATIONAL { public uint numerator, denominator; }
        [StructLayout(LayoutKind.Sequential)] private struct TARGET { public LUID adapter; public uint id; public uint modeIndex; public uint outputTechnology; public uint rotation; public uint scaling; public RATIONAL refresh; public uint scanLineOrdering; public int available; public uint status; }
        [StructLayout(LayoutKind.Sequential)] private struct PATH { public SOURCE source; public TARGET target; public uint flags; }
        [StructLayout(LayoutKind.Sequential, Size = 64)] private struct MODE { public uint infoType; public uint id; public LUID adapter; }
        [StructLayout(LayoutKind.Sequential)] private struct HEADER { public int type; public uint size; public LUID adapter; public uint id; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct SOURCE_NAME { public HEADER header; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string viewGdiDeviceName; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct TARGET_NAME
        {
            public HEADER header; public uint flags; public uint outputTechnology; public ushort edidManufactureId; public ushort edidProductCodeId; public uint connectorInstance;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string monitorFriendlyDeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string monitorDevicePath;
        }
        // bit 1 of value: advanced colour (HDR) is on
        [StructLayout(LayoutKind.Sequential)] private struct ADVANCED_COLOR { public HEADER header; public uint value; public int colorEncoding; public uint bitsPerColorChannel; }
        // activeColorMode: 0 plain (SDR), 1 wide colour, 2 HDR
        [StructLayout(LayoutKind.Sequential)] private struct ADVANCED_COLOR_2 { public HEADER header; public uint value; public int colorEncoding; public uint bitsPerColorChannel; public int activeColorMode; }

        [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PATH[] path, ref uint modes, [Out] MODE[] mode, IntPtr topology);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref SOURCE_NAME info);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref TARGET_NAME info);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref ADVANCED_COLOR info);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref ADVANCED_COLOR_2 info);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateDC(string driver, string device, string output, IntPtr data);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] ramp);
        [DllImport("gdi32.dll")] private static extern bool SetDeviceGammaRamp(IntPtr dc, ushort[] ramp);
    }
}
