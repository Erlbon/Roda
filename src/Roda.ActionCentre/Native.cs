using System;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace Roda.ActionCentre
{
    internal static class Native
    {
        private const int GWL_EXSTYLE = -20;
        private const long WS_EX_TRANSPARENT = 0x00000020;
        private const long WS_EX_TOOLWINDOW = 0x00000080;
        private const long WS_EX_NOACTIVATE = 0x08000000;
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOACTIVATE = 0x0010;
        private const uint SWP_SHOWWINDOW = 0x0040;

        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
        private static extern IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
        private static extern IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

        [DllImport("shell32.dll")]
        private static extern int SHQueryUserNotificationState(out int state);

        private const int QUNS_PRESENTATION_MODE = 4;

        /// <summary>3055A: Windows says the user is presenting (its presentation settings, or a presentation app).</summary>
        public static bool WindowsIsPresenting() => SHQueryUserNotificationState(out int state) == 0 && state == QUNS_PRESENTATION_MODE;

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

        /// <summary>Makes the window one that is only looked at: every click goes to what is behind it, in any program.</summary>
        public static IntPtr MakeClickThrough(Window w)
        {
            IntPtr hwnd = MakeNoActivate(w);
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64() | WS_EX_TRANSPARENT));
            return hwnd;
        }

        /// <summary>A tool window is not in Alt+Tab and shows on every desktop. This one can take the focus.</summary>
        public static IntPtr MakeToolWindow(Window w)
        {
            IntPtr hwnd = new WindowInteropHelper(w).EnsureHandle();
            SetWindowLongPtr(hwnd, GWL_EXSTYLE, new IntPtr(GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64() | WS_EX_TOOLWINDOW));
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

        /// <summary>Makes a window the keyboard's, so a box on it can be typed in. A menu's or a pop-up's: MenuKeyboard.</summary>
        public static void TakeFocus(IntPtr hwnd) => SetForegroundWindow(hwnd);

        [DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hWnd, int cmd);

        /// <summary>Hides a window (the docked phone screen while the panel is away, 2740A).</summary>
        public static void HideWindow(IntPtr hwnd) => ShowWindow(hwnd, 0);   // SW_HIDE

        [DllImport("user32.dll")]
        public static extern bool IsWindowVisible(IntPtr hWnd);

        private const long WS_EX_TOPMOST = 0x00000008;
        private const uint SWP_NOZORDER = 0x0004;

        /// <summary>Places a window in device pixels, topmost, without activating it. A window that is already shown and
        /// topmost keeps its place in the stack: every move of the rail, the panel or the clock used to lift it over the
        /// screen grabber's picker, which is topmost too (the owner, 21 Dec 2026).</summary>
        public static void PlaceTopmost(IntPtr hwnd, int x, int y, int width, int height)
        {
            bool settled = IsWindowVisible(hwnd) && (GetWindowLongPtr(hwnd, GWL_EXSTYLE).ToInt64() & WS_EX_TOPMOST) != 0;
            SetWindowPos(hwnd, HWND_TOPMOST, x, y, width, height, SWP_NOACTIVATE | SWP_SHOWWINDOW | (settled ? SWP_NOZORDER : 0));
        }

        [DllImport("gdi32.dll")]
        private static extern IntPtr CreateRectRgn(int left, int top, int right, int bottom);

        [DllImport("user32.dll")]
        private static extern int SetWindowRgn(IntPtr hWnd, IntPtr hRgn, bool redraw);

        /// <summary>Places a panel that slides in over its screen's edge, with its left edge at <paramref name="x"/>. Only what lies
        /// in <paramref name="open"/>, its place when open, draws and takes clicks: beyond the edge there can be another screen
        /// (16 Dec 2026). The clip never lags the move: it narrows before the window moves and widens after.</summary>
        public static void PlaceSliding(IntPtr hwnd, int x, System.Drawing.Rectangle open, bool opening)
        {
            (int offset, int width) = EdgeGeometry.VisibleSpan(x, open.Width, open.Left, open.Right);
            if (!opening) Clip();
            PlaceTopmost(hwnd, x, open.Top, open.Width, open.Height);
            if (opening) Clip();

            void Clip() => SetWindowRgn(hwnd, CreateRectRgn(offset, 0, offset + width, open.Height), true);   // the system owns the region
        }

        private const uint SWP_NOSIZE = 0x0001;
        private const uint SWP_NOMOVE = 0x0002;

        [DllImport("user32.dll")]
        private static extern IntPtr GetWindow(IntPtr hWnd, uint cmd);

        /// <summary>13 Dec 2026: puts the window just above the highest of <paramref name="bars"/> that is above it, and
        /// leaves it where it is when none is. A menu or tooltip over it stays in front (the owner: the rail's menus opened
        /// "underneath" while it put itself on top of everything once a second).</summary>
        public static void RaiseAbove(IntPtr hwnd, System.Collections.Generic.IReadOnlyCollection<IntPtr> bars)
        {
            const uint GW_HWNDPREV = 3;
            IntPtr highest = IntPtr.Zero;
            for (IntPtr w = GetWindow(hwnd, GW_HWNDPREV); w != IntPtr.Zero; w = GetWindow(w, GW_HWNDPREV))
                if (System.Linq.Enumerable.Contains(bars, w)) highest = w;
            if (highest == IntPtr.Zero) return;
            IntPtr over = GetWindow(highest, GW_HWNDPREV);
            SetWindowPos(hwnd, over == IntPtr.Zero ? HWND_TOPMOST : over, 0, 0, 0, 0, SWP_NOMOVE | SWP_NOSIZE | SWP_NOACTIVATE);
        }
    }
}
