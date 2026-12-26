// Roda addition (11 Dec 2026, cards 887 and 888, answers 2700A to 2705A, 2707A and 2708A). Licensed under the Apache License 2.0,
// like the rest of this tree.
// The volume popup, one for the status panel's speaker and for the menu bar's speaker (2705A):
//   the speaker button (mutes) + the stepped edge with a needle + the percent,
//   the speaker list (the default one is shown; a click opens the others),
//   the microphone with its mute and its list (4363A),
//   a foldable "Programs" section: every program with a sound entry, each a stepped line, silent ones dimmed (2704B), with
//   the speaker it plays on under its name (4360A).
// The volume meter runs only while the popup is open (2708A): one timer, about 20 a second, stopped on close.

using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    /// <summary>The one audio service of the process; made on first use, tried again when it could not be made.</summary>
    internal static class AudioHub
    {
        private static AudioService _service;

        public static AudioService Get()
        {
            if (_service != null) return _service;
            try { _service = new AudioService((System.Windows.Application.Current?.Dispatcher) ?? Dispatcher.CurrentDispatcher); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Volume: no audio service: " + ex.Message); _service = null; }
            return _service;
        }
    }

    /// <summary>What both volume items share: the icon follows Windows' events, the wheel changes the volume (2702B),
    /// a middle click mutes (2703A), the tooltip shows the level at once, and a click opens the popup.</summary>
    internal sealed class VolumeSurface
    {
        private readonly FrameworkElement _hit;
        private readonly FrameworkElement _framed;
        private readonly Action<VolumeState, bool> _showIcon;
        private readonly Action<string> _showTip;
        private readonly Action<bool> _showAvailable;
        private readonly WheelSteps _wheel = new WheelSteps();
        private AudioService _svc;
        private VolumeFlyout _flyout;

        public VolumeSurface(FrameworkElement hit, Action<VolumeState, bool> showIcon, Action<string> showTip, Action<bool> showAvailable, FrameworkElement framed = null)
        {
            _hit = hit; _framed = framed ?? hit; _framed.Name = "SoundButton"; _showIcon = showIcon; _showTip = showTip; _showAvailable = showAvailable;
            hit.Loaded += (s, e) => { Connect(); Refresh(); };
            hit.Unloaded += (s, e) => Disconnect();
            hit.MouseWheel += OnWheel;
            hit.PreviewMouseDown += (s, e) =>
            {
                if (e.ChangedButton != MouseButton.Middle) return;
                if (Connect() && _svc.Available) { _svc.SetMuted(!_svc.Muted); Refresh(); }
                e.Handled = true;
            };
        }

        private bool Connect()
        {
            if (_svc == null)
            {
                _svc = AudioHub.Get();
                if (_svc != null) _svc.Changed += OnChanged;
            }
            return _svc != null;
        }

        private void Disconnect()
        {
            _flyout?.CloseAndDetach();
            if (_svc != null) { _svc.Changed -= OnChanged; _svc = null; }
        }

        private void OnChanged() => Refresh();

        public void Refresh()
        {
            if (_svc == null || !_svc.Available)
            {
                _showAvailable(false);
                _showTip(AutoTranslate.Text("No sound device found"));
                return;
            }
            _showAvailable(true);
            _showIcon(VolumeLogic.State(_svc.Muted, _svc.Percent), _svc.Muted);
            _showTip(_svc.Muted ? AutoTranslate.Text("Volume: muted") : string.Format(AutoTranslate.Text("Volume: {0} %"), _svc.Percent));
        }

        private void OnWheel(object sender, MouseWheelEventArgs e)
        {
            if (!Connect() || !_svc.Available) return;
            int notches = _wheel.Add(e.Delta);
            if (notches != 0)
            {
                bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                try
                {
                    _svc.SetPercent(VolumeLogic.Percent(VolumeLogic.Wheel(_svc.Percent / 100f, notches, shift)));
                    Refresh();
                }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Volume: " + ex.Message); }
            }
            e.Handled = true;
        }

        /// <summary>Opens or closes the popup under the item.</summary>
        public void Toggle()
        {
            if (!Connect() || !_svc.Available) return;
            if (_flyout == null) _flyout = new VolumeFlyout(_hit, _svc, _framed);
            _flyout.Toggle();
        }
    }

    internal sealed class VolumeFlyout
    {
        private const double RowHeight = 30;
        private static bool _programsFolded = true;   // remembered while Roda runs: folded the first time (2700A)

        private readonly AudioService _svc;
        private readonly Popup _popup;
        private readonly Border _frame;
        private readonly StackPanel _body = new StackPanel();
        private readonly DispatcherTimer _meter = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromMilliseconds(50) };
        private readonly HashSet<string> _speakerOpen = new HashSet<string>(StringComparer.Ordinal);
        private bool _speakersOpen;
        private bool _microphonesOpen;
        private string _refused;   // the program Windows would not move, until the next choice or the popup closes
        private string _signature;
        private readonly Dictionary<string, ProgramRow> _rows = new Dictionary<string, ProgramRow>(StringComparer.Ordinal);
        private SteppedControl _master;
        private Border _masterButton;
        private Viewbox _masterIcon;
        private TextBlock _masterPercent;
        private double _masterLevel;

        private sealed class ProgramRow
        {
            public ProgramInfo Info;
            public SteppedControl Level;
            public TextBlock Percent;
            public Viewbox Icon;
            public UIElement Line;
            public double Smooth;
        }

        public VolumeFlyout(FrameworkElement target, AudioService svc, FrameworkElement framed)
        {
            _svc = svc;
            // 2881A (13 Dec 2026): cut feet (6 px) and top thin double line, like Roda's menus and panels; the inside is the flyout template (3150A-3155A)
            _body.Margin = new Thickness(12);
            var inside = new FlyoutFrame { IconData = StatusIcons.VolumePath(VolumeState.Full), Title = "Volume", ShowClose = true, Body = _body };
            var frame = new DecoBorder { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(0, 0, 6, 6), RuleEdge = Dock.Top, Child = inside };
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarPanel");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            frame.SetResourceReference(DecoBorder.RuleProperty, "RodaBarLine");
            _frame = frame;
            _popup = new Popup { PlacementTarget = target, StaysOpen = false, AllowsTransparency = true, Child = _frame };
            PanelColumn.Fit(_popup, target);   // 2360A: in the action centre's column
            _popup.Opened += (s, e) => { IconFrame.SetOpen(framed, true); _svc.Changed += OnChanged; Rebuild(); _meter.Start(); };
            _popup.Closed += (s, e) => { IconFrame.SetOpen(framed, false); _meter.Stop(); _svc.Changed -= OnChanged; _refused = null; ClearMeters(); };
            _meter.Tick += (s, e) => Meter();
            MenuKeyboard.Follow(_popup);
        }

        public void CloseAndDetach()
        {
            _meter.Stop();
            _svc.Changed -= OnChanged;
            if (_popup.IsOpen) _popup.IsOpen = false;
            ClearMeters();
        }

        public void Toggle() => MenuKeyboard.Toggle(_popup);

        // ---------- small building blocks ----------

        private static TextBlock Text(string s, double size = RodaFonts.MediumSize)
        {
            var t = new TextBlock { Text = s, FontSize = size, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            t.SetResourceReference(TextBlock.ForegroundProperty, "MenuItemForeground");
            return t;
        }

        private static Viewbox Icon(double size)
        {
            var path = new Path { Width = StatusIcons.BarSize, Height = StatusIcons.BarSize, StrokeThickness = StatusIcons.StrokeThickness, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round };
            path.SetResourceReference(Shape.StrokeProperty, "MenuItemForeground");
            return new Viewbox { Width = size, Height = size, Child = path };
        }

        private static void Draw(Viewbox icon, string drawing) => ((Path)icon.Child).Data = Geometry.Parse(drawing);

        private static void ShowState(Viewbox icon, VolumeState state) => Draw(icon, StatusIcons.VolumePath(state));

        private static Border Clickable(UIElement child, Action onClick, string name)
        {
            var b = new DecoBorder { Background = Brushes.Transparent, Child = child, Cursor = Cursors.Hand, CornerRadius = new CornerRadius(4), BorderBrush = Brushes.Transparent, BorderThickness = new Thickness(1) };
            b.MouseEnter += (s, e) => b.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            b.MouseLeave += (s, e) => b.Background = Brushes.Transparent;
            b.MouseLeftButtonUp += (s, e) => { onClick(); e.Handled = true; };
            IconFrame.MakeKeyboardButton(b, onClick, name);
            return b;
        }

        private void OnChanged() => Update();

        // ---------- building ----------

        private void Rebuild() => IconFrame.KeepKeyboard(_body, Build);

        private void Build()
        {
            _body.Children.Clear();
            _rows.Clear();
            _signature = null;

            // 1. the speaker button, the stepped edge with a needle, the percent (2701A, 2707A)
            _masterIcon = Icon(22);
            _masterButton = Clickable(new Border { Width = 30, Height = 30, Child = _masterIcon }, ToggleMute, AutoTranslate.Text("Mute"));
            _master = new SteppedControl(SteppedKind.Edge) { Name = "SoundLevel", VerticalAlignment = VerticalAlignment.Center };
            _master.PercentChanged += p => Try(() => _svc.SetPercent(p), UpdateMaster);
            System.Windows.Automation.AutomationProperties.SetName(_master, AutoTranslate.Text("Volume"));
            _masterPercent = Text("");
            _masterPercent.Width = 44; _masterPercent.TextAlignment = TextAlignment.Right;
            var top = new Grid { Margin = new Thickness(0, 0, 0, 6) };
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            top.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(_master, 1); Grid.SetColumn(_masterPercent, 2);
            _masterButton.Margin = new Thickness(0, 0, 8, 0);
            top.Children.Add(_masterButton); top.Children.Add(_master); top.Children.Add(_masterPercent);
            _body.Children.Add(top);

            // 2. the speaker (887)
            _body.Children.Add(DeviceBox(AutoTranslate.Text("Speakers"), _svc.DefaultSpeakerName, _svc.Speakers(), _speakersOpen, open => _speakersOpen = open));

            // 3. the microphone (4363A)
            if (_svc.HasMicrophone) _body.Children.Add(BuildMicrophone());

            // 4. the programs (887, 2704B)
            BuildPrograms();
            UpdateMaster();
        }

        /// <summary>The default speaker or microphone; a click opens the others under it.</summary>
        private UIElement DeviceBox(string kind, string name, IReadOnlyList<SpeakerInfo> devices, bool open, Action<bool> setOpen)
        {
            var box = new StackPanel { Margin = new Thickness(0, 0, 0, 4) };
            var head = new Grid { Margin = new Thickness(8, 4, 8, 4) };
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var text = Text(name ?? kind);
            AutoTranslate.SetKeep(text, true);
            head.Children.Add(text);
            if (devices.Count > 1)
            {
                var arrow = Text(open ? "▴" : "▾", RodaFonts.SmallSize);
                Grid.SetColumn(arrow, 1);
                head.Children.Add(arrow);
            }
            var row = Clickable(head, () =>
            {
                if (devices.Count < 2) return;
                setOpen(!open);
                Rebuild();
            }, kind);
            if (name != null) AccessibleNames.Say(row, kind + ", " + name);
            row.BorderThickness = new Thickness(1);
            row.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            box.Children.Add(row);

            if (open)
            {
                foreach (SpeakerInfo device in devices)
                {
                    box.Children.Add(SpeakerRow(device.Name, device.IsDefault, false, () =>
                    {
                        setOpen(false);
                        if (!device.IsDefault) Try(() => _svc.SetDefaultDevice(device.Id), null);
                        Rebuild();
                    }));
                }
            }
            return box;
        }

        private UIElement BuildMicrophone()
        {
            bool muted = _svc.MicrophoneMuted;
            var icon = Icon(22);
            Draw(icon, StatusIcons.MicrophonePath(muted));
            string state = AutoTranslate.Text(muted ? "Muted" : "On");
            var mute = Clickable(new Border { Width = 30, Height = 26, Child = icon }, () => Try(() => _svc.SetMicrophoneMuted(!muted), Rebuild), AutoTranslate.Text("Mute the microphone"));
            System.Windows.Automation.AutomationProperties.SetItemStatus(mute, state);
            mute.ToolTip = AutoTranslate.Text(muted ? "Unmute the microphone" : "Mute the microphone");
            mute.VerticalAlignment = VerticalAlignment.Top;
            mute.Margin = new Thickness(0, 0, 8, 0);
            var box = DeviceBox(AutoTranslate.Text("Microphone"), _svc.MicrophoneName, _svc.Microphones(), _microphonesOpen, open => _microphonesOpen = open);
            var says = Text(state, RodaFonts.NoteSize);
            says.MinWidth = 44; says.Margin = new Thickness(8, 6, 0, 0); says.TextAlignment = TextAlignment.Right; says.VerticalAlignment = VerticalAlignment.Top;
            var line = new Grid { Margin = new Thickness(0, 2, 0, 0) };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(box, 1); Grid.SetColumn(says, 2);
            line.Children.Add(mute); line.Children.Add(box); line.Children.Add(says);
            return line;
        }

        /// <summary>A speaker to choose, with a dot on the chosen one; smaller in a program's own list.</summary>
        internal static UIElement SpeakerRow(string name, bool chosen, bool small, Action choose)
        {
            double above = small ? 2 : 3;
            var g = new Grid { Margin = new Thickness(8, above, 8, above) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(small ? 16 : 18) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.Children.Add(Text(chosen ? "●" : "", RodaFonts.SmallSize));
            var text = Text(name, small ? RodaFonts.NoteSize : RodaFonts.MediumSize);
            AutoTranslate.SetKeep(text, true);   // a speaker's name can be the person's own
            Grid.SetColumn(text, 1);
            g.Children.Add(text);
            Border row = Clickable(g, choose, name);
            AccessibleNames.Say(row, name);
            System.Windows.Automation.AutomationProperties.SetItemStatus(row, chosen ? AutoTranslate.Text("Selected") : "");
            return row;
        }

        private void BuildPrograms()
        {
            var list = _svc.Programs();
            var speakers = _svc.Speakers();
            _signature = Signature(list);
            var section = new StackPanel();
            var sep = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Margin = new Thickness(0, 4, 0, 2) };
            sep.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            _body.Children.Add(sep);

            // the header: the fold, the count, and who is playing while it is folded
            string title = string.Format(AutoTranslate.Text("Programs ({0})"), list.Count);
            var playing = list.Where(p => p.Active).Select(p => p.Name).ToList();
            string extra = "";
            if (_programsFolded && playing.Count == 1) extra = "  ·  " + string.Format(AutoTranslate.Text("{0} is playing"), playing[0]);
            else if (_programsFolded && playing.Count > 1) extra = "  ·  " + string.Format(AutoTranslate.Text("{0} and {1} more are playing"), playing[0], playing.Count - 1);
            ProgramInfo cutOff = list.FirstOrDefault(p => p.Active && IsAway(p, speakers));
            if (_programsFolded && cutOff != null) extra = "  ·  " + string.Format(AutoTranslate.Text("Not connected: {0}"), NameOfSpeaker(cutOff.ChosenSpeakerId));
            var headText = Text((_programsFolded ? "▸ " : "▾ ") + title + extra, RodaFonts.NoteSize);
            headText.Margin = new Thickness(8, 4, 8, 4);
            _body.Children.Add(Clickable(headText, () => { _programsFolded = !_programsFolded; Rebuild(); }, AutoTranslate.Text("Programs")));
            if (_programsFolded || list.Count == 0) return;

            // with one speaker there is nothing to choose, so the popup stays as it was
            bool choice = _svc.ProgramSpeakerSupported && (speakers.Count > 1 || list.Any(p => p.ChosenSpeakerId != null));
            foreach (ProgramInfo info in list)
            {
                var pr = new ProgramRow { Info = info };
                bool away = IsAway(info, speakers);
                bool hasLine = choice && !info.IsSystem;
                var grid = new Grid { MinHeight = RowHeight, Opacity = info.Active ? 1 : 0.5 };
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(26) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(choice ? 144 : 104) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                pr.Icon = Icon(18);
                string key = info.Key;
                var muteBtn = Clickable(new Border { Width = 24, Height = 24, Child = pr.Icon }, () => { Try(() => _svc.SetProgramMuted(key, !_rows[key].Info.Muted), Update); }, AutoTranslate.Text("Mute"));
                grid.Children.Add(muteBtn);

                var name = Text(info.IsSystem ? AutoTranslate.Text("System sounds") : info.Name, RodaFonts.NoteSize);
                AutoTranslate.SetKeep(name, true);
                name.ToolTip = name.Text;
                name.Margin = new Thickness(4, 0, 6, 0);
                var nameCell = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Children = { name } };
                if (hasLine)
                {
                    string shown = VolumeLogic.SpeakerShown(info.ChosenSpeakerId, info.Active, info.SpeakerId, _svc.DefaultSpeakerId);
                    nameCell.Children.Add(SpeakerLine(name.Text, shown == null ? AutoTranslate.Text("Default speaker") : NameOfSpeaker(shown), info.ChosenSpeakerId != null, _speakerOpen.Contains(key),
                        () => { if (!_speakerOpen.Add(key)) _speakerOpen.Remove(key); Rebuild(); }));
                }
                Grid.SetColumn(nameCell, 1); grid.Children.Add(nameCell);

                pr.Level = new SteppedControl(SteppedKind.Line) { VerticalAlignment = VerticalAlignment.Center };
                pr.Level.SetPercent(info.Percent);
                AccessibleNames.Say(pr.Level, name.Text);
                pr.Level.PercentChanged += p => { Try(() => _svc.SetProgramPercent(key, p), null); _rows[key].Info.Percent = p; pr.Percent.Text = p + " %"; };
                Grid.SetColumn(pr.Level, 2); grid.Children.Add(pr.Level);

                pr.Percent = Text(info.Percent + " %", RodaFonts.NoteSize);
                pr.Percent.Width = 44; pr.Percent.TextAlignment = TextAlignment.Right; pr.Percent.Opacity = 0.7;
                Grid.SetColumn(pr.Percent, 3); grid.Children.Add(pr.Percent);

                ShowState(pr.Icon, VolumeLogic.State(info.Muted, info.Percent));
                pr.Line = grid;
                _rows[key] = pr;
                section.Children.Add(grid);
                if (hasLine && _speakerOpen.Contains(key)) section.Children.Add(BuildProgramSpeakers(info, speakers, away));
                if (_refused == key) section.Children.Add(Notice(string.Format(AutoTranslate.Text("Windows did not let {0} use another speaker."), name.Text), null, null, null));
                if (away)
                {
                    string to = _svc.DefaultSpeakerName ?? AutoTranslate.Text("Default speaker");
                    section.Children.Add(Notice(string.Format(AutoTranslate.Text("{0} is not connected."), NameOfSpeaker(info.ChosenSpeakerId)),
                        string.Format(AutoTranslate.Text("The sound goes to {0} until it is back."), to),
                        string.Format(AutoTranslate.Text("Stay on {0}"), to), () => Choose(info, null)));
                }
            }
            _body.Children.Add(section);   // 3154A: no scroll bar of its own; the frame's body scrolls
        }

        /// <summary>4361A: its own speaker is unplugged or switched off, so Windows plays it on the default one.</summary>
        private static bool IsAway(ProgramInfo info, IReadOnlyList<SpeakerInfo> speakers) =>
            info.ChosenSpeakerId != null && speakers.All(s => s.Id != info.ChosenSpeakerId);

        private string NameOfSpeaker(string id) => _svc.SpeakerName(id) ?? AutoTranslate.Text("The chosen speaker");

        /// <summary>4360A: where a program plays, under its name; a click opens the choice. Its own speaker stands out from the default.</summary>
        internal static Border SpeakerLine(string program, string speaker, bool own, bool open, Action toggle)
        {
            var icon = Icon(13);
            ShowState(icon, VolumeState.Low);
            var text = Text(speaker, RodaFonts.SmallSize);
            var arrow = Text(open ? "▴" : "▾", RodaFonts.SmallSize);
            foreach (TextBlock part in new[] { text, arrow })
            {
                part.FontFamily = RodaFonts.Small;
                part.FontWeight = own ? FontWeights.SemiBold : FontWeights.Normal;
                if (!own) part.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                AutoTranslate.SetKeep(part, true);
            }
            text.Margin = new Thickness(3, 0, 3, 0);
            var line = new Grid { Margin = new Thickness(2, 0, 2, 0) };
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            line.ColumnDefinitions.Add(new ColumnDefinition());
            line.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            Grid.SetColumn(text, 1); Grid.SetColumn(arrow, 2);
            line.Children.Add(icon); line.Children.Add(text); line.Children.Add(arrow);
            Border row = Clickable(line, toggle, AutoTranslate.Text("Speaker choice for this program"));
            AccessibleNames.Say(row, program + ", " + speaker);
            row.HorizontalAlignment = HorizontalAlignment.Left;
            row.ToolTip = speaker;
            return row;
        }

        /// <summary>Something about one program's speaker, under its row, with a button when there is something to do.</summary>
        internal static Border Notice(string what, string then, string button, Action act)
        {
            var lines = new StackPanel();
            foreach (string s in new[] { what, then })
            {
                if (s == null) continue;
                var text = Text(s, RodaFonts.NoteSize);
                text.TextWrapping = TextWrapping.Wrap;
                AutoTranslate.SetKeep(text, true);
                if (s == what) { text.FontWeight = FontWeights.SemiBold; text.SetResourceReference(TextBlock.ForegroundProperty, "RodaAlertYellow"); }
                lines.Children.Add(text);
            }
            if (button != null)
            {
                var label = Text(button, RodaFonts.NoteSize);
                AutoTranslate.SetKeep(label, true);
                var press = new Button { Content = label, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 5, 0, 2), Padding = new Thickness(9, 3, 9, 3) };
                press.SetResourceReference(FrameworkElement.StyleProperty, "RodaButton");
                AccessibleNames.Say(press, button);
                press.Click += (s, e) => act();
                lines.Children.Add(press);
            }
            var box = new DecoBorder { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(8, 5, 8, 5), Margin = new Thickness(26, 2, 0, 6), Child = lines };
            box.SetResourceReference(Border.BorderBrushProperty, "RodaAlertYellow");
            return box;
        }

        /// <summary>Per-program speaker (887, experimental): the unofficial Windows call, hidden when Windows refuses.</summary>
        private UIElement BuildProgramSpeakers(ProgramInfo info, IReadOnlyList<SpeakerInfo> speakers, bool away)
        {
            var box = new StackPanel { Margin = new Thickness(26, 0, 0, 4) };
            var label = Text(AutoTranslate.Text("Play on (experimental)"), RodaFonts.SmallSize);
            label.Opacity = 0.7; label.Margin = new Thickness(8, 2, 8, 2);
            box.Children.Add(label);

            void Add(string text, string id) => box.Children.Add(SpeakerRow(text, info.ChosenSpeakerId == id, true, () => Choose(info, id)));
            Add(AutoTranslate.Text("Follow the default speaker"), null);
            foreach (SpeakerInfo sp in speakers) Add(sp.Name, sp.Id);
            if (away) Add(string.Format(AutoTranslate.Text("{0} (not connected)"), NameOfSpeaker(info.ChosenSpeakerId)), info.ChosenSpeakerId);
            return box;
        }

        private void Choose(ProgramInfo info, string speakerId)
        {
            _refused = null;
            Try(() => { if (!_svc.SetProgramSpeaker(info.Pids, speakerId)) _refused = info.Key; }, null);
            _speakerOpen.Remove(info.Key);
            Rebuild();
        }

        private static string Signature(IReadOnlyList<ProgramInfo> list) =>
            string.Join("|", list.Select(p => p.Key + ":" + p.Name + ":" + p.Active + ":" + p.SpeakerId + ":" + p.ChosenSpeakerId));

        // ---------- following Windows while the popup is open ----------

        private bool Dragging => (_master != null && _master.IsMouseCaptured) || _rows.Values.Any(r => r.Level.IsMouseCaptured);

        private void Update()
        {
            if (!_popup.IsOpen) return;
            if (!_svc.Available) { _popup.IsOpen = false; return; }
            if (Dragging) return;
            var list = _svc.Programs();
            if (Signature(list) != _signature || _lastSpeaker != _svc.DefaultSpeakerId || _lastSpeakerCount != _svc.Speakers().Count || _lastMicrophone != MicrophoneNow)
            {
                Rebuild();   // the programs or the speakers changed (a new program, a device plugged in): draw the lists again
                return;
            }
            UpdateMaster();
            foreach (ProgramInfo info in list)
            {
                if (!_rows.TryGetValue(info.Key, out ProgramRow r)) continue;
                r.Info = info;
                r.Level.SetPercent(info.Percent);
                r.Percent.Text = info.Percent + " %";
                ShowState(r.Icon, VolumeLogic.State(info.Muted, info.Percent));
            }
        }

        private string _lastSpeaker;
        private int _lastSpeakerCount;
        private string _lastMicrophone;
        private string MicrophoneNow => _svc.HasMicrophone + ":" + _svc.MicrophoneMuted + ":" + _svc.MicrophoneName;

        private void UpdateMaster()
        {
            if (_master == null) return;
            _lastSpeaker = _svc.DefaultSpeakerId;
            _lastSpeakerCount = _svc.Speakers().Count;
            _lastMicrophone = MicrophoneNow;
            _master.SetPercent(_svc.Percent);
            _masterPercent.Text = _svc.Muted ? "–" : _svc.Percent + " %";
            ShowState(_masterIcon, VolumeLogic.State(_svc.Muted, _svc.Percent));
            _master.Opacity = _svc.Muted ? 0.45 : 1;
            System.Windows.Automation.AutomationProperties.SetHelpText(_master,
                string.Format(AutoTranslate.Text("Volume, {0} %"), _svc.Percent));
        }

        private void ToggleMute() => Try(() => _svc.SetMuted(!_svc.Muted), UpdateMaster);

        private void Try(Action a, Action after)
        {
            try { a(); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Volume: " + ex.Message); }
            after?.Invoke();
        }

        // ---------- the volume meter (2708A): about 20 a second, only while the popup is open ----------

        private void Meter()
        {
            if (!_popup.IsOpen || _master == null) return;
            WakeTrace.Count("volume meter (popup open)");
            double raw = _svc.Muted ? 0 : _svc.PeakOfSpeaker();
            _masterLevel = Math.Max(raw, _masterLevel * 0.82);
            _master.SetPeak(_masterLevel);
            foreach (ProgramRow r in _rows.Values)
            {
                double p = r.Info.Active && !r.Info.Muted ? _svc.PeakOfProgram(r.Info.Key) : 0;
                r.Smooth = Math.Max(p, r.Smooth * 0.82);
                r.Level.SetPeak(r.Smooth);
            }
        }

        private void ClearMeters()
        {
            _masterLevel = 0;
            _master?.SetPeak(0);
            foreach (ProgramRow r in _rows.Values) { r.Smooth = 0; r.Level.SetPeak(0); }
        }
    }
}
