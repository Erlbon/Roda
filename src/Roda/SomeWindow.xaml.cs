// Roda addition (new file, 16 Dec 2026, cards 3240A-3247B). Licensed under the Apache License 2.0. Desktop build only.
// The first SoMe window: a tab per service (19 Dec 2026, changing 3241A's one list), in it that service's accounts with their
// conversations on the left, messages with send on the right, a strip when the engine is not connected (3242A) and one for a
// closed history (3245A). It only draws SomeRoomModel (Roda.Common/Garrio), which holds the rules. On WhatsApp, Messenger and Instagram also: files,
// replies, read marks, online and typing, pictures, groups and signing out (cards 3940-3949, 21 Dec 2026).
// "Get Spoke-Garrio..." is a line under the greyed SoMe line of the Roda menu (3251A), not in this window.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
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
using Roda.FeatureDesktops;
using Roda.Machines;

namespace Roda
{
    public partial class SomeWindow : Window
    {
        private static SomeWindow _open;

        private readonly SomeRoomModel _model = SomeRoomHost.Model;
        private readonly TextBlock _banner = new TextBlock { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(16, 6, 16, 0) };
        private readonly StackPanel _left = new StackPanel();
        private readonly StackPanel _strip = new StackPanel();   // your groups
        private readonly List<(FrameworkElement Panel, bool Left, bool Top, bool Right, bool Bottom)> _panels = new List<(FrameworkElement, bool, bool, bool, bool)>();
        private readonly StackPanel _messages = new StackPanel();
        private readonly ScrollViewer _scroll = new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly DockPanel _stage = new DockPanel { Visibility = Visibility.Collapsed };
        private SomeRoomModel.Attachment _large;   // the picture or video shown large over the chat (3975A)
        private VideoView _video;   // the one video that plays (3974A)
        private readonly Dictionary<SomeRoomModel.Attachment, Border> _videoSpots = new Dictionary<SomeRoomModel.Attachment, Border>();   // where each stands in the chat
        private Border _stageSpot;
        private Task _still = Task.CompletedTask;   // first pictures are read one at a time
        private readonly TextBlock _title = new TextBlock { FontWeight = FontWeights.Bold, FontSize = RodaFonts.LargeSize, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly TextBlock _under = new TextBlock { FontSize = RodaFonts.MediumSize, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly ContentControl _face = new ContentControl { Focusable = false, Margin = new Thickness(0, 0, 14, 0) };
        private readonly Button _info;
        private readonly Button _findButton;
        private readonly Button _voiceCall, _videoCall;
        private readonly TextBox _find = new TextBox { Padding = new Thickness(9, 3, 9, 3), Visibility = Visibility.Collapsed };
        private readonly ScrollViewer _column = new ScrollViewer { Width = 210, Padding = new Thickness(12), VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
        private readonly TextBlock _needs = new TextBlock { FontSize = RodaFonts.MediumSize, Margin = new Thickness(24, 0, 0, 0) };
        private UIElement _drop;
        private readonly StackPanel _waiting = new StackPanel();
        private readonly Button _attach;
        private readonly DispatcherTimer _hours = new DispatcherTimer { Interval = TimeSpan.FromSeconds(15) };
        private string _awake = "";   // which groups were active at the last look
        private readonly DispatcherTimer _typedPause = new DispatcherTimer { Interval = TimeSpan.FromSeconds(5) };
        // What waits to be sent belongs to the chat that is open: it is dropped when another is opened
        private readonly List<(string Path, SomeRoomModel.FileKind Kind, long Size)> _files = new List<(string, SomeRoomModel.FileKind, long)>();
        private SomeRoomModel.Line _replyTo;
        private SomeRoomModel.Line _editing;
        private string _draft = "";   // what stood in the field when the edit began
        private static Roda.Common.Emoji.EmojiGlyphs _emoji;
        private SomeRoomModel.Conversation _draftFor;
        private bool _infoOpen;
        private readonly Dictionary<string, ImageSource> _images = new Dictionary<string, ImageSource>();
        private readonly Dictionary<SomeRoomModel.Line, TextBox> _texts = new Dictionary<SomeRoomModel.Line, TextBox>();
        private (string Id, Action<string> Then) _whenReady;   // what to do with the copy of a stored file the engine was asked for
        private readonly DockPanel _historyStrip = new DockPanel { Margin = new Thickness(16, 6, 16, 0) };
        private readonly TextBlock _historyText = new TextBlock { TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _historyButton;
        private readonly TextBox _input = new TextBox { Padding = new Thickness(12, 2, 12, 2), VerticalContentAlignment = VerticalAlignment.Center, FontSize = RodaFonts.LargeSize };
        private readonly Button _send;
        private readonly TextBox _search = new TextBox { Padding = new Thickness(9, 3, 9, 3), FontSize = RodaFonts.LargeSize };
        private int _keptTouches;   // the model's Touches when the activity file was last written
        private readonly Button _settings;
        private Button _maximise;
        private Rect? _restore;   // where the window was before it was maximised
        private Button _rename, _star;
        private readonly StackPanel _favourites = new StackPanel();
        private StackPanel _into;   // the service being drawn
        private const string OpenFold = "M0.5,3 L5,7.5 L9.5,3";
        private const string UpArrow = "M0.5,7.5 L5,3 L9.5,7.5";
        private const string ClosedFold = "M3,0.5 L7.5,5 L3,9.5";
        private const string Grip = "M3,1.5 V2.5 M7,1.5 V2.5 M3,4.5 V5.5 M7,4.5 V5.5 M3,7.5 V8.5 M7,7.5 V8.5";
        private const string Pencil = "M2,9.5 L2.5,7 L8,1.5 L10,3.5 L4.5,9 Z M6.8,2.7 L8.8,4.7";
        private const string Star = "M5.5,0.8 L6.9,4 L10.4,4.3 L7.8,6.6 L8.6,10 L5.5,8.2 L2.4,10 L3.2,6.6 L0.6,4.3 L4.1,4 Z";
        private readonly TextBlock _status = new TextBlock { FontSize = RodaFonts.MediumSize };
        private (SomeRoomModel.Conversation Conversation, int Revision, bool HistoryOpen, string Find, bool Phone) _drawn;
        // Only this many lines are drawn, because every row costs time at each redraw; scrolling moves them up and down the
        // chat. _above and _below are the lines before and after them
        private const int RowCount = 200;
        private int _above, _below;
        private readonly List<(SomeRoomModel.Line Line, UIElement Row)> _rows = new List<(SomeRoomModel.Line, UIElement)>();
        private bool _olderWaits;
        private bool _sending;
        private bool _redrawWaits;
        private readonly HashSet<string> _signInShown = new HashSet<string>();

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
            AutoTranslate.SetKeep(this, true);   // Roda's own words come through Text; the rest are names and messages
            ButtonLook.Use(this);
            this.KeepInWorkArea();
            Title = "Garrio";   // the room is SoMe; what lives in this window is Garrio
            SetResourceReference(ForegroundProperty, "MenuItemForeground");
            _send = Btn("Send", Send);
            _settings = Btn("Settings", ShowSettingsMenu);
            var mark = IconSets.Icon(IconSets.Settings);
            mark.SetBinding(ForegroundProperty, new Binding(nameof(Foreground)) { Source = _settings });
            _settings.Content = mark;
            _settings.MinWidth = 0;
            _settings.ToolTip = Text("Settings");
            System.Windows.Automation.AutomationProperties.SetName(_settings, Text("Settings"));
            _historyButton = Btn("History key...", SomeRoomHost.OpenHistoryKeyWindow);
            _info = Btn("Info", () => { _infoOpen = !_infoOpen; Redraw(); });
            _findButton = Btn("Search", ToggleFind);
            _voiceCall = Glyph("Voice call", Mark("M2,1.5 L4,1 L5,3.5 L3.8,4.6 C4.4,6 5.2,6.8 6.5,7.3 L7.6,6.1 L10,7.2 L9.5,9.2 C5,10.5 0.8,6 2,1.5 Z"), () => _model.StartCall(_model.Selected, false));
            _videoCall = Glyph("Video call", Mark("M0.5,3 H7 V8.5 H0.5 Z M7,5 L10.5,3 V8.5 L7,6.5"), () => _model.StartCall(_model.Selected, true));
            _attach = new Button { Style = (Style)FindResource("SomeFlat"), Content = IconSets.Icon(IconSets.Attach), ToolTip = Text("Send a file") };
            _attach.Click += (s, e) => PickFiles();
            System.Windows.Automation.AutomationProperties.SetName(_attach, Text("Send a file"));
            DropPastedPictures();
            Build();
            ReadActivity();
            ReadNames();
            ReadList();
            _model.Changed += QueueRedraw;
            _hours.Tick += (s, e) =>
            {
                string awake = Awake();
                if (awake != _awake) QueueRedraw();
            };
            _hours.Start();
            _model.FileReady += OnFileReady;
            _model.Failed += ShowFailure;
            Activated += (s, e) => _model.SetFront(true);
            // A window of SoMe's own is still SoMe: only another window taking over ends "online"
            Deactivated += (s, e) => Dispatcher.BeginInvoke(new Action(() =>
                _model.SetFront(IsActive || OwnedWindows.OfType<Window>().Any(w => w.IsActive))));
            SystemEvents.SessionSwitch += OnSessionSwitch;
            Redraw();
        }

        private string Awake() => string.Concat(_model.Areas.Select(area => _model.Active(area) ? '1' : area.Off ? '-' : '0'))
            + DateTime.Today.DayOfYear;   // "until Monday 08:00" becomes "until 08:00"

        private void Leave()
        {
            _hours.Stop();
            SystemEvents.SessionSwitch -= OnSessionSwitch;
            _typedPause.Stop();
            _model.Changed -= QueueRedraw;
            _model.FileReady -= OnFileReady;
            _model.Failed -= ShowFailure;
            _model.SetFront(false);
            _model.Deselect();
            StopVideo();
            KeepActivity();
        }

        // A locked PC is not SoMe in front, though the window keeps its focus
        private void OnSessionSwitch(object sender, SessionSwitchEventArgs e)
        {
            if (e.Reason != SessionSwitchReason.SessionLock && e.Reason != SessionSwitchReason.SessionUnlock) return;
            Dispatcher.BeginInvoke(new Action(() => _model.SetFront(e.Reason == SessionSwitchReason.SessionUnlock && IsActive)));
        }

        private void ShowFailure(string command, string why)
        {
            if (command is "react" or "edit")
                RodaMessage.Show(why, Text(command == "react" ? "Could not react" : "Could not edit the message"), RodaMessageImage.Warning);
            else if (command == "delete")
                RodaMessage.Show(Text("Could not delete this message. Try again."), "Garrio", RodaMessageImage.Warning);
            else if (command == "wipe")
                RodaMessage.Show(Text("The message is deleted, but it could not be removed from your history yet. Garrio will try again."), "Garrio", RodaMessageImage.Warning);
            else if (command == "damaged")
                RodaMessage.Show(Text("A saved chat file could not be read, so some older messages are missing. The file is kept, and new messages are saved in a new one."), "Garrio", RodaMessageImage.Warning);
            else
                RodaMessage.Show(why, Text(command == "join" ? "Could not join the group" : command == "call" ? "Could not call" : command == "file" ? "Could not get the file" : "Could not sign out"), RodaMessageImage.Warning);
        }

        private static string Text(string english) => AutoTranslate.Text(english);

        private Button Btn(string english, Action click)
        {
            var b = new Button { Content = Text(english), Style = (Style)FindResource("RodaButtonStyle"), Margin = new Thickness(0, 0, 6, 0), Padding = new Thickness(10, 3, 10, 3) };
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
            b.FontSize = RodaFonts.SmallSize;
            return b;
        }

        private static TextBlock Muted(string text, double size = RodaFonts.SmallSize)
        {
            var block = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
            if (size <= Roda.Common.RodaFonts.SmallSize) block.FontFamily = Roda.Common.RodaFonts.Small;
            block.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            return block;
        }

        private void Build()
        {
            var title = new DockPanel();
            var close = Glyph("Close", ButtonLook.Cross(10, 1.1), Close);
            _maximise = Glyph("Maximise", Mark("M0,0 H10 V10 H0 Z"), ToggleMaximise);
            var minimise = Glyph("Minimise", Mark("M0,9 H10 M0,10 H0"), () => WindowState = WindowState.Minimized);
            close.Margin = _maximise.Margin = new Thickness(4, 0, 0, 0);
            minimise.Margin = new Thickness(10, 0, 0, 0);
            foreach (var button in new[] { close, _maximise, minimise, _settings })
                Put(button, System.Windows.Controls.Dock.Right, title);
            title.Children.Add(new TextBlock { Text = "Garrio", FontWeight = FontWeights.Bold, FontSize = RodaFonts.LargeSize, VerticalAlignment = VerticalAlignment.Center });
            Put(Band(title, "RodaBarBack", new Thickness(14, 8, 14, 8), new Thickness(0, 0, 0, 1)), System.Windows.Controls.Dock.Top, root);

            _banner.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
            Put(_banner, System.Windows.Controls.Dock.Top, root);

            var status = new DockPanel();
            var credit = new CreditLine { Credit = "libpurple", Opens = ShowAbout, ToolTip = Text("What Garrio is built on, and who made it"), VerticalAlignment = VerticalAlignment.Center };
            Put(credit, System.Windows.Controls.Dock.Right, status);
            var counts = new StackPanel { Orientation = Orientation.Horizontal };
            _status.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            _needs.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            counts.Children.Add(_status);
            counts.Children.Add(_needs);
            status.Children.Add(counts);
            Put(Band(status, "RodaBarBack", new Thickness(18, 5, 18, 6), new Thickness(0, 1, 0, 0)), System.Windows.Controls.Dock.Bottom, root);

            // Left: the search box over every account's chats
            _search.Style = (Style)FindResource("RodaTextBox");
            var search = Hinted(_search, "Search conversations");
            search.Margin = new Thickness(14, 14, 14, 4);
            _search.TextChanged += (s, e) => DrawLeft();
            // Enter opens the first match
            _search.KeyDown += (s, e) =>
            {
                if (e.Key != Key.Enter || _search.Text.Length == 0 || _first == null) return;
                e.Handled = true;
                _first();
                _search.Clear();
                _input.Focus();
            };
            // Each part is a panel of its own on darker metal; in a small window they close up
            var body = new DockPanel();
            var ground = new Border { Opacity = 0.45 };
            ground.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            var metal = new Grid();
            metal.Children.Add(ground);
            metal.Children.Add(body);
            metal.SizeChanged += (s, e) =>
            {
                double gap = e.NewSize.Width < 780 ? 0 : 8;
                foreach (var (panel, l, t, r, b) in _panels) panel.Margin = new Thickness(l ? gap : 0, t ? gap : 0, r ? gap : 0, b ? gap : 0);
            };

            var strip = new DockPanel { Width = 74 };
            var areas = AreaButton(IconSets.GroupEdit, Text("Groups"), () => ShowAreas(_model.Shown));
            areas.Margin = new Thickness(5, 5, 5, 6);
            Put(areas, System.Windows.Controls.Dock.Bottom, strip);
            _strip.Margin = new Thickness(5, 3, 5, 0);
            strip.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Hidden, Content = _strip });
            Put(Panel(strip, "RodaBarBack", true, true, false, true), System.Windows.Controls.Dock.Left, body);

            var side = new DockPanel { Width = 279 };
            Put(search, System.Windows.Controls.Dock.Top, side);
            side.Children.Add(new ScrollViewer { VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Content = _left });
            Put(Panel(side, "MenuBackgroundGradient", true, true, false, true), System.Windows.Controls.Dock.Left, body);

            // Right: who, what was said, and the line to write in
            var right = new DockPanel();
            var header = new DockPanel();
            foreach (var button in new[] { _info, _findButton, _videoCall, _voiceCall })
            {
                button.Margin = new Thickness(button == _videoCall ? 2 : 12, 0, 0, 0);
                button.VerticalAlignment = VerticalAlignment.Center;
                Put(button, System.Windows.Controls.Dock.Right, header);
            }
            Put(_face, System.Windows.Controls.Dock.Left, header);
            var named = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var titled = new StackPanel { Orientation = Orientation.Horizontal };
            titled.Children.Add(_title);
            _rename = Corner("Rename", Pencil, () => AskName(_model.Selected.AccountId, _model.Selected.Id, _model.Selected.Title));
            _rename.Margin = new Thickness(8, 0, 0, 0);
            titled.Children.Add(_rename);
            _star = Corner("Add to favourites", Star, () =>
                Favourite(_model.Selected.AccountId, _model.Selected.Id, !_model.IsFavourite(_model.Selected.AccountId, _model.Selected.Id)));
            titled.Children.Add(_star);
            named.Children.Add(titled);
            named.Children.Add(_under);
            header.Children.Add(named);
            header.Margin = new Thickness(20, 12, 16, 12);
            header.MinHeight = 42;
            Put(Panel(header, "MenuBackgroundGradient", true, true, true, false), System.Windows.Controls.Dock.Top, right);

            Put(_historyButton, System.Windows.Controls.Dock.Right, _historyStrip);
            _historyStrip.Children.Add(_historyText);
            var said = new DockPanel();
            Put(_historyStrip, System.Windows.Controls.Dock.Top, said);
            _find.Style = (Style)FindResource("RodaTextBox");
            var find = Hinted(_find, "Search in this chat");
            find.Margin = new Thickness(16, 8, 16, 4);
            find.SetBinding(VisibilityProperty, new Binding(nameof(Visibility)) { Source = _find });
            _find.TextChanged += (s, e) => DrawMessages();
            Put(find, System.Windows.Controls.Dock.Top, said);

            var compose = new StackPanel();
            _drop = DropStrip();
            _drop.Visibility = Visibility.Collapsed;   // there while files are dragged over the window
            compose.Children.Add(_drop);
            compose.Children.Add(_waiting);
            var line = new DockPanel();
            _send.Margin = new Thickness(14, 0, 0, 0);
            _send.Padding = new Thickness(16, 6, 16, 6);
            Put(_send, System.Windows.Controls.Dock.Right, line);
            _input.Style = (Style)FindResource("RodaTextBox");
            _input.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { e.Handled = true; Send(); }
                else if (e.Key == Key.Escape && _editing != null) { e.Handled = true; EndEdit(); }
            };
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
            _attach.Margin = new Thickness(0, 0, 4, 0);
            _attach.SetBinding(ForegroundProperty, new Binding(nameof(Foreground)) { Source = _input });
            var field = Hinted(_input, "Write a message");
            field.Children.Add(_attach);
            line.Children.Add(field);
            compose.Children.Add(line);
            compose.Margin = new Thickness(12, 9, 12, 9);
            Put(Panel(compose, "RodaBarBack", true, true, true, true), System.Windows.Controls.Dock.Bottom, right);

            _column.SetResourceReference(BackgroundProperty, "MenuBackgroundGradient");
            Put(_column, System.Windows.Controls.Dock.Right, said);

            _messages.Margin = new Thickness(24, 4, 24, 12);
            _scroll.Content = _messages;
            // Messages widen with the window: three quarters of the chat, never less than 480
            Resources["SomeMessageWidth"] = 480.0;
            _scroll.SizeChanged += (s, e) => Resources["SomeMessageWidth"] = Math.Max(480, e.NewSize.Width * 0.75);
            _scroll.ScrollChanged += (s, e) => QueueOlder();
            var chat = new Grid();
            chat.Children.Add(_scroll);
            _stage.SetResourceReference(BackgroundProperty, "SettingsTextBoxBackground");
            chat.Children.Add(_stage);
            said.Children.Add(chat);
            right.Children.Add(Panel(said, "SettingsTextBoxBackground", true, true, true, false));
            body.Children.Add(right);
            root.Children.Add(metal);

            AllowDrop = true;
            PreviewDragOver += (s, e) => DragFiles(e, false);
            PreviewDrop += (s, e) => DragFiles(e, true);
            // Also raised between two parts of the window
            PreviewDragLeave += (s, e) =>
            {
                var at = e.GetPosition(this);
                if (at.X <= 0 || at.Y <= 0 || at.X >= ActualWidth || at.Y >= ActualHeight) _drop.Visibility = Visibility.Collapsed;
            };
        }

