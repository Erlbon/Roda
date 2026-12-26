// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 19 Dec 2026: with Windows' app host up (WindowsAppsHost), Windows tells the host, not Roda, about the Win key pressed
// alone and about Ctrl+Esc, and opens its own Start menu. A keyboard hook catches both first. It does not see keys typed
// into a program run as administrator, where Windows' Start menu still opens.
// 22 Dec 2026: the host also keeps Win+X from RegisterHotKey (tried in the VM: the power tools menu did not open on
// it), so the hook catches Win+X as well. 25 Dec 2026 (4321A): and Win+Tab, which the host takes too.
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace Roda.Common
{
    /// <summary>Which key events mean "the Win key was pressed alone".</summary>
    public sealed class LoneWinRule
    {
        private bool _alone;

        public static bool IsWin(int key) => key == 0x5B || key == 0x5C;

        /// <summary>True when this event releases a Win key that nothing else was pressed with.</summary>
        public bool Released(int key, bool down)
        {
            // every press starts afresh, so a release that never came (Win+L) leaves nothing behind
            if (down) { _alone = IsWin(key); return false; }
            if (!IsWin(key) || !_alone) return false;
            _alone = false;
            return true;
        }
    }

    public sealed class WinKeyHook : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13, WM_KEYDOWN = 0x100, WM_SYSKEYDOWN = 0x104;
        private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_ESCAPE = 0x1B;
        private const uint Extended = 1, KeyUp = 2;
        private const byte NoSuchKey = 0xE8;   // a key code nothing uses
        private static readonly IntPtr Own = new IntPtr(0x526F6461);   // marks the key this hook sends

        private readonly LoneWinRule _rule = new LoneWinRule();
        private readonly Action _pressed;
        private readonly IReadOnlyDictionary<int, Action> _withWin;
        private readonly HookProc _proc;
        private Dispatcher _dispatcher;
        private bool _escapeHeld;
        private readonly HashSet<int> _held = new HashSet<int>();

        /// <param name="pressed">The Win key alone or Ctrl+Esc. Called on the hook's thread; it must hand the work on and return at once.</param>
        /// <param name="withWin">What a key does together with Win, by its virtual key code; the same rule.</param>
        public WinKeyHook(Action pressed, IReadOnlyDictionary<int, Action> withWin)
        {
            _pressed = pressed;
            _withWin = withWin;
            _proc = OnKey;
            // a thread of its own: every key in Windows waits for the hook, so it must not wait for Roda's windows
            var ready = new ManualResetEventSlim();
            new Thread(() =>
            {
                _dispatcher = Dispatcher.CurrentDispatcher;
                IntPtr hook = SetWindowsHookEx(WH_KEYBOARD_LL, _proc, GetModuleHandle(null), 0);
                if (hook == IntPtr.Zero)
                    ManagedShell.Common.Logging.ShellLogger.Warning($"Win key: no keyboard hook ({new Win32Exception().Message}); Windows' Start menu opens on it.");
                ready.Set();
                Dispatcher.Run();
                if (hook != IntPtr.Zero) UnhookWindowsHookEx(hook);
            }) { IsBackground = true, Name = "WinKeyHook" }.Start();
            ready.Wait();
        }

        public void Dispose() => _dispatcher.InvokeShutdown();

        private IntPtr OnKey(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                var key = Marshal.PtrToStructure<KeyInfo>(lParam);
                bool down = wParam == (IntPtr)WM_KEYDOWN || wParam == (IntPtr)WM_SYSKEYDOWN;
                if (key.Extra != Own)
                {
                    if (key.Key == VK_ESCAPE && (down ? Held(VK_CONTROL) && !Held(VK_SHIFT) && !Held(VK_MENU) : _escapeHeld))
                    {
                        if (down && !_escapeHeld) _pressed();
                        _escapeHeld = down;
                        _rule.Released(key.Key, true);
                        return (IntPtr)1;   // kept from Windows
                    }
                    if (_withWin.TryGetValue(key.Key, out Action act) && (down ? (Held(0x5B) || Held(0x5C)) && !Held(VK_SHIFT) && !Held(VK_CONTROL) && !Held(VK_MENU) : _held.Contains(key.Key)))
                    {
                        if (!down) _held.Remove(key.Key);
                        else if (_held.Add(key.Key))
                        {
                            // Windows has seen no key with the Win key, so its release would open the Start menu
                            keybd_event(NoSuchKey, 0, 0, Own);
                            keybd_event(NoSuchKey, 0, KeyUp, Own);
                            act();
                        }
                        _rule.Released(key.Key, true);
                        return (IntPtr)1;
                    }
                    if (_rule.Released(key.Key, down))
                    {
                        // With another key pressed while Win is down, Windows does not take it for the Win key alone.
                        // The release is kept back and sent again after that key, so the order cannot slip.
                        keybd_event(NoSuchKey, 0, 0, Own);
                        keybd_event(NoSuchKey, 0, KeyUp, Own);
                        keybd_event((byte)key.Key, (byte)key.Scan, KeyUp | Extended, Own);
                        _pressed();
                        return (IntPtr)1;
                    }
                }
            }
            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        private static bool Held(int key) => GetAsyncKeyState(key) < 0;

        private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct KeyInfo
        {
            public int Key;
            public int Scan;
            public int Flags;
            public int Time;
            public IntPtr Extra;
        }

        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr module, uint thread);
        [DllImport("user32.dll")] private static extern bool UnhookWindowsHookEx(IntPtr hook);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern short GetAsyncKeyState(int key);
        [DllImport("user32.dll")] private static extern void keybd_event(byte key, byte scan, uint flags, IntPtr extraInfo);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetModuleHandle(string module);
    }
}
