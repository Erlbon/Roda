// Roda addition (new file, 27 Dec 2026, 1782B, 1849A, 4392A). Licensed under the Apache License 2.0.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Threading;
using Roda.Machines;
using Roda.VirtualDesktops;

namespace Roda.MenuBar
{
    /// <summary>A Hyper-V or WSL machine on a virtual desktop of its own: Connect makes it, named after the machine, and goes
    /// there; it closes with the machine.</summary>
    internal static class MachineDesktops
    {
        private static MachinesService _service;
        private static Dispatcher _ui;

        // when Connect opened a machine, and the reading of it then: until a newer one says it runs, it may still read as off
        private static readonly Dictionary<string, (DateTime at, Machine then)> _opened = new Dictionary<string, (DateTime, Machine)>();

        // WSL is only read when the menu opens; while a distribution has a desktop and no terminal on it, it is read once a minute
        private static DispatcherTimer _wsl;

        private static DesktopService Windows => DesktopService.Instance;

        /// <summary>False without Windows' desktops (RodaPE, safe mode) or where Roda cannot make them on this Windows.</summary>
        public static bool CanOpen(Machine m) => m.Kind is (MachineKind.HyperV or MachineKind.Wsl) && Windows?.CanManage == true;

        public static void Start(MachinesService service)
        {
            _service = service;
            _ui = Dispatcher.CurrentDispatcher;
            _wsl = new DispatcherTimer(DispatcherPriority.Background, _ui) { Interval = TimeSpan.FromMinutes(1) };
            _wsl.Tick += (s, e) => { if (WslKept().Any(x => WindowOf(x.Key, x.Value.Desktop) == IntPtr.Zero)) _service.Refresh(); };
            service.OnOwnDesktop = (m, connect) => _ui.BeginInvoke(new Action(() => Open(m, connect)));
            service.Updated += (s, e) => _ui.BeginInvoke(new Action(Follow));
        }

        private static Dictionary<string, MachineDesktop> Kept => _service.Store.Data.Desktops;

        private static IEnumerable<KeyValuePair<string, MachineDesktop>> WslKept() => Kept.Where(x => x.Key.StartsWith("wsl:"));

        private static void Open(Machine m, Action connect)
        {
            if (!CanOpen(m)) { connect(); return; }
            DesktopInfo d = Kept.TryGetValue(m.Id, out MachineDesktop kept) ? Windows.Desktops.FirstOrDefault(x => x.Id == kept.Desktop) : null;
            if (d == null)
            {
                d = Windows.Create(switchTo: false);
                if (d == null) { connect(); return; }
                Windows.Rename(d, m.DisplayName);
                _service.Store.Update(x => x.Desktops[m.Id] = new MachineDesktop { Desktop = d.Id, Name = m.DisplayName }, notify: false);
            }
            _opened[m.Id] = (DateTime.UtcNow, Read().FirstOrDefault(x => x.Id == m.Id));
            _wsl.IsEnabled = WslKept().Any();

            IntPtr window = WindowOf(m.Id, d.Id);
            if (window != IntPtr.Zero && IsUp(m))
            {
                if (Windows.DesktopOf(window) != d.Id) Windows.MoveWindow(window, d);
                Windows.GoToWindow(window, () => Show(window));
            }
            else
            {
                CloseWindows(m, h => true);
                Windows.Switch(d);
                connect();   // a new window opens on the desktop one is on
            }
        }

        /// <summary>"Open in a window here": VMConnect takes one connection to a machine, so a Hyper-V machine's open window comes to
        /// this desktop.</summary>
        public static void OpenHere(Machine m)
        {
            IntPtr window = m.Kind == MachineKind.HyperV ? WindowOf(m.Id, Guid.Empty) : IntPtr.Zero;
            if (window == IntPtr.Zero || !IsUp(m))
            {
                CloseWindows(m, h => true);
                _service.ConnectHere(m);
                return;
            }
            if (Windows.DesktopOf(window) != Windows.Current.Id) Windows.MoveWindow(window, Windows.Current);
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
            SetForegroundWindow(window);
        }

        private static void Follow()
        {
            if (Kept.Count == 0 || Windows == null || Windows.Desktops.Count == 0) return;
            List<Machine> machines = Read().ToList();
            foreach (var (id, kept) in Kept.ToList())
            {
                DesktopInfo d = Windows.Desktops.FirstOrDefault(x => x.Id == kept.Desktop);
                Machine m = machines.FirstOrDefault(x => x.Id == id);
                bool justOpened = _opened.TryGetValue(id, out var o) && DateTime.UtcNow - o.at < TimeSpan.FromMinutes(1);
                if (justOpened && m?.State == MachineState.Running && m != o.then) _opened.Remove(id);
                string next = d == null ? "forget" : m == null ? null : kept.Next(d.Name, m, justOpened);
                if (next == "rename" && Windows.Rename(d, m.DisplayName))
                    _service.Store.Update(x => x.Desktops[id].Name = m.DisplayName, notify: false);
                if (next == "close")
                {
                    CloseWindows(m, h => Windows.DesktopOf(h) == d.Id);
                    Windows.Close(d);
                }
                if (next is "close" or "forget") _service.Store.Update(x => x.Desktops.Remove(id), notify: false);
            }
            _wsl.IsEnabled = WslKept().Any();
        }

        private static IntPtr WindowOf(string id, Guid desktop) => WindowsOf(id, desktop).FirstOrDefault();

        /// <summary>The machine's open windows: VMConnect with its id, wherever it is; for WSL a terminal on its desktop, since Windows
        /// does not say which distribution one shows.</summary>
        private static IEnumerable<IntPtr> WindowsOf(string id, Guid desktop) => Windows.WindowsOnAnyDesktop().Where(h =>
        {
            GetWindowThreadProcessId(h, out uint pid);
            if (id.StartsWith("hyperv:")) return ProgramOf(pid) == "vmconnect" && Remote.CommandLineOf((int)pid)?.Contains(id.Substring(7), StringComparison.OrdinalIgnoreCase) == true;
            return Windows.DesktopOf(h) == desktop && ProgramOf(pid) is ("WindowsTerminal" or "wsl");
        });

        private static string ProgramOf(uint pid)
        {
            try
            {
                using var p = Process.GetProcessById((int)pid);
                return p.ProcessName;
            }
            catch (ArgumentException) { return null; }   // it has just ended
        }

        private const uint WM_CLOSE = 0x0010;
        private const int SW_RESTORE = 9;
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr window, out uint process);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr window, uint message, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr window);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr window);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr window, int command);
    }
}
