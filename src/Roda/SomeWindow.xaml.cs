// Roda addition (new file, 16 Dec 2026, cards 3240A-3247B). Licensed under the Apache License 2.0. Desktop build only.
// The first SoMe window: a tab per service (19 Dec 2026, changing 3241A's one list), in it that service's accounts with their
// conversations on the left, messages with send on the right, a strip when the engine is not connected (3242A) and one for a
// closed history (3245A). It only draws SomeRoomModel (Roda.Common/Garrio), which holds the rules. Not in this slice: sending
// files, presence, typing.
// "Get Spoke-Garrio..." is a line under the greyed SoMe line of the Roda menu (3251A), not in this window.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ManagedShell.Common.Helpers;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Garrio;
using Roda.Common.Localization;
using Roda.Common.Updates;
using Roda.Machines;

namespace Roda
{
    public partial class SomeWindow : Window
    {
        private static SomeWindow _open;

        private readonly SomeRoomModel _model = SomeRoomHost.Model;
        private readonly TextBlock _banner = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) };
        private readonly StackPanel _tabs = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 0, 0, 8) };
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
        private (SomeRoomModel.Conversation Conversation, int Lines, int Failed, bool HistoryOpen) _drawn;
        private bool _sending;

        public static void ShowOne()
        {
            if (_open != null)
            {
                _open.Activate();
                return;
            }
            _open = new SomeWindow();
            _open.Closed += (s, e) => { _open._model.Changed -= _open.Redraw; _open._model.FileReady -= ShowInFolder; _open._model.Deselect(); _open = null; };
            _open.Show();
            _open.Activate();
        }

        private SomeWindow()
        {
            InitializeComponent();
            this.KeepInWorkArea();
            Title = Text("SoMe");
            SetResourceReference(ForegroundProperty, "MenuItemForeground");
            _send = Btn("Send", Send);
            _newChat = Btn("New chat", ShowContacts);
            _accounts = Btn("Accounts", ShowAccounts);
            _stop = Btn("Stop Garrio", () => SomeRoomHost.StopEngine());
            _historyButton = Btn("History key...", SomeRoomHost.OpenHistoryKeyWindow);
            Build();
            _model.Changed += Redraw;
            _model.FileReady += ShowInFolder;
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
            DockPanel.SetDock(_tabs, Dock.Top);
            root.Children.Add(_tabs);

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

            DrawTabs();
            DrawLeft();
            DrawMessages();
            int connected = _model.Accounts.Count(a => a.Connected),
                attention = _model.Accounts.Count(a => a.NeedsAttention) + _model.Prompts.Count;
            _status.Text = Text(attention > 0 ? $"{connected} connected   {attention} needs attention" : $"{connected} connected");
        }

        /// <summary>Shown from two services up. The buttons are kept while the services are the same, so that keyboard focus stays.</summary>
        private void DrawTabs()
        {
            var services = _model.Tabs;
            _tabs.Visibility = services.Count < 2 ? Visibility.Collapsed : Visibility.Visible;
            if (!services.SequenceEqual(_tabs.Children.OfType<RadioButton>().Select(b => (string)b.Tag)))
            {
                _tabs.Children.Clear();
                foreach (var id in services)
                {
                    var tab = new RadioButton { Style = (Style)FindResource("SomeTab"), Tag = id };
                    tab.Click += (s, e) => _model.ShowTab((string)tab.Tag);
                    _tabs.Children.Add(tab);
                }
            }
            foreach (var tab in _tabs.Children.OfType<RadioButton>())
            {
                var id = (string)tab.Tag;
                var content = new StackPanel { Orientation = Orientation.Horizontal };
                if (_model.AttentionIn(id)) content.Children.Add(Dot("RodaBarAmber", "Needs attention"));
                content.Children.Add(new TextBlock { Text = _model.ProtocolName(id), FontWeight = FontWeights.SemiBold });
                int unread = _model.UnreadIn(id);
                if (unread > 0) content.Children.Add(Badge(unread));
                tab.Content = content;
                tab.IsChecked = id == _model.Tab;
                System.Windows.Automation.AutomationProperties.SetName(tab,
                    _model.ProtocolName(id) + (unread > 0 ? ", " + unread : "") + (_model.AttentionIn(id) ? ", " + Text("Needs attention") : ""));
            }
        }

        private static System.Windows.Shapes.Ellipse Dot(string brush, string state)
        {
            var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = Text(state) };
            dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, brush);
            System.Windows.Automation.AutomationProperties.SetName(dot, (string)dot.ToolTip);
            return dot;
        }

        private static TextBlock Badge(int unread)
        {
            var badge = new TextBlock { Text = unread.ToString(), FontSize = 11, FontWeight = FontWeights.Bold, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            badge.SetResourceReference(TextBlock.ForegroundProperty, "RodaAccent");
            return badge;
        }

        private void DrawLeft()
        {
            _left.Children.Clear();
            if (_model.Accounts.Count == 0)
                _left.Children.Add(new TextBlock { Text = Text("No account yet. Use Accounts to add one."), TextWrapping = TextWrapping.Wrap });
            // A login question names no account, so it shows whatever the tab
            foreach (var p in _model.Prompts)
            {
                var prompt = p;
                _left.Children.Add(new TextBlock { Text = p.Title, TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DarkOrange });
                var answer = Btn("Answer...", () => AskPrompt(prompt));
                answer.HorizontalAlignment = HorizontalAlignment.Left;
                answer.Margin = new Thickness(0, 3, 0, 0);
                _left.Children.Add(answer);
            }
            foreach (var a in _model.Accounts.Where(a => a.Protocol == _model.Tab))
            {
                var head = new StackPanel { Margin = new Thickness(0, 8, 0, 2) };
                var row = new StackPanel { Orientation = Orientation.Horizontal };
                row.Children.Add(Dot(a.Connected ? "RodaBarProgressGood" : a.NeedsAttention ? "RodaBarAmber" : "RodaBarMuted",
                    a.Connected ? "Connected" : a.NeedsAttention ? "Needs attention" : "Not connected"));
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
                        var badge = Badge(c.Unread);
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
            var shown = (c, c?.Lines.Count ?? 0, c?.Lines.Count(l => l.Failed) ?? 0, _model.HistoryOpen);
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
                if (l.Text.Length > 0) box.Children.Add(text);
                foreach (var attachment in l.Attachments) box.Children.Add(AttachmentRow(attachment));
                _messages.Children.Add(box);
            }
            if (atEnd) _scroll.ScrollToEnd();
        }

        /// <summary>Nothing a sender names is ever run: a file on this PC is shown in its folder, a web address opens in the
        /// browser.</summary>
        private UIElement AttachmentRow(SomeRoomModel.Attachment a)
        {
            var row = new WrapPanel { Margin = new Thickness(2, 2, 2, 0) };
            row.Children.Add(new TextBlock
            {
                Text = Text("Attachment") + ": " + a.Name + (a.Size > 0 ? ", " + UpdateRules.SizeText(a.Size) : ""),
                TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0)
            });
            // A file the engine keeps is encrypted with the history: there is a copy to show only while that is open
            if (a.Stored && _model.HistoryOpen)
            {
                var conversation = _model.Selected;
                row.Children.Add(Btn("Show in folder", () => _model.OpenAttachment(conversation, a)));
            }
            else if (SomeRoomModel.LocalFile(a.Local) is string file && File.Exists(file))
                row.Children.Add(Btn("Show in folder", () => ShowInFolder(file)));
            else if (SomeRoomModel.WebLink(a.Remote) is string link)
            {
                var open = Btn("Open link", () => ShellHelper.StartProcess(link));
                open.ToolTip = link;
                row.Children.Add(open);
            }
            return row;
        }

        private static void ShowInFolder(string file) => ShellHelper.StartProcess("explorer.exe", $"/select,\"{file}\"");

        private void Send()
        {
            _sending = true;
            if (_model.SendText(_input.Text)) _input.Clear();
            _sending = false;
        }

        private void ShowContacts()
        {
            var menu = new ContextMenu();
            foreach (var a in _model.Accounts.Where(a => a.Connected && a.Protocol == _model.Tab))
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

        /// <summary>A login question other than the password: the protocol's own words and fields.</summary>
        private void AskPrompt(SomeRoomModel.Prompt prompt)
        {
            var dialog = Dialog(prompt.Title);
            dialog.Width = 400;
            var panel = new StackPanel { Margin = new Thickness(14) };
            if (prompt.Subtitle.Length > 0)
                panel.Children.Add(new TextBlock { Text = prompt.Subtitle, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
            var answers = new List<(SomeRoomModel.Field Field, FrameworkElement Box, Func<object> Read)>();
            foreach (var field in prompt.Fields)
            {
                if (field.Kind == "label")
                {
                    panel.Children.Add(new TextBlock { Text = field.Label, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
                    continue;
                }
                var (box, read) = Input(panel, field.Kind, field.Label, field.Value, field.Choices);
                answers.Add((field, box, read));
            }
            // Three buttons, longer in other languages: they wrap rather than lose their ends
            var buttons = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 6, 0, 0) };
            var ok = Btn("OK", () =>
            {
                var values = new Dictionary<string, object>();
                foreach (var (field, box, read) in answers)
                {
                    var value = read();
                    if (value == null || (field.Required && value is string s && s.Length == 0)) { box.Focus(); return; }
                    values[field.Key] = value;
                }
                _model.AnswerPrompt(prompt.Id, values);
            });
            ok.IsDefault = true;
            var later = Btn("Later", dialog.Close);
            later.IsCancel = true;
            buttons.Children.Add(ok);
            buttons.Children.Add(Btn("Cancel sign-in", () => _model.CancelPrompt(prompt.Id)));
            buttons.Children.Add(later);
            panel.Children.Add(buttons);
            // Answered, cancelled or closed by the protocol: the question is gone and so is the window
            void Watch() { if (!_model.Prompts.Any(p => p.Id == prompt.Id)) dialog.Close(); }
            _model.Changed += Watch;
            dialog.Closed += (s, e) => _model.Changed -= Watch;
            dialog.Content = panel;
            dialog.Loaded += (s, e) => answers.FirstOrDefault().Box?.Focus();
            dialog.ShowDialog();
        }

        /// <summary>One thing to fill in, for a login question or an account setting. Read gives a string, bool or int, and
        /// null when a number field does not hold a number.</summary>
        private (FrameworkElement Box, Func<object> Read) Input(Panel panel, string kind, string label, object value,
            List<(string Id, string Label)> choices)
        {
            var margin = new Thickness(0, 2, 0, 8);
            if (kind == "bool")
            {
                var check = new CheckBox { Content = Text(label), IsChecked = value is true, Margin = margin };
                check.SetResourceReference(ForegroundProperty, "MenuItemForeground");
                panel.Children.Add(check);
                return (check, () => check.IsChecked == true);
            }
            panel.Children.Add(new TextBlock { Text = Text(label), TextWrapping = TextWrapping.Wrap });
            FrameworkElement box;
            Func<object> read;
            if (kind == "choice")
            {
                var combo = new ComboBox { Margin = margin };
                foreach (var c in choices) combo.Items.Add(new ComboBoxItem { Content = c.Label, Tag = c.Id });
                combo.SelectedIndex = Math.Max(0, choices.FindIndex(c => c.Id == value as string));
                (box, read) = (combo, () => (combo.SelectedItem as ComboBoxItem)?.Tag as string);
            }
            else if (kind == "password")
            {
                var secret = new PasswordBox { Margin = margin, Padding = new Thickness(4) };
                (box, read) = (secret, () => secret.Password);
            }
            else
            {
                var text = new TextBox { Text = value?.ToString() ?? "", Margin = margin, Padding = new Thickness(4) };
                if (kind == "multiline") { text.AcceptsReturn = true; text.MinLines = 3; }
                (box, read) = (text, kind == "int" ? () => int.TryParse(text.Text.Trim(), out var n) ? n : (object)null : () => text.Text);
            }
            System.Windows.Automation.AutomationProperties.SetName(box, Text(label));
            panel.Children.Add(box);
            return (box, read);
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
                string how = a.Protocol == SomeRoomModel.Discord
                    ? "On your phone, open Discord, go to your settings and tap Scan QR Code. Point the camera at this code."
                    : "On your phone, open WhatsApp, then Linked devices, and tap Link a device. Point the camera at this code.";
                panel.Children.Add(new TextBlock { Text = Text(how), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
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
            // The service's own settings, the everyday ones first; only what is changed is sent
            var common = new StackPanel();
            var advanced = new StackPanel { Visibility = Visibility.Collapsed };
            var more = new CheckBox { Content = Text("Advanced settings"), Margin = new Thickness(0, 0, 0, 8) };
            more.SetResourceReference(ForegroundProperty, "MenuItemForeground");
            more.Click += (s, e) => advanced.Visibility = more.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
            var settings = new List<(SomeRoomModel.Setting Setting, FrameworkElement Box, Func<object> Read)>();
            void Settings()
            {
                common.Children.Clear();
                advanced.Children.Clear();
                settings.Clear();
                foreach (var one in _model.SettingsFor((service.SelectedItem as ComboBoxItem)?.Tag as string))
                {
                    var (box, read) = Input(one.Advanced ? advanced : common, one.Type, one.Label, one.Default, one.Choices);
                    settings.Add((one, box, read));
                }
                more.Visibility = advanced.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            void Labels()
            {
                var chosen = (service.SelectedItem as ComboBoxItem)?.Tag as string;
                bool phone = chosen == SomeRoomModel.WhatsApp;
                nameLabel.Text = Text(phone ? "Phone number, with country code" : "Name");
                // Both sign in by a code the phone scans
                bool code = phone || chosen == SomeRoomModel.Discord;
                passwordLabel.Visibility = password.Visibility = code ? Visibility.Collapsed : Visibility.Visible;
                if (code) password.Clear();
            }
            service.SelectionChanged += (s, e) => { Labels(); Settings(); };
            Labels();
            Settings();
            foreach (var a in _model.Accounts) panel.Children.Add(AccountRow(dialog, panel, a));
            panel.Children.Add(new TextBlock { Text = Text("Add account"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 6) });
            panel.Children.Add(new TextBlock { Text = Text("Service") });
            panel.Children.Add(service);
            panel.Children.Add(nameLabel);
            panel.Children.Add(name);
            panel.Children.Add(passwordLabel);
            panel.Children.Add(password);
            panel.Children.Add(common);
            panel.Children.Add(more);
            panel.Children.Add(advanced);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var add = Btn("Add", () => { });
            add.IsDefault = true;
            add.Click += (s, e) =>
            {
                if (service.SelectedItem == null || name.Text.Trim().Length == 0) return;
                var changed = new Dictionary<string, object>();
                foreach (var (setting, box, read) in settings)
                {
                    var value = read();
                    if (value == null) { box.Focus(); return; }
                    var unchanged = setting.Default ?? (setting.Type == "bool" ? false : (object)"");
                    if (!value.Equals(unchanged)) changed[setting.Key] = value;
                }
                if (_model.AddAccount((string)((ComboBoxItem)service.SelectedItem).Tag, name.Text.Trim(), password.Password, changed))
                    dialog.Close();
            };
            buttons.Children.Add(add);
            buttons.Children.Add(Btn("Cancel", dialog.Close));
            // A service can have many settings: they scroll above the buttons, and the dialog, which grows downwards, stays
            // within this window (Windows' work area does not always leave out Roda's bars)
            buttons.Margin = new Thickness(14, 8, 14, 14);
            var root = new DockPanel();
            DockPanel.SetDock(buttons, Dock.Bottom);
            root.Children.Add(buttons);
            root.Children.Add(new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            dialog.MaxHeight = ActualHeight;
            dialog.SizeChanged += (s, e) => dialog.Top = Math.Max(Top, Math.Min(dialog.Top, Top + ActualHeight - dialog.ActualHeight));
            dialog.Content = root;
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
