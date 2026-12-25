// Roda addition (25 Dec 2026, 4276A). Licensed under the Apache License 2.0, like the rest of this tree.
// Windows' own list of the screens in use (QueryDisplayConfig) and what it says about each. Night light (ScreenColours) reads
// it, and the Screens window (WindowsScreens) reads and sets it.

using System;
using System.Linq;
using System.Runtime.InteropServices;

namespace Roda.ActionCentre
{
    internal static class DisplayConfig
    {
        /// <summary>The screens in use: which picture goes to which screen, and the modes they point to. Null when Windows does not
        /// say (a display change in progress).</summary>
        internal static (PATH[] Paths, MODE[] Modes)? Active() => Query(QDC_ONLY_ACTIVE_PATHS);

        /// <summary>Every way a picture can go to a screen that is connected, those in use too. Slower: Windows looks at each connector.</summary>
        internal static PATH[] Possible() => Query(QDC_ALL_PATHS)?.Paths.Where(p => p.target.available != 0).ToArray();

        private static (PATH[] Paths, MODE[] Modes)? Query(uint which)
        {
            for (int attempt = 0; attempt < 3; attempt++)   // the set of screens can change between the two calls
            {
                if (GetDisplayConfigBufferSizes(which, out uint paths, out uint modes) != 0) return null;
                var path = new PATH[paths];
                var mode = new MODE[modes];
                int result = QueryDisplayConfig(which, ref paths, path, ref modes, mode, IntPtr.Zero);
                if (result == 0)
                {
                    Array.Resize(ref path, (int)paths);
                    Array.Resize(ref mode, (int)modes);
                    return (path, mode);
                }
                if (result != ERROR_INSUFFICIENT_BUFFER) return null;
            }
            return null;
        }

        /// <summary>The picture's Windows name (\\.\DISPLAY1), or null. Two outputs showing the same picture have the same one.</summary>
        internal static string Device(PATH path)
        {
            var source = new SOURCE_NAME { header = Header(1, Marshal.SizeOf<SOURCE_NAME>(), path.source.adapter, path.source.id) };
            return DisplayConfigGetDeviceInfo(ref source) == 0 && !string.IsNullOrEmpty(source.viewGdiDeviceName) ? source.viewGdiDeviceName : null;
        }

        /// <summary>The name the person knows the screen by, and Windows' path to it (empty when Windows does not say).</summary>
        internal static (string Name, string Path) Monitor(PATH path, string device)
        {
            var target = new TARGET_NAME { header = Header(2, Marshal.SizeOf<TARGET_NAME>(), path.target.adapter, path.target.id) };
            bool known = DisplayConfigGetDeviceInfo(ref target) == 0;
            string name = known ? target.monitorFriendlyDeviceName : "";
            if (string.IsNullOrEmpty(name))
                name = path.target.outputTechnology == OUTPUT_TECHNOLOGY_INTERNAL ? "Built-in screen" : ("Screen " + NumberOf(device)).Trim();   // no number while it is off
            return (name, known ? target.monitorDevicePath : "");
        }

        private static string NumberOf(string device)
        {
            int start = device.Length;
            while (start > 0 && char.IsDigit(device[start - 1])) start--;
            return device.Substring(start);
        }

        internal static HEADER Header(int type, int size, LUID adapter, uint id) => new HEADER { type = type, size = (uint)size, adapter = adapter, id = id };

        private const uint QDC_ALL_PATHS = 1, QDC_ONLY_ACTIVE_PATHS = 2;
        private const int ERROR_INSUFFICIENT_BUFFER = 122;
        private const uint OUTPUT_TECHNOLOGY_INTERNAL = 0x80000000;

        [StructLayout(LayoutKind.Sequential)] internal struct LUID { public uint low; public int high; }
        [StructLayout(LayoutKind.Sequential)] internal struct SOURCE { public LUID adapter; public uint id; public uint modeIndex; public uint status; }
        [StructLayout(LayoutKind.Sequential)] internal struct RATIONAL { public uint numerator, denominator; }
        [StructLayout(LayoutKind.Sequential)] internal struct TARGET { public LUID adapter; public uint id; public uint modeIndex; public uint outputTechnology; public uint rotation; public uint scaling; public RATIONAL refresh; public uint scanLineOrdering; public int available; public uint status; }
        [StructLayout(LayoutKind.Sequential)] internal struct PATH { public SOURCE source; public TARGET target; public uint flags; }
        // width to y are a picture's (infoType 1). A screen's mode has more, unnamed here: change a MODE in its array, never through a copy.
        [StructLayout(LayoutKind.Sequential, Size = 64)] internal struct MODE { public uint infoType; public uint id; public LUID adapter; public int width, height; public uint pixelFormat; public int x, y; }
        [StructLayout(LayoutKind.Sequential)] internal struct HEADER { public int type; public uint size; public LUID adapter; public uint id; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)] private struct SOURCE_NAME { public HEADER header; [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 32)] public string viewGdiDeviceName; }
        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct TARGET_NAME
        {
            public HEADER header; public uint flags; public uint outputTechnology; public ushort edidManufactureId; public ushort edidProductCodeId; public uint connectorInstance;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 64)] public string monitorFriendlyDeviceName;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 128)] public string monitorDevicePath;
        }

        [DllImport("user32.dll")] private static extern int GetDisplayConfigBufferSizes(uint flags, out uint paths, out uint modes);
        [DllImport("user32.dll")] private static extern int QueryDisplayConfig(uint flags, ref uint paths, [Out] PATH[] path, ref uint modes, [Out] MODE[] mode, IntPtr topology);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref SOURCE_NAME info);
        [DllImport("user32.dll")] private static extern int DisplayConfigGetDeviceInfo(ref TARGET_NAME info);
    }
}
