// RodaPE addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// Win32 calls for the RodaPE window bar (RodaBar): finding top-level windows on its own (so a window ManagedShell
// skipped still gets an entry), reading state (minimised, not responding, in front), icons, file names, and the
// window commands (bring to front, minimise, maximise, restore, close).

using System;
using System.Collections.Generic;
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
        [DllImport("user32.dll")] internal static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern bool IsHungAppWindow(IntPtr hWnd);
        [DllImport("user32.dll")] internal static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int nCmdShow);
        [DllImport("user32.dll")] private static extern IntPtr GetLastActivePopup(IntPtr hWnd);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetClassLongPtrW")] private static extern IntPtr GetClassLongPtr(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint Msg, IntPtr wParam, IntPtr lParam, uint fuFlags, uint uTimeout, out IntPtr lpdwResult);
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int dwProcessId);
        [DllImport("user32.dll")] private static extern void SwitchToThisWindow(IntPtr hWnd, bool fAltTab);

        private const int GWL_STYLE = -16, GWL_EXSTYLE = -20;
        private const int SW_MINIMIZE = 6, SW_RESTORE = 9, SW_MAXIMIZE = 3;
        private const uint WM_SYSCOMMAND = 0x0112, WM_GETICON = 0x007F;
        private const int SC_CLOSE = 0xF060;
        private const uint SMTO_ABORTIFHUNG = 0x2;
        private const int GCLP_HICON = -14, GCLP_HICONSM = -34;

        internal static readonly uint OwnPid = (uint)Environment.ProcessId;

        [DllImport("user32.dll")] private static extern bool RedrawWindow(IntPtr hWnd, IntPtr rect, IntPtr region, uint flags);

        private const uint RDW_INVALIDATE = 0x1, RDW_ERASE = 0x4, RDW_ALLCHILDREN = 0x80, RDW_UPDATENOW = 0x100, RDW_FRAME = 0x400;

        internal static void Repaint(IntPtr h) =>
            RedrawWindow(h, IntPtr.Zero, IntPtr.Zero, RDW_INVALIDATE | RDW_ERASE | RDW_ALLCHILDREN | RDW_UPDATENOW | RDW_FRAME);

        [StructLayout(LayoutKind.Sequential)] private struct Rect { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out Rect rect);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out Rect value, int size);
        private const int DWMWA_EXTENDED_FRAME_BOUNDS = 9;

        private static System.Drawing.Rectangle? PlaceOf(IntPtr h, bool visibleFrame)
        {
            Rect r = default;
            // the frame that is seen, without the invisible border Windows gives a window for its shadow
            bool got = visibleFrame && DwmGetWindowAttribute(h, DWMWA_EXTENDED_FRAME_BOUNDS, out r, Marshal.SizeOf<Rect>()) == 0
                || GetWindowRect(h, out r);
            return got ? System.Drawing.Rectangle.FromLTRB(r.Left, r.Top, r.Right, r.Bottom) : null;
        }

        /// <summary>933: the window in front is a program's own, is shown on this desktop, and lies in the place of the bar.
        /// The desktop and Roda's own windows are no such window.</summary>
        internal static bool ActiveWindowReachesInto(IntPtr bar)
        {
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || fg == bar || GetProcessId(fg) == OwnPid) return false;
            if (!IsWindowVisible(fg) || IsIconic(fg) || Roda.Interop.WindowInterop.IsCloaked(fg) || Roda.Interop.WindowInterop.IsShellClass(fg)) return false;
            return PlaceOf(bar, false) is { } barPlace && PlaceOf(fg, true) is { } windowPlace && Roda.Common.AppBars.Reaches(barPlace, windowPlace);
        }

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

        [DllImport("user32.dll")] private static extern bool IsWindowEnabled(IntPtr hWnd);
        private const long WS_MINIMIZEBOX = 0x20000;

        /// <summary>Card 872, as ManagedShell's CanMinimize: ShowWindow minimises a window that has no minimise box all the
        /// same, so the button's click and menu ask first; a window that is switched off by a dialog of its own is not minimised either. Show desktop takes them all.</summary>
        internal static bool CanMinimize(IntPtr h) => (GetWindowLongPtr(h, GWL_STYLE).ToInt64() & WS_MINIMIZEBOX) != 0 && IsWindowEnabled(h);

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
        private const long WS_THICKFRAME = 0x40000, WS_CAPTION = 0xC00000;

        /// <summary>Windows' own system menu offers Size only for a window with a sizing border.</summary>
        internal static bool CanSize(IntPtr h) => (GetWindowLongPtr(h, GWL_STYLE).ToInt64() & WS_THICKFRAME) != 0;

        /// <summary>A program takes this style away when it goes full screen.</summary>
        internal static bool HasTitle(IntPtr h) => (GetWindowLongPtr(h, GWL_STYLE).ToInt64() & WS_CAPTION) == WS_CAPTION;

        internal static void StartMove(IntPtr h) => StartSystemCommand(h, SC_MOVE);
        internal static void StartSize(IntPtr h) => StartSystemCommand(h, SC_SIZE);

        private static void StartSystemCommand(IntPtr h, int command)
        {
            BringToFront(h);
            PostMessage(h, WM_SYSCOMMAND, (IntPtr)command, IntPtr.Zero);
        }

        // 871: never Roda itself, never Explorer (its file windows share one process with the desktop and the taskbar),
        // never the host of the Store apps (all of them would go).
        private static readonly string[] NeverEnd = { "explorer.exe", "ApplicationFrameHost.exe" };

        internal static bool CanEndNow(IntPtr h, string exePath)
        {
            uint pid = GetProcessId(h);
            if (pid == 0 || pid == OwnPid) return false;
            string file = string.IsNullOrEmpty(exePath) ? "" : Path.GetFileName(exePath);
            return !Array.Exists(NeverEnd, n => string.Equals(n, file, StringComparison.OrdinalIgnoreCase));
        }
    }
}
