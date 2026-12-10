using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Roda.ActionCentre
{
    internal static class Native
    {
        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TOOLWINDOW = 0x00000080;
        private const long WS_EX_NOACTIVATE = 0x08000000;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;

        // 32-bit user32.dll has no GetWindowLongPtrW/SetWindowLongPtrW (they are macros for the plain
        // functions there), so the x86 build must call GetWindowLongW/SetWindowLongW instead.
        [DllImport("shcore.dll")]
        private static extern int GetDpiForMonitor(IntPtr hmonitor, int dpiType, out uint dpiX, out uint dpiY);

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

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")]
        private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")]
        private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int dwNewLong);

        private static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex) =>
            IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : new IntPtr(GetWindowLong32(hWnd, nIndex));

        private static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong) =>
            IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, dwNewLong) : new IntPtr(SetWindowLong32(hWnd, nIndex, dwNewLong.ToInt32()));

        [DllImport("user32.dll")]
        private static extern bool SetWindowPos(IntPtr hWnd, IntPtr hWndInsertAfter, int x, int y, int cx, int cy, uint uFlags);

        /// <summary>Makes the window a tool window that never takes focus (it must not steal it from a game or a document).</summary>
        public static IntPtr MakeNoActivate(Window w)
        {
            IntPtr hwnd = new WindowInteropHelper(w).EnsureHandle();
            long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE));
            return hwnd;
        }

        /// <summary>A click on the window never takes focus (no tool-window style: an app bar keeps its own).</summary>
        public static void AddNoActivate(IntPtr hwnd)
        {
            long ex = GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE));
        }

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern bool SetProp(IntPtr hWnd, string name, IntPtr data);

        /// <summary>The window property RodaBar's title-bar pins look for: a pin that would land under a window carrying
        /// it hides instead of floating on top (Roda.Taskbar\TitleBarPins.cs uses the same name). A property, so
        /// neither project needs a reference to the other.</summary>
        public const string CoversTitleBarPins = "Roda.CoversTitleBarPins";

        /// <summary>Title-bar pins hide under this window while it is shown.</summary>
        public static void CoverTitleBarPins(IntPtr hwnd) => SetProp(hwnd, CoversTitleBarPins, new IntPtr(1));

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hWnd);

        /// <summary>Gives a never-focused window the focus for a moment: a right-click menu only closes on a click
        /// outside it when its window has the focus (as RodaBar does).</summary>
        public static void TakeFocus(IntPtr hwnd) => SetForegroundWindow(hwnd);

        [DllImport("user32.dll")]
        private static extern IntPtr GetForegroundWindow();

        /// <summary>The window that has the keyboard now (2551A): remembered before the panel takes the keyboard for
        /// its task line, and given it back with <see cref="TakeFocus"/> on Esc.</summary>
        public static IntPtr FocusedWindow() => GetForegroundWindow();

        /// <summary>Places a window in device pixels, topmost, without activating it.</summary>
        public static void PlaceTopmost(IntPtr hwnd, int x, int y, int width, int height)
        {
            SetWindowPos(hwnd, HWND_TOPMOST, x, y, width, height, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }
    }
}
