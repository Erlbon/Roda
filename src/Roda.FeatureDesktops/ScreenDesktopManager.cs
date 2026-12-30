// Roda addition (new file, 16 Dec 2026, 2340A-2355C). Licensed under the Apache License 2.0.
// A desktop for each screen. A window on a screen belongs to whatever desktop that screen shows, so nothing is tracked
// while it is visible: a new window joins the desktop it opens on (2346A), a dragged one the screen it lands on
// (2347A). Only at a switch are the screen's windows noted, saved, and hidden (cloaked, as Windows hides another
// desktop's). Every hidden window is in the file first, so quitting, a crash or safe mode can give it back.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.VirtualDesktops;

namespace Roda.FeatureDesktops
{
    /// <summary>A connected screen, as the desktops need it.</summary>
    public sealed class ScreenSpot
    {
        public string Device { get; set; }
        /// <summary>What it is remembered by (2341C): the monitor's own id, else the device name.</summary>
        public string Key { get; set; }
        public System.Drawing.Rectangle Bounds { get; set; }
        public System.Drawing.Rectangle WorkArea { get; set; }
        public bool Main { get; set; }
        public int Number { get; set; }
        public bool Room { get; set; }
    }

    public sealed class ScreenDesktopManager : IScreenDesktops, IDisposable
    {
        private readonly Func<IReadOnlyList<ScreenSpot>> _screens;
        private readonly Func<IntPtr, bool> _mine;
        private readonly Func<IntPtr, bool> _room;
        private readonly string _file;
        private readonly Func<bool> _ticked;
        private readonly Action<bool> _tick;
        private readonly DesktopService _desktops;
        private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
        private readonly ScreenDesktopSet _set;
        private readonly WinEventProc _onForeground;
        private readonly IntPtr _hook;
        private DateTime _switchedAt = DateTime.MinValue, _windowsSwitchedAt = DateTime.MinValue;
        private Guid? _windowsDesktop;
        private bool _synced;
        // a call to Explorer pumps messages, so a hook or a click can arrive in the middle of one (the freeze of 13 Dec
        // 2026): a second switch or pinning is dropped
        private bool _switching, _pinning;
        private bool _ended;   // what is given back at the end stays in sight

        /// <param name="mine">Which windows may be hidden: all of them in Roda; a test passes only its own.</param>
        /// <param name="room">Which windows are Roda's rooms in a window (2531A): the only ones of Roda's own that go with a desktop.</param>
        public ScreenDesktopManager(Func<IReadOnlyList<ScreenSpot>> screens, string file, Func<bool> ticked, Action<bool> tick,
            Func<IntPtr, bool> mine = null, Func<IntPtr, bool> room = null)
        {
            _screens = screens;
            _file = file;
            _ticked = ticked;
            _tick = tick;
            _mine = mine ?? (h => true);
            _room = room ?? (h => false);
            _desktops = DesktopService.Start();
            _set = ScreenDesktopSet.FromText(Read(file));
            _desktops.Numberer = ids => Numbered ? _set.WindowsNumbers(ids) : null;
            _desktops.RodasPins = _set.Pinned;
            _desktops.Changed += OnWindowsDesktop;
            _onForeground = OnForeground;
            _hook = SetWinEventHook(0x0003, 0x0003, IntPtr.Zero, _onForeground, 0, 0, 0x0002);   // foreground, out of context, not our own
        }

        // ---- state ----

        public bool Enabled
        {
            get => _ticked();
            set
            {
                if (value == _ticked()) return;
                _tick(value);
                Refresh();
            }
        }

        private static bool Remote => System.Windows.Forms.SystemInformation.TerminalServerSession;

        private bool Possible => Enabled && _desktops.CanManage && !Remote;

        /// <summary>Windows' desktops share their numbers with the screens' (2340A); in a remote session when one has got a
        /// number already, so it is the same there as at the PC.</summary>
        private bool Numbered => Enabled && _desktops.CanManage && (Remote ? _set.Windows.Count > 0 : _set.AnyScreens);

        public bool Active => Possible && _set.AnyHere;

