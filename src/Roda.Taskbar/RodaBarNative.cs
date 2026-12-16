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

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc lpEnumFunc, IntPtr lParam);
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

        internal static List<IntPtr> FindTaskbarWindows() => Roda.Interop.WindowInterop.FindTaskbarWindows();

        internal static bool IsTaskbarWindow(IntPtr h) => Roda.Interop.WindowInterop.IsTaskbarWindow(h);

        internal static string GetTitle(IntPtr h) => Roda.Interop.WindowInterop.GetWindowTitle(h);

        internal static uint GetProcessId(IntPtr h) => Roda.Interop.WindowInterop.GetProcessId(h);

        internal static string GetExePath(IntPtr h) => Roda.Interop.WindowInterop.GetWindowProcessImagePath(h);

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

        // 871 (16 Dec 2026, RetroBar's way, Apache): Move and Size as on the window's own system menu: the window comes
        // forward, then the arrow keys or the mouse move or size it, Enter ends, Esc puts it back.
        private const int SC_MOVE = 0xF010, SC_SIZE = 0xF000;
        private const long WS_THICKFRAME = 0x40000;

        /// <summary>Windows' own system menu offers Size only for a window with a sizing border.</summary>
        internal static bool CanSize(IntPtr h) => (GetWindowLongPtr(h, GWL_STYLE).ToInt64() & WS_THICKFRAME) != 0;

        internal static void StartMove(IntPtr h) => StartSystemCommand(h, SC_MOVE);
        internal static void StartSize(IntPtr h) => StartSystemCommand(h, SC_SIZE);

        private static void StartSystemCommand(IntPtr h, int command)
        {
            BringToFront(h);
            PostMessage(h, WM_SYSCOMMAND, (IntPtr)command, IntPtr.Zero);
        }

        // 871: End task ends the window's program at once, as Windows 11's taskbar and Task Manager do (unsaved work is
        // lost). Never Roda itself, never Explorer (its file windows share one process with the desktop and the
        // taskbar), never the host of the Store apps (all of them would go).
        private static readonly string[] NeverEnd = { "explorer.exe", "ApplicationFrameHost.exe" };

        internal static bool CanEndTask(IntPtr h, string exePath)
        {
            uint pid = GetProcessId(h);
            if (pid == 0 || pid == OwnPid) return false;
            string file = string.IsNullOrEmpty(exePath) ? "" : Path.GetFileName(exePath);
            return !Array.Exists(NeverEnd, n => string.Equals(n, file, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>False when Windows refused (a program run as administrator while Roda is not, or one already gone);
        /// the reason is in <paramref name="error"/>.</summary>
        internal static bool EndTask(IntPtr h, out string error)
        {
            error = null;
            try
            {
                using (var p = Process.GetProcessById((int)GetProcessId(h))) p.Kill();
                return true;
            }
            catch (Exception ex) when (ex is ArgumentException || ex is InvalidOperationException || ex is System.ComponentModel.Win32Exception)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
