// Roda addition (new file, 3 Dec 2026). Licensed under the Apache License 2.0.
// Keep on top from the window's own title bar (Erlend, 3 Dec 2026: 854A, "the pins should live on the window title bars,
// not the taskbar", then A, "for now": only on the window in front). Roda cannot draw inside another program's title
// bar, so each pin is a small window of Roda's own, kept just left of the window's minimise button and moved with it.
// The pin shows on the window in front, and on every window kept on top (those are in front of the rest anyway).
// Hollow and grey: not kept on top. Filled in the accent colour: kept on top. One click toggles it. The pin never takes
// the focus, so the window stays the one in front.
// Where the buttons are: the title bar's own report of each button (WM_GETTITLEBARINFOEX), which needs no DWM, so it
// works in WinPE too; if a program does not answer, the title bar rectangle and the system's button width.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;
using ManagedShell.Common.Logging;

namespace Roda.Taskbar
{
    public static class TitleBarPins
    {
        private static readonly Dictionary<IntPtr, TitleBarPin> Pins = new Dictionary<IntPtr, TitleBarPin>();
        private static readonly Dictionary<uint, IntPtr> ProcessHooks = new Dictionary<uint, IntPtr>();
        private static WinEventProc _proc;   // kept, so the delegate is not collected while Windows holds it
        private static IntPtr _systemHook = IntPtr.Zero;
        private static IntPtr _ownHook = IntPtr.Zero;
        private static DispatcherTimer _timer;

        /// <summary>A window property Roda's own surfaces set (the action centre's panel and its toasts): a pin that would
        /// land under one hides instead of floating on top of it. Roda.ActionCentre\Native.cs sets it by the same name;
        /// a property, so neither project needs a reference to the other.</summary>
        private const string CoverProp = "Roda.CoversTitleBarPins";
        private static Dispatcher _dispatcher;
        private static bool _updateQueued;
        private static int _starts;

        /// <summary>Starts the pins (once, however many bars call it). On the UI thread.</summary>
        public static void Start()
        {
            if (_starts++ > 0) return;
            _dispatcher = Dispatcher.CurrentDispatcher;
            _proc = OnWinEvent;
            // foreground changes, move and size, minimise and restore: rare, so one hook for the whole system
            _systemHook = SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_MINIMIZEEND, IntPtr.Zero, _proc, 0, 0,
                                          WINEVENT_OUTOFCONTEXT | WINEVENT_SKIPOWNPROCESS);
            // Roda's own windows showing, hiding and moving: the action centre rolling in over a pin hides it at once
            _ownHook = SetWinEventHook(EVENT_OBJECT_SHOW, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, _proc,
                                       (uint)Environment.ProcessId, 0, WINEVENT_OUTOFCONTEXT);
            // a slow sweep as well, for windows that change "on top" by themselves
            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
            _timer.Tick += (s, e) => Update();
            _timer.Start();
            Update();
            ShellLogger.Info("TitleBarPins: started (keep-on-top pins on title bars).");
        }

        public static void Stop()
        {
            if (_starts == 0 || --_starts > 0) return;
            _timer?.Stop();
            if (_systemHook != IntPtr.Zero) UnhookWinEvent(_systemHook);
            _systemHook = IntPtr.Zero;
            if (_ownHook != IntPtr.Zero) UnhookWinEvent(_ownHook);
            _ownHook = IntPtr.Zero;
            foreach (var h in ProcessHooks.Values) UnhookWinEvent(h);
            ProcessHooks.Clear();
            foreach (var pin in Pins.Values) pin.Close();
            Pins.Clear();
            CoverRects.Clear();
        }

        /// <summary>For a test harness: the pin window on a given window, or null.</summary>
        public static Window PinOf(IntPtr target) => Pins.TryGetValue(target, out var p) ? p : null;

        private static void QueueUpdate()
        {
            if (_updateQueued || _starts == 0 || _dispatcher == null) return;
            _updateQueued = true;
            _dispatcher.BeginInvoke(DispatcherPriority.Normal, new Action(Update));
        }

