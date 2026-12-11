// Roda addition (new file, 7 Dec 2026, cards 2215A, 2216A, 2217A). Licensed under the Apache License 2.0.
// Moved to Spoke-Fanum on 11 Dec 2026 from Roda (src/Roda.ScreenGrab/GrabKeyWatcher.cs); the dates and cards below are Roda's.
// Roda's key watcher for the screen grabber: a low-level keyboard hook that sees Print Screen (and Win+Shift+S) before
// Windows does, so the key starts Roda's grab while Roda runs. Found on 7 Dec: with Windows 11's default setting "Use
// the Print screen key to open screen capture", RegisterHotKey for Print Screen succeeds but the key never arrives (the
// Snipping Tool opens instead), and Win+Shift+S cannot be registered at all. A hook that swallows the key keeps it from
// Windows; the key goes back to Windows the moment the hook is gone (Roda ends, or the screen grabber's tick is off).
//
// Kept small on purpose (Cairo's old key watcher was taken out over a stuck-key fault): the hook runs on a thread of its
// own with its own message loop, so a busy UI thread never delays typing; it looks only at Print Screen and S, swallows
// only the presses it acts on (and their key-up), and passes every other key on at once. The grab itself is handed to
// Roda's UI thread.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;

namespace Fanum.Engine
{
    public sealed class GrabKeyWatcher : IDisposable
    {
        private const int WH_KEYBOARD_LL = 13;
        private const int WM_KEYDOWN = 0x0100, WM_KEYUP = 0x0101, WM_SYSKEYDOWN = 0x0104, WM_SYSKEYUP = 0x0105;
        private const uint WM_QUIT = 0x0012;
        private const int VK_SHIFT = 0x10, VK_CONTROL = 0x11, VK_MENU = 0x12, VK_LWIN = 0x5B, VK_RWIN = 0x5C;
        // A key no keyboard has, sent after Win+Shift+S is swallowed, so letting go of Win does not open Start (Windows
        // opens Start on a Win press with no other key seen in between).
        private const ushort VK_DUMMY = 0xFF;
        private static readonly IntPtr OwnMark = new IntPtr(0x52474B57);   // "RGKW", on the dummy key we send

        [StructLayout(LayoutKind.Sequential)]
        private struct KBDLLHOOKSTRUCT { public int vkCode, scanCode, flags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam, lParam; public uint time; public int x, y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct KEYBDINPUT { public ushort wVk, wScan; public uint dwFlags, time; public IntPtr dwExtraInfo; }

        [StructLayout(LayoutKind.Explicit)]
        private struct INPUT
        {
            [FieldOffset(0)] public uint type;
            [FieldOffset(8)] public KEYBDINPUT ki;   // 64-bit layout (Roda is 64-bit only, 1783)
            [FieldOffset(8)] private long pad0;
            [FieldOffset(16)] private long pad1;
            [FieldOffset(24)] private long pad2;
            [FieldOffset(32)] private long pad3;   // the union is as large as MOUSEINPUT: 40 bytes in all
        }

