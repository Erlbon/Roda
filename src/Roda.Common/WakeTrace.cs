// Roda addition (11 Dec 2026, worklist W10): a diagnostic count of what wakes the UI thread, by source. Off unless the
// environment variable RODA_WAKE_TRACE is 1. Every 20 seconds it writes the top sources, as times per second, to the log.
// The owner, 11 Dec 2026: "find out what wakes the UI thread".
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using ManagedShell.Common.Logging;

namespace Roda.Common
{
    public static class WakeTrace
    {
        // On with RODA_WAKE_TRACE=1, or with a file wake-trace.on beside Roda.exe (Roda restarts itself through Explorer
        // to leave a terminal's job, and that copy has Explorer's environment). The report then also goes to
        // wake-trace.txt beside Roda.exe.
        public static bool On { get; } = Environment.GetEnvironmentVariable("RODA_WAKE_TRACE") == "1" || System.IO.File.Exists(System.IO.Path.Combine(AppContext.BaseDirectory, "wake-trace.on"));

        private const int Seconds = 20;
        private static readonly ConcurrentDictionary<string, int> Counts = new ConcurrentDictionary<string, int>();
        private static readonly Dictionary<IntPtr, string> Classes = new Dictionary<IntPtr, string>();
        private static HookProc _getMessage, _callWndProc;   // kept alive while the hooks are set
        private static IntPtr _getMessageHook, _callWndProcHook;
        private static System.Threading.Timer _report;
        private static int _uiThread;
        private static Callers _callers;   // kept alive while it is set

        /// <summary>Counts one wake-up from a source the hooks below cannot see (a WinEvent callback, for example).</summary>
        public static void Count(string what)
        {
            if (On) Counts.AddOrUpdate(what, 1, (k, v) => v + 1);
        }

        /// <summary>Starts counting on the calling (UI) thread.</summary>
        public static void Start(Dispatcher dispatcher)
        {
            if (!On || _report != null) return;
            _uiThread = (int)GetCurrentThreadId();
            AppDomain.CurrentDomain.SetData("RodaWakeCount", (Action<string>)Count);   // for parts that do not reference Roda.Common
            dispatcher.Hooks.OperationPosted += (s, e) => Count("op " + Describe(e.Operation));
            _getMessage = OnGetMessage;
            _callWndProc = OnCallWndProc;
            _getMessageHook = SetWindowsHookEx(WH_GETMESSAGE, _getMessage, IntPtr.Zero, (uint)_uiThread);
            _callWndProcHook = SetWindowsHookEx(WH_CALLWNDPROC, _callWndProc, IntPtr.Zero, (uint)_uiThread);
            CoRegisterMessageFilter(_callers = new Callers(), out _callers.Before);
            _report = new System.Threading.Timer(_ => Report(), null, Seconds * 1000, Seconds * 1000);
            ShellLogger.Info($"WakeTrace: on (UI thread {_uiThread}); a report every {Seconds} s");
        }

        private static void Report()
        {
            var now = Counts.ToArray();
            Counts.Clear();
            double posted = now.Where(k => k.Key.StartsWith("posted ")).Sum(k => k.Value) / (double)Seconds;
            double sent = now.Where(k => k.Key.StartsWith("sent ")).Sum(k => k.Value) / (double)Seconds;
            double ops = now.Where(k => k.Key.StartsWith("op ")).Sum(k => k.Value) / (double)Seconds;
            double events = now.Where(k => k.Key.StartsWith("winevent ")).Sum(k => k.Value) / (double)Seconds;
            var top = new StringBuilder();
            foreach (var k in now.OrderByDescending(k => k.Value).Take(40))
                top.Append($" | {k.Key} {k.Value / (double)Seconds:0.0}");
            string line = $"WakeTrace: per second: posted messages {posted:0.0}, sent messages {sent:0.0}, dispatcher operations {ops:0.0}, WinEvents {events:0.0}. Top:{top}";
            ShellLogger.Info(line);
            try { System.IO.File.AppendAllText(System.IO.Path.Combine(AppContext.BaseDirectory, "wake-trace.txt"), $"{DateTime.Now:T} {line}{Environment.NewLine}"); } catch { }
        }

