// Roda addition (11 Dec 2026, card 2693A; worklist W10). Licensed under the Apache License 2.0, like the rest of this tree.
// Desktop build only: the menu bar adds it under #if !RODAPE.
#if !RODAPE
using System;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Roda.Common;

namespace Roda.MenuBar
{
    /// <summary>
    /// "The window in front changed" without a timer (2693A): Windows' own events, the foreground window changing
    /// (EVENT_SYSTEM_FOREGROUND), the foreground window's name changing (EVENT_OBJECT_NAMECHANGE) and the end of a
    /// move or resize by the user (EVENT_SYSTEM_MOVESIZEEND, so a program dragged to another screen is followed).
    /// One set of hooks for every menu bar, set on the first subscriber and removed with the last. The callbacks come to
    /// the UI thread; they are folded into one handler call at background priority, so a burst of title changes costs
    /// one look at the foreground window. Moving a window to another screen with a keyboard shortcut gives no event the
    /// menu bar can use; the name appears on the next change of the front program.
    /// </summary>
    internal static class ForegroundEvents
    {
        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint EVENT_SYSTEM_MOVESIZEEND = 0x000B;
        private const uint EVENT_OBJECT_NAMECHANGE = 0x800C;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private const uint WINEVENT_SKIPOWNPROCESS = 0x0002;
        private const uint GA_ROOT = 2;

        private delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

        private static event Action Changed;
        private static int _users;
        private static readonly IntPtr[] Hooks = new IntPtr[2];
        private static ObjectEvents _names;
        private static WinEventProc _proc;          // kept alive: Windows calls it
        private static Dispatcher _dispatcher;
        private static bool _queued;

        /// <summary>Calls <paramref name="handler"/> on the UI thread after the front window, its name or (by the user's
        /// hand) its place changed. Call on the UI thread.</summary>
        public static void Subscribe(Action handler)
        {
            Changed += handler;
            if (++_users == 1) Install();
        }

        public static void Unsubscribe(Action handler)
        {
            Changed -= handler;
            if (_users > 0 && --_users == 0) Remove();
        }

        private static void Install()
        {
            _dispatcher = Dispatcher.CurrentDispatcher;
            _proc = OnEvent;
            // Roda's own windows count here: as the shell a closed program leaves the empty desktop, which is Roda's, in front
            Hooks[0] = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _proc, 0, 0, WINEVENT_OUTOFCONTEXT);
            Hooks[1] = SetWinEventHook(EVENT_SYSTEM_MOVESIZEEND, EVENT_SYSTEM_MOVESIZEEND, IntPtr.Zero, _proc, 0, 0, WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
            _names = new ObjectEvents(EVENT_OBJECT_NAMECHANGE, EVENT_OBJECT_NAMECHANGE, 0, skipOwnProcess: true, OnNameChange);
            if (Array.Exists(Hooks, h => h == IntPtr.Zero))
                ManagedShell.Common.Logging.ShellLogger.Warning("Foreground events: a hook failed, the front program name may not follow");
        }

        private static void Remove()
        {
            for (int i = 0; i < Hooks.Length; i++)
            {
                if (Hooks[i] != IntPtr.Zero) UnhookWinEvent(Hooks[i]);
                Hooks[i] = IntPtr.Zero;
            }
            _names?.Dispose();
            _names = null;
        }

        private static void OnEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (WakeTrace.On) WakeTrace.Count("winevent ForegroundEvents 0x" + evt.ToString("X4"));
            QueueChanged();
        }

        private static void OnNameChange(uint evt, IntPtr hwnd)
        {
            if (WakeTrace.On) WakeTrace.Count("winevent ForegroundEvents 0x" + evt.ToString("X4"));
            // only the name of the one in front
            IntPtr fg = GetForegroundWindow();
            if (fg == IntPtr.Zero || (hwnd != fg && GetAncestor(hwnd, GA_ROOT) != GetAncestor(fg, GA_ROOT))) return;
            QueueChanged();
        }

        private static void QueueChanged()
        {
            if (_queued || _dispatcher == null) return;
            _queued = true;
            _dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(() =>
            {
                _queued = false;
                try { Changed?.Invoke(); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Foreground events: " + ex.Message); }
            }));
        }

        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
    }
}
#endif
