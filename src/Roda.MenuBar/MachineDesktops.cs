// Roda addition (new file, 27 Dec 2026, 1782B, 1849A, 4392A). Licensed under the Apache License 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Machines;
using Roda.VirtualDesktops;

namespace Roda.MenuBar
{
    /// <summary>A Hyper-V or WSL machine on a virtual desktop of its own: Connect makes it, named after the machine, and goes
    /// there; it closes with the machine. With a desktop for each screen it is on the screen the machine was opened from, or on the
    /// one the machine has been given in Settings (2354C); the main screen's desktops are Windows' own.</summary>
    internal static class MachineDesktops
    {
        private static MachinesService _service;
        private static Dispatcher _ui;

        // when Connect opened a machine, and the reading of it then: until a newer one says it runs, it may still read as off
        private static readonly Dictionary<string, (DateTime at, Machine then)> _opened = new Dictionary<string, (DateTime, Machine)>();

        // WSL is only read when the menu opens; while a distribution has a desktop and no terminal on it, it is read once a minute
        private static DispatcherTimer _wsl;

        // 2346A: other programs' new windows, followed while a machine has a desktop
        private static ObjectEvents _shown, _front;
        private static bool _rodaFront;
        private static DateTime _leftRoda;   // when the keyboard last went from Roda (a menu, the search) to another program
        private static readonly HashSet<IntPtr> _new = new HashSet<IntPtr>();
        private static DateTime _terminalUntil;   // "Open in a window here" may put a distribution's terminal on another machine's desktop

        private static DesktopService Windows => DesktopService.Instance;

        /// <summary>The other screens' own desktops, null while they have none.</summary>
        private static IScreenDesktops Screens => ScreenDesktops.Current is { Active: true } screens ? screens : null;

        /// <summary>False without Windows' desktops (RodaPE, safe mode) or where Roda cannot make them on this Windows.</summary>
        public static bool CanOpen(Machine m) => m.Kind is (MachineKind.HyperV or MachineKind.Wsl) && Windows?.CanManage == true;

        public static void Start(MachinesService service)
        {
            _service = service;
            _ui = Dispatcher.CurrentDispatcher;
            _wsl = new DispatcherTimer(DispatcherPriority.Background, _ui) { Interval = TimeSpan.FromMinutes(1) };
            _wsl.Tick += (s, e) => { if (WslKept().Any(x => WindowOf(x.Key, x.Value.Desktop) == IntPtr.Zero)) _service.Refresh(); };
            service.OnOwnDesktop = (m, screen) => _ui.BeginInvoke(new Action(() => Open(m, screen)));
            service.Updated += (s, e) => _ui.BeginInvoke(new Action(Follow));
        }

        private static Dictionary<string, MachineDesktop> Kept => _service.Store.Data.Desktops;

        private static IEnumerable<KeyValuePair<string, MachineDesktop>> WslKept() => Kept.Where(x => x.Key.StartsWith("wsl:"));

        private static void Open(Machine m, string device)
        {
            if (!CanOpen(m)) { _service.ConnectHere(m); return; }
            string given = Screens == null || !_service.Store.Data.Screens.TryGetValue(m.Id, out string key) ? null
                : Screens.Groups(null).FirstOrDefault(g => g.Key == key)?.Device;   // null while that screen is away
            string screen = OwnRow(given ?? device);
            DesktopInfo d = Kept.TryGetValue(m.Id, out MachineDesktop kept) ? Find(kept.Desktop) : null;
            if (d == null)
            {
                d = Make(m.DisplayName, screen);
                if (d == null) { _service.ConnectHere(m); return; }
                _service.Store.Update(x => x.Desktops[m.Id] = new MachineDesktop { Desktop = d.Id, Name = m.DisplayName }, notify: false);
            }
            else if (!d.IsCurrent) d = Bring(m, d, screen);   // 2355C: what a screen shows stays there
            _opened[m.Id] = (DateTime.UtcNow, Read().FirstOrDefault(x => x.Id == m.Id));
            Watch();

            IntPtr window = WindowOf(m.Id, d.Id);
            if (window != IntPtr.Zero && IsUp(m))
            {
                Put(window, d);
                if (IsScreens(d))
                {
                    Screens.Show(d.Id, screen);
                    Show(window);
                }
                else Windows.GoToWindow(window, () => Show(window));
            }
            else
            {
                CloseWindows(m, h => true);
                if (IsScreens(d)) Screens.Show(d.Id, screen);
                else Windows.Switch(d);
                ConnectOn(m, d);
            }
        }

