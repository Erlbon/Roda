// Roda addition (26 Dec 2026, cards 4342B-4349B). Licensed under the Apache License 2.0. The deck's face: a band along
// the bottom of the Media room's screen (4343B), an app bar like the room's top bar, so the players stand above it. It
// shows what the DeckController says and passes on what is pressed.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;
using Shape = System.Windows.Shapes.Path;
using ManagedShell.AppBar;
using ManagedShell.Common.Helpers;
using Roda.Common;

namespace Roda.FeatureDesktops.Deck
{
    public sealed class DeckBar : AppBarWindow
    {
        public const double DeckHeightDip = 176;
        private const double FaceWidth = 1080;

        private readonly DeckController _deck;
        private readonly DockPanel _face = new DockPanel { Width = FaceWidth, Height = DeckHeightDip };
        private readonly Meter _left = new Meter("L"), _right = new Meter("R");
        private readonly Dial _dial = new Dial();
        private readonly TextBlock _title = new TextBlock { Foreground = DeckPaint.Blue, FontFamily = RodaFonts.Text, FontSize = RodaFonts.MediumSize, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly Button _get = new Button { Content = "Get VLC...", Focusable = false, Padding = new Thickness(8, 0, 8, 0), Visibility = Visibility.Collapsed };
        private readonly Dictionary<DialBand, RadioButton> _bands = new Dictionary<DialBand, RadioButton>();
        private readonly Knob _tune = new Knob("Tune", 46);
        private readonly Knob _bass = new Knob("Bass", 34), _treble = new Knob("Treble", 34), _balance = new Knob("Balance", 34), _volume = new Knob("Volume", 34);
        private readonly Shape _playIcon = KeyFace(PlayerIcons.Play);
        private readonly TextBlock _tapeLabel = SlotLabel(), _discLabel = SlotLabel();
        private readonly Popup _list = new Popup { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Top };
        private readonly DispatcherTimer _needles, _slow;

        public FeatureDesktop Desktop { get; }

        /// <summary>The fold button on the deck was pressed (4343B).</summary>
        public event Action FoldPressed;

        public DeckBar(AppBarManager appBarManager, ExplorerHelper explorerHelper, FullScreenHelper fullScreenHelper,
            AppBarScreen screen, FeatureDesktop desktop, DeckController deck)
            : base(appBarManager, explorerHelper, fullScreenHelper, screen, AppBarEdge.Bottom, AppBarMode.Normal, DeckHeightDip)
        {
            Desktop = desktop;
            _deck = deck;
            ShowActivated = false;
            ProcessScreenChanges = false;   // the host rebuilds the bars when the screens change
            Title = "Roda " + FeatureKinds.DisplayName(desktop.Kind) + " deck";
            Background = DeckPaint.Wood;
            SourceInitialized += (s, e) =>
            {
                DpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                UpdatePosition();
            };
            Build();

            // the needles move only while the deck is on the screen (4346A)
            _needles = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(50) };
            _needles.Tick += (s, e) => Needles();
            _slow = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
            _slow.Tick += (s, e) => Refresh();
            _needles.Start();
            _slow.Start();
            _deck.Changed += Refresh;
            Closed += (s, e) =>
            {
                _needles.Stop();
                _slow.Stop();
                _list.IsOpen = false;
                _deck.Changed -= Refresh;
            };
            if (_deck.Band == DialBand.Tv) _ = _deck.ReadChannels();
            Refresh();
        }

        #region The face

        private static TextBlock SlotLabel() => new TextBlock
        {
            Foreground = DeckPaint.PaperInk,
            FontFamily = RodaFonts.Small,
            FontSize = RodaFonts.NoteSize,
            TextTrimming = TextTrimming.CharacterEllipsis,
            VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(6, 0, 6, 0),
        };

        private static Shape KeyFace(string data) =>
            new Shape { Data = Geometry.Parse(data), Fill = DeckPaint.Ink, Stroke = DeckPaint.Ink, StrokeThickness = 1, Width = 16, Height = 16, IsHitTestVisible = false };