        private ScreenSpot Spot(string device) => _screens().FirstOrDefault(s => string.Equals(s.Device, device, StringComparison.OrdinalIgnoreCase));

        /// <summary>The screen's key when it has desktops of its own, else null.</summary>
        private string Own(ScreenSpot s) => Active && s is { Main: false, Room: false } && _set.Shown.ContainsKey(s.Key) ? s.Key : null;

        private string Own(string device) => Own(Spot(device));

        private ScreenDesktop NumberedDesktop(ScreenSpot s) => Possible && s is { Main: false } ? _set.ShownOn(s.Key) : null;

        public DesktopInfo RoomDesktop(string device) =>
            Spot(device) is { Room: true } s && NumberedDesktop(s) is ScreenDesktop d ? Info(d, true) : null;

        /// <summary>The number of the desktop the screen shows, a room's too; 0 for the main screen or when off.</summary>
        public int NumberOf(string device) => NumberedDesktop(Spot(device))?.Number ?? 0;

        /// <summary>2870A: a Windows desktop that stands for a screen in a remote session gets the screen's number.</summary>
        public void StandFor(Guid windowsDesktop, int number)
        {
            _set.Windows[windowsDesktop] = number;
            Save();
        }

        /// <summary>Screens, rooms or the tick changed: give every screen a desktop, and give back what has none.</summary>
        public void Refresh()
        {
            // Windows' desktop service answers a while after start: until then nothing can be hidden or shown
            if (!_desktops.CanManage) return;
            _synced = true;
            try
            {
                // off, or in a remote session: everything shows, and is remembered for when it is on again
                if (!Possible) ReleaseAll();
                else
                {
                    // 2341C: top row first, left to right
                    List<string> screens = _screens().Where(s => !s.Main)
                        .OrderBy(s => s.Bounds.Top).ThenBy(s => s.Bounds.Left).Select(s => s.Key).ToList();
                    // a room sends its screen's windows elsewhere (1963B): they are ordinary windows from then on
                    HashSet<string> rooms = _screens().Where(s => s.Room).Select(s => s.Key).ToHashSet();
                    _set.Sync(screens, rooms, _screens().FirstOrDefault(s => s.Main)?.Key);
                    foreach (HiddenWindow w in _set.Hidden.ToList())
                    {
                        ScreenDesktop d = _set.Find(w.Desktop);
                        if (!Alive(w)) _set.Hidden.Remove(w);
                        else if (d == null || rooms.Contains(d.Home)) Unhide(w);
                        else if (!_set.Here(d)) SetHidden(w, false);   // shows until its screen is back
                        else if (_set.IsShown(d)) Unhide(w);
                        else SetHidden(w, true);
                    }
                    PinOtherScreens();
                }
                Save();
            }
            catch (Exception ex) { ShellLogger.Warning("Screen desktops: " + ex.Message); }
            _desktops.Refresh();
            Roda.VirtualDesktops.ScreenDesktops.RaiseChanged();
        }

        public IReadOnlyList<DesktopInfo> RowFor(string device)
        {
            string key = Own(device);
            return key == null ? null : _set.Row(key).Select(d => Info(d, d == _set.ShownOn(key))).ToList();
        }

        public IReadOnlyList<ScreenDesktopGroup> Groups(string buttonDevice)
        {
            if (!Active) return Array.Empty<ScreenDesktopGroup>();
            List<IntPtr> windows = Candidates().ToList();
            return _screens().Where(s => s.Main || Own(s) != null)
                .Select(s => new ScreenDesktopGroup
                {
                    Device = s.Device,
                    Key = s.Key,
                    Screen = s.Number,
                    Main = s.Main,
                    Here = string.Equals(s.Device, buttonDevice, StringComparison.OrdinalIgnoreCase),
                    Desktops = s.Main ? null : _set.Row(s.Key).Select(d =>
                    {
                        bool shown = _set.IsShown(d);
                        List<IntPtr> seen = shown ? windows.Where(h => ScreenOf(h)?.Key == s.Key).ToList()
                            : _set.Hidden.Where(w => w.Desktop == d.Id && !w.Plain).Select(w => new IntPtr(w.Window)).ToList();
                        return new ScreenDesktopLine
                        {
                            Desktop = Info(d, shown),
                            Windows = shown ? seen.Count(h => !_room(h)) : _set.Hidden.Count(w => w.Desktop == d.Id && !_room(new IntPtr(w.Window))),
                            Seen = seen,
                            Screen = new System.Windows.Rect(s.Bounds.X, s.Bounds.Y, s.Bounds.Width, s.Bounds.Height),
                        };
                    }).ToList(),
                })
                .OrderByDescending(g => g.Here).ThenBy(g => g.Screen).ToList();
        }

