// Roda addition (new file, 7 Dec 2026). Licensed under the Apache License 2.0.
// The Win32 calls the feature desktops took over from the AI desktop (folded in, 2295A): describing windows, placing them, clipping their top, and
// the monitors' EDID ids.

using System;
using System.Collections.Generic;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Roda.FeatureDesktops
{
    internal static class WinApi
    {
        // ---- windows ----

        internal static string Title(IntPtr h)
        {
            int len = GetWindowTextLength(h);
            if (len <= 0) return "";
            var sb = new StringBuilder(len + 1);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        internal static bool IsCloaked(IntPtr h) =>
            DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

        internal static uint Pid(IntPtr h)
        {
            GetWindowThreadProcessId(h, out uint pid);
            return pid;
        }

        /// <summary>Whether a process runs as administrator (elevated): null when Windows will not say.</summary>
        internal static bool? IsElevated(uint pid)
        {
            IntPtr p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (p == IntPtr.Zero) return null;
            try
            {
                if (!OpenProcessToken(p, TOKEN_QUERY, out IntPtr token)) return null;
                try
                {
                    return GetTokenInformation(token, TokenElevation, out int elevated, 4, out _) ? elevated != 0 : (bool?)null;
                }
                finally { CloseHandle(token); }
            }
            finally { CloseHandle(p); }
        }

        private const uint TOKEN_QUERY = 0x0008;
        private const int TokenElevation = 20;
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);
        [DllImport("advapi32.dll", SetLastError = true)] private static extern bool GetTokenInformation(IntPtr token, int cls, out int info, int length, out int returned);

        internal static string ProcessAppId(uint pid)
        {
            IntPtr p = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (p == IntPtr.Zero) return null;
            try
            {
                int len = 512;
                var sb = new StringBuilder(len);
                return GetApplicationUserModelId(p, ref len, sb) == 0 ? sb.ToString() : null;
            }
            finally { CloseHandle(p); }
        }

        internal static string WindowAppId(IntPtr h)
        {
            var iid = typeof(IPropertyStore).GUID;
            if (SHGetPropertyStoreForWindow(h, ref iid, out IPropertyStore store) != 0 || store == null) return null;
            try
            {
                var key = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = 5 };
                if (store.GetValue(ref key, out PROPVARIANT pv) != 0) return null;
                try { return pv.vt == VT_LPWSTR ? Marshal.PtrToStringUni(pv.p) : null; }
                finally { PropVariantClear(ref pv); }
            }
            catch (Exception) { return null; }
            finally { Marshal.ReleaseComObject(store); }
        }

        /// <summary>The window's rectangle as the eye sees it (without the invisible resize borders), physical pixels.</summary>
        internal static Rectangle VisibleRect(IntPtr h)
        {
            if (DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out RECT r, Marshal.SizeOf<RECT>()) == 0) return r.ToRectangle();
            GetWindowRect(h, out r);
            return r.ToRectangle();
        }

        public const string TerminalClass = "CASCADIA_HOSTING_WINDOW_CLASS";

        /// <summary>How far below the visible top of a Windows Terminal window its tab row ends, in pixels (0 when it
        /// cannot be found). Windows Terminal draws its tab row itself, so taking the title bar away leaves it; UI
        /// Automation says where it is (its Tab element).</summary>
        internal static int TabRowCut(IntPtr h)
        {
            try
            {
                var root = System.Windows.Automation.AutomationElement.FromHandle(h);
                var tab = root?.FindFirst(System.Windows.Automation.TreeScope.Descendants,
                    new System.Windows.Automation.PropertyCondition(System.Windows.Automation.AutomationElement.ControlTypeProperty,
                        System.Windows.Automation.ControlType.Tab));
                if (tab == null) return 0;
                System.Windows.Rect b = tab.Current.BoundingRectangle;
                if (b.IsEmpty) return 0;
                Rectangle seen = VisibleRect(h);
                int cut = (int)Math.Round(b.Bottom) - seen.Top;
                return cut > 0 && cut < seen.Height / 3 ? cut : 0;   // a tab row is a thin band at the top
            }
            catch (Exception) { return 0; }
        }

        /// <summary>Shows only what lies more than cut pixels below the window's visible top: the rest is neither drawn
        /// nor clicked (a window region). cut 0 gives the whole window back.</summary>
        internal static void ClipTop(IntPtr h, int cut)
        {
            if (cut <= 0) { SetWindowRgn(h, IntPtr.Zero, true); return; }
            Rectangle outer = WindowRect(h), seen = VisibleRect(h);
            IntPtr rgn = CreateRectRgn(seen.Left - outer.Left, seen.Top - outer.Top + cut, seen.Right - outer.Left, seen.Bottom - outer.Top);
            if (rgn == IntPtr.Zero) return;
            if (SetWindowRgn(h, rgn, true) == 0) DeleteObject(rgn);   // on success Windows owns the region
        }

        [DllImport("gdi32.dll")] private static extern IntPtr CreateRectRgn(int l, int t, int r, int b);
        [DllImport("gdi32.dll")] private static extern bool DeleteObject(IntPtr o);
        [DllImport("user32.dll")] private static extern int SetWindowRgn(IntPtr h, IntPtr rgn, bool redraw);

        internal static Rectangle WindowRect(IntPtr h)
        {
            GetWindowRect(h, out RECT r);
            return r.ToRectangle();
        }

        /// <summary>Moves a window so that what the eye sees fills the target (the invisible borders go outside it).</summary>
        internal static void Place(IntPtr h, Rectangle target, IntPtr insertAfter, bool zOrder)
        {
            if (IsIconic(h) || IsZoomed(h)) ShowWindow(h, SW_RESTORE);
            Rectangle outer = WindowRect(h), seen = VisibleRect(h);
            int l = seen.Left - outer.Left, t = seen.Top - outer.Top, r = outer.Right - seen.Right, b = outer.Bottom - seen.Bottom;
            if (l < 0 || l > 30) l = 0;
            if (t < 0 || t > 30) t = 0;
            if (r < 0 || r > 30) r = 0;
            if (b < 0 || b > 30) b = 0;
            uint flags = SWP_NOACTIVATE | SWP_NOOWNERZORDER | (zOrder ? 0 : SWP_NOZORDER);
            SetWindowPos(h, insertAfter, target.Left - l, target.Top - t, target.Width + l + r, target.Height + t + b, flags);
        }

        internal static void SetBounds(IntPtr h, Rectangle r) =>
            SetWindowPos(h, IntPtr.Zero, r.Left, r.Top, r.Width, r.Height, SWP_NOZORDER | SWP_NOACTIVATE | SWP_NOOWNERZORDER);

        internal static void Raise(IntPtr h) =>
            SetWindowPos(h, HWND_TOP, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER);

        /// <summary>Puts a window on top of the ordinary windows even when Roda is not the program in use: HWND_TOP is
        /// then quietly ignored, but "always on top" and straight back is not (tried live, 7 Dec 2026, against an
        /// administrator's console). The window stays an ordinary one; the focus does not move.</summary>
        internal static void RaiseFromBehind(IntPtr h)
        {
            const uint flags = SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE | SWP_NOOWNERZORDER;
            SetWindowPos(h, HWND_TOPMOST, 0, 0, 0, 0, flags);
            SetWindowPos(h, HWND_NOTOPMOST, 0, 0, 0, 0, flags);
        }

        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1), HWND_NOTOPMOST = new IntPtr(-2);

        internal static void Forward(IntPtr h)
        {
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            SetForegroundWindow(h);
        }

        // ---- monitors ----

        /// <summary>The monitor id (from its EDID) of the screen with this device name (\\.\DISPLAY2), or null.</summary>
        internal static string MonitorId(string deviceName)
        {
            try
            {
                var dd = new DISPLAY_DEVICE { cb = Marshal.SizeOf<DISPLAY_DEVICE>() };
                if (!EnumDisplayDevices(deviceName, 0, ref dd, EDD_GET_DEVICE_INTERFACE_NAME)) return null;
                string path = ScreenKey.RegistryPath(dd.DeviceID);
                if (path == null) return null;
                using RegistryKey k = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Enum\" + path + @"\Device Parameters");
                return ScreenKey.FromEdid(k?.GetValue("EDID") as byte[]);
            }
            catch (Exception) { return null; }
        }

        /// <summary>The part of a window below its clipped top, in its own pixels (empty when nothing is clipped).</summary>
        internal static Rectangle BelowCut(IntPtr h, Size source, int cut)
        {
            if (cut <= 0 || source.IsEmpty) return Rectangle.Empty;
            Rectangle outer = WindowRect(h), seen = VisibleRect(h);
            int top = Math.Max(0, seen.Top - outer.Top) + cut;
            return top < source.Height ? new Rectangle(0, top, source.Width, source.Height - top) : Rectangle.Empty;
        }

        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr h);
        [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr h);

        // ---- Win32 ----

        private const int DWMWA_CLOAKED = 14, DWMWA_EXTENDED_FRAME_BOUNDS = 9;
        private const int SW_RESTORE = 9;
        private static readonly IntPtr HWND_TOP = IntPtr.Zero;
        private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOZORDER = 0x4, SWP_NOACTIVATE = 0x10, SWP_NOOWNERZORDER = 0x200;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;
        private const uint EDD_GET_DEVICE_INTERFACE_NAME = 1;
        private const ushort VT_LPWSTR = 31;


        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left, Top, Right, Bottom;
            public Rectangle ToRectangle() => Rectangle.FromLTRB(Left, Top, Right, Bottom);
        }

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

        [StructLayout(LayoutKind.Sequential)] private struct PROPERTYKEY { public Guid fmtid; public uint pid; }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPVARIANT { public ushort vt; public ushort r1, r2, r3; public IntPtr p; public IntPtr p2; }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PROPERTYKEY key);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
            [PreserveSig] int SetValue(ref PROPERTYKEY key, ref PROPVARIANT value);
            [PreserveSig] int Commit();
        }

        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr h, int cmd);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder sb, int max);
        [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr h);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr h, out RECT r);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr h, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool EnumDisplayDevices(string device, uint index, ref DISPLAY_DEVICE dd, uint flags);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out int value, int size);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attr, out RECT value, int size);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern int GetApplicationUserModelId(IntPtr p, ref int len, StringBuilder sb);
        [DllImport("shell32.dll")] private static extern int SHGetPropertyStoreForWindow(IntPtr h, ref Guid iid, out IPropertyStore store);
        [DllImport("ole32.dll")] private static extern int PropVariantClear(ref PROPVARIANT pv);
    }
}