        private static IntPtr OnGetMessage(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0 && wParam == (IntPtr)PM_REMOVE)
            {
                MSG m = Marshal.PtrToStructure<MSG>(lParam);
                string window = ClassOf(m.hwnd);
                Count($"posted {Name(m.message)} {window}");
                if (m.message == 0x0400 && window.StartsWith("OleMainThreadWndClass")) Count("com answer for " + Asker());
            }
            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        private static IntPtr OnCallWndProc(int code, IntPtr wParam, IntPtr lParam)
        {
            if (code >= 0)
            {
                // Who sent it: the UI thread itself (a Win32 call on its own window, such as GetWindowTextLength) or
                // another thread or program. wParam is non-zero for the second, whatever the documentation says: tested
                // 14 Dec 2026 with 2000 WM_GETTEXTLENGTH sent from another process.
                CWPSTRUCT m = Marshal.PtrToStructure<CWPSTRUCT>(lParam);
                Count($"sent {Name(m.message)} {ClassOf(m.hwnd)} {(wParam != IntPtr.Zero ? "from outside" : "by itself")}");
            }
            return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
        }

        /// <summary>The part of Roda that waits for a COM answer now. The hook runs inside its call.</summary>
        private static string Asker()
        {
            MethodInfo asker = new System.Diagnostics.StackTrace(false).GetFrames().Select(f => f.GetMethod() as MethodInfo)
                .FirstOrDefault(m => m?.DeclaringType is Type t && t != typeof(WakeTrace) && t.DeclaringType != typeof(WakeTrace)
                    && !t.Assembly.GetName().Name.StartsWith("System") && !new[] { "WindowsBase", "PresentationCore", "PresentationFramework" }.Contains(t.Assembly.GetName().Name));
            return asker == null ? "nobody" : Short(asker);
        }

        /// <summary>Counts the COM calls that come in on the UI thread, by interface, method and caller. What is posted to
        /// OleMainThreadWndClass and is not counted here is an answer to a call the UI thread made itself ("com answer for").</summary>
        private sealed class Callers : IMessageFilter
        {
            public IMessageFilter Before;
            private readonly Dictionary<int, string> _threads = new Dictionary<int, string>();

            public int HandleInComingCall(int kind, IntPtr caller, int ticks, ref INTERFACEINFO call)
            {
                int thread = (int)(uint)caller.ToInt64();
                if (!_threads.TryGetValue(thread, out string from))
                {
                    using (System.Diagnostics.Process me = System.Diagnostics.Process.GetCurrentProcess())
                        _threads[thread] = from = me.Threads.Cast<System.Diagnostics.ProcessThread>().Any(t => t.Id == thread) ? "Roda" : "outside";
                }
                Count($"com {call.iid} method {call.method} from {from}, thread {thread}");
                return Before?.HandleInComingCall(kind, caller, ticks, ref call) ?? 0;   // SERVERCALL_ISHANDLED
            }

            public int RetryRejectedCall(IntPtr callee, int ticks, int why) => Before?.RetryRejectedCall(callee, ticks, why) ?? -1;   // cancel, as without a filter
            public int MessagePending(IntPtr callee, int ticks, int kind) => Before?.MessagePending(callee, ticks, kind) ?? 2;   // PENDINGMSG_WAITDEFPROCESS
        }

        private static string Name(uint msg)
        {
            switch (msg)
            {
                case 0x0113: return "WM_TIMER";
                case 0x0200: return "WM_MOUSEMOVE";
                case 0x0084: return "WM_NCHITTEST";
                case 0x0020: return "WM_SETCURSOR";
                case 0x004A: return "WM_COPYDATA";
                case 0x000F: return "WM_PAINT";
                case 0x0014: return "WM_ERASEBKGND";
                case 0x0046: return "WM_WINDOWPOSCHANGING";
                case 0x0047: return "WM_WINDOWPOSCHANGED";
                case 0x001A: return "WM_SETTINGCHANGE";
                case 0x0219: return "WM_DEVICECHANGE";
                case 0x031E: return "WM_DWMCOMPOSITIONCHANGED";
                case 0x02A3: return "WM_MOUSELEAVE";
                case 0x0006: return "WM_ACTIVATE";
                case 0x001C: return "WM_ACTIVATEAPP";
                case 0x0086: return "WM_NCACTIVATE";
                case 0x0024: return "WM_GETMINMAXINFO";
                case 0x0083: return "WM_NCCALCSIZE";
                case 0x003D: return "WM_GETOBJECT";
                case 0x000D: return "WM_GETTEXT";
                case 0x000E: return "WM_GETTEXTLENGTH";
                case 0x007F: return "WM_GETICON";
            }
            if (msg >= 0xC000 && msg <= 0xFFFF)
            {
                var sb = new StringBuilder(128);
                if (GetClipboardFormatName(msg, sb, 128) > 0) return "reg:" + sb;
            }
            return "0x" + msg.ToString("X4");
        }