        public Guid? DesktopOf(IntPtr hwnd)
        {
            HiddenWindow hidden = _set.Hidden.FirstOrDefault(w => w.Window == hwnd.ToInt64());
            if (hidden != null && _set.Here(hidden.Desktop)) return hidden.Desktop;
            string key = Own(ScreenOf(hwnd));
            return key == null ? null : _set.Shown[key];
        }

        public IReadOnlyList<DesktopInfo> All => !Active ? Array.Empty<DesktopInfo>()
            : _set.Desktops.Where(_set.Here)
                  .OrderBy(d => d.Number).Select(d => Info(d, false)).ToList();

        public DesktopInfo Find(Guid id) => _set.Find(id) is ScreenDesktop d ? Info(d, Active && _set.Here(d) && _set.IsShown(d)) : null;

        private static DesktopInfo Info(ScreenDesktop d, bool current) =>
            new DesktopInfo { Id = d.Id, Number = d.Number, Name = d.Name, IsCurrent = current };

        // ---- switching ----

        public void Show(Guid id, string device = null)
        {
            ScreenDesktop to = _set.Find(id);
            if (to == null || _set.IsShown(to)) return;   // 2355C: what a screen shows stays there
            // picked on another screen it comes to that one (2343A); from the main screen or a key, it shows where it is
            ScreenSpot spot = Own(device) != null ? Spot(device) : _screens().FirstOrDefault(s => s.Key == to.Home);
            if (Own(spot) != null) Switch(spot, () => _set.Show(spot.Key, to));
        }

        /// <summary>Hides what is on the screen, changes which desktop it shows, and brings that one's windows.</summary>
        private void Switch(ScreenSpot spot, Action change, IntPtr front = default)
        {
            if (_switching) return;
            _switching = true;
            try { SwitchNow(spot, change, front); }
            finally { _switching = false; }
        }

        private void SwitchNow(ScreenSpot spot, Action change, IntPtr front)
        {
            _switchedAt = DateTime.UtcNow;
            Guid from = _set.Shown[spot.Key];
            IntPtr foreground = GetForegroundWindow();
            bool lostFront = false;
            var leaving = Candidates().Where(h => ScreenOf(h)?.Key == spot.Key && !UserPinned(h)).ToList();
            var noted = leaving.Select(h => new HiddenWindow { Window = h.ToInt64(), Process = ProcessOf(h), Desktop = from, Up = !IsIconic(h) }).ToList();
            _set.Hidden.RemoveAll(w => leaving.Contains(new IntPtr(w.Window)));
            _set.Hidden.AddRange(noted);
            Save();   // 1308: written down before anything is hidden
            foreach (HiddenWindow w in noted)
            {
                if (!SetHidden(w, true)) _set.Hidden.Remove(w);
                else lostFront |= w.Window == foreground.ToInt64();
            }

            change();
            Guid now = _set.Shown[spot.Key];
            var entering = _set.Hidden.Where(w => w.Desktop == now).ToList();
            foreach (HiddenWindow w in entering)
            {
                if (Alive(w)) BringOut(w, spot);
                else _set.Hidden.Remove(w);
            }
            Save();

            // a hidden window must not keep the keyboard
            IntPtr next = front != default ? front : entering.Select(w => new IntPtr(w.Window)).FirstOrDefault(h => !IsIconic(h));
            if (next != default) Focus(next);
            else if (lostFront) Focus(Roda.Interop.TheDesktop.Window);
            PinOtherScreens();
            _desktops.Refresh();
            Roda.VirtualDesktops.ScreenDesktops.RaiseChanged();
        }