        private delegate IntPtr HookProc(int nCode, IntPtr wParam, IntPtr lParam);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern IntPtr SetWindowsHookEx(int idHook, HookProc lpfn, IntPtr hMod, uint dwThreadId);
        [DllImport("user32.dll")]
        private static extern bool UnhookWindowsHookEx(IntPtr hhk);
        [DllImport("user32.dll")]
        private static extern IntPtr CallNextHookEx(IntPtr hhk, int nCode, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")]
        private static extern IntPtr GetModuleHandle(string lpModuleName);
        [DllImport("kernel32.dll")]
        private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll")]
        private static extern int GetMessage(out MSG lpMsg, IntPtr hWnd, uint min, uint max);
        [DllImport("user32.dll")]
        private static extern bool PostThreadMessage(uint threadId, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")]
        private static extern short GetAsyncKeyState(int vKey);
        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint SendInput(uint nInputs, INPUT[] pInputs, int cbSize);

        private readonly Action<GrabKind> _grab;
        private readonly Dispatcher _ui;
        private readonly HookProc _proc;
        private readonly HashSet<int> _swallowUp = new HashSet<int>();
        private IntPtr _hook;
        private uint _threadId;
        private Thread _thread;

        private GrabKeyWatcher(Action<GrabKind> grab, Dispatcher ui)
        {
            _grab = grab;
            _ui = ui;
            _proc = Hook;
        }

        /// <summary>
        /// Starts the watcher; <paramref name="grab"/> runs on <paramref name="ui"/>'s thread. Returns null (and logs
        /// why) when Windows will not take the hook; the caller then falls back to RegisterHotKey.
        /// </summary>
        public static GrabKeyWatcher Start(Action<GrabKind> grab, Dispatcher ui, Action<string> log)
        {
            var w = new GrabKeyWatcher(grab, ui);
            using var ready = new ManualResetEventSlim(false);
            int error = 0;
            w._thread = new Thread(() =>
            {
                w._threadId = GetCurrentThreadId();
                w._hook = SetWindowsHookEx(WH_KEYBOARD_LL, w._proc, GetModuleHandle(null), 0);
                if (w._hook == IntPtr.Zero) error = Marshal.GetLastWin32Error();
                ready.Set();
                if (w._hook == IntPtr.Zero) return;
                while (GetMessage(out _, IntPtr.Zero, 0, 0) > 0) { }
                UnhookWindowsHookEx(w._hook);
                w._hook = IntPtr.Zero;
            })
            { IsBackground = true, Name = "Roda screen grabber keys" };
            w._thread.Start();
            ready.Wait(2000);
            if (w._hook != IntPtr.Zero) return w;
            log?.Invoke($"Screen grabber: the key watcher could not start (error {error}); using Windows' hot keys instead");
            return null;
        }

        public void Dispose()
        {
            if (_thread == null) return;
            PostThreadMessage(_threadId, WM_QUIT, IntPtr.Zero, IntPtr.Zero);
            _thread.Join(1000);
            _thread = null;
        }

        private static bool Down(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;

        private IntPtr Hook(int nCode, IntPtr wParam, IntPtr lParam)
        {
            if (nCode >= 0)
            {
                var k = Marshal.PtrToStructure<KBDLLHOOKSTRUCT>(lParam);
                int msg = (int)wParam;
                int vk = k.vkCode;
                if ((vk == GrabLogic.VkSnapshot || vk == GrabLogic.VkS) && k.dwExtraInfo != OwnMark)
                {
                    if (msg == WM_KEYUP || msg == WM_SYSKEYUP)
                    {
                        if (_swallowUp.Remove(vk)) return new IntPtr(1);
                    }
                    else if (msg == WM_KEYDOWN || msg == WM_SYSKEYDOWN)
                    {
                        if (_swallowUp.Contains(vk)) return new IntPtr(1);   // held down: one grab, no repeats
                        bool win = Down(VK_LWIN) || Down(VK_RWIN);
                        var kind = GrabLogic.KeyToGrab(vk, Down(VK_CONTROL), Down(VK_MENU), Down(VK_SHIFT), win);
                        if (kind != null)
                        {
                            _swallowUp.Add(vk);
                            if (win) SendDummyKey();
                            var grabKind = kind.Value;
                            _ui.BeginInvoke(new Action(() => _grab(grabKind)));
                            return new IntPtr(1);
                        }
                    }
                }
            }
            return CallNextHookEx(_hook, nCode, wParam, lParam);
        }

        private static void SendDummyKey()
        {
            var inputs = new INPUT[2];
            inputs[0].type = 1;   // INPUT_KEYBOARD
            inputs[0].ki = new KEYBDINPUT { wVk = VK_DUMMY, dwExtraInfo = OwnMark };
            inputs[1].type = 1;
            inputs[1].ki = new KEYBDINPUT { wVk = VK_DUMMY, dwFlags = 0x0002, dwExtraInfo = OwnMark };   // KEYEVENTF_KEYUP
            SendInput(2, inputs, Marshal.SizeOf<INPUT>());
        }
    }
}