        /// <summary>The screen, when it has desktops of its own; null for the main screen, a room, or with one row for all screens.</summary>
        private static string OwnRow(string device) => device != null && Screens?.RowFor(device) != null ? device : null;

        private static bool IsScreens(DesktopInfo d) => ScreenDesktops.Current?.Find(d.Id) != null;

        private static DesktopInfo Find(Guid id) => Windows.Desktops.FirstOrDefault(x => x.Id == id) ?? ScreenDesktops.Current?.Find(id);

        // Windows' list leaves out a window a screen has hidden while Windows has one desktop: it is cloaked, and on the current one
        private static IEnumerable<IntPtr> AllWindows() => Windows.WindowsOnAnyDesktop().Union(
            Screens?.Groups(null).Where(g => !g.Main).SelectMany(g => g.Desktops).Where(l => !l.Desktop.IsCurrent).SelectMany(l => l.Seen) ?? Enumerable.Empty<IntPtr>());

        private static Guid? DesktopOf(IntPtr window) => Screens?.DesktopOf(window) ?? Windows.DesktopOf(window);

        private static DesktopInfo Make(string name, string screen)
        {
            DesktopInfo d = screen == null ? Windows.Create(switchTo: false) : Screens.Find(Screens.New(screen, show: false).Value);
            if (d != null) Rename(d, name);
            return d;
        }

        private static bool Rename(DesktopInfo d, string name)
        {
            if (!IsScreens(d)) return Windows.Rename(d, name);
            ScreenDesktops.Current.Rename(d.Id, name);
            return true;
        }

        private static void Close(DesktopInfo d)
        {
            if (IsScreens(d)) ScreenDesktops.Current.Close(d.Id);
            else Windows.Close(d);
        }

        /// <summary>The machine's desktop for the screen it is opened from now. Between two screens with desktops of their own it moves
        /// when it is shown (2343A); between one of those and the main screen, or from one that is away, a new one takes over.</summary>
        private static DesktopInfo Bring(Machine m, DesktopInfo d, string screen)
        {
            if (IsScreens(d) ? screen != null && Screens.All.Any(x => x.Id == d.Id) : screen == null) return d;
            DesktopInfo to = Make(d.Name, screen);
            if (to == null) return d;
            _service.Store.Update(x => x.Desktops[m.Id].Desktop = to.Id, notify: false);
            foreach (IntPtr window in AllWindows().Where(h => DesktopOf(h) == d.Id).ToList()) Put(window, to);
            Close(d);
            return to;
        }

        private static void Put(IntPtr window, DesktopInfo d)
        {
            if (DesktopOf(window) == d.Id) return;
            if (IsScreens(d)) { Screens?.MoveWindow(window, d.Id); return; }
            Screens?.MoveToMain(window);
            Windows.MoveWindow(window, d);
        }

        /// <summary>Connects, and takes the new window to the desktop: a program opens it on the screen it likes.</summary>
        private static async void ConnectOn(Machine m, DesktopInfo d)
        {
            HashSet<IntPtr> before = AllWindows().ToHashSet();
            if (m.Kind == MachineKind.Wsl) _terminalUntil = DateTime.MaxValue;
            await _service.ConnectHere(m);
            if (m.Kind == MachineKind.Wsl) _terminalUntil = DateTime.UtcNow.AddSeconds(20);
            if (Screens == null) return;   // with one row for all screens it opens on the desktop one is on
            for (DateTime end = DateTime.UtcNow.AddSeconds(20); DateTime.UtcNow < end; await Task.Delay(250))
            {
                IntPtr window = AllWindows().FirstOrDefault(h => !before.Contains(h) && ShowsMachine(m.Id, h));
                if (window == IntPtr.Zero) continue;
                if (Find(d.Id) != null) Put(window, d);
                return;
            }
        }

