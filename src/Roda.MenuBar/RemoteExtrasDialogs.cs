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
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    /// <summary>2563A: proportional drawing of this PC's screens; clicking a screen toggles it in the selection.</summary>
    internal sealed class ScreenDrawingPicker : Border
    {
        private readonly Canvas _canvas = new Canvas { Width = 320, Height = 104 };
        private readonly HashSet<int> _selected = new HashSet<int>();
        private readonly List<(int index, int left, int top, int width, int height, bool primary)> _monitors;

        public ScreenDrawingPicker(IEnumerable<int> initialIndices)
        {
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
            BorderBrush = new SolidColorBrush(Color.FromArgb(0x80, 0x80, 0x80, 0x80));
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
                    FontSize = 13,
                    HorizontalAlignment = HorizontalAlignment.Center,
                });
                label.Children.Add(new TextBlock
                {
                    Text = $"{mon.width}×{mon.height}",
                    FontSize = 9.5,
                    Opacity = 0.8,
                    HorizontalAlignment = HorizontalAlignment.Center,
                });

                var btn = new Button
                {
                    Width = w,
                    Height = h,
                    Content = label,
                    Padding = new Thickness(2),
                    Background = picked
                        ? new SolidColorBrush(Color.FromRgb(0x3C, 0x5F, 0x86))
                        : new SolidColorBrush(Color.FromArgb(0x28, 0x80, 0x80, 0x80)),
                    BorderBrush = picked
                        ? new SolidColorBrush(Color.FromRgb(0x23, 0x3D, 0x59))
                        : new SolidColorBrush(Color.FromArgb(0x90, 0x80, 0x80, 0x80)),
                    BorderThickness = new Thickness(picked ? 2 : 1),
                };
                if (picked) btn.Foreground = Brushes.White;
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
}
#endif