        /// <summary>Which windows have a pin: the one in front and every one kept on top.</summary>
        public static void Update()
        {
            _updateQueued = false;
            if (_starts == 0) return;   // an update queued before Stop must not make pins again
            try
            {
                var wanted = new HashSet<IntPtr>();
                IntPtr fg = RodaBarNative.GetForegroundWindow();
                if (fg != IntPtr.Zero && RodaBarNative.IsTaskbarWindow(fg)) wanted.Add(fg);
                foreach (IntPtr h in RodaBarNative.FindTaskbarWindows())
                {
                    if (RodaBarNative.IsTopmost(h)) wanted.Add(h);
                }

                foreach (var gone in Pins.Keys.Where(h => !wanted.Contains(h)).ToList())
                {
                    Pins[gone].Close();
                    Pins.Remove(gone);
                }
                foreach (IntPtr h in wanted)
                {
                    if (!Pins.ContainsKey(h)) Pins[h] = new TitleBarPin(h);
                }
                foreach (var pin in Pins.Values) pin.Follow();
                UpdateProcessHooks();
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"TitleBarPins: update failed: {ex.Message}");
            }
        }

        /// <summary>A location hook per program that has a pinned window, so a pin moves with its window while it is
        /// dragged (not for the whole system: mouse moves alone would call it all the time).</summary>
        private static void UpdateProcessHooks()
        {
            var pids = new HashSet<uint>(Pins.Keys.Select(RodaBarNative.GetProcessId).Where(p => p != 0));
            foreach (var pid in ProcessHooks.Keys.Where(p => !pids.Contains(p)).ToList())
            {
                UnhookWinEvent(ProcessHooks[pid]);
                ProcessHooks.Remove(pid);
            }
            foreach (uint pid in pids)
            {
                if (ProcessHooks.ContainsKey(pid)) continue;
                IntPtr hook = SetWinEventHook(EVENT_OBJECT_DESTROY, EVENT_OBJECT_LOCATIONCHANGE, IntPtr.Zero, _proc, pid, 0,
                                              WINEVENT_OUTOFCONTEXT);
                if (hook != IntPtr.Zero) ProcessHooks[pid] = hook;
            }
        }

        private static void OnWinEvent(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (Roda.Common.WakeTrace.On)
                Roda.Common.WakeTrace.Count($"winevent TitleBarPins {(hook == _systemHook ? "system" : hook == _ownHook ? "own" : "process")} 0x{ev:X4} obj {idObject}");
            if (ev >= EVENT_OBJECT_DESTROY && ev <= EVENT_OBJECT_LOCATIONCHANGE)
            {
                // one of Roda's covering surfaces showed, hid or moved: every pin checks whether it is now underneath
                if (idObject == OBJID_WINDOW && idChild == 0 && GetProp(hwnd, CoverProp) != IntPtr.Zero)
                {
                    if (ev != EVENT_OBJECT_LOCATIONCHANGE) CoverRects.Remove(hwnd);   // shown or hidden: measured afresh
                    else if (!CoverMoved(hwnd)) return;
                    QueueUpdate();
                    return;
                }
                // only the window itself, never its controls or the caret
                if (idObject != OBJID_WINDOW || idChild != 0 || !Pins.TryGetValue(hwnd, out var pin)) return;
                if (ev == EVENT_OBJECT_LOCATIONCHANGE) pin.Follow(); else QueueUpdate();
                return;
            }
            QueueUpdate();
        }

        /// <summary>Where each covering surface was when it last mattered to the pins.</summary>
        private static readonly Dictionary<IntPtr, RECT> CoverRects = new Dictionary<IntPtr, RECT>();

        /// <summary>True when a covering surface really moved or changed size. A see-through WPF window (a layered
        /// window) reports a location change at every redraw, moved or not: the status panel's gliding clock made it
        /// 16 a second, each a full window scan (wake trace, 14 Dec 2026, W10).</summary>
        private static bool CoverMoved(IntPtr hwnd)
        {
            if (!GetWindowRect(hwnd, out RECT r)) return true;
            bool moved = !CoverRects.TryGetValue(hwnd, out RECT was) ||
                         was.Left != r.Left || was.Top != r.Top || was.Right != r.Right || was.Bottom != r.Bottom;
            CoverRects[hwnd] = r;
            return moved;
        }

        /// <summary>True when the square at x, y lies under one of Roda's own covering surfaces that is shown.</summary>
        internal static bool UnderOwnSurface(int x, int y, int size)
        {
            uint own = (uint)Environment.ProcessId;
            bool covered = false;
            EnumWindows((h, l) =>
            {
                if (!RodaBarNative.IsWindowVisible(h) || RodaBarNative.GetProcessId(h) != own || GetProp(h, CoverProp) == IntPtr.Zero)
                    return true;
                if (GetWindowRect(h, out RECT r) && x < r.Right && x + size > r.Left && y < r.Bottom && y + size > r.Top)
                {
                    covered = true;
                    return false;
                }
                return true;
            }, IntPtr.Zero);
            return covered;
        }

        #region Win32
        private delegate bool EnumWindowsProc(IntPtr hwnd, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumWindowsProc proc, IntPtr lParam);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern IntPtr GetProp(IntPtr hwnd, string name);
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        private delegate void WinEventProc(IntPtr hook, uint ev, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003, EVENT_SYSTEM_MINIMIZEEND = 0x0017;
        private const uint EVENT_OBJECT_DESTROY = 0x8001, EVENT_OBJECT_SHOW = 0x8002, EVENT_OBJECT_LOCATIONCHANGE = 0x800B;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0, WINEVENT_SKIPOWNPROCESS = 0x2;
        private const int OBJID_WINDOW = 0;
        #endregion
    }

    /// <summary>One pin: a small no-activate window that sits on its target's title bar.</summary>
    internal sealed class TitleBarPin : Window
    {
        private readonly IntPtr _target;
        private readonly Border _box;
        private readonly ContentControl _pin;
        private IntPtr _hwnd;
        private bool _shown;
        private bool? _lastOnTop;
        private bool _closed;

        public TitleBarPin(IntPtr target)
        {
            _target = target;
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            Focusable = false;
            Title = "Roda pin";
            Width = 20;
            Height = 20;
            Cursor = Cursors.Hand;

            _pin = new ContentControl { Width = 16, Height = 16, Focusable = false };
            _box = new Border
            {
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Child = new Viewbox { Child = _pin, Margin = new Thickness(2) }
            };
            _box.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            Content = _box;

            MouseLeftButtonUp += (s, e) => { e.Handled = true; Toggle(); };
            MouseEnter += (s, e) => _box.SetResourceReference(Border.BorderBrushProperty, "RodaBarAmber");
            MouseLeave += (s, e) => ApplyLook(true);
            SourceInitialized += OnSourceInitialized;
            ApplyLook(true);
        }

        private void OnSourceInitialized(object sender, EventArgs e)
        {
            _hwnd = new WindowInteropHelper(this).Handle;
            long ex = GetWindowLongPtr(_hwnd, GWL_EXSTYLE).ToInt64();
            SetWindowLongPtr(_hwnd, GWL_EXSTYLE, new IntPtr(ex | WS_EX_NOACTIVATE | WS_EX_TOOLWINDOW));
            HwndSource.FromHwnd(_hwnd)?.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == WM_MOUSEACTIVATE) { handled = true; return new IntPtr(MA_NOACTIVATE); }
                return IntPtr.Zero;
            });
        }

        protected override void OnClosed(EventArgs e)
        {
            _closed = true;
            base.OnClosed(e);
        }

        private void Toggle()
        {
            bool onTop = !RodaBarNative.IsTopmost(_target);
            if (!RodaBarNative.SetTopmost(_target, onTop))
            {
                ShellLogger.Warning($"TitleBarPins: Windows refused to {(onTop ? "keep" : "stop keeping")} " +
                                    $"a window of {System.IO.Path.GetFileName(RodaBarNative.GetExePath(_target))} on top (error {Marshal.GetLastWin32Error()}; " +
                                    "a program run as administrator, while Roda is not?)");
            }
            Follow();
        }

        /// <summary>The look follows the window's state: hollow and grey, or filled in the accent colour.</summary>
        private void ApplyLook(bool force)
        {
            bool onTop = RodaBarNative.IsTopmost(_target);
            if (!force && _lastOnTop == onTop) return;
            _lastOnTop = onTop;
            _pin.SetResourceReference(ContentControl.ContentTemplateProperty, Roda.Common.IconSets.Key(onTop ? Roda.Common.IconSets.PinIn : Roda.Common.IconSets.PinOut));
            _pin.SetResourceReference(Control.ForegroundProperty, "RodaBarText");
            _box.SetResourceReference(Border.BorderBrushProperty, IsMouseOver ? "RodaBarAmber" : (onTop ? "RodaBarAmber" : "RodaBarLine"));
            ToolTip = onTop
                ? "Kept on top of other windows. Click to let it go behind them again."
                : "Keep this window on top of other windows.";
        }

        /// <summary>Moves the pin to its window's title bar, or hides it while the window has none to show.</summary>
        public void Follow()
        {
            // no title bar to sit on, or the spot lies under Roda's own action centre or a toast: no pin for now
            if (!TryPlace(out int x, out int y, out int size) || TitleBarPins.UnderOwnSurface(x, y, size))
            {
                if (_shown) { Hide(); _shown = false; }
                return;
            }
            if (!_shown) { Show(); _shown = true; }
            ApplyLook(false);
            // topmost again each time: a window brought to the front, or newly kept on top, would otherwise cover it
            SetWindowPos(_hwnd, HWND_TOPMOST, x, y, size, size, SWP_NOACTIVATE | SWP_SHOWWINDOW);
        }

        /// <summary>Where the buttons are, from the window's top-right corner. Guess: the program did not answer.</summary>
        private readonly record struct Buttons(int FromRight, int FromTop, int Height, int BarLeft, bool Guess);

        // Kept for the window size they were measured at: while the window only moves (dragged), the pin follows from
        // these without asking the program again.
        private Buttons? _buttons;
        private int _measuredW = -1, _measuredH = -1;
        private long _measuredAt;
        private bool _measuring;
        private const int RetryMs = 400;

        private bool TryPlace(out int x, out int y, out int size)
        {
            x = y = size = 0;
            if (!RodaBarNative.IsWindow(_target) || !RodaBarNative.IsWindowVisible(_target) || RodaBarNative.IsIconic(_target)) return false;
            if (!GetWindowRect(_target, out RECT wr)) return false;
            // no buttons, or a guess: asked again after RetryMs, not kept for the size
            bool again = _buttons is not { Guess: false } && Environment.TickCount64 - _measuredAt >= RetryMs;
            if (!_measuring && (wr.Right - wr.Left != _measuredW || wr.Bottom - wr.Top != _measuredH || again)) StartMeasure();
            if (_buttons is not Buttons b) return false;
            size = Math.Max(14, Math.Min(b.Height - 6, 24));
            x = wr.Right - b.FromRight - size - 6;
            y = wr.Top + b.FromTop + (b.Height - size) / 2;
            return x > wr.Left + b.BarLeft + 60;   // a title bar too narrow for the pin: none
        }

        /// <summary>Asks the program on a worker thread, one question at a time. 21 Dec 2026: Roda's UI thread stopped for
        /// good three times, each time with this question the last thing it had done, from inside a window event's
        /// callback. A question that never comes back now costs one pin, not Roda.</summary>
        private void StartMeasure()
        {
            _measuring = true;
            Task.Run(() =>
            {
                GetWindowRect(_target, out RECT before);
                Buttons? found = Measure(before);
                GetWindowRect(_target, out RECT after);
                Dispatcher.BeginInvoke(() =>
                {
                    _measuring = false;
                    if (_closed) return;
                    // moved while it was asked: the places do not belong together, so Follow asks again
                    if (before.Equals(after))
                    {
                        _buttons = found;
                        _measuredW = before.Right - before.Left;
                        _measuredH = before.Bottom - before.Top;
                        _measuredAt = Environment.TickCount64;
                    }
                    Follow();
                });
            });
        }

        /// <summary>Finds the title bar's buttons. First the title bar's own report (WM_GETTITLEBARINFOEX: every button's
        /// place on the screen; it works across programs, and it is right for programs Windows scales for high DPI,
        /// where DWM's caption-button box is not). If the program does not answer, GetTitleBarInfo and the system's
        /// button width. No visible title bar (full screen, or a program that draws its own frame without one), or a
        /// title bar that reports no buttons (a program that draws its own, 1808A): no pin.</summary>
        private Buttons? Measure(RECT wr)
        {
            var tbi = new TITLEBARINFO { cbSize = Marshal.SizeOf<TITLEBARINFO>(), rgstate = new int[6] };
            if (!GetTitleBarInfo(_target, ref tbi)) return null;
            if ((tbi.rgstate[0] & (STATE_SYSTEM_INVISIBLE | STATE_SYSTEM_OFFSCREEN)) != 0) return null;
            if (tbi.rcTitleBar.Bottom - tbi.rcTitleBar.Top < 12) return null;

            var ex = new TITLEBARINFOEX { cbSize = Marshal.SizeOf<TITLEBARINFOEX>(), rgstate = new int[6], rgrect = new RECT[6] };
            int left = int.MaxValue, top = 0, bottom = 0;
            bool guess = false;
            if (SendMessageTimeout(_target, WM_GETTITLEBARINFOEX, IntPtr.Zero, ref ex, SMTO_ABORTIFHUNG, 200, out _) != IntPtr.Zero)
            {
                bool claimsButtons = false;
                for (int i = 2; i <= 5; i++)   // minimise, maximise, help, close
                {
                    RECT r = ex.rgrect[i];
                    if ((ex.rgstate[i] & STATE_SYSTEM_INVISIBLE) != 0) continue;
                    claimsButtons = true;
                    if (!IsButtonShaped(r, wr)) continue;
                    if (r.Left < left) { left = r.Left; top = r.Top; bottom = r.Bottom; }
                }
                // 1808A: a window that says it has buttons but gives no button-shaped place for any of them draws its
                // own (Chrome: zero-wide minimise and maximise, a close button as wide as the window or no height).
                // The system's button width would guess wrong there (on a 125% screen it put the pin on Chrome's
                // minimise button). No pin.
                if (claimsButtons && left == int.MaxValue) return null;
            }
            if (left == int.MaxValue)
            {
                int buttons = 0;
                for (int i = 2; i <= 5; i++) if ((tbi.rgstate[i] & STATE_SYSTEM_INVISIBLE) == 0) buttons++;
                // 1808A (6 Dec 2026): a window that reports no buttons at all draws its own (Claude, Chrome, VS Code,
                // Teams); Roda cannot know where, and the far right is its close button. No pin there.
                if (buttons == 0) return null;
                left = tbi.rcTitleBar.Right - buttons * GuessButtonWidth();
                top = tbi.rcTitleBar.Top;
                bottom = tbi.rcTitleBar.Bottom;
                // 10 Dec 2026: a guess, not a measurement: asked again soon (TryPlace), not kept for this window size.
                // A program that is still starting does not answer the title bar's report for a moment; its guess,
                // kept for the size, left the pin on Notepad4's minimise button until the window was resized.
                guess = true;
            }
            return new Buttons(wr.Right - left, top - wr.Top, Math.Max(12, bottom - top), tbi.rcTitleBar.Left - wr.Left, guess);
        }

        /// <summary>One button's width when the program gave none. The system's width (SM_CXSIZE, 36 at 100 %) is too
        /// narrow for the buttons Windows 10 and 11 draw (46 at 100 %: Notepad4 at 175 % has 82 px buttons against 64),
        /// and too narrow a guess puts the pin over the minimise button; a little too wide only leaves a gap.</summary>
        private int GuessButtonWidth()
        {
            int system = GetSystemMetrics(SM_CXSIZE);
            try
            {
                uint dpi = GetDpiForWindow(_target);
                if (dpi >= 96) return Math.Max(system, (int)Math.Round(46 * dpi / 96.0));
            }
            catch (EntryPointNotFoundException) { }   // before Windows 10 1607
            return system;
        }

        /// <summary>A rectangle that can be a title-bar button of this window: some width and height, inside the
        /// window from left to right, and no wider than a third of it.</summary>
        private static bool IsButtonShaped(RECT r, RECT window)
        {
            int w = r.Right - r.Left, h = r.Bottom - r.Top;
            return w > 0 && h > 0 && r.Left >= window.Left && r.Right <= window.Right && w <= (window.Right - window.Left) / 3;
        }

        #region Win32
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct TITLEBARINFO
        {
            public int cbSize;
            public RECT rcTitleBar;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public int[] rgstate;
        }
        [StructLayout(LayoutKind.Sequential)]
        private struct TITLEBARINFOEX
        {
            public int cbSize;
            public RECT rcTitleBar;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public int[] rgstate;
            [MarshalAs(UnmanagedType.ByValArray, SizeConst = 6)] public RECT[] rgrect;
        }
        [DllImport("user32.dll")] private static extern bool GetTitleBarInfo(IntPtr hwnd, ref TITLEBARINFO pti);
        [DllImport("user32.dll")] private static extern IntPtr SendMessageTimeout(IntPtr hWnd, uint msg, IntPtr wParam, ref TITLEBARINFOEX lParam, uint flags, uint timeout, out IntPtr result);
        private const uint WM_GETTITLEBARINFOEX = 0x033F, SMTO_ABORTIFHUNG = 0x2;
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] private static extern int GetSystemMetrics(int index);
        [DllImport("user32.dll")] private static extern uint GetDpiForWindow(IntPtr hwnd);
        // 32-bit user32.dll has no GetWindowLongPtrW/SetWindowLongPtrW (they are macros for the plain
        // functions there), so the x86 build must call GetWindowLongW/SetWindowLongW instead.
        [DllImport("user32.dll", EntryPoint = "GetWindowLongPtrW")] private static extern IntPtr GetWindowLongPtr64(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong32(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongPtrW")] private static extern IntPtr SetWindowLongPtr64(IntPtr hWnd, int nIndex, IntPtr value);
        [DllImport("user32.dll", EntryPoint = "SetWindowLongW")] private static extern int SetWindowLong32(IntPtr hWnd, int nIndex, int value);

        private static IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex) =>
            IntPtr.Size == 8 ? GetWindowLongPtr64(hWnd, nIndex) : new IntPtr(GetWindowLong32(hWnd, nIndex));

        private static IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr value) =>
            IntPtr.Size == 8 ? SetWindowLongPtr64(hWnd, nIndex, value) : new IntPtr(SetWindowLong32(hWnd, nIndex, value.ToInt32()));
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        private static readonly IntPtr HWND_TOPMOST = new IntPtr(-1);
        private const uint SWP_NOACTIVATE = 0x10, SWP_SHOWWINDOW = 0x40;
        private const int GWL_EXSTYLE = -20, WM_MOUSEACTIVATE = 0x21, MA_NOACTIVATE = 3, SM_CXSIZE = 30;
        private const long WS_EX_NOACTIVATE = 0x08000000, WS_EX_TOOLWINDOW = 0x80;
        private const int STATE_SYSTEM_INVISIBLE = 0x8000, STATE_SYSTEM_OFFSCREEN = 0x10000;
        #endregion
    }
}