        private Button Key(string name, object content, Action pressed, double width = 36)
        {
            var key = new Button { Content = content, Width = width, Height = 28, Margin = new Thickness(1, 0, 1, 0), Padding = new Thickness(0), Focusable = false, ToolTip = name };
            AutomationProperties.SetName(key, name);
            key.Click += (s, e) =>
            {
                Sound(DeckSounds.Key);
                pressed();
            };
            return key;
        }

        private void Sound(Action sound)
        {
            if (!_deck.Memory.Silent) sound();
        }

        private static UIElement Labelled(string label, Knob knob)
        {
            var stack = new StackPanel { Width = 58, VerticalAlignment = VerticalAlignment.Center };
            knob.HorizontalAlignment = HorizontalAlignment.Center;
            stack.Children.Add(knob);
            stack.Children.Add(new TextBlock { Text = label, Foreground = DeckPaint.Ink, FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 0) });
            return stack;
        }

        private void Build()
        {
            var silver = new Border { Background = DeckPaint.Silver, Margin = new Thickness(20, 6, 20, 6) };
            var rows = new DockPanel { Margin = new Thickness(10, 8, 10, 6) };
            silver.Child = rows;
            _face.Children.Add(silver);

            // the glass: meters, the title and dial, the band switch, the tuning knob
            var glass = new Border { Background = DeckPaint.Glass, Height = 90, Padding = new Thickness(8) };
            var upper = new DockPanel();
            glass.Child = upper;
            DockPanel.SetDock(glass, Dock.Top);
            rows.Children.Add(glass);

            foreach (Meter meter in new[] { _left, _right })
            {
                meter.Margin = new Thickness(0, 0, 8, 0);
                meter.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(meter, Dock.Left);
                upper.Children.Add(meter);
            }

            var fold = Key("Fold the deck away", "▾", () => FoldPressed?.Invoke(), 22);
            fold.VerticalAlignment = VerticalAlignment.Top;
            DockPanel.SetDock(fold, Dock.Right);
            upper.Children.Add(fold);

            _tune.Step = step =>
            {
                if (_deck.Band == DialBand.Tape) _deck.Wind(5 * step);
                else _deck.Tune(_deck.Tuned + step);
            };
            _tune.VerticalAlignment = VerticalAlignment.Center;
            _tune.Margin = new Thickness(8, 0, 8, 0);
            DockPanel.SetDock(_tune, Dock.Right);
            upper.Children.Add(_tune);

            var switches = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Width = 62 };
            foreach (var (band, name) in new[] { (DialBand.Radio, "RADIO"), (DialBand.Tape, "TAPE"), (DialBand.Tv, "TV") })
            {
                var b = new RadioButton { Content = name, Foreground = DeckPaint.Blue, FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, Focusable = false, Margin = new Thickness(0, 2, 0, 2) };
                DialBand chosen = band;
                b.Checked += (s, e) =>   // not Click: a screen reader's choice raises none
                {
                    if (_deck.Band == chosen) return;
                    Sound(DeckSounds.Key);
                    _deck.SetBand(chosen);
                };
                _bands[band] = b;
                switches.Children.Add(b);
            }
            DockPanel.SetDock(switches, Dock.Right);
            upper.Children.Add(switches);

            var middle = new StackPanel { Margin = new Thickness(6, 0, 6, 0) };
            var line = new DockPanel { Margin = new Thickness(14, 2, 14, 4), Height = 20 };
            _get.Click += (s, e) => FeatureDesktopHost.GetPart?.Invoke(DeckController.VlcPart);
            DockPanel.SetDock(_get, Dock.Right);
            line.Children.Add(_get);
            line.Children.Add(_title);
            middle.Children.Add(line);
            _dial.Wound += _deck.WindTo;
            _dial.Tuned += _deck.Tune;
            middle.Children.Add(_dial);
            upper.Children.Add(middle);

            // under the glass: the slots, the keys, the knobs
            var lower = new DockPanel { Margin = new Thickness(0, 8, 0, 0) };
            rows.Children.Add(lower);