        /// <summary>"Open in a window here": VMConnect takes one connection to a machine, so a Hyper-V machine's open window comes to
        /// this desktop: the one the screen shows whose bar it was opened from.</summary>
        public static void OpenHere(Machine m, string device)
        {
            string screen = OwnRow(device);
            DesktopInfo here = screen == null ? Windows.Current : Screens.RowFor(screen).First(x => x.IsCurrent);
            IntPtr window = m.Kind == MachineKind.HyperV ? WindowOf(m.Id, Guid.Empty) : IntPtr.Zero;
            if (window == IntPtr.Zero || !IsUp(m))
            {
                CloseWindows(m, h => true);
                ConnectOn(m, here);
                return;
            }
            Put(window, here);
            Show(window);
        }

        // the Hyper-V window of a machine that is off has nothing to show, and takes the connection from a new one when it starts
        private static void CloseWindows(Machine m, Func<IntPtr, bool> which)
        {
            if (m.Kind != MachineKind.HyperV) return;
            foreach (IntPtr window in WindowsOf(m.Id, Guid.Empty).Where(which)) PostMessage(window, WM_CLOSE, IntPtr.Zero, IntPtr.Zero);
        }

        private static IEnumerable<Machine> Read() => _service.Current.VirtualMachines.Concat(_service.Current.Wsl);

        // by the newest reading: the menu's may be from before a first Connect, whose window must not be closed by a second
        private static bool IsUp(Machine m) => (Read().FirstOrDefault(x => x.Id == m.Id) ?? m).State is not (MachineState.Off or MachineState.Saved);

        private static void Show(IntPtr window)
        {
            if (IsIconic(window)) ShowWindow(window, SW_RESTORE);
            // while VMConnect has the keyboard Windows refuses to move it; a mouse movement of nothing gives Roda the last input
            mouse_event(MOUSEEVENTF_MOVE, 0, 0, 0, IntPtr.Zero);
            SetForegroundWindow(window);
        }

        private static void Follow()
        {
            if (Windows == null) return;
            Watch();
            if (Windows.Desktops.Count == 0) return;
            List<Machine> machines = Read().ToList();
            foreach (var (id, kept) in Kept.ToList())
            {
                DesktopInfo d = Find(kept.Desktop);
                Machine m = machines.FirstOrDefault(x => x.Id == id);
                bool justOpened = _opened.TryGetValue(id, out var o) && DateTime.UtcNow - o.at < TimeSpan.FromMinutes(1);
                if (justOpened && m?.State == MachineState.Running && m != o.then) _opened.Remove(id);
                if (d == null && ScreenDesktops.Current == null) continue;   // it may be a screen's: those are read later in the start
                string next = d == null ? "forget" : m == null ? null : kept.Next(d.Name, m, justOpened);
                if (next == "rename" && Rename(d, m.DisplayName))
                    _service.Store.Update(x => x.Desktops[id].Name = m.DisplayName, notify: false);
                if (next == "close")
                {
                    bool away = IsScreens(d) && Screens?.All.Any(x => x.Id == d.Id) != true;   // its windows are on the main screen then
                    CloseWindows(m, h => away || DesktopOf(h) == d.Id);
                    Close(d);
                }
                if (next is "close" or "forget") _service.Store.Update(x => x.Desktops.Remove(id), notify: false);
            }
            Watch();
        }

        private static void Watch()
        {
            _wsl.IsEnabled = WslKept().Any();
            if (Kept.Count > 0 == (_shown != null)) return;
            if (_shown == null)
            {
                Windows.Taken.Add(IsMachines);
                _shown = new ObjectEvents(EVENT_OBJECT_SHOW, EVENT_OBJECT_SHOW, 0, skipOwnProcess: true, (e, window) => OnShown(window));
                _front = new ObjectEvents(EVENT_SYSTEM_FOREGROUND, EVENT_SYSTEM_FOREGROUND, 0, skipOwnProcess: false, (e, window) => OnFront(window));
                return;
            }
            Windows.Taken.Remove(IsMachines);
            _shown.Dispose();
            _front.Dispose();
            _shown = _front = null;
        }