        public void Step(string device, int delta)
        {
            string key = Own(device);
            ScreenDesktop to = key == null ? null : _set.Next(key, delta);
            if (to != null) Show(to.Id);
        }

        public Guid? New(string device, bool show = true)
        {
            string key = Own(device);
            if (key == null) return null;
            ScreenDesktop made = _set.Add(key);
            if (show) { Show(made.Id); return made.Id; }   // 2351A
            Save();
            _desktops.Refresh();
            Roda.VirtualDesktops.ScreenDesktops.RaiseChanged();
            return made.Id;
        }

        public void Rename(Guid id, string name)
        {
            ScreenDesktop d = _set.Find(id);
            if (d == null) return;
            d.Name = (name ?? "").Trim();
            Save();
            Roda.VirtualDesktops.ScreenDesktops.RaiseChanged();
        }

        public DesktopInfo CloseTarget(Guid id) => Active && _set.Find(id) is ScreenDesktop d && _set.AfterClosing(d) is ScreenDesktop to ? Info(to, false) : null;

        public void Close(Guid id)
        {
            if (_set.Find(id) is not ScreenDesktop closing || _set.AfterClosing(closing) is not ScreenDesktop target) return;
            // null while its screen is away: a machine can be turned off then (2354C), and no window is hidden
            ScreenSpot spot = Active && _set.Here(closing) ? _screens().FirstOrDefault(s => s.Key == closing.Home) : null;
            // the windows hidden on the desktop that ends up shown are on the screen: they stay, with those of the one
            // that takes over (3922D: a desktop that is not shown can be closed too, then its own windows come out)
            var entering = _set.Hidden.Where(w => spot != null && w.Desktop == (_set.IsShown(closing) ? target.Id : closing.Id)).ToList();
            _set.Close(closing);
            foreach (HiddenWindow w in entering)
            {
                if (Alive(w)) BringOut(w, spot);
                else _set.Hidden.Remove(w);
            }
            Save();
            _desktops.Refresh();
            Roda.VirtualDesktops.ScreenDesktops.RaiseChanged();
        }

        public void MoveWindow(IntPtr hwnd, Guid id)
        {
            ScreenDesktop d = _set.Find(id);
            if (!Active || d == null || !_mine(hwnd)) return;
            ScreenSpot spot = _screens().FirstOrDefault(s => s.Key == d.Home);
            if (spot == null) return;
            _set.Hidden.RemoveAll(w => w.Window == hwnd.ToInt64());
            _desktops.SetHidden(hwnd, false);
            MoveTo(hwnd, spot);
            if (!_set.IsShown(d))
            {
                var w = new HiddenWindow { Window = hwnd.ToInt64(), Process = ProcessOf(hwnd), Desktop = id, Up = !IsIconic(hwnd) };
                _set.Hidden.Add(w);
                Save();
                if (!SetHidden(w, true)) _set.Hidden.Remove(w);
                else if (GetForegroundWindow() == hwnd) Focus(Roda.Interop.TheDesktop.Window);
            }
            PinOtherScreens();
            Save();
            _desktops.Refresh();
            Roda.VirtualDesktops.ScreenDesktops.RaiseChanged();
        }

        public void MoveToMain(IntPtr hwnd)
        {
            ScreenSpot main = _screens().FirstOrDefault(s => s.Main);
            if (main == null) return;
            if (_set.Hidden.RemoveAll(w => w.Window == hwnd.ToInt64()) > 0) _desktops.SetHidden(hwnd, false);
            MoveTo(hwnd, main);
            PinOtherScreens();
            Save();
        }

        public bool GoTo(int number)
        {
            ScreenDesktop d = Active ? _set.Desktops.FirstOrDefault(x => x.Number == number) : null;
            if (d == null) return false;
            if (!_set.Here(d)) return false;
            Show(d.Id);
            return true;
        }

