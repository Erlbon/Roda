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
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using System.Windows.Threading;
using Shape = System.Windows.Shapes.Path;
using ManagedShell.AppBar;
using ManagedShell.Common.Helpers;
using Roda.Common;

namespace Roda.FeatureDesktops.Deck
{
    public sealed class DeckBar : AppBarWindow
    {
        public const double DeckHeightDip = 150;
        private const double FaceWidth = 1080;

        private readonly DeckController _deck;
        private readonly DockPanel _face = new DockPanel { Width = FaceWidth, Height = DeckHeightDip };
        private readonly Meter _left = new Meter("L"), _right = new Meter("R");
        private readonly Dial _dial = new Dial();
        private readonly IndicatorLamp _stereoLamp = new IndicatorLamp("STEREO", "#FF4236", "#3E1716", 54);
        private readonly IndicatorLamp _bandLamp = new IndicatorLamp("FILE", "#4FE882", "#163322", 44);
        private readonly TextBlock _title = new TextBlock { Foreground = DeckPaint.Blue, FontFamily = RodaFonts.Text, FontSize = RodaFonts.MediumSize, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly Button _get = new Button { Content = "Get VLC...", Style = DeckStyles.GlassAction, Focusable = false, Visibility = Visibility.Collapsed };
        private readonly Dictionary<DialBand, RadioButton> _bands = new Dictionary<DialBand, RadioButton>();
        private readonly Knob _volume = new Knob("Volume", 50) { OnGlass = true };
        private readonly Knob _bass = new Knob("Bass", 42), _treble = new Knob("Treble", 42), _balance = new Knob("Balance", 42);
        private readonly TextBlock _bassReadout = Readout(), _trebleReadout = Readout(), _balanceReadout = Readout();
        private int _lastVolumeSet = -1;
        private readonly Border _playDotHalo = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(1), Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent };
        private readonly Border _playDot = new Border { Width = 5, Height = 5, CornerRadius = new CornerRadius(2.5), Background = DeckPaint.Solid("#2C343B") };
        private readonly Border _toneDotHalo = new Border { CornerRadius = new CornerRadius(4), Padding = new Thickness(1), Margin = new Thickness(0, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent };
        private readonly Border _toneDot = new Border { Width = 5, Height = 5, CornerRadius = new CornerRadius(2.5), Background = DeckPaint.Solid("#2C343B") };
        private readonly Popup _list = new Popup { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Top };
        private readonly Popup _tonePopup = new Popup { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Top };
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
            Background = DeckPaint.ChassisBottom;
            SourceInitialized += (s, e) =>
            {
                DpiScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
                UpdatePosition();
            };
            Build();

            // the needles move only while the deck is on the screen (4346A)
            _needles = new DispatcherTimer(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(16) };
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
                _tonePopup.IsOpen = false;
                _deck.Changed -= Refresh;
            };
            if (_deck.Band == DialBand.Tv) _ = _deck.ReadChannels();
            Refresh();
        }

        #region The face

