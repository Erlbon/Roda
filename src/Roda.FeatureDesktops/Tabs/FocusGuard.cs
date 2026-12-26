// Roda addition (17 Dec 2026, cards 3703A, 3709A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Roda.FeatureDesktops.Tabs
{
    /// <summary>
    /// Other programs may not take the focus from the active tab (the owner, 17 Dec 2026: "The other programs are then
    /// prohibited from stealing the focus from the active tab"). While a tab's program is showing, a change of the
    /// foreground window to a program that is neither Roda nor that tab's program, with no key or mouse input in the
    /// last two seconds, is undone: the tab's window gets the focus back. A change the person caused (a click, Alt+Tab,
    /// the Start menu) is left alone.
    /// </summary>
    public sealed class FocusGuard : IDisposable
    {
        public static readonly TimeSpan RecentInput = TimeSpan.FromSeconds(2);

        // a program that takes the focus back every time gets MaxUndos answers in UndoWindow, then is left to it: no loop
        private const int MaxUndos = 5;
        private static readonly TimeSpan UndoWindow = TimeSpan.FromSeconds(3);

        /// <summary>A game's window put in a tab by itself (Roda started while it ran) may take the keyboard when nobody,
        /// Roda or the game has it, never from another program the person is using.</summary>
        public static bool MayTakeForeground(int frontProcess, int rodaProcess, int gameProcess) =>
            frontProcess == 0 || frontProcess == rodaProcess || frontProcess == gameProcess;

        /// <summary>The rule, apart from Windows: true when the focus should be given back to the active tab.</summary>
        public static bool ShouldRestore(bool tabShowing, int newProcess, int rodaProcess, int activeProcess,
                                           TimeSpan sinceInput, bool tooManyUndos) =>
            tabShowing && !tooManyUndos && newProcess != rodaProcess && newProcess != activeProcess && sinceInput > RecentInput;

        private delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        private const uint EVENT_SYSTEM_FOREGROUND = 3, WINEVENT_OUTOFCONTEXT = 0;
        private const int DWMWA_CLOAKED = 14;

        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr mod, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr h, out uint pid);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr h);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool AttachThreadInput(uint from, uint to, bool attach);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr h);
        [DllImport("user32.dll")] private static extern bool GetLastInputInfo(ref LASTINPUTINFO info);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr h, int attribute, out int value, int size);
        [StructLayout(LayoutKind.Sequential)] private struct LASTINPUTINFO { public uint Size; public uint Time; }

        private readonly Func<(IntPtr Window, int Process)> _active;
        private readonly WinEventProc _callback;
        private readonly int _roda = Process.GetCurrentProcess().Id;
        private IntPtr _hook;
        private readonly System.Collections.Generic.Queue<DateTime> _undone = new System.Collections.Generic.Queue<DateTime>();

        /// <param name="active">The active tab's window and its program, or (zero, 0) when no program's tab is showing.
        /// Asked on each change of the foreground window.</param>
        public FocusGuard(Func<(IntPtr Window, int Process)> active)
        {
            _active = active;
            _callback = OnForeground;
            _hook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _callback, 0, 0, WINEVENT_OUTOFCONTEXT);
        }

        private void OnForeground(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            (IntPtr window, int process) = _active();
            // a window on another virtual desktop is cloaked: giving it the focus would switch desktops
            bool showing = window != IntPtr.Zero && IsWindowVisible(window) && !Cloaked(window);
            GetWindowThreadProcessId(hwnd, out uint pid);
            DateTime now = DateTime.UtcNow;
            while (_undone.Count > 0 && now - _undone.Peek() > UndoWindow) _undone.Dequeue();
            if (!ShouldRestore(showing, (int)pid, _roda, process, SinceInput(), _undone.Count >= MaxUndos)) return;
            _undone.Enqueue(now);
            Restore(window);
        }

        private static bool Cloaked(IntPtr window) =>
            DwmGetWindowAttribute(window, DWMWA_CLOAKED, out int cloaked, sizeof(int)) == 0 && cloaked != 0;

        private static TimeSpan SinceInput()
        {
            var info = new LASTINPUTINFO { Size = (uint)Marshal.SizeOf<LASTINPUTINFO>() };
            if (!GetLastInputInfo(ref info)) return TimeSpan.MaxValue;
            return TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount - info.Time));
        }

        /// <summary>Windows only lets the program that has the focus hand it on, so this process joins the input of the
        /// window that took it for a moment.</summary>
        internal static void Restore(IntPtr window)
        {
            uint taker = GetWindowThreadProcessId(GetForegroundWindow(), out _);
            uint me = GetCurrentThreadId();
            bool attached = taker != 0 && taker != me && AttachThreadInput(me, taker, true);
            SetForegroundWindow(window);
            if (attached) AttachThreadInput(me, taker, false);
        }

        public void Dispose()
        {
            if (_hook == IntPtr.Zero) return;
            UnhookWinEvent(_hook);
            _hook = IntPtr.Zero;
        }
    }
}
