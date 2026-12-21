// Roda addition (new file, 16 Dec 2026, cards 3240A-3247B). Licensed under the Apache License 2.0. Desktop build only.
// The first SoMe window: a tab per service (19 Dec 2026, changing 3241A's one list), in it that service's accounts with their
// conversations on the left, messages with send on the right, a strip when the engine is not connected (3242A) and one for a
// closed history (3245A). It only draws SomeRoomModel (Roda.Common/Garrio), which holds the rules. On WhatsApp also: files,
// replies, read marks, online and typing, pictures, groups and signing out (cards 3940-3949, 21 Dec 2026).
// "Get Spoke-Garrio..." is a line under the greyed SoMe line of the Roda menu (3251A), not in this window.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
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
        private readonly TextBlock _title = new TextBlock { FontWeight = FontWeights.Bold, FontSize = 16, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock _under = new TextBlock { FontSize = 11, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly ContentControl _face = new ContentControl { Focusable = false, Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _members;
        private readonly ScrollViewer _column = new ScrollViewer { Width = 190, Margin = new Thickness(12, 0, 0, 0), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly StackPanel _waiting = new StackPanel();
        private readonly Button _attach;
        private readonly DispatcherTimer _typedPause = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        // What waits to be sent belongs to the chat that is open: it is dropped when another is opened
        private readonly List<(string Path, SomeRoomModel.FileKind Kind, long Size)> _files = new List<(string, SomeRoomModel.FileKind, long)>();
        private SomeRoomModel.Line _replyTo;
        private SomeRoomModel.Conversation _draftFor;
        private bool _membersOpen;
        private readonly Dictionary<string, ImageSource> _images = new Dictionary<string, ImageSource>();
        private readonly Dictionary<SomeRoomModel.Line, TextBox> _texts = new Dictionary<SomeRoomModel.Line, TextBox>();
        private Action<string> _whenReady;   // what to do with the copy of a stored file the engine was asked for
        private readonly DockPanel _historyStrip = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        private readonly TextBlock _historyText = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _historyButton;
        private readonly TextBox _input = new TextBox { Padding = new Thickness(6, 4, 6, 4), VerticalContentAlignment = VerticalAlignment.Center };
        private readonly Button _send;
        private readonly TextBox _search = new TextBox { Padding = new Thickness(9, 2, 9, 2), FontSize = 14 };
        private int _keptTouches;   // the model's Touches when the activity file was last written
        private readonly Button _accounts;
        private readonly Button _stop;
        private Button _maximise;
        private Rect? _restore;   // where the window was before it was maximised
        private readonly TextBlock _status = new TextBlock { Margin = new Thickness(0, 8, 0, 0) };
        private (SomeRoomModel.Conversation Conversation, int Revision, bool HistoryOpen) _drawn;
        private bool _sending;
        private bool _redrawWaits;
        private readonly HashSet<string> _codeShown = new HashSet<string>();

        public static void ShowOne()
        {
            if (_open != null)
            {
                _open.Activate();
                return;
            }
            _open = new SomeWindow();
            _open.Closed += (s, e) => { _open.Leave(); _open = null; };
            _open.Show();
            _open.Activate();
        }

        private SomeWindow()
        {
            InitializeComponent();
            ButtonLook.Use(this);
            this.KeepInWorkArea();
            Title = "Garrio";   // the room is SoMe; what lives in this window is Garrio
            SetResourceReference(ForegroundProperty, "MenuItemForeground");
            _send = Btn("Send", Send);
            _accounts = Btn("Accounts", ShowAccounts);
            _stop = Btn("Stop Garrio", () => SomeRoomHost.StopEngine());
            _historyButton = Btn("History key...", SomeRoomHost.OpenHistoryKeyWindow);
            _members = Btn("Members", () => { _membersOpen = !_membersOpen; Redraw(); });
            _attach = new Button { Style = (Style)FindResource("SomeFlat"), Content = IconSets.Icon(IconSets.Attach), ToolTip = Text("Send a file") };
            _attach.Click += (s, e) => PickFiles();
            System.Windows.Automation.AutomationProperties.SetName(_attach, Text("Send a file"));
            DropPastedPictures();
            Build();
            ReadActivity();
            _model.Changed += QueueRedraw;
            _model.FileReady += OnFileReady;
            _model.Failed += ShowFailure;
            Activated += (s, e) => _model.SetFront(true);
            // A window of SoMe's own is still SoMe: only another window taking over ends "online"
            Deactivated += (s, e) => Dispatcher.BeginInvoke(new Action(() =>
                _model.SetFront(IsActive || OwnedWindows.OfType<Window>().Any(w => w.IsActive))));
            SystemEvents.SessionSwitch += OnSessionSwitch;
            Redraw();
        }

        private void Leave()
        {
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            _typedPause.Stop();
            _model.Changed -= QueueRedraw;
            _model.FileReady -= OnFileReady;
            _model.Failed -= ShowFailure;
            _model.SetFront(false);
            _model.Deselect();
            KeepActivity();
        }

        // A locked PC is not SoMe in front, though the window keeps its focus
        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason != SessionSwitchReason.SessionLock && e.Reason != SessionSwitchReason.SessionUnlock) return;
            Dispatcher.BeginInvoke(new Action(() => _model.SetFront(e.Reason == SessionSwitchReason.SessionUnlock && IsActive)));
        }

        private void ShowFailure(string command, string why) => RodaMessage.Show(why,
            Text(command == "join" ? "Could not join the group" : "Could not sign out"), RodaMessageImage.Warning);

        private static string Text(string english) => AutoTranslate.Text(english);

        private Button Btn(string english, Action click)
        {
            var b = new Button { Content = Text(english), Style = (Style)FindResource("RodaButtonStyle"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(11, 1, 11, 2), FontSize = 13, MinWidth = 0, MinHeight = 27 };
            b.Click += (s, e) => click();
            return b;
        }

        private Button Small(string english, Action click)
        {
            var b = Btn(english, click);
            b.MinWidth = 0;
            b.MinHeight = 0;
            b.Margin = new Thickness(0);
            b.Padding = new Thickness(6, 0, 6, 1);
            b.FontSize = 11;
            return b;
        }

        private static TextBlock Muted(string text, double size = 11)
        {
            var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
            if (size <= Roda.Common.RodaFonts.SmallMax) block.FontFamily = Roda.Common.RodaFonts.Small;
            block.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            return block;
        }

        private void Build()
        {
            var head = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var close = Btn("Close", Close);
            DockPanel.SetDock(close, Dock.Right);
            head.Children.Add(close);
            _maximise = Btn("Maximise", ToggleMaximise);
            DockPanel.SetDock(_maximise, Dock.Right);
            head.Children.Add(_maximise);
            DockPanel.SetDock(_stop, Dock.Right);
            head.Children.Add(_stop);
            var left = new StackPanel { Orientation = Orientation.Horizontal };
            left.Children.Add(new TextBlock { Text = "Garrio", FontWeight = FontWeights.Bold, FontSize = 20, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 14, 0) });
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

            _search.Style = (Style)FindResource("RodaTextBox");
            _search.MinHeight = 0;
            var hint = Muted(Text("Search"), 14);
            hint.IsHitTestVisible = false;
            hint.Margin = new Thickness(11, 0, 0, 0);
            hint.VerticalAlignment = VerticalAlignment.Center;
            System.Windows.Automation.AutomationProperties.SetName(_search, Text("Search"));
            _search.TextChanged += (s, e) =>
            {
                hint.Visibility = _search.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                DrawLeft();
            };
            // Enter opens the first match
            _search.KeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter || _search.Text.Length == 0 || _first == null) return;
                e.Handled = true;
                _first();
                _search.Clear();
                _input.Focus();
            };
            var box = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            box.Children.Add(_search);
            box.Children.Add(hint);
            var side = new DockPanel { Width = 240, Margin = new Thickness(0, 0, 14, 0) };
            DockPanel.SetDock(box, Dock.Top);
            side.Children.Add(box);
            side.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _left });
            DockPanel.SetDock(side, Dock.Left);
            root.Children.Add(side);

            DockPanel.SetDock(_column, Dock.Right);
            root.Children.Add(_column);

            var compose = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            DockPanel.SetDock(_send, Dock.Right);
            _send.Margin = new Thickness(6, 0, 0, 0);
            compose.Children.Add(_send);
            _input.KeyDown += (s, e) => { if (e.Key == Key.Enter) { e.Handled = true; Send(); } };
            _input.TextChanged += (s, e) =>
            {
                _typedPause.Stop();
                if (_input.Text.Length > 0) _typedPause.Start();
                _model.Typed(_input.Text.Length > 0);
            };
            _typedPause.Tick += (s, e) => { _typedPause.Stop(); _model.Typed(false); };
            CommandManager.AddPreviewCanExecuteHandler(_input, (s, e) =>
            {
                if (e.Command != ApplicationCommands.Paste || !_attach.IsVisible || !ClipboardHoldsFiles()) return;
                e.CanExecute = true;
                e.Handled = true;
            });
            CommandManager.AddPreviewExecutedHandler(_input, (s, e) =>
            {
                if (e.Command == ApplicationCommands.Paste && _attach.IsVisible && PasteFiles()) e.Handled = true;
            });
            // 3940B: the paperclip sits inside the field
            _attach.HorizontalAlignment = HorizontalAlignment.Right;
            _attach.VerticalAlignment = VerticalAlignment.Center;
            _attach.Margin = new Thickness(0, 0, 3, 0);
            _attach.SetBinding(ForegroundProperty, new Binding(nameof(Foreground)) { Source = _input });
            var write = Muted(Text("Write a message"), 14);
            write.IsHitTestVisible = false;
            write.Margin = new Thickness(11, 0, 0, 0);
            write.VerticalAlignment = VerticalAlignment.Center;
            _input.TextChanged += (s, e) => write.Visibility = _input.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            _input.FontSize = 14;
            var field = new Grid();
            field.Children.Add(_input);
            field.Children.Add(write);
            field.Children.Add(_attach);
            compose.Children.Add(field);
            DockPanel.SetDock(compose, Dock.Bottom);
            root.Children.Add(compose);
            DockPanel.SetDock(_waiting, Dock.Bottom);
            root.Children.Add(_waiting);

            AllowDrop = true;
            PreviewDragOver += (s, e) => DragFiles(e, false);
            PreviewDrop += (s, e) => DragFiles(e, true);

            DockPanel.SetDock(_historyButton, Dock.Right);
            _historyStrip.Children.Add(_historyButton);
            _historyStrip.Children.Add(_historyText);
            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            DockPanel.SetDock(_members, Dock.Right);
            _members.Margin = new Thickness(6, 0, 0, 0);
            header.Children.Add(_members);
            DockPanel.SetDock(_face, Dock.Left);
            header.Children.Add(_face);
            var named = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            named.Children.Add(_title);
            named.Children.Add(_under);
            header.Children.Add(named);
            DockPanel.SetDock(header, Dock.Top);
            root.Children.Add(header);
            DockPanel.SetDock(_historyStrip, Dock.Top);
            root.Children.Add(_historyStrip);

            _scroll.Content = _messages;
            root.Children.Add(_scroll);
        }

        private static string ActivityFile => Path.Combine(Roda.Places.RodaFolder.LocalData, "garrio-activity.json");

        private void ReadActivity()
        {
            if (_model.Touched.Count > 0 || !File.Exists(ActivityFile)) return;
            try
            {
                foreach (var one in System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, DateTime>>(File.ReadAllText(ActivityFile)))
                    _model.Touched[one.Key] = one.Value;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                ShellLogger.Warning("SoMe: cannot read the chats' activity: " + e.Message);
            }
        }

        private void KeepActivity()
        {
            _keptTouches = _model.Touches;
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(ActivityFile));
                File.WriteAllText(ActivityFile, System.Text.Json.JsonSerializer.Serialize(_model.Touched));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                ShellLogger.Warning("SoMe: cannot keep the chats' activity: " + e.Message);
            }
        }

        /// <summary>One redraw for all that arrived: a new link brings thousands of old lines at once.</summary>
        private void QueueRedraw()
        {
            if (_redrawWaits) return;
            _redrawWaits = true;
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
            {
                _redrawWaits = false;
                Redraw();
            }));
        }

        private void Redraw()
        {
            _banner.Text = _model.Banner ?? "";
            _banner.Visibility = _model.Banner == null ? Visibility.Collapsed : Visibility.Visible;
            bool on = _model.Available;
            _accounts.IsEnabled = on;
            _stop.IsEnabled = on;
            var open = _model.Selected;
            if (open != _draftFor)
            {
                _draftFor = open;
                _files.Clear();
                _replyTo = null;
                DrawWaiting();
            }
            bool whatsapp = _model.HasExtras(open);
            _send.IsEnabled = on && open != null && !_model.Sending(open);
            _input.IsEnabled = on && open != null;
            _attach.Visibility = whatsapp ? Visibility.Visible : Visibility.Collapsed;
            _attach.IsEnabled = on && whatsapp;
            _input.Padding = new Thickness(6, 4, whatsapp ? 28 : 6, 4);

            var strip = _model.HistoryStrip;
            _historyStrip.Visibility = strip == null || _model.Selected == null ? Visibility.Collapsed : Visibility.Visible;
            _historyText.Text = strip == null ? "" : Text(strip);
            _historyText.SetResourceReference(TextBlock.ForegroundProperty, _model.HistoryNeedsKey ? "RodaBarAmber" : "RodaMuted");
            _historyButton.Visibility = _model.HistoryNeedsKey ? Visibility.Visible : Visibility.Collapsed;

            DrawTabs();
            DrawLeft();
            DrawHeader();
            DrawColumn();
            DrawMessages();
            int connected = _model.Accounts.Count(a => a.Connected),
                attention = _model.Accounts.Count(a => a.NeedsAttention) + _model.Prompts.Count;
            _status.Text = Text(attention > 0 ? $"{connected} connected   {attention} needs attention" : $"{connected} connected");
            if (_model.Touches != _keptTouches) KeepActivity();
            OpenWaitingCodes();
        }

        /// <summary>Nothing can be done with an account before its phone has scanned the code, so the code opens by itself.
        /// Once: after Close it is behind "Show code...".</summary>
        private void OpenWaitingCodes()
        {
            foreach (var a in _model.Accounts)
            {
                if (a.Connected) _codeShown.Remove(a.Id);
                else if (a.LinkQr != null && _codeShown.Add(a.Id))
                {
                    var account = a;
                    // Opened after this redraw: a dialog runs its own message loop. The code may be gone by then
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (account.LinkQr != null && _model.Accounts.Contains(account)) ShowLinkCode(account);
                    }));
                }
            }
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

        private Action _first;   // what Enter in the search box opens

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
            _first = null;
            string query = _search.Text.Trim();
            var accounts = _model.Accounts.Where(a => a.Protocol == _model.Tab).ToList();
            foreach (var a in accounts)
            {
                // With one account that is well, nothing needs saying about it
                if (accounts.Count > 1 || !a.Connected)
                {
                    var head = new StackPanel { Margin = new Thickness(0, 4, 0, 4) };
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
                    // 3949A: signed out here or on the phone, also after a restart, when only "not connected" is left to see
                    else if (_model.Extras(a.Protocol) && (a.SignedOut || a.State == 0))
                    {
                        var account = a;
                        head.Children.Add(Muted(Text(a.SignedOut ? "Signed out" : "Not connected")));
                        var link = Btn("Link again...", () => LinkAgain(account));
                        link.HorizontalAlignment = HorizontalAlignment.Left;
                        link.Margin = new Thickness(0, 3, 0, 0);
                        head.Children.Add(link);
                    }
                    _left.Children.Add(head);
                }
                DrawAccount(a, query);
            }
            if (query.Length > 0 && _first == null) _left.Children.Add(Muted(Text("No match"), 12));
        }

        /// <summary>3960C: the chats, latest first, then the groups (3947C); a search adds the other people.</summary>
        private void DrawAccount(SomeRoomModel.Account a, string query)
        {
            bool extras = _model.Extras(a.Protocol);
            var chats = _model.ChatsOf(a, query);
            var direct = chats.Where(c => !extras || !c.Group).ToList();
            if (query.Length > 0 && direct.Count > 0) _left.Children.Add(Heading(Text("Chats")));
            foreach (var c in direct)
            {
                var chat = c;
                Add(a, c.Id, c.Title, c, Preview(c), () => _model.Select(chat));
            }
            if (extras) DrawGroups(a, chats.Where(c => c.Group).ToList(), query);
            var people = _model.PeopleOf(a, query);
            if (people.Count > 0) _left.Children.Add(Heading(Text("Other people")));
            foreach (var (id, name) in people) Add(a, id, name, null, SomeRoomModel.Number(id), () => _model.OpenChat(a.Id, id));
        }

        private void Add(SomeRoomModel.Account a, string id, string title, SomeRoomModel.Conversation c, string under, Action open)
        {
            _first ??= open;
            _left.Children.Add(ChatRow(a, id, title, c, under, () => { open(); _search.Clear(); }));
        }

        /// <summary>The second line of a chat: its last message, else the person's number.</summary>
        private static string Preview(SomeRoomModel.Conversation c)
        {
            if (c.Lines.Count == 0) return SomeRoomModel.Number(c.Id);
            var last = c.Lines[c.Lines.Count - 1];
            string words = last.Text.Length > 0 ? last.Text.Replace('\n', ' ') : last.Attachments.Count > 0 ? last.Attachments[0].Name : "";
            return last.Own ? Text("You") + ": " + words : c.Group && last.From.Length > 0 ? last.From + ": " + words : words;
        }

        /// <summary>A heading over a thin double line (2722).</summary>
        private static UIElement Heading(string text)
        {
            var words = Muted(text.ToUpper(), 11);
            words.FontWeight = FontWeights.SemiBold;
            var lines = new StackPanel { Margin = new Thickness(0, 8, 0, 3) };
            lines.Children.Add(words);
            foreach (double gap in new[] { 1.0, 1.0 })
            {
                var line = new Border { Height = 1, Margin = new Thickness(0, gap, 0, 0) };
                line.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
                lines.Children.Add(line);
            }
            return lines;
        }

        /// <summary>3947C: the groups the account is in, and at their foot the way into another.</summary>
        private void DrawGroups(SomeRoomModel.Account a, List<SomeRoomModel.Conversation> open, string query)
        {
            var joined = a.Groups.Where(g => (query.Length == 0 || g.Name.Contains(query, StringComparison.OrdinalIgnoreCase))
                && _model.Conversations.All(c => c.AccountId != a.Id || c.Id != g.Id)).OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            if (open.Count + joined.Count == 0 && (query.Length > 0 || !a.Connected)) return;
            _left.Children.Add(Heading(Text("Groups")));
            foreach (var c in open)
            {
                var chat = c;
                Add(a, c.Id, c.Title, c, Preview(c), () => _model.Select(chat));
            }
            foreach (var g in joined) Add(a, g.Id, g.Name, null, g.Members > 0 ? Text($"{g.Members} members") : "", () => _model.OpenById(a.Id, g.Id));
            if (!a.Connected || query.Length > 0) return;
            var join = Btn("Join a group...", () => AskGroupLink(a));
            join.HorizontalAlignment = HorizontalAlignment.Left;
            join.Margin = new Thickness(6, 6, 0, 0);
            _left.Children.Add(join);
        }

        /// <summary>A layer of the accent behind a row or a tile: it follows the theme.</summary>
        private static Border Tint(double strength, double corner)
        {
            var tint = new DecoBorder { CornerRadius = new CornerRadius(corner), Opacity = strength };
            tint.SetResourceReference(Border.BackgroundProperty, "RodaAccent");
            return tint;
        }

        private UIElement ChatRow(SomeRoomModel.Account a, string id, string title, SomeRoomModel.Conversation c, string under, Action open)
        {
            var line = new DockPanel { Margin = new Thickness(6, 4, 8, 4) };
            var face = Face(a.Id, id, title, 30);
            face.Margin = new Thickness(0, 0, 9, 0);
            face.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(face, Dock.Left);
            line.Children.Add(face);
            if (c?.Unread > 0)
            {
                var badge = Badge(c.Unread);
                DockPanel.SetDock(badge, Dock.Right);
                line.Children.Add(badge);
            }
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            words.Children.Add(new TextBlock { Text = title, FontSize = 14, FontWeight = c?.Unread > 0 ? FontWeights.SemiBold : FontWeights.Medium, TextTrimming = TextTrimming.CharacterEllipsis });
            if (under.Length > 0)
            {
                var small = Muted(under);
                small.TextWrapping = TextWrapping.NoWrap;
                small.TextTrimming = TextTrimming.CharacterEllipsis;
                words.Children.Add(small);
            }
            line.Children.Add(words);

            bool selected = c != null && c == _model.Selected;
            var row = new Grid { MinHeight = 42, Background = Brushes.Transparent, Cursor = Cursors.Hand, Focusable = true };
            var mark = Tint(selected ? 0.22 : 0, 4);
            row.Children.Add(mark);
            row.Children.Add(line);
            row.MouseEnter += (s, e) => mark.Opacity = selected ? 0.22 : 0.1;
            row.MouseLeave += (s, e) => mark.Opacity = selected ? 0.22 : 0;
            row.MouseLeftButtonUp += (s, e) => open();
            row.KeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter && e.Key != Key.Space) return;
                e.Handled = true;
                open();
            };
            System.Windows.Automation.AutomationProperties.SetName(row, title);
            return row;
        }

        /// <summary>3946B: a person's or group's picture with cut corners; their initials when there is none.</summary>
        private FrameworkElement Face(string accountId, string id, string name, double size)
        {
            var image = LoadImage(_model.Picture(accountId, id));
            var box = new DecoBorder { CornerRadius = new CornerRadius(size / 7), ClipContent = true, SnapsToDevicePixels = true };
            var tile = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Top };
            tile.Children.Add(box);
            if (image != null) box.Child = new Image { Source = image, Stretch = Stretch.UniformToFill };
            else
            {
                box.Opacity = 0.3;
                box.SetResourceReference(Border.BackgroundProperty, "RodaAccent");
                var initials = string.Concat((name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
                    .Where(word => char.IsLetter(word[0])).Take(2).Select(word => char.ToUpper(word[0])));
                tile.Children.Add(new TextBlock { Text = initials.Length > 0 ? initials : "#", FontSize = Math.Max(10, size * 0.37), FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            }
            return tile;
        }

        private ImageSource LoadImage(string path)
        {
            if (path == null) return null;
            if (_images.TryGetValue(path, out var kept)) return kept;
            return _images[path] = ReadPicture(path, 96);
        }

        private static BitmapSource ReadPicture(string path, int width = 0)
        {
            try
            {
                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.CacheOption = BitmapCacheOption.OnLoad;   // the engine empties its cache when it ends
                bitmap.CreateOptions = BitmapCreateOptions.IgnoreImageCache;
                bitmap.DecodePixelWidth = width;
                bitmap.UriSource = new Uri(path);
                bitmap.EndInit();
                bitmap.Freeze();
                return bitmap;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException)
            {
                ShellLogger.Warning($"SoMe: cannot read the picture {Path.GetFileName(path)}: {e.Message}");
                return null;
            }
        }

        /// <summary>3945A: who is there and who types, under the chat's name; 3948B: the way to the members.</summary>
        private void DrawHeader()
        {
            var c = _model.Selected;
            _title.Text = c == null ? Text("Pick a conversation, or search for someone.") : c.Title;
            _title.TextWrapping = c == null ? TextWrapping.Wrap : TextWrapping.NoWrap;
            bool whatsapp = _model.HasExtras(c);
            _face.Content = whatsapp ? Face(c.AccountId, c.Id, c.Title, 36) : null;
            _face.Visibility = whatsapp ? Visibility.Visible : Visibility.Collapsed;

            string under = "";
            if (c != null && c.Typing.Count > 0)
            {
                var (name, recording) = c.Typing.Values.First();
                under = !c.Group ? Text(recording ? "recording..." : "typing...")
                    : c.Typing.Count > 1 ? Text("Several people are typing...")
                    : recording ? Text($"{name} is recording...") : Text($"{name} is typing...");
            }
            else if (c != null && !c.Group && c.Online) under = Text("online");
            else if (c != null && !c.Group && c.LastSeen is DateTime seen)
            {
                string day = seen.ToString("d"), time = seen.ToString("HH:mm");
                under = seen.Date == DateTime.Today ? Text($"last seen today {time}") : Text($"last seen {day} {time}");
            }
            _under.Text = under;
            _under.Visibility = under.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
            _under.SetResourceReference(TextBlock.ForegroundProperty, c?.Typing.Count > 0 ? "RodaAccent" : "RodaMuted");

            bool group = whatsapp && c.Group;
            _members.Visibility = group ? Visibility.Visible : Visibility.Collapsed;
            if (!group) return;
            int count = c.Members?.Count
                ?? _model.Accounts.FirstOrDefault(a => a.Id == c.AccountId)?.Groups.FirstOrDefault(g => g.Id == c.Id).Members ?? 0;
            _members.Content = count > 0 ? Text($"Members ({count})") : Text("Members");
        }

        private void DrawColumn()
        {
            var c = _model.Selected;
            bool shown = _membersOpen && _model.HasExtras(c) && c.Group && c.Members != null;
            _column.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (!shown) return;
            var list = new StackPanel();
            foreach (var m in c.Members)
            {
                var member = m;
                string name = m.You ? Text("You") : m.Name;
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
                var face = Face(c.AccountId, m.Id, name, 24);
                face.Margin = new Thickness(0, 0, 6, 0);
                DockPanel.SetDock(face, Dock.Left);
                row.Children.Add(face);
                var words = new StackPanel();
                words.Children.Add(new TextBlock { Text = name, TextTrimming = TextTrimming.CharacterEllipsis });
                if (m.Admin) words.Children.Add(Muted(Text("admin")));
                if (!m.You)
                {
                    var message = Small("Message", () => _model.OpenById(c.AccountId, member.Id));
                    message.HorizontalAlignment = HorizontalAlignment.Left;
                    words.Children.Add(message);
                }
                row.Children.Add(words);
                list.Children.Add(row);
            }
            _column.Content = list;
        }

        private void DrawMessages()
        {
            var c = _model.Selected;
            var shown = (c, _model.Revision, _model.HistoryOpen);
            if (shown == _drawn) return;
            bool atEnd = _sending || c != _drawn.Conversation || _scroll.VerticalOffset >= _scroll.ScrollableHeight - 1;
            _drawn = shown;
            // A new message or read mark redraws the list: the words marked stay marked
            var marked = FocusManager.GetFocusedElement(this) as TextBox;
            bool held = marked?.IsKeyboardFocused == true;
            _texts.Clear();
            _messages.Children.Clear();
            if (c == null) return;
            var marks = SomeRoomModel.Marks(c).ToDictionary(m => m.Line);
            foreach (var l in c.Lines.Skip(Math.Max(0, c.Lines.Count - 200)))
                _messages.Children.Add(MessageRow(c, l, marks.TryGetValue(l, out var mark) ? MarkText(c, mark.Receipt, mark.ReadBy) : null));
            if (marked?.SelectionLength > 0 && marked.Tag is SomeRoomModel.Line line && _texts.TryGetValue(line, out var again))
            {
                again.Select(marked.SelectionStart, marked.SelectionLength);
                if (held) again.Focus();
                else FocusManager.SetFocusedElement(this, again);
            }
            if (atEnd) _scroll.ScrollToEnd();
        }

        private static string MarkText(SomeRoomModel.Conversation c, SomeRoomModel.Receipt receipt, int readBy) => receipt switch
        {
            SomeRoomModel.Receipt.Played => Text("Played"),
            SomeRoomModel.Receipt.Read => c.Group ? Text($"Read by {readBy}") : Text("Read"),
            _ => Text("Delivered")
        };

        private static string Sender(string from) => from == "You" ? Text("You") : from;

        private UIElement MessageRow(SomeRoomModel.Conversation c, SomeRoomModel.Line l, string mark)
        {
            var who = Muted(Sender(l.From) + "  " + l.Time.ToString("HH:mm") + (l.Failed ? "  " + Text("not sent") : l.Sending ? "  " + Text("sending...") : ""));
            who.Margin = new Thickness(2, 10, 2, 1);
            var box = new StackPanel { HorizontalAlignment = l.Own ? HorizontalAlignment.Right : HorizontalAlignment.Left, MaxWidth = 520 };
            box.Children.Add(who);
            if (l.ReplyTo != null) box.Children.Add(QuoteBox(Sender(l.ReplyTo.From), l.ReplyTo.Text));
            // Status updates cannot be answered, nor can a line the engine gave no id (3941A)
            bool whatsapp = _model.HasExtras(c), answers = whatsapp && l.Id != null && c.Id != "status@broadcast";
            bool copies = l.Text.Length > 0 || l.Attachments.Any(CanCopy);
            ContextMenu Menu(TextBox marked = null)
            {
                var menu = new ContextMenu();
                void Item(string english, Action click)
                {
                    var item = new MenuItem { Header = Text(english) };
                    item.Click += (s, e) => click();
                    menu.Items.Add(item);
                }
                if (marked != null) menu.Items.Add(new MenuItem { Header = Text("Copy selection"), Command = ApplicationCommands.Copy, CommandTarget = marked });
                if (copies) Item("Copy message", () => CopyMessage(l));
                if (answers) Item("Reply", () => ReplyTo(l));
                return menu;
            }
            if (l.Text.Length > 0)
            {
                // A read-only box, not a label, so that words in it can be marked and copied
                var text = new TextBox
                {
                    Text = l.Text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Tag = l, MinHeight = 0, MinWidth = 0, FontSize = 14,
                    HorizontalAlignment = box.HorizontalAlignment,
                    Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0)
                };
                text.SetBinding(ForegroundProperty, new Binding(nameof(Foreground)) { Source = this });
                if (l.Failed) text.Foreground = Brushes.DarkOrange;
                text.ContextMenu = Menu(text);
                _texts[l] = text;
                box.Children.Add(text);
            }
            foreach (var attachment in l.Attachments) box.Children.Add(AttachmentRow(attachment));
            if (mark != null)
            {
                var word = Muted(mark);
                word.HorizontalAlignment = HorizontalAlignment.Right;
                word.Margin = new Thickness(2, 0, 2, 0);
                box.Children.Add(word);
            }

            var row = new DockPanel { Background = Brushes.Transparent };
            if (whatsapp && c.Group && !l.Own)
            {
                var face = Face(c.AccountId, l.SenderId, l.From, 24);
                face.Margin = new Thickness(0, 8, 4, 0);
                DockPanel.SetDock(face, Dock.Left);
                row.Children.Add(face);
            }
            var beside = new DockPanel { HorizontalAlignment = box.HorizontalAlignment };
            if (answers || copies)
            {
                var actions = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 4, 0) };
                actions.Opacity = 0;   // not Hidden: Tab still reaches them
                Button copy = null;
                if (answers) actions.Children.Add(Small("Reply", () => ReplyTo(l)));
                if (copies)
                {
                    copy = Small("Copy", () => { if (CopyMessage(l)) copy.Content = Text("Copied"); });
                    actions.Children.Add(copy);
                }
                DockPanel.SetDock(actions, l.Own ? Dock.Left : Dock.Right);
                beside.Children.Add(actions);
                row.MouseEnter += (s, e) => actions.Opacity = 1;
                row.MouseLeave += (s, e) =>
                {
                    actions.Opacity = actions.IsKeyboardFocusWithin ? 1 : 0;
                    if (copy != null) copy.Content = Text("Copy");
                };
                actions.IsKeyboardFocusWithinChanged += (s, e) => actions.Opacity = actions.IsKeyboardFocusWithin || row.IsMouseOver ? 1 : 0;
                row.ContextMenu = Menu();
            }
            beside.Children.Add(box);
            row.Children.Add(beside);
            return row;
        }

        /// <summary>3941A: the answered message, set in behind a line down its side.</summary>
        private static UIElement QuoteBox(string from, string words)
        {
            var inside = new StackPanel();
            var name = new TextBlock { Text = from, FontSize = 12, FontWeight = FontWeights.SemiBold };
            name.SetResourceReference(TextBlock.ForegroundProperty, "RodaAccent");
            inside.Children.Add(name);
            inside.Children.Add(new TextBlock { Text = words.Length > 200 ? words.Substring(0, 200) + "…" : words, FontSize = 13, TextWrapping = TextWrapping.Wrap });
            var bar = new Border { BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(8, 2, 10, 3), Child = inside };
            bar.SetResourceReference(Border.BorderBrushProperty, "RodaAccent");
            var box = new Grid { Margin = new Thickness(2) };
            box.Children.Add(Tint(0.1, 0));
            box.Children.Add(bar);
            return box;
        }

        private void ReplyTo(SomeRoomModel.Line line)
        {
            _replyTo = line;
            DrawWaiting();
            _input.Focus();
        }

        /// <summary>Above the field: the message being answered and the files that go with the next Send (3940B).</summary>
        private void DrawWaiting()
        {
            _waiting.Children.Clear();
            if (_replyTo != null)
            {
                var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
                var stop = Small("✕", () => { _replyTo = null; DrawWaiting(); });
                stop.ToolTip = Text("Stop replying");
                System.Windows.Automation.AutomationProperties.SetName(stop, Text("Stop replying"));
                DockPanel.SetDock(stop, Dock.Right);
                row.Children.Add(stop);
                row.Children.Add(QuoteBox(Text($"Replying to {Sender(_replyTo.From)}"), SomeRoomModel.QuoteText(_replyTo)));
                _waiting.Children.Add(row);
            }
            foreach (var file in _files)
            {
                var one = file;
                var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
                var remove = Small("✕", () => { _files.Remove(one); DrawWaiting(); });
                remove.ToolTip = Text("Take the file out");
                System.Windows.Automation.AutomationProperties.SetName(remove, Text("Take the file out"));
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);
                if (file.Kind == SomeRoomModel.FileKind.Photo && LoadImage(file.Path) is ImageSource picture)
                {
                    var thumb = new Image { Source = picture, Width = 32, Height = 32, Stretch = Stretch.UniformToFill, Margin = new Thickness(0, 0, 8, 0) };
                    DockPanel.SetDock(thumb, Dock.Left);
                    row.Children.Add(thumb);
                }
                var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                words.Children.Add(new TextBlock { Text = Path.GetFileName(file.Path) + ", " + UpdateRules.SizeText(file.Size), TextTrimming = TextTrimming.CharacterEllipsis });
                words.Children.Add(Muted(Text(file.Kind switch
                {
                    SomeRoomModel.FileKind.Photo => "goes as a photo",
                    SomeRoomModel.FileKind.Video => "goes as a video",
                    SomeRoomModel.FileKind.Voice => "goes as a voice message",
                    SomeRoomModel.FileKind.Audio => "goes as sound",
                    SomeRoomModel.FileKind.Sticker => "goes as a sticker",
                    _ => "goes as a document"
                })));
                row.Children.Add(words);
                _waiting.Children.Add(row);
            }
        }

        private void PickFiles()
        {
            var picker = new Microsoft.Win32.OpenFileDialog { Title = Text("Send a file"), Multiselect = true };
            if (picker.ShowDialog(this) == true) AddFiles(picker.FileNames);
        }

        private void AddFiles(IEnumerable<string> paths)
        {
            foreach (var path in paths)
            {
                if (!File.Exists(path) || _files.Any(f => f.Path == path)) continue;
                try
                {
                    using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
                    var head = new byte[64];
                    int read = stream.ReadAtLeast(head, head.Length, false);
                    bool moving = false;
                    if (read > 3 && head[0] == 'G' && head[1] == 'I' && head[2] == 'F')
                    {
                        stream.Position = 0;
                        moving = BitmapDecoder.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.None).Frames.Count > 1;
                    }
                    _files.Add((path, SomeRoomModel.SendsAs(Path.GetFileName(path), head.AsSpan(0, read).ToArray(), moving), stream.Length));
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or FileFormatException)
                {
                    RodaMessage.Show(e.Message, Text($"Cannot read {Path.GetFileName(path)}"), RodaMessageImage.Warning);
                }
            }
            DrawWaiting();
            _input.Focus();
        }

        private void DragFiles(DragEventArgs e, bool drop)
        {
            if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return;
            bool takes = _attach.IsVisible && _attach.IsEnabled;
            e.Effects = takes ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
            if (drop && takes) AddFiles((string[])e.Data.GetData(DataFormats.FileDrop));
        }

        private static string PastedFolder => Path.Combine(Roda.Places.RodaFolder.LocalData, "SoMe");

        private static bool ClipboardHoldsFiles()
        {
            try
            {
                return System.Windows.Clipboard.ContainsFileDropList() || (System.Windows.Clipboard.ContainsImage() && !System.Windows.Clipboard.ContainsText());
            }
            catch (ExternalException) { return false; }   // another program holds the clipboard
        }

        /// <summary>Copied files, or a copied picture saved as one, wait like picked files.</summary>
        private bool PasteFiles()
        {
            try
            {
                if (System.Windows.Clipboard.ContainsFileDropList())
                {
                    AddFiles(System.Windows.Clipboard.GetFileDropList().Cast<string>().ToList());
                    return true;
                }
                if (!System.Windows.Clipboard.ContainsImage() || System.Windows.Clipboard.ContainsText() || System.Windows.Clipboard.GetImage() is not BitmapSource picture) return false;
                Directory.CreateDirectory(PastedFolder);
                var path = Path.Combine(PastedFolder, $"picture-{DateTime.Now:yyyyMMdd-HHmmss-fff}.png");
                using (var file = File.Create(path))
                {
                    var png = new PngBitmapEncoder();
                    png.Frames.Add(BitmapFrame.Create(picture));
                    png.Save(file);
                }
                AddFiles(new[] { path });
                return true;
            }
            catch (Exception e) when (e is ExternalException or IOException or UnauthorizedAccessException)
            {
                ShellLogger.Warning("SoMe: cannot paste: " + e.Message);
                return false;
            }
        }

        // Pasted pictures are copies of what was on the clipboard: they do not stay past the next time SoMe opens
        private static void DropPastedPictures()
        {
            try
            {
                if (Directory.Exists(PastedFolder)) Directory.Delete(PastedFolder, true);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                ShellLogger.Warning("SoMe: cannot clear pasted pictures: " + e.Message);
            }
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
            bool picture = Path.GetExtension(a.Name).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp";
            if (a.Stored && _model.HistoryOpen)
            {
                var conversation = _model.Selected;
                row.Children.Add(Btn("Show in folder", () => WithStored(conversation, a, ShowInFolder)));
                if (picture) row.Children.Add(Btn("Copy picture", () => WithStored(conversation, a, path => Copy("", path))));
            }
            else if (OnThisPc(a) is string file)
            {
                row.Children.Add(Btn("Show in folder", () => ShowInFolder(file)));
                if (picture) row.Children.Add(Btn("Copy picture", () => Copy("", file)));
            }
            else if (SomeRoomModel.WebLink(a.Remote) is string link)
            {
                var open = Btn("Open link", () => ShellHelper.StartProcess(link));
                open.ToolTip = link;
                row.Children.Add(open);
            }
            return row;
        }

        private static string OnThisPc(SomeRoomModel.Attachment a) =>
            SomeRoomModel.LocalFile(a.Local) is string file && File.Exists(file) ? file : null;

        private bool CanCopy(SomeRoomModel.Attachment a) =>
            (a.Stored && _model.HistoryOpen) || OnThisPc(a) != null || SomeRoomModel.WebLink(a.Remote) != null;

        private void WithStored(SomeRoomModel.Conversation c, SomeRoomModel.Attachment a, Action<string> then)
        {
            _whenReady = then;
            _model.OpenAttachment(c, a);
        }

        private void OnFileReady(string path) => _whenReady?.Invoke(path);

        /// <summary>The whole message: its words and its files, a web address for a file that is not on this PC.</summary>
        private bool CopyMessage(SomeRoomModel.Line l)
        {
            var links = l.Attachments.Where(a => OnThisPc(a) == null).Select(a => SomeRoomModel.WebLink(a.Remote))
                .Where(link => link != null && !l.Text.Contains(link));
            var words = string.Join(Environment.NewLine, links.Prepend(l.Text).Where(part => part.Length > 0));
            // The engine sends one file a message, so one stored copy is the whole message
            var stored = l.Attachments.FirstOrDefault(a => a.Stored);
            if (stored == null || !_model.HistoryOpen)
                return Copy(words, l.Attachments.Select(OnThisPc).Where(path => path != null).ToArray());
            WithStored(_model.Selected, stored, path => Copy(words, path));
            return true;
        }

        // A picture goes as a picture and as a file, so it pastes into a drawing program, a chat or a folder
        private static DataObject Clip(string words, string[] files)
        {
            var data = new DataObject();
            if (words.Length > 0) data.SetText(words);
            if (files.Length == 0) return data;
            var list = new System.Collections.Specialized.StringCollection();
            list.AddRange(files);
            data.SetFileDropList(list);
            if (ReadPicture(files[0]) is BitmapSource picture) data.SetImage(picture);
            return data;
        }

        private static bool Copy(string words, params string[] files)
        {
            try
            {
                System.Windows.Clipboard.SetDataObject(Clip(words, files), true);
                return true;
            }
            catch (ExternalException e)
            {
                ShellLogger.Warning("SoMe: cannot copy: " + e.Message);
                RodaMessage.Show(Text("Could not copy: another program is using the clipboard. Try again."), "Garrio", RodaMessageImage.Warning);
                return false;
            }
        }

        private static void ShowInFolder(string file) => ShellHelper.StartProcess("explorer.exe", $"/select,\"{file}\"");

        private void Send()
        {
            // A file moved or deleted since it was picked is taken out instead of sent
            if (_files.RemoveAll(file => !File.Exists(file.Path)) > 0)
            {
                DrawWaiting();
                return;
            }
            _sending = true;
            if (_model.SendText(_input.Text, _files.Select(file => file.Path).ToList(), _replyTo))
            {
                _input.Clear();
                _files.Clear();
                _replyTo = null;
                DrawWaiting();
            }
            Redraw();   // now, while it is known to be the user's own line: the list goes to the end
            _sending = false;
        }

        private void LinkAgain(SomeRoomModel.Account a)
        {
            if (_model.Retry(a.Id)) ShowLinkCode(a);
        }

        private void AskGroupLink(SomeRoomModel.Account a)
        {
            var dialog = Dialog(Text("Join a group"));
            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(new TextBlock { Text = Text("Paste the invitation link someone sent you."), TextWrapping = TextWrapping.Wrap });
            var link = new TextBox { Margin = new Thickness(0, 6, 0, 8), Padding = new Thickness(4) };
            System.Windows.Automation.AutomationProperties.SetName(link, Text("Invitation link"));
            panel.Children.Add(link);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var join = Btn("Join", () => { if (link.Text.Trim().Length > 0 && _model.Join(a.Id, link.Text.Trim())) dialog.Close(); });
            join.IsDefault = true;
            var cancel = Btn("Cancel", dialog.Close);
            cancel.IsCancel = true;
            buttons.Children.Add(join);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            dialog.Content = panel;
            dialog.Loaded += (s, e) => link.Focus();
            dialog.ShowDialog();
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
            _codeShown.Add(a.Id);   // "Link again..." opens this before the code is there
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
            // The accounts are drawn again when one signs out or comes back while the window is open
            var rows = new StackPanel();
            string drawn = null;
            void Rows()
            {
                var now = string.Join(";", _model.Accounts.Select(a => $"{a.Id},{a.Connected},{a.SignedOut},{a.State == 0}"));
                if (now == drawn) return;
                drawn = now;
                rows.Children.Clear();
                foreach (var a in _model.Accounts) rows.Children.Add(AccountRow(dialog, a));
            }
            Rows();
            _model.Changed += Rows;
            dialog.Closed += (s, e) => _model.Changed -= Rows;
            panel.Children.Add(rows);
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

        private UIElement AccountRow(Window dialog, SomeRoomModel.Account a)
        {
            var row = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
            var remove = Btn("Remove...", () => RodaMessage.ShowOkCancel(dialog,
                Text("Roda stops using this account. Your saved chats stay on this PC."),
                Text($"Remove {a.Title}?"), RodaMessageImage.Warning, Text("Remove"), Text("Cancel"),
                result => { if (result == true) _model.RemoveAccount(a.Id); }));
            remove.Margin = new Thickness(6, 0, 0, 0);
            DockPanel.SetDock(remove, Dock.Right);
            row.Children.Add(remove);
            if (_model.Extras(a.Protocol))
            {
                // 3949A
                Button other = null;
                if (a.Connected)
                    other = Btn("Sign out...", () => RodaMessage.ShowOkCancel(dialog,
                        Text("This PC leaves your phone's Linked devices. Your saved chats stay on this PC. To come back, scan a new code."),
                        Text($"Sign out of {a.Title}?"), RodaMessageImage.Warning, Text("Sign out"), Text("Cancel"),
                        result => { if (result == true) _model.SignOut(a.Id); }));
                else if (a.SignedOut || a.State == 0)
                    other = Btn("Link again...", () => { dialog.Close(); LinkAgain(a); });
                if (other != null)
                {
                    other.Margin = new Thickness(6, 0, 0, 0);
                    DockPanel.SetDock(other, Dock.Right);
                    row.Children.Add(other);
                }
            }
            row.Children.Add(new TextBlock { Text = _model.ProtocolName(a.Protocol) + ", " + a.Title + (a.SignedOut ? ", " + Text("Signed out") : ""), VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            return row;
        }

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (_search.Text.Length > 0) _search.Clear();
                else Close();
            }
        }

        // WPF's own maximise would cover the bars, as the window draws its own frame: it takes the work area instead
        private void ToggleMaximise()
        {
            Rect to = _restore ?? this.WorkArea();
            _restore = _restore == null ? new Rect(Left, Top, Width, Height) : (Rect?)null;
            (Left, Top, Width, Height) = (to.X, to.Y, to.Width, to.Height);
            foreach (FrameworkElement part in new FrameworkElement[] { frame, inside })
            {
                if (_restore == null) part.ClearValue(MarginProperty);
                else part.Margin = new Thickness(0);
            }
            _maximise.Content = Text(_restore == null ? "Maximise" : "Restore");
        }

        // Windows maximises by itself when the window is dragged to the top edge
        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (WindowState != WindowState.Maximized) return;
            WindowState = WindowState.Normal;
            if (_restore == null) ToggleMaximise();
        }

        private void Window_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            if (e.ClickCount == 2 && e.OriginalSource is Border) ToggleMaximise();
            else if (e.ButtonState == MouseButtonState.Pressed && e.OriginalSource is Border)
            {
                try { DragMove(); } catch (InvalidOperationException) { }
            }
        }
    }
}