        public bool MoveFrontBy(int delta)
        {
            IntPtr front = GetForegroundWindow();
            ScreenSpot spot = front == IntPtr.Zero ? null : ScreenOf(front);
            string key = Own(spot);
            if (key == null || !Candidates().Contains(front)) return false;
            ScreenDesktop to = _set.Next(key, delta);
            if (to == null) return true;
            // shown first, so the window is left visible and belongs to the desktop the screen goes to
            _set.Hidden.Add(new HiddenWindow { Window = front.ToInt64(), Process = ProcessOf(front), Desktop = to.Id });
            Switch(spot, () => _set.Shown[key] = to.Id, front);
            return true;
        }

        /// <summary>A hidden window came to the front (its program was started again, a notification was clicked): its
        /// screen goes to its desktop.</summary>
        private void OnForeground(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time)
        {
            if (!Active) return;
            HiddenWindow w = _set.Hidden.FirstOrDefault(x => x.Window == hwnd.ToInt64());
            if (w == null) { if (_desktops.Desktops.Count > 1) PinOtherScreens(); return; }
            // hiding the window in front can report it once more
            if (DateTime.UtcNow - _switchedAt < TimeSpan.FromMilliseconds(500)) return;
            Later(() =>
            {
                _desktops.Refresh();   // a switch of Windows' desktops that is not known yet
                if (DateTime.UtcNow - _windowsSwitchedAt > TimeSpan.FromSeconds(1)) Show(w.Desktop);
            });
        }

        /// <summary>When Windows changes desktop it shows the topmost window that is on the new one and gives it the keyboard,
        /// and those Roda hid are on all of them: the topmost one in sight on the main screen gets it instead.</summary>
        private void AfterWindowsSwitch()
        {
            IntPtr front = GetForegroundWindow();
            if (_set.Hidden.Any(w => w.Window == front.ToInt64() && _set.Here(w.Desktop)))
            {
                IntPtr next = Candidates().FirstOrDefault(h => !IsIconic(h) && ScreenOf(h)?.Main == true);
                Focus(next != default ? next : Roda.Interop.TheDesktop.Window);
            }
            KeepHidden();
        }

        private void KeepHidden()
        {
            foreach (HiddenWindow w in _set.Hidden.Where(w => Alive(w) && _set.Here(w.Desktop))) SetHidden(w, true);
        }

        /// <summary>After Windows' own change of desktop, which takes a moment and ignores a window brought forward in it.</summary>
        private void Later(Action action)
        {
            var timer = new DispatcherTimer(DispatcherPriority.Normal, _dispatcher) { Interval = TimeSpan.FromMilliseconds(250) };
            timer.Tick += (s, e) => { timer.Stop(); if (Active && !_ended) action(); };
            timer.Start();
        }

        // Windows refuses to move the focus for a wheel turn (seen in the test VM), which would leave the hidden window
        // with the keyboard. A mouse movement of nothing makes this process the one with the last input, which may.
        private static void Focus(IntPtr hwnd)
        {
            mouse_event(0x0001, 0, 0, 0, IntPtr.Zero);
            SetForegroundWindow(hwnd);
        }

        // ---- the main screen's Windows desktops (2344A) ----

        private void OnWindowsDesktop(object sender, EventArgs e)
        {
            if (!_synced && _desktops.CanManage) { Refresh(); return; }
            if (!Active) return;
            if (_desktops.Current?.Id != _windowsDesktop)
            {
                _windowsDesktop = _desktops.Current?.Id;
                _windowsSwitchedAt = DateTime.UtcNow;
                Later(AfterWindowsSwitch);
            }
            // Windows' switch shows and hides on its own: what Roda hid stays hidden
            KeepHidden();
            PinOtherScreens();
            Save();   // a new Windows desktop has got its number
        }

        /// <summary>With more than one Windows desktop, what is on the other screens must be on all of them, or Windows'
        /// switch would take it away too.</summary>
        private void PinOtherScreens()
        {
            if (_pinning || (_desktops.Desktops.Count < 2 && _set.Pinned.Count == 0)) return;
            _pinning = true;
            try { Pin(); }
            finally { _pinning = false; }
        }

