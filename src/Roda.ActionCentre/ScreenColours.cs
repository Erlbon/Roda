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
            if (DisplayConfig.Active() is not { } active) return null;
            var found = new List<ScreenColour>();
            var seen = new HashSet<string>();
            foreach (DisplayConfig.PATH path in active.Paths)
            {
                string device = DisplayConfig.Device(path);
                if (device == null || !seen.Add(device)) continue;   // two outputs showing the same picture are one screen
                found.Add(new ScreenColour(device, DisplayConfig.Monitor(path, device).Name, IsAdvanced(path.target)));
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
        private static bool IsAdvanced(DisplayConfig.TARGET target)
        {
            var info2 = new ADVANCED_COLOR_2 { header = DisplayConfig.Header(15, Marshal.SizeOf<ADVANCED_COLOR_2>(), target.adapter, target.id) };
            if (DisplayConfigGetDeviceInfo(ref info2) == 0) return info2.activeColorMode != 0;
            var info = new ADVANCED_COLOR { header = DisplayConfig.Header(9, Marshal.SizeOf<ADVANCED_COLOR>(), target.adapter, target.id) };
            return DisplayConfigGetDeviceInfo(ref info) == 0 && (info.value & 2) != 0;
        }

        // bit 1 of value: advanced colour (HDR) is on
        [StructLayout(LayoutKind.Sequential)] internal struct ADVANCED_COLOR { public DisplayConfig.HEADER header; public uint value; public int colorEncoding; public uint bitsPerColorChannel; }
        // activeColorMode: 0 plain (SDR), 1 wide colour, 2 HDR
        [StructLayout(LayoutKind.Sequential)] internal struct ADVANCED_COLOR_2 { public DisplayConfig.HEADER header; public uint value; public int colorEncoding; public uint bitsPerColorChannel; public int activeColorMode; }

        [DllImport("user32.dll")] internal static extern int DisplayConfigGetDeviceInfo(ref ADVANCED_COLOR info);
        [DllImport("user32.dll")] internal static extern int DisplayConfigGetDeviceInfo(ref ADVANCED_COLOR_2 info);
        [DllImport("gdi32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr CreateDC(string driver, string device, string output, IntPtr data);
        [DllImport("gdi32.dll")] private static extern bool DeleteDC(IntPtr dc);
        [DllImport("gdi32.dll")] private static extern bool GetDeviceGammaRamp(IntPtr dc, [Out] ushort[] ramp);
        [DllImport("gdi32.dll")] private static extern bool SetDeviceGammaRamp(IntPtr dc, ushort[] ramp);
    }
}