        private static TextBlock Readout()
        {
            var tb = new TextBlock
            {
                FontFamily = RodaFonts.Mono,
                FontSize = RodaFonts.SmallSize,
                Opacity = 0.72,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 2, 0, 0),
            };
            tb.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            return tb;
        }

        private static double Decibels(double knob) => Math.Round((knob - 0.5) * 24);

        private Button StripKey(string name, object label, Action pressed, double width = 62, bool loadStyle = false)
        {
            var key = new Button
            {
                Content = label,
                Style = loadStyle ? DeckStyles.LoadPushBar : DeckStyles.PushBar,
                Width = width,
                Height = 30,
                Focusable = false,
                ToolTip = name,
            };
            AutomationProperties.SetName(key, name);
            key.Click += (s, e) =>
            {
                Sound(DeckSounds.Key);
                pressed();
            };
            return key;
        }

        private Button FoldButton()
        {
            var icon = new Shape
            {
                Data = DeckPaint.FoldIcon(),
                Stroke = DeckPaint.Ink,
                StrokeThickness = 1.5,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
                Width = 11,
                Height = 11,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 5, 0),
                IsHitTestVisible = false,
            };
            var content = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            content.Children.Add(icon);
            content.Children.Add(new TextBlock
            {
                Text = "Fold away",
                Foreground = DeckPaint.Ink,
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            });
            var fold = new Button
            {
                Content = content,
                Style = DeckStyles.FoldKey,
                Height = 18,
                VerticalAlignment = VerticalAlignment.Center,
                Focusable = false,
                ToolTip = "Fold the deck away",
            };
            AutomationProperties.SetName(fold, "Fold the deck away");
            fold.Click += (s, e) =>
            {
                Sound(DeckSounds.Key);
                FoldPressed?.Invoke();
            };
            return fold;
        }

        private void Sound(Action sound)
        {
            if (!_deck.Memory.Silent) sound();
        }

        private void Build()
        {
            // solid oiled American walnut side cheeks framing the brushed aluminum receiver
            var leftCheek = new WoodCheek(left: true);
            DockPanel.SetDock(leftCheek, Dock.Left);
            _face.Children.Add(leftCheek);

            var rightCheek = new WoodCheek(left: false);
            DockPanel.SetDock(rightCheek, Dock.Right);
            _face.Children.Add(rightCheek);

            // center chassis between the walnut side cheeks
            var chassis = new DockPanel();
            _face.Children.Add(chassis);

            // thin walnut top cabinet edge peeking above the silver faceplate
            var woodTop = new Border { Background = DeckPaint.WoodTopLip, Height = 3 };
            DockPanel.SetDock(woodTop, Dock.Top);
            chassis.Children.Add(woodTop);

            // bottom dark chassis shadow lip
            var bottomLip = new Border { Background = DeckPaint.ChassisBottom, Height = 2 };
            DockPanel.SetDock(bottomLip, Dock.Bottom);
            chassis.Children.Add(bottomLip);

            // sleek brushed-silver bottom chin framing the lower edge of the chrome instrument box
            var bottomChin = new Grid { Height = 10, Background = DeckPaint.BrushedPlate };
            bottomChin.Children.Add(new Rectangle { Fill = DeckPaint.SilverChinOverlay, IsHitTestVisible = false });
            DockPanel.SetDock(bottomChin, Dock.Bottom);
            chassis.Children.Add(bottomChin);

            // top brushed-silver aluminum forehead (off the glass): subtle receiver marking on left, Fold away button on right
            var topBezelHost = new Grid { Height = 23, Background = DeckPaint.BrushedPlate };
            topBezelHost.Children.Add(new Rectangle { Fill = DeckPaint.SilverTopOverlay, IsHitTestVisible = false });
            topBezelHost.Children.Add(new Border { BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = DeckPaint.Solid("#B8FFFFFF"), IsHitTestVisible = false });
            var topBezel = new DockPanel { Margin = new Thickness(12, 0, 12, 0) };
            var fold = FoldButton();
            DockPanel.SetDock(fold, Dock.Right);
            topBezel.Children.Add(fold);
            topBezel.Children.Add(new TextBlock
            {
                Text = "Roda Media System '68",
                Foreground = DeckPaint.InkMuted,
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            });
            topBezelHost.Children.Add(topBezel);
            DockPanel.SetDock(topBezelHost, Dock.Top);
            chassis.Children.Add(topBezelHost);

            // unified chrome-framed instrument box: blackout dial glass above + continuous dark-anodized 1970s push-bar strip below
            var silverSides = new Border
            {
                Background = DeckPaint.BrushedPlate,
                Padding = new Thickness(10, 0, 10, 0),
            };
            var chromeFrame = new Border
            {
                Background = DeckPaint.GlassChrome,
                BorderBrush = DeckPaint.Solid("#6D6B64"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(1.5),
                Padding = new Thickness(2),
            };
            var instrumentBox = new DockPanel { Background = DeckPaint.GlassBezel };

            // bottom inside the chrome frame: continuous dark-anodized horizontal push-bar strip (straight from the 1970s receiver)
            var stripHost = new Border
            {
                Background = DeckPaint.StripBack,
                BorderBrush = DeckPaint.Solid("#2C3238"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                Padding = new Thickness(10, 2, 10, 3),
                Height = 35,
            };
            var strip = new DockPanel();

            // far right of push-bar strip (directly under VOLUME): LOAD push-bar opening the unified Roda media/IPTV menu
            var loadKey = StripKey("Load a file, folder, disc or TV list", "LOAD", () => { }, width: 76, loadStyle: true);
            AutomationProperties.SetName(loadKey, "Load media");
            loadKey.Click += (s, e) =>
            {
                ContextMenu m = LoadMenu();
                m.PlacementTarget = loadKey;
                m.Placement = PlacementMode.Top;
                m.IsOpen = true;
            };
            loadKey.Margin = new Thickness(18, 0, 2, 0);
            DockPanel.SetDock(loadKey, Dock.Right);
            strip.Children.Add(loadKey);

            // right side of push-bar strip: spacious illuminated RADIO / FILE / TV selector keys (RadioButtons reacting to Checked)
            var bandRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (var (band, name) in new[] { (DialBand.Radio, "RADIO"), (DialBand.Tape, "FILE"), (DialBand.Tv, "TV") })
            {
                var b = new RadioButton
                {
                    Content = name,
                    Style = DeckStyles.BandPushBar,
                    Width = 84,
                    Height = 30,
                    Focusable = false,
                };
                DialBand chosen = band;
                b.Checked += (s, e) =>   // not Click: a screen reader's choice raises none
                {
                    if (_deck.Band == chosen) return;
                    Sound(DeckSounds.Key);
                    _deck.SetBand(chosen);
                };
                _bands[band] = b;
                bandRow.Children.Add(b);
            }
            DockPanel.SetDock(bandRow, Dock.Right);
            strip.Children.Add(bandRow);

            // left-center of push-bar strip: sleek 1970s silkscreened transport push-bars + LIST (zero chunky VLC icons)
            var transportRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            transportRow.Children.Add(StripKey("Previous", "PREV", () => _deck.Skip(false)));
            transportRow.Children.Add(StripKey("Back 10 seconds", "REW", () => _deck.Wind(-10)));
            transportRow.Children.Add(StripKey("Stop", "STOP", _deck.Stop));

            _playDotHalo.Child = _playDot;
            var playLabel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            playLabel.Children.Add(_playDotHalo);
            playLabel.Children.Add(new TextBlock { Text = "PLAY", VerticalAlignment = VerticalAlignment.Center });
            transportRow.Children.Add(StripKey("Play or pause", playLabel, _deck.PlayPause, width: 70));

            transportRow.Children.Add(StripKey("On 10 seconds", "FF", () => _deck.Wind(10)));
            transportRow.Children.Add(StripKey("Next", "NEXT", () => _deck.Skip(true)));

            var listKey = StripKey("The list: tracks, stations or channels", "LIST", OpenList, width: 66);
            listKey.Margin = new Thickness(14, 0, 0, 0);
            _list.PlacementTarget = listKey;
            transportRow.Children.Add(listKey);

            _toneDotHalo.Child = _toneDot;
            var toneLabel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            toneLabel.Children.Add(_toneDotHalo);
            toneLabel.Children.Add(new TextBlock { Text = "TONE", VerticalAlignment = VerticalAlignment.Center });
            var toneKey = StripKey("Tone and balance: bass, treble and balance", toneLabel, ToggleTone, width: 68);
            toneKey.Margin = new Thickness(6, 0, 0, 0);
            _tonePopup.PlacementTarget = toneKey;
            transportRow.Children.Add(toneKey);
            BuildTonePopup();

            strip.Children.Add(transportRow);

            stripHost.Child = strip;
            DockPanel.SetDock(stripHost, Dock.Bottom);
            instrumentBox.Children.Add(stripHost);

            // upper inside the chrome frame: blackout dial glass with backlit cyan VU meters, wide glowing dial, and master VOLUME wheel
            var glassShell = new Border
            {
                Background = DeckPaint.GlassBack,
                BorderBrush = DeckPaint.Solid("#06080A"),
                BorderThickness = new Thickness(0, 0, 0, 1),
            };
            var glassLayers = new Grid();
            glassLayers.Children.Add(new Border
            {
                Height = 24,
                VerticalAlignment = VerticalAlignment.Top,
                Background = DeckPaint.GlassSheen,
                IsHitTestVisible = false,
            });
            var upper = new DockPanel { Margin = new Thickness(10, 4, 12, 4) };
            glassLayers.Children.Add(upper);
            glassShell.Child = glassLayers;
            instrumentBox.Children.Add(glassShell);

            // left inside the glass: two photorealistic backlit cyan VU meters
            foreach (Meter meter in new[] { _left, _right })
            {
                meter.Margin = new Thickness(0, 0, 8, 0);
                meter.VerticalAlignment = VerticalAlignment.Center;
                DockPanel.SetDock(meter, Dock.Left);
                upper.Children.Add(meter);
            }

            // right inside the glass: big machined aluminum master VOLUME knob with crisp label above
            var volumeBlock = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 4, 0), Width = 74 };
            volumeBlock.Children.Add(new TextBlock
            {
                Text = "VOLUME",
                Foreground = DeckPaint.BlueSoft,
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
                FontWeight = FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Center,
                Margin = new Thickness(0, 0, 0, 2),
            });
            _volume.HorizontalAlignment = HorizontalAlignment.Center;
            volumeBlock.Children.Add(_volume);
            DockPanel.SetDock(volumeBlock, Dock.Right);
            upper.Children.Add(volumeBlock);
            _volume.Turned += v =>
            {
                int pct = (int)Math.Round(v * 100);
                if (pct == _lastVolumeSet) return;
                _lastVolumeSet = pct;
                SpeakerVolume.Set?.Invoke(pct);
            };

            // center inside the glass (stretches smoothly on wide screens): status lamps + title + illuminated dual-scale dial
            var middle = new DockPanel { Margin = new Thickness(6, 0, 8, 0) };
            var header = new DockPanel { Height = 19, Margin = new Thickness(4, 0, 4, 1) };
            DockPanel.SetDock(_stereoLamp, Dock.Left);
            header.Children.Add(_stereoLamp);
            _bandLamp.Margin = new Thickness(4, 0, 10, 0);
            DockPanel.SetDock(_bandLamp, Dock.Left);
            header.Children.Add(_bandLamp);
            _get.Click += (s, e) => FeatureDesktopHost.GetPart?.Invoke(DeckController.VlcPart);
            _get.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(_get, Dock.Right);
            header.Children.Add(_get);
            header.Children.Add(_title);
            DockPanel.SetDock(header, Dock.Top);
            middle.Children.Add(header);

            _dial.Wound += _deck.WindTo;
            _dial.Tuned += _deck.Tune;
            _dial.VerticalAlignment = VerticalAlignment.Center;
            middle.Children.Add(_dial);
            upper.Children.Add(middle);

            chromeFrame.Child = instrumentBox;
            silverSides.Child = chromeFrame;
            chassis.Children.Add(silverSides);

            // a screen narrower than the face makes it smaller; a wider one stretches the glass
            var box = new Viewbox { Child = _face, StretchDirection = StretchDirection.DownOnly, Stretch = Stretch.Uniform };
            SizeChanged += (s, e) => _face.Width = Math.Max(FaceWidth, ActualWidth);
            Content = box;
        }

        private static MenuItem Item(string header, Action click, bool enabled = true)
        {
            var item = new MenuItem { Header = header, IsEnabled = enabled };
            item.Click += (s, e) => click();
            return item;
        }

        /// <summary>Unified LOAD menu: open a music or video file, a folder, a playlist, a CD / album folder, an IPTV TV list, or eject.</summary>
        private ContextMenu LoadMenu()
        {
            var menu = new ContextMenu();
            menu.Items.Add(Item("Open a file (music or video)...", () => PickMediaFile("Open a music or video file", f => _deck.PutIn(f))));
            menu.Items.Add(Item("Open a folder...", () => PickFolder("The tape: a folder of music or films", f => _deck.PutIn(f))));
            menu.Items.Add(Item("Open a playlist...", () => PickList("The tape: a playlist", f => _deck.PutIn(f))));

            menu.Items.Add(new Separator());
            foreach (DriveInfo drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom))
            {
                string letter = drive.Name.TrimEnd('\\');
                menu.Items.Add(Item($"Play the disc in {letter}", () => Inserted(() => _deck.PutInDisc(letter)), drive.IsReady));
            }
            menu.Items.Add(Item("Open a CD album folder...", () => PickFolder("The CD: an album's folder", f => _deck.PutInDisc(f))));

            menu.Items.Add(new Separator());
            menu.Items.Add(Item("Channel list from an address...", () =>
            {
                var box = new DeckAddressBox("TV channel list (M3U)", withName: false);
                if (box.ShowDialog() == true)
                {
                    _deck.SetBand(DialBand.Tv);
                    _ = _deck.SetChannels(box.Address);
                }
            }));
            menu.Items.Add(Item("Channel list from a file...", () => PickList("TV channel list", f =>
            {
                _deck.SetBand(DialBand.Tv);
                _ = _deck.SetChannels(f);
            })));

            bool loaded = _deck.Memory.Tape != null || _deck.Memory.Disc != null;
            if (loaded)
            {
                menu.Items.Add(new Separator());
                menu.Items.Add(Item("Eject", () =>
                {
                    if (_deck.Memory.Tape != null) _deck.Eject(false);
                    if (_deck.Memory.Disc != null) _deck.Eject(true);
                }));
            }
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

        private void PickMediaFile(string title, Action<string> picked)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog
            {
                Title = title,
                Filter = "Media files (*.mp4;*.mkv;*.avi;*.mov;*.webm;*.wmv;*.mpg;*.mpeg;*.m2ts;*.ts;*.mp3;*.flac;*.ogg;*.opus;*.m4a;*.aac;*.wav;*.wma)|*.mp4;*.mkv;*.avi;*.mov;*.webm;*.wmv;*.mpg;*.mpeg;*.m2ts;*.ts;*.mp3;*.flac;*.ogg;*.opus;*.m4a;*.aac;*.wav;*.wma|All files (*.*)|*.*",
            };
            if (dialog.ShowDialog() == true) Inserted(() => picked(dialog.FileName));
        }

        private void PickList(string title, Action<string> picked)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog { Title = title, Filter = "Playlists (*.m3u;*.m3u8)|*.m3u;*.m3u8" };
            if (dialog.ShowDialog() == true) Inserted(() => picked(dialog.FileName));
        }

        private void ToggleTone()
        {
            _list.IsOpen = false;
            _tonePopup.IsOpen = !_tonePopup.IsOpen;
            if (_tonePopup.IsOpen) Refresh();
        }

        private void BuildTonePopup()
        {
            _bass.Turned += v =>
            {
                double db = Decibels(v);
                _deck.SetTone(db, _deck.Memory.Treble);
                UpdateToneReadouts();
            };
            _treble.Turned += v =>
            {
                double db = Decibels(v);
                _deck.SetTone(_deck.Memory.Bass, db);
                UpdateToneReadouts();
            };
            _balance.Turned += v =>
            {
                SpeakerVolume.SetBalance?.Invoke((float)(v * 2 - 1));
                UpdateToneReadouts();
            };

            var header = new DockPanel { Margin = new Thickness(0, 0, 0, 12) };
            var reset = new Button
            {
                Content = "Reset",
                Padding = new Thickness(10, 3, 10, 3),
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
            };
            reset.Click += (s, e) =>
            {
                Sound(DeckSounds.Key);
                _deck.SetTone(0, 0);
                SpeakerVolume.SetBalance?.Invoke(0f);
                Refresh();
            };
            DockPanel.SetDock(reset, Dock.Right);
            header.Children.Add(reset);

            var title = new TextBlock
            {
                Text = "Tone and balance",
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            };
            title.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            header.Children.Add(title);

            UIElement KnobColumn(string caption, Knob knob, TextBlock readout)
            {
                var col = new StackPanel { Width = 84, HorizontalAlignment = HorizontalAlignment.Center };
                knob.HorizontalAlignment = HorizontalAlignment.Center;
                knob.Margin = new Thickness(0, 2, 0, 6);
                col.Children.Add(knob);
                var cap = new TextBlock
                {
                    Text = caption,
                    FontFamily = RodaFonts.Small,
                    FontSize = RodaFonts.SmallSize,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                };
                cap.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
                col.Children.Add(cap);
                col.Children.Add(readout);
                return col;
            }

            var row = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center };
            row.Children.Add(KnobColumn("BASS", _bass, _bassReadout));
            row.Children.Add(KnobColumn("TREBLE", _treble, _trebleReadout));
            row.Children.Add(KnobColumn("BALANCE", _balance, _balanceReadout));

            var stack = new StackPanel { Width = 264 };
            stack.Children.Add(header);
            stack.Children.Add(row);

            var frame = new DecoBorder
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14),
                Margin = new Thickness(8, 8, 8, 6),
                Child = stack,
                Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Opacity = 0.45, Color = Colors.Black },
            };
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            frame.SetResourceReference(DecoBorder.RuleProperty, "RodaBarLine");
            if (Application.Current?.TryFindResource("RodaButton") != null)
                ButtonLook.Use(frame);
            frame.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { _tonePopup.IsOpen = false; e.Handled = true; } };
            _tonePopup.Child = frame;
        }

        private void UpdateToneReadouts()
        {
            double b = _deck.Memory.Bass, t = _deck.Memory.Treble;
            _bassReadout.Text = b > 0 ? $"+{b:0} dB" : $"{b:0} dB";
            _trebleReadout.Text = t > 0 ? $"+{t:0} dB" : $"{t:0} dB";
            int bal = (int)Math.Round((_balance.Value * 2 - 1) * 100);
            _balanceReadout.Text = Math.Abs(bal) < 3 ? "0" : bal < 0 ? $"L {-bal}%" : $"R {bal}%";
            bool active = Math.Abs(b) >= 1 || Math.Abs(t) >= 1 || Math.Abs(bal) >= 3;
            _toneDot.Background = active ? DeckPaint.Solid("#FFAA3B") : DeckPaint.Solid("#2C343B");
            _toneDotHalo.Background = active ? DeckPaint.Solid("#44FFAA3B") : Brushes.Transparent;
        }

        /// <summary>Everything on the band, styled in Roda's cut-corner DecoBorder look, with a search box to narrow it.</summary>
        private void OpenList()
        {
            DialBand band = _deck.Band;
            var names = _deck.Names;
            int current = _deck.Tuned;

            var headerRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var countText = new TextBlock
            {
                Text = names.Count.ToString(),
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
                Opacity = 0.65,
                VerticalAlignment = VerticalAlignment.Center,
            };
            countText.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            DockPanel.SetDock(countText, Dock.Right);
            headerRow.Children.Add(countText);
            var heading = new TextBlock
            {
                Text = band == DialBand.Radio ? "Radio stations" : band == DialBand.Tv ? "TV channels" : "Tracks",
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.SemiBold,
                VerticalAlignment = VerticalAlignment.Center,
            };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            headerRow.Children.Add(heading);

            var searchBox = new DecoBorder
            {
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(8, 5, 8, 5),
                Margin = new Thickness(0, 0, 0, 8),
            };
            searchBox.SetResourceReference(Border.BackgroundProperty, "SettingsTextBoxBackground");
            searchBox.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            var searchGrid = new Grid();
            var hint = new TextBlock
            {
                Text = "Filter...",
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.MediumSize,
                Opacity = 0.5,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            };
            hint.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            var find = new TextBox
            {
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.MediumSize,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            if (Application.Current?.TryFindResource("RodaSearchBox") != null)
                find.SetResourceReference(StyleProperty, "RodaSearchBox");
            AutomationProperties.SetName(find, "Find in the list");
            searchGrid.Children.Add(hint);
            searchGrid.Children.Add(find);
            searchBox.Child = searchGrid;

            var list = new ListBox
            {
                Height = 252,
                BorderThickness = new Thickness(1),
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.MediumSize,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
            };
            VirtualizingPanel.SetIsVirtualizing(list, true);

            var itemTemplate = new DataTemplate(typeof(DeckItem));
            var rowFactory = new FrameworkElementFactory(typeof(DockPanel));
            rowFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 3, 4, 3));
            var labelFactory = new FrameworkElementFactory(typeof(TextBlock));
            labelFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
            labelFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
            labelFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
            rowFactory.AppendChild(labelFactory);
            itemTemplate.VisualTree = rowFactory;
            list.ItemTemplate = itemTemplate;

            void Fill()
            {
                hint.Visibility = find.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                var shown = names.Where(n => find.Text.Length == 0 || n.Name.Contains(find.Text, StringComparison.CurrentCultureIgnoreCase)).ToList();
                list.ItemsSource = shown;
                countText.Text = shown.Count.ToString();
                if (current >= 0 && current < names.Count && shown.Contains(names[current]))
                {
                    list.SelectedItem = names[current];
                    list.ScrollIntoView(names[current]);
                }
            }
            find.TextChanged += (s, e) => Fill();
            Fill();

            void PickSelected()
            {
                if (list.SelectedItem is not DeckItem item) return;
                _list.IsOpen = false;
                Inserted(() => _deck.Tune(names.ToList().IndexOf(item)));
            }
            list.MouseLeftButtonUp += (s, e) => PickSelected();
            list.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Enter) { PickSelected(); e.Handled = true; }
                else if (e.Key == Key.Escape) { _list.IsOpen = false; e.Handled = true; }
            };
            find.KeyDown += (s, e) =>
            {
                if (e.Key == Key.Escape) { _list.IsOpen = false; e.Handled = true; }
                else if (e.Key == Key.Down && list.Items.Count > 0)
                {
                    if (list.SelectedIndex < 0) list.SelectedIndex = 0;
                    list.Focus();
                    e.Handled = true;
                }
                else if (e.Key == Key.Enter && list.Items.Count > 0)
                {
                    if (list.SelectedItem == null) list.SelectedIndex = 0;
                    PickSelected();
                    e.Handled = true;
                }
            };

            var stack = new StackPanel { Width = 360 };
            stack.Children.Add(headerRow);
            stack.Children.Add(searchBox);
            stack.Children.Add(list);

            var actions = new StackPanel { Margin = new Thickness(0, 10, 0, 0) };
            Button ActionButton(string header, Action click, bool hot = false)
            {
                var b = new Button
                {
                    Content = header,
                    Margin = new Thickness(0, 6, 0, 0),
                    Padding = new Thickness(12, 6, 12, 6),
                    FontFamily = RodaFonts.Text,
                    FontSize = RodaFonts.MediumSize,
                    HorizontalContentAlignment = HorizontalAlignment.Center,
                };
                if (hot && Application.Current?.TryFindResource("RodaButtonHot") != null)
                    b.SetResourceReference(StyleProperty, "RodaButtonHot");
                else if (Application.Current?.TryFindResource("RodaButton") != null)
                    b.SetResourceReference(StyleProperty, "RodaButton");
                b.Click += (s, e) =>
                {
                    _list.IsOpen = false;
                    click();
                };
                return b;
            }

            if (band == DialBand.Radio)
            {
                actions.Children.Add(ActionButton("Add a station...", () =>
                {
                    var box = new DeckAddressBox("Add a station", withName: true);
                    if (box.ShowDialog() == true) _deck.AddStation(box.EnteredName, box.Address);
                }, hot: names.Count == 0));
                if (names.Count > 0)
                    actions.Children.Add(ActionButton("Remove the station tuned in", () => _deck.RemoveStation(_deck.Memory.Station)));
            }
            else if (band == DialBand.Tv)
            {
                actions.Children.Add(ActionButton("Channel list from an address...", () =>
                {
                    var box = new DeckAddressBox("TV channel list (M3U)", withName: false);
                    if (box.ShowDialog() == true) _ = _deck.SetChannels(box.Address);
                }, hot: names.Count == 0));
                actions.Children.Add(ActionButton("Channel list from a file...", () => PickList("TV channel list", f => _ = _deck.SetChannels(f))));
            }
            else
            {
                actions.Children.Add(ActionButton("Open a file (music or video)...", () => PickMediaFile("Open a music or video file", f => _deck.PutIn(f)), hot: names.Count == 0));
                actions.Children.Add(ActionButton("Open a folder...", () => PickFolder("The tape: a folder of music or films", f => _deck.PutIn(f))));
            }
            if (actions.Children.Count > 0) stack.Children.Add(actions);

            var frame = new DecoBorder
            {
                CornerRadius = new CornerRadius(6),
                BorderThickness = new Thickness(1),
                Padding = new Thickness(14),
                Margin = new Thickness(8, 8, 8, 6),
                Child = stack,
                Effect = new DropShadowEffect { BlurRadius = 16, ShadowDepth = 4, Opacity = 0.45, Color = Colors.Black },
            };
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            frame.SetResourceReference(DecoBorder.RuleProperty, "RodaBarLine");
            if (Application.Current?.TryFindResource("RodaButton") != null)
                ButtonLook.Use(frame);
            frame.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { _list.IsOpen = false; e.Handled = true; } };

            _list.Child = frame;
            _list.IsOpen = true;
            Dispatcher.BeginInvoke(DispatcherPriority.Input, new Action(() => { find.Focus(); Keyboard.Focus(find); }));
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
            bool isPlaying = state.Playing || (!state.Active && other?.Playing == true);
            bool isPaused = state.Paused || (!state.Active && other != null && !other.Playing);
            string playing = state.Active ? _deck.Playing : other?.Text;

            _stereoLamp.Set(isPlaying);
            _bandLamp.Set(true, band == DialBand.Radio ? "FM" : band == DialBand.Tv ? "TV" : "FILE");

            _playDot.Background = isPlaying ? DeckPaint.Solid("#5CF28E") : isPaused ? DeckPaint.Solid("#FFAA3B") : DeckPaint.Solid("#2C343B");
            _playDotHalo.Background = isPlaying ? DeckPaint.Solid("#4A50F088") : isPaused ? DeckPaint.Solid("#44FFAA3B") : Brushes.Transparent;

            _get.Visibility = _deck.HasEngine ? Visibility.Collapsed : Visibility.Visible;
            _title.Text = _deck.Problem ?? playing ?? IdleMessage(band);

            if (!_dial.Held)
            {
                if (band == DialBand.Tape)
                {
                    var (position, length, canWind) = _deck.Position;
                    bool hasMedia = _deck.Memory.Tape != null || _deck.Memory.Disc != null;
                    _dial.ShowPosition(position, length, canWind, state.Active || other != null ? "" : "0:00", hasMedia);
                }
                else _dial.ShowNames(band, _deck.Names.Select(n => n.Name).ToList(), _deck.Tuned,
                    band == DialBand.Radio ? "No stations yet: LIST, then Add a station" : "No channels yet: LIST, then choose a channel list");
            }

            // 4348B: always drawn in the TONE popover, dimmed when they cannot work (bass/treble affect the deck's own engine only)
            _bass.IsEnabled = _treble.IsEnabled = _deck.HasEngine && (state.Active || other?.Playing != true);
            if (!_bass.IsMouseCaptured) _bass.Value = 0.5 + _deck.Memory.Bass / 24;
            if (!_treble.IsMouseCaptured) _treble.Value = 0.5 + _deck.Memory.Treble / 24;
            float? balance = SpeakerVolume.Balance?.Invoke();
            _balance.IsEnabled = balance != null;
            if (!_balance.IsMouseCaptured) _balance.Value = ((balance ?? 0) + 1) / 2;
            UpdateToneReadouts();

            var volume = SpeakerVolume.Current?.Invoke();
            _volume.IsEnabled = volume != null;
            if (!_volume.IsMouseCaptured && volume is var (percent, muted))
            {
                _lastVolumeSet = muted ? 0 : percent;
                _volume.Value = _lastVolumeSet / 100.0;
            }
        }

        private string IdleMessage(DialBand band)
        {
            if (!_deck.HasEngine)
                return "The deck needs VLC's engine for tapes, discs, radio and TV.";
            if (band == DialBand.Radio)
                return _deck.Names.Count > 0
                    ? $"{_deck.Names[Math.Clamp(_deck.Tuned, 0, _deck.Names.Count - 1)].Name} — press play"
                    : "Radio — open LIST to add a station.";
            if (band == DialBand.Tv)
                return _deck.Names.Count > 0
                    ? $"{_deck.Names[Math.Clamp(_deck.Tuned, 0, _deck.Names.Count - 1)].Name} — press play"
                    : "TV — open LIST to choose a channel list.";
            if (_deck.Memory.Tape is string tape)
                return $"{Label(tape)} — press play";
            if (_deck.Memory.Disc is string disc)
                return $"{Label(disc)} — open LOAD to play";
            return "Press LOAD to open a file, folder or disc, or switch to RADIO or TV.";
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

    /// <summary>A name and an address, or an address alone: a station or a channel list, in Roda's dialog look.</summary>
    internal sealed class DeckAddressBox : Window
    {
        private readonly TextBox _name = new TextBox { Width = 380, FontFamily = RodaFonts.Text, FontSize = RodaFonts.MediumSize };
        private readonly TextBox _address = new TextBox { Width = 380, FontFamily = RodaFonts.Text, FontSize = RodaFonts.MediumSize };

        public string EnteredName => _name.Text.Trim().Length > 0 ? _name.Text.Trim() : Address;
        public string Address => _address.Text.Trim();

        public DeckAddressBox(string title, bool withName)
        {
            Title = title;
            SetResourceReference(StyleProperty, "RodaDialogWindow");
            if (Application.Current?.TryFindResource("RodaButton") != null)
                ButtonLook.Use(this);
            SizeToContent = SizeToContent.WidthAndHeight;
            ResizeMode = ResizeMode.NoResize;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowInTaskbar = false;
            Topmost = true;

            SourceInitialized += (s, e) =>
            {
                bool dark = Background is SolidColorBrush b && (0.299 * b.Color.R + 0.587 * b.Color.G + 0.114 * b.Color.B) < 128;
                WindowsMode.SetTitleBar(new WindowInteropHelper(this).Handle, dark);
            };
            PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { DialogResult = false; e.Handled = true; } };

            var stack = new StackPanel { Margin = new Thickness(18, 16, 18, 18) };
            stack.Children.Add(new TextBlock
            {
                Text = title,
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10),
            });

            void Row(string label, TextBox box)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = label,
                    FontFamily = RodaFonts.Small,
                    FontSize = RodaFonts.SmallSize,
                    Opacity = 0.8,
                    Margin = new Thickness(0, 6, 0, 4),
                });
                AutomationProperties.SetName(box, label);
                stack.Children.Add(box);
            }
            if (withName) Row("Name on the dial", _name);
            Row("Address (http...)", _address);

            stack.Children.Add(new TextBlock
            {
                Text = "Paste a stream address starting with http:// or https://",
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
                Opacity = 0.6,
                Margin = new Thickness(0, 6, 0, 0),
            });

            var ok = new Button
            {
                Content = "OK",
                IsDefault = true,
                MinWidth = 88,
                Padding = new Thickness(14, 5, 14, 5),
                Margin = new Thickness(0, 0, 8, 0),
                IsEnabled = false,
            };
            if (Application.Current?.TryFindResource("RodaButtonHot") != null)
                ok.SetResourceReference(StyleProperty, "RodaButtonHot");
            _address.TextChanged += (s, e) => ok.IsEnabled = Address.Contains("://");
            ok.Click += (s, e) => DialogResult = true;

            var cancel = new Button
            {
                Content = "Cancel",
                IsCancel = true,
                MinWidth = 88,
                Padding = new Thickness(14, 5, 14, 5),
            };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
            buttons.Children.Add(ok);
            buttons.Children.Add(cancel);
            stack.Children.Add(buttons);
            Content = stack;
            Loaded += (s, e) => { var first = withName ? _name : _address; first.Focus(); Keyboard.Focus(first); };
        }
    }
}
#endif
