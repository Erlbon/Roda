// RodaPE addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Win32 calls for the RodaPE window bar (RodaBar): finding top-level windows on its own (so a window ManagedShell
// skipped still gets an entry), reading state (minimised, not responding, in front), icons, file names, and the
// window commands (bring to front, minimise, maximise, restore, close).

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Roda.Taskbar
{
    internal static class RodaBarNative
    {
        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        /// <summary>Roda addition (10 Dec 2026): one screen's own scaling (1.0 = 96 dpi, 1.25 = 120 dpi), or
        /// <paramref name="fallback"/> when Windows cannot say.</summary>
        internal static double ScreenScale(IntPtr monitor, double fallback)
        {
            if (monitor == IntPtr.Zero) return fallback;
            try
            {
                return GetDpiForMonitor(monitor, 0 /* MDT_EFFECTIVE_DPI */, out uint dpiX, out _) == 0 && dpiX > 0
                    ? dpiX / 96d
                    : fallback;
            }
            catch (Exception ex) when (ex is DllNotFoundException || ex is EntryPointNotFoundException)
            {
                return fallback;
            }
        }

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
        [DllImport("shcore.dll")] private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool IsHungAppWindow(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hWnd, uint uCmd);
        [DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint lpdwProcessId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder lpString, int nMaxCount);
        [DllImport("user32.dll")] private static extern int GetWindowTextLength(IntPtr hWnd);
        // 32-bit user32.dll has no GetWindowLongPtrW/GetClassLongPtrW (they are macros for the plain
        // functions there), so the x86 build must call GetWindowLongW/GetClassLongW instead.
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] private static extern IntPtr GetClassLongPtr64(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetClassLongW")] private static extern int GetClassLong32(IntPtr hWnd, int nIndex);

        private static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex) =>
            IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : new IntPtr(GetWindowLong32(hWnd, nIndex));

        private static IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex) =>
            IntPtr.Size == 8 ? GetClassLongPtr64(hWnd, nIndex) : new IntPtr(GetClassLong32(hWnd, nIndex));
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int dwProcessId);
        [DllImport("user32.dll")] private static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int dwAttribute, out int pvAttribute, int cbAttribute);
        [DllImport("kernel32.dll")] private static extern IntPtr OpenProcess(uint access, bool inherit, uint pid);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr h);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern bool QueryFullProcessImageName(IntPtr hProcess, int flags, StringBuilder text, ref int size);

        private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x80, WS_EX_APPWINDOW = 0x40000, WS_EX_NOACTIVATE = 0x08000000;
        private const long WS_CHILD = 0x40000000;
        private const uint GW_OWNER = 4;
        private const int SW_MINIMIZE = 6, SW_RESTORE = 9, SW_MAXIMIZE = 3;
        private const uint WM_SYSCOMMAND = 0x0112, WM_GETICON = 0x007F;
        private const int SC_CLOSE = 0xF060;
        private const uint SMTO_ABORTIFHUNG = 0x2;
        private const int GCLP_HICON = -14, GCLP_HICONSM = -34;
        private const int DWMWA_CLOAKED = 14;
        private const uint PROCESS_QUERY_LIMITED_INFORMATION = 0x1000;

        private static readonly uint OwnPid = (uint)Process.GetCurrentProcess().Id;

        /// <summary>Every top-level window that a taskbar should show, by our own rule (Windows' classic rule):
        /// visible, has a title, not a tool window, not a child, not owned unless it asks for a button
        /// (WS_EX_APPWINDOW), not cloaked, and not one of the shell's own windows (Cairo's bars and desktop).</summary>
        internal static List<IntPtr> FindTaskbarWindows()
        {
            var found = new List<IntPtr>();
            EnumWindows((h, l) =>
            {
                try
                {
                    if (IsTaskbarWindow(h)) found.Add(h);
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        internal static bool IsTaskbarWindow(IntPtr h)
        {
            if (!IsWindowVisible(h)) return false;
            if (GetWindowTextLength(h) == 0) return false;
            long style = GetWindowLongPtr(h, GWL_STYLE).ToInt64();
            long ex = GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64();
            if ((style & WS_CHILD) != 0) return false;
            if ((ex & WS_EX_TOOLWINDOW) != 0) return false;
            bool appWindow = (ex & WS_EX_APPWINDOW) != 0;
            if (!appWindow && GetWindow(h, GW_OWNER) != IntPtr.Zero) return false;
            if (!appWindow && (ex & WS_EX_NOACTIVATE) != 0) return false;
            if (IsCloaked(h)) return false;
            GetWindowThreadProcessId(h, out uint pid);
            if (pid == OwnPid) return false;
            if (IsShellClass(h)) return false;
            return true;
        }

        // RodaPE change (2 Dec 2026, card 426): Explorer's desktop and taskbar windows ("Program Manager" and friends)
        // are never listed, on a normal Windows where Explorer runs beside Roda.
        private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Progman", "WorkerW", "Shell_TrayWnd" };

        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder lpClassName, int nMaxCount);

        private static bool IsShellClass(IntPtr h)
        {
            var sb = new StringBuilder(64);
            return GetClassName(h, sb, sb.Capacity) > 0 && ShellClasses.Contains(sb.ToString());
        }

        private static bool IsCloaked(IntPtr h)
        {
            try
            {
                return DwmGetWindowAttribute(h, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;
            }
            catch
            {
                return false; // no DWM (plain WinPE): nothing is cloaked
            }
        }

        internal static string GetTitle(IntPtr h)
        {
            int len = GetWindowTextLength(h);
            if (len <= 0) return "";
            var sb = new StringBuilder(len + 1);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        internal static uint GetProcessId(IntPtr h)
        {
            GetWindowThreadProcessId(h, out uint pid);
            return pid;
        }

        internal static string GetExePath(IntPtr h)
        {
            uint pid = GetProcessId(h);
            IntPtr hp = OpenProcess(PROCESS_QUERY_LIMITED_INFORMATION, false, pid);
            if (hp == IntPtr.Zero) return "";
            try
            {
                var sb = new StringBuilder(1024);
                int size = sb.Capacity;
                return QueryFullProcessImageName(hp, 0, sb, ref size) ? sb.ToString() : "";
            }
            finally
            {
                CloseHandle(hp);
            }
        }

        /// <summary>The window's own small icon, or its class icon. Null if it has none (the caller then falls
        /// back to the program file's icon, then to a plain window glyph).</summary>
        internal static ImageSource GetWindowIcon(IntPtr h)
        {
            IntPtr hIcon = IntPtr.Zero;
            foreach (int kind in new[] { 2, 0, 1 }) // ICON_SMALL2, ICON_SMALL, ICON_BIG
            {
                SendMessageTimeout(h, WM_GETICON, (IntPtr)kind, IntPtr.Zero, SMTO_ABORTIFHUNG, 100, out hIcon);
                if (hIcon != IntPtr.Zero) break;
            }
            if (hIcon == IntPtr.Zero) hIcon = GetClassLongPtr(h, GCLP_HICONSM);
            if (hIcon == IntPtr.Zero) hIcon = GetClassLongPtr(h, GCLP_HICON);
            if (hIcon == IntPtr.Zero) return null;
            try
            {
                var src = Imaging.CreateBitmapSourceFromHIcon(hIcon, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                src.Freeze();
                return src;
            }
            catch
            {
                return null;
            }
        }

        internal static ImageSource GetFileIcon(string path)
        {
            if (string.IsNullOrEmpty(path) || !File.Exists(path)) return null;
            try
            {
                using (var ico = System.Drawing.Icon.ExtractAssociatedIcon(path))
                {
                    if (ico == null) return null;
                    var src = Imaging.CreateBitmapSourceFromHIcon(ico.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                    src.Freeze();
                    return src;
                }
            }
            catch
            {
                return null;
            }
        }

        internal static void BringToFront(IntPtr h)
        {
            // A window with a modal dialog open: bring the dialog, as Windows' own taskbar does.
            IntPtr target = GetLastActivePopup(h);
            if (target == IntPtr.Zero || !IsWindowVisible(target)) target = h;
            if (IsIconic(h)) ShowWindow(h, SW_RESTORE);
            AllowSetForegroundWindow(-1);
            if (!SetForegroundWindow(target))
            {
                // Some windows refuse a plain SetForegroundWindow from another process; this is what Alt+Tab uses.
                SwitchToThisWindow(target, true);
            }
        }

        internal static void Minimize(IntPtr h) => ShowWindow(h, SW_MINIMIZE);
        internal static void Maximize(IntPtr h) { ShowWindow(h, SW_MAXIMIZE); SetForegroundWindow(h); }
        internal static void Restore(IntPtr h) { ShowWindow(h, SW_RESTORE); SetForegroundWindow(h); }
        // RodaPE change (2 Dec 2026, card 441): the unused Show(IntPtr) is removed

        // RodaPE addition (3 Dec 2026): keep a window on top of the others (Windows' "always on top", WS_EX_TOPMOST).
        [DllImport("user32.dll", SetLastError = true)]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint flags);
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1), HWND_NOTOPMOST = new IntPtr(-2);
        private const uint SWP_NOSIZE = 0x1, SWP_NOMOVE = 0x2, SWP_NOACTIVATE = 0x10;
        private const long WS_EX_TOPMOST = 0x8;

        internal static bool IsTopmost(IntPtr h) => (GetWindowLongPtr(h, GWL_EXSTYLE).ToInt64() & WS_EX_TOPMOST) != 0;

        /// <summary>Turns "kept on top" on or off. False when Windows refuses, for example for a window of a program
        /// run as administrator while Roda is not.</summary>
        internal static bool SetTopmost(IntPtr h, bool onTop) =>
            SetWindowPos(h, onTop ? HWND_TOPMOST : HWND_NOTOPMOST, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);

        /// <summary>Asks the window to close, as its own X button would (it may still ask "save changes?").</summary>
        internal static void Close(IntPtr h) => PostMessage(h, WM_SYSCOMMAND, (IntPtr)SC_CLOSE, IntPtr.Zero);
    }
}
