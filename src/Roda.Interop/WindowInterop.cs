// Roda addition. Licensed under the Apache License 2.0, like the rest of this tree.
// Consolidated, architecture-safe Win32 window and process helpers shared across Roda's shell projects.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;

namespace Roda.Interop
{
    public static class WindowInterop
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        public const int GWL_STYLE = -16;
        public const int GWL_EXSTYLE = -20;
        public const long WS_EX_TOOLWINDOW = 0x80;
        public const long WS_EX_APPWINDOW = 0x40000;
        public const long WS_EX_NOACTIVATE = 0x08000000;
        public const long WS_CHILD = 0x40000000;
        public const uint GW_OWNER = 4;
        public const int GCLP_HICON = -14;
        public const int GCLP_HICONSM = -34;
        private const int DWMWA_CLOAKED = 14;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        private static readonly uint OwnPid = (uint)Environment.ProcessId;

        /// <summary>Explorer desktop, taskbar, and shell host window classes excluded from window lists.</summary>
        public static readonly IReadOnlySet<string> ShellClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "Progman",
            "WorkerW",
            "Shell_TrayWnd",
            "Shell_SecondaryTrayWnd",
            "NotifyIconOverflowWindow",
            "XamlExplorerHostIslandWindow"
        };

        [DllImport("user32.dll")]
        private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        [DllImport("user32.dll")]
        public static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);

        [DllImport("user32.dll")]
        public static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);

        [DllImport("user32.dll")]
        public static extern int GetWindowTextLength(IntPtr hWnd);

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")]
        private static extern IntPtr GetClassLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetClassLongW")]
        private static extern int GetClassLong32(IntPtr hWnd, int nIndex);

        [DllImport("dwmapi.dll")]
        private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool QueryFullProcessImageName(IntPtr hProcess, uint flags, StringBuilder text, ref uint size);

        public static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex) =>
            IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : new IntPtr(GetWindowLong32(hWnd, nIndex));

        public static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr newValue) =>
            IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, newValue) : new IntPtr(SetWindowLong32(hWnd, nIndex, newValue.ToInt32()));

        public static IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex) =>
            IntPtr.Size == 8 ? GetClassLongPtr64(hWnd, nIndex) : new IntPtr(GetClassLong32(hWnd, nIndex));

        public static uint GetProcessId(IntPtr hWnd)
        {
            GetWindowThreadProcessId(hWnd, out uint pid);
            return pid;
        }

        public static string GetWindowTitle(IntPtr hWnd)
        {
            int len = GetWindowTextLength(hWnd);
            if (len <= 0) return string.Empty;
            var sb = new StringBuilder(len + 1);
            GetWindowText(hWnd, sb, sb.Capacity);
            return sb.ToString();
        }

        public static string GetWindowClassName(IntPtr hWnd)
        {
            var sb = new StringBuilder(128);
            return GetClassName(hWnd, sb, sb.Capacity) > 0 ? sb.ToString() : string.Empty;
        }

        /// <summary>One of the texts a program put on its window for the taskbar (System.AppUserModel, propkey.h): 3 = the icon's file,
        /// 4 = the program's name, 5 = the app id. Null when the window has none.</summary>
        public static string? GetAppUserModelText(IntPtr hWnd, uint property)
        {
            var iid = typeof(IPropertyStore).GUID;
            if (SHGetPropertyStoreForWindow(hWnd, ref iid, out IPropertyStore? store) != 0 || store == null) return null;
            try
            {
                var key = new PROPERTYKEY { fmtid = new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), pid = property };
                if (store.GetValue(ref key, out PROPVARIANT value) != 0) return null;
                try { return value.vt == VT_LPWSTR ? Marshal.PtrToStringUni(value.p) : null; }
                finally { PropVariantClear(ref value); }
            }
            catch (Exception) { return null; }
            finally { Marshal.ReleaseComObject(store); }
        }

        private const ushort VT_LPWSTR = 31;

        [StructLayout(LayoutKind.Sequential)] private struct PROPERTYKEY { public Guid fmtid; public uint pid; }

        [StructLayout(LayoutKind.Sequential)]
        private struct PROPVARIANT { public ushort vt; public ushort r1, r2, r3; public IntPtr p; public IntPtr p2; }

        [ComImport, Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IPropertyStore
        {
            [PreserveSig] int GetCount(out uint count);
            [PreserveSig] int GetAt(uint index, out PROPERTYKEY key);
            [PreserveSig] int GetValue(ref PROPERTYKEY key, out PROPVARIANT value);
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetPropertyStoreForWindow(IntPtr hWnd, ref Guid iid, out IPropertyStore? store);

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref PROPVARIANT value);

        public static bool IsShellClass(IntPtr hWnd)
        {
            string cls = GetWindowClassName(hWnd);
            return cls.Length > 0 && ShellClasses.Contains(cls);
        }

        public static bool IsCloaked(IntPtr hWnd)
        {
            try
            {
                return DwmGetWindowAttribute(hWnd, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Full executable path of <paramref name="pid"/>, or null when inaccessible.</summary>
        public static string? GetProcessImagePath(uint pid)
        {
            if (pid == 0) return null;
            IntPtr h = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (h == IntPtr.Zero) return null;
            try
            {
                var sb = new StringBuilder(1024);
                uint size = (uint)sb.Capacity;
                return QueryFullProcessImageName(h, 0, sb, ref size) ? sb.ToString(0, (int)size) : null;
            }
            finally
            {
                CloseHandle(h);
            }
        }

        /// <summary>Whether a process runs as administrator (elevated): null when Windows will not say.</summary>
        public static bool? IsElevated(uint pid)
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

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool OpenProcessToken(IntPtr process, uint access, out IntPtr token);

        [DllImport("advapi32.dll", SetLastError = true)]
        private static extern bool GetTokenInformation(IntPtr token, int cls, out int info, int length, out int returned);

        /// <summary>Full executable path of the process owning <paramref name="hWnd"/>, or empty string.</summary>
        public static string GetWindowProcessImagePath(IntPtr hWnd) =>
            GetProcessImagePath(GetProcessId(hWnd)) ?? string.Empty;

        /// <summary>
        /// Classic top-level taskbar window filter: visible, non-empty title, non-child, non-toolwindow,
        /// unowned (or WS_EX_APPWINDOW), uncloaked (unless <paramref name="allowCloaked"/> permits it),
        /// not owned by Roda, and not an Explorer shell class.
        /// </summary>
        public static bool IsTaskbarWindow(IntPtr hWnd, Func<IntPtr, bool>? allowCloaked = null)
        {
            if (!IsWindowVisible(hWnd)) return false;
            // Roda's own windows first, without a message: asking them for their title length is a message to Roda's
            // UI thread for each one at every scan (14 Dec 2026, W10)
            if (GetProcessId(hWnd) == OwnPid) return false;
            if (GetWindowTextLength(hWnd) == 0) return false;
            long style = GetWindowLongPtr(hWnd, GWL_STYLE).ToInt64();
            long ex = GetWindowLongPtr(hWnd, GWL_EXSTYLE).ToInt64();
            if ((style & WS_CHILD) != 0) return false;
            if ((ex & WS_EX_TOOLWINDOW) != 0) return false;
            bool appWindow = (ex & WS_EX_APPWINDOW) != 0;
            if (!appWindow && GetWindow(hWnd, GW_OWNER) != IntPtr.Zero) return false;
            if (!appWindow && (ex & WS_EX_NOACTIVATE) != 0) return false;
            if (IsCloaked(hWnd) && !(allowCloaked?.Invoke(hWnd) ?? false)) return false;
            if (IsShellClass(hWnd)) return false;
            return true;
        }

        public static List<IntPtr> FindTaskbarWindows(Func<IntPtr, bool>? allowCloaked = null)
        {
            var found = new List<IntPtr>();
            EnumWindows((h, _) =>
            {
                try
                {
                    if (IsTaskbarWindow(h, allowCloaked)) found.Add(h);
                }
                catch
                {
                }
                return true;
            }, IntPtr.Zero);
            foreach (IntPtr h in DockedWindows.Listed())
            {
                if (!found.Contains(h) && IsWindow(h)) found.Add(h);
            }
            return found;
        }

        [DllImport("user32.dll")]
        private static extern bool IsWindow(IntPtr hWnd);
    }

    /// <summary>Roda addition (24 Dec 2026, 2664C, 4241A). The windows of Android apps docked in the program panel: they are
    /// hidden with the panel and keep running, so the classic taskbar rule does not find them, yet the window bar and the
    /// panel's list keep a button for each. The program panel sets both members.</summary>
    public static class DockedWindows
    {
        /// <summary>The docked apps' windows, shown or hidden.</summary>
        public static Func<IReadOnlyList<IntPtr>> Listed { get; set; } = () => Array.Empty<IntPtr>();

        /// <summary>A press on a window's button: when the window is a docked app's, the panel opens on it and this returns true.</summary>
        public static Func<IntPtr, bool> Show { get; set; } = _ => false;
    }
}