        /// <summary>A part of the window with its own frame, and which of its sides keep a gap.</summary>
        private DecoBorder Panel(UIElement child, string background, bool left, bool top, bool right, bool bottom)
        {
            var panel = new DecoBorder { Child = child, CornerRadius = new CornerRadius(6), ClipContent = true, BorderThickness = new Thickness(1) };
            panel.SetResourceReference(Border.BackgroundProperty, background);
            panel.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            _panels.Add((panel, left, top, right, bottom));
            return panel;
        }

        /// <summary>A button of the strip: a picture over a word.</summary>
        private Button AreaButton(string icon, string word, Action click)
        {
            var b = new Button { Style = (Style)FindResource("RodaButtonStyle"), Width = 62, MinWidth = 0, MinHeight = 52, Padding = new Thickness(1, 6, 1, 5), Margin = new Thickness(0, 5, 0, 0), ToolTip = word };
            var words = new StackPanel { Width = 56 };
            words.Children.Add(IconSets.Icon(icon));
            words.Children.Add(new TextBlock { Text = word, FontSize = RodaFonts.NoteSize, TextAlignment = TextAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) });
            b.Content = words;
            b.Click += (s, e) => click();
            System.Windows.Automation.AutomationProperties.SetName(b, word);
            return b;
        }

        private void DrawStrip()
        {
            _strip.Children.Clear();
            _awake = Awake();
            void One(SomeRoomModel.Area area)
            {
                var b = AreaButton(area?.Icon ?? IconSets.GroupAll, area?.Name ?? Text("All"), () => _model.Show(area));
                var words = (StackPanel)b.Content;
                if (_model.Shown == area)
                {
                    // You are here (2903A)
                    b.SetResourceReference(BackgroundProperty, "RodaBarActive");
                    b.SetResourceReference(BorderBrushProperty, "RodaBarAmber");
                    ((TextBlock)words.Children[1]).FontWeight = FontWeights.Bold;
                }
                if (area?.Timed == true)
                {
                    bool active = _model.Active(area);
                    words.Children.RemoveAt(0);
                    words.Children.Insert(0, HoursDial.Ring(area, active));
                    if (!area.Off)
                    {
                        if (!active) ((TextBlock)words.Children[1]).SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                        b.ToolTip = Now(area) ?? Text($"{area.Name} is active from {HoursDial.Clock(area.From)} to {HoursDial.Clock(area.To)}.");
                        System.Windows.Automation.AutomationProperties.SetName(b, area.Name + ", " + b.ToolTip);
                    }
                }
                if (area?.Off == true)
                {
                    words.Children[0].Opacity = 0.45;
                    var off = Muted(Text("Off"));
                    off.TextAlignment = TextAlignment.Center;
                    words.Children.Add(off);
                    System.Windows.Automation.AutomationProperties.SetName(b, area.Name + ", " + Text("Off"));
                }
                int unread = _model.UnreadIn(area);
                if (unread > 0)
                {
                    var badge = Badge(unread, false);
                    badge.HorizontalAlignment = HorizontalAlignment.Right;
                    badge.VerticalAlignment = VerticalAlignment.Top;
                    b.Content = null;
                    var over = new Grid();
                    over.Children.Add(words);
                    over.Children.Add(badge);
                    b.Content = over;
                }
                if (area != null)
                {
                    b.ContextMenu = new ContextMenu();
                    var turn = new MenuItem { Header = Text(area.Off ? "Turn on" : "Turn off") };
                    turn.Click += (s, e) => _model.TurnArea(area, area.Off);
                    var change = new MenuItem { Header = Text("Groups") + "..." };
                    change.Click += (s, e) => ShowAreas(area);
                    b.ContextMenu.Items.Add(turn);
                    if (Now(area) != null)
                    {
                        var longer = new MenuItem { Header = Text("One more hour") };
                        longer.Click += (s, e) => _model.OneMoreHour(area);
                        b.ContextMenu.Items.Add(longer);
                    }
                    b.ContextMenu.Items.Add(change);
                }
                _strip.Children.Add(b);
            }
            One(null);
            foreach (var area in _model.Areas) One(area);
        }

        /// <summary>That a group rests, or is kept active past its hours; null when its hours are as usual.</summary>
        private static string Now(SomeRoomModel.Area area)
        {
            var now = DateTime.Now;
            if (area.Extended(now)) return Text($"{area.Name} is active until {HoursDial.Clock((int)area.AwakeUntil.Value.TimeOfDay.TotalMinutes)}.");
            if (area.Off || area.Active(now)) return null;
            if (area.Wakes(now) is not { } wakes) return Text($"{area.Name} is resting.");
            string day = wakes.Date == now.Date ? "" : Text(DayNames[(int)wakes.DayOfWeek]) + " ";
            return Text($"{area.Name} is resting until {day + HoursDial.Clock(area.From)}.");
        }

