// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 22 Dec 2026, card 2827: Windows' events about other programs' windows (shown, hidden, destroyed, moved, renamed).
// Windows sends one for every row in every list as well, and hands them over inside GetMessage, before posted messages
// and timers: a program that emptied a list of thousands of rows stopped the thread with the hook for up to a minute,
// and the watchdog ended Roda. So the hooks are on a thread of their own, and only events about a whole window go on.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using ManagedShell.Common.Logging;

namespace Roda.Common
{
    /// <summary>One hook on object events (0x8000 and up) or on the window in front (3); one from <see cref="Reordered"/> tells
    /// that the programs' windows lie in another order, with Windows' own desktop as the window. Dispose ends it. Neither waits for the
    /// hooks' thread, which can be busy with a flood.</summary>
    public sealed class ObjectEvents : IDisposable
    {
        /// <summary>EVENT_OBJECT_REORDER. Every list and toolbar sends it too; those are left out.</summary>
        public const uint Reordered = 0x8004;

        private static readonly Lazy<Dispatcher> HookThread = new Lazy<Dispatcher>(StartThread);

        private readonly Dispatcher _caller = Dispatcher.CurrentDispatcher;
        private readonly Action<uint, IntPtr> _handler;
        private readonly WinEventProc _proc;   // kept alive: Windows calls it
        private readonly HashSet<(uint Event, IntPtr Window)> _waiting = new HashSet<(uint, IntPtr)>();
        private readonly bool _order;
        private IntPtr _hook;
        private volatile bool _disposed;

        /// <param name="processId">The program to follow; 0 for all.</param>
        /// <param name="handler">Called with the event and the window, on the thread that made this. An event that comes
        /// again for the same window before the handler ran is not repeated.</param>
        public ObjectEvents(uint first, uint last, uint processId, bool skipOwnProcess, Action<uint, IntPtr> handler)
        {
            _handler = handler;
            _order = first == Reordered;
            _proc = OnEvent;
            HookThread.Value.BeginInvoke(new Action(() =>
            {
                if (_disposed) return;
                _hook = SetWinEventHook(first, last, IntPtr.Zero, _proc, processId, 0, skipOwnProcess ? WINEVENT_SKIPOWNPROCESS : 0);
                if (_hook == IntPtr.Zero)
                    ShellLogger.Warning($"Window events: no hook for 0x{first:X4} to 0x{last:X4} ({new Win32Exception().Message})");
            }));
        }

        public void Dispose()
        {
            _disposed = true;
            HookThread.Value.BeginInvoke(new Action(() =>
            {
                if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
                _hook = IntPtr.Zero;
            }));
        }

        private void OnEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (_disposed || idChild != 0 || hwnd == IntPtr.Zero) return;
            if (_order ? idObject != OBJID_CLIENT || hwnd != GetDesktopWindow() : idObject != OBJID_WINDOW) return;
            lock (_waiting)
                if (!_waiting.Add((evt, hwnd))) return;
            _caller.BeginInvoke(new Action(() =>
            {
                lock (_waiting) _waiting.Remove((evt, hwnd));
                if (!_disposed) _handler(evt, hwnd);
            }));
        }

        private static Dispatcher StartThread()
        {
            Dispatcher dispatcher = null;
            using var ready = new ManualResetEventSlim();
            new Thread(() =>
            {
                dispatcher = Dispatcher.CurrentDispatcher;
                ready.Set();
                Dispatcher.Run();
            }) { IsBackground = true, Name = "Window events" }.Start();
            ready.Wait();
            return dispatcher;
        }

        private const int OBJID_WINDOW = 0, OBJID_CLIENT = -4;
        private const uint WINEVENT_SKIPOWNPROCESS = 2;   // out of context is 0

        private delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetDesktopWindow();
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
    }
}