        private static string ClassOf(IntPtr hwnd)
        {
            if (hwnd == IntPtr.Zero) return "(thread)";
            lock (Classes)
            {
                if (Classes.TryGetValue(hwnd, out string c)) return c;
                var sb = new StringBuilder(128);
                GetClassName(hwnd, sb, 128);
                string name = sb.ToString();
                if (name.StartsWith("HwndWrapper[")) name = "HwndWrapper";   // WPF windows: the rest is a per-window GUID
                var title = new StringBuilder(40);
                GetWindowText(hwnd, title, 40);
                c = title.Length > 0 ? $"{name}({title})" : name;
                if (Classes.Count > 4000) Classes.Clear();
                Classes[hwnd] = c;
                return c;
            }
        }

        /// <summary>A dispatcher operation's method, and for a timer tick the handler behind it.</summary>
        private static string Describe(DispatcherOperation op)
        {
            try
            {
                var method = typeof(DispatcherOperation).GetField("_method", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(op) as Delegate;
                if (method == null) return op.Priority.ToString();
                // a timer's tick is posted by DispatcherTimer.Restart as a static lambda with the timer as its argument
                object args = typeof(DispatcherOperation).GetField("_args", BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(op);
                DispatcherTimer timer = method.Target as DispatcherTimer ?? args as DispatcherTimer;
                if (timer != null)
                {
                    var tick = typeof(DispatcherTimer).GetField(nameof(DispatcherTimer.Tick),BindingFlags.Instance | BindingFlags.NonPublic)?.GetValue(timer) as Delegate;
                    string handlers = tick == null ? "?" : string.Join("+", tick.GetInvocationList().Select(d => Short(d.Method)));
                    return $"timer {timer.Interval.TotalMilliseconds:0}ms {handlers}";
                }
                return Short(method.Method);
            }
            catch
            {
                return op.Priority.ToString();
            }
        }

        private static string Short(MethodInfo m) => (m.DeclaringType?.Name ?? "?") + "." + m.Name;

        private const int WH_GETMESSAGE = 3, WH_CALLWNDPROC = 4, PM_REMOVE = 1;
        private delegate IntPtr HookProc(int code, IntPtr wParam, IntPtr lParam);

        [StructLayout(LayoutKind.Sequential)]
        private struct MSG { public IntPtr hwnd; public uint message; public IntPtr wParam; public IntPtr lParam; public uint time; public int x, y; }

        [StructLayout(LayoutKind.Sequential)]
        private struct CWPSTRUCT { public IntPtr lParam; public IntPtr wParam; public uint message; public IntPtr hwnd; }

        [StructLayout(LayoutKind.Sequential)]
        private struct INTERFACEINFO { public IntPtr unknown; public Guid iid; public ushort method; }

        [ComImport, Guid("00000016-0000-0000-C000-000000000046"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
        private interface IMessageFilter
        {
            [PreserveSig] int HandleInComingCall(int kind, IntPtr caller, int ticks, ref INTERFACEINFO call);
            [PreserveSig] int RetryRejectedCall(IntPtr callee, int ticks, int why);
            [PreserveSig] int MessagePending(IntPtr callee, int ticks, int kind);
        }

        [DllImport("ole32.dll")] private static extern int CoRegisterMessageFilter(IMessageFilter filter, out IMessageFilter before);
        [DllImport("user32.dll", SetLastError = true)] private static extern IntPtr SetWindowsHookEx(int id, HookProc proc, IntPtr mod, uint thread);
        [DllImport("user32.dll")] private static extern IntPtr CallNextHookEx(IntPtr hook, int code, IntPtr wParam, IntPtr lParam);
        [DllImport("kernel32.dll")] private static extern uint GetCurrentThreadId();
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr h, StringBuilder s, int n);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClipboardFormatName(uint format, StringBuilder s, int n);
    }
}
