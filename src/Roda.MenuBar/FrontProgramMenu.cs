// Roda addition (10 Dec 2026, card 1925A, decided 7 Dec 2026; the UX review's W3). Licensed under the Apache License 2.0,
// like the rest of this tree. Desktop build only: the menu bar adds it under #if !RODAPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using Roda.Common;
using Roda.Common.Localization;
using Roda.VirtualDesktops;

namespace Roda.MenuBar
{
    /// <summary>
    /// The program in front, on the screen where that window is (1925A). Since 3160-3163 it is not a bar item of its own:
    /// its name is the name part of the desktop button, and a right-click there opens the window's menu: minimise, maximise
    /// (or restore), move to another screen or desktop, show the window or the whole program on every desktop (2200A),
    /// close. The name is what the program calls itself ("Google Chrome"; a Windows app by its own name), the full title
    /// is in the tooltip. The name is null while no program window is in front (the desktop, the taskbar; Roda's own
    /// menus keep the last one). The tick is EnableFrontProgramMenu.
    /// </summary>
    internal sealed class FrontProgramMenu
    {
        private readonly ContextMenu _menu = new ContextMenu();
        private readonly Dispatcher _dispatcher = Dispatcher.CurrentDispatcher;
        private readonly string _deviceName;
        private readonly int _ownPid = Environment.ProcessId;
        private bool _wanted = true;
        private IntPtr _front;

        /// <summary>The program's name, or null while no program window is in front on this screen.</summary>
        public string Name { get; private set; }
        /// <summary>The window's full title, for the tooltip.</summary>
        public string Title { get; private set; }
        /// <summary>Raised when Name or Title changed; the desktop button redraws.</summary>
        public event Action Changed;

