// Roda addition (13 Dec 2026, ROADMAP 1643A, 2922A). Licensed under the Apache License 2.0.
// Foreground window tracking via SetWinEventHook modeled on Jeric-X/SyncClipboard WindowsForegroundWindowWatcher
// (Copyright (c) 2022 JericX, MIT License; see THIRD-PARTY-NOTICES.md).
using ManagedShell.Common.Logging;
using System;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;

namespace Roda.MenuBarExtensions.Clipboard
{
    /// <summary>
    /// Tracks the last external foreground window using EVENT_SYSTEM_FOREGROUND (zero polling) so selecting an
    /// entry in Roda's clipboard pop-up can restore focus and send Ctrl+V directly (2922A).
    /// </summary>
    internal sealed class ForegroundWindowTracker : IDisposable
    {
        private readonly uint _ownPid = (uint)Environment.ProcessId;
        private readonly WindowsClipboardInterop.WinEventDelegate _callback;
        private IntPtr _hook;
        private IntPtr _lastExternalHwnd;

        public ForegroundWindowTracker()
        {
            _callback = OnForegroundChanged;
            CaptureCurrentIfExternal();
            _hook = WindowsClipboardInterop.SetWinEventHook(
                WindowsClipboardInterop.EVENT_SYSTEM_FOREGROUND,
                WindowsClipboardInterop.EVENT_SYSTEM_FOREGROUND,
                IntPtr.Zero,
                _callback,
                0,
                0,
                WindowsClipboardInterop.WINEVENT_OUTOFCONTEXT | WindowsClipboardInterop.WINEVENT_SKIPOWNPROCESS);
        }

        public IntPtr LastExternalWindow => _lastExternalHwnd;

        public void CaptureCurrentIfExternal()
        {
            IntPtr fg = WindowsClipboardInterop.GetForegroundWindow();
            if (IsExternalWindow(fg))
            {
                _lastExternalHwnd = fg;
            }
        }

        private void OnForegroundChanged(
            IntPtr hWinEventHook, uint eventType, IntPtr hwnd,
            int idObject, int idChild, uint dwEventThread, uint dwmsEventTime)
        {
            if (IsExternalWindow(hwnd))
            {
                _lastExternalHwnd = hwnd;
            }
        }

        private bool IsExternalWindow(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero || !WindowsClipboardInterop.IsWindow(hwnd)) return false;
            WindowsClipboardInterop.GetWindowThreadProcessId(hwnd, out uint pid);
            return pid != 0 && pid != _ownPid;
        }

        /// <summary>
        /// Activates the target window, waits for modifier keys to be released, and sends Ctrl+V via SendInput.
        /// If focus cannot be restored, the copied entry remains safely on the clipboard for manual Ctrl+V.
        /// </summary>
        public static async Task<bool> RestoreFocusAndPasteAsync(IntPtr targetHwnd)
        {
            if (!await RestoreFocusAsync(targetHwnd, "Clipboard paste").ConfigureAwait(false))
            {
                ShellLogger.Info("Clipboard paste: item stays on clipboard for manual Ctrl+V.");
                return false;
            }

            return Send("Clipboard paste", new[]
            {
                KeyInput(WindowsClipboardInterop.VK_CONTROL, keyUp: false),
                KeyInput(WindowsClipboardInterop.VK_V, keyUp: false),
                KeyInput(WindowsClipboardInterop.VK_V, keyUp: true),
                KeyInput(WindowsClipboardInterop.VK_CONTROL, keyUp: true)
            });
        }

        /// <summary>Roda addition (24 Dec 2026, 4270A): the emoji panel's pick. Activates the target window, waits for the
        /// shortcut keys to be released, and types the text into it as characters (SendInput, Unicode), so the program draws
        /// the emoji itself. Nothing touches the clipboard.</summary>
        public static async Task<bool> RestoreFocusAndTypeAsync(IntPtr targetHwnd, string text)
        {
            if (!await RestoreFocusAsync(targetHwnd, "Emoji panel").ConfigureAwait(false)) return false;
            return Send("Emoji panel", text.SelectMany(c => new[] { UnicodeInput(c, keyUp: false), UnicodeInput(c, keyUp: true) }).ToArray());
        }