        private void Pin()
        {
            bool changed = false;
            var wanted = new HashSet<long>(_desktops.Desktops.Count < 2 || !Active ? Enumerable.Empty<long>()
                : TopWindows().Where(h => _mine(h) && Listed(h) && Own(ScreenOf(h)) != null).Select(h => h.ToInt64())
                    .Concat(_set.Hidden.Where(w => _set.Here(w.Desktop)).Select(w => w.Window)));
            foreach (long h in _set.Pinned.ToList())
            {
                if (wanted.Contains(h)) continue;
                if (IsWindow(new IntPtr(h))) _desktops.SetWindowOnEveryDesktop(new IntPtr(h), false);
                _set.Pinned.Remove(h);
                changed = true;
            }
            foreach (long h in wanted)
            {
                if (_set.Pinned.Contains(h) || _desktops.IsWindowOnEveryDesktop(new IntPtr(h)) != false) continue;
                if (!_desktops.SetWindowOnEveryDesktop(new IntPtr(h), true)) continue;
                _set.Pinned.Add(h);
                changed = true;
            }
            if (changed) Save();
        }

        /// <summary>The user's own "show on every desktop" (2200A) keeps a window where it is.</summary>
        private bool UserPinned(IntPtr h) => !_set.Pinned.Contains(h.ToInt64()) && _desktops.IsOnEveryDesktop(h);

        // ---- giving back ----

        /// <summary>Shows everything Roda hid, keeping the note of which desktop each was on for the next start.</summary>
        public void ReleaseAll()
        {
            foreach (HiddenWindow w in _set.Hidden.Where(Alive)) SetHidden(w, false);
            foreach (long h in _set.Pinned.ToList())
                if (IsWindow(new IntPtr(h))) _desktops.SetWindowOnEveryDesktop(new IntPtr(h), false);
            _set.Pinned.Clear();
            Save();
        }

        /// <summary>For safe mode, which starts no rooms: every window a crashed Roda left hidden comes back.</summary>
        public static void GiveBack(string file)
        {
            var set = ScreenDesktopSet.FromText(Read(file));
            if (set.Hidden.Count == 0) return;
            DesktopService desktops = DesktopService.Start();
            foreach (HiddenWindow w in set.Hidden.Where(Alive))
            {
                if (w.Plain) ShowWindow(new IntPtr(w.Window), 8);
                else desktops.SetHidden(new IntPtr(w.Window), false);
            }
        }

        public void Dispose()
        {
            _ended = true;
            if (_hook != IntPtr.Zero) UnhookWinEvent(_hook);
            _desktops.Changed -= OnWindowsDesktop;
            ReleaseAll();
            _desktops.Numberer = null;
            _desktops.RodasPins = null;
        }

        private bool SetHidden(HiddenWindow w, bool hide)
        {
            var h = new IntPtr(w.Window);
            if (!w.Plain && _desktops.SetHidden(h, hide)) return true;
            if (!hide && !w.Plain) return false;
            // a dialog Windows will not cloak goes with its owner all the same
            if (GetWindow(h, 4 /* owner */) == IntPtr.Zero) return false;
            w.Plain = true;
            ShowWindow(h, hide ? 0 : 8);   // SW_HIDE, SW_SHOWNA
            return true;
        }

        private void BringOut(HiddenWindow w, ScreenSpot to)
        {
            var h = new IntPtr(w.Window);
            MoveTo(h, to);
            Unhide(w);
            if (w.Up && IsIconic(h)) ShowWindow(h, 9);   // SW_RESTORE: Windows minimised it when its screen went away
        }

        private void Unhide(HiddenWindow w)
        {
            if (!SetHidden(w, false)) ShellLogger.Warning($"Screen desktops: window {w.Window:X} could not be shown again");
            else _set.Hidden.Remove(w);
        }

        // ---- windows ----

        /// <summary>The visible windows a switch may hide: what a taskbar would list, and the dialogs they own.</summary>
        private IEnumerable<IntPtr> Candidates()
        {
            var hidden = new HashSet<long>(_set.Hidden.Where(w => _set.Here(w.Desktop)).Select(w => w.Window));
            var top = TopWindows().Where(h => _mine(h) && !hidden.Contains(h.ToInt64()) && IsWindowVisible(h) && !Cloaked(h)).ToList();
            var listed = new HashSet<IntPtr>(top.Where(Listed));
            return top.Where(h => listed.Contains(h) || listed.Contains(GetAncestor(h, 3 /* root owner */))).ToList();
        }

