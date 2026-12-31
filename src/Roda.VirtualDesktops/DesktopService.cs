// Roda addition (new file, 7 Dec 2026, 2195A-2202A). Licensed under the Apache License 2.0, like the rest of this tree.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.VirtualDesktops.Native;

namespace Roda.VirtualDesktops
{
    /// <summary>
    /// Windows' virtual desktops for the whole of Roda: which one is current, the list and names, and the actions
    /// (2195A). One instance, on the UI thread (<see cref="Start"/>); it reads Windows' state a few times a second and
    /// raises <see cref="Changed"/> when the list, a name or the current desktop changes. If Explorer restarts, the
    /// connection is made again. As the shell the desktops come with Windows' app host (<see cref="WindowsAppsHost"/>);
    /// without it (safe mode) there are none (1862C): Reach is None.
    /// </summary>
    public sealed class DesktopService : IEveryDesktopPins
    {
        private static DesktopService _instance;

        /// <summary>The service, or null before <see cref="Start"/> (and always in RodaPE, where nothing starts it).</summary>
        public static DesktopService Instance => _instance;

        /// <summary>Starts the service on the calling (UI) thread; a second call returns the same one.</summary>
        public static DesktopService Start()
        {
            if (_instance == null) _instance = new DesktopService();
            return _instance;
        }

        private IDesktopBackend _backend;
        private IVirtualDesktopManager _public;
        private bool _noDesktops;   // Windows always has the published class registered; LiberNT has none, so nothing to retry
        // the reading thread's own connection: a COM object belongs to the thread that made it
        private IDesktopBackend _readerBackend;
        private IVirtualDesktopManager _readerPublic;
        private readonly DesktopReader _reader;
        private readonly DispatcherTimer _timer;
        private List<DesktopInfo> _desktops = new List<DesktopInfo>();
        private string _signature = "";
        private DateTime _retryAt = DateTime.MinValue;
        // Explorer's desktop service answers a while after its taskbar is there: after falling back to the
        // published part, the full interface is asked again for about a minute
        private int _fullTries;

        /// <summary>The list, the current desktop or a name changed. Raised on the UI thread.</summary>
        public event EventHandler Changed;

        public DesktopReach Reach => _backend?.Reach ?? DesktopReach.None;
        public int WindowsBuild { get; } = Environment.OSVersion.Version.Build;
        public string ReachText => DesktopLogic.ReachText(Reach, WindowsBuild);
        /// <summary>Why the full interface is not used, for the log and the control channel.</summary>
        public string LastProblem { get; private set; }

        public IReadOnlyList<DesktopInfo> Desktops => _desktops;
        public DesktopInfo Current => _desktops.FirstOrDefault(d => d.IsCurrent);
        public int CurrentIndex => _desktops.FindIndex(d => d.IsCurrent);

        /// <summary>Which desktops are a room, or a machine's own: the rooms and the machines each add their answer (2346A).</summary>
        public List<Func<Guid, bool>> Taken { get; } = new List<Func<Guid, bool>>();

        /// <summary>The ordinary desktop shown, or shown last, where other programs' new windows go (2346A, 2353A).</summary>
        public DesktopInfo Ordinary => DesktopLogic.Ordinary(_desktops, IsTaken, _lastOrdinary);

        private Guid? _lastOrdinary;

        private bool IsTaken(Guid desktop) => Taken.Any(t => t(desktop));

        private DesktopService()
        {
            _reader = new DesktopReader(Dispatcher.CurrentDispatcher, ReadOnReader, ApplyFromReader, Lost);
            Connect();
            Read(force: true);
            // 2692A (11 Dec 2026): the list is read when the window in front changes (a switch of desktop brings another
            // window to the front), when Windows writes its record of the desktops (DesktopReader) and after Roda's own
            // actions (Try reads again), with a 2 s safety timer. It was every 300 ms. The hook stays for the life of the
            // process.
            _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(2) };
            _timer.Tick += (s, e) => OnTimer();
            _timer.Start();
            _foregroundProc = OnForegroundEvent;
            if (SetWinEventHook(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, IntPtr.Zero, _foregroundProc, 0, 0, WINEVENT_OUTOFCONTEXT) == IntPtr.Zero)
                ShellLogger.Warning("Virtual desktops: no foreground event, the 2 s timer only");
        }