        public FrontProgramMenu(string screenDeviceName)
        {
            _deviceName = screenDeviceName;
            _menu.Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom;
            // a change that came while the menu was open was skipped: catch up when it closes (no timer to do it, 2693A)
            _menu.Closed += (s, e) => Tick();
            // 2693A (11 Dec 2026): no timer. Windows tells us when the window in front, or its name, changes
            // (ForegroundEvents); it was a look every 400 ms. The first look comes once the bar is built.
            _handler = Tick;
            Subscribe();
            ScreenDesktops.Changed += OnDesktopChanged;
            DesktopService.Start().Changed += OnDesktopChanged;
            _dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Tick));
        }

        // a screen or Windows changed desktop: the last program may be hidden now, and no window event says so
        private void OnDesktopChanged(object sender, EventArgs e) => ForgetIfGone();

        // the last program's window was closed, or is on another desktop
        private void ForgetIfGone()
        {
            if (_front != IntPtr.Zero && !IsProgramWindow(_front)) Show(IntPtr.Zero);
        }

        /// <summary>3162 (P4A): a right-click on the desktop button's name part opens the window's menu under it (16 Dec 2026).</summary>
        public void OpenMenu(FrameworkElement under, MenuItem lastLine)
        {
            Build();
            _menu.Items.Add(new Separator());
            _menu.Items.Add(lastLine);
            _menu.PlacementTarget = under;
            _menu.IsOpen = true;
        }

        private readonly Action _handler;
        private bool _subscribed;

        private void Subscribe()
        {
            if (_subscribed) return;
            ForegroundEvents.Subscribe(_handler);
            _subscribed = true;
        }

        private void Unsubscribe()
        {
            if (!_subscribed) return;
            ForegroundEvents.Unsubscribe(_handler);
            _subscribed = false;
        }

        public void Detach()
        {
            ScreenDesktops.Changed -= OnDesktopChanged;
            DesktopService.Instance.Changed -= OnDesktopChanged;
            Unsubscribe();
        }

        /// <summary>The tick (EnableFrontProgramMenu).</summary>
        public void SetWanted(bool wanted)
        {
            _wanted = wanted;
            if (wanted) { Subscribe(); Tick(); }
            else { Unsubscribe(); Set(null, null); }
        }

        private void Set(string name, string title)
        {
            if (name == Name && title == Title) return;
            Name = name;
            Title = title;
            Changed?.Invoke();
        }

        // ---- following the window in front ----

        private void Tick()
        {
            if (!_wanted || _menu.IsOpen) return;
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) { Show(IntPtr.Zero); return; }
                GetWindowThreadProcessId(fg, out uint pid);
                // Roda's own menus and panels: the last program stays. As the shell the empty desktop is Roda's own too.
                if ((int)pid == _ownPid) { ForgetIfGone(); return; }
                IntPtr top = GetAncestor(fg, 3);   // GA_ROOTOWNER
                Show(IsProgramWindow(top == IntPtr.Zero ? fg : top) ? (top == IntPtr.Zero ? fg : top) : IntPtr.Zero);
            }
            catch { Show(IntPtr.Zero); }
        }

        private void Show(IntPtr window)
        {
            if (window == IntPtr.Zero || !OnThisScreen(window))
            {
                _front = window;
                Set(null, null);
                return;
            }
            string name = Name;
            if (window != _front || string.IsNullOrEmpty(name))
            {
                _front = window;
                name = ProgramNames.Resolve(window, ProgramNames.ExePathOf(window));
                if (string.IsNullOrWhiteSpace(name)) name = TitleOf(window);
            }
            string title = TitleOf(window);
            Set(string.IsNullOrWhiteSpace(name) ? null : name.Trim(), string.IsNullOrEmpty(title) ? null : title);
        }

        private bool OnThisScreen(IntPtr window)
        {
            try { return string.Equals(System.Windows.Forms.Screen.FromHandle(window).DeviceName, _deviceName, StringComparison.OrdinalIgnoreCase); }
            catch { return false; }
        }

        /// <summary>A real program window: visible, not a tool window, not the shell's own (desktop, taskbar), not cloaked
        /// (on another desktop).</summary>
        private static bool IsProgramWindow(IntPtr h)
        {
            if (h == IntPtr.Zero || !IsWindowVisible(h)) return false;
            if ((GetWindowLong(h, -20) & 0x80) != 0) return false;   // WS_EX_TOOLWINDOW
            if (DwmGetWindowAttribute(h, 14, out int cloaked, sizeof(int)) == 0 && cloaked != 0) return false;
            var cls = new StringBuilder(64);
            GetClassName(h, cls, cls.Capacity);
            switch (cls.ToString())
            {
                case "Progman":
                case "WorkerW":
                case "Shell_TrayWnd":
                case "Shell_SecondaryTrayWnd":
                case "NotifyIconOverflowWindow":
                case "XamlExplorerHostIslandWindow":
                    return false;
            }
            return true;
        }

        private static string TitleOf(IntPtr h)
        {
            if (h == IntPtr.Zero) return "";
            var sb = new StringBuilder(256);
            GetWindowText(h, sb, sb.Capacity);
            return sb.ToString();
        }

        // ---- the window menu ----

        private void Build()
        {
            _menu.Items.Clear();
            IntPtr h = _front;
            if (h == IntPtr.Zero || !IsWindow(h)) { _menu.Items.Add(new MenuItem { Header = "No window", IsEnabled = false }); return; }

            bool iconic = IsIconic(h), zoomed = IsZoomed(h);
            _menu.Items.Add(Action(zoomed || iconic ? "Restore" : "Maximise", () => ShowWindow(h, zoomed || iconic ? 9 : 3)));   // SW_RESTORE, SW_MAXIMIZE
            _menu.Items.Add(Action("Minimise", () => ShowWindow(h, 6), enabled: !iconic));   // SW_MINIMIZE
            _menu.Items.Add(new Separator());

            AddScreens(h);
            AddDesktops(h);

            _menu.Items.Add(new Separator());
            _menu.Items.Add(Action("Close", () => PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero)));   // WM_CLOSE
        }

        private static MenuItem Action(string text, Action action, bool enabled = true)
        {
            var mi = new MenuItem { Header = text, IsEnabled = enabled };
            mi.Click += (s, e) =>
            {
                try { action(); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Front program menu: " + text + ": " + ex.Message); }
            };
            return mi;
        }

        private void AddScreens(IntPtr h)
        {
            System.Windows.Forms.Screen[] screens = System.Windows.Forms.Screen.AllScreens;
            if (screens.Length < 2) return;
            string now = "";
            try { now = System.Windows.Forms.Screen.FromHandle(h).DeviceName; } catch { }
            var move = new MenuItem { Header = "Move to screen" };
            for (int i = 0; i < screens.Length; i++)
            {
                System.Windows.Forms.Screen target = screens[i];
                if (string.Equals(target.DeviceName, now, StringComparison.OrdinalIgnoreCase)) continue;
                string label = target.Primary ? $"Screen {i + 1} (main)" : $"Screen {i + 1}";
                move.Items.Add(Action(label, () => MoveToScreen(h, target)));
            }
            if (move.Items.Count > 0) _menu.Items.Add(move);
        }

        /// <summary>Centres the window on the other screen's work area (it keeps its size where that fits, and stays
        /// maximised if it was).</summary>
        private static void MoveToScreen(IntPtr h, System.Windows.Forms.Screen target)
        {
            bool zoomed = IsZoomed(h);
            if (zoomed || IsIconic(h)) ShowWindow(h, 9);
            GetWindowRect(h, out RECT r);
            System.Drawing.Rectangle wa = target.WorkingArea;
            int w = Math.Min(r.Right - r.Left, wa.Width), ht = Math.Min(r.Bottom - r.Top, wa.Height);
            SetWindowPos(h, IntPtr.Zero, wa.Left + (wa.Width - w) / 2, wa.Top + (wa.Height - ht) / 2, w, ht, 0x0004 | 0x0010);   // SWP_NOZORDER | SWP_NOACTIVATE
            if (zoomed) ShowWindow(h, 3);
        }

        private void AddDesktops(IntPtr h)
        {
            DesktopService service = DesktopService.Start();
            if (service.Reach == DesktopReach.None) return;
            bool manage = service.CanManage;
            var move = new MenuItem { Header = "Move to desktop", IsEnabled = manage };
            if (!manage)
            {
                move.ToolTip = $"Not available on this Windows (build {service.WindowsBuild}) yet";
                ToolTipService.SetShowOnDisabled(move, true);
            }
            IScreenDesktops screens = ScreenDesktops.Current is { Active: true } active ? active : null;
            Guid? on = screens?.DesktopOf(h) ?? service.DesktopOf(h);
            // Windows' desktops and the screens' own, in one row of numbers
            IEnumerable<(DesktopInfo Desktop, Action Move)> targets = service.Desktops.Select(d => (d, (Action)(() =>
            {
                screens?.MoveToMain(h);
                service.MoveWindow(h, d);
            }))).Concat((screens?.All ?? Array.Empty<DesktopInfo>()).Select(d => (d, (Action)(() => screens.MoveWindow(h, d.Id)))));
            foreach (var (d, go) in targets.OrderBy(t => t.Desktop.Number))
            {
                if (on == d.Id) continue;   // not where it already is
                MenuItem desktop = Action(d.DisplayName, go);
                AutoTranslate.SetKeep(desktop, true);
                move.Items.Add(desktop);
            }
            if (move.Items.Count > 0) move.Items.Add(new Separator());
            move.Items.Add(Action("New desktop", () =>
            {
                DesktopInfo d = service.Create(switchTo: false);   // Roda stays where you are, as in 2201A
                if (d == null) return;
                screens?.MoveToMain(h);
                service.MoveWindow(h, d);
            }));
            _menu.Items.Add(move);

            // 2200A (11 Dec 2026, the UX review's W3): "Show this window on every desktop" and "Show <program> on every
            // desktop", the same two lines as the app bar's right-click menu (EveryDesktopLines)
            string program = ProgramNameOf(h);
            foreach (EveryDesktopLine line in EveryDesktopLines.Build(service, h, windowLine: true, string.IsNullOrWhiteSpace(program) ? null : program, manage))
            {
                var mi = new MenuItem { Header = line.Text, IsEnabled = line.Enabled, IsCheckable = true, IsChecked = line.Checked };
                mi.OnTick(() => line.Set(mi.IsChecked));
                if (!manage) { mi.ToolTip = move.ToolTip; ToolTipService.SetShowOnDisabled(mi, true); }
                _menu.Items.Add(mi);
            }
        }

        /// <summary>What the program calls itself, as the bold name on the bar shows it ("" when it has none).</summary>
        private static string ProgramNameOf(IntPtr h)
        {
            try { return ProgramNames.Resolve(h, ProgramNames.ExePathOf(h)) ?? ""; }
            catch { return ""; }
        }

        // ---- developer tools: "/ctl" is not wired for this item; the state is for tests ----

        internal string State() => $"front={_front} name={Name} open={_menu.IsOpen}";

        [StructLayout(LayoutKind.Sequential)] private struct RECT { public int Left, Top, Right, Bottom; }
        [DllImport("user32.dll")] private static extern IntPtr GetForegroundWindow();
        [DllImport("user32.dll")] private static extern uint GetWindowThreadProcessId(IntPtr hWnd, out uint pid);
        [DllImport("user32.dll")] private static extern IntPtr GetAncestor(IntPtr hWnd, uint flags);
        [DllImport("user32.dll")] private static extern bool IsWindow(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsWindowVisible(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool IsZoomed(IntPtr hWnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hWnd, int cmd);
        [DllImport("user32.dll")] private static extern bool PostMessage(IntPtr hWnd, uint msg, IntPtr wParam, IntPtr lParam);
        [DllImport("user32.dll")] private static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll", EntryPoint = "GetWindowLongW")] private static extern int GetWindowLong(IntPtr hWnd, int index);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetClassName(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] private static extern int GetWindowText(IntPtr hWnd, StringBuilder text, int max);
        [DllImport("dwmapi.dll")] private static extern int DwmGetWindowAttribute(IntPtr hWnd, int attribute, out int value, int size);
    }
}
#endif