        private bool Listed(IntPtr h) => _room(h) || _desktops.IsTaskbarWindowOnAnyDesktop(h);

        private static List<IntPtr> TopWindows()
        {
            var list = new List<IntPtr>();
            EnumWindows((h, l) => { list.Add(h); return true; }, IntPtr.Zero);
            return list;
        }

        private ScreenSpot ScreenOf(IntPtr h)
        {
            string device = System.Windows.Forms.Screen.FromHandle(h).DeviceName;
            return Spot(device);
        }

        /// <summary>Puts the window on the screen, as far from its corner as it was on the old one.</summary>
        private void MoveTo(IntPtr h, ScreenSpot to)
        {
            System.Windows.Forms.Screen from = System.Windows.Forms.Screen.FromHandle(h);
            if (string.Equals(from.DeviceName, to.Device, StringComparison.OrdinalIgnoreCase)) return;
            bool iconic = IsIconic(h), zoomed = IsZoomed(h);
            if (zoomed && !iconic) ShowWindow(h, 9);   // SW_RESTORE
            var place = new WINDOWPLACEMENT { length = Marshal.SizeOf<WINDOWPLACEMENT>() };
            if (!GetWindowPlacement(h, ref place)) return;
            int dx = to.WorkArea.Left - from.WorkingArea.Left, dy = to.WorkArea.Top - from.WorkingArea.Top;
            place.normal.Left += dx; place.normal.Right += dx;
            place.normal.Top += dy; place.normal.Bottom += dy;
            if (iconic) SetWindowPlacement(h, ref place);
            else
            {
                GetWindowRect(h, out RECT r);   // where it is now: a snapped window's normal place is elsewhere
                SetWindowPos(h, IntPtr.Zero, r.Left + dx, r.Top + dy, 0, 0, 0x0001 | 0x0004 | 0x0010);   // no size, z-order or focus
                if (zoomed) ShowWindow(h, 3);
            }
        }

        private static bool Alive(HiddenWindow w) => IsWindow(new IntPtr(w.Window)) && ProcessOf(new IntPtr(w.Window)) == w.Process;

        private static uint ProcessOf(IntPtr h)
        {
            GetWindowThreadProcessId(h, out uint pid);
            return pid;
        }

        private static bool Cloaked(IntPtr h) => DwmGetWindowAttribute(h, 14, out int c, sizeof(int)) == 0 && c != 0;

        private static string Read(string file)
        {
            try { return File.Exists(file) ? File.ReadAllText(file) : null; }
            catch (IOException ex) { ShellLogger.Warning("Screen desktops: " + ex.Message); return null; }
        }

        private void Save()
        {
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(_file));
                File.WriteAllText(_file + ".new", _set.ToText());
                File.Move(_file + ".new", _file, overwrite: true);
            }
            catch (Exception ex) { ShellLogger.Warning("Screen desktops: could not save: " + ex.Message); }
        }

        private delegate void WinEventProc(IntPtr hook, uint evt, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);
        private delegate bool EnumProc(IntPtr hwnd, IntPtr lParam);
        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPLACEMENT { public int length, flags, showCmd, minX, minY, maxX, maxY; public RECT normal; }

        [DllImport("user32.dll")] private static extern IntPtr SetWinEventHook(uint min, uint max, IntPtr module, WinEventProc proc, uint pid, uint thread, uint flags);
        [DllImport("user32.dll")] private static extern bool UnhookWinEvent(IntPtr hook);
        [DllImport("user32.dll")] private static extern bool EnumWindows(EnumProc proc, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hwnd, uint flags);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, int data, IntPtr extra);
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hwnd, out uint pid);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hwnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool GetWindowPlacement(IntPtr hwnd, ref WINDOWPLACEMENT place);
        [DllImport("user32.dll")] private static extern bool SetWindowPlacement(IntPtr hwnd, ref WINDOWPLACEMENT place);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hwnd, int attribute, out int value, int size);
    }
}