            var knobs = new StackPanel { Orientation = Orientation.Horizontal };
            knobs.Children.Add(Labelled("BASS", _bass));
            knobs.Children.Add(Labelled("TREBLE", _treble));
            knobs.Children.Add(Labelled("BALANCE", _balance));
            knobs.Children.Add(Labelled("VOLUME", _volume));
            DockPanel.SetDock(knobs, Dock.Right);
            lower.Children.Add(knobs);
            _bass.Turned += v => _deck.SetTone(Decibels(v), _deck.Memory.Treble);
            _treble.Turned += v => _deck.SetTone(_deck.Memory.Bass, Decibels(v));
            _balance.Turned += v => SpeakerVolume.SetBalance?.Invoke((float)(v * 2 - 1));
            _volume.Turned += v => SpeakerVolume.Set?.Invoke((int)Math.Round(v * 100));

            var left = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            left.Children.Add(Slot("Tape", _tapeLabel, TapeMenu));
            left.Children.Add(Slot("Compact disc", _discLabel, DiscMenu));
            left.Children.Add(new Border { Width = 12 });
            left.Children.Add(Key("Previous", KeyFace(PlayerIcons.Previous), () => _deck.Skip(false)));
            left.Children.Add(Key("Back 10 seconds", KeyFace("M8,2 L1,8 L8,14 Z M15,2 L8,8 L15,14 Z"), () => _deck.Wind(-10)));
            left.Children.Add(Key("Stop", KeyFace("M3,3 L13,3 L13,13 L3,13 Z"), _deck.Stop));
            left.Children.Add(Key("Play or pause", _playIcon, _deck.PlayPause, 46));
            left.Children.Add(Key("On 10 seconds", KeyFace("M1,2 L8,8 L1,14 Z M8,2 L15,8 L8,14 Z"), () => _deck.Wind(10)));
            left.Children.Add(Key("Next", KeyFace(PlayerIcons.Next), () => _deck.Skip(true)));
            var listKey = Key("The list: tracks, stations or channels", "LIST", OpenList, 44);
            listKey.FontSize = RodaFonts.SmallSize;
            listKey.Margin = new Thickness(10, 0, 0, 0);
            _list.PlacementTarget = listKey;
            left.Children.Add(listKey);
            lower.Children.Add(left);

