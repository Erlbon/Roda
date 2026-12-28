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
        public const double DeckHeightDip = 176;
        private const double FaceWidth = 1080;

        private readonly DeckController _deck;
        private readonly DockPanel _face = new DockPanel { Width = FaceWidth, Height = DeckHeightDip };
        private readonly Meter _left = new Meter("L"), _right = new Meter("R");
        private readonly Dial _dial = new Dial();
        private readonly IndicatorLamp _stereoLamp = new IndicatorLamp("STEREO", "#FF4236", "#3E1D1C", 68);
        private readonly IndicatorLamp _bandLamp = new IndicatorLamp("FILE", "#4FE882", "#1B3324", 54);
        private readonly TextBlock _title = new TextBlock { Foreground = DeckPaint.Blue, FontFamily = RodaFonts.Text, FontSize = RodaFonts.MediumSize, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
        private readonly Button _get = new Button { Content = "Get VLC...", Style = DeckStyles.GlassAction, Focusable = false, Visibility = Visibility.Collapsed };
        private readonly Dictionary<DialBand, RadioButton> _bands = new Dictionary<DialBand, RadioButton>();
        private readonly Knob _volume = new Knob("Volume", 52) { OnGlass = true };
        private readonly Knob _bass = new Knob("Bass", 42), _treble = new Knob("Treble", 42), _balance = new Knob("Balance", 42);
        private readonly TextBlock _bassReadout = Readout(), _trebleReadout = Readout(), _balanceReadout = Readout();
        private int _lastVolumeSet = -1;
        private readonly Border _playDotHalo = new Border { CornerRadius = new CornerRadius(4.5), Padding = new Thickness(1), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent };
        private readonly Border _playDot = new Border { Width = 5.5, Height = 5.5, CornerRadius = new CornerRadius(2.75), BorderThickness = new Thickness(0.7), BorderBrush = DeckPaint.Solid("#555D66"), Background = DeckPaint.Solid("#23282D") };
        private readonly Shape _playGlyph = new Shape { Data = DeckPaint.TransportGlyph("playpause"), Fill = DeckPaint.StripInk, Width = 14, Height = 8, VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
        private readonly TextBlock _volumeLabel = new TextBlock { Text = "VOLUME", Foreground = DeckPaint.StripInk, FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, FontWeight = FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 3), Cursor = Cursors.Hand };
        private bool _volumeHover;
        private readonly Border _toneDotHalo = new Border { CornerRadius = new CornerRadius(4.5), Padding = new Thickness(1), Margin = new Thickness(0, 0, 5, 0), VerticalAlignment = VerticalAlignment.Center, Background = Brushes.Transparent };
        private readonly Border _toneDot = new Border { Width = 5.5, Height = 5.5, CornerRadius = new CornerRadius(2.75), BorderThickness = new Thickness(0.7), BorderBrush = DeckPaint.Solid("#555D66"), Background = DeckPaint.Solid("#23282D") };
        private readonly Popup _list = new Popup { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Top };
        private readonly Popup _tonePopup = new Popup { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Top };
        private readonly Popup _loadPopup = new Popup { StaysOpen = false, AllowsTransparency = true, Placement = PlacementMode.Top };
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
            ContentRendered += (s, e) => AppBars.RepaintLater(this);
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
                _loadPopup.IsOpen = false;
                _deck.Changed -= Refresh;
            };
            if (_deck.Band == DialBand.Tv) _ = _deck.ReadChannels();
            else if (_deck.Band == DialBand.Radio) _ = _deck.ReadRadioDirectory();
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

        private Button StripKey(string name, object label, Action pressed, double width = 46, bool loadStyle = false)
        {
            var key = new Button
            {
                Content = label,
                Style = loadStyle ? DeckStyles.LoadPushBar : DeckStyles.PushBar,
                Width = width,
                Height = 44,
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

            // generous brushed-silver bottom chin framing the lower edge of the chrome instrument box so the face breathes
            var bottomChin = new Grid { Height = 18, Background = DeckPaint.BrushedPlate };
            bottomChin.Children.Add(new Rectangle { Fill = DeckPaint.SilverChinOverlay, IsHitTestVisible = false });
            bottomChin.Children.Add(new Border { BorderThickness = new Thickness(0, 1, 0, 0), BorderBrush = DeckPaint.Solid("#40FFFFFF"), IsHitTestVisible = false });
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

            // bottom inside the chrome frame: two-tone horizontal push-bar strip (upper gunmetal legend shelf + recessed key
            // channel + dark breathing apron below) aligned directly to Mockup B: clean space under VU meters, transport +
            // LIST + TONE and RADIO/FILE/TV under the dial, and LOAD centered directly beneath the VOLUME wheel
            const double vuColumnWidth = 250;
            const double volumeColumnWidth = 104;

            var stripHost = new Grid { Height = 44, Background = DeckPaint.StripBack };
            var legendShelf = new Border
            {
                Height = 18,
                VerticalAlignment = VerticalAlignment.Top,
                Background = DeckPaint.StripLegend,
                BorderBrush = DeckPaint.Solid("#4B5058"),
                BorderThickness = new Thickness(0, 1, 0, 0),
                IsHitTestVisible = false,
            };
            var shelfDivider = new Border
            {
                Height = 1,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 18, 0, 0),
                Background = DeckPaint.Solid("#090B0D"),
                IsHitTestVisible = false,
            };
            stripHost.Children.Add(legendShelf);
            stripHost.Children.Add(shelfDivider);

            var stripCols = new Grid();
            stripCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(vuColumnWidth) });
            stripCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            stripCols.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(volumeColumnWidth) });

            // Column 0 (centered neatly beneath the two VU meters): MODE push-bar opening the Tone & Balance popover
            _toneDotHalo.Child = _toneDot;
            var modeLabel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            modeLabel.Children.Add(_toneDotHalo);
            modeLabel.Children.Add(new TextBlock { Text = "MODE", VerticalAlignment = VerticalAlignment.Center });
            var modeKey = StripKey("Tone and balance: bass, treble and balance", modeLabel, ToggleTone, width: 68);
            modeKey.HorizontalAlignment = HorizontalAlignment.Center;
            _tonePopup.PlacementTarget = modeKey;
            Grid.SetColumn(modeKey, 0);
            stripCols.Children.Add(modeKey);
            BuildTonePopup();

            // Column 2 (directly centered under the VOLUME wheel): OPEN push-bar opening the band-aware Roda Art Deco panel
            var openKey = StripKey("Open a file, folder, disc or list", "OPEN", OpenPressed, width: 76, loadStyle: true);
            AutomationProperties.SetName(openKey, "Open media");
            _loadPopup.PlacementTarget = openKey;
            _list.PlacementTarget = openKey;
            openKey.HorizontalAlignment = HorizontalAlignment.Center;
            Grid.SetColumn(openKey, 2);
            stripCols.Children.Add(openKey);

            // Column 1 (aligned cleanly beneath the dial glass): stereo transport glyphs on left, RADIO/FILE/TV bank on right
            var dialStrip = new DockPanel { Margin = new Thickness(12, 0, 12, 0) };

            var bandRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            foreach (var (band, name, width) in new[] { (DialBand.Radio, "RADIO", 70.0), (DialBand.Tape, "FILE", 64.0), (DialBand.Tv, "TV", 60.0) })
            {
                var b = new RadioButton
                {
                    Content = name,
                    Style = DeckStyles.BandPushBar,
                    Width = width,
                    Height = 44,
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
            dialStrip.Children.Add(bandRow);

            static Shape Glyph(string kind, double width) => new Shape
            {
                Data = DeckPaint.TransportGlyph(kind),
                Fill = DeckPaint.StripInk,
                Width = width,
                Height = 8,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false,
            };

            var transportRow = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Top };
            transportRow.Children.Add(StripKey("Previous", Glyph("prev", 14), () => _deck.Skip(false), width: 46));
            transportRow.Children.Add(StripKey("Back 10 seconds", Glyph("rew", 12), () => _deck.Wind(-10), width: 44));
            transportRow.Children.Add(StripKey("Stop", Glyph("stop", 8), _deck.Stop, width: 44));

            _playDotHalo.Child = _playDot;
            var playLabel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            playLabel.Children.Add(_playDotHalo);
            playLabel.Children.Add(_playGlyph);
            transportRow.Children.Add(StripKey("Play or pause", playLabel, _deck.PlayPause, width: 58));

            transportRow.Children.Add(StripKey("On 10 seconds", Glyph("ff", 12), () => _deck.Wind(10), width: 44));
            transportRow.Children.Add(StripKey("Next", Glyph("next", 14), () => _deck.Skip(true), width: 46));

            dialStrip.Children.Add(transportRow);
            Grid.SetColumn(dialStrip, 1);
            stripCols.Children.Add(dialStrip);

            stripHost.Children.Add(stripCols);
            DockPanel.SetDock(stripHost, Dock.Bottom);
            instrumentBox.Children.Add(stripHost);

            // upper inside the chrome frame: blackout dial glass using the exact same 3 columns so VU meters, dial, and
            // master VOLUME wheel line up cleanly with the strip below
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
            var upper = new Grid();
            upper.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(vuColumnWidth) });
            upper.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            upper.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(volumeColumnWidth) });
            glassLayers.Children.Add(upper);
            glassShell.Child = glassLayers;
            instrumentBox.Children.Add(glassShell);

            // Column 0 inside the glass: two photorealistic backlit cyan VU meters with crisp L / R silkscreen captions above
            var vuRow = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
            foreach (var (cap, meter, rightMargin) in new[] { ("L", _left, 8.0), ("R", _right, 0.0) })
            {
                var unit = new StackPanel { Margin = new Thickness(0, 0, rightMargin, 0), VerticalAlignment = VerticalAlignment.Center };
                unit.Children.Add(new TextBlock
                {
                    Text = cap,
                    Foreground = DeckPaint.StripInkDim,
                    FontFamily = RodaFonts.Small,
                    FontSize = RodaFonts.SmallSize,
                    FontWeight = FontWeights.SemiBold,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 2),
                });
                unit.Children.Add(meter);
                vuRow.Children.Add(unit);
            }
            Grid.SetColumn(vuRow, 0);
            upper.Children.Add(vuRow);

            // Column 2 inside the glass: big machined aluminum master VOLUME knob centered right over LOAD
            var volumeBlock = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center };
            _volumeLabel.ToolTip = "Mute or unmute";
            _volumeLabel.MouseLeftButtonUp += (s, e) =>
            {
                var current = SpeakerVolume.Current?.Invoke();
                if (current is var (pct, muted))
                {
                    Sound(DeckSounds.Key);
                    SpeakerVolume.Set?.Invoke(muted ? Math.Max(10, pct) : 0);
                    Refresh();
                }
            };
            volumeBlock.Children.Add(_volumeLabel);
            _volume.HorizontalAlignment = HorizontalAlignment.Center;
            _volume.MouseEnter += (s, e) => { _volumeHover = true; UpdateVolumeLabel(); };
            _volume.MouseLeave += (s, e) => { _volumeHover = false; UpdateVolumeLabel(); };
            volumeBlock.Children.Add(_volume);
            Grid.SetColumn(volumeBlock, 2);
            upper.Children.Add(volumeBlock);
            _volume.Turned += v =>
            {
                int pct = (int)Math.Round(v * 100);
                if (pct == _lastVolumeSet) return;
                _lastVolumeSet = pct;
                SpeakerVolume.Set?.Invoke(pct);
                UpdateVolumeLabel();
            };

            // Column 1 inside the glass (stretches smoothly on wide screens): status lamps + title + illuminated dual-scale dial
            var middle = new DockPanel { Margin = new Thickness(4, 5, 4, 4) };
            var header = new DockPanel { Height = 20, Margin = new Thickness(42, 0, 40, 2) };
            _get.Click += (s, e) => FeatureDesktopHost.GetPart?.Invoke(DeckController.VlcPart);
            _get.Margin = new Thickness(8, 0, 0, 0);
            DockPanel.SetDock(_get, Dock.Right);
            header.Children.Add(_get);
            var statusCluster = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            statusCluster.Children.Add(_stereoLamp);
            _bandLamp.Margin = new Thickness(10, 0, 14, 0);
            statusCluster.Children.Add(_bandLamp);
            DockPanel.SetDock(statusCluster, Dock.Left);
            header.Children.Add(statusCluster);
            header.Children.Add(_title);
            DockPanel.SetDock(header, Dock.Top);
            middle.Children.Add(header);

            _dial.Wound += _deck.WindTo;
            _dial.Tuned += _deck.Tune;
            _dial.Stepped += delta =>
            {
                if (_deck.Band == DialBand.Tape) _deck.Wind(delta * 5);
                else if (_deck.Names.Count > 0) _deck.Tune(_deck.Tuned + delta);
            };
            _dial.VerticalAlignment = VerticalAlignment.Center;
            middle.Children.Add(_dial);
            Grid.SetColumn(middle, 1);
            upper.Children.Add(middle);

            chromeFrame.Child = instrumentBox;
            silverSides.Child = chromeFrame;
            chassis.Children.Add(silverSides);

            // a screen narrower than the face makes it smaller; a wider one stretches the glass
            var box = new Viewbox { Child = _face, StretchDirection = StretchDirection.DownOnly, Stretch = Stretch.Uniform };
            SizeChanged += (s, e) => _face.Width = Math.Max(FaceWidth, ActualWidth);
            Content = box;
        }

        /// <summary>OPEN adapts to the active band: IPRD station directory on RADIO, iptv-org channel directory on TV,
        /// and the file/folder/disc/track picker on FILE.</summary>
        private void OpenPressed()
        {
            if (_deck.Band == DialBand.Radio || _deck.Band == DialBand.Tv)
            {
                if (_list.IsOpen) { _list.IsOpen = false; return; }
                OpenList();
                return;
            }
            OpenLoad();
        }

        /// <summary>FILE band OPEN popup in Roda's Art Deco look: jump tracks (when a folder/playlist is loaded), open a
        /// music or video file, folder, playlist, CD / album folder, or eject.</summary>
        private void OpenLoad()
        {
            _list.IsOpen = false;
            _tonePopup.IsOpen = false;
            if (_loadPopup.IsOpen) { _loadPopup.IsOpen = false; return; }

            var stack = new StackPanel { Width = 310 };
            var heading = new TextBlock
            {
                Text = "Open media",
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 8),
            };
            heading.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            stack.Children.Add(heading);

            if (_deck.Names.Count > 1)
            {
                var tracks = new ListBox
                {
                    MaxHeight = 160,
                    BorderThickness = new Thickness(1),
                    FontFamily = RodaFonts.Text,
                    FontSize = RodaFonts.SmallSize,
                    Margin = new Thickness(0, 0, 0, 8),
                    HorizontalContentAlignment = HorizontalAlignment.Stretch,
                    ItemsSource = _deck.Names,
                    DisplayMemberPath = "Name",
                };
                VirtualizingPanel.SetIsVirtualizing(tracks, true);
                if (_deck.Tuned >= 0 && _deck.Tuned < _deck.Names.Count)
                {
                    tracks.SelectedIndex = _deck.Tuned;
                    tracks.ScrollIntoView(_deck.Names[_deck.Tuned]);
                }
                tracks.MouseLeftButtonUp += (s, e) =>
                {
                    if (tracks.SelectedIndex < 0) return;
                    int idx = tracks.SelectedIndex;
                    _loadPopup.IsOpen = false;
                    Inserted(() => _deck.Tune(idx));
                };
                stack.Children.Add(tracks);
            }

            void AddAction(string header, Action click, bool enabled = true, bool hot = false)
            {
                var b = new Button
                {
                    Content = header,
                    IsEnabled = enabled,
                    Margin = new Thickness(0, 4, 0, 0),
                    Padding = new Thickness(12, 6, 12, 6),
                    FontFamily = RodaFonts.Text,
                    FontSize = RodaFonts.MediumSize,
                    HorizontalContentAlignment = HorizontalAlignment.Left,
                };
                if (hot && Application.Current?.TryFindResource("RodaButtonHot") != null)
                    b.SetResourceReference(StyleProperty, "RodaButtonHot");
                else if (Application.Current?.TryFindResource("RodaButton") != null)
                    b.SetResourceReference(StyleProperty, "RodaButton");
                b.Click += (s, e) => { _loadPopup.IsOpen = false; click(); };
                stack.Children.Add(b);
            }

            void AddRule()
            {
                var r = new Border { Height = 1, Margin = new Thickness(0, 8, 0, 4), Opacity = 0.4 };
                r.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
                stack.Children.Add(r);
            }

            AddAction("Open a file (music or video)...", () => PickMediaFile("Open a music or video file", f => _deck.PutIn(f)), hot: true);
            AddAction("Open a folder...", () => PickFolder("The tape: a folder of music or films", f => _deck.PutIn(f)));
            AddAction("Open a playlist...", () => PickList("The tape: a playlist", f => _deck.PutIn(f)));

            AddRule();
            foreach (DriveInfo drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom))
            {
                string letter = drive.Name.TrimEnd('\\');
                AddAction($"Play the disc in {letter}", () => Inserted(() => _deck.PutInDisc(letter)), drive.IsReady);
            }
            AddAction("Open a CD album folder...", () => PickFolder("The CD: an album's folder", f => _deck.PutInDisc(f)));

            bool loaded = _deck.Memory.Tape != null || _deck.Memory.Disc != null;
            if (loaded)
            {
                AddRule();
                AddAction("Eject", () =>
                {
                    if (_deck.Memory.Tape != null) _deck.Eject(false);
                    if (_deck.Memory.Disc != null) _deck.Eject(true);
                });
            }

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
            frame.PreviewKeyDown += (s, e) => { if (e.Key == Key.Escape) { _loadPopup.IsOpen = false; e.Handled = true; } };

            _loadPopup.Child = frame;
            _loadPopup.IsOpen = true;
        }

        private void UpdateVolumeLabel()
        {
            var vol = SpeakerVolume.Current?.Invoke();
            bool muted = vol is var (_, m) && m;
            int pct = _volume.IsMouseCaptured ? (int)Math.Round(_volume.Value * 100) : (vol is var (p, _) ? p : Math.Max(0, _lastVolumeSet));
            if (muted || pct == 0)
            {
                _volumeLabel.Text = "MUTED";
                _volumeLabel.Foreground = DeckPaint.Pointer;
            }
            else if (_volumeHover || _volume.IsMouseCaptured)
            {
                _volumeLabel.Text = $"VOL {pct}%";
                _volumeLabel.Foreground = DeckPaint.Blue;
            }
            else
            {
                _volumeLabel.Text = "VOLUME";
                _volumeLabel.Foreground = DeckPaint.StripInk;
            }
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
            _loadPopup.IsOpen = false;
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

            var rule = new Border { Height = 1, Margin = new Thickness(0, 10, 0, 8), Opacity = 0.35 };
            rule.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            var soundsToggle = new CheckBox
            {
                Content = "Deck sounds",
                IsChecked = !_deck.Memory.Silent,
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.SmallSize,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            soundsToggle.SetResourceReference(CheckBox.ForegroundProperty, "RodaBarText");
            soundsToggle.Checked += (s, e) => _deck.SetSilent(false);
            soundsToggle.Unchecked += (s, e) => _deck.SetSilent(true);

            var stack = new StackPanel { Width = 264 };
            stack.Children.Add(header);
            stack.Children.Add(row);
            stack.Children.Add(rule);
            stack.Children.Add(soundsToggle);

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
            _toneDot.Background = active ? DeckPaint.Solid("#FFAA3B") : DeckPaint.Solid("#23282D");
            _toneDot.BorderBrush = active ? DeckPaint.Solid("#FFD591") : DeckPaint.Solid("#555D66");
            _toneDotHalo.Background = active ? DeckPaint.Solid("#55FFAA3B") : Brushes.Transparent;
        }

        /// <summary>Everything on the band, styled in Roda's cut-corner DecoBorder look, with directory picker (IPRD for
        /// Radio, iptv-org for TV) and live search box.</summary>
        private void OpenList()
        {
            _tonePopup.IsOpen = false;
            _loadPopup.IsOpen = false;
            DialBand band = _deck.Band;
            if (band == DialBand.Radio) _ = _deck.ReadRadioDirectory();
            else if (band == DialBand.Tv) _ = _deck.ReadChannels();

            var headerRow = new DockPanel { Margin = new Thickness(0, 0, 0, 10) };
            var countText = new TextBlock
            {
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

            ComboBox sourcePicker = null;
            if (band == DialBand.Radio || band == DialBand.Tv)
            {
                var options = new List<DeckItem>();
                string activeUrl = band == DialBand.Radio ? (_deck.Memory.RadioDirectory ?? "") : (_deck.Memory.Channels ?? "");
                if (band == DialBand.Radio)
                {
                    options.AddRange(DeckRules.RadioDirectories);
                    options.Add(new DeckItem("My stations only", ""));
                }
                else
                {
                    options.Add(new DeckItem("Favourite channels", DeckRules.FavouritesSource));
                    options.AddRange(DeckRules.TvDirectories);
                }
                if (!string.IsNullOrWhiteSpace(activeUrl) && !options.Any(o => string.Equals(o.Source, activeUrl, StringComparison.OrdinalIgnoreCase)))
                    options.Insert(0, new DeckItem(Label(activeUrl), activeUrl));

                sourcePicker = new ComboBox
                {
                    ItemsSource = options,
                    DisplayMemberPath = "Name",
                    FontFamily = RodaFonts.Text,
                    FontSize = RodaFonts.SmallSize,
                    Margin = new Thickness(0, 0, 0, 8),
                    Padding = new Thickness(8, 5, 8, 5),
                };
                AutomationProperties.SetName(sourcePicker, "Directory");
                sourcePicker.SelectedItem = options.FirstOrDefault(o => string.Equals(o.Source, activeUrl, StringComparison.OrdinalIgnoreCase)) ?? options[0];
                // Keep parent Popup open while the ComboBox dropdown holds capture, then restore auto-dismiss
                sourcePicker.DropDownOpened += (s, e) => _list.StaysOpen = true;
                sourcePicker.DropDownClosed += (s, e) => _list.StaysOpen = false;
                sourcePicker.SelectionChanged += (s, e) =>
                {
                    if (sourcePicker.SelectedItem is not DeckItem picked) return;
                    if (band == DialBand.Radio) _ = _deck.SetRadioDirectory(picked.Source);
                    else _ = _deck.SetChannels(picked.Source);
                };
            }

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

            int lastCount = -1;
            bool lastLoading = false;
            string lastSourceKey = null;
            int lastFavVersion = -1;
            int favVersion = 0;

            if (band != DialBand.Tv)
            {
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
            }
            else
            {
                list.AllowDrop = true;
                var tvTemplate = new DataTemplate(typeof(TvListRow));
                var rowFactory = new FrameworkElementFactory(typeof(DockPanel));
                rowFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(4, 2, 4, 2));

                FrameworkElementFactory MakeBtn(string contentProp, string tipProp, string fgProp, string visProp, string enProp, RoutedEventHandler onClick)
                {
                    var bf = new FrameworkElementFactory(typeof(Button));
                    bf.SetBinding(ContentControl.ContentProperty, new System.Windows.Data.Binding(contentProp));
                    bf.SetBinding(FrameworkElement.ToolTipProperty, new System.Windows.Data.Binding(tipProp));
                    bf.SetBinding(Control.ForegroundProperty, new System.Windows.Data.Binding(fgProp));
                    bf.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding(visProp));
                    if (enProp != null) bf.SetBinding(UIElement.IsEnabledProperty, new System.Windows.Data.Binding(enProp));
                    bf.SetValue(Control.BackgroundProperty, Brushes.Transparent);
                    bf.SetValue(Control.BorderThicknessProperty, new Thickness(0));
                    bf.SetValue(Control.PaddingProperty, new Thickness(5, 1, 5, 1));
                    bf.SetValue(FrameworkElement.MarginProperty, new Thickness(2, 0, 0, 0));
                    bf.SetValue(Control.FontFamilyProperty, RodaFonts.Small);
                    bf.SetValue(Control.FontSizeProperty, RodaFonts.SmallSize);
                    bf.SetValue(FrameworkElement.CursorProperty, Cursors.Hand);
                    bf.SetValue(UIElement.FocusableProperty, false);
                    bf.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                    bf.SetValue(DockPanel.DockProperty, Dock.Right);
                    bf.AddHandler(ButtonBase.ClickEvent, onClick);
                    return bf;
                }

                rowFactory.AppendChild(MakeBtn("RemoveGlyph", "RemoveTip", "RemoveBrush", "FavOnlyVis", null, (s, e) =>
                {
                    e.Handled = true;
                    if ((s as FrameworkElement)?.DataContext is TvListRow r) { favVersion++; _deck.RemoveFavouriteChannel(r.Index); }
                }));
                rowFactory.AppendChild(MakeBtn("DownGlyph", "DownTip", "MoveBrush", "FavOnlyVis", "CanMoveDown", (s, e) =>
                {
                    e.Handled = true;
                    if ((s as FrameworkElement)?.DataContext is TvListRow r) { favVersion++; _deck.MoveFavouriteChannel(r.Index, r.Index + 1); }
                }));
                rowFactory.AppendChild(MakeBtn("UpGlyph", "UpTip", "MoveBrush", "FavOnlyVis", "CanMoveUp", (s, e) =>
                {
                    e.Handled = true;
                    if ((s as FrameworkElement)?.DataContext is TvListRow r) { favVersion++; _deck.MoveFavouriteChannel(r.Index, r.Index - 1); }
                }));
                rowFactory.AppendChild(MakeBtn("StarGlyph", "StarTip", "StarBrush", "DirOnlyVis", null, (s, e) =>
                {
                    e.Handled = true;
                    if ((s as FrameworkElement)?.DataContext is TvListRow r) { favVersion++; _deck.ToggleFavouriteChannel(r.Item); }
                }));

                var numFactory = new FrameworkElementFactory(typeof(TextBlock));
                numFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("NumberText"));
                numFactory.SetBinding(UIElement.VisibilityProperty, new System.Windows.Data.Binding("FavOnlyVis"));
                numFactory.SetValue(TextBlock.FontFamilyProperty, RodaFonts.Small);
                numFactory.SetValue(TextBlock.FontSizeProperty, RodaFonts.SmallSize);
                numFactory.SetValue(TextBlock.ForegroundProperty, DeckPaint.Blue);
                numFactory.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 0, 8, 0));
                numFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                numFactory.SetValue(DockPanel.DockProperty, Dock.Left);
                rowFactory.AppendChild(numFactory);

                var labelFactory = new FrameworkElementFactory(typeof(TextBlock));
                labelFactory.SetBinding(TextBlock.TextProperty, new System.Windows.Data.Binding("Name"));
                labelFactory.SetValue(TextBlock.TextTrimmingProperty, TextTrimming.CharacterEllipsis);
                labelFactory.SetValue(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Center);
                rowFactory.AppendChild(labelFactory);

                tvTemplate.VisualTree = rowFactory;
                list.ItemTemplate = tvTemplate;
            }

            void Fill()
            {
                hint.Visibility = find.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                var names = _deck.Names;
                int current = _deck.Tuned;
                bool loading = (band == DialBand.Radio && _deck.LoadingRadio) || (band == DialBand.Tv && _deck.LoadingChannels);
                bool favMode = band == DialBand.Tv && _deck.ViewingFavouriteChannels;
                lastCount = names.Count;
                lastLoading = loading;
                lastSourceKey = band == DialBand.Radio ? _deck.Memory.RadioDirectory : _deck.Memory.Channels;
                lastFavVersion = favVersion;

                if (band == DialBand.Tv)
                {
                    bool canReorder = favMode && find.Text.Length == 0;
                    int total = names.Count;
                    var favSources = favMode ? null : new HashSet<string>(_deck.Memory.FavouriteChannels.Select(f => f.Source), StringComparer.OrdinalIgnoreCase);
                    var rows = new List<TvListRow>(total);
                    int sel = -1;
                    for (int i = 0; i < total; i++)
                    {
                        if (find.Text.Length > 0 && !names[i].Name.Contains(find.Text, StringComparison.CurrentCultureIgnoreCase))
                            continue;
                        if (i == current) sel = rows.Count;
                        bool starred = favMode || favSources.Contains(names[i].Source);
                        rows.Add(new TvListRow(names[i], i, favMode, canReorder && i > 0, canReorder && i < total - 1, starred));
                    }
                    list.ItemsSource = rows;
                    countText.Text = loading ? "Loading..." : rows.Count.ToString();
                    if (sel >= 0 && sel < rows.Count)
                    {
                        list.SelectedIndex = sel;
                        list.ScrollIntoView(rows[sel]);
                    }
                }
                else
                {
                    var items = names.Where(n => find.Text.Length == 0 || n.Name.Contains(find.Text, StringComparison.CurrentCultureIgnoreCase)).ToList();
                    list.ItemsSource = items;
                    countText.Text = loading ? "Loading..." : items.Count.ToString();
                    if (current >= 0 && current < names.Count && items.Contains(names[current]))
                    {
                        list.SelectedItem = names[current];
                        list.ScrollIntoView(names[current]);
                    }
                }
            }
            find.TextChanged += (s, e) => Fill();
            Fill();

            // Drag-and-drop reordering in Favourite channels mode (when filter is empty)
            Point dragStart = default;
            int dragIndex = -1;
            if (band == DialBand.Tv)
            {
                list.PreviewMouseLeftButtonDown += (s, e) =>
                {
                    dragStart = e.GetPosition(list);
                    dragIndex = -1;
                    if (!_deck.ViewingFavouriteChannels || find.Text.Length > 0) return;
                    if (FindAncestor<Button>(e.OriginalSource as DependencyObject) != null) return;
                    var lbi = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
                    if (lbi != null) dragIndex = list.ItemContainerGenerator.IndexFromContainer(lbi);
                };
                list.PreviewMouseMove += (s, e) =>
                {
                    if (dragIndex < 0 || e.LeftButton != MouseButtonState.Pressed) return;
                    Vector delta = e.GetPosition(list) - dragStart;
                    if (Math.Abs(delta.Y) < SystemParameters.MinimumVerticalDragDistance) return;
                    int from = dragIndex;
                    dragIndex = -1;
                    DragDrop.DoDragDrop(list, new DataObject("RodaFavChannelIndex", from), DragDropEffects.Move);
                };
                list.DragOver += (s, e) =>
                {
                    e.Effects = e.Data.GetDataPresent("RodaFavChannelIndex") ? DragDropEffects.Move : DragDropEffects.None;
                    e.Handled = true;
                };
                list.Drop += (s, e) =>
                {
                    if (!e.Data.GetDataPresent("RodaFavChannelIndex")) return;
                    int from = (int)e.Data.GetData("RodaFavChannelIndex");
                    var targetItem = FindAncestor<ListBoxItem>(e.OriginalSource as DependencyObject);
                    int to = targetItem != null ? list.ItemContainerGenerator.IndexFromContainer(targetItem) : _deck.Memory.FavouriteChannels.Count - 1;
                    if (from >= 0 && to >= 0 && from != to)
                    {
                        favVersion++;
                        _deck.MoveFavouriteChannel(from, to);
                    }
                    e.Handled = true;
                };
            }

            // Refresh in-place only when the directory list, loading state, or favourites order actually changes
            void OnDeckChanged()
            {
                if (!_list.IsOpen || _deck.Band != band) return;
                bool loading = (band == DialBand.Radio && _deck.LoadingRadio) || (band == DialBand.Tv && _deck.LoadingChannels);
                string sourceKey = band == DialBand.Radio ? _deck.Memory.RadioDirectory : _deck.Memory.Channels;
                if (_deck.Names.Count != lastCount || loading != lastLoading || sourceKey != lastSourceKey || favVersion != lastFavVersion)
                    Fill();
            }
            _deck.Changed += OnDeckChanged;
            void OnListClosed(object s, EventArgs e)
            {
                _deck.Changed -= OnDeckChanged;
                _list.Closed -= OnListClosed;
            }
            _list.Closed += OnListClosed;

            void PickSelected()
            {
                DeckItem item = list.SelectedItem as DeckItem ?? (list.SelectedItem as TvListRow)?.Item;
                if (item == null) return;
                var names = _deck.Names;
                int idx = -1;
                for (int i = 0; i < names.Count; i++)
                    if (ReferenceEquals(names[i], item) || (names[i].Source == item.Source && names[i].Name == item.Name)) { idx = i; break; }
                _list.IsOpen = false;
                if (idx >= 0) Inserted(() => _deck.Tune(idx));
            }
            list.MouseLeftButtonUp += (s, e) =>
            {
                if (FindAncestor<Button>(e.OriginalSource as DependencyObject) != null) return;
                PickSelected();
            };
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

            var stack = new StackPanel { Width = 380 };
            stack.Children.Add(headerRow);
            if (sourcePicker != null) stack.Children.Add(sourcePicker);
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
                }, hot: _deck.Names.Count == 0));
                actions.Children.Add(ActionButton("Radio list from an address...", () =>
                {
                    var box = new DeckAddressBox("Radio station list (M3U)", withName: false);
                    if (box.ShowDialog() == true) _ = _deck.SetRadioDirectory(box.Address);
                }));
                if (_deck.Memory.Station >= 0 && _deck.Memory.Station < _deck.Memory.Stations.Count)
                    actions.Children.Add(ActionButton("Remove the station tuned in", () => _deck.RemoveStation(_deck.Memory.Station)));
            }
            else if (band == DialBand.Tv)
            {
                actions.Children.Add(ActionButton("Channel list from an address...", () =>
                {
                    var box = new DeckAddressBox("TV channel list (M3U)", withName: false);
                    if (box.ShowDialog() == true) _ = _deck.SetChannels(box.Address);
                }, hot: _deck.Names.Count == 0));
                actions.Children.Add(ActionButton("Channel list from a file...", () => PickList("TV channel list", f => _ = _deck.SetChannels(f))));
            }
            else
            {
                actions.Children.Add(ActionButton("Open a file (music or video)...", () => PickMediaFile("Open a music or video file", f => _deck.PutIn(f)), hot: _deck.Names.Count == 0));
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
            _dial.FeedSignal(Math.Max(left, right));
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

            _playDot.Background = isPlaying ? DeckPaint.Solid("#5CF28E") : isPaused ? DeckPaint.Solid("#FFAA3B") : DeckPaint.Solid("#23282D");
            _playDot.BorderBrush = isPlaying ? DeckPaint.Solid("#9CFFB9") : isPaused ? DeckPaint.Solid("#FFD591") : DeckPaint.Solid("#555D66");
            _playDotHalo.Background = isPlaying ? DeckPaint.Solid("#5550F088") : isPaused ? DeckPaint.Solid("#55FFAA3B") : Brushes.Transparent;
            _playGlyph.Fill = isPlaying ? DeckPaint.Solid("#E2FAFF") : isPaused ? DeckPaint.Solid("#FFE2B0") : DeckPaint.StripInk;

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
                    band == DialBand.Radio
                        ? (_deck.LoadingRadio ? "Loading stations..." : "No stations yet: press OPEN to choose or add a station")
                        : (_deck.LoadingChannels ? "Loading channels..." : "No channels yet: press OPEN to choose a channel list"),
                    isPlaying);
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
            UpdateVolumeLabel();
        }

        private string IdleMessage(DialBand band)
        {
            if (!_deck.HasEngine)
                return "The deck needs VLC's engine for tapes, discs, radio and TV.";
            if (band == DialBand.Radio)
                return _deck.Names.Count > 0
                    ? $"{_deck.Names[Math.Clamp(_deck.Tuned, 0, _deck.Names.Count - 1)].Name} — press play"
                    : _deck.LoadingRadio ? "Loading stations..." : "Radio — press OPEN to choose or add a station.";
            if (band == DialBand.Tv)
                return _deck.Names.Count > 0
                    ? $"{_deck.Names[Math.Clamp(_deck.Tuned, 0, _deck.Names.Count - 1)].Name} — press play"
                    : _deck.LoadingChannels ? "Loading channels..." : "TV — press OPEN to choose a channel list.";
            if (_deck.Memory.Tape is string tape)
                return $"{Label(tape)} — press play";
            if (_deck.Memory.Disc is string disc)
                return $"{Label(disc)} — press play";
            return "Press OPEN to pick a file, folder or disc, or switch to RADIO or TV.";
        }

        private sealed class TvListRow
        {
            private static readonly Brush StarOn = DeckPaint.Solid("#FFBE48");
            private static readonly Brush StarOff = DeckPaint.Solid("#7E8B96");
            private static readonly Brush MoveCol = DeckPaint.Solid("#A9DCE8");
            private static readonly Brush RemoveCol = DeckPaint.Solid("#B8C2CC");

            public TvListRow(DeckItem item, int index, bool favMode, bool canMoveUp, bool canMoveDown, bool starred)
            {
                Item = item;
                Index = index;
                CanMoveUp = canMoveUp;
                CanMoveDown = canMoveDown;
                FavOnlyVis = favMode ? Visibility.Visible : Visibility.Collapsed;
                DirOnlyVis = favMode ? Visibility.Collapsed : Visibility.Visible;
                StarGlyph = starred ? "★" : "☆";
                StarTip = starred ? "Remove from favourites" : "Add to favourites";
                StarBrush = starred ? StarOn : StarOff;
            }

            public DeckItem Item { get; }
            public int Index { get; }
            public string Name => Item.Name;
            public string NumberText => $"{Index + 1:00}";
            public bool CanMoveUp { get; }
            public bool CanMoveDown { get; }
            public Visibility FavOnlyVis { get; }
            public Visibility DirOnlyVis { get; }
            public string StarGlyph { get; }
            public string StarTip { get; }
            public Brush StarBrush { get; }
            public string UpGlyph => "▲";
            public string DownGlyph => "▼";
            public string RemoveGlyph => "×";
            public string UpTip => "Move up";
            public string DownTip => "Move down";
            public string RemoveTip => "Remove";
            public Brush MoveBrush => MoveCol;
            public Brush RemoveBrush => RemoveCol;
        }

        private static T FindAncestor<T>(DependencyObject current) where T : DependencyObject
        {
            while (current != null)
            {
                if (current is T match) return match;
                current = VisualTreeHelper.GetParent(current);
            }
            return null;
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

        protected override void OnSourceInitialized(object sender, EventArgs e)
        {
            base.OnSourceInitialized(sender, e);
            AppBars.StartAside(this, _fullScreenHelper, OnFullScreenEnter);
        }

        protected override void OnFullScreenEnter(FullScreenApp app) => AppBars.StepAside(this, _fullScreenHelper, app, blurred: false, () => base.OnFullScreenEnter(app));

        protected override void OnFullScreenLeave() => AppBars.ComeBack(this, Handle, blurred: false);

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