        private static void OnFront(IntPtr window)
        {
            GetWindowThreadProcessId(window, out uint pid);
            bool roda = pid == Environment.ProcessId;
            if (_rodaFront && !roda) _leftRoda = DateTime.UtcNow;
            _rodaFront = roda;
        }

        private static bool IsMachines(Guid desktop) => Kept.Values.Any(x => x.Desktop == desktop);

        /// <summary>2346A: another program's new window on a machine's desktop goes to the main screen's ordinary desktop.</summary>
        private static void OnShown(IntPtr window)
        {
            if (GetAncestor(window, GA_ROOT) != window || !Kept.Values.Any(x => Find(x.Desktop)?.IsCurrent == true) || !_new.Add(window)) return;
            var soon = new DispatcherTimer(DispatcherPriority.Background, _ui) { Interval = TimeSpan.FromMilliseconds(250) };
            int waits = 0;
            soon.Tick += (s, e) =>
            {
                // a window has its title, and Windows says which desktop it is on, only some time after it shows
                if (IsWindow(window) && (!Windows.IsTaskbarWindowOnAnyDesktop(window) || DesktopOf(window) == null) && ++waits < 20) return;
                soon.Stop();
                _new.Remove(window);
                if (Windows.IsTaskbarWindowOnAnyDesktop(window)) SendAway(window);
            };
            soon.Start();
        }

        private static void SendAway(IntPtr window)
        {
            string id = Kept.FirstOrDefault(x => Windows.BelongsTo(window, x.Value.Desktop)).Key;
            if (id == null || Windows.Ordinary is not { } to) return;
            GetWindowThreadProcessId(window, out uint pid);
            string program = ProgramOf(pid);
            if (MachineDesktop.Keeps(id, program) || DateTime.UtcNow < _terminalUntil && MachineDesktop.Keeps("wsl:", program)) return;
            // the program was just started: Roda goes along, as from a room. VMConnect takes the keyboard back as Roda's menu closes,
            // before the program has its window
            IntPtr front = GetForegroundWindow();
            bool follow = front == window || DateTime.UtcNow - _leftRoda < TimeSpan.FromSeconds(10) && ShowsMachine(id, front);
            Put(window, to);
            ShellLogger.Info($"Machines: a new window of {program} went from {id}'s desktop to {to}{(follow ? ", and Roda with it" : "")}");
            if (follow) Windows.GoToWindow(window, () => Show(window));
        }

        private static IntPtr WindowOf(string id, Guid desktop) => WindowsOf(id, desktop).FirstOrDefault();

        /// <summary>The machine's open windows: VMConnect with its id, wherever it is; for WSL a terminal on its desktop, since Windows
        /// does not say which distribution one shows.</summary>
        private static IEnumerable<IntPtr> WindowsOf(string id, Guid desktop) => AllWindows().Where(h =>
            (id.StartsWith("hyperv:") || DesktopOf(h) == desktop) && ShowsMachine(id, h));

        /// <summary>For WSL any terminal.</summary>
        private static bool ShowsMachine(string id, IntPtr window)
        {
            GetWindowThreadProcessId(window, out uint pid);
            if (id.StartsWith("hyperv:")) return ProgramOf(pid) == "vmconnect" && Remote.CommandLineOf((int)pid)?.Contains(id.Substring(7), StringComparison.OrdinalIgnoreCase) == true;
            return ProgramOf(pid) is ("WindowsTerminal" or "wsl");
        }

        private static string ProgramOf(uint pid)
        {
            try
            {
                using var p = Process.GetProcessById((int)pid);
                return p.ProcessName;
            }
            catch (Exception e) when (e is ArgumentException or InvalidOperationException) { return null; }   // it has just ended
        }

        private const uint WM_CLOSE = 0x0010, EVENT_SYSTEM_FOREGROUND = 3, EVENT_OBJECT_SHOW = 0x8002, GA_ROOT = 2, MOUSEEVENTF_MOVE = 1;
        private const int SW_RESTORE = 9;
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern void mouse_event(uint flags, int dx, int dy, int data, IntPtr extra);
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr window, uint which);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    }
}