            // a screen narrower than the face makes it smaller; a wider one stretches the glass
            var box = new Viewbox { Child = _face, StretchDirection = StretchDirection.DownOnly, Stretch = Stretch.Uniform };
            SizeChanged += (s, e) => _face.Width = Math.Max(FaceWidth, ActualWidth);
            Content = box;
        }

        private static double Decibels(double knob) => Math.Round((knob - 0.5) * 24);

        private FrameworkElement Slot(string name, TextBlock label, Func<ContextMenu> menu)
        {
            var paper = new Border { Background = DeckPaint.Paper, CornerRadius = new CornerRadius(2), Height = 24, Child = label };
            var stack = new StackPanel { Width = 134 };
            stack.Children.Add(paper);
            stack.Children.Add(new Border { Background = DeckPaint.Glass, Height = 4, CornerRadius = new CornerRadius(2), Margin = new Thickness(8, 3, 8, 0) });
            var slot = new Button { Content = stack, Padding = new Thickness(2), Margin = new Thickness(0, 0, 6, 0), Focusable = false, Background = DeckPaint.Slot, ToolTip = $"{name}: put in or eject" };
            AutomationProperties.SetName(slot, name);
            slot.Click += (s, e) =>
            {
                ContextMenu m = menu();
                m.PlacementTarget = slot;
                m.Placement = PlacementMode.Top;
                m.IsOpen = true;
            };
            return slot;
        }

        private static MenuItem Item(string header, Action click, bool enabled = true)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled };
            item.Click += (s, e) => click();
            return item;
        }

        private ContextMenu TapeMenu()
        {
            var menu = new ContextMenu();
            menu.Items.Add(Item("Put in a folder...", () => PickFolder("The tape: a folder of music or films", f => _deck.PutIn(f))));
            menu.Items.Add(Item("Put in a playlist...", () => PickList("The tape: a playlist", f => _deck.PutIn(f))));
            menu.Items.Add(Item("Eject", () => _deck.Eject(false), _deck.Memory.Tape != null));
            return menu;
        }

        private ContextMenu DiscMenu()
        {
            var menu = new ContextMenu();
            foreach (DriveInfo drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom))
            {
                string letter = drive.Name.TrimEnd('\\');
                menu.Items.Add(Item($"Play the disc in {letter}",() => Inserted(() => _deck.PutInDisc(letter)), drive.IsReady));
            }
            menu.Items.Add(Item("Put in an album folder...", () => PickFolder("The CD: an album's folder", f => _deck.PutInDisc(f))));
            menu.Items.Add(Item("Eject", () => _deck.Eject(true), _deck.Memory.Disc != null));
            return menu;
        }

        private void Inserted(Action put)
        {
            Sound(DeckSounds.Insert);
            put();
        }

        private void PickFolder(string title, Action<string> picked)
        {
            var dialog = new Microsoft.Win32.OpenFolderDialog { Title = title };
            if (dialog.ShowDialog() == true) Inserted(() => picked(dialog.FolderName));
        }

        private void PickList(string title, Action<string> picked)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = "Playlists (*.m3u;*.m3u8)|*.m3u;*.m3u8" };
            if (dialog.ShowDialog() == true) Inserted(() => picked(dialog.FileName));
        }

        /// <summary>Everything on the band, with a box to narrow it: channel lists are long.</summary>
        private void OpenList()
        {
            DialBand band = _deck.Band;
            var names = _deck.Names;
            var find = new TextBox { Margin = new Thickness(0, 0, 0, 6) };
            AutomationProperties.SetName(find, "Find in the list");
            var list = new ListBox { Height = 300, DisplayMemberPath = "Name" };
            VirtualizingPanel.SetIsVirtualizing(list, true);
            void Fill() => list.ItemsSource = names.Where(n => find.Text.Length == 0 || n.Name.Contains(find.Text, StringComparison.CurrentCultureIgnoreCase)).ToList();
            find.TextChanged += (s, e) => Fill();
            Fill();
            list.MouseLeftButtonUp += (s, e) =>
            {
                if (list.SelectedItem is not DeckItem item) return;
                _list.IsOpen = false;
                Inserted(() => _deck.Tune(names.ToList().IndexOf(item)));
            };

            var stack = new StackPanel { Width = 340 };
            stack.Children.Add(find);
            stack.Children.Add(list);
            void Under(string header, Action click)
            {
                var b = new Button { Content = header, Margin = new Thickness(0, 6, 0, 0) };
                b.Click += (s, e) =>
                {
                    _list.IsOpen = false;
                    click();
                };
                stack.Children.Add(b);
            }
            if (band == DialBand.Radio)
            {
                Under("Add a station...", () =>
                {
                    var box = new DeckAddressBox("Add a station", withName: true);
                    if (box.ShowDialog() == true) _deck.AddStation(box.EnteredName, box.Address);
                });
                if (names.Count > 0) Under("Remove the station tuned in", () => _deck.RemoveStation(_deck.Memory.Station));
            }
            else if (band == DialBand.Tv)
            {
                Under("Channel list from an address...", () =>
                {
                    var box = new DeckAddressBox("TV channel list (M3U)", withName: false);
                    if (box.ShowDialog() == true) _ = _deck.SetChannels(box.Address);
                });
                Under("Channel list from a file...", () => PickList("TV channel list", f => _ = _deck.SetChannels(f)));
            }

            var frame = new Border { Padding = new Thickness(8), BorderThickness = new Thickness(1), Child = stack };
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            _list.Child = frame;
            _list.IsOpen = true;
        }

        #endregion

        #region What it shows

        private void Needles()
        {
            var (left, right) = SpeakerVolume.Levels?.Invoke() ?? (0f, 0f);
            _left.Feed(left);
            _right.Feed(right);
        }

        private void Refresh()
        {
            DialBand band = _deck.Band;
            foreach (var pair in _bands) pair.Value.IsChecked = pair.Key == band;

            var state = _deck.State;
            var other = _deck.Other;
            string playing = state.Active ? _deck.Playing : other?.Text;
            _get.Visibility = _deck.HasEngine ? Visibility.Collapsed : Visibility.Visible;
            _title.Text = _deck.Problem
                ?? playing
                ?? (!_deck.HasEngine ? "The deck needs VLC's engine for tapes, discs, radio and TV."
                    : "Put in a tape or a disc, or turn the switch to RADIO or TV.");
            _playIcon.Data = Geometry.Parse(state.Playing || (!state.Active && other?.Playing == true) ? PlayerIcons.Pause : PlayerIcons.Play);

            if (!_dial.Held)
            {
                if (band == DialBand.Tape)
                {
                    var (position, length, canWind) = _deck.Position;
                    _dial.ShowPosition(position, length, canWind, state.Active || other != null ? "" : "0:00");
                }
                else _dial.ShowNames(_deck.Names.Select(n => n.Name).ToList(), _deck.Tuned,
                    band == DialBand.Radio ? "No stations yet: LIST, then Add a station" : "No channels yet: LIST, then choose a channel list");
            }

            _tapeLabel.Text = _deck.Memory.Tape is string tape ? Label(tape) : "tape";
            _discLabel.Text = _deck.Memory.Disc is string disc ? Label(disc) : "CD";

            // 4348B: always drawn, dimmed when they cannot work: bass and treble work on the deck's own sound only
            _bass.IsEnabled = _treble.IsEnabled = _deck.HasEngine && (state.Active || other?.Playing != true);
            if (!_bass.IsMouseCaptured) _bass.Value = 0.5 + _deck.Memory.Bass / 24;
            if (!_treble.IsMouseCaptured) _treble.Value = 0.5 + _deck.Memory.Treble / 24;
            float? balance = SpeakerVolume.Balance?.Invoke();
            _balance.IsEnabled = balance != null;
            if (!_balance.IsMouseCaptured) _balance.Value = ((balance ?? 0) + 1) / 2;
            var volume = SpeakerVolume.Current?.Invoke();
            _volume.IsEnabled = volume != null;
            if (!_volume.IsMouseCaptured && volume is var (percent, muted)) _volume.Value = muted ? 0 : percent / 100.0;
        }

        private static string Label(string source)
        {
            string name = System.IO.Path.GetFileNameWithoutExtension(source.TrimEnd('\\', '/'));
            return string.IsNullOrEmpty(name) ? source : name;
        }

        #endregion

        #region The window

        public void CloseBar()
        {
            AllowClose = true;
            Close();
        }

        protected override void OnFullScreenLeave() => AppBars.RaiseQuietly(this, Handle);

        protected override IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            AppBars.RegisterWithNewExplorer(this, _appBarManager, msg);
            AppBars.InsistOnTopmost(msg, lParam);
            return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
        }

        protected override void SetScreenProperties(ScreenSetupReason reason)
        {
            if (reason == ScreenSetupReason.DpiChange) UpdatePosition();
        }

        #endregion
    }

    /// <summary>A name and an address, or an address alone: a station or a channel list.</summary>
    internal sealed class DeckAddressBox : Window
    {
        private readonly TextBox _name = new TextBox { Width = 360 };
        private readonly TextBox _address = new TextBox { Width = 360 };

        public string EnteredName => _name.Text.Trim().Length > 0 ? _name.Text.Trim() : Address;
        public string Address => _address.Text.Trim();

        public DeckAddressBox(string title, bool withName)
        {
            Title = title;
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            Topmost = true;

            var stack = new StackPanel { Margin = new Thickness(14) };
            void Row(string label, TextBox box)
            {
                stack.Children.Add(new TextBlock { Text = label, Margin = new Thickness(0, 4, 0, 2) });
                AutomationProperties.SetName(box, label);
                stack.Children.Add(box);
            }
            if (withName) Row("Name on the dial", _name);
            Row("Address (http...)", _address);
            var ok = new Button { Content = "OK", IsDefault = true, MinWidth = 80, Margin = new Thickness(0, 0, 8, 0), IsEnabled = false };
            _address.TextChanged += (s, e) => ok.IsEnabled = Address.Contains("://");
            ok.Click += (s, e) => DialogResult = true;
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(new Button { Content = "Cancel", IsCancel = true, MinWidth = 80 });
            stack.Children.Add(buttons);
            Content = stack;
            Loaded += (s, e) => (withName ? _name : _address).Focus();
        }
    }
}
#endif