        private const uint EVENT_SYSTEM_FOREGROUND = 0x0003;
        private const uint WINEVENT_OUTOFCONTEXT = 0x0000;
        private delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        private WinEventProc _foregroundProc;   // kept alive: Windows calls it

        [DllImport("user32.dll")]
        private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);

        private void OnForegroundEvent(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            (AppDomain.CurrentDomain.GetData("RodaWakeCount") as Action<string>)?.Invoke("winevent DesktopService 0x" + evt.ToString("X4"));   // W10 diagnostic
            _reader.Request();
        }

        private void Connect()
        {
            _backend = null;
            _public = null;
            try { _public = NewPublished(); }
            catch (Exception ex)
            {
                LastProblem = "published interface: " + ex.Message;
                _noDesktops = ex.HResult == unchecked((int)0x80040154);   // REGDB_E_CLASSNOTREG
            }

            if (!DesktopsServed())
            {
                LastProblem = "Explorer is not running, and Windows' app host is not up";
                return;
            }
            if (TryFull()) return;
            ShellLogger.Warning("Virtual desktops: the full interface is not available, using the published part: " + LastProblem);
            _backend = _public != null ? new PublicBackend(() => CurrentFromWindows(_public)) : null;
            _fullTries = 30;
        }

        private bool TryFull()
        {
            try
            {
                _backend = new InternalBackend();
                LastProblem = null;
                return true;
            }
            catch (Exception ex)
            {
                LastProblem = $"Windows build {WindowsBuild}: " + ex.Message;
                return false;
            }
        }

        private void OnTimer()
        {
            if (_backend == null) { Read(force: false); return; }
            // the same desktops with more reach: listeners must hear it, so the next read counts as a change
            if (Reach == DesktopReach.Limited && _fullTries-- > 0 && TryFull()) _signature = "";
            _reader.Request();
        }

        private static IVirtualDesktopManager NewPublished()
        {
            Type t = Type.GetTypeFromCLSID(Clsid.VirtualDesktopManager, throwOnError: false);
            return t != null ? (IVirtualDesktopManager)Activator.CreateInstance(t) : null;
        }

        /// <summary>The current desktop through the published interface: the desktop of the first window on it.</summary>
        private static Guid? CurrentFromWindows(IVirtualDesktopManager published)
        {
            if (published == null) return null;
            Guid? found = null;
            Win32.EnumWindows((h, l) =>
            {
                try
                {
                    if (!Win32.IsWindowVisible(h) || Cloaked(h) != 0 || Win32.GetWindowTextLength(h) == 0) return true;
                    if (published.IsWindowOnCurrentVirtualDesktop(h, out int on) >= 0 && on != 0
                        && published.GetWindowDesktopId(h, out Guid id) >= 0 && id != Guid.Empty)
                    {
                        found = id;
                        return false;
                    }
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        // Windows' desktops come with Explorer's shell (its taskbar window, not just any explorer.exe) or, where Roda
        // is the shell, with the app host, which leaves no taskbar window
        private static bool DesktopsServed() => FindWindow("Shell_TrayWnd", null) != IntPtr.Zero || WindowsAppsHost.IsUp;

        [DllImport("user32.dll", CharSet = CharSet.Unicode)]
        private static extern IntPtr FindWindow(string cls, string title);

        /// <summary>Reads Windows' state again now (also after an action, so the bars follow at once).</summary>
        public void Refresh() => Read(force: true);

        /// <summary>Reads on the UI thread: at start, after Roda's own actions and to connect again. What happens by
        /// itself (the window in front, the timer) is read by <see cref="_reader"/>.</summary>
        private void Read(bool force)
        {
            _reader.Discard();
            if (_backend == null)
            {
                if (_noDesktops || DateTime.UtcNow < _retryAt) return;
                _retryAt = DateTime.UtcNow.AddSeconds(5);
                Connect();
                if (_backend == null)
                {
                    if (_desktops.Count > 0) { _desktops = new List<DesktopInfo>(); _signature = ""; Changed?.Invoke(this, EventArgs.Empty); }
                    return;
                }
            }
            try { Apply(_backend.Read(), force); }
            catch (Exception ex) { Lost(ex); }
        }

        private List<DesktopInfo> ReadOnReader()
        {
            DesktopReach reach = Reach;
            if (reach == DesktopReach.None) return null;
            try
            {
                if (_readerBackend?.Reach != reach)
                {
                    if (reach == DesktopReach.Full) _readerBackend = new InternalBackend();
                    else
                    {
                        _readerPublic = NewPublished();
                        _readerBackend = new PublicBackend(() => CurrentFromWindows(_readerPublic));
                    }
                }
                return _readerBackend.Read();
            }
            catch
            {
                _readerBackend = null;
                throw;
            }
        }

        private void ApplyFromReader(List<DesktopInfo> list)
        {
            // as in Read: a listener that fails must not end Roda
            try { Apply(list, force: false); }
            catch (Exception ex) { Lost(ex); }
        }

        /// <summary>The numbers of Windows' desktops, asked for by their ids in Windows' order, when the screens' own
        /// desktops take numbers too (2340A); none, or a null answer, leaves Windows' 1, 2, 3.</summary>
        public Func<IReadOnlyList<Guid>, IReadOnlyList<int>> Numberer { get; set; }

        private void Apply(List<DesktopInfo> list, bool force)
        {
            if (Numberer?.Invoke(list.Select(d => d.Id).ToList()) is { } numbers)
                for (int i = 0; i < list.Count; i++) list[i].Number = numbers[i];
            string sig = DesktopLogic.Signature(list);
            if (sig == _signature && !force) return;
            bool changed = sig != _signature;
            Guid? from = Current?.Id;
            _desktops = list;
            _signature = sig;
            if (Current is { } shown && !IsTaken(shown.Id)) _lastOrdinary = shown.Id;
            if (changed) Changed?.Invoke(this, EventArgs.Empty);
            if (from != null && Current?.Id != from) MenuKeyboard.HandOn();
        }

        /// <summary>Explorer restarted (the connection is gone) or Windows changed underneath: connect again soon.</summary>
        private void Lost(Exception ex)
        {
            ShellLogger.Warning("Virtual desktops: reading failed, connecting again: " + ex.Message);
            LastProblem = ex.Message;
            _backend = null;
            _retryAt = DateTime.UtcNow.AddSeconds(2);
        }

        private T Try<T>(Func<IDesktopBackend, T> action, T fallback, string what)
        {
            if (_backend == null) return fallback;
            try
            {
                T result = action(_backend);
                Read(force: true);
                return result;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Virtual desktops: " + what + ": " + ex.Message);
                LastProblem = what + ": " + ex.Message;
                return fallback;
            }
        }

        public bool CanManage => Reach == DesktopReach.Full;

        // ---- Desktops ----

        public bool Switch(DesktopInfo d) => d != null && !d.IsCurrent && Try(b => b.Switch(d.Id), false, "switch");

        public bool SwitchTo(int number) => Switch(_desktops.FirstOrDefault(d => d.Number == number));

        /// <summary>The next (+1) or previous (-1) desktop; nothing at either end (2197B's mouse wheel).</summary>
        public bool SwitchBy(int delta)
        {
            int target = DesktopLogic.Step(CurrentIndex, delta, _desktops.Count);
            return target >= 0 && Switch(_desktops[target]);
        }

        /// <summary>Makes a desktop at the end of the list; switches to it when asked.</summary>
        public DesktopInfo Create(bool switchTo)
        {
            Guid? id = Try<Guid?>(b => b.Create(), null, "new desktop");
            DesktopInfo d = id.HasValue ? _desktops.FirstOrDefault(x => x.Id == id.Value) : null;
            if (d != null && switchTo) Switch(d);
            return d;
        }

        public bool Rename(DesktopInfo d, string name) => d != null && Try(b => b.Rename(d.Id, (name ?? "").Trim()), false, "rename");

        /// <summary>Closes a desktop; its windows go to the one on its left (Windows' rule).</summary>
        public bool Close(DesktopInfo d)
        {
            if (d == null) return false;
            int index = _desktops.FindIndex(x => x.Id == d.Id);
            int fallback = DesktopLogic.FallbackFor(index, _desktops.Count);
            if (fallback < 0) return false;
            Guid to = _desktops[fallback].Id;
            return Try(b => b.Remove(d.Id, to), false, "close");
        }

        public DesktopInfo FallbackFor(DesktopInfo d)
        {
            int i = DesktopLogic.FallbackFor(_desktops.FindIndex(x => x.Id == d?.Id), _desktops.Count);
            return i >= 0 ? _desktops[i] : null;
        }

        // ---- Windows ----

        /// <summary>Hides a window or shows it again, as Windows does with another desktop's: it keeps running.</summary>
        public bool SetHidden(IntPtr hwnd, bool hidden) => _backend != null && SafeBool(() => _backend.SetCloak(hwnd, hidden)) == true;

        /// <summary>The desktop a window is on, from the published interface; null when Windows does not say (a
        /// window with no desktop, or no desktops at all).</summary>
        public Guid? DesktopOf(IntPtr hwnd)
        {
            if (_public == null || hwnd == IntPtr.Zero) return null;
            try
            {
                return _public.GetWindowDesktopId(hwnd, out Guid id) >= 0 && id != Guid.Empty ? id : (Guid?)null;
            }
            catch { return null; }
        }

        public DesktopInfo DesktopInfoOf(IntPtr hwnd)
        {
            Guid? id = DesktopOf(hwnd);
            return id.HasValue ? _desktops.FirstOrDefault(d => d.Id == id.Value) : null;
        }

        /// <summary>The window is shown on every desktop (itself, or all of its program's windows; 2200A).</summary>
        public bool IsOnEveryDesktop(IntPtr hwnd)
        {
            if (_backend == null || !CanManage) return false;
            // asked for every listed window twice a second while the app bar shows: kept a moment per window
            if (_everyCache.TryGetValue(hwnd, out var hit) && DateTime.UtcNow - hit.At < TimeSpan.FromSeconds(2)) return hit.On;
            bool on;
            try { on = _backend.IsWindowPinned(hwnd) == true || _backend.IsAppPinned(hwnd) == true; }
            catch { on = false; }
            if (_everyCache.Count > 500) _everyCache.Clear();
            _everyCache[hwnd] = (on, DateTime.UtcNow);
            return on;
        }

        private readonly Dictionary<IntPtr, (bool On, DateTime At)> _everyCache = new Dictionary<IntPtr, (bool, DateTime)>();

        /// <summary>The windows Roda itself keeps on every desktop (the other screens', 2344A). The menus do not tick
        /// them; a choice of the user's takes a window out of the list.</summary>
        public ICollection<long> RodasPins { get; set; }

        public bool? IsWindowOnEveryDesktop(IntPtr hwnd) => !CanManage ? null
            : RodasPins?.Contains(hwnd.ToInt64()) == true ? false : SafeBool(() => _backend.IsWindowPinned(hwnd));
        public bool? IsProgramOnEveryDesktop(IntPtr hwnd) => CanManage ? SafeBool(() => _backend.IsAppPinned(hwnd)) : null;

        private static bool? SafeBool(Func<bool?> f)
        {
            try { return f(); } catch { return null; }
        }

        public bool SetWindowOnEveryDesktop(IntPtr hwnd, bool on)
        {
            _everyCache.Clear();
            RodasPins?.Remove(hwnd.ToInt64());
            return Try(b => b.PinWindow(hwnd, on), false, "window on every desktop");
        }

        public bool SetProgramOnEveryDesktop(IntPtr hwnd, bool on)
        {
            _everyCache.Clear();
            return Try(b => b.PinApp(hwnd, on), false, "program on every desktop");
        }

        public bool MoveWindow(IntPtr hwnd, DesktopInfo d) => d != null && Try(b => b.MoveWindow(hwnd, d.Id), false, "move window");

        /// <summary>Moves a window to a new desktop at the end; Roda stays where you are (2201A).</summary>
        public bool MoveWindowToNewDesktop(IntPtr hwnd)
        {
            DesktopInfo d = Create(switchTo: false);
            return d != null && MoveWindow(hwnd, d);
        }

        /// <summary>Sends the window in front to the next (+1) or previous (-1) desktop and goes along (2198B).</summary>
        public bool MoveForegroundWindowBy(int delta)
        {
            IntPtr fg = Win32.GetForegroundWindow();
            if (fg == IntPtr.Zero) return false;
            IntPtr root = Win32.GetAncestor(fg, Win32.GA_ROOTOWNER);
            if (root != IntPtr.Zero) fg = root;
            if (IsOwnWindow(fg)) return false;
            int target = DesktopLogic.Step(CurrentIndex, delta, _desktops.Count);
            if (target < 0) return false;
            DesktopInfo d = _desktops[target];
            if (!MoveWindow(fg, d)) return false;
            Switch(d);
            BringForward(fg);
            return true;
        }

        /// <summary>Goes to the window's desktop first if it is on another one, then brings it forward (RodaBar and
        /// the app bar, 2199A, 1845B).</summary>
        public void GoToWindow(IntPtr hwnd, Action bringForward)
        {
            DesktopInfo d = DesktopInfoOf(hwnd);
            if (d != null && !d.IsCurrent && !IsOnEveryDesktop(hwnd))
            {
                Switch(d);
                // Windows finishes the switch animation first; bringing the window forward during it is ignored
                var t = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
                t.Tick += (s, e) => { t.Stop(); bringForward(); };
                t.Start();
                return;
            }
            bringForward();
        }

        private static void BringForward(IntPtr hwnd)
        {
            try { SetForegroundWindow(hwnd); } catch { }
        }

        [DllImport("user32.dll")]
        private static extern bool SetForegroundWindow(IntPtr hwnd);

        private static readonly uint OwnPid = (uint)Environment.ProcessId;

        private static bool IsOwnWindow(IntPtr h)
        {
            Win32.GetWindowThreadProcessId(h, out uint pid);
            return pid == OwnPid;
        }

        /// <summary>A window a taskbar would show, on any desktop: visible, titled, not a tool window or child, not
        /// owned unless it asks for a button, not Roda's own, not Explorer's desktop or taskbar; cloaked only by the
        /// shell for being on another desktop.</summary>
        public bool IsTaskbarWindowOnAnyDesktop(IntPtr h)
        {
            if (!Win32.IsWindowVisible(h) || Win32.GetWindowTextLength(h) == 0) return false;
            long style = Win32.GetWindowLongPtr(h, Win32.GWL_STYLE).ToInt64();
            long ex = Win32.GetWindowLongPtr(h, Win32.GWL_EXSTYLE).ToInt64();
            if ((style & Win32.WS_CHILD) != 0 || (ex & Win32.WS_EX_TOOLWINDOW) != 0) return false;
            bool appWindow = (ex & Win32.WS_EX_APPWINDOW) != 0;
            if (!appWindow && Win32.GetWindow(h, Win32.GW_OWNER) != IntPtr.Zero) return false;
            if (!appWindow && (ex & Win32.WS_EX_NOACTIVATE) != 0) return false;
            if (IsOwnWindow(h)) return false;
            var cls = new StringBuilder(64);
            if (Win32.GetClassName(h, cls, cls.Capacity) > 0 && ShellClasses.Contains(cls.ToString())) return false;
            int cloaked = Cloaked(h);
            if (cloaked != 0) return IsOnOtherDesktop(h, cloaked);
            return true;
        }

        private static readonly HashSet<string> ShellClasses = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            { "Progman", "WorkerW", "Shell_TrayWnd", "Shell_SecondaryTrayWnd" };

        private static int Cloaked(IntPtr h)
        {
            try { return Win32.DwmGetWindowAttribute(h, Win32.DWMWA_CLOAKED, out int c, sizeof(int)) == 0 ? c : 0; }
            catch { return 0; }
        }

        /// <summary>A cloaked window counts only when the shell cloaked it for being on another desktop (not a
        /// suspended Store app's window on this one).</summary>
        public bool IsOnOtherDesktop(IntPtr h, int cloaked)
        {
            if ((cloaked & Win32.DWM_CLOAKED_SHELL) == 0) return false;
            DesktopInfo d = DesktopInfoOf(h);
            return d != null && !d.IsCurrent;
        }

        /// <summary>Is this cloaked window one that is only hidden because it is on another desktop?</summary>
        public bool IsCloakedOnOtherDesktop(IntPtr h)
        {
            int c = Cloaked(h);
            return c != 0 && IsOnOtherDesktop(h, c);
        }

        /// <summary>Windows' own taskbar setting (Settings, System, Multitasking, Desktops: "On the taskbar, show all the
        /// open windows"): true for "On all desktops". RodaBar follows it (2199A). Read again every two seconds.</summary>
        public bool TaskbarShowsAllDesktops
        {
            get
            {
                if (DateTime.UtcNow - _filterReadAt > TimeSpan.FromSeconds(2))
                {
                    _filterReadAt = DateTime.UtcNow;
                    try
                    {
                        using var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Advanced");
                        // 1 or missing = "On the desktop I'm using only" (Windows' default), 0 = "On all desktops"
                        _showsAll = k?.GetValue("VirtualDesktopTaskbarFilter") is int v && v == 0;
                    }
                    catch { _showsAll = false; }
                }
                return _showsAll;
            }
        }

        private DateTime _filterReadAt = DateTime.MinValue;
        private bool _showsAll;

        /// <summary>The taskbar windows that are on another desktop now (hidden by Windows), for a bar that shows all
        /// desktops (2199A).</summary>
        public List<IntPtr> WindowsOnOtherDesktops()
        {
            var found = new List<IntPtr>();
            if (_desktops.Count < 2) return found;
            Win32.EnumWindows((h, l) =>
            {
                try { if (Cloaked(h) != 0 && IsTaskbarWindowOnAnyDesktop(h)) found.Add(h); }
                catch { }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>How many taskbar windows each desktop holds (2197B); windows on every desktop are not counted.</summary>
        /// <summary>How many windows each desktop has; <paramref name="counted"/> leaves some out.</summary>
        public Dictionary<Guid, int> WindowCounts(Func<IntPtr, bool> counted = null)
        {
            var counts = _desktops.ToDictionary(d => d.Id, d => 0);
            Win32.EnumWindows((h, l) =>
            {
                try
                {
                    if (!IsTaskbarWindowOnAnyDesktop(h) || counted?.Invoke(h) == false) return true;
                    Guid? id = DesktopOf(h);
                    if (id.HasValue && counts.ContainsKey(id.Value) && !IsOnEveryDesktop(h)) counts[id.Value]++;
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            return counts;
        }

        /// <summary>The windows seen on a desktop when you are on it: its own and those on every desktop, not
        /// minimised, topmost first (2871A's picture).</summary>
        public List<IntPtr> WindowsShownOn(DesktopInfo d)
        {
            var found = new List<IntPtr>();
            Win32.EnumWindows((h, l) =>
            {
                try
                {
                    if (!Win32.IsIconic(h) && IsTaskbarWindowOnAnyDesktop(h) && (DesktopOf(h) == d.Id || IsOnEveryDesktop(h))) found.Add(h);
                }
                catch { }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>The taskbar windows on every desktop, minimised ones too, topmost first.</summary>
        public List<IntPtr> WindowsOnAnyDesktop()
        {
            var found = new List<IntPtr>();
            Win32.EnumWindows((h, l) =>
            {
                try { if (IsTaskbarWindowOnAnyDesktop(h)) found.Add(h); }
                catch { }
                return true;
            }, IntPtr.Zero);
            return found;
        }

        /// <summary>Whether a window belongs to this desktop, Windows' or a screen's own. One that is on every desktop, as a room's
        /// are, belongs to none (4253A).</summary>
        public bool BelongsTo(IntPtr h, Guid desktop) =>
            // Roda itself keeps the windows of a screen with its own desktops on every one of Windows'
            ScreenDesktops.Current?.DesktopOf(h) is Guid own ? own == desktop && IsWindowOnEveryDesktop(h) != true && IsProgramOnEveryDesktop(h) != true
                : DesktopOf(h) == desktop && !IsOnEveryDesktop(h);

        /// <summary>Whether Windows does not say which desktop a window is on. Seen once, after Roda was ended by force many times
        /// (4253A).</summary>
        public bool HasNoDesktop(IntPtr h) => ScreenDesktops.Current?.DesktopOf(h) == null && DesktopOf(h) == null && !IsOnEveryDesktop(h);

        /// <summary>A short report for the control channel and the log.</summary>
        public object State() => new
        {
            reach = Reach.ToString(),
            build = WindowsBuild,
            problem = LastProblem,
            current = Current?.Number,
            desktops = _desktops.Select(d => new { number = d.Number, name = d.DisplayName, id = d.Id, current = d.IsCurrent }).ToList(),
        };
    }
}
