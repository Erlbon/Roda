// Roda addition (new file, 7 Dec 2026, 2196A). Licensed under the Apache License 2.0, like the rest of this tree.
//
// Windows' virtual-desktop interfaces. Two parts:
// - the published one (IVirtualDesktopManager, shobjidl_core.h): which desktop a window is on;
// - the undocumented one that Task View itself uses, reached through the immersive shell's service provider. Microsoft
//   changes it between Windows builds, so each layout is tied to its interface id (IID): if Windows does not answer to
//   the IID, the layout is not used, and Roda falls back to the published part (PublicBackend).
//
// The layout for build 26100 and later (24H2, 25H2) follows the interface description kept by the MIT-licensed project
// VirtualDesktopAccessor (https://github.com/Ciantic/VirtualDesktopAccessor, src/interfaces.rs, MIT License,
// Copyright (c) Jari Pennanen). The declarations below are Roda's own C#; strings are passed as raw HSTRING / PWSTR
// pointers, since .NET no longer marshals HSTRING itself.

using System;
using System.Runtime.InteropServices;

namespace Roda.VirtualDesktops.Native
{
    internal static class Clsid
    {
        public static readonly Guid ImmersiveShell = new Guid("C2F03A33-21F5-47FA-B4BB-156362A2F239");
        public static readonly Guid VirtualDesktopManagerInternal = new Guid("C5E0CDCA-7B6E-41B2-9FC4-D93975CC467B");
        public static readonly Guid VirtualDesktopPinnedApps = new Guid("B5A399E7-1C87-46B8-88E9-FC5747B171BD");
        public static readonly Guid VirtualDesktopManager = new Guid("AA509086-5CA9-4C25-8F95-589D3C07B48A");
    }

