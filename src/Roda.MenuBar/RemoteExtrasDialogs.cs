// Roda addition (13 Dec 2026, Spoke-Quadrum Slice 3: 2563A screen-drawing picker, 2567A saved gateways).
// Licensed under the Apache License 2.0, like the rest of this tree.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Common;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    /// <summary>2563A: proportional drawing of this PC's screens; clicking a screen toggles it in the selection.</summary>
    public sealed class ScreenDrawingPicker : Border
    {
        /// <summary>1851C: a screen was clicked (its index and where it lies); the Wallpaper page picks a picture for it.</summary>
        public event Action<int, System.Drawing.Rectangle> ScreenClicked;

        private readonly Canvas _canvas;
        private readonly HashSet<int> _selected = new HashSet<int>();
        private readonly List<(int index, int left, int top, int width, int height, bool primary)> _monitors;

        /// <param name="width">The drawing's size: the Wallpaper page draws larger, to name each screen's picture (1851C).</param>
        public ScreenDrawingPicker(IEnumerable<int> initialIndices, double width = 320, double height = 104)
        {
            _canvas = new Canvas { Width = width, Height = height };
            _monitors = EnumerateMonitors();
            if (initialIndices != null)
            {
                foreach (int i in initialIndices)
                    if (i >= 0 && i < _monitors.Count) _selected.Add(i);
            }
            if (_selected.Count == 0 && _monitors.Count > 0)
            {
                int primary = _monitors.FindIndex(m => m.primary);
                _selected.Add(primary >= 0 ? primary : 0);
            }

            BorderThickness = new Thickness(1);
            this.SetResourceReference(BorderBrushProperty, "RodaBarLine");
            Padding = new Thickness(6);
            Margin = new Thickness(0, 4, 0, 2);
            Child = _canvas;
            Redraw();
        }

        public List<int> SelectedIndices => _selected.OrderBy(i => i).ToList();

        public void SetSelectedIndices(IEnumerable<int> indices)
        {
            _selected.Clear();
            if (indices != null)
            {
                foreach (int i in indices)
                    if (i >= 0 && i < _monitors.Count) _selected.Add(i);
            }
            if (_selected.Count == 0 && _monitors.Count > 0)
            {
                int primary = _monitors.FindIndex(m => m.primary);
                _selected.Add(primary >= 0 ? primary : 0);
            }
            Redraw();
        }

        private void Redraw()
        {
            _canvas.Children.Clear();
            if (_monitors.Count == 0) return;

            int minX = _monitors.Min(m => m.left);
            int minY = _monitors.Min(m => m.top);
            int maxX = _monitors.Max(m => m.left + m.width);
            int maxY = _monitors.Max(m => m.top + m.height);
            double spanW = Math.Max(1, maxX - minX);
            double spanH = Math.Max(1, maxY - minY);

            double pad = 6;
            double availW = _canvas.Width - pad * 2;
            double availH = _canvas.Height - pad * 2;
            double scale = Math.Min(availW / spanW, availH / spanH);
            double offsetX = pad + (availW - spanW * scale) / 2.0;
            double offsetY = pad + (availH - spanH * scale) / 2.0;

            foreach (var mon in _monitors)
            {
                int idx = mon.index;
                bool picked = _selected.Contains(idx);
                double w = Math.Max(42, mon.width * scale - 4);
                double h = Math.Max(30, mon.height * scale - 4);
                double x = offsetX + (mon.left - minX) * scale + 2;
                double y = offsetY + (mon.top - minY) * scale + 2;

                var label = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
                label.Children.Add(new TextBlock
                {
                    Text = (idx + 1).ToString(),
                    FontWeight = FontWeights.SemiBold,
                    FontSize = RodaFonts.MediumSize, MinWidth = 0, Margin = new Thickness(0),
                    HorizontalAlignment = HorizontalAlignment.Center,
                });
                label.Children.Add(new TextBlock
                {
                    Text = $"{mon.width}×{mon.height}",
                    FontSize = RodaFonts.SmallSize,
                    FontFamily = RodaFonts.Small, MinWidth = 0, Margin = new Thickness(0),
                    Opacity = 0.8,
                    HorizontalAlignment = HorizontalAlignment.Center,
                });

                var btn = new Button
                {
                    Width = w,
                    Height = h,
                    Content = new Viewbox { Child = label, StretchDirection = StretchDirection.DownOnly },   // a narrow screen shows its whole size
                    Padding = new Thickness(2),
                    Tag = picked ? "sel" : null, HorizontalContentAlignment = HorizontalAlignment.Center,
                };
                btn.SetResourceReference(FrameworkElement.StyleProperty, "RodaSegment");
                AutomationProperties.SetName(btn, L("Screen {0} ({1}×{2})", idx + 1, mon.width, mon.height));
                btn.Click += (s, e) =>
                {
                    if (_selected.Contains(idx))
                    {
                        if (_selected.Count > 1) _selected.Remove(idx);
                    }
                    else
                    {
                        _selected.Add(idx);
                    }
                    Redraw();
                    ScreenClicked?.Invoke(idx, new System.Drawing.Rectangle(mon.left, mon.top, mon.width, mon.height));
                };

                Canvas.SetLeft(btn, x);
                Canvas.SetTop(btn, y);
                _canvas.Children.Add(btn);
            }
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT { public int Left, Top, Right, Bottom; }

        [StructLayout(LayoutKind.Sequential)]
        private struct MONITORINFO
        {
            public int cbSize;
            public RECT rcMonitor;
            public RECT rcWork;
            public uint dwFlags;
        }

        private delegate bool MonitorEnumProc(IntPtr hMonitor, IntPtr hdcMonitor, ref RECT lprcMonitor, IntPtr dwData);

        [DllImport("user32.dll")]
        private static extern bool EnumDisplayMonitors(IntPtr hdc, IntPtr lprcClip, MonitorEnumProc lpfnEnum, IntPtr dwData);

        [DllImport("user32.dll")]
        private static extern bool GetMonitorInfo(IntPtr hMonitor, ref MONITORINFO lpmi);

        private static List<(int index, int left, int top, int width, int height, bool primary)> EnumerateMonitors()
        {
            var list = new List<(int, int, int, int, int, bool)>();
            int idx = 0;
            EnumDisplayMonitors(IntPtr.Zero, IntPtr.Zero, (IntPtr hMon, IntPtr _, ref RECT _, IntPtr _) =>
            {
                var mi = new MONITORINFO { cbSize = Marshal.SizeOf<MONITORINFO>() };
                if (GetMonitorInfo(hMon, ref mi))
                {
                    list.Add((
                        idx++,
                        mi.rcMonitor.Left,
                        mi.rcMonitor.Top,
                        mi.rcMonitor.Right - mi.rcMonitor.Left,
                        mi.rcMonitor.Bottom - mi.rcMonitor.Top,
                        (mi.dwFlags & 1u) != 0));
                }
                return true;
            }, IntPtr.Zero);
            return list;
        }
    }

    /// <summary>2567A: save RD Gateways and SSH jump hosts once, then pick them for any remote computer.</summary>
    internal sealed class GatewaysWindow : Window
    {
        private readonly MachinesStore _store;
        private readonly ListBox _list = new ListBox { Height = 120, Margin = new Thickness(0, 4, 0, 8) };
        private readonly TextBox _name = new TextBox { Width = 240 };
        private readonly ComboBox _kind = new ComboBox { Width = 240 };
        private readonly TextBox _host = new TextBox { Width = 240 };
        private readonly TextBox _user = new TextBox { Width = 240 };
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 0), TextWrapping = TextWrapping.Wrap };

        public GatewaysWindow(MachinesStore store)
        {
            _store = store;
            Title = L("Saved gateways");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
            Topmost = true;

            _kind.Items.Add(L("RD Gateway"));
            _kind.Items.Add(L("SSH jump host"));
            _kind.SelectedIndex = 0;

            var panel = new StackPanel { Margin = new Thickness(14), MaxWidth = 420 };
            panel.Children.Add(new TextBlock { Text = L("Gateways saved in Roda (no passwords are kept):"), TextWrapping = TextWrapping.Wrap });
            AutomationProperties.SetName(_list, Title);
            panel.Children.Add(_list);

            var removeBtn = new Button { Content = L("Remove selected"), HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 0, 0, 10), Padding = new Thickness(8, 3, 8, 3) };
            AutomationProperties.SetName(removeBtn, L("Remove selected"));
            removeBtn.Click += (s, e) => RemoveSelected();
            panel.Children.Add(removeBtn);

            panel.Children.Add(new TextBlock { Text = L("Add a gateway"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 2, 0, 4) });
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            void Row(int r, string label, FrameworkElement ctl)
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                var tb = new TextBlock { Text = label, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 3, 12, 3) };
                Grid.SetRow(tb, r);
                grid.Children.Add(tb);
                ctl.Margin = new Thickness(0, 3, 0, 3);
                Grid.SetRow(ctl, r);
                Grid.SetColumn(ctl, 1);
                AutomationProperties.SetName(ctl, label);
                grid.Children.Add(ctl);
            }
            Row(0, L("Name"), _name);
            Row(1, L("Kind"), _kind);
            Row(2, L("Address"), _host);
            Row(3, L("User name"), _user);
            panel.Children.Add(grid);
            panel.Children.Add(_problem);

            var addBtn = new Button { Content = L("Add gateway"), MinWidth = 96, Margin = new Thickness(0, 0, 8, 0), Padding = new Thickness(8, 4, 8, 4) };
            AutomationProperties.SetName(addBtn, L("Add gateway"));
            addBtn.Click += (s, e) => AddGateway();

            var closeBtn = new Button { Content = L("Close"), IsCancel = true, MinWidth = 80, Padding = new Thickness(8, 4, 8, 4) };
            AutomationProperties.SetName(closeBtn, L("Close"));

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            buttons.Children.Add(addBtn);
            buttons.Children.Add(closeBtn);
            panel.Children.Add(buttons);

            Content = panel;
            ReloadList();
        }

        private void ReloadList()
        {
            _list.Items.Clear();
            foreach (var gw in _store.Data.Gateways)
            {
                string kindText = gw.IsSshJump ? L("SSH jump host") : L("RD Gateway");
                string where = string.IsNullOrWhiteSpace(gw.User) ? gw.Host : L("{0} at {1}", gw.User, gw.Host);
                _list.Items.Add(new ListBoxItem
                {
                    Content = $"{gw.DisplayName}  ({kindText}: {where})",
                    Tag = gw.Id,
                });
            }
        }

        private void AddGateway()
        {
            string host = _host.Text.Trim();
            if (string.IsNullOrEmpty(host))
            {
                _problem.Text = L("Type an address for the gateway.");
                _problem.Visibility = Visibility.Visible;
                return;
            }
            _problem.Visibility = Visibility.Collapsed;
            var gw = new RemoteGateway
            {
                Name = string.IsNullOrWhiteSpace(_name.Text) ? host : _name.Text.Trim(),
                Kind = _kind.SelectedIndex == 1 ? "ssh-jump" : "rdg",
                Host = host,
                User = string.IsNullOrWhiteSpace(_user.Text) ? null : _user.Text.Trim(),
            };
            _store.Update(d => d.Gateways.Add(gw));
            _name.Text = "";
            _host.Text = "";
            _user.Text = "";
            ReloadList();
        }

        private void RemoveSelected()
        {
            if (_list.SelectedItem is not ListBoxItem item || item.Tag is not string id) return;
            int inUse = _store.Data.Computers.Count(c => string.Equals(c.GatewayId, id, StringComparison.OrdinalIgnoreCase)
                || string.Equals(c.WakeRelayGatewayId, id, StringComparison.OrdinalIgnoreCase));
            if (inUse == 0) { Remove(id); return; }
            RodaMessage.ShowOkCancel(this,
                L("{0} saved computers connect through this gateway. They will connect without it if you remove it. Remove it?", inUse),
                L("Remove selected"), RodaMessageImage.Warning, L("Remove"), null,
                result => { if (result == true) Remove(id); });
        }

        private void Remove(string id)
        {
            _store.Update(d =>
            {
                d.Gateways.RemoveAll(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));
                foreach (var c in d.Computers.Where(c => string.Equals(c.GatewayId, id, StringComparison.OrdinalIgnoreCase)))
                    c.GatewayId = null;
                foreach (var c in d.Computers.Where(c => string.Equals(c.WakeRelayGatewayId, id, StringComparison.OrdinalIgnoreCase)))
                    c.WakeRelayGatewayId = null;
            });
            ReloadList();
        }
    }

    /// <summary>2576A: "Help the signed-in user" dialog — queries active sessions via qwinsta and launches
    /// mstsc.exe /shadow:&lt;id&gt; [/control] /prompt (always asking the remote user's permission).</summary>
    internal sealed class ShadowSessionWindow : Window
    {
        private readonly Machine _machine;
        private readonly ComboBox _sessions = new ComboBox { Width = 280, IsEditable = true };
        private readonly RadioButton _watchOnly = new RadioButton { Content = L("Watch only"), IsChecked = true, Margin = new Thickness(0, 4, 14, 4) };
        private readonly RadioButton _takeOver = new RadioButton { Content = L("Watch and take over"), Margin = new Thickness(0, 4, 0, 4) };
        private readonly TextBlock _status = new TextBlock { Opacity = 0.75, Margin = new Thickness(0, 6, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 360 };
        private readonly List<int> _sessionIds = new List<int>();

        public static void ShowFor(Machine machine)
        {
            if (machine?.Remote == null) return;
            new ShadowSessionWindow(machine).Show();
        }

        private ShadowSessionWindow(Machine machine)
        {
            _machine = machine;
            Title = L("Help the signed-in user — {0}", machine.DisplayName);
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;

            _sessions.Text = "1";
            _status.Text = L("Checking signed-in users...");

            var panel = new StackPanel { Margin = new Thickness(14), MaxWidth = 400 };
            panel.Children.Add(new TextBlock
            {
                Text = L("The person at {0} will be asked to accept before you can see or control their screen.", machine.DisplayName),
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(0, 0, 0, 10),
            });

            panel.Children.Add(new TextBlock { Text = L("Session"), Margin = new Thickness(0, 0, 0, 3) });
            AutomationProperties.SetName(_sessions, L("Session"));
            panel.Children.Add(_sessions);

            var modeRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
            AutomationProperties.SetName(_watchOnly, L("Watch only"));
            AutomationProperties.SetName(_takeOver, L("Watch and take over"));
            modeRow.Children.Add(_watchOnly);
            modeRow.Children.Add(_takeOver);
            panel.Children.Add(modeRow);
            panel.Children.Add(_status);

            var ok = new Button { Content = L("Connect"), IsDefault = true, MinWidth = 84, Margin = new Thickness(0, 0, 8, 0) };
            AutomationProperties.SetName(ok, L("Connect"));
            ok.Click += (s, e) => Connect();

            var cancel = new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80 };
            AutomationProperties.SetName(cancel, L("Cancel"));
            cancel.Click += (s, e) => Close();

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            Content = panel;

            Loaded += (s, e) => LoadSessions();
        }

        private void LoadSessions()
        {
            string address = _machine.Remote.Address;
            _ = System.Threading.Tasks.Task.Run(() =>
            {
                List<(int Id, string UserName, string SessionName, string State)> found;
                try { found = Remote.QueryShadowSessions(address); }
                catch { found = new List<(int Id, string UserName, string SessionName, string State)>(); }
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!IsLoaded) return;
                    _sessionIds.Clear();
                    _sessions.Items.Clear();
                    foreach (var s in found)
                    {
                        _sessionIds.Add(s.Id);
                        _sessions.Items.Add($"{s.UserName} (ID {s.Id}, {s.State})");
                    }
                    if (_sessions.Items.Count > 0)
                    {
                        _sessions.SelectedIndex = 0;
                        _status.Text = L("Picked the active session. You can also type a session number.");
                    }
                    else
                    {
                        _sessions.Text = "1";
                        _status.Text = L("Could not read the remote session list; enter the session number (usually 1 or 2).");
                    }
                }));
            });
        }

        private void Connect()
        {
            int id = 1;
            if (_sessions.SelectedIndex >= 0 && _sessions.SelectedIndex < _sessionIds.Count)
            {
                id = _sessionIds[_sessions.SelectedIndex];
            }
            else if (!int.TryParse((_sessions.Text ?? "").Trim(), out id) || id <= 0)
            {
                _status.Text = L("Enter a valid session number (for example 1).");
                return;
            }
            bool control = _takeOver.IsChecked == true;
            Close();
            MachinesMenu.Service.ShadowRdp(_machine, id, control);
        }
    }

    /// <summary>2573A: active incoming Remote Desktop sessions (with Disconnect and Sign out) and read-only 30-day
    /// history of connections and failed attempts from Windows' Event Log.</summary>
    internal sealed class IncomingConnectionsWindow : Window
    {
        private static IncomingConnectionsWindow _open;

        private readonly StackPanel _activePanel = new StackPanel { Margin = new Thickness(0, 4, 0, 10) };
        private readonly StackPanel _openPanel = new StackPanel { Margin = new Thickness(0, 4, 0, 10) };
        private readonly ListView _historyList = new ListView { Height = 200, Margin = new Thickness(0, 4, 0, 6) };
        private readonly TextBlock _historyNote = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.78, Margin = new Thickness(0, 0, 0, 8) };
        private readonly Button _refreshBtn = new Button { Content = L("Refresh"), MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };

        public static void ShowFor()
        {
            if (_open != null) { _open.Activate(); _open.Reload(); return; }
            _open = new IncomingConnectionsWindow();
            _open.Closed += (s, e) => _open = null;
            _open.Show();
        }

        private IncomingConnectionsWindow()
        {
            Title = L("Connections into this PC");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            Width = 640;
            SizeToContent = SizeToContent.Height;
            ResizeMode = ResizeMode.CanMinimize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;

            var gridView = new GridView();
            gridView.Columns.Add(new GridViewColumn { Header = L("When"), Width = 135, DisplayMemberBinding = new System.Windows.Data.Binding("When") });
            gridView.Columns.Add(new GridViewColumn { Header = L("User"), Width = 140, DisplayMemberBinding = new System.Windows.Data.Binding("User") });
            gridView.Columns.Add(new GridViewColumn { Header = L("From"), Width = 200, DisplayMemberBinding = new System.Windows.Data.Binding("From") });
            gridView.Columns.Add(new GridViewColumn { Header = L("Result"), Width = 110, DisplayMemberBinding = new System.Windows.Data.Binding("Result") });
            _historyList.View = gridView;
            AutomationProperties.SetName(_historyList, L("Connections into this PC"));

            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(new TextBlock { Text = L("Connected now"), FontWeight = FontWeights.SemiBold });
            panel.Children.Add(_activePanel);

            panel.Children.Add(new TextBlock { Text = L("Open to others"), FontWeight = FontWeights.SemiBold });
            panel.Children.Add(new TextBlock
            {
                Text = L("What answers other computers on this PC. A firewall or a router may still stop them."),
                TextWrapping = TextWrapping.Wrap, Opacity = 0.78, Margin = new Thickness(0, 2, 0, 0),
            });
            panel.Children.Add(_openPanel);

            panel.Children.Add(new TextBlock { Text = L("Last 30 days (read-only, from Windows' event log)"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 4, 0, 2) });
            panel.Children.Add(_historyList);
            panel.Children.Add(_historyNote);

            _refreshBtn.Click += (s, e) => Reload();
            var close = new Button { Content = L("Close"), IsCancel = true, MinWidth = 80 };
            close.Click += (s, e) => Close();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var setup = new Button { Content = L("Remote Desktop setup..."), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(0, 0, 8, 0) };
            setup.Click += (s, e) => { Close(); RemoteDesktopSetupWindow.ShowFor(MachinesMenu.Service.Store); };   // 2934B
            buttons.Children.Add(setup);
            buttons.Children.Add(_refreshBtn);
            buttons.Children.Add(close);
            var foot = new Border { Child = buttons, Padding = new Thickness(14, 0, 14, 14) };
            var all = new DockPanel();
            DockPanel.SetDock(foot, Dock.Bottom);
            all.Children.Add(foot);
            all.Children.Add(new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            MaxHeight = SystemParameters.WorkArea.Height - 40;
            Content = all;

            Loaded += (s, e) => Reload();
        }

        private void Reload()
        {
            _refreshBtn.IsEnabled = false;
            _historyNote.Text = L("Reading Windows' event log...");
            var snap = MachinesMenu.Service.Current;
            var peers = snap.TailscalePeers;

            _ = System.Threading.Tasks.Task.Run(() =>
            {
                var active = IncomingSessions.ReadActive(peers);
                var reading = Incoming.ReadNow(snap, Incoming.Shares());
                var history = IncomingSessions.ReadHistory(30, peers);
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (!IsLoaded) return;
                    _refreshBtn.IsEnabled = true;
                    RenderActive(active, reading);
                    RenderOpen(reading);
                    RenderHistory(history);
                }));
            });
        }

        private const int MostNamed = 8;   // a sharing network has a hundred strangers: a number says enough

        private void RenderActive(List<IncomingSession> sessions, IncomingReading reading)
        {
            _activePanel.Children.Clear();
            var uses = reading.Uses.Where(u => u.Kind != IncomingKind.RemoteDesktop).ToList();
            if (sessions.Count == 0 && uses.Count == 0)
            {
                _activePanel.Children.Add(new TextBlock { Text = L("Nobody is connected remotely right now."), Opacity = 0.75 });
                return;
            }
            foreach (var s in sessions)
            {
                var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
                var actions = new StackPanel { Orientation = Orientation.Horizontal };
                DockPanel.SetDock(actions, Dock.Right);

                int sid = s.SessionId;
                string user = s.DisplayUser;
                var disconnect = new Button { Content = L("Disconnect"), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
                disconnect.Click += (sender, e) =>
                {
                    MachinesMenu.Service.DisconnectIncoming(sid);
                    Reload();
                };
                var signOut = new Button { Content = L("Sign out..."), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
                signOut.Click += (sender, e) =>
                {
                    MachinesMenu.ConfirmSignOutIncoming(sid, user);
                };
                actions.Children.Add(disconnect);
                actions.Children.Add(signOut);
                row.Children.Add(actions);

                string detail = s.ConnectedSince.HasValue
                    ? L("{0} — from {1}, since {2}", user, s.FromDisplay, s.ConnectedSince.Value.ToString("g"))
                    : L("{0} — from {1}", user, s.FromDisplay);
                row.Children.Add(new TextBlock { Text = detail, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap });
                _activePanel.Children.Add(row);
            }
            foreach (var device in uses.SelectMany(u => u.Devices).Where(d => d.Visitor != null))
            {
                var visitor = device.Visitor;
                var disconnect = new Button { Content = L("Disconnect"), Padding = new Thickness(8, 2, 8, 2), Margin = new Thickness(6, 0, 0, 0) };
                AutomationProperties.SetName(disconnect, L("Disconnect {0}", device.Shown));
                disconnect.Click += (sender, e) =>
                {
                    MachinesMenu.Service.DisconnectIncoming(visitor);
                    Reload();
                };
                DockPanel.SetDock(disconnect, Dock.Right);
                string since = visitor.Since.ToString("HH:mm");
                _activePanel.Children.Add(new DockPanel
                {
                    Children =
                    {
                        disconnect,
                        Pair("Quadrum", visitor.Controls ? L("{0} ({1}), since {2}, controls this PC", device.Shown, device.Address, since) : L("{0} ({1}), since {2}, only looks", device.Shown, device.Address, since)),
                    },
                });
            }
            foreach (var use in uses.Where(u => u.Devices.All(d => d.Visitor == null)))
            {
                static string Device(IncomingDevice d) => (d.Name == null ? d.Address : $"{d.Name} ({d.Address})") + (d.FromInternet ? ", " + L("from the internet") : "");
                string who = use.Devices.Count > MostNamed ? L("{0} devices", use.Devices.Count) : string.Join("; ", use.Devices.Select(Device));
                _activePanel.Children.Add(Pair(use.Part == null ? Incoming.TitleOf(use.Kind) : use.Part, who));
            }
        }

        private void RenderOpen(IncomingReading reading)
        {
            _openPanel.Children.Clear();
            foreach (var g in reading.Open.GroupBy(d => d.Kind))
            {
                _openPanel.Children.Add(Pair(Incoming.TitleOf(g.Key), string.Join(", ", g.Select(d =>
                    d.Ports.Count == 0 ? d.Part
                    : d.Part == null ? L("port {0}", string.Join(", ", d.Ports))
                    : d.Part + " (" + (d.Ports.Count > 4 ? L("{0} ports", d.Ports.Count) : string.Join(", ", d.Ports)) + ")"))));
            }
            if (reading.Open.Count == 0) _openPanel.Children.Add(new TextBlock { Text = L("Nothing"), Opacity = 0.75 });
        }

        private static UIElement Pair(string name, string text)
        {
            var row = new DockPanel { Margin = new Thickness(0, 2, 0, 2) };
            var title = new TextBlock { Text = name, Width = 130, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = name, Margin = new Thickness(0, 0, 10, 0) };
            DockPanel.SetDock(title, Dock.Left);
            row.Children.Add(title);
            row.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap });
            return row;
        }

        private void RenderHistory(IncomingHistoryResult history)
        {
            _historyList.Items.Clear();
            foreach (var e in history.Entries)
            {
                string outcome = e.Outcome switch
                {
                    IncomingHistoryOutcome.Reconnected => L("Reconnected"),
                    IncomingHistoryOutcome.Failed => L("Failed"),
                    _ => L("Connected"),
                };
                _historyList.Items.Add(new
                {
                    When = e.Time.ToString("yyyy-MM-dd HH:mm"),
                    User = string.IsNullOrWhiteSpace(e.UserName) ? "—" : e.UserName,
                    From = e.FromDisplay,
                    Result = outcome,
                });
            }

            if (history.Entries.Count == 0)
            {
                _historyNote.Text = history.SecurityLogReadable
                    ? L("No incoming Remote Desktop connections or failed attempts in the last 30 days.")
                    : L("No incoming Remote Desktop connections in the last 30 days. Failed sign-in attempts from the Security log require administrator rights to view.");
            }
            else if (!history.SecurityLogReadable)
            {
                _historyNote.Text = history.Entries.Count == 1
                    ? L("Showing 1 connection. Failed sign-in attempts need administrator rights to view.")
                    : L("Showing {0} connections. Failed sign-in attempts need administrator rights to view.", history.Entries.Count);
            }
            else
            {
                _historyNote.Text = history.Entries.Count == 1
                    ? L("Showing 1 event from the last 30 days.")
                    : L("Showing {0} events from the last 30 days.", history.Entries.Count);
            }
        }
    }
}
#endif