        internal static async Task<bool> RestoreFocusAsync(IntPtr targetHwnd, string what)
        {
            if (targetHwnd == IntPtr.Zero || !WindowsClipboardInterop.IsWindow(targetHwnd))
            {
                ShellLogger.Info($"{what}: no target window to return focus to.");
                return false;
            }

            if (WindowsClipboardInterop.IsIconic(targetHwnd))
            {
                WindowsClipboardInterop.ShowWindow(targetHwnd, WindowsClipboardInterop.SW_RESTORE);
            }

            WindowsClipboardInterop.SetForegroundWindow(targetHwnd);

            bool focused = false;
            for (int i = 0; i < 12; i++)
            {
                if (WindowsClipboardInterop.GetForegroundWindow() == targetHwnd)
                {
                    focused = true;
                    break;
                }
                await Task.Delay(25).ConfigureAwait(false);
            }

            if (!focused)
            {
                var (proc, _) = WindowsClipboardInterop.ResolveWindowProcess(targetHwnd);
                ShellLogger.Warning($"{what}: could not focus {proc}.");
                return false;
            }

            // Wait briefly for held shortcut modifiers (e.g. Win from Win+V) to be released so the keys we send are clean
            for (int i = 0; i < 20; i++)
            {
                if (!AreModifiersDown()) break;
                await Task.Delay(20).ConfigureAwait(false);
            }

            await Task.Delay(35).ConfigureAwait(false);
            return true;
        }

        private static bool Send(string what, WindowsClipboardInterop.INPUT[] inputs)
        {
            uint sent = WindowsClipboardInterop.SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<WindowsClipboardInterop.INPUT>());
            if (sent != inputs.Length)
            {
                ShellLogger.Warning($"{what}: SendInput sent {sent}/{inputs.Length} events (err={Marshal.GetLastWin32Error()}).");
                return false;
            }
            return true;
        }

        private static bool AreModifiersDown()
        {
            return IsKeyDown(WindowsClipboardInterop.VK_LWIN)
                || IsKeyDown(WindowsClipboardInterop.VK_RWIN)
                || IsKeyDown(WindowsClipboardInterop.VK_MENU)
                || IsKeyDown(WindowsClipboardInterop.VK_SHIFT)
                || IsKeyDown(WindowsClipboardInterop.VK_CONTROL);
        }

        private static bool IsKeyDown(int vk) => (WindowsClipboardInterop.GetAsyncKeyState(vk) & 0x8000) != 0;

        private static WindowsClipboardInterop.INPUT UnicodeInput(char c, bool keyUp) => new WindowsClipboardInterop.INPUT
        {
            type = WindowsClipboardInterop.INPUT_KEYBOARD,
            U = new WindowsClipboardInterop.InputUnion
            {
                ki = new WindowsClipboardInterop.KEYBDINPUT
                {
                    wScan = c,
                    dwFlags = WindowsClipboardInterop.KEYEVENTF_UNICODE | (keyUp ? WindowsClipboardInterop.KEYEVENTF_KEYUP : 0)
                }
            }
        };

        private static WindowsClipboardInterop.INPUT KeyInput(ushort vk, bool keyUp) => new WindowsClipboardInterop.INPUT
        {
            type = WindowsClipboardInterop.INPUT_KEYBOARD,
            U = new WindowsClipboardInterop.InputUnion
            {
                ki = new WindowsClipboardInterop.KEYBDINPUT
                {
                    wVk = vk,
                    dwFlags = keyUp ? WindowsClipboardInterop.KEYEVENTF_KEYUP : 0
                }
            }
        };

        public void Dispose()
        {
            if (_hook != IntPtr.Zero)
            {
                WindowsClipboardInterop.UnhookWinEvent(_hook);
                _hook = IntPtr.Zero;
            }
        }
    }
}
