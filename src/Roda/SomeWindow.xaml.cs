// Roda addition (new file, 16 Dec 2026, cards 3240A-3247B). Licensed under the Apache License 2.0. Desktop build only.
// The first SoMe window: accounts with their conversations on the left (3241A), messages with send on the right, a strip when
// the engine is not connected (3242A) and one for a closed history (3245A). It only draws SomeRoomModel (Roda.Common/Garrio),
// which holds the rules. Not in this slice: files, presence, typing, other login screens (2FA codes, request forms).
// "Get Spoke-Garrio..." is a line under the greyed SoMe line of the Roda menu (3251A), not in this window.

using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Garrio;
using Roda.Common.Localization;
using Roda.Machines;

namespace Roda
{
    public partial class SomeWindow : Window
    {
        private static SomeWindow _open;

        private readonly SomeRoomModel _model = SomeRoomHost.Model;
        private readonly TextBlock _banner = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        private readonly StackPanel _left = new StackPanel();
        private readonly StackPanel _messages = new StackPanel();
        private readonly ScrollViewer _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly TextBlock _title = new TextBlock { FontWeight = FontWeights.Bold, FontSize = 16, Margin = new Thickness(0, 0, 0, 6) };
        private readonly DockPanel _historyStrip = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        private readonly TextBlock _historyText = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _historyButton;
        private readonly TextBox _input = new TextBox { Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center };
        private readonly Button _send;
        private readonly Button _newChat;
        private readonly Button _accounts;
        private readonly Button _stop;
        private readonly TextBlock _status = new TextBlock { Margin = new Thickness(0, 8, 0, 0) };
        private (SomeRoomModel.Conversation Conversation, int Lines, int Failed) _drawn;
        private bool _sending;

        public static void ShowOne()
        {
            if (_open != null)
            {
                _open.Activate();
                return;
            }
            _open = new SomeWindow();
            _open.Closed += (s, e) => { _open._model.Changed -= _open.Redraw; _open._model.Deselect(); _open = null; };
            _open.Show();
            _open.Activate();
        }

        private SomeWindow()
        {
            InitializeComponent();
            Title = Text("SoMe");
            SetResourceReference(ForegroundProperty, "MenuItemForeground");
            _send = Btn("Send", Send);
            _newChat = Btn("New chat", ShowContacts);
            _accounts = Btn("Accounts", ShowAccounts);
            _stop = Btn("Stop Garrio", () => SomeRoomHost.StopEngine());
            _historyButton = Btn("History key...", SomeRoomHost.OpenHistoryKeyWindow);
            Build();
            _model.Changed += Redraw;
            Redraw();
        }

        private static string Text(string english) => AutoTranslate.Text(english);

        private Button Btn(string english, Action click)
        {
            var b = new Button { Content = Text(english), Style = (Style)FindResource("RodaButtonStyle"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 3, 10, 3) };
            b.Click += (s, e) => click();
            return b;
        }

        private void Build()
        {
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var close = Btn("Close", Close);
            DockPanel.SetDock(close, Dock.Right);
            head.Children.Add(close);
            DockPanel.SetDock(_stop, Dock.Right);
            head.Children.Add(_stop);
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            left.Children.Add(new TextBlock { Text = Text("SoMe"), FontWeight = FontWeights.Bold, FontSize = 20, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
            left.Children.Add(_newChat);
            left.Children.Add(_accounts);
            head.Children.Add(left);
            DockPanel.SetDock(head, Dock.Top);
            root.Children.Add(head);

            _banner.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
            DockPanel.SetDock(_banner, Dock.Top);
            root.Children.Add(_banner);

            DockPanel.SetDock(_status, Dock.Bottom);
            _status.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            root.Children.Add(_status);

            var side = new ScrollViewer { Width = 240, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _left, Margin = new Thickness(0, 0, 12, 0) };
            DockPanel.SetDock(side, Dock.Left);
            root.Children.Add(side);

            var compose = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            DockPanel.SetDock(_send, Dock.Right);
            _send.Margin = new Thickness(6, 0, 0, 0);
            compose.Children.Add(_send);
            _input.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Send(); } };
            compose.Children.Add(_input);
            DockPanel.SetDock(compose, Dock.Bottom);
            root.Children.Add(compose);

            DockPanel.SetDock(_historyButton, Dock.Right);
            _historyStrip.Children.Add(_historyButton);
            _historyStrip.Children.Add(_historyText);
            DockPanel.SetDock(_title, Dock.Top);
            root.Children.Add(_title);
            DockPanel.SetDock(_historyStrip, Dock.Top);
            root.Children.Add(_historyStrip);

            _scroll.Content = _messages;
            root.Children.Add(_scroll);
        }