        private static readonly string[] DayNames = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };
        private static readonly string[] DayHeads = { "Su", "Mo", "Tu", "We", "Th", "Fr", "Sa" };

        /// <summary>When a group is active: always, or in the hours of the dial on the chosen days.</summary>
        private UIElement HoursOf(SomeRoomModel.Area area, Action redraw)
        {
            var all = new StackPanel();
            var timed = new CheckBox { Content = Text("Only at set hours"), IsChecked = area.Timed, Margin = new Thickness(0, 3, 0, 3) };
            timed.SetResourceReference(ForegroundProperty, "MenuItemForeground");
            RoutedEventHandler timedChanged = (s, e) =>
            {
                area.Timed = timed.IsChecked == true;
                area.AwakeUntil = null;
                _model.AreaChanged();
                redraw();
            };
            timed.Checked += timedChanged;
            timed.Unchecked += timedChanged;
            all.Children.Add(timed);
            if (!area.Timed) return all;

            var row = new DockPanel { Margin = new Thickness(0, 6, 0, 0) };
            var dial = new HoursDial(area);
            Put(dial, System.Windows.Controls.Dock.Left, row);
            var beside = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) };
            var times = new TextBlock { FontSize = RodaFonts.LargeSize, FontWeight = FontWeights.Bold };
            void Times() => times.Text = Text($"{HoursDial.Clock(area.From)} to {HoursDial.Clock(area.To)}");
            Times();
            beside.Children.Add(times);
            var rests = Muted(Text("Outside these hours the group rests. Messages still arrive, but they are not counted as unread and the chats leave \"All\"."), RodaFonts.MediumSize);
            rests.TextWrapping = TextWrapping.Wrap;
            rests.Margin = new Thickness(0, 4, 0, 0);
            beside.Children.Add(rests);
            row.Children.Add(beside);
            dial.Moved += Times;
            dial.Settled += _model.AreaChanged;
            all.Children.Add(row);

            var days = new WrapPanel { Margin = new Thickness(0, 10, 0, 0) };
            for (int i = 1; i <= 7; i++)
            {
                var day = (DayOfWeek)(i % 7);
                var b = new Button { Style = (Style)FindResource("RodaSegment"), Content = Text(DayHeads[(int)day]), Width = 38, MinWidth = 0, Height = 28, Padding = new Thickness(0), Margin = new Thickness(0, 0, 4, 0), HorizontalContentAlignment = HorizontalAlignment.Center };
                void Look()
                {
                    bool on = area.Days.Contains(day);
                    b.SetResourceReference(BackgroundProperty, on ? "RodaBarActive" : "SettingsTextBoxBackground");
                    b.SetResourceReference(BorderBrushProperty, on ? "RodaBarAmber" : "RodaBarLine");
                    b.FontWeight = on ? FontWeights.Bold : FontWeights.Normal;
                    b.ToolTip = Text(DayNames[(int)day]);
                    System.Windows.Automation.AutomationProperties.SetName(b, b.ToolTip + ", " + Text(on ? "On" : "Off"));
                }
                Look();
                b.Click += (s, e) =>
                {
                    if (!area.Days.Remove(day)) area.Days.Add(day);
                    Look();
                    _model.AreaChanged();
                };
                days.Children.Add(b);
            }
            all.Children.Add(days);
            return all;
        }

        /// <summary>Your groups to the left, the picked one's settings to the right. Every change counts at once.</summary>
        private void ShowAreas(SomeRoomModel.Area picked)
        {
            var dialog = Dialog(Text("Groups"));
            dialog.Width = 560;
            picked ??= _model.Areas.FirstOrDefault();
            (SomeRoomModel.Area Area, int At)? removed = null;
            var settings = new StackPanel { Margin = new Thickness(16, 12, 14, 14) };
            var list = new StackPanel();
            var side = new DockPanel { Width = 168, Margin = new Thickness(12), MinHeight = 250 };
            var add = Btn("New group", () =>
            {
                picked = _model.AddArea(Text("New group"), IconSets.GroupHome);
                removed = null;
                List();
                Settings(true);
            });
            add.Margin = new Thickness(0, 10, 0, 0);
            Put(add, System.Windows.Controls.Dock.Bottom, side);
            side.Children.Add(new ScrollViewer { Content = list, VerticalAlignment = VerticalAlignment.Top, MaxHeight = 330, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

            void List() => Roda.Common.IconFrame.KeepKeyboard(list, DrawList);

            void DrawList()
            {
                list.Children.Clear();
                foreach (var area in _model.Areas)
                {
                    var line = new DockPanel();
                    var icon = IconSets.Icon(area.Icon);
                    icon.Margin = new Thickness(0, 0, 9, 0);
                    Put(icon, System.Windows.Controls.Dock.Left, line);
                    line.Children.Add(new TextBlock { Text = area.Name, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                    var row = new Button { Style = (Style)FindResource("RodaSegment"), Content = line, Padding = new Thickness(8, 5, 8, 5), HorizontalContentAlignment = HorizontalAlignment.Stretch };
                    if (area == picked)
                    {
                        row.SetResourceReference(BackgroundProperty, "RodaAccent");
                        row.SetResourceReference(ForegroundProperty, "SettingsTextBoxBackground");
                        icon.SetResourceReference(ForegroundProperty, "SettingsTextBoxBackground");
                    }
                    System.Windows.Automation.AutomationProperties.SetName(row, area.Name);
                    row.Click += (s, e) => { picked = area; List(); Settings(); };
                    list.Children.Add(row);
                }
            }

            void Settings(bool fresh = false) => Roda.Common.IconFrame.KeepKeyboard(settings, () => DrawSettings(fresh));

            void DrawSettings(bool fresh)
            {
                settings.Children.Clear();
                if (removed is var (gone, was))
                {
                    var back = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
                    var undo = Btn("Undo", () =>
                    {
                        // An account put elsewhere since stays there
                        gone.Accounts.RemoveAll(id => _model.AreaOf(id) != null);
                        _model.PlaceArea(gone, was);
                        (picked, removed) = (gone, null);
                        List();
                        Settings();
                    });
                    undo.Margin = new Thickness(12, 0, 0, 0);
                    Put(undo, System.Windows.Controls.Dock.Right, back);
                    back.Children.Add(new TextBlock { Text = Text($"{gone.Name} is removed. Its accounts and chats are kept."), TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Center });
                    settings.Children.Add(back);
                }
                if (picked == null)
                {
                    settings.Children.Add(new TextBlock { Text = Text("Put your accounts into groups of your own, like Work and Play. Each group can be shown, or turned off, by itself."), TextWrapping = TextWrapping.Wrap });
                    return;
                }
                var area = picked;
                void Label(string english, double above = 14) => settings.Children.Add(new TextBlock { Text = Text(english), FontWeight = FontWeights.Bold, Margin = new Thickness(0, above, 0, 4) });

                Label("Name", 0);
                var name = new TextBox { Text = area.Name, Padding = new Thickness(4) };
                System.Windows.Automation.AutomationProperties.SetName(name, Text("Name"));
                name.TextChanged += (s, e) =>
                {
                    if (name.Text.Trim().Length == 0) return;
                    area.Name = name.Text.Trim();
                    _model.AreaChanged();
                    List();
                };
                settings.Children.Add(name);
                if (fresh) Dispatcher.BeginInvoke(new Action(() => { name.Focus(); name.SelectAll(); }));

                Label("Icon");
                var icons = new WrapPanel();
                foreach (var (icon, word) in new[] { (IconSets.GroupHome, "Home"), (IconSets.GroupWork, "Work"), (IconSets.GroupPlay, "Play"), (IconSets.GroupPeople, "People"),
                    (IconSets.GroupHeart, "Heart"), (IconSets.GroupStar, "Star"), (IconSets.GroupMusic, "Music"), (IconSets.GroupMask, "Mask") })
                {
                    var b = new Button { Style = (Style)FindResource("RodaSegment"), Content = IconSets.Icon(icon), Width = 34, MinWidth = 0, Height = 30, Padding = new Thickness(0), Margin = new Thickness(0, 0, 3, 0), HorizontalContentAlignment = HorizontalAlignment.Center };
                    Called(b, word);
                    if (icon == area.Icon)
                    {
                        b.SetResourceReference(BackgroundProperty, "RodaBarActive");
                        b.SetResourceReference(BorderBrushProperty, "RodaBarAmber");
                    }
                    b.Click += (s, e) => { area.Icon = icon; _model.AreaChanged(); List(); Settings(); };
                    icons.Children.Add(b);
                }
                settings.Children.Add(icons);

                Label("Accounts");
                foreach (var a in _model.Ordered)
                {
                    string service = _model.ProtocolName(a.Protocol), full = a.Title == service ? service : service + ", " + a.Title;
                    var words = new TextBlock { TextTrimming = TextTrimming.CharacterEllipsis };
                    words.Inlines.Add(full);
                    if (_model.AreaOf(a.Id) is { } other && other != area)
                    {
                        var now = new System.Windows.Documents.Run("   " + Text($"now in {other.Name}"));
                        now.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "RodaMuted");
                        words.Inlines.Add(now);
                    }
                    var tick = new CheckBox { Content = words, IsChecked = area.Accounts.Contains(a.Id), Margin = new Thickness(0, 3, 0, 3) };
                    tick.SetResourceReference(ForegroundProperty, "MenuItemForeground");
                    System.Windows.Automation.AutomationProperties.SetName(tick, full);
                    RoutedEventHandler tickChanged = (s, e) => { _model.PutInArea(a.Id, tick.IsChecked == true ? area : null); Settings(); };
                    tick.Checked += tickChanged;
                    tick.Unchecked += tickChanged;
                    settings.Children.Add(tick);
                }
                if (_model.Accounts.Count == 0) settings.Children.Add(Muted(Text("No account yet. Add one in Settings."), RodaFonts.MediumSize));

                Label("Active");
                settings.Children.Add(HoursOf(area, () => Settings()));

                if (area.Off)
                {
                    var why = Muted(Text("Its accounts are signed off until you turn it on."), RodaFonts.MediumSize);
                    why.Margin = new Thickness(0, 12, 0, 0);
                    settings.Children.Add(why);
                }
                var does = new WrapPanel { Margin = new Thickness(0, 14, 0, 0) };
                does.Children.Add(Btn(area.Off ? "Turn on" : "Turn off", () => { _model.TurnArea(area, area.Off); Settings(); }));
                int at = _model.Areas.IndexOf(area);
                void Move(string english, string shape, int to, bool can)
                {
                    var b = Btn("", () => { _model.PlaceArea(area, to); List(); Settings(); });
                    b.Content = Mark(shape, "RodaBarText");
                    b.MinWidth = 0;
                    b.IsEnabled = can;
                    Called(b, english);
                    does.Children.Add(b);
                }
                Move("Move up", UpArrow, at - 1, at > 0);
                Move("Move down", OpenFold, at + 1, at < _model.Areas.Count - 1);
                does.Children.Add(Btn("Remove group", () =>
                {
                    removed = (area, at);
                    _model.RemoveArea(area);
                    picked = _model.Areas.ElementAtOrDefault(Math.Min(at, _model.Areas.Count - 1));
                    List();
                    Settings();
                }));
                settings.Children.Add(does);
            }

            List();
            Settings();
            var both = new DockPanel();
            Put(Band(side, null, new Thickness(0), new Thickness(0, 0, 1, 0)), System.Windows.Controls.Dock.Left, both);
            both.Children.Add(settings);
            dialog.Content = both;
            dialog.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { e.Handled = true; dialog.Close(); } };
            dialog.ShowDialog();
        }

        /// <summary>A button that is a picture only: flat until the pointer is on it.</summary>
        private Button Glyph(string english, UIElement picture, Action click)
        {
            var b = new Button { Style = (Style)FindResource("RodaIconButton"), Content = picture, Width = 34, Height = 24 };
            b.Click += (s, e) => click();
            Called(b, english);
            return b;
        }

        internal static void Called(Button button, string english)
        {
            button.ToolTip = Text(english);
            System.Windows.Automation.AutomationProperties.SetName(button, Text(english));
        }

        internal static System.Windows.Shapes.Path Mark(string shape) => Mark(shape, "RodaIconInk");

        /// <summary>A drawing that is not on a picture button takes the colour of the words beside it, as <paramref name="ink"/>.</summary>
        private static System.Windows.Shapes.Path Mark(string shape, string ink)
        {
            var mark = new System.Windows.Shapes.Path { Data = Geometry.Parse(shape), StrokeThickness = 1.1, Width = 11, Height = 11 };
            mark.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, ink);
            return mark;
        }

        private static void Put(UIElement child, System.Windows.Controls.Dock side, DockPanel into)
        {
            DockPanel.SetDock(child, side);
            into.Children.Add(child);
        }

        /// <summary>A strip of the window: the theme's metal, with a line towards its neighbour.</summary>
        internal static Border Band(UIElement child, string background, Thickness padding, Thickness line)
        {
            var band = new Border { Child = child, Padding = padding, BorderThickness = line };
            if (background != null) band.SetResourceReference(Border.BackgroundProperty, background);
            band.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return band;
        }

        /// <summary>A field with its purpose written in it until something is typed.</summary>
        private static Grid Hinted(TextBox field, string english)
        {
            var hint = Muted(Text(english), field.FontSize);
            hint.IsHitTestVisible = false;
            hint.Margin = new Thickness(field.Padding.Left + 3, 0, 0, 0);
            hint.VerticalAlignment = VerticalAlignment.Center;
            field.TextChanged += (s, e) => hint.Visibility = field.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
            System.Windows.Automation.AutomationProperties.SetName(field, Text(english));
            var grid = new Grid();
            grid.Children.Add(field);
            grid.Children.Add(hint);
            return grid;
        }

        private static UIElement DropStrip()
        {
            var edge = new System.Windows.Shapes.Rectangle { StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 4, 3 } };
            edge.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "RodaBarLine");
            var words = Muted(Text("Drop files here to attach, or paste a picture"), RodaFonts.MediumSize);
            words.HorizontalAlignment = HorizontalAlignment.Center;
            words.Margin = new Thickness(0, 9, 0, 9);
            var strip = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            strip.Children.Add(edge);
            strip.Children.Add(words);
            return strip;
        }

        private void ToggleFind()
        {
            bool open = _find.Visibility != Visibility.Visible;
            _find.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
            if (open) _find.Focus();
            else _find.Clear();
        }

        /// <summary>What the installed engine says it was built from; nothing for an engine that does not say.</summary>
        private static Dictionary<string, string> UsedVersions()
        {
            try
            {
                var file = Path.Combine(Path.GetDirectoryName(SomeRoomHost.EnginePath ?? "") ?? "", "versions.json");
                if (File.Exists(file)) return System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(file));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                ShellLogger.Warning("Garrio: cannot read the engine's versions: " + e.Message);
            }
            return new Dictionary<string, string>();
        }

        private void ShowAbout()
        {
            var dialog = Dialog(Text("About Garrio"));
            dialog.Width = 520;
            var panel = new StackPanel { Margin = new Thickness(16) };
            var used = UsedVersions();
            void Part(string heading) => panel.Children.Add(new TextBlock { Text = heading, FontSize = RodaFonts.LargeSize, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 8) });
            Button Link(string english, string address)
            {
                var open = Btn(english, () => ShellHelper.StartProcess(address));
                open.ToolTip = address;
                open.VerticalAlignment = VerticalAlignment.Center;
                open.Margin = new Thickness(12, 0, 0, 0);
                return open;
            }
            void By(string name, string what, string version, params Button[] links)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
                foreach (var link in links) Put(link, System.Windows.Controls.Dock.Right, row);
                var words = new StackPanel();
                words.Children.Add(new TextBlock { Text = used.TryGetValue(version, out var number) ? name + "  " + number : name, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap });
                var under = new TextBlock { Text = what, TextWrapping = TextWrapping.Wrap };
                under.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                words.Children.Add(under);
                row.Children.Add(words);
                panel.Children.Add(row);
            }
            By("libpurple", Text("Free chat software from the Pidgin project. It connects Garrio to WhatsApp, Messenger, Instagram, Discord, Slack and Microsoft Teams."), "libpurple",
                Link("Source code", "https://keep.imfreedom.org/pidgin/pidgin"), Link("Homepage", "https://pidgin.im"));
            Part(Text("What Garrio builds on"));
            By("whatsmeow", Text("WhatsApp, by Tulir Asokan"), "whatsmeow", Link("Source code", "https://github.com/tulir/whatsmeow"));
            By("purple3-whatsmeow", Text("The WhatsApp plugin, by Hermann Höhne"), "purple3-whatsmeow", Link("Source code", "https://codeberg.org/hoehermann/purple3-whatsmeow"));
            By("mautrix-meta", Text("Messenger and Instagram, by Tulir Asokan and contributors"), "mautrix-meta", Link("Source code", "https://github.com/mautrix/meta"));
            By("purple-gowhatsapp #316", Text("The Messenger and Instagram plugin is adapted from Herrie82's work"), "purple-gowhatsapp", Link("Source code", "https://github.com/hoehermann/purple-gowhatsapp/pull/316"));
            By("purple-discord", Text("Discord's sign-in and connection follow it, by Eion Robb"), "purple-discord", Link("Source code", "https://github.com/EionRobb/purple-discord"));
            By("slack-libpurple", Text("The Slack plugin follows it, by Dylan Simon and contributors"), "slack-libpurple", Link("Source code", "https://github.com/dylex/slack-libpurple"));
            By("mautrix-slack", Text("The Slack plugin follows it too, by Tulir Asokan and contributors"), "mautrix-slack", Link("Source code", "https://github.com/mautrix/slack"));
            By("purple-teams", Text("The Microsoft Teams plugin is ported from it, by Eion Robb"), "purple-teams", Link("Source code", "https://github.com/EionRobb/purple-teams"));
            By("AstraCalls, whatsmeow-voip", Text("WhatsApp calls are built on their code"), "", Link("Source code", "https://github.com/AstraOnlineWeb/AstraCalls"), Link("Voice codec", "https://github.com/fenleon/whatsmeow-voip"));
            By("ffmpeg", Text("Plays videos, and handles the picture in calls"), "ffmpeg", Link("Source code", "https://github.com/FFmpeg/FFmpeg"), Link("Homepage", "https://ffmpeg.org"));
            Part(Text("What we did ourselves"));
            By("Garrio", Text("The chat window, the Discord and Slack plugins, and additions to libpurple and to the WhatsApp, Messenger and Instagram plugins, by Erlbon"), "garrio-engine", Link("Source code", "https://github.com/Erlbon/Roda"));
            var close = Btn("Close", dialog.Close);
            close.IsCancel = close.IsDefault = true;
            close.HorizontalAlignment = HorizontalAlignment.Right;
            panel.Children.Add(close);
            dialog.Content = panel;
            dialog.ShowDialog();
        }

        private void ShowSettingsMenu()
        {
            var menu = new ContextMenu { PlacementTarget = _settings, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            void Item(string english, Action click, bool can = true)
            {
                var item = new MenuItem { Header = Text(english), IsEnabled = can };
                item.Click += (s, e) => click();
                menu.Items.Add(item);
            }
            Item("Accounts...", ShowAccounts, _model.Available);
            Item("Chat history...", OpenChatHistory);
            Item("Older chats...", AskSince);
            Item("About Garrio...", ShowAbout);
            menu.Items.Add(new Separator());
            // Off means off: the client goes too, or it starts the program again
            if (SomeRoomHost.Started) Item("Turn chats off", () => _ = SomeRoomHost.StopForChangeAsync());
            else Item("Turn chats on", SomeRoomHost.Start);
            menu.IsOpen = true;
        }

        private static void OpenChatHistory() =>
            (Program.Services?.GetService(typeof(Roda.Application.Interfaces.ISettingsUIService)) as Roda.Application.Interfaces.ISettingsUIService)?.Show("chathistory");

        private static string NamesFile => Path.Combine(Roda.Places.RodaFolder.LocalData, "garrio-names.json");

        private void ReadNames()
        {
            if (_model.Names.Count > 0 || !File.Exists(NamesFile)) return;
            try
            {
                foreach (var one in System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, string>>(File.ReadAllText(NamesFile)))
                    if (one.Key.Split('|', 2) is [var account, var id]) _model.Rename(account, id, one.Value);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                ShellLogger.Warning("Garrio: cannot read your names for people: " + e.Message);
            }
        }

        private void Rename(string account, string id, string name)
        {
            _model.Rename(account, id, name);
            try
            {
                Roda.Common.Helpers.AtomicFile.WriteAllText(NamesFile, System.Text.Json.JsonSerializer.Serialize(_model.Names));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                RodaMessage.Show(e.Message, "Garrio", RodaMessageImage.Warning);
            }
        }

        private void AskName(string account, string id, string now)
        {
            var dialog = Dialog(Text("Rename"));
            var panel = new StackPanel { Margin = new Thickness(14) };
            var name = new TextBox { Text = now, Margin = new Thickness(0, 0, 0, 8), Padding = new Thickness(4) };
            System.Windows.Automation.AutomationProperties.SetName(name, Text("Name"));
            panel.Children.Add(name);
            var note = new TextBlock { Text = Text("Only on this PC. Leave it empty to use the name the service gives."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
            note.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            panel.Children.Add(note);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var ok = Btn("OK", () =>
            {
                Rename(account, id, name.Text);
                dialog.Close();
            });
            ok.IsDefault = true;
            var cancel = Btn("Cancel", dialog.Close);
            cancel.IsCancel = true;
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            dialog.Content = panel;
            dialog.Loaded += (s, e) => { name.Focus(); name.SelectAll(); };
            dialog.ShowDialog();
        }

        private static string ListFile => Path.Combine(Roda.Places.RodaFolder.LocalData, "garrio-list.json");

        private sealed class ListChoices
        {
            public List<string> Favourites { get; set; } = new List<string>();
            public DateTime? Since { get; set; }
            public Dictionary<string, bool> Folds { get; set; } = new Dictionary<string, bool>();
            public List<string> Order { get; set; } = new List<string>();
            public Dictionary<string, bool> Rooms { get; set; } = new Dictionary<string, bool>();
        }

        private void ReadList()
        {
            if (_model.Favourites.Count + _model.Folds.Count + _model.Order.Count + _model.Rooms.Count > 0 || _model.Since != null || !File.Exists(ListFile)) return;
            try
            {
                var kept = System.Text.Json.JsonSerializer.Deserialize<ListChoices>(File.ReadAllText(ListFile));
                foreach (var room in kept.Rooms) _model.Rooms[room.Key] = room.Value;
                foreach (var key in kept.Favourites)
                    if (key.Split('|', 2) is [var account, var id]) _model.SetFavourite(account, id, true);
                _model.SetSince(kept.Since);
                _model.Order.AddRange(kept.Order);
                foreach (var fold in kept.Folds) _model.SetOpen(fold.Key, fold.Value);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or System.Text.Json.JsonException)
            {
                ShellLogger.Warning("Garrio: cannot read how you keep your list: " + e.Message);
            }
        }

        private void KeepList()
        {
            try
            {
                Roda.Common.Helpers.AtomicFile.WriteAllText(ListFile, System.Text.Json.JsonSerializer.Serialize(new ListChoices { Favourites = _model.Favourites.ToList(), Since = _model.Since, Folds = _model.Folds, Order = _model.Order, Rooms = _model.Rooms }));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                RodaMessage.Show(e.Message, "Garrio", RodaMessageImage.Warning);
            }
        }

        private void Favourite(string account, string id, bool on)
        {
            _model.SetFavourite(account, id, on);
            KeepList();
        }

        /// <summary>A tick for each room of a Discord server: the ticked ones are listed under it.</summary>
        private void ChooseRooms(SomeRoomModel.Account a, string server)
        {
            var dialog = Dialog(Text("Choose rooms"));
            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(new TextBlock { Text = server, FontSize = RodaFonts.LargeSize, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 4) });
            panel.Children.Add(new TextBlock { Text = Text("Only the rooms you tick are listed and counted as unread. You stay a member of the others."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
            var ticks = new StackPanel();
            foreach (var room in _model.RoomsOf(a, server))
            {
                var tick = new CheckBox { Content = new TextBlock { Text = room.Name, TextTrimming = TextTrimming.CharacterEllipsis }, IsChecked = room.Listed, Tag = room, Margin = new Thickness(0, 3, 8, 3) };
                System.Windows.Automation.AutomationProperties.SetName(tick, room.Name);
                ticks.Children.Add(tick);
            }
            panel.Children.Add(new ScrollViewer { Content = ticks, MaxHeight = 380, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var ok = Btn("OK", () =>
            {
                foreach (CheckBox tick in ticks.Children)
                {
                    var (id, _, listed) = ((string Id, string Name, bool Listed))tick.Tag;
                    if (tick.IsChecked != listed) _model.SetRoom(a.Id, id, !listed);
                }
                KeepList();
                dialog.Close();
            });
            ok.IsDefault = true;
            var cancel = Btn("Cancel", dialog.Close);
            cancel.IsCancel = true;
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            dialog.Content = panel;
            dialog.ShowDialog();
        }

        private void OlderFrom(DateTime? day)
        {
            _model.SetSince(day);
            KeepList();
        }

        private void AskSince()
        {
            var dialog = Dialog(Text("Older chats"));
            dialog.Width = 420;   // three buttons, longer in Norwegian
            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(new TextBlock { Text = Text("Chats with nothing newer than this date go into Older."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
            var day = new DatePicker { SelectedDate = _model.Since ?? DateTime.Today.AddDays(-30), DisplayDateEnd = DateTime.Today, Margin = new Thickness(0, 0, 0, 10) };
            System.Windows.Automation.AutomationProperties.SetName(day, Text("Date"));
            panel.Children.Add(day);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var ok = Btn("OK", () => { if (day.SelectedDate != null) OlderFrom(day.SelectedDate); dialog.Close(); });
            ok.IsDefault = true;
            var month = Btn("Last 30 days", () => { OlderFrom(null); dialog.Close(); });
            var cancel = Btn("Cancel", dialog.Close);
            cancel.IsCancel = true;
            buttons.Children.Add(ok);
            buttons.Children.Add(month);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            dialog.Content = panel;
            dialog.ShowDialog();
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
                ShellLogger.Warning("Garrio: cannot read the chats' activity: " + e.Message);
            }
        }

        private void KeepActivity()
        {
            _keptTouches = _model.Touches;
            try
            {
                Roda.Common.Helpers.AtomicFile.WriteAllText(ActivityFile, System.Text.Json.JsonSerializer.Serialize(_model.Touched));
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                ShellLogger.Warning("Garrio: cannot keep the chats' activity: " + e.Message);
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
            var open = _model.Selected;
            if (open != _draftFor)
            {
                _draftFor = open;
                _find.Visibility = Visibility.Collapsed;
                _find.Clear();
                _files.Clear();
                _replyTo = null;
                EndEdit();
                DrawWaiting();
            }
            bool whatsapp = _model.HasExtras(open);
            _send.IsEnabled = on && open != null && !_model.Sending(open);
            _input.IsEnabled = on && open != null;
            _attach.Visibility = whatsapp && _editing == null ? Visibility.Visible : Visibility.Collapsed;
            _attach.IsEnabled = on && whatsapp;
            _input.Padding = new Thickness(12, 2, whatsapp ? 32 : 12, 2);

            var strip = _model.HistoryStrip;
            _historyStrip.Visibility = strip == null || _model.Selected == null ? Visibility.Collapsed : Visibility.Visible;
            _historyText.Text = strip == null ? "" : Text(strip);
            _historyText.SetResourceReference(TextBlock.ForegroundProperty, _model.HistoryOpen ? "RodaMuted" : "RodaBarAmber");
            _historyButton.Visibility = _model.HistoryNeedsKey ? Visibility.Visible : Visibility.Collapsed;

            DrawStrip();
            DrawLeft();
            DrawHeader();
            DrawColumn();
            DrawMessages();
            QueueOlder();
            int connected = _model.Accounts.Count(a => a.Connected),
                attention = _model.Accounts.Count(a => a.NeedsAttention && _model.AreaOf(a.Id)?.Off != true) + _model.Prompts.Count;
            _status.Text = Text(connected == 1 ? "1 account connected" : $"{connected} accounts connected");
            _needs.Text = attention > 0 ? Text($"{attention} needs attention") : "";
            if (_model.Touches != _keptTouches) KeepActivity();
            OpenWaitingSignIns();
        }

        /// <summary>Nothing can be done with an account before its phone has scanned the code, or before Facebook or
        /// Instagram has been signed in to, so the code or the sign-in page opens by itself. Once: after Close it is behind "Show code..." or
        /// "Sign in...". A sign-in the site refused is not opened by itself: its reason is read first.</summary>
        private void OpenWaitingSignIns()
        {
            bool OnTheWeb(SomeRoomModel.Account a) => WebSignIn.For(a.Protocol) != null && a.NeedsPassword && !a.PasswordRejected;
            foreach (var a in _model.Accounts)
            {
                if (a.Connected) _signInShown.Remove(a.Id);
                else if ((a.LinkQr != null || OnTheWeb(a)) && _signInShown.Add(a.Id))
                {
                    var account = a;
                    // Opened after this redraw: a dialog runs its own message loop. The code may be gone by then
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        if (!_model.Accounts.Contains(account)) return;
                        if (account.LinkQr != null) ShowLinkCode(account);
                        else if (OnTheWeb(account)) SignIn(account);
                    }));
                }
            }
        }

        private static System.Windows.Shapes.Ellipse Dot(string brush, string state)
        {
            var dot = new System.Windows.Shapes.Ellipse { Width = 8, Height = 8, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, ToolTip = Text(state) };
            dot.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, brush);
            System.Windows.Automation.AutomationProperties.SetName(dot, (string)dot.ToolTip);
            return dot;
        }

        /// <summary>Unread, as a pill; the other way round on the chosen row.</summary>
        private static Border Badge(int unread, bool chosen)
        {
            var count = new TextBlock { Text = unread.ToString(), FontSize = RodaFonts.SmallSize, FontFamily = Roda.Common.RodaFonts.Small, HorizontalAlignment = HorizontalAlignment.Center };
            count.SetResourceReference(TextBlock.ForegroundProperty, chosen ? "RodaAccent" : "SettingsTextBoxBackground");
            var pill = new Border { Child = count, CornerRadius = new CornerRadius(9), MinWidth = 22, Height = 18, Padding = new Thickness(5, 1, 5, 0), VerticalAlignment = VerticalAlignment.Center };
            pill.SetResourceReference(Border.BackgroundProperty, chosen ? "SettingsTextBoxBackground" : "RodaAccent");
            return pill;
        }

        private Action _first;   // what Enter in the search box opens

        private void DrawLeft()
        {
            _into = _left;
            _left.Children.Clear();
            _favourites.Children.Clear();
            _left.Children.Add(_favourites);
            if (_model.Accounts.Count == 0)
                _left.Children.Add(new TextBlock { Text = Text("No account yet. Add one in Settings."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 12, 18, 0) });
            // A login question names no account
            foreach (var p in _model.Prompts)
            {
                var prompt = p;
                _left.Children.Add(new TextBlock { Text = Text(p.Title), TextWrapping = TextWrapping.Wrap, Foreground = Brushes.DarkOrange, Margin = new Thickness(18, 8, 18, 0) });
                var answer = Btn("Answer...", () => AskPrompt(prompt));
                answer.HorizontalAlignment = HorizontalAlignment.Left;
                answer.Margin = new Thickness(18, 3, 0, 0);
                _left.Children.Add(answer);
            }
            _first = null;
            string query = _search.Text.Trim();
            var shown = _model.Ordered.Where(_model.InView).ToList();
            if (_model.Shown is { } resting && shown.Count > 0 && Now(resting) is { } now)
            {
                var line = Muted(now, RodaFonts.MediumSize);
                line.TextWrapping = TextWrapping.Wrap;
                line.Margin = new Thickness(18, 8, 18, 0);
                _left.Children.Insert(0, line);
                var longer = Btn("One more hour", () => _model.OneMoreHour(resting));
                longer.HorizontalAlignment = HorizontalAlignment.Left;
                longer.Margin = new Thickness(18, 6, 0, 2);
                _left.Children.Insert(1, longer);
            }
            foreach (var a in shown) DrawAccount(a, query);
            if (_model.Shown is { } area && shown.Count == 0)
            {
                _left.Children.Add(new TextBlock { Text = Text(area.Off ? $"{area.Name} is off. Its accounts are signed off." : $"No account in {area.Name} yet."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(18, 12, 18, 0) });
                var fix = area.Off ? Btn("Turn on", () => _model.TurnArea(area, true)) : Btn("Choose accounts...", () => ShowAreas(area));
                fix.HorizontalAlignment = HorizontalAlignment.Left;
                fix.Margin = new Thickness(18, 8, 0, 0);
                _left.Children.Add(fix);
                return;
            }
            if (_favourites.Children.Count > 0)
            {
                bool open = _model.IsOpen("favourites", true);
                int unread = _model.Conversations.Where(c => _model.IsFavourite(c.AccountId, c.Id) && !_model.LeftOut(c) && shown.Any(a => a.Id == c.AccountId)).Sum(c => c.Unread);
                if (!open) _favourites.Children.Clear();
                var label = Fold("favourites", Text("Favourites"), open, Muted(Text("Favourites"), RodaFonts.MediumSize), !open && unread > 0 ? Badge(unread, false) : null, 10);
                label.Margin = new Thickness(0, 8, 0, 0);
                _favourites.Children.Insert(0, label);
            }
            if (query.Length > 0 && _first == null) _left.Children.Add(Muted(Text("No match"), RodaFonts.MediumSize));
        }

        /// <summary>A service's part of the list: its chats, the latest written in first, with groups, Discord's servers,
        /// what Messenger keeps apart and the older chats in folders. A search shows all that matches, unfolded.</summary>
        private void DrawAccount(SomeRoomModel.Account a, string query)
        {
            bool searching = query.Length > 0;
            var chats = _model.ChatsOf(a, query);
            if (!searching) chats.RemoveAll(_model.LeftOut);
            var groups = !_model.Extras(a.Protocol) ? new List<(string Id, string Name, int Members)>() : a.Groups
                .Where(g => (!searching || g.Name.Contains(query, StringComparison.OrdinalIgnoreCase)) && _model.Conversations.All(c => c.AccountId != a.Id || c.Id != g.Id))
                .OrderBy(g => g.Name, StringComparer.CurrentCultureIgnoreCase).Select(g => (g.Id, g.Name, g.Members)).ToList();
            var people = _model.PeopleOf(a, query);
            if (searching && chats.Count + groups.Count + people.Count == 0) return;

            void Chat(SomeRoomModel.Conversation c, string title, double indent) => Add(a, c.Id, title, c, "", () =>
            {
                // Found by a search and opened: it belongs in the list again
                if (_model.LeftOut(c))
                {
                    _model.ListAgain(c);
                    KeepList();
                }
                _model.Select(c);
            }, indent);
            void Group((string Id, string Name, int Members) g, double indent) => Add(a, g.Id, _model.NameOf(a.Id, g.Id, g.Name), null,
                g.Members > 0 ? Text($"{g.Members} members") : "", () => _model.OpenById(a.Id, g.Id), indent);
            void Person(string id, string name) => Add(a, id, name, null, SomeRoomModel.Number(id), () => _model.OpenChat(a.Id, id));

            var section = new StackPanel { Background = Brushes.Transparent, Margin = new Thickness(0, 8, 0, 0) };
            _into = section;
            // Favourites stand above all services, also above a closed one
            if (!searching)
            {
                bool Pinned(string id) => _model.IsFavourite(a.Id, id);
                foreach (var c in chats.Where(c => Pinned(c.Id))) Chat(c, c.Title, 18);
                foreach (var g in groups.Where(g => Pinned(g.Id))) Group(g, 18);
                foreach (var p in a.Contacts.Where(p => Pinned(p.Id) && !_model.HasChat(a.Id, p.Id)))
                    Person(p.Id, _model.NameOf(a.Id, p.Id, p.Name));
                chats.RemoveAll(c => Pinned(c.Id));
                groups.RemoveAll(g => Pinned(g.Id));
            }

            bool open = searching || _model.IsOpen(a.Id, true);
            int unread = chats.Sum(c => c.Unread);
            var words = new StackPanel { Orientation = Orientation.Horizontal };
            words.Children.Add(Light(a, a.Connected ? "Connected" : a.NeedsAttention ? "Needs attention" : "Not connected"));
            string service = _model.ProtocolName(a.Protocol).ToUpper();
            if (_model.Accounts.Count(x => x.Protocol == a.Protocol) > 1) service += ", " + a.Title;
            words.Children.Add(Muted(service, RodaFonts.MediumSize));
            var grip = Mark(Grip, "RodaBarText");
            grip.VerticalAlignment = VerticalAlignment.Center;
            var heading = Fold(a.Id, service, open, words, !open && unread > 0 ? Badge(unread, false) : grip, 10);
            // Flat at rest: the grip shows under the pointer, as the row's frame does
            grip.Opacity = 0;
            heading.MouseEnter += (s, e) => grip.Opacity = 1;
            heading.MouseLeave += (s, e) => grip.Opacity = 0;
            Draggable(heading, section, a);
            section.Children.Add(heading);
            _left.Children.Add(section);
            DrawTrouble(a);
            if (!open) return;

            if (searching)
            {
                foreach (var c in chats) Chat(c, c.Title, 18);
                foreach (var (id, name) in people) Person(id, name);
                foreach (var g in groups) Group(g, 18);
                return;
            }

            var placed = chats.Select(c => (Chat: c, At: _model.Place(a, c))).ToList();
            // A server's channels, and what Messenger keeps apart, stay in their folder however old they are
            bool Apart((string Folder, bool Ours, string Title) at) => at.Folder.Length > 0 && !(at.Ours && at.Folder == "Groups");
            var older = placed.Where(p => !Apart(p.At) && _model.Older(p.Chat)).ToList();
            var fresh = placed.Where(p => Apart(p.At) || !_model.Older(p.Chat)).ToList();

            void Folder(string key, string name, bool byDefault, List<(SomeRoomModel.Conversation Chat, (string Folder, bool Ours, string Title) At)> rows, bool full = false, int more = 0, Action rest = null, bool empty = false)
            {
                if (rows.Count + more == 0 && !empty) return;
                bool shown = _model.IsOpen(key, byDefault);
                int waiting = rows.Sum(p => p.Chat.Unread);
                var count = Muted((rows.Count + more).ToString(), RodaFonts.MediumSize);
                count.VerticalAlignment = VerticalAlignment.Center;
                section.Children.Add(Fold(key, name, shown, Muted(name, RodaFonts.MediumSize), !shown && waiting > 0 ? Badge(waiting, false) : count, 22));
                if (!shown) return;
                foreach (var p in rows) Chat(p.Chat, full ? p.Chat.Title : p.At.Title, 30);
                rest?.Invoke();
            }

            foreach (var p in fresh.Where(p => p.At.Folder.Length == 0)) Chat(p.Chat, p.At.Title, 18);
            Folder(a.Id + "/Groups", Text("Groups"), true, fresh.Where(p => p.At.Ours && p.At.Folder == "Groups").ToList(), more: groups.Count,
                rest: () => { foreach (var g in groups) Group(g, 30); });
            // A server lists the rooms you chose, also those nobody has written in yet
            var rooms = fresh.Where(p => !p.At.Ours).ToList();
            foreach (var server in _model.ServersOf(a))
            {
                var unopened = _model.RoomsOf(a, server).Where(r => r.Listed && !_model.IsFavourite(a.Id, r.Id) && !_model.HasChat(a.Id, r.Id)).ToList();
                Folder(a.Id + "/server/" + server, server, false, rooms.Where(p => p.At.Folder == server).ToList(), more: unopened.Count, empty: true, rest: () =>
                {
                    foreach (var r in unopened) Add(a, r.Id, r.Name, null, "", () => _model.OpenChat(a.Id, r.Id), 30);
                    var choose = Btn("Choose rooms...", () => ChooseRooms(a, server));
                    choose.HorizontalAlignment = HorizontalAlignment.Left;
                    choose.Margin = new Thickness(30, 6, 0, 6);
                    section.Children.Add(choose);
                });
            }
            foreach (var kept in new[] { "Message requests", "Archived", "Other", "Spam", "Stories" })
                Folder(a.Id + "/" + kept, Text(kept), false, fresh.Where(p => p.At.Ours && p.At.Folder == kept).ToList());
            Folder(a.Id + "/Older", Text("Older"), false, older, full: true);

            // Messenger and Instagram have no invitation links
            if (!a.Connected || !_model.Extras(a.Protocol) || WebSignIn.For(a.Protocol) != null) return;
            var join = Btn("Join a group...", () => AskGroupLink(a));
            join.HorizontalAlignment = HorizontalAlignment.Left;
            join.Margin = new Thickness(18, 6, 0, 6);
            section.Children.Add(join);
        }

        /// <summary>A line that folds what is under it: flat until the pointer is on it, as the rows are.</summary>
        private Button Fold(string key, string name, bool open, UIElement words, UIElement right, double indent)
        {
            var line = new DockPanel();
            var arrow = Mark(open ? OpenFold : ClosedFold, "RodaBarText");
            arrow.Margin = new Thickness(0, 0, 8, 0);
            arrow.VerticalAlignment = VerticalAlignment.Center;
            Put(arrow, System.Windows.Controls.Dock.Left, line);
            if (right != null) Put(right, System.Windows.Controls.Dock.Right, line);
            line.Children.Add(words);
            var fold = new Button
            {
                Style = (Style)FindResource("RodaSegment"), Content = new Border { Child = line, Padding = new Thickness(indent, 4, 16, 4) },
                Padding = new Thickness(0), BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            fold.Click += (s, e) => { _model.SetOpen(key, !open); KeepList(); };
            System.Windows.Automation.AutomationProperties.SetName(fold, name);
            return fold;
        }

        /// <summary>Services are dragged by their heading into the order you want; its menu does the same by keyboard.</summary>
        private void Draggable(Button heading, StackPanel section, SomeRoomModel.Account a)
        {
            const string format = "GarrioService";
            void MoveTo(string account, string to) { _model.Move(account, to); KeepList(); }
            Point? pressed = null;
            heading.PreviewMouseLeftButtonDown += (s, e) => pressed = e.GetPosition(heading);
            heading.PreviewMouseLeftButtonUp += (s, e) => pressed = null;
            heading.PreviewMouseMove += (s, e) =>
            {
                if (pressed is not Point from || e.LeftButton != MouseButtonState.Pressed) return;
                var moved = e.GetPosition(heading) - from;
                if (Math.Abs(moved.X) < SystemParameters.MinimumHorizontalDragDistance && Math.Abs(moved.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                pressed = null;
                DragDrop.DoDragDrop(heading, new DataObject(format, a.Id), DragDropEffects.Move);
            };
            section.AllowDrop = true;
            section.DragOver += (s, e) =>
            {
                if (!e.Data.GetDataPresent(format)) return;
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
            };
            section.Drop += (s, e) =>
            {
                if (e.Data.GetData(format) is not string account) return;
                e.Handled = true;
                MoveTo(account, a.Id);
            };
            var order = _model.Ordered;
            int at = order.IndexOf(a);
            var up = new MenuItem { Header = Text("Move up"), IsEnabled = at > 0 };
            up.Click += (s, e) => MoveTo(a.Id, order[at - 1].Id);
            var down = new MenuItem { Header = Text("Move down"), IsEnabled = at < order.Count - 1 };
            down.Click += (s, e) => MoveTo(a.Id, order[at + 1].Id);
            heading.ContextMenu = new ContextMenu();
            heading.ContextMenu.Items.Add(up);
            heading.ContextMenu.Items.Add(down);
        }

        /// <summary>What an account that is not connected needs, with the way out as a button.</summary>
        private void DrawTrouble(SomeRoomModel.Account a)
        {
            var account = a;
            string why;
            Button fix;
            // The password is then a sign-in on the site's own page, and the engine says in words why one was refused
            var web = WebSignIn.For(a.Protocol);
            if (a.NeedsAttention)
            {
                why = a.NeedsPassword && web != null ? Text(a.PasswordRejected ? a.Error : $"Sign in to {web.Site}")
                    : a.NeedsPassword ? Text(a.PasswordRejected ? "The password was not accepted." : "Needs its password.")
                    : a.LinkQr != null ? Text("Waiting to be linked to your phone.") : Text(a.Error);
                fix = a.NeedsPassword && web != null ? Btn("Sign in...", () => SignIn(account))
                    : a.NeedsPassword ? Btn("Password...", () => AskPassword(account))
                    : a.LinkQr != null ? Btn("Show code...", () => ShowLinkCode(account))
                    : Btn("Try again", () => _model.Retry(account.Id));
            }
            // 3949A: signed out here or on the phone, also after a restart, when only "not connected" is left to see
            else if (_model.Extras(a.Protocol) && (a.SignedOut || a.State == 0))
            {
                why = Text(a.SignedOut ? "Signed out" : "Not connected");
                fix = web != null ? Btn("Sign in...", () => SignIn(account)) : Btn("Link again...", () => LinkAgain(account));
            }
            else return;
            var line = new DockPanel { Margin = new Thickness(18, 2, 16, 0) };
            var mark = new Grid { Width = 34, Height = 34, Margin = new Thickness(0, 0, 13, 0), VerticalAlignment = VerticalAlignment.Top };
            var disc = new System.Windows.Shapes.Ellipse { Opacity = 0.4 };
            disc.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RodaBarLine");
            mark.Children.Add(disc);
            mark.Children.Add(new TextBlock { Text = "!", HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            Put(mark, System.Windows.Controls.Dock.Left, line);
            var words = Muted(why, RodaFonts.LargeSize);
            words.VerticalAlignment = VerticalAlignment.Center;
            line.Children.Add(words);
            _into.Children.Add(line);
            fix.HorizontalAlignment = HorizontalAlignment.Left;
            fix.Margin = new Thickness(65, 4, 0, 4);
            _into.Children.Add(fix);
        }

        private void Add(SomeRoomModel.Account a, string id, string title, SomeRoomModel.Conversation c, string under, Action open, double indent = 18)
        {
            _first ??= open;
            // Favourites sit above every service's list; a search shows each where it belongs
            var into = _search.Text.Trim().Length == 0 && _model.IsFavourite(a.Id, id) ? _favourites : _into;
            into.Children.Add(ChatRow(a, id, title, c, under, () => { open(); _search.Clear(); }, into == _favourites ? 18 : indent));
        }

        private UIElement ChatRow(SomeRoomModel.Account a, string id, string title, SomeRoomModel.Conversation c, string under, Action open, double indent)
        {
            bool chosen = c != null && c == _model.Selected;
            var line = new DockPanel { MinHeight = 34 };
            // A channel is shown as one (the approved design)
            bool channel = (c?.Group == true || c == null && title.StartsWith('#')) && (a.Protocol.Contains("slack") || a.Protocol.Contains("discord") || a.Protocol.Contains("irc"));
            var face = Face(a.Id, id, channel ? "#" : title, 34, chosen);
            face.Margin = new Thickness(0, 0, 13, 0);
            face.VerticalAlignment = VerticalAlignment.Center;
            Put(face, System.Windows.Controls.Dock.Left, line);
            if (c?.Unread > 0)
            {
                var badge = Badge(c.Unread, chosen);
                badge.Margin = new Thickness(8, 0, 0, 0);
                Put(badge, System.Windows.Controls.Dock.Right, line);
            }
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            var name = new TextBlock { Text = title, FontSize = RodaFonts.LargeSize, TextTrimming = TextTrimming.CharacterEllipsis };
            var when = c == null ? default : _model.LastActivity(c);
            if (when != default)
            {
                var top = new DockPanel();
                var time = Muted(Ago(when));
                time.Margin = new Thickness(8, 0, 0, 0);
                time.VerticalAlignment = VerticalAlignment.Center;
                if (chosen) time.SetResourceReference(TextBlock.ForegroundProperty, "SettingsTextBoxBackground");
                Put(time, System.Windows.Controls.Dock.Right, top);
                top.Children.Add(name);
                words.Children.Add(top);
            }
            else words.Children.Add(name);
            if (c != null && LastSaid(c) is { Length: > 0 } last)
            {
                var said = Muted(last, RodaFonts.MediumSize);
                said.TextWrapping = TextWrapping.NoWrap;
                said.TextTrimming = TextTrimming.CharacterEllipsis;
                if (chosen) said.SetResourceReference(TextBlock.ForegroundProperty, "SettingsTextBoxBackground");
                words.Children.Add(said);
            }
            else if (under.Length > 0) words.Children.Add(Muted(under));
            line.Children.Add(words);

            var fill = new Border { Child = line, Padding = new Thickness(indent, 6, 16, 6) };
            var row = new Button
            {
                Style = (Style)FindResource("RodaSegment"), Content = fill, Padding = new Thickness(0),
                BorderThickness = new Thickness(0), HorizontalContentAlignment = HorizontalAlignment.Stretch
            };
            if (chosen)
            {
                // You are here (2903A): the accent behind the row
                fill.SetResourceReference(Border.BackgroundProperty, "RodaAccent");
                name.SetResourceReference(TextBlock.ForegroundProperty, "SettingsTextBoxBackground");
            }
            row.Click += (s, e) => open();
            var rename = new MenuItem { Header = Text("Rename") + "..." };
            rename.Click += (s, e) => AskName(a.Id, id, title);
            bool favourite = _model.IsFavourite(a.Id, id);
            var pin = new MenuItem { Header = Text(favourite ? "Remove from favourites" : "Add to favourites") };
            pin.Click += (s, e) => Favourite(a.Id, id, !favourite);
            row.ContextMenu = new ContextMenu();
            row.ContextMenu.Items.Add(pin);
            row.ContextMenu.Items.Add(rename);
            System.Windows.Automation.AutomationProperties.SetName(row, title);
            return row;
        }

        /// <summary>A chat's last message on one line; "" while none is loaded.</summary>
        private static string LastSaid(SomeRoomModel.Conversation c)
        {
            if (c.Lines.Count == 0 || c.Lines[^1] is not { Deleted: false } line) return "";
            string words = string.Join(" ", (line.Text ?? "").Split((char[])null, 40, StringSplitOptions.RemoveEmptyEntries));
            if (words.Length == 0 && line.Attachments.Count > 0) words = IsPicture(line.Attachments[0].Name) ? Text("Photo") : line.Attachments[0].Name;
            return words.Length > 0 && line.Own ? Text($"You: {words}") : words;
        }

        /// <summary>The time today, the day this last week, else the date.</summary>
        private static string Ago(DateTime when) => when.Date == DateTime.Today ? when.ToString("HH:mm")
            : when.Date > DateTime.Today.AddDays(-7) ? when.ToString("ddd") : when.ToString("d MMM");

        /// <summary>A person's or group's picture in a circle; their initials when there is none.</summary>
        private FrameworkElement Face(string accountId, string id, string name, double size, bool chosen = false) =>
            Disc(LoadImage(_model.Picture(accountId, id)), name, size, chosen);

        internal static FrameworkElement Disc(ImageSource image, string name, double size, bool chosen = false)
        {
            var tile = new Grid { Width = size, Height = size, VerticalAlignment = VerticalAlignment.Top };
            var disc = new System.Windows.Shapes.Ellipse();
            tile.Children.Add(disc);
            if (image != null)
            {
                disc.Fill = new ImageBrush(image) { Stretch = Stretch.UniformToFill };
                return tile;
            }
            disc.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, chosen ? "SettingsTextBoxBackground" : "RodaBarLine");
            disc.Opacity = chosen ? 1 : 0.4;
            var initials = string.Concat((name ?? "").Split(' ', StringSplitOptions.RemoveEmptyEntries)
                .Where(word => char.IsLetter(word[0])).Take(2).Select(word => char.ToUpper(word[0])));
            if (name == "#") initials = "#";
            var letters = new TextBlock { Text = initials.Length > 0 ? initials : "#", FontSize = Math.Max(11, size * 0.38), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            if (chosen) letters.SetResourceReference(TextBlock.ForegroundProperty, "RodaAccent");
            tile.Children.Add(letters);
            return tile;
        }

        private ImageSource LoadImage(string path)
        {
            if (path == null) return null;
            if (_images.TryGetValue(path, out var kept)) return kept;
            return _images[path] = ReadPicture(path, 96);
        }

        internal static BitmapSource ReadPicture(string path, int width = 0)
        {
            if (path == null) return null;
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
                ShellLogger.Warning($"Garrio: cannot read the picture {Path.GetFileName(path)}: {e.Message}");
                return null;
            }
        }

        /// <summary>3945A: who is there and who types, under the chat's name.</summary>
        private void DrawHeader()
        {
            var c = _model.Selected;
            _title.Text = c == null ? Text("Pick a conversation, or search for someone.") : c.Title;
            _title.TextWrapping = c == null ? TextWrapping.Wrap : TextWrapping.NoWrap;
            _face.Content = c != null ? Face(c.AccountId, c.Id, c.Title, 40) : null;
            _face.Visibility = _info.Visibility = _findButton.Visibility = _rename.Visibility = _star.Visibility = c != null ? Visibility.Visible : Visibility.Collapsed;
            _voiceCall.Visibility = _videoCall.Visibility = _model.Calls(c) ? Visibility.Visible : Visibility.Collapsed;
            _voiceCall.IsEnabled = _videoCall.IsEnabled = _model.OnCall == null;
            if (c != null)
            {
                bool pinned = _model.IsFavourite(c.AccountId, c.Id);
                var star = Mark(Star);
                if (pinned) star.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RodaIconAmber");
                _star.Content = star;
                Called(_star, pinned ? "Remove from favourites" : "Add to favourites");
            }

            var under = new List<string>();
            if (c != null && _model.Accounts.FirstOrDefault(a => a.Id == c.AccountId) is { } account)
            {
                under.Add(_model.ProtocolName(account.Protocol));
                if (_model.AreaOf(account.Id) is { } area) under.Add(area.Name);
            }
            if (c != null && c.Typing.Count > 0)
            {
                var (name, recording) = c.Typing.Values.First();
                under.Add(!c.Group ? Text(recording ? "recording..." : "typing...")
                    : c.Typing.Count > 1 ? Text("Several people are typing...")
                    : recording ? Text($"{name} is recording...") : Text($"{name} is typing..."));
            }
            else if (c != null && !c.Group && c.Online) under.Add(Text("online"));
            else if (c != null && !c.Group && c.LastSeen is DateTime seen)
            {
                string day = seen.ToString("d"), time = seen.ToString("HH:mm");
                under.Add(seen.Date == DateTime.Today ? Text($"last seen today {time}") : Text($"last seen {day} {time}"));
            }
            _under.Text = string.Join(", ", under);
            _under.Visibility = under.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _under.SetResourceReference(TextBlock.ForegroundProperty, c?.Typing.Count > 0 ? "RodaAccent" : "RodaMuted");
        }

        /// <summary>"Info": a group's members (3948B), else who the person is.</summary>
        private void DrawColumn()
        {
            var c = _model.Selected;
            bool shown = _infoOpen && c != null;
            _column.Visibility = shown ? Visibility.Visible : Visibility.Collapsed;
            if (!shown) return;
            var list = new StackPanel();
            if (!c.Group)
            {
                var face = Face(c.AccountId, c.Id, c.Title, 72);
                face.HorizontalAlignment = HorizontalAlignment.Center;
                list.Children.Add(face);
                list.Children.Add(new TextBlock { Text = c.Title, FontSize = RodaFonts.LargeSize, FontWeight = FontWeights.Bold, TextWrapping = TextWrapping.Wrap, TextAlignment = TextAlignment.Center, Margin = new Thickness(0, 8, 0, 2) });
                var number = Muted(SomeRoomModel.Number(c.Id), RodaFonts.MediumSize);
                number.TextAlignment = TextAlignment.Center;
                list.Children.Add(number);
            }
            foreach (var m in c.Group && c.Members != null ? c.Members : new List<SomeRoomModel.Member>())
            {
                var member = m;
                string name = m.You ? Text("You") : m.Name;
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                var face = Face(c.AccountId, m.Id, name, 28);
                face.Margin = new Thickness(0, 0, 8, 0);
                Put(face, System.Windows.Controls.Dock.Left, row);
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

        /// <summary>Within a screen of the top, older lines are drawn, and when there are none the next older month is asked
        /// for; that goes on until there is something to scroll, also when a search leaves few lines. Near the bottom, newer
        /// lines are drawn again.</summary>
        private void QueueOlder()
        {
            if (_olderWaits) return;
            _olderWaits = true;
            // After the layout, which says how much there is to scroll
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, new Action(() =>
            {
                _olderWaits = false;
                if (_model.Selected is not { } c || !_scroll.IsVisible) return;
                int move = 0;
                if (_scroll.VerticalOffset < _scroll.ViewportHeight) move = Math.Min(RowCount / 2, _above);
                else if (_scroll.ScrollableHeight - _scroll.VerticalOffset < _scroll.ViewportHeight) move = -Math.Min(RowCount / 2, _below);
                else return;
                if (move != 0)
                {
                    _below += move;
                    _drawn.Revision = -1;
                    DrawMessages();
                }
                else if (_above == 0 && _scroll.VerticalOffset < _scroll.ViewportHeight) _model.LoadOlder(c);
            }));
        }

        private void DrawMessages()
        {
            var c = _model.Selected;
            string find = _find.Text.Trim();
            var shown = (c, _model.Revision, _model.HistoryOpen, find, _model.CanAskPhone(c));
            if (shown == _drawn) return;
            bool atEnd = _sending || c != _drawn.Conversation || find != _drawn.Find || (_below == 0 && c?.AskingPhone != true && _scroll.VerticalOffset >= _scroll.ScrollableHeight - 1);
            if (atEnd) _below = 0;
            // Lines may be added above: the one at the top of the view stays where it is
            double Top(UIElement row) => row.TranslatePoint(new Point(), _scroll).Y;
            var (first, firstRow) = atEnd ? default : _rows.FirstOrDefault(r => Top(r.Row) + r.Row.RenderSize.Height > 0);
            double was = firstRow == null ? 0 : Top(firstRow);
            _rows.Clear();
            _drawn = shown;
            Unplace();
            _videoSpots.Clear();
            DrawStage();
            // A new message or read mark redraws the list: the words marked stay marked
            var marked = FocusManager.GetFocusedElement(this) as TextBox;
            bool held = marked?.IsKeyboardFocused == true;
            _texts.Clear();
            _messages.Children.Clear();
            if (c == null || c.Lines.Count == 0) StopVideo();
            if (c == null) return;
            if (c.Lines.Count == 0)
            {
                if (!_model.HistoryOpen) return;   // what a closed history holds is not known; the strip says it is closed
                var none = Muted(Text("No messages from this chat are saved on this PC. New ones will show here."), RodaFonts.MediumSize);
                none.TextAlignment = TextAlignment.Center;
                none.Margin = new Thickness(0, 24, 0, 0);
                _messages.Children.Add(none);
                return;
            }
            var marks = SomeRoomModel.Marks(c).ToDictionary(m => m.Line);
            DateTime day = default;
            var lines = find.Length == 0 ? c.Lines : c.Lines.Where(l => l.Text.Contains(find, StringComparison.CurrentCultureIgnoreCase)).ToList();
            _above = Math.Max(0, lines.Count - _below - RowCount);
            if (_above == 0 && find.Length == 0) AddPhone(c);
            foreach (var l in lines.Skip(_above).Take(RowCount))
            {
                if (l.Time.Date != day)
                {
                    day = l.Time.Date;
                    var date = Muted(day == DateTime.Today ? Text("Today") : day == DateTime.Today.AddDays(-1) ? Text("Yesterday") : day.ToString("d MMM yyyy"), RodaFonts.MediumSize);
                    date.HorizontalAlignment = HorizontalAlignment.Center;
                    date.Margin = new Thickness(0, 12, 0, 0);
                    _messages.Children.Add(date);
                }
                var row = MessageRow(c, l, marks.TryGetValue(l, out var mark) ? MarkText(c, mark.Receipt, mark.ReadBy) : null);
                _rows.Add((l, row));
                _messages.Children.Add(row);
            }
            PlaceVideo();
            if (marked?.SelectionLength > 0 && marked.Tag is SomeRoomModel.Line line && _texts.TryGetValue(line, out var again))
            {
                again.Select(marked.SelectionStart, marked.SelectionLength);
                if (held) again.Focus();
                else FocusManager.SetFocusedElement(this, again);
            }
            if (atEnd) _scroll.ScrollToEnd();
            else if (_rows.Find(r => r.Line == first).Row is { } kept)
            {
                _scroll.UpdateLayout();
                _scroll.ScrollToVerticalOffset(_scroll.VerticalOffset + Top(kept) - was);
                _scroll.UpdateLayout();
            }
        }

        /// <summary>Above the oldest line: the way to the messages that are only on the phone.</summary>
        private void AddPhone(SomeRoomModel.Conversation c)
        {
            string says = c.AskingPhone ? Text("Asking your phone...") : c.PhoneHasNoMore ? Text("Your phone has no older messages.")
                : c.PhoneError.StartsWith("your phone did not answer", StringComparison.Ordinal) ? Text("Your phone did not answer. Open WhatsApp on it and try again.")
                : c.PhoneError.Length > 0 ? Text($"Could not get older messages: {c.PhoneError}") : "";
            if (!c.AskingPhone && _model.CanAskPhone(c))
            {
                var ask = Btn("Load older messages", () => _model.AskPhone(c));
                ask.HorizontalAlignment = HorizontalAlignment.Center;
                ask.Margin = new Thickness(0, 12, 0, 0);
                ask.ToolTip = Text("Gets up to 50 more from your phone, which must be online. Photos and files are named, and open on the phone.");
                _messages.Children.Add(ask);
            }
            if (says.Length == 0) return;
            var note = Muted(says, RodaFonts.MediumSize);
            note.TextAlignment = TextAlignment.Center;
            note.Margin = new Thickness(0, 6, 0, 0);
            _messages.Children.Add(note);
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
            var who = Muted(Sender(l.Own ? l.From : _model.NameOf(c.AccountId, l.SenderId, l.From)) + " " + l.Time.ToString("HH:mm") + (l.Edited && !l.Deleted ? ", " + Text("edited") : "") + (l.Failed ? "  " + Text("not sent") + (l.Reason.Length > 0 ? ": " + l.Reason : "") : l.Sending ? "  " + Text("sending...") : ""), RodaFonts.MediumSize);
            var side = l.Own ? HorizontalAlignment.Right : HorizontalAlignment.Left;
            who.HorizontalAlignment = side;
            who.Margin = new Thickness(6, 12, 6, 3);
            var box = new StackPanel { HorizontalAlignment = side };
            box.SetResourceReference(MaxWidthProperty, "SomeMessageWidth");
            var said = new StackPanel { Margin = new Thickness(18, 10, 18, 10) };
            box.Children.Add(who);
            var bubble = Bubble(said, l.Own);
            bubble.HorizontalAlignment = side;
            box.Children.Add(bubble);
            if (l.ReplyTo != null) said.Children.Add(QuoteBox(Sender(l.ReplyTo.From), l.ReplyTo.Text));
            // Status updates cannot be answered, nor can a line the engine gave no id (3941A)
            bool whatsapp = _model.HasExtras(c), answers = whatsapp && !l.Deleted && l.Id != null && c.Id != "status@broadcast";
            bool copies = l.Text.Length > 0 || l.Attachments.Any(CanCopy), deletes = _model.CanDelete(c, l), reacts = _model.CanReact(c, l), edits = _model.CanEdit(c, l);
            // Room in the bubble's upper right corner for its icons, so that they cover no words
            int icons = (reacts ? 1 : 0) + (edits ? 1 : 0) + (copies ? 1 : 0) + (deletes ? 1 : 0);
            if (Math.Max(icons, answers ? 1 : 0) is var room && room > 0) said.Margin = new Thickness(18, 10, 8 + 26 * room, 10);
            var links = SomeRoomModel.Links(l.Text);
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
                foreach (var (_, _, link) in links)
                {
                    var open = new MenuItem { Header = Text("Open link"), ToolTip = link };
                    if (links.Count > 1) open.Header = new TextBlock { Text = Text("Open link") + ": " + link, MaxWidth = 420, TextTrimming = TextTrimming.CharacterEllipsis };
                    open.Click += (s, e) => ShellHelper.StartProcess(link);
                    menu.Items.Add(open);
                }
                if (copies) Item("Copy message", () => CopyMessage(l));
                if (answers) Item("Reply", () => ReplyTo(l));
                if (edits) Item("Edit", () => EditLine(c, l));
                if (c.Group && !l.Own && l.SenderId.Length > 0)
                {
                    var rename = new MenuItem { Header = Text("Rename sender") + "..." };
                    rename.Click += (s, e) => AskName(c.AccountId, l.SenderId, _model.NameOf(c.AccountId, l.SenderId, l.From));
                    menu.Items.Add(rename);
                }
                return menu;
            }
            if (l.Text.Length > 0)
            {
                // A read-only box, not a label, so that words in it can be marked and copied
                var text = new TextBox
                {
                    Text = l.Text, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, Tag = l, MinHeight = 0, MinWidth = 0, FontSize = RodaFonts.LargeSize,
                    Background = Brushes.Transparent, BorderThickness = new Thickness(0), Padding = new Thickness(0)
                };
                text.SetBinding(ForegroundProperty, new Binding(nameof(Foreground)) { Source = this });
                if (l.Failed) text.Foreground = Brushes.DarkOrange;
                text.ContextMenu = Menu(text);
                _texts[l] = text;
                said.Children.Add(links.Count > 0 ? WithLinks(text, links) : text);
                // A reel plays in a window of Roda's own, only when asked: nothing is fetched from Facebook before
                if (SomeRoomModel.ReelLink(l.Text) is { } reel)
                {
                    var play = Corner("Play the video", "M2,1 L10,5.5 L2,10 Z", () =>
                        new Roda.FeatureDesktops.ReelWindow(Text("Video from Facebook"), reel) { Owner = this }.Show());
                    play.Width = 44;
                    play.Height = 26;
                    play.HorizontalAlignment = HorizontalAlignment.Left;
                    play.Margin = new Thickness(0, 6, 0, 0);
                    said.Children.Add(play);
                }
            }
            if (l.Deleted) said.Children.Add(new TextBlock { Text = Text("You deleted this message"), FontSize = RodaFonts.LargeSize, FontStyle = FontStyles.Italic, Opacity = 0.7 });
            bool sent = l.Own && !l.Failed && !l.Sending;
            foreach (var attachment in l.Attachments)
            {
                if ((PictureOf(c, attachment) ?? VideoOf(c, attachment)) is { } shown) said.Children.Add(shown);
                said.Children.Add(AttachmentRow(attachment, sent));
            }
            if (l.Reactions.Count > 0) box.Children.Add(Reactions(c, l, side));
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
                var face = Face(c.AccountId, l.SenderId, l.From, 28);
                face.Margin = new Thickness(0, 30, 8, 0);
                DockPanel.SetDock(face, Dock.Left);
                row.Children.Add(face);
            }
            var beside = new DockPanel { HorizontalAlignment = box.HorizontalAlignment };
            var hidden = new List<FrameworkElement>();
            Button pencil = null;
            if (answers)
            {
                var reply = Corner("Reply", "M5,1.5 L1.5,5 L5,8.5 M1.5,5 H7 C9,5 10,6.5 10,10", () => ReplyTo(l));
                reply.HorizontalAlignment = HorizontalAlignment.Right;
                reply.VerticalAlignment = VerticalAlignment.Bottom;
                reply.Margin = new Thickness(0, 0, 4, 2);
                bubble.Children.Add(reply);
                hidden.Add(reply);
            }
            if (icons > 0)
            {
                var corner = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(0, 2, 4, 0) };
                if (reacts)
                {
                    Button react = null;
                    react = Corner("React", "M5.5,0.5 A5,5 0 1 1 5.49,0.5 Z M3.7,3.8 V4.6 M7.3,3.8 V4.6 M3,6.8 Q5.5,9.4 8,6.8", () => PickReaction(c, l, react));
                    corner.Children.Add(react);
                }
                if (edits) corner.Children.Add(pencil = Corner("Edit", Pencil, () => EditLine(c, l)));
                if (copies)
                {
                    Button copy = null;
                    copy = Corner("Copy message", "M3.5,3.5 H10.5 V10.5 H3.5 Z M1,8 V1 H8", () => { if (CopyMessage(l)) Tick(copy); });
                    corner.Children.Add(copy);
                }
                if (deletes) corner.Children.Add(Corner("Delete for everyone", "M0.5,2.5 H10.5 M4,2.5 V1 H7 V2.5 M2,2.5 L2.7,10.5 H8.3 L9,2.5 M4.4,4.5 V8.5 M6.6,4.5 V8.5", () => AskDelete(c, l)));
                bubble.Children.Add(corner);
                hidden.Add(corner);
            }
            if (hidden.Count > 0)
            {
                // Not Hidden but see-through: Tab still reaches them
                void See()
                {
                    hidden.ForEach(part => part.Opacity = row.IsMouseOver || hidden.Any(p => p.IsKeyboardFocusWithin) ? 1 : 0);
                    // The time to edit may have run out since the row was drawn
                    if (pencil != null) pencil.Visibility = _model.CanEdit(c, l) ? Visibility.Visible : Visibility.Collapsed;
                }
                See();
                row.MouseEnter += (s, e) => See();
                row.MouseLeave += (s, e) => See();
                hidden.ForEach(part => part.IsKeyboardFocusWithinChanged += (s, e) => See());
                row.ContextMenu = Menu();
            }
            beside.Children.Add(box);
            row.Children.Add(beside);
            return row;
        }

        /// <summary>What people put on the message, under it; yours has the accent around it. A click joins one, or takes yours
        /// back.</summary>
        private UIElement Reactions(SomeRoomModel.Conversation c, SomeRoomModel.Line l, HorizontalAlignment side)
        {
            var row = new WrapPanel { HorizontalAlignment = side, Margin = new Thickness(2, 3, 2, 0) };
            bool can = _model.CanReact(c, l);
            foreach (var r in l.Reactions)
            {
                var inside = new StackPanel { Orientation = Orientation.Horizontal };
                inside.Children.Add(Emoji(r.Emoji, 16, "RodaBarText"));
                inside.Children.Add(new TextBlock { Text = r.Count.ToString(), FontSize = RodaFonts.MediumSize, Margin = new Thickness(5, 0, 0, 0) });
                inside.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
                var chip = new Button
                {
                    Style = (Style)FindResource("SomeReaction"), Content = inside, Tag = r.Own ? "own" : null, Margin = new Thickness(0, 0, 4, 3),
                    IsHitTestVisible = can || r.Who.Length > 0, Focusable = can, ToolTip = r.Who.Length > 0 ? r.Who : null
                };
                System.Windows.Automation.AutomationProperties.SetName(chip, r.Emoji + " " + r.Count);
                chip.Click += (s, e) => _model.React(c, l, r.Emoji);
                row.Children.Add(chip);
            }
            return row;
        }

        /// <summary>An emoji in the thin lines of Roda's emoji panel (4270A); one its font lacks, and a server's own ":name:",
        /// as text.</summary>
        private static FrameworkElement Emoji(string emoji, double size, string ink)
        {
            _emoji ??= Roda.Common.Emoji.EmojiGlyphs.Load();
            if (_emoji.Outline(emoji) is not { } shape) return new TextBlock { Text = emoji, FontSize = RodaFonts.MediumSize };
            var mark = new System.Windows.Shapes.Path { Data = shape, Stretch = Stretch.Uniform, Width = size, Height = size, VerticalAlignment = VerticalAlignment.Center };
            mark.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, ink);
            return mark;
        }

        private static string ReactionName(string emoji) => emoji switch
        {
            "👍" => "Thumbs up", "❤️" => "Heart", "😂" or "😆" => "Laughing", "😮" => "Surprised", "😢" => "Sad", "🙏" => "Thanks", _ => "Angry"
        };

        /// <summary>The reactions offered first, under the message's smiley, and the emoji panel for the rest.</summary>
        private void PickReaction(SomeRoomModel.Conversation c, SomeRoomModel.Line l, Button smiley)
        {
            var at = smiley.PointToScreen(new Point());
            var end = smiley.PointToScreen(new Point(smiley.ActualWidth, smiley.ActualHeight));
            var beside = System.Drawing.Rectangle.FromLTRB((int)at.X, (int)at.Y, (int)end.X, (int)end.Y);
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(6, 5, 6, 5) };
            var card = new DecoBorder { Child = row, CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1) };
            card.SetResourceReference(Border.BackgroundProperty, "MenuBackgroundGradient");
            card.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            AutoTranslate.SetKeep(card, true);   // as this window
            var popup = new System.Windows.Controls.Primitives.Popup
            {
                Child = card, PlacementTarget = smiley, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom, VerticalOffset = 4,
                StaysOpen = false, AllowsTransparency = true
            };
            foreach (string emoji in _model.QuickReactions(c))
            {
                var one = Glyph(ReactionName(emoji), Emoji(emoji, 20, "RodaIconInk"), () => { popup.IsOpen = false; _model.React(c, l, emoji); });
                one.Width = 36;
                one.Height = 32;
                row.Children.Add(one);
            }
            if (_model.AnyReaction(c))
            {
                var more = Small("More...", () => { popup.IsOpen = false; Roda.MenuBarExtensions.Emoji.EmojiPanelWindow.Ask(this, beside, emoji => _model.React(c, l, emoji)); });
                more.FontSize = RodaFonts.MediumSize;
                more.Margin = new Thickness(6, 0, 2, 0);
                more.VerticalAlignment = VerticalAlignment.Center;
                row.Children.Add(more);
            }
            popup.PreviewKeyDown += (s, e) =>
            {
                if (e.Key != Key.Escape) return;
                e.Handled = true;
                popup.IsOpen = false;
                smiley.Focus();
            };
            KeyboardNavigation.SetDirectionalNavigation(row, KeyboardNavigationMode.Cycle);
            popup.Opened += (s, e) => row.Children[0].Focus();
            popup.IsOpen = true;
        }

        /// <summary>The words of a message with its web addresses underlined; a click on one opens it, and the words are
        /// still marked and copied as before.</summary>
        private static UIElement WithLinks(TextBox text, List<(int Start, int Length, string Link)> links)
        {
            string At(Point p) => text.GetCharacterIndexFromPoint(p, false) is var at && at >= 0
                ? links.FirstOrDefault(l => at >= l.Start && at < l.Start + l.Length).Link : null;
            text.PreviewMouseMove += (s, e) => text.Cursor = At(e.GetPosition(text)) != null ? Cursors.Hand : null;
            text.PreviewMouseLeftButtonUp += (s, e) =>
            {
                if (text.SelectionLength == 0 && At(e.GetPosition(text)) is string link) ShellHelper.StartProcess(link);
            };
            var both = new Grid();
            both.Children.Add(text);
            both.Children.Add(new Underlines(text, links));
            return both;
        }

        // A text box has one style for all its words, so the lines are drawn over it
        private sealed class Underlines : FrameworkElement
        {
            private readonly TextBox _text;
            private readonly List<(int Start, int Length, string Link)> _links;

            public Underlines(TextBox text, List<(int Start, int Length, string Link)> links)
            {
                _text = text;
                _links = links;
                IsHitTestVisible = false;
                text.SizeChanged += (s, e) => InvalidateVisual();
            }

            protected override void OnRender(DrawingContext drawing)
            {
                var pen = new Pen(_text.Foreground, 1);
                foreach (var (start, length, _) in _links)
                {
                    // One line for each row of text the address runs over
                    for (int from = start, i = start; i < start + length; i++)
                    {
                        var last = _text.GetRectFromCharacterIndex(i, true);
                        if (i + 1 < start + length && _text.GetRectFromCharacterIndex(i + 1).Top == last.Top) continue;
                        double y = Math.Round(last.Bottom) - 1.5;
                        drawing.DrawLine(pen, new Point(_text.GetRectFromCharacterIndex(from).Left, y), new Point(last.Right, y));
                        from = i + 1;
                    }
                }
            }
        }

        private Button Corner(string english, string shape, Action click)
        {
            var button = Glyph(english, Mark(shape), click);
            button.Width = 24;
            button.Height = 18;
            button.Margin = new Thickness(2, 0, 0, 0);
            return button;
        }

        private static void Tick(Button copy)
        {
            var mark = copy.Content;
            copy.Content = Mark("M1,6 L4,9 L10,2");
            Called(copy, "Copied");
            var back = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1.5) };
            back.Tick += (s, e) =>
            {
                back.Stop();
                copy.Content = mark;
                Called(copy, "Copy message");
            };
            back.Start();
        }

        private void AskDelete(SomeRoomModel.Conversation c, SomeRoomModel.Line line)
        {
            var dialog = Dialog(Text("Delete this message for everyone?"));
            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(new TextBlock { Text = Text("It disappears from the chat for everyone in it. It cannot be brought back. It is also removed from your history on this PC."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 12) });
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(Btn("Delete", () => { _model.Delete(c, line); dialog.Close(); }));
            var cancel = Btn("Cancel", dialog.Close);
            cancel.IsCancel = cancel.IsDefault = true;
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            dialog.Content = panel;
            dialog.Loaded += (s, e) => cancel.Focus();
            dialog.ShowDialog();
        }

        /// <summary>A message's bubble, with Roda's cut corners (2722); your own are tinted.</summary>
        private static Grid Bubble(UIElement content, bool own)
        {
            var fill = new DecoBorder { CornerRadius = new CornerRadius(6), Opacity = own ? 0.5 : 1 };
            fill.SetResourceReference(Border.BackgroundProperty, own ? "RodaBarActive" : "RodaBarHover");
            var edge = new DecoBorder { CornerRadius = new CornerRadius(6), BorderThickness = new Thickness(1), Opacity = 0.45 };
            edge.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            var bubble = new Grid();
            bubble.Children.Add(fill);
            bubble.Children.Add(edge);
            bubble.Children.Add(content);
            return bubble;
        }

        /// <summary>3941A: the answered message, set in behind a line down its side.</summary>
        private static UIElement QuoteBox(string from, string words)
        {
            var inside = new StackPanel();
            inside.Children.Add(new TextBlock { Text = from, FontSize = RodaFonts.MediumSize, FontWeight = FontWeights.Bold });
            inside.Children.Add(new TextBlock { Text = words.Length > 200 ? words.Substring(0, 200) + "…" : words, FontSize = RodaFonts.MediumSize, TextWrapping = TextWrapping.Wrap });
            var bar = new Border { BorderThickness = new Thickness(3, 0, 0, 0), Padding = new Thickness(8, 1, 4, 2), Margin = new Thickness(0, 0, 0, 5), Child = inside };
            bar.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return bar;
        }

        /// <summary>The short kind of a file, as the accent tag on its card.</summary>
        private static Border Kind(string name)
        {
            string kind = Path.GetExtension(name).TrimStart('.').ToUpperInvariant();
            kind = kind is "JPG" or "JPEG" or "PNG" or "GIF" or "BMP" or "WEBP" ? "IMG" : kind.Length == 0 ? "FILE" : kind.Length > 4 ? kind.Substring(0, 4) : kind;
            var words = new TextBlock { Text = kind, FontSize = RodaFonts.SmallSize, FontFamily = Roda.Common.RodaFonts.Small };
            words.SetResourceReference(TextBlock.ForegroundProperty, "SettingsTextBoxBackground");
            var tag = new Border { Child = words, Padding = new Thickness(6, 2, 6, 2), VerticalAlignment = VerticalAlignment.Center };
            tag.SetResourceReference(Border.BackgroundProperty, "RodaAccent");
            return tag;
        }

        private void EditLine(SomeRoomModel.Conversation c, SomeRoomModel.Line line)
        {
            if (!StillEditable(_model.CanEdit(c, line))) return;
            if (_editing == null) _draft = _input.Text;
            _editing = line;
            _send.Content = Text("Save");
            _attach.Visibility = Visibility.Collapsed;
            _input.Text = line.Words ?? line.Text;
            _input.CaretIndex = _input.Text.Length;
            DrawWaiting();
            _input.Focus();
        }

        private static bool StillEditable(bool can)
        {
            if (!can) RodaMessage.Show(Text("This message can no longer be edited."), "Garrio", RodaMessageImage.Warning);
            return can;
        }

        /// <summary>The field goes back to what stood in it before.</summary>
        private void EndEdit()
        {
            if (_editing == null) return;
            _editing = null;
            _send.Content = Text("Send");
            _attach.Visibility = _model.HasExtras(_model.Selected) ? Visibility.Visible : Visibility.Collapsed;
            _input.Text = _draft;
            _input.CaretIndex = _draft.Length;
            DrawWaiting();
        }

        private void ReplyTo(SomeRoomModel.Line line)
        {
            EndEdit();
            _replyTo = line;
            DrawWaiting();
            _input.Focus();
        }

        /// <summary>Above the field: the message being answered and the files that go with the next Send.</summary>
        private void DrawWaiting()
        {
            _waiting.Children.Clear();
            if (_editing != null)
            {
                Above("Stop editing", EndEdit, Text("Editing your message"), _editing.Words ?? _editing.Text);
                return;
            }
            if (_replyTo != null)
                Above("Stop replying", () => { _replyTo = null; DrawWaiting(); }, Text($"Replying to {Sender(_replyTo.From)}"), SomeRoomModel.QuoteText(_replyTo));
            var chips = new WrapPanel();
            foreach (var file in _files)
            {
                var one = file;
                var chip = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(10, 4, 6, 4) };
                chip.Children.Add(Kind(file.Path));
                chip.Children.Add(new TextBlock { Text = Path.GetFileName(file.Path), FontSize = RodaFonts.LargeSize, Margin = new Thickness(9, 0, 0, 0), MaxWidth = 220, TextTrimming = TextTrimming.CharacterEllipsis, VerticalAlignment = VerticalAlignment.Center });
                var size = Muted(UpdateRules.SizeText(file.Size), RodaFonts.MediumSize);
                size.Margin = new Thickness(8, 0, 6, 0);
                size.VerticalAlignment = VerticalAlignment.Center;
                chip.Children.Add(size);
                var remove = Small("✕", () => { _files.Remove(one); DrawWaiting(); });
                remove.ToolTip = Text("Take the file out");
                System.Windows.Automation.AutomationProperties.SetName(remove, Text("Take the file out"));
                chip.Children.Add(remove);
                var card = Band(chip, "SettingsTextBoxBackground", new Thickness(0), new Thickness(1));
                card.Margin = new Thickness(0, 0, 10, 8);
                // How it goes: as a photo, a video, a document
                card.ToolTip = Text(file.Kind switch
                {
                    SomeRoomModel.FileKind.Photo => "goes as a photo",
                    SomeRoomModel.FileKind.Video => "goes as a video",
                    SomeRoomModel.FileKind.Voice => "goes as a voice message",
                    SomeRoomModel.FileKind.Audio => "goes as sound",
                    SomeRoomModel.FileKind.Sticker => "goes as a sticker",
                    _ => "goes as a document"
                });
                chips.Children.Add(card);
            }
            if (_files.Count > 0) _waiting.Children.Add(chips);

            void Above(string stopping, Action click, string heading, string words)
            {
                var row = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
                var stop = Small("✕", click);
                Called(stop, stopping);
                Put(stop, System.Windows.Controls.Dock.Right, row);
                row.Children.Add(QuoteBox(heading, words));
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
            _drop.Visibility = takes && !drop ? Visibility.Visible : Visibility.Collapsed;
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
                ShellLogger.Warning("Garrio: cannot paste: " + e.Message);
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
                ShellLogger.Warning("Garrio: cannot clear pasted pictures: " + e.Message);
            }
        }

        /// <summary>Nothing a sender names is ever run: a file on this PC is shown in its folder, a web address opens in the
        /// browser.</summary>
        private static bool IsPicture(string name) => Path.GetExtension(name).ToLowerInvariant() is ".jpg" or ".jpeg" or ".png" or ".gif" or ".bmp" or ".webp";

        /// <summary>The picture itself, above its card; a stored one is asked for and drawn when it comes.</summary>
        private FrameworkElement PictureOf(SomeRoomModel.Conversation c, SomeRoomModel.Attachment a)
        {
            if (!IsPicture(a.Name) || FileOf(c, a) is not { } file) return null;
            string key = "shown:" + file;
            if (!_images.TryGetValue(key, out var picture)) _images[key] = picture = ReadPicture(file, 640);
            if (picture == null) return null;
            var image = new Image
            {
                Source = picture, MaxWidth = 320, MaxHeight = 320, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly
            };
            var open = Glyph("Show larger", image, () => ShowLarge(a));
            System.Windows.Automation.AutomationProperties.SetName(open, Text("Show larger") + ": " + a.Name);
            open.Width = open.Height = double.NaN;
            open.HorizontalAlignment = HorizontalAlignment.Left;
            open.Margin = new Thickness(0, 4, 0, 6);
            return open;
        }

        /// <summary>The file on this PC; a stored one is asked for, and null until its copy comes.</summary>
        private string FileOf(SomeRoomModel.Conversation c, SomeRoomModel.Attachment a)
        {
            if (!a.Stored) return OnThisPc(a);
            if (a.Copy != null && !File.Exists(a.Copy)) (a.Copy, a.Asked) = (null, false);   // the engine ended and took it
            if (a.Copy == null) _model.Preview(c, a);
            return a.Copy;
        }

        // Larger ones are played all the same, only without a picture before that: opening a chat should not copy gigabytes
        private const long StillLimit = 32L << 20;

        /// <summary>3974A: a video's place in the chat, its first picture with a play button until it plays.</summary>
        private FrameworkElement VideoOf(SomeRoomModel.Conversation c, SomeRoomModel.Attachment a)
        {
            if (!Ffmpeg.IsVideo(a.Name) || !Ffmpeg.Here || (!a.Stored && OnThisPc(a) == null)) return null;
            var spot = _videoSpots[a] = VideoSpot(c, a, 340);
            spot.Margin = new Thickness(0, 4, 0, 6);
            spot.HorizontalAlignment = HorizontalAlignment.Left;
            return spot;
        }

        private Border VideoSpot(SomeRoomModel.Conversation c, SomeRoomModel.Attachment a, double most)
        {
            var still = StillOf(c, a);
            var before = new Grid();
            if (still != null) before.Children.Add(new Image { Source = still, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly });
            else before.Children.Add(new Border { Width = 320, Height = 180, Background = Brushes.Black });
            var play = Btn("", () => PlayVideo(c, a));
            play.Content = Mark("M2,1 L10,5.5 L2,10 Z", "RodaBarText");
            Called(play, "Play the video");
            play.Margin = new Thickness(0);
            play.HorizontalAlignment = HorizontalAlignment.Center;
            play.VerticalAlignment = VerticalAlignment.Center;
            before.Children.Add(play);
            return new Border { Child = before, Tag = before, MaxWidth = most, MaxHeight = most == double.PositiveInfinity ? most : most + 34 };
        }

        private ImageSource StillOf(SomeRoomModel.Conversation c, SomeRoomModel.Attachment a)
        {
            if (a.Size > StillLimit || FileOf(c, a) is not { } file) return null;
            string key = "still:" + file;
            if (_images.TryGetValue(key, out var still)) return still;
            _images[key] = null;
            _still = ReadStill(_still, key, file);
            return null;
        }

        private async Task ReadStill(Task before, string key, string file)
        {
            await before;
            if (await Ffmpeg.Still(file) is not { } still) return;
            _images[key] = still;
            _drawn.Revision = -1;
            DrawMessages();
        }

        private void PlayVideo(SomeRoomModel.Conversation c, SomeRoomModel.Attachment a)
        {
            async void Play(string path)
            {
                if (await Ffmpeg.Read(path) is not { } facts)
                {
                    RodaMessage.Show(Text("This video cannot be played."), Text("Play the video"), RodaMessageImage.Warning);
                    return;
                }
                if (_model.Selected != c) return;   // another chat was opened meanwhile
                StopVideo();
                _video = new VideoView(a, path, facts, false, Mark, Glyph, Called, Muted("", RodaFonts.MediumSize), () => ShowLarge(a));
                PlaceVideo();
            }
            if (FileOf(c, a) is { } file) Play(file);
            else WithStored(c, a, Play);
        }

        private void Unplace()
        {
            foreach (var spot in _videoSpots.Values.Append(_stageSpot))
                if (spot != null && spot.Child == _video) spot.Child = (UIElement)spot.Tag;
        }

        /// <summary>Puts the playing video where it belongs now; one that no longer has a place stops.</summary>
        private void PlaceVideo()
        {
            if (_video == null) return;
            Unplace();
            bool large = _large == _video.File;
            var spot = large ? _stageSpot : _videoSpots.GetValueOrDefault(_video.File);
            if (spot == null)
            {
                StopVideo();
                return;
            }
            _video.Larger.Visibility = large ? Visibility.Collapsed : Visibility.Visible;
            spot.Child = _video;
        }

        private void StopVideo()
        {
            if (_video == null) return;
            Unplace();
            _video.Dispose();
            _video = null;
        }

        private void ShowLarge(SomeRoomModel.Attachment a)
        {
            _large = a;
            if (a != null && a != _video?.File) StopVideo();
            DrawStage();
            PlaceVideo();
            if (a == null) _input.Focus();
        }

        private static List<(SomeRoomModel.Line Line, SomeRoomModel.Attachment File)> Pictures(SomeRoomModel.Conversation c) =>
            c.Lines.SelectMany(l => l.Attachments.Where(a => IsPicture(a.Name) || Ffmpeg.Here && Ffmpeg.IsVideo(a.Name)).Select(a => (l, a))).ToList();

        private void StepLarge(int by)
        {
            var all = Pictures(_model.Selected);
            int to = all.FindIndex(p => p.File == _large) + by;
            if (to >= 0 && to < all.Count) ShowLarge(all[to].File);
        }

        /// <summary>3975A: one picture or video large over the chat, with its neighbours under it.</summary>
        private void DrawStage()
        {
            Unplace();
            _stageSpot = null;
            _stage.Children.Clear();
            var c = _model.Selected;
            var all = _large == null || c == null ? new List<(SomeRoomModel.Line Line, SomeRoomModel.Attachment File)>() : Pictures(c);
            int at = all.FindIndex(p => p.File == _large);
            _stage.Visibility = at < 0 ? Visibility.Collapsed : Visibility.Visible;
            if (at < 0)
            {
                _large = null;   // another chat was opened, or the message was deleted
                return;
            }
            var (line, file) = all[at];

            var top = new DockPanel { Margin = new Thickness(18, 10, 14, 6) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            if (file.Stored) buttons.Children.Add(Glyph("Save...", Mark("M5.5,1 V7.5 M2.5,5 L5.5,8 L8.5,5 M1,10.5 H10"), () => Save(c, file)));
            buttons.Children.Add(Glyph("Back to the chat", Mark("M1.5,1.5 L9.5,9.5 M9.5,1.5 L1.5,9.5"), () => ShowLarge(null)));
            Put(buttons, System.Windows.Controls.Dock.Right, top);
            top.Children.Add(Muted(Sender(line.Own ? line.From : _model.NameOf(c.AccountId, line.SenderId, line.From)) + " " + line.Time.ToString("d MMM yyyy HH:mm"), RodaFonts.MediumSize));
            Put(top, System.Windows.Controls.Dock.Top, _stage);

            var strip = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 10) };
            const int beside = 3;
            for (int i = Math.Max(0, at - beside); i <= Math.Min(all.Count - 1, at + beside); i++)
            {
                var near = all[i].File;
                var frame = new Border
                {
                    BorderThickness = new Thickness(3), Width = 70, Height = 50,
                    Child = new Image { Source = !IsPicture(near.Name) ? StillOf(c, near) : FileOf(c, near) is { } copy ? LoadImage(copy) : null, Stretch = Stretch.UniformToFill }
                };
                var small = Glyph(near.Name, frame, () => ShowLarge(near));
                small.Width = 74;
                small.Height = 54;
                small.Margin = new Thickness(3, 0, 3, 0);
                if (i == at) frame.SetResourceReference(Border.BorderBrushProperty, "RodaAccent");
                else small.Opacity = 0.7;
                strip.Children.Add(small);
            }
            if (all.Count > 1) Put(strip, System.Windows.Controls.Dock.Bottom, _stage);

            if (!IsPicture(file.Name))
            {
                _stageSpot = VideoSpot(c, file, double.PositiveInfinity);
                _stageSpot.Margin = new Thickness(18, 0, 18, 6);
                _stage.Children.Add(_stageSpot);
            }
            else if (FileOf(c, file) is { } path && ReadPicture(path) is { } picture)
            {
                var image = new Image { Source = picture, Stretch = Stretch.Uniform, StretchDirection = StretchDirection.DownOnly, Margin = new Thickness(18, 0, 18, 6) };
                System.Windows.Automation.AutomationProperties.SetName(image, file.Name);
                _stage.Children.Add(image);
            }
            else
            {
                var none = Muted(Text("This picture is not here, or cannot be read."), RodaFonts.LargeSize);
                none.HorizontalAlignment = HorizontalAlignment.Center;
                none.VerticalAlignment = VerticalAlignment.Center;
                _stage.Children.Add(none);
            }
        }

        private UIElement AttachmentRow(SomeRoomModel.Attachment a, bool sent)
        {
            var card = new DockPanel { Margin = new Thickness(0, 2, 0, 0) };
            var tag = Kind(a.Name);
            tag.Margin = new Thickness(0, 0, 14, 0);
            Put(tag, System.Windows.Controls.Dock.Left, card);
            var about = new StackPanel();
            about.Children.Add(new TextBlock { Text = a.Name, FontSize = RodaFonts.LargeSize, TextWrapping = TextWrapping.Wrap });
            string facts = string.Join(", ", new[] { a.Size > 0 ? UpdateRules.SizeText(a.Size) : null, sent ? Text("sent") : null }.Where(f => f != null));
            if (facts.Length > 0) about.Children.Add(Muted(facts, RodaFonts.MediumSize));
            var row = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            about.Children.Add(row);
            card.Children.Add(about);
            bool picture = IsPicture(a.Name);
            if (a.Stored)
            {
                var conversation = _model.Selected;
                row.Children.Add(Btn("Save...", () => Save(conversation, a)));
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
            return card;
        }

        private static string OnThisPc(SomeRoomModel.Attachment a) =>
            SomeRoomModel.LocalFile(a.Local) is string file && File.Exists(file) ? file : null;

        private bool CanCopy(SomeRoomModel.Attachment a) =>
            a.Stored || OnThisPc(a) != null || SomeRoomModel.WebLink(a.Remote) != null;

        private void WithStored(SomeRoomModel.Conversation c, SomeRoomModel.Attachment a, Action<string> then)
        {
            _whenReady = (a.Id, then);
            _model.OpenAttachment(c, a);
        }

        private void OnFileReady(string id, string path)
        {
            if (id == _whenReady.Id) _whenReady.Then?.Invoke(path);
        }

        /// <summary>A copy of a received file where the user wants it; its "from the internet" mark goes with it.</summary>
        private void Save(SomeRoomModel.Conversation c, SomeRoomModel.Attachment a)
        {
            var where = new Microsoft.Win32.SaveFileDialog { Title = Text("Save the file"), FileName = a.Name, DefaultExt = Path.GetExtension(a.Name) };
            if (where.ShowDialog(this) != true) return;
            WithStored(c, a, path =>
            {
                try
                {
                    File.Copy(path, where.FileName, true);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    RodaMessage.Show(e.Message, Text("Could not get the file"), RodaMessageImage.Warning);
                }
            });
        }

        /// <summary>The whole message: its words and its files, a web address for a file that is not on this PC.</summary>
        private bool CopyMessage(SomeRoomModel.Line l)
        {
            var links = l.Attachments.Where(a => OnThisPc(a) == null).Select(a => SomeRoomModel.WebLink(a.Remote))
                .Where(link => link != null && !l.Text.Contains(link));
            var words = string.Join(Environment.NewLine, links.Prepend(l.Text).Where(part => part.Length > 0));
            // The engine sends one file a message, so one stored copy is the whole message
            var stored = l.Attachments.FirstOrDefault(a => a.Stored);
            if (stored == null)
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
                ShellLogger.Warning("Garrio: cannot copy: " + e.Message);
                RodaMessage.Show(Text("Could not copy: another program is using the clipboard. Try again."), "Garrio", RodaMessageImage.Warning);
                return false;
            }
        }

        private static void ShowInFolder(string file) => ShellHelper.StartProcess("explorer.exe", $"/select,\"{file}\"");

        private void Send()
        {
            if (_editing != null)
            {
                string words = _input.Text.Trim();
                if (words.Length == 0) return;
                if (words != (_editing.Words ?? _editing.Text) && !StillEditable(_model.Edit(_model.Selected, _editing, words))) return;
                EndEdit();
                return;
            }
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

        /// <summary>Facebook's or Instagram's own sign-in page; the session it gives is this account's password.</summary>
        private void SignIn(SomeRoomModel.Account a)
        {
            _signInShown.Add(a.Id);
            if (a.Protocol != SomeRoomModel.Teams) { SignInAt(a, WebSignIn.For(a.Protocol)); return; }
            // A guest account signs in on its organization's page, which only the engine knows
            void Read(string account, Dictionary<string, object> values)
            {
                if (account != a.Id) return;
                _model.SettingsRead -= Read;
                string organization = values.TryGetValue("tenant", out var set) ? (string)set : "";
                // After the engine's message has been read: a dialog runs its own message loop
                Dispatcher.BeginInvoke(new Action(() => SignInAt(a, WebSignIn.For(a.Protocol, organization))));
            }
            _model.SettingsRead += Read;
            if (!_model.AskSettings(a.Id)) _model.SettingsRead -= Read;
        }

        private void SignInAt(SomeRoomModel.Account a, WebSignIn site)
        {
            // An account that asks for nothing is switched off (signed out), and has to be switched on again
            bool off = !a.NeedsPassword;
            var window = new WebSignInWindow(Text($"Sign in to {site.Site}"), site) { Owner = this };
            window.ShowDialog();
            if (window.Session != null && _model.SetPassword(a.Id, window.Session) && off) _model.Retry(a.Id);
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
            AutoTranslate.SetKeep(dialog, true);   // as this window
            dialog.SetResourceReference(Window.BackgroundProperty, "MenuBackgroundGradient");
            dialog.SetResourceReference(Window.ForegroundProperty, "MenuItemForeground");
            Roda.Common.ButtonLook.Use(dialog);
            dialog.Style = (Style)FindResource("SomeDialog");
            dialog.WindowStyle = WindowStyle.None;
            dialog.AllowsTransparency = true;
            // The frame's clear margin is not the content's room
            dialog.SourceInitialized += (s, e) => dialog.Width += 26;
            dialog.CommandBindings.Add(new CommandBinding(SystemCommands.CloseWindowCommand, (s, e) => dialog.Close()));
            dialog.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ButtonState == MouseButtonState.Pressed) dialog.DragMove();
            };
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
            var dialog = Dialog(Text(prompt.Title));
            dialog.Width = 400;
            var panel = new StackPanel { Margin = new Thickness(14) };
            if (prompt.Subtitle.Length > 0)
                panel.Children.Add(new TextBlock { Text = Text(prompt.Subtitle), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
            var answers = new List<(SomeRoomModel.Field Field, FrameworkElement Box, Func<object> Read)>();
            foreach (var field in prompt.Fields)
            {
                if (field.Kind == "label")
                {
                    panel.Children.Add(new TextBlock { Text = Text(field.Label), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 8) });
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
                foreach (var c in choices) combo.Items.Add(new ComboBoxItem { Content = Text(c.Label), Tag = c.Id });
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
            _signInShown.Add(a.Id);   // "Link again..." opens this before the code is there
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
                    panel.Children.Add(new TextBlock { Text = a.State == 0 && a.Error.Length > 0 ? Text(a.Error) : Text("Waiting for a code..."), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) });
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
            dialog.Width = 500;   // at the usual width an account's name and number are cut off beside its two buttons
            var panel = new StackPanel { Margin = new Thickness(14) };
            var service = new ComboBox { Margin = new Thickness(0, 2, 0, 8) };
            // The services chatted with here, WhatsApp first; the engine's IRC and Demo are not offered
            string[] offered = { SomeRoomModel.WhatsApp, SomeRoomModel.Messenger, SomeRoomModel.Instagram, SomeRoomModel.Discord, SomeRoomModel.Slack, SomeRoomModel.Teams };
            foreach (var p in _model.Protocols.Where(p => offered.Contains(p.Id)).OrderBy(p => Array.IndexOf(offered, p.Id)))
                service.Items.Add(new ComboBoxItem { Content = p.Name, Tag = p.Id });
            service.SelectedIndex = service.Items.Count > 0 ? 0 : -1;
            var name = new TextBox { Margin = new Thickness(0, 2, 0, 8), Padding = new Thickness(4) };
            var nameLabel = new TextBlock { Text = Text("Phone number, with country code") };
            System.Windows.Automation.AutomationProperties.SetName(name, nameLabel.Text);
            // The service's own settings, the everyday ones first; only what is changed is sent
            var common = new StackPanel();
            var advanced = new StackPanel { Visibility = Visibility.Collapsed };
            var more = new CheckBox { Content = Text("Advanced settings"), Margin = new Thickness(0, 0, 0, 8) };
            more.SetResourceReference(ForegroundProperty, "MenuItemForeground");
            more.Checked += (s, e) => advanced.Visibility = Visibility.Visible;   // not Click: a screen reader's toggle raises none
            more.Unchecked += (s, e) => advanced.Visibility = Visibility.Collapsed;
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
            // Only WhatsApp is named by something typed; the others sign in first and are named after the service
            void Labels() => nameLabel.Visibility = name.Visibility =
                (service.SelectedItem as ComboBoxItem)?.Tag as string == SomeRoomModel.WhatsApp ? Visibility.Visible : Visibility.Collapsed;
            service.SelectionChanged += (s, e) => { Labels(); Settings(); };
            Labels();
            Settings();
            // The accounts are drawn again when one signs out or comes back while the window is open
            var rows = new StackPanel();
            string drawn = null;
            void Rows()
            {
                var now = string.Join(";", _model.Accounts.Select(a => $"{a.Id},{a.Connected},{a.SignedOut},{a.State == 0},{a.NeedsAttention},{a.Title},{a.SelfName}"));
                if (now == drawn) return;
                drawn = now;
                rows.Children.Clear();
                foreach (var a in _model.Accounts) rows.Children.Add(AccountRow(dialog, a));
            }
            Rows();
            _model.Changed += Rows;
            var note = new TextBlock { Text = Text("The name is your own label, on this PC. What others see is your profile name, set on the service itself."), FontSize = RodaFonts.MediumSize, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 10) };
            note.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
            panel.Children.Add(note);
            dialog.Closed += (s, e) => _model.Changed -= Rows;
            panel.Children.Add(rows);
            panel.Children.Add(new TextBlock { Text = Text("Add account"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 6, 0, 6) });
            panel.Children.Add(new TextBlock { Text = Text("Service") });
            panel.Children.Add(service);
            panel.Children.Add(nameLabel);
            panel.Children.Add(name);
            panel.Children.Add(common);
            panel.Children.Add(more);
            panel.Children.Add(advanced);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            var add = Btn("Add", () => { });
            add.IsDefault = true;
            add.Click += (s, e) =>
            {
                if (service.SelectedItem is not ComboBoxItem { Tag: string chosen } picked) return;
                string called = name.Text.Trim();
                if (chosen != SomeRoomModel.WhatsApp)
                {
                    // Each account of a service needs its own name: the kept sign-in is filed under it
                    called = (string)picked.Content;
                    for (int n = 2; _model.Accounts.Any(a => a.Protocol == chosen && a.Name == called); n++) called = picked.Content + " " + n;
                }
                if (called.Length == 0) { name.Focus(); return; }
                var changed = new Dictionary<string, object>();
                foreach (var (setting, box, read) in settings)
                {
                    var value = read();
                    if (value == null) { box.Focus(); return; }
                    var unchanged = setting.Default ?? (setting.Type == "bool" ? false : (object)"");
                    if (!value.Equals(unchanged)) changed[setting.Key] = value;
                }
                if (_model.AddAccount(chosen, called, "", changed))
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

        /// <summary>An account's light: a circle split in its service's two colours while signed on, grey while not, red
        /// when something is wrong. No logo of theirs is drawn; a service without colours gets the plain dot.</summary>
        private static FrameworkElement Light(SomeRoomModel.Account a, string state)
        {
            (Color one, Color two) = a.Protocol switch
            {
                SomeRoomModel.WhatsApp => (Color.FromRgb(0x25, 0xD3, 0x66), Colors.White),
                SomeRoomModel.Messenger => (Color.FromRgb(0x00, 0x84, 0xFF), Color.FromRgb(0xA0, 0x33, 0xFF)),
                SomeRoomModel.Instagram => (Color.FromRgb(0xE1, 0x30, 0x6C), Color.FromRgb(0xFC, 0xAF, 0x45)),
                SomeRoomModel.Discord => (Color.FromRgb(0x58, 0x65, 0xF2), Colors.White),
                SomeRoomModel.Slack => (Color.FromRgb(0x4A, 0x15, 0x4B), Color.FromRgb(0xEC, 0xB2, 0x2E)),
                SomeRoomModel.Teams => (Color.FromRgb(0x46, 0x4E, 0xB8), Color.FromRgb(0xB4, 0xB8, 0xF5)),
                _ => default
            };
            bool on = a.Connected, wrong = !on && a.NeedsAttention;
            if (one == default) return Dot(on ? "RodaBarProgressGood" : wrong ? "RodaBarProgressBad" : "RodaMuted", state);
            var light = new Grid { Width = 13, Height = 13, Margin = new Thickness(0, 0, 6, 0), VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent, ToolTip = Text(state) };
            foreach (var (half, colour) in new[] { ("M1.9,11.1 A6.5,6.5 0 0 1 11.1,1.9 Z", one), ("M11.1,1.9 A6.5,6.5 0 0 1 1.9,11.1 Z", two) })
            {
                var path = new System.Windows.Shapes.Path { Data = Geometry.Parse(half), Fill = new SolidColorBrush(colour) };
                if (wrong) path.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RodaBarProgressBad");
                else if (!on)
                {
                    path.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "RodaMuted");
                    path.Opacity = colour == two ? 0.45 : 0.8;
                }
                light.Children.Add(path);
            }
            // The white half needs an edge on a light window
            var edge = new System.Windows.Shapes.Ellipse { Width = 13, Height = 13, StrokeThickness = 0.8 };
            edge.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "RodaBarLine");
            light.Children.Add(edge);
            System.Windows.Automation.AutomationProperties.SetName(light, (string)light.ToolTip);
            return light;
        }

        /// <summary>A light (signed on or not), the service, your name for the account, and what can be done as icons.</summary>
        private UIElement AccountRow(Window dialog, SomeRoomModel.Account a)
        {
            var row = new Grid { Margin = new Thickness(0, 0, 0, 8) };
            foreach (var width in new[] { new GridLength(24), new GridLength(140), new GridLength(1, GridUnitType.Star), GridLength.Auto })
                row.ColumnDefinitions.Add(new ColumnDefinition { Width = width });
            void At(int column, FrameworkElement part)
            {
                part.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetColumn(part, column);
                row.Children.Add(part);
            }
            var light = Light(a, a.Connected ? "Signed on" : a.NeedsAttention ? "Needs attention" : "Not signed on");
            light.HorizontalAlignment = HorizontalAlignment.Left;
            At(0, light);
            At(1, new TextBlock { Text = _model.ProtocolName(a.Protocol), TextTrimming = TextTrimming.CharacterEllipsis });
            var named = new StackPanel();
            named.Children.Add(new TextBlock { Text = a.Title, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis });
            var off = _model.AreaOf(a.Id) is { Off: true } group ? group : null;
            if (off != null || a.SignedOut || a.SelfName.Length > 0)
            {
                var under = new TextBlock { Text = off != null ? Text($"Off with {off.Name}") : a.SignedOut ? Text("Signed out") : Text($"others see you as {a.SelfName}"), FontSize = RodaFonts.MediumSize, TextWrapping = TextWrapping.Wrap };
                under.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                named.Children.Add(under);
            }
            At(2, named);

            var icons = new StackPanel { Orientation = Orientation.Horizontal };
            void Icon(string english, string shape, Action click)
            {
                var button = Corner(english, shape, click);
                button.Width = 30;
                button.Height = 24;
                icons.Children.Add(button);
            }
            Icon("Settings", "M1,2.5 H10 M1,8.5 H10 M3.5,1 V4 M7.5,7 V10", () => AccountSettings(a));
            if (off != null) { }   // turning its group on signs it on
            else if (_model.Extras(a.Protocol))
            {
                // 3949A
                // Messenger and Instagram sign in on the site's own page; the others by a code the phone scans
                var web = WebSignIn.For(a.Protocol);
                if (a.Connected)
                    Icon("Sign out", "M5,1 H1 V10 H5 M4,5.5 H10.5 M8,3 L10.5,5.5 L8,8", () => RodaMessage.ShowOkCancel(dialog,
                        Text(web != null ? $"This PC signs out of {web.Site}. Your saved chats stay on this PC. To come back, sign in again."
                            : "This PC leaves your phone's Linked devices. Your saved chats stay on this PC. To come back, scan a new code."),
                        Text($"Sign out of {a.Title}?"), RodaMessageImage.Warning, Text("Sign out"), Text("Cancel"),
                        result => { if (result == true) _model.SignOut(a.Id); }));
                else if (a.SignedOut || a.State == 0)
                    Icon("Sign in", "M6,1 H10 V10 H6 M0.5,5.5 H7 M4.5,3 L7,5.5 L4.5,8", () => { dialog.Close(); if (web != null) SignIn(a); else LinkAgain(a); });
            }
            // The others switch off and on, keeping their sign-in
            else if (a.Connected)
                Icon("Sign out", "M5,1 H1 V10 H5 M4,5.5 H10.5 M8,3 L10.5,5.5 L8,8", () => _model.SignOff(a.Id));
            else
                Icon("Sign in", "M6,1 H10 V10 H6 M0.5,5.5 H7 M4.5,3 L7,5.5 L4.5,8", () => _model.Retry(a.Id));
            Icon("Remove", "M0.5,2.5 H10.5 M4,2.5 V1 H7 V2.5 M2,2.5 L2.7,10.5 H8.3 L9,2.5 M4.4,4.5 V8.5 M6.6,4.5 V8.5", () => RodaMessage.ShowOkCancel(dialog,
                Text("Roda stops using this account. Your saved chats stay on this PC."),
                Text($"Remove {a.Title}?"), RodaMessageImage.Warning, Text("Remove"), Text("Cancel"),
                result => { if (result == true) _model.RemoveAccount(a.Id); }));
            At(3, icons);
            return row;
        }

        /// <summary>One account's settings: your name for it, and what its service lets you choose. The service's part comes
        /// when the engine has said what is set now.</summary>
        private void AccountSettings(SomeRoomModel.Account a)
        {
            var dialog = Dialog(Text($"Settings for {a.Title}"));
            dialog.Width = 420;
            var panel = new StackPanel { Margin = new Thickness(14) };
            panel.Children.Add(new TextBlock { Text = Text("Your name for it, on this PC") });
            var name = new TextBox { Text = a.Title, Margin = new Thickness(0, 2, 0, 10), Padding = new Thickness(4) };
            System.Windows.Automation.AutomationProperties.SetName(name, Text("Your name for it, on this PC"));
            panel.Children.Add(name);
            var common = new StackPanel();
            var advanced = new StackPanel { Visibility = Visibility.Collapsed };
            var more = new CheckBox { Content = Text("Advanced settings"), Margin = new Thickness(0, 0, 0, 8), Visibility = Visibility.Collapsed };
            more.SetResourceReference(ForegroundProperty, "MenuItemForeground");
            more.Checked += (s, e) => advanced.Visibility = Visibility.Visible;
            more.Unchecked += (s, e) => advanced.Visibility = Visibility.Collapsed;
            panel.Children.Add(common);
            panel.Children.Add(more);
            panel.Children.Add(advanced);
            var shown = new List<(SomeRoomModel.Setting Setting, FrameworkElement Box, Func<object> Read, object Was)>();
            void Read(string account, Dictionary<string, object> values)
            {
                if (account != a.Id || shown.Count > 0) return;
                foreach (var one in _model.SettingsFor(a.Protocol))
                {
                    var was = values.TryGetValue(one.Key, out var now) ? now : one.Default;
                    var (box, read) = Input(one.Advanced ? advanced : common, one.Type, one.Label, was, one.Choices);
                    shown.Add((one, box, read, read()));
                }
                more.Visibility = advanced.Children.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            }
            _model.SettingsRead += Read;
            dialog.Closed += (s, e) => _model.SettingsRead -= Read;
            _model.AskSettings(a.Id);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 10, 0, 0) };
            var ok = Btn("OK", () =>
            {
                var changed = new Dictionary<string, object>();
                foreach (var (setting, box, read, was) in shown)
                {
                    var value = read();
                    if (value == null) { box.Focus(); return; }
                    if (!value.Equals(was)) changed[setting.Key] = value;
                }
                if (changed.Count > 0) _model.ChangeSettings(a.Id, changed);
                string label = name.Text.Trim();
                if (label != a.Title) Rename(a.Id, "", label);
                dialog.Close();
            });
            ok.IsDefault = true;
            var cancel = Btn("Cancel", dialog.Close);
            cancel.IsCancel = true;
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            dialog.MaxHeight = ActualHeight;
            dialog.Content = new ScrollViewer { Content = panel, VerticalScrollBarVisibility = ScrollBarVisibility.Auto };
            dialog.ShowDialog();
        }

        private void Window_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                if (_large != null) ShowLarge(null);
                else if (_search.Text.Length > 0) _search.Clear();
                else if (_find.Visibility == Visibility.Visible) ToggleFind();
                else Close();
            }
            else if (_large != null && e.Key is (Key.Left or Key.Right) && Keyboard.FocusedElement is not (TextBox { Text.Length: > 0 } or Slider))
            {
                e.Handled = true;
                StepLarge(e.Key == Key.Left ? -1 : 1);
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
            _maximise.Content = Mark(_restore == null ? "M0,0 H10 V10 H0 Z" : "M0,3 H7 V10 H0 Z M3,3 V0 H10 V7 H7");
            Called(_maximise, _restore == null ? "Maximise" : "Restore");
        }

        // Windows maximises by itself when the window is dragged to the top edge
        private void Window_StateChanged(object sender, EventArgs e)
        {
            if (WindowState != WindowState.Maximized) return;
            WindowState = WindowState.Normal;
            if (_restore == null) ToggleMaximise();
        }

        protected override void OnSourceInitialized(EventArgs e)
        {
            base.OnSourceInitialized(e);
            // Added after WindowChrome's own hook, so asked first
            System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle).AddHook(Corners);
        }

        // Each corner of the frame resizes both ways, 14 px into it: the clear margin around it lets clicks through
        private IntPtr Corners(IntPtr hwnd, int message, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (message != 0x0084) return IntPtr.Zero;   // WM_NCHITTEST
            long at = lParam.ToInt64();
            var p = PointFromScreen(new Point((short)at, (short)(at >> 16)));
            const double reach = 14;
            var clear = frame.Margin;
            bool left = p.X < clear.Left + reach, right = p.X >= ActualWidth - clear.Right - reach;
            bool top = p.Y < clear.Top + reach, bottom = p.Y >= ActualHeight - clear.Bottom - reach;
            if (!(left || right) || !(top || bottom)) return IntPtr.Zero;
            handled = true;
            return top ? (left ? 13 : 14) : (left ? 16 : 17);   // HTTOPLEFT, HTTOPRIGHT, HTBOTTOMLEFT, HTBOTTOMRIGHT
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