    [ComImport, Guid("6D5140C1-7436-11CE-8034-00AA006009FA"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IServiceProvider10
    {
        [PreserveSig]
        int QueryService(ref Guid service, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    }

    [ComImport, Guid("92CA9DCD-5622-4BBA-A805-5E9F541BD8C9"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IObjectArray
    {
        [PreserveSig] int GetCount(out uint count);
        [PreserveSig] int GetAt(uint index, ref Guid riid, [MarshalAs(UnmanagedType.IUnknown)] out object obj);
    }

    /// <summary>The published interface: works on every Windows 10 and 11 build.</summary>
    [ComImport, Guid("A5CD92FF-29BE-454C-8D04-D82879FB3F1B"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IVirtualDesktopManager
    {
        [PreserveSig] int IsWindowOnCurrentVirtualDesktop(IntPtr hwnd, out int onCurrent);
        [PreserveSig] int GetWindowDesktopId(IntPtr hwnd, out Guid desktopId);
        [PreserveSig] int MoveWindowToDesktop(IntPtr hwnd, ref Guid desktopId);
    }

    // ---- Build 26100 and later (Windows 11 24H2, 25H2) ----

    /// <summary>An application view (a window as Task View sees it). An IInspectable: its first three methods are
    /// IInspectable's. Only the methods up to GetAppUserModelId are declared; the rest are never called.</summary>
    [ComImport, Guid("372E1D3B-38D3-42E4-A15B-8AB2B178F513"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IApplicationView
    {
        [PreserveSig] int GetIids(out uint count, out IntPtr iids);
        [PreserveSig] int GetRuntimeClassName(out IntPtr className);
        [PreserveSig] int GetTrustLevel(out int trustLevel);
        [PreserveSig] int SetFocus();
        [PreserveSig] int SwitchTo();
        [PreserveSig] int TryInvokeBack(IntPtr callback);
        [PreserveSig] int GetThumbnailWindow(out IntPtr hwnd);
        [PreserveSig] int GetMonitor(out IntPtr monitor);
        [PreserveSig] int GetVisibility(out int visibility);
        [PreserveSig] int SetCloak(int cloakType, int unknown);
        [PreserveSig] int GetPosition(ref Guid guid, out IntPtr position);
        [PreserveSig] int SetPosition(IntPtr position);
        [PreserveSig] int InsertAfterWindow(IntPtr hwnd);
        [PreserveSig] int GetExtendedFramePosition(out Rect rect);
        /// <summary>The app id Windows groups the view by; the string is freed with CoTaskMemFree.</summary>
        [PreserveSig] int GetAppUserModelId(out IntPtr id);
    }

    [StructLayout(LayoutKind.Sequential)]
    internal struct Rect { public int Left, Top, Right, Bottom; }

    [ComImport, Guid("1841C6D7-4F9D-42C0-AF41-8747538F10E5"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IApplicationViewCollection
    {
        [PreserveSig] int GetViews(out IObjectArray views);
        [PreserveSig] int GetViewsByZOrder(out IObjectArray views);
        [PreserveSig] int GetViewsByAppUserModelId([MarshalAs(UnmanagedType.LPWStr)] string id, out IObjectArray views);
        [PreserveSig] int GetViewForHwnd(IntPtr hwnd, out IApplicationView view);
    }

    [ComImport, Guid("3F07F4BE-B107-441A-AF0F-39D82529072C"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IVirtualDesktop
    {
        [PreserveSig] int IsViewVisible(IApplicationView view, out int visible);
        [PreserveSig] int GetId(out Guid id);
        [PreserveSig] int GetName(out IntPtr hstring);
        [PreserveSig] int GetWallpaperPath(out IntPtr hstring);
    }

    [ComImport, Guid("53F5CA0B-158F-4124-900C-057158060B27"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IVirtualDesktopManagerInternal
    {
        [PreserveSig] int GetCount(out int count);
        [PreserveSig] int MoveViewToDesktop(IApplicationView view, IVirtualDesktop desktop);
        [PreserveSig] int CanViewMoveDesktops(IApplicationView view, out int canMove);
        [PreserveSig] int GetCurrentDesktop(out IVirtualDesktop desktop);
        [PreserveSig] int GetDesktops(out IObjectArray desktops);
        [PreserveSig] int GetAdjacentDesktop(IVirtualDesktop from, int direction, out IVirtualDesktop desktop);
        [PreserveSig] int SwitchDesktop(IVirtualDesktop desktop);
        [PreserveSig] int SwitchDesktopAndMoveForegroundView(IVirtualDesktop desktop);
        [PreserveSig] int CreateDesktop(out IVirtualDesktop desktop);
        [PreserveSig] int MoveDesktop(IVirtualDesktop desktop, int index);
        [PreserveSig] int RemoveDesktop(IVirtualDesktop desktop, IVirtualDesktop fallback);
        [PreserveSig] int FindDesktop(ref Guid id, out IVirtualDesktop desktop);
        [PreserveSig] int GetDesktopSwitchIncludeExcludeViews(IVirtualDesktop desktop, out IObjectArray include, out IObjectArray exclude);
        [PreserveSig] int SetDesktopName(IVirtualDesktop desktop, IntPtr hstringName);
        [PreserveSig] int SetDesktopWallpaper(IVirtualDesktop desktop, IntPtr hstringPath);
        [PreserveSig] int UpdateWallpaperPathForAllDesktops(IntPtr hstringPath);
    }

    [ComImport, Guid("4CE81583-1E4C-4632-A621-07A53543148F"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    internal interface IVirtualDesktopPinnedApps
    {
        // The "pinned" answers are one byte (a C++ bool); they are read into a zeroed int.
        [PreserveSig] int IsAppIdPinned([MarshalAs(UnmanagedType.LPWStr)] string appId, ref int pinned);
        [PreserveSig] int PinAppID([MarshalAs(UnmanagedType.LPWStr)] string appId);
        [PreserveSig] int UnpinAppID([MarshalAs(UnmanagedType.LPWStr)] string appId);
        [PreserveSig] int IsViewPinned(IApplicationView view, ref int pinned);
        [PreserveSig] int PinView(IApplicationView view);
        [PreserveSig] int UnpinView(IApplicationView view);
    }

    internal static class HString
    {
        [DllImport("combase.dll", PreserveSig = true)]
        private static extern int WindowsCreateString([MarshalAs(UnmanagedType.LPWStr)] string source, int length, out IntPtr hstring);

        [DllImport("combase.dll", PreserveSig = true)]
        private static extern int WindowsDeleteString(IntPtr hstring);

        [DllImport("combase.dll", PreserveSig = true)]
        private static extern IntPtr WindowsGetStringRawBuffer(IntPtr hstring, out int length);

        public static IntPtr Create(string s)
        {
            s ??= "";
            Marshal.ThrowExceptionForHR(WindowsCreateString(s, s.Length, out IntPtr h));
            return h;
        }

        public static void Delete(IntPtr h)
        {
            if (h != IntPtr.Zero) WindowsDeleteString(h);
        }

        /// <summary>Reads and frees an HSTRING handed out by Windows.</summary>
        public static string Take(IntPtr h)
        {
            if (h == IntPtr.Zero) return "";
            try
            {
                IntPtr buffer = WindowsGetStringRawBuffer(h, out int length);
                return buffer == IntPtr.Zero ? "" : Marshal.PtrToStringUni(buffer, length);
            }
            finally { WindowsDeleteString(h); }
        }
    }

    internal static class Win32
    {
        [DllImport("dwmapi.dll")]
        public static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
        public const int DWMWA_CLOAKED = 14;
        public const int DWM_CLOAKED_SHELL = 2;

        [DllImport("user32.dll")] public static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] public static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        public const uint GA_ROOTOWNER = 3;
        [DllImport("user32.dll")] public static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] public static extern int GetWindowTextLength(IntPtr hwnd);
        [DllImport("user32.dll")] public static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        public const uint GW_OWNER = 4;
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] public static extern IntPtr GetWindowLongPtr(IntPtr hwnd, int index);
        public const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        public const long WS_CHILD = 0x40000000L, WS_EX_TOOLWINDOW = 0x80L, WS_EX_APPWINDOW = 0x40000L, WS_EX_NOACTIVATE = 0x08000000L;
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] public static extern int GetClassName(IntPtr hwnd, System.Text.StringBuilder name, int max);

        public delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] public static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        public static extern uint SendInput(uint count, INPUT[] inputs, int size);

        [StructLayout(LayoutKind.Sequential)]
        public struct INPUT { public uint type; public KEYBDINPUT ki; public long pad1; }

        [StructLayout(LayoutKind.Sequential)]
        public struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }

        public const uint INPUT_KEYBOARD = 1, KEYEVENTF_KEYUP = 2, KEYEVENTF_EXTENDEDKEY = 1;
    }
}
