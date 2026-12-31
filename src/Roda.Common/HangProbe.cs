// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 22 Dec 2026, card 2827: how the watchdog asks whether Roda still answers. A sent message is not enough: a window
// thread waiting in .NET (Task.GetAwaiter().GetResult(), WaitOne, Process.WaitForExit) still handles sent messages,
// but no posted ones, so no click and no key. Roda therefore also answers a posted question, by setting an event.
using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows.Interop;

namespace Roda.Common
{
    public static class HangProbe
    {
        private static readonly uint Question = RegisterWindowMessageW("Roda.StillThere");
        private static EventWaitHandle _answer;
        private const string WindowTitle = "Roda still there";
        private static HwndSource _window;

        private static string AnswerName(int pid) => @"Local\Roda.StillThere." + pid;

        /// <summary>Called on the window thread: from now on it answers the posted question.</summary>
        public static void Listen()
        {
            _answer = NewAnswer();
            // a window of its own, so that the loops of message boxes and menus deliver the question too; top-level
            // and never shown, as the watchdog only finds top-level windows
            _window = new HwndSource(new HwndSourceParameters(WindowTitle) { WindowStyle = 0, Width = 0, Height = 0 });
            _window.AddHook((IntPtr window, int message, IntPtr wParam, IntPtr lParam, ref bool handled) =>
            {
                if ((uint)message == Question) _answer?.Set();
                return IntPtr.Zero;
            });
        }

        private static EventWaitHandle NewAnswer() => new EventWaitHandle(false, EventResetMode.AutoReset, AnswerName(Environment.ProcessId));

        /// <summary>True once the process has called <see cref="Listen"/>: from then on <see cref="Answers"/> tells whether it takes clicks.</summary>
        public static bool IsListening(int pid)
        {
            if (!EventWaitHandle.TryOpenExisting(AnswerName(pid), out EventWaitHandle answer)) return false;
            answer.Dispose();
            return true;
        }

        /// <summary>For a wait the window thread must itself sit out, longer than the watchdog's limit: meanwhile only
        /// sent messages are asked for. Everything else belongs on another thread.</summary>
        public static void WaitOnPurpose(Action wait)
        {
            bool listening = _answer != null;
            _answer?.Dispose();
            _answer = null;
            try { wait(); }
            finally { if (listening) _answer = NewAnswer(); }
        }

        /// <summary>True when every thread of the process with a top-level window handles a sent message, and, when the process
        /// listens, its window thread takes a posted one, each within the time; otherwise silent says which did not.
        /// An answer to the question before counts too, however late: that thread is slow, not stuck.
        /// A process with no windows yet answers.</summary>
        public static bool Answers(int pid, int timeoutMs, bool askPosted, out string silent)
        {
            EventWaitHandle answer = null;
            if (askPosted) EventWaitHandle.TryOpenExisting(AnswerName(pid), out answer);
            using (answer)
            {
                bool late = answer != null && answer.WaitOne(0);
                string silentWindow = null;
                var asked = new HashSet<uint>();
                EnumWindows((hWnd, _) =>
                {
                    uint thread = GetWindowThreadProcessId(hWnd, out uint owner);
                    if (owner != (uint)pid) return true;
                    if (answer != null && TitleOf(hWnd) == WindowTitle) PostMessageW(hWnd, Question, IntPtr.Zero, IntPtr.Zero);   // no other window answers it
                    if (!asked.Add(thread)) return true;   // a thread answers for all its windows; asking each woke an idle Roda some 25 times (2698A)
                    if (IsWineRenderThread(thread)) return true;
                    if (SendMessageTimeoutW(hWnd, WM_NULL, IntPtr.Zero, IntPtr.Zero, SMTO_BLOCK_ABORTIFHUNG, (uint)timeoutMs, out _) != IntPtr.Zero) return true;
                    silentWindow = "window class " + ClassOf(hWnd);
                    return false;
                }, IntPtr.Zero);

                if (silentWindow == null && answer != null && !answer.WaitOne(timeoutMs) && !late)
                    silentWindow = "its window thread takes no clicks or keys";
                silent = silentWindow;
                return silent == null;
            }
        }

        // Wine's Direct3D (LiberNT) has a thread of its own that never reads messages, with a hidden helper window of
        // this class; Windows gives the thread an input method window too, so the whole thread is left out
        private static bool IsWineRenderThread(uint thread)
        {
            bool found = false;
            EnumThreadWindows(thread, (hWnd, _) => !(found = ClassOf(hWnd) == "WineD3D_OpenGL"), IntPtr.Zero);
            return found;
        }

        private static string ClassOf(IntPtr hWnd)
        {
            var name = new StringBuilder(256);
            GetClassNameW(hWnd, name, name.Capacity);
            return name.ToString();
        }

        private static string TitleOf(IntPtr hWnd)
        {
            var title = new StringBuilder(64);
            GetWindowTextW(hWnd, title, title.Capacity);
            return title.ToString();
        }

        private const uint WM_NULL = 0;
        private const uint SMTO_BLOCK_ABORTIFHUNG = 0x0001 | 0x0002;

        private delegate bool EnumWindowsProc(IntPtr hWnd, IntPtr lParam);

        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumThreadWindows(uint threadId, EnumWindowsProc callback, IntPtr lParam);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint processId);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassNameW(IntPtr hWnd, StringBuilder name, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowTextW(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern uint RegisterWindowMessageW(string name);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern bool PostMessageW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr SendMessageTimeoutW(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam, uint flags, uint timeoutMs, out IntPtr result);
    }
}