        private void Redraw()
        {
            _banner.Text = _model.Banner ?? "";
            _banner.Visibility = _model.Banner == null ? Visibility.Collapsed : Visibility.Visible;
            bool on = _model.Available;
            _newChat.IsEnabled = on;
            _accounts.IsEnabled = on;
            _stop.IsEnabled = on;
            _send.IsEnabled = on && _model.Selected != null;
            _input.IsEnabled = on && _model.Selected != null;

            var strip = _model.HistoryStrip;
            _historyStrip.Visibility = strip == null || _model.Selected == null ? Visibility.Collapsed : Visibility.Visible;
            _historyText.Text = strip == null ? "" : Text(strip);
            _historyText.SetResourceReference(TextBlock.ForegroundProperty, _model.HistoryNeedsKey ? "RodaBarAmber" : "RodaMuted");
            _historyButton.Visibility = _model.HistoryNeedsKey ? Visibility.Visible : Visibility.Collapsed;

            DrawLeft();
            DrawMessages();
            int connected = _model.Accounts.Count(a => a.Connected), attention = _model.Accounts.Count(a => a.NeedsAttention);
            _status.Text = Text(attention > 0 ? $"{connected} connected   {attention} needs attention" : $"{connected} connected");
        }

        private void DrawLeft()
        {
            _left.Children.Clear();
            if (_model.Accounts.Count == 0)
                _left.Children.Add(new TextBlock { Text = Text("No account yet. Use Accounts to add one."), TextWrapping = TextWrapping.Wrap });
            foreach (var a in _model.Accounts)
            {
                var head = new StackPanel { Margin = new Thickness(0, 8, 0, 2) };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0), ToolTip = Text(a.Connected ? "Connected" : a.NeedsAttention ? "Needs attention" : "Not connected") };
                dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, a.Connected ? "RodaBarProgressGood" : a.NeedsAttention ? "RodaBarAmber" : "RodaBarMuted");
                System.Windows.Automation.AutomationProperties.SetName(dot, (string)dot.ToolTip);
                row.Children.Add(dot);
                row.Children.Add(new TextBlock { Text = (a.Protocol.Length > 0 ? _model.ProtocolName(a.Protocol) + ", " : "") + a.Title, FontWeight = FontWeights.SemiBold });
                head.Children.Add(row);
                if (a.NeedsAttention)
                {
                    var account = a;
                    var why = a.NeedsPassword ? Text(a.PasswordRejected ? "The password was not accepted." : "Needs its password.")
                        : a.LinkQr != null ? Text("Waiting to be linked to your phone.") : a.Error;
                    head.Children.Add(new TextBlock { Text = why, TextWrapping = TextWrapping.Wrap, FontSize = 11, Foreground = Brushes.DarkOrange });
                    var fix = a.NeedsPassword ? Btn("Password...", () => AskPassword(account))
                        : a.LinkQr != null ? Btn("Show code...", () => ShowLinkCode(account))
                        : Btn("Try again", () => _model.Retry(account.Id));
                    fix.HorizontalAlignment = HorizontalAlignment.Left;
                    fix.Margin = new Thickness(0, 3, 0, 0);
                    head.Children.Add(fix);
                }
                _left.Children.Add(head);
                foreach (var c in _model.Conversations.Where(c => c.AccountId == a.Id))
                {
                    var conv = c;
                    var line = new DockPanel { Margin = new Thickness(10, 1, 0, 1), Background = Brushes.Transparent, Cursor = Cursors.Hand };
                    if (c.Unread > 0)
                    {
                        var badge = new TextBlock { Text = c.Unread.ToString(), FontSize = 11, FontWeight = FontWeights.Bold, Margin = new Thickness(6, 0, 0, 0) };
                        badge.SetResourceReference(TextBlock.ForegroundProperty, "RodaAccent");
                        DockPanel.SetDock(badge, Dock.Right);
                        line.Children.Add(badge);
                    }
                    var name = new TextBlock { Text = c.Title, TextTrimming = TextTrimming.CharacterEllipsis, FontWeight = c == _model.Selected ? FontWeights.Bold : FontWeights.Normal };
                    line.Children.Add(name);
                    line.MouseLeftButtonUp += (s, e) => _model.Select(conv);
                    line.Focusable = true;
                    line.KeyDown += (s, e) =>
                    {
                        if (e.Key != Key.Enter && e.Key != Key.Space) return;
                        e.Handled = true;
                        _model.Select(conv);
                    };
                    System.Windows.Automation.AutomationProperties.SetName(line, c.Title);
                    _left.Children.Add(line);
                }
            }
        }

        private void DrawMessages()
        {
            var c = _model.Selected;
            _title.Text = c == null ? Text("Pick a conversation, or start one with New chat.") : c.Title;
            var shown = (c, c?.Lines.Count ?? 0, c?.Lines.Count(l => l.Failed) ?? 0);
            if (shown == _drawn) return;
            bool atEnd = _sending || c != _drawn.Conversation || _scroll.VerticalOffset >= _scroll.ScrollableHeight - 1;
            _drawn = shown;
            _messages.Children.Clear();
            if (c == null) return;
            foreach (var l in c.Lines.Skip(Math.Max(0, c.Lines.Count - 200)))
            {
                var who = new TextBlock { Text = l.From + "  " + l.Time.ToString("HH:mm") + (l.Failed ? "  " + Text("not sent") : ""), FontSize = 11, Margin = new Thickness(2, 6, 2, 0) };
                who.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                var text = new TextBlock { Text = l.Text, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(2, 0, 2, 0) };
                if (l.Failed) text.Foreground = Brushes.DarkOrange;
                var box = new StackPanel { HorizontalAlignment = l.Own ? HorizontalAlignment.Right : HorizontalAlignment.Left, MaxWidth = 520 };
                box.Children.Add(who);
                box.Children.Add(text);
                _messages.Children.Add(box);
            }
            if (atEnd) _scroll.ScrollToEnd();
        }

        private void Send()
        {
            _sending = true;
            if (_model.SendText(_input.Text)) _input.Clear();
            _sending = false;
        }

        private void ShowContacts()
        {
            var menu = new ContextMenu();
            foreach (var a in _model.Accounts.Where(a => a.Connected))
                foreach (var contact in a.Contacts)
                {
                    var account = a;
                    var item = new MenuItem { Header = contact.Name + "  (" + a.Title + ")" };
                    item.Click += (s, e) => _model.OpenChat(account.Id, contact.Id);
                    menu.Items.Add(item);
                }
            if (menu.Items.Count == 0) menu.Items.Add(new MenuItem { Header = Text("No contacts yet"), IsEnabled = false });
            menu.PlacementTarget = _newChat;
            menu.IsOpen = true;
        }

        private Window Dialog(string title)
        {
            var dialog = new Window { Title = title, Owner = this, Width = 340, SizeToContent = SizeToContent.Height, WindowStartupLocation = WindowStartupLocation.CenterOwner, ResizeMode = ResizeMode.NoResize };
            dialog.SetResourceReference(Window.BackgroundProperty, "MenuBackgroundGradient");
            dialog.SetResourceReference(Window.ForegroundProperty, "MenuItemForeground");
            return dialog;
        }

        private void AskPassword(SomeRoomModel.Account a)
        {
            var dialog = Dialog(Text($"Password for {a.Title}"));
            var panel = new StackPanel { Margin = new Thickness(14) };
            var password = new PasswordBox { Margin = new Thickness(0, 2, 0, 8), Padding = new Thickness(4) };
            System.Windows.Automation.AutomationProperties.SetName(password, Text("Password"));
            panel.Children.Add(new TextBlock { Text = Text("Password") });
            panel.Children.Add(password);
            var kept = new TextBlock { Text = Text("Kept in Windows Credential Manager."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
            kept.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            panel.Children.Add(kept);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var ok = Btn("OK", () => { if (password.Password.Length > 0 && _model.SetPassword(a.Id, password.Password)) dialog.Close(); });
            ok.IsDefault = true;
            var cancel = Btn("Cancel", dialog.Close);
            cancel.IsCancel = true;
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            dialog.Content = panel;
            dialog.Loaded += (s, e) => password.Focus();
            dialog.ShowDialog();
        }

        private void ShowLinkCode(SomeRoomModel.Account a)
        {
            var dialog = Dialog(Text("Link to your phone"));
            var panel = new StackPanel { Margin = new Thickness(14) };
            (string Qr, int State, string Error) shown = default;
            void Draw()
            {
                if (a.Connected || !_model.Accounts.Contains(a)) { dialog.Close(); return; }
                if (shown == (a.LinkQr, a.State, a.Error)) return;
                shown = (a.LinkQr, a.State, a.Error);
                panel.Children.Clear();
                panel.Children.Add(new TextBlock { Text = Text("On your phone, open WhatsApp, then Linked devices, and tap Link a device. Point the camera at this code."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
                if (a.LinkQr != null)
                {
                    panel.Children.Add(new Border { Background = Brushes.White, Width = 240, Height = 240, Child = AppBarPanel.QrPicture(PhonePairing.Modules(a.LinkQr)) });
                    panel.Children.Add(new CreditLine { Credit = "QRCoder", HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 4, 0, 8) });
                    if (a.LinkCode.Length > 0)
                        panel.Children.Add(new TextBlock { Text = Text($"Or tap Link with phone number instead and type: {a.LinkCode}"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
                }
                else
                    panel.Children.Add(new TextBlock { Text = a.State == 0 && a.Error.Length > 0 ? a.Error : Text("Waiting for a code..."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
                buttons.Children.Add(Btn("New code", () => _model.NewCode(a.Id)));
                var close = Btn("Close", dialog.Close);
                close.IsCancel = true;
                buttons.Children.Add(close);
                panel.Children.Add(buttons);
            }
            _model.Changed += Draw;
            dialog.Closed += (s, e) => _model.Changed -= Draw;
            dialog.Content = panel;
            Draw();
            dialog.ShowDialog();
        }

        private void ShowAccounts()
        {
            var dialog = Dialog(Text("Accounts"));
            var panel = new StackPanel { Margin = new Thickness(14) };
            var service = new ComboBox { Margin = new Thickness(0, 2, 0, 8) };
            foreach (var p in _model.Protocols) service.Items.Add(new ComboBoxItem { Content = p.Name, Tag = p.Id });
            service.SelectedIndex = service.Items.Count > 0 ? 0 : -1;
            var name = new TextBox { Margin = new Thickness(0, 2, 0, 8), Padding = new Thickness(4) };
            var password = new PasswordBox { Margin = new Thickness(0, 2, 0, 8), Padding = new Thickness(4) };
            System.Windows.Automation.AutomationProperties.SetName(password, Text("Password (only if the service uses one)"));
            var nameLabel = new TextBlock();
            var passwordLabel = new TextBlock { Text = Text("Password (only if the service uses one)") };
            void Labels()
            {
                bool phone = (service.SelectedItem as ComboBoxItem)?.Tag as string == SomeRoomModel.WhatsApp;
                nameLabel.Text = Text(phone ? "Phone number, with country code" : "Name");
                passwordLabel.Visibility = password.Visibility = phone ? Visibility.Collapsed : Visibility.Visible;
                if (phone) password.Clear();
            }
            service.SelectionChanged += (s, e) => Labels();
            Labels();
            foreach (var a in _model.Accounts) panel.Children.Add(AccountRow(dialog, panel, a));
            panel.Children.Add(new TextBlock { Text = Text("Add account"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 6) });
            panel.Children.Add(new TextBlock { Text = Text("Service") });
            panel.Children.Add(service);
            panel.Children.Add(nameLabel);
            panel.Children.Add(name);
            panel.Children.Add(passwordLabel);
            panel.Children.Add(password);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var add = Btn("Add", () => { });
            add.IsDefault = true;
            add.Click += (s, e) =>
            {
                if (service.SelectedItem == null || name.Text.Trim().Length == 0) return;
                if (_model.AddAccount((string)((ComboBoxItem)service.SelectedItem).Tag, name.Text.Trim(), password.Password))
                    dialog.Close();
            };
            buttons.Children.Add(add);
            buttons.Children.Add(Btn("Cancel", dialog.Close));
            panel.Children.Add(buttons);
            dialog.Content = panel;
            dialog.ShowDialog();
        }

        private UIElement AccountRow(Window dialog, Panel rows, SomeRoomModel.Account a)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var remove = Btn("Remove...", () => { });
            remove.Margin = new Thickness(6, 0, 0, 0);
            remove.Click += (s, e) => RodaMessage.ShowOkCancel(dialog,
                Text("Roda stops using this account. Your saved chats stay on this PC."),
                Text($"Remove {a.Title}?"), RodaMessageImage.Warning, Text("Remove"), Text("Cancel"),
                result => { if (result == true && _model.RemoveAccount(a.Id)) rows.Children.Remove(row); });
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);
            row.Children.Add(new TextBlock { Text = _model.ProtocolName(a.Protocol) + ", " + a.Title, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            return row;
        }

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                Close();
            }
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
            {
                try { DragMove(); } catch (InvalidOperationException) { }
            }
        }
    }
}
