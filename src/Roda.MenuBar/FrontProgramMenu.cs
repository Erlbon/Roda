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
using Roda.VirtualDesktops;

namespace Roda.MenuBar
{
    /// <summary>
    /// The name of the program in front, in bold, after the left side of the menu bar, on the screen where that window
    /// is (1925A). A click opens the window's menu: minimise, maximise (or restore), move to another screen or desktop,
    /// show the window or the whole program on every desktop (2200A), close. The name is what the program calls itself ("Google Chrome"; a Windows app by its own name), the full title
    /// is in the tooltip. Nothing is shown while no program window is in front (the desktop, the taskbar, Roda's own
    /// menus keep the last one). The tick is EnableFrontProgramMenu.
    /// </summary>
    internal sealed class FrontProgramMenu
    {
        private readonly MenuItem _root;
        private readonly TextBlock _name;
        private readonly string _deviceName;
        private readonly int _ownPid = Process.GetCurrentProcess().Id;
        private bool _wanted = true;
        private IntPtr _front;
        private IntPtr _target;   // the window the open menu acts on

        public MenuItem Root => _root;

        public FrontProgramMenu(string screenDeviceName)
        {
            _deviceName = screenDeviceName;
            _name = new TextBlock
            {
                FontWeight = FontWeights.Bold,
                MaxWidth = 260,
                TextTrimming = TextTrimming.CharacterEllipsis,
                VerticalAlignment = VerticalAlignment.Center,
            };
            _root = new MenuItem { Name = "FrontProgramMenu", Header = _name, Visibility = Visibility.Collapsed };
            _root.Items.Add(new MenuItem());   // so it opens as a menu; filled on opening
            _root.SubmenuOpened += (s, e) => { if (e.OriginalSource == _root) Build(); };
            // a change that came while the menu was open was skipped: catch up when it closes (no timer to do it, 2693A)
            _root.SubmenuClosed += (s, e) => { if (e.OriginalSource == _root) Tick(); };
            // 2693A (11 Dec 2026): no timer. Windows tells us when the window in front, or its name, changes
            // (ForegroundEvents); it was a look every 400 ms. The first look comes once the bar is built.
            _handler = Tick;
            Subscribe();
            _root.Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(Tick));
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

        public void Detach() => Unsubscribe();

        /// <summary>The tick (EnableFrontProgramMenu).</summary>
        public void SetWanted(bool wanted)
        {
            _wanted = wanted;
            if (wanted) { Subscribe(); Tick(); }
            else { Unsubscribe(); _root.Visibility = Visibility.Collapsed; }
        }

        // ---- following the window in front ----

        private void Tick()
        {
            if (!_wanted || _root.IsSubmenuOpen) return;
            try
            {
                IntPtr fg = GetForegroundWindow();
                if (fg == IntPtr.Zero) { Show(IntPtr.Zero); return; }
                GetWindowThreadProcessId(fg, out uint pid);
                if ((int)pid == _ownPid) return;   // Roda's own menus and panels: the last program stays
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
                _root.Visibility = Visibility.Collapsed;
                return;
            }
            if (window != _front || _root.Visibility != Visibility.Visible || string.IsNullOrEmpty(_name.Text))
            {
                _front = window;
                string name = ProgramNames.Resolve(window, ProgramNames.ExePathOf(window));
                if (string.IsNullOrWhiteSpace(name)) name = TitleOf(window);
                _name.Text = (name ?? "").Replace("_", "__");
            }
            _root.Visibility = string.IsNullOrEmpty(_name.Text) ? Visibility.Collapsed : Visibility.Visible;
            string title = TitleOf(window);
            _root.ToolTip = string.IsNullOrEmpty(title) ? null : title;   // the window's full title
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
            _root.Items.Clear();
            _target = _front;
            IntPtr h = _target;
            if (h == IntPtr.Zero || !IsWindow(h)) { _root.Items.Add(new MenuItem { Header = "No window", IsEnabled = false }); return; }

            bool iconic = IsIconic(h), zoomed = IsZoomed(h);
            _root.Items.Add(Action(zoomed || iconic ? "Restore" : "Maximise", () => ShowWindow(h, zoomed || iconic ? 9 : 3)));   // SW_RESTORE, SW_MAXIMIZE
            _root.Items.Add(Action("Minimise", () => ShowWindow(h, 6), enabled: !iconic));   // SW_MINIMIZE
            _root.Items.Add(new Separator());

            AddScreens(h);
            AddDesktops(h);

            _root.Items.Add(new Separator());
            _root.Items.Add(Action("Close", () => PostMessage(h, 0x0010, IntPtr.Zero, IntPtr.Zero)));   // WM_CLOSE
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
            if (move.Items.Count > 0) _root.Items.Add(move);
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
            Guid? on = service.DesktopOf(h);
            foreach (DesktopInfo d in service.Desktops)
            {
                if (on.HasValue && on.Value == d.Id) continue;   // where it already is
                DesktopInfo target = d;
                move.Items.Add(Action(d.DisplayName, () => service.MoveWindow(h, target)));
            }
            if (move.Items.Count > 0) move.Items.Add(new Separator());
            move.Items.Add(Action("New desktop", () =>
            {
                DesktopInfo d = service.Create(switchTo: false);   // Roda stays where you are, as in 2201A
                if (d != null) service.MoveWindow(h, d);
            }));
            _root.Items.Add(move);

            // 2200A (11 Dec 2026, the UX review's W3): "Show this window on every desktop" and "Show <program> on every
            // desktop", the same two lines as the app bar's right-click menu (EveryDesktopLines)
            string program = ProgramNameOf(h);
            foreach (EveryDesktopLine line in EveryDesktopLines.Build(service, h, windowLine: true, string.IsNullOrWhiteSpace(program) ? null : program, manage))
            {
                MenuItem mi = Action(line.Text, line.Toggle, line.Enabled);
                mi.IsChecked = line.Checked;
                if (!manage) { mi.ToolTip = move.ToolTip; ToolTipService.SetShowOnDisabled(mi, true); }
                _root.Items.Add(mi);
            }
        }

        /// <summary>What the program calls itself, as the bold name on the bar shows it ("" when it has none).</summary>
        private static string ProgramNameOf(IntPtr h)
        {
            try { return ProgramNames.Resolve(h, ProgramNames.ExePathOf(h)) ?? ""; }
            catch { return ""; }
        }

        // ---- developer tools: "/ctl" is not wired for this item; the state is for tests ----

        internal string State() => $"front={_front} shown={_root.Visibility == Visibility.Visible} name={_name.Text} open={_root.IsSubmenuOpen}";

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
