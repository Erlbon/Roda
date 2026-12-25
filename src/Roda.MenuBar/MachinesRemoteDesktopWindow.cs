// Roda addition (13 Dec 2026, roadmap 3aq, slice 2: 2934B, 2927A plus RDP, 2929D). Licensed under the Apache License 2.0,
// like the rest of this tree. "We need to quickly configure RDP inbound and outbound accesses from this menu."
// One window for both ways: connections to this PC (Windows' own Remote Desktop) and the defaults for connections
// from it. Changing Windows' setting asks for administrator rights once. Desktop build only.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using ManagedShell.Common.Logging;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    internal sealed class RemoteDesktopSetupWindow : Window
    {
        private static RemoteDesktopSetupWindow _open;

        private readonly MachinesStore _store;
        private RemoteDesktopState _loaded;

        private readonly TextBlock _inboundNote = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Margin = new Thickness(0, 0, 0, 6) };
        private readonly StackPanel _inbound = new StackPanel { IsEnabled = false };
        private readonly CheckBox _on = new CheckBox { Content = L("Let other computers connect to this PC with Remote Desktop") };
        private readonly TextBox _port = new TextBox { Width = 70 };
        private readonly ListBox _accounts = new ListBox { MinHeight = 56, MaxHeight = 110, Width = 300 };
        private readonly TextBox _newAccount = new TextBox { Width = 200 };
        private readonly CheckBox _domain = new CheckBox { Content = L("Domain networks") };
        private readonly CheckBox _private = new CheckBox { Content = L("Private networks") };
        private readonly CheckBox _public = new CheckBox { Content = L("Public networks") };
        private readonly ComboBox _scope = new ComboBox { Width = 340, Margin = new Thickness(0, 4, 0, 0), HorizontalAlignment = HorizontalAlignment.Left };
        private readonly TextBlock _anywhereWarning = new TextBlock
        {
            Text = L("Warning: allowing connections from anywhere lets any computer on those networks try to sign in."),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 440,
            Foreground = new SolidColorBrush(Color.FromRgb(0xB3, 0x62, 0x00)),
            Margin = new Thickness(0, 4, 0, 0),
            Visibility = Visibility.Collapsed,
        };
        private readonly TextBlock _nlaNote = new TextBlock
        {
            Text = L("Network Level Authentication (NLA) is always required."),
            TextWrapping = TextWrapping.Wrap,
            MaxWidth = 440,
            Opacity = 0.78,
            Margin = new Thickness(0, 6, 0, 0),
        };
        private readonly TextBlock _connected = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 440 };

        private readonly TextBox _user = new TextBox { Width = 200 };
        private readonly TextBox _domainName = new TextBox { Width = 200 };
        private readonly CheckBox _fullScreen = new CheckBox { Content = L("Full screen") };
        private readonly CheckBox _allMonitors = new CheckBox { Content = L("Use all monitors") };
        private readonly CheckBox _clipboard = new CheckBox { Content = L("Share the clipboard") };
        private readonly CheckBox _drives = new CheckBox { Content = L("Share my drives") };
        private readonly CheckBox _printers = new CheckBox { Content = L("Share my printers") };
        private readonly TextBlock _problem = new TextBlock { Visibility = Visibility.Collapsed, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap, MaxWidth = 440 };
        private readonly Button _apply = new Button { Content = L("Apply"), IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };

        public static void ShowFor(MachinesStore store)
        {
            if (_open != null) { _open.Activate(); return; }
            _open = new RemoteDesktopSetupWindow(store);
            _open.Closed += (s, e) => _open = null;
            _open.Show();
        }

        private RemoteDesktopSetupWindow(MachinesStore store)
        {
            _store = store;
            Title = L("Remote Desktop setup");
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = true;
            Topmost = true;

            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(Heading(L("Connections to this PC")));
            _inboundNote.Text = L("Reading Windows' settings...");
            panel.Children.Add(_inboundNote);

            var portRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 0) };
            portRow.Children.Add(new TextBlock { Text = L("Port"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) });
            AutomationProperties.SetName(_port, L("Port"));
            portRow.Children.Add(_port);
            _inbound.Children.Add(_on);
            _inbound.Children.Add(portRow);

            _inbound.Children.Add(new TextBlock { Text = L("Who may connect (administrators always may)"), Margin = new Thickness(0, 10, 0, 4) });
            var remove = new Button { Content = L("Remove"), Padding = new Thickness(8, 1, 8, 1), Margin = new Thickness(8, 0, 0, 0) };
            remove.Click += (s, e) => { if (_accounts.SelectedItem != null) _accounts.Items.Remove(_accounts.SelectedItem); };
            var accountRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 0) };
            var addAccount = new Button { Content = L("Add"), Padding = new Thickness(8, 1, 8, 1), Margin = new Thickness(8, 0, 0, 0) };
            addAccount.Click += (s, e) => AddAccount();
            AutomationProperties.SetName(_accounts, L("Who may connect (administrators always may)"));
            AutomationProperties.SetName(_newAccount, L("User name"));
            accountRow.Children.Add(_newAccount);
            accountRow.Children.Add(addAccount);
            accountRow.Children.Add(remove);
            _inbound.Children.Add(_accounts);
            _inbound.Children.Add(accountRow);

            _inbound.Children.Add(new TextBlock { Text = L("Which networks it listens on"), Margin = new Thickness(0, 10, 0, 4) });
            _inbound.Children.Add(_domain);
            _inbound.Children.Add(_private);
            _inbound.Children.Add(_public);

            // 2574A: restrict firewall to local network + Tailscale by default; warn on Anywhere; always require NLA
            _inbound.Children.Add(new TextBlock { Text = L("Who can reach this port"), Margin = new Thickness(0, 8, 0, 2) });
            _scope.Items.Add(L("Local network and Tailscale (recommended)"));
            _scope.Items.Add(L("Only through Tailscale (its addresses 100.64.0.0 to 100.127.255.255)"));
            _scope.Items.Add(L("Anywhere (not recommended)"));
            _scope.SelectedIndex = 0;
            _scope.SelectionChanged += (s, e) => UpdateScopeWarning();
            AutomationProperties.SetName(_scope, L("Who can reach this port"));
            _inbound.Children.Add(_scope);
            _inbound.Children.Add(_anywhereWarning);
            _inbound.Children.Add(_nlaNote);

            _inbound.Children.Add(new TextBlock { Text = L("Connected now"), Margin = new Thickness(0, 10, 0, 4) });
            var connRow = new StackPanel { Orientation = Orientation.Horizontal };
            _connected.VerticalAlignment = VerticalAlignment.Center;
            connRow.Children.Add(_connected);
            var historyBtn = new Button { Content = L("Connections into this PC..."), Margin = new Thickness(12, 0, 0, 0), Padding = new Thickness(8, 2, 8, 2) };
            historyBtn.Click += (s, e) => IncomingConnectionsWindow.ShowFor();
            connRow.Children.Add(historyBtn);
            _inbound.Children.Add(connRow);
            panel.Children.Add(_inbound);

            panel.Children.Add(new Separator { Margin = new Thickness(0, 12, 0, 8) });
            panel.Children.Add(Heading(L("Connections from this PC")));
            panel.Children.Add(new TextBlock
            {
                Text = L("Used by every Remote Desktop computer Roda opens itself. A computer that came from an .rdp file keeps that file's own settings."),
                TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Opacity = 0.75, Margin = new Thickness(0, 0, 0, 6),
            });
            var rows = new DialogRows();
            rows.Row(L("User name"), _user);
            rows.Row(L("Domain"), _domainName);
            panel.Children.Add(rows.Grid);
            panel.Children.Add(_fullScreen);
            panel.Children.Add(_allMonitors);
            panel.Children.Add(_clipboard);
            panel.Children.Add(_drives);
            panel.Children.Add(_printers);

            panel.Children.Add(_problem);
            _apply.Click += (s, e) => Apply();
            var cancel = new Button { Content = L("Cancel"), IsCancel = true, MinWidth = 80 };
            cancel.Click += (s, e) => Close();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(_apply);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, MaxHeight = SystemParameters.WorkArea.Height - 80 };

            var d = store.Data.RdpDefaults;
            _user.Text = d.User ?? "";
            _domainName.Text = d.Domain ?? "";
            _fullScreen.IsChecked = d.FullScreen;
            _allMonitors.IsChecked = d.AllMonitors;
            _clipboard.IsChecked = d.Clipboard;
            _drives.IsChecked = d.Drives;
            _printers.IsChecked = d.Printers;

            var read = System.Threading.Tasks.Task.Run(RemoteDesktopSetup.Read);
            read.ContinueWith(t =>
                Dispatcher.BeginInvoke(new Action(() => ShowState(t.Result))), System.Threading.Tasks.TaskContinuationOptions.OnlyOnRanToCompletion);
            read.ContinueWith(t =>
            {
                ShellLogger.Warning("Remote Desktop window: reading Windows' settings: " + t.Exception?.GetBaseException().Message);
                Dispatcher.BeginInvoke(new Action(() => _inboundNote.Text = L("Windows' settings could not be read.")));
            }, System.Threading.Tasks.TaskContinuationOptions.OnlyOnFaulted);
        }

        private static TextBlock Heading(string text) => new TextBlock { Text = text, FontWeight = FontWeights.Bold, FontSize = Roda.Common.RodaFonts.LargeSize, Margin = new Thickness(0, 0, 0, 6) };

        private void ShowState(RemoteDesktopState s)
        {
            _loaded = s;
            if (!s.CanHost)
            {
                _inboundNote.Text = s.IsHome
                    ? L("This edition of Windows (Home) cannot take Remote Desktop connections; it can only connect to other computers.")
                    : L("This Windows has no Remote Desktop settings.");
                return;
            }
            _inboundNote.Text = s.IsAdministrator
                ? L("Changes are made to Windows' own settings.")
                : L("Changes are made to Windows' own settings; Windows asks for administrator rights once when you apply them.");
            _on.IsChecked = s.On;
            _port.Text = s.Port.ToString();
            foreach (var a in s.Accounts) _accounts.Items.Add(a);
            _domain.IsChecked = s.Domain;
            _private.IsChecked = s.Private;
            _public.IsChecked = s.Public;
            _scope.SelectedIndex = s.TailnetOnly ? 1 : (s.LocalAndTailnet || !s.On) ? 0 : 2;
            UpdateScopeWarning();
            if (s.On && !s.NlaRequired)
                _nlaNote.Text = L("Network Level Authentication (NLA) is currently off in Windows and will be turned on when you click Apply.");
            _connected.Text = s.Connected.Count == 0 ? L("Nobody") : string.Join(", ", s.Connected);
            _inbound.IsEnabled = true;
        }

        private void UpdateScopeWarning() =>
            _anywhereWarning.Visibility = _scope.SelectedIndex == 2 ? Visibility.Visible : Visibility.Collapsed;

        private void Problem(string text)
        {
            _problem.Text = text;
            _problem.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void AddAccount()
        {
            string name = _newAccount.Text.Trim();
            if (name.Length == 0) return;
            if (!RemoteDesktopSetup.ValidAccount(name)) { Problem(L("That is not an account name Roda can give to Windows.")); return; }
            Problem(null);
            if (!_accounts.Items.Cast<string>().Contains(name, StringComparer.OrdinalIgnoreCase)) _accounts.Items.Add(name);
            _newAccount.Text = "";
        }

        private void Apply()
        {
            Problem(null);
            if (!TryInbound(out var change)) return;

            _store.Update(d => d.RdpDefaults = new RdpDefaults
            {
                Set = true,
                User = string.IsNullOrWhiteSpace(_user.Text) ? null : _user.Text.Trim(),
                Domain = string.IsNullOrWhiteSpace(_domainName.Text) ? null : _domainName.Text.Trim(),
                FullScreen = _fullScreen.IsChecked == true,
                AllMonitors = _allMonitors.IsChecked == true,
                Clipboard = _clipboard.IsChecked == true,
                Drives = _drives.IsChecked == true,
                Printers = _printers.IsChecked == true,
            });
            if (change == null) { Close(); return; }

            _apply.IsEnabled = false;
            System.Threading.Tasks.Task.Run(() => RemoteDesktopSetup.Apply(change)).ContinueWith(t =>
                Dispatcher.BeginInvoke(new Action(() =>
                {
                    if (t.Status == System.Threading.Tasks.TaskStatus.RanToCompletion && t.Result)
                    {
                        MachinesMenu.Service.Refresh();
                        Close();
                        return;
                    }
                    Problem(L("Windows' settings were not changed: the administrator box was cancelled, or Windows refused."));
                    _apply.IsEnabled = true;
                })));
        }

        /// <summary>False when a field is wrong (the problem is shown). <paramref name="change"/> is what differs from what
        /// Windows has now, or null when nothing does.</summary>
        private bool TryInbound(out RemoteDesktopChange change)
        {
            change = null;
            if (_loaded == null || !_loaded.CanHost) return true;
            if (!int.TryParse(_port.Text, out int port) || port < 1 || port > 65535)
            {
                Problem(L("The port is a number from 1 to 65535."));
                return false;
            }
            var now = _accounts.Items.Cast<string>().ToList();
            var wanted = new RemoteDesktopChange
            {
                On = _on.IsChecked == true,
                OldPort = _loaded.Port,
                Port = port,
                AddAccounts = now.Except(_loaded.Accounts, StringComparer.OrdinalIgnoreCase).ToList(),
                RemoveAccounts = _loaded.Accounts.Except(now, StringComparer.OrdinalIgnoreCase).ToList(),
                Domain = _domain.IsChecked == true,
                Private = _private.IsChecked == true,
                Public = _public.IsChecked == true,
                TailnetOnly = _scope.SelectedIndex == 1,
                LocalAndTailnet = _scope.SelectedIndex == 0,
            };
            if (wanted.On && !wanted.Domain && !wanted.Private && !wanted.Public)
            {
                Problem(L("Pick at least one kind of network."));
                return false;
            }
            bool same = wanted.On == _loaded.On && wanted.Port == _loaded.Port && wanted.AddAccounts.Count == 0 && wanted.RemoveAccounts.Count == 0 &&
                        (!wanted.On || (_loaded.NlaRequired && wanted.Domain == _loaded.Domain && wanted.Private == _loaded.Private && wanted.Public == _loaded.Public && wanted.TailnetOnly == _loaded.TailnetOnly && wanted.LocalAndTailnet == _loaded.LocalAndTailnet));
            change = same ? null : wanted;
            return true;
        }
    }
}
#endif
