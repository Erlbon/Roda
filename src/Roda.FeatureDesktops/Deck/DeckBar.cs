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
using Roda.Common.Localization;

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
        private readonly Dictionary<DialBand, Border> _bandDots = new Dictionary<DialBand, Border>();
        private readonly Dictionary<DialBand, Border> _bandHalos = new Dictionary<DialBand, Border>();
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
            foreach (var (band, name, width) in new[] { (DialBand.Radio, "RADIO", 76.0), (DialBand.Tape, "FILE", 68.0), (DialBand.Tv, "TV", 62.0) })
            {
                var dot = new Border
                {
                    Width = 5.5,
                    Height = 5.5,
                    CornerRadius = new CornerRadius(2.75),
                    BorderThickness = new Thickness(0.7),
                    BorderBrush = DeckPaint.Solid("#555D66"),
                    Background = DeckPaint.Solid("#23282D"),
                };
                var halo = new Border
                {
                    CornerRadius = new CornerRadius(4.5),
                    Padding = new Thickness(1),
                    Margin = new Thickness(0, 0, 5, 0),
                    VerticalAlignment = VerticalAlignment.Center,
                    Background = Brushes.Transparent,
                    Child = dot,
                };
                var label = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
                label.Children.Add(halo);
                label.Children.Add(new TextBlock { Text = name, VerticalAlignment = VerticalAlignment.Center });

                var b = new RadioButton
                {
                    Content = label,
                    Style = DeckStyles.BandPushBar,
                    Width = width,
                    Height = 44,
                    Focusable = false,
                };
                AutomationProperties.SetName(b, name);
                DialBand chosen = band;
                b.Checked += (s, e) =>   // not Click: a screen reader's choice raises none
                {
                    if (_deck.Band == chosen) return;
                    Sound(DeckSounds.Key);
                    _deck.SetBand(chosen);
                };
                _bands[band] = b;
                _bandDots[band] = dot;
                _bandHalos[band] = halo;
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

            var primary = new Button
            {
                Content = "Open a file (music or video)...",
                Margin = new Thickness(0, 4, 0, 8),
                Padding = new Thickness(12, 7, 12, 7),
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.MediumSize,
                HorizontalContentAlignment = HorizontalAlignment.Center,
            };
            if (Application.Current?.TryFindResource("RodaButtonHot") != null)
                primary.SetResourceReference(StyleProperty, "RodaButtonHot");
            primary.Click += (s, e) => { _loadPopup.IsOpen = false; PickMediaFile("Open a music or video file", f => _deck.PutIn(f)); };
            stack.Children.Add(primary);

            Button CompactBtn(string text, Action click, bool enabled = true)
            {
                var b = new Button
                {
                    Content = text,
                    IsEnabled = enabled,
                    Margin = new Thickness(0, 0, 6, 0),
                    Padding = new Thickness(10, 4, 10, 4),
                    FontFamily = RodaFonts.Small,
                    FontSize = RodaFonts.SmallSize,
                };
                if (Application.Current?.TryFindResource("RodaButton") != null)
                    b.SetResourceReference(StyleProperty, "RodaButton");
                b.Click += (s, e) => { _loadPopup.IsOpen = false; click(); };
                return b;
            }

            var secondaryRow = new WrapPanel { Margin = new Thickness(0, 0, 0, 4) };
            secondaryRow.Children.Add(CompactBtn("Folder...", () => PickFolder("The tape: a folder of music or films", f => _deck.PutIn(f))));
            secondaryRow.Children.Add(CompactBtn("Playlist...", () => PickList("The tape: a playlist", f => _deck.PutIn(f))));
            secondaryRow.Children.Add(CompactBtn("CD...", () => PickFolder("The CD: an album's folder", f => _deck.PutInDisc(f))));
            secondaryRow.Children.Add(CompactBtn(AutoTranslate.Text("Modland..."), () =>
            {
                var dlg = new ModlandWindow();
                if (dlg.ShowDialog() == true && !string.IsNullOrEmpty(dlg.SelectedUrl))
                    Inserted(() => _deck.PlayCustomItem(dlg.SelectedName, dlg.SelectedUrl));
            }));
            secondaryRow.Children.Add(CompactBtn(AutoTranslate.Text("Servers..."), () =>
            {
                var dlg = new ServerBrowserWindow(_deck);
                dlg.ShowDialog();
            }));
            secondaryRow.Children.Add(CompactBtn(AutoTranslate.Text("Web channel..."), () =>
            {
                var box = new DeckAddressBox(AutoTranslate.Text("Web channel (YouTube, NRK TV, SVT Play, Twitch...)"), withName: false);
                if (box.ShowDialog() == true && !string.IsNullOrWhiteSpace(box.Address))
                    _ = _deck.PlayWebChannelAsync(box.Address);
            }));
            foreach (DriveInfo drive in DriveInfo.GetDrives().Where(d => d.DriveType == DriveType.CDRom && d.IsReady))
            {
                string letter = drive.Name.TrimEnd('\\');
                secondaryRow.Children.Add(CompactBtn($"Play the disc in {letter}", () => Inserted(() => _deck.PutInDisc(letter))));
            }
            stack.Children.Add(secondaryRow);

            bool loaded = _deck.Memory.Tape != null || _deck.Memory.Disc != null;
            if (loaded)
            {
                var r = new Border { Height = 1, Margin = new Thickness(0, 6, 0, 6), Opacity = 0.35 };
                r.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
                stack.Children.Add(r);
                var eject = CompactBtn("Eject", () =>
                {
                    if (_deck.Memory.Tape != null) _deck.Eject(false);
                    if (_deck.Memory.Disc != null) _deck.Eject(true);
                });
                eject.HorizontalAlignment = HorizontalAlignment.Right;
                eject.Margin = new Thickness(0);
                stack.Children.Add(eject);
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
                Filter = "Media & Trackers (*.mp4;*.mkv;*.avi;*.mov;*.webm;*.wmv;*.mpg;*.mpeg;*.m2ts;*.ts;*.mp3;*.flac;*.ogg;*.opus;*.m4a;*.aac;*.wav;*.wma;*.mod;*.s3m;*.xm;*.it;*.mptm;*.mo3;*.med;*.mtm;*.669;*.okt;*.stm;*.sid;*.spc;*.nsf;*.gbs;*.vgm;*.vgz;*.mid;*.midi;*.kar)|*.mp4;*.mkv;*.avi;*.mov;*.webm;*.wmv;*.mpg;*.mpeg;*.m2ts;*.ts;*.mp3;*.flac;*.ogg;*.opus;*.m4a;*.aac;*.wav;*.wma;*.mod;*.s3m;*.xm;*.it;*.mptm;*.mo3;*.med;*.mtm;*.669;*.okt;*.stm;*.sid;*.spc;*.nsf;*.gbs;*.vgm;*.vgz;*.mid;*.midi;*.kar|All files (*.*)|*.*",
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

            // Vintage Receiver EQ Presets
            var presetRow = new WrapPanel { Margin = new Thickness(0, 8, 0, 2) };
            var presetBtns = new List<(string Id, Button Btn)>();
            void RefreshPresetStyles()
            {
                string cur = (_deck.Memory.EqPreset ?? "flat").ToLowerInvariant();
                foreach (var (pid, pb) in presetBtns)
                {
                    string key = pid == cur && Application.Current?.TryFindResource("RodaButtonHot") != null ? "RodaButtonHot" : "RodaButton";
                    if (Application.Current?.TryFindResource(key) != null) pb.SetResourceReference(StyleProperty, key);
                }
            }
            foreach (var (pid, label) in new[] { ("flat", AutoTranslate.Text("Flat")), ("loudness", AutoTranslate.Text("1970s Loudness")), ("vinyl", AutoTranslate.Text("Warm Vinyl")), ("latenight", AutoTranslate.Text("Late Night")) })
            {
                var pb = new Button
                {
                    Content = label,
                    Padding = new Thickness(8, 3, 8, 3),
                    Margin = new Thickness(0, 0, 5, 4),
                    FontFamily = RodaFonts.Small,
                    FontSize = RodaFonts.SmallSize,
                };
                pb.Click += (s, e) => { Sound(DeckSounds.Key); _deck.SetEqPreset(pid); Refresh(); RefreshPresetStyles(); };
                presetBtns.Add((pid, pb));
                presetRow.Children.Add(pb);
            }
            RefreshPresetStyles();

            // Bedside Sleep Timer row
            var sleepRow = new WrapPanel { Margin = new Thickness(0, 6, 0, 2) };
            var sleepLbl = new TextBlock
            {
                Text = AutoTranslate.Text("Sleep timer"),
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
                Opacity = 0.78,
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 6, 4),
            };
            sleepLbl.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            sleepRow.Children.Add(sleepLbl);
            var sleepBtns = new List<(int Mins, Button Btn)>();
            void RefreshSleepStyles()
            {
                foreach (var (m, sb) in sleepBtns)
                {
                    string key = m == _deck.SleepMinutes && m > 0 && Application.Current?.TryFindResource("RodaButtonHot") != null ? "RodaButtonHot" : "RodaButton";
                    if (Application.Current?.TryFindResource(key) != null) sb.SetResourceReference(StyleProperty, key);
                }
            }
            foreach (var (mins, txt) in new[] { (0, AutoTranslate.Text("Off")), (15, AutoTranslate.Text("15m")), (30, AutoTranslate.Text("30m")), (60, AutoTranslate.Text("60m")), (90, AutoTranslate.Text("90m")) })
            {
                var sb = new Button
                {
                    Content = txt,
                    Padding = new Thickness(7, 2, 7, 2),
                    Margin = new Thickness(0, 0, 4, 4),
                    FontFamily = RodaFonts.Small,
                    FontSize = RodaFonts.SmallSize,
                };
                sb.Click += (s, e) => { Sound(DeckSounds.Key); _deck.SetSleepTimer(mins); RefreshSleepStyles(); };
                sleepBtns.Add((mins, sb));
                sleepRow.Children.Add(sb);
            }
            RefreshSleepStyles();

            var rule = new Border { Height = 1, Margin = new Thickness(0, 8, 0, 8), Opacity = 0.35 };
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

            var tvMusicToggle = new CheckBox
            {
                Content = AutoTranslate.Text("Show TV for music and trackers"),
                IsChecked = _deck.Memory.ShowTvForMusic,
                Margin = new Thickness(0, 6, 0, 0),
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.SmallSize,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            tvMusicToggle.SetResourceReference(CheckBox.ForegroundProperty, "RodaBarText");
            tvMusicToggle.Checked += (s, e) => _deck.SetShowTvForMusic(true);
            tvMusicToggle.Unchecked += (s, e) => _deck.SetShowTvForMusic(false);

            var lyricsToggle = new CheckBox
            {
                Content = AutoTranslate.Text("Online synced lyrics"),
                IsChecked = _deck.Memory.OnlineLyrics,
                Margin = new Thickness(0, 6, 0, 0),
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.SmallSize,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            lyricsToggle.SetResourceReference(CheckBox.ForegroundProperty, "RodaBarText");
            lyricsToggle.Checked += (s, e) => _deck.SetOnlineLyrics(true);
            lyricsToggle.Unchecked += (s, e) => _deck.SetOnlineLyrics(false);

            var scanlinesToggle = new CheckBox
            {
                Content = AutoTranslate.Text("CRT scanlines"),
                IsChecked = _deck.Memory.TvScanlines,
                Margin = new Thickness(0, 6, 0, 0),
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.SmallSize,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            scanlinesToggle.SetResourceReference(CheckBox.ForegroundProperty, "RodaBarText");
            scanlinesToggle.Checked += (s, e) => _deck.SetTvScanlines(true);
            scanlinesToggle.Unchecked += (s, e) => _deck.SetTvScanlines(false);

            var loudnessToggle = new CheckBox
            {
                Content = AutoTranslate.Text("Loudness normalization"),
                IsChecked = _deck.Memory.LoudnessNorm,
                Margin = new Thickness(0, 6, 0, 0),
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.SmallSize,
                VerticalContentAlignment = VerticalAlignment.Center,
            };
            loudnessToggle.SetResourceReference(CheckBox.ForegroundProperty, "RodaBarText");
            loudnessToggle.Checked += (s, e) => _deck.SetLoudnessNorm(true);
            loudnessToggle.Unchecked += (s, e) => _deck.SetLoudnessNorm(false);

            var stack = new StackPanel { Width = 286 };
            stack.Children.Add(header);
            stack.Children.Add(row);
            stack.Children.Add(presetRow);
            stack.Children.Add(sleepRow);
            stack.Children.Add(rule);
            stack.Children.Add(soundsToggle);
            stack.Children.Add(tvMusicToggle);
            stack.Children.Add(lyricsToggle);
            stack.Children.Add(scanlinesToggle);
            stack.Children.Add(loudnessToggle);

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

            // Unified tab strip: TV = Favourites | Live TV | Movies; Radio = My stations | Directory
            var tabsPanel = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            headerRow.Children.Add(tabsPanel);

            int activeTab = 0; // TV: 0=Favourites, 1=Live TV, 2=Movies; Radio: 0=My stations, 1=Directory
            if (band == DialBand.Tv)
            {
                if (_deck.ViewingFavouriteChannels) activeTab = 0;
                else if (XtreamClient.TryParseSource(_deck.Memory.Channels, out bool isVod, out _) && isVod) activeTab = 2;
                else activeTab = 1;
            }
            else if (band == DialBand.Radio)
            {
                activeTab = string.IsNullOrEmpty(_deck.Memory.RadioDirectory) ? 0 : 1;
            }

            var tabButtons = new List<Button>();
            Button MakeTabButton(string label, int tabIndex, Action onClick)
            {
                var b = new Button
                {
                    Content = label,
                    Margin = new Thickness(0, 0, 6, 0),
                    Padding = new Thickness(10, 4, 10, 4),
                    FontFamily = RodaFonts.Small,
                    FontSize = RodaFonts.SmallSize,
                    FontWeight = FontWeights.SemiBold,
                    Tag = tabIndex,
                };
                b.Click += (s, e) => onClick();
                tabButtons.Add(b);
                tabsPanel.Children.Add(b);
                return b;
            }

            void StyleTabs()
            {
                foreach (Button tb in tabButtons)
                {
                    bool sel = (int)tb.Tag == activeTab;
                    string key = sel && Application.Current?.TryFindResource("RodaButtonHot") != null ? "RodaButtonHot" : "RodaButton";
                    if (Application.Current?.TryFindResource(key) != null)
                        tb.SetResourceReference(StyleProperty, key);
                }
            }

            var sourceRow = new DockPanel { Margin = new Thickness(0, 0, 0, 8) };
            var removeSavedBtn = new Button
            {
                Content = "×",
                ToolTip = AutoTranslate.Text("Remove saved list"),
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(6, 0, 0, 0),
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
                Visibility = Visibility.Collapsed,
            };
            if (Application.Current?.TryFindResource("RodaButton") != null)
                removeSavedBtn.SetResourceReference(StyleProperty, "RodaButton");
            DockPanel.SetDock(removeSavedBtn, Dock.Right);
            sourceRow.Children.Add(removeSavedBtn);

            var filterCatsBtn = new Button
            {
                Content = AutoTranslate.Text("Filter..."),
                ToolTip = AutoTranslate.Text("Filter categories"),
                Padding = new Thickness(9, 3, 9, 3),
                Margin = new Thickness(6, 0, 0, 0),
                FontFamily = RodaFonts.Small,
                FontSize = RodaFonts.SmallSize,
                Visibility = Visibility.Collapsed,
            };
            if (Application.Current?.TryFindResource("RodaButton") != null)
                filterCatsBtn.SetResourceReference(StyleProperty, "RodaButton");
            DockPanel.SetDock(filterCatsBtn, Dock.Right);
            sourceRow.Children.Add(filterCatsBtn);

            var sourcePicker = new ComboBox
            {
                DisplayMemberPath = "Name",
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.SmallSize,
                Padding = new Thickness(8, 5, 8, 5),
            };
            AutomationProperties.SetName(sourcePicker, "Directory");
            sourcePicker.DropDownOpened += (s, e) => _list.StaysOpen = true;
            sourcePicker.DropDownClosed += (s, e) => _list.StaysOpen = false;
            sourceRow.Children.Add(sourcePicker);

            bool suppressPicker = false;
            void RebuildSourcePicker()
            {
                suppressPicker = true;
                try
                {
                    var options = new List<DeckItem>();
                    string activeUrl = band == DialBand.Radio ? (_deck.Memory.RadioDirectory ?? "") : (_deck.Memory.Channels ?? "");
                    if (band == DialBand.Tv)
                    {
                        if (activeTab == 0)
                        {
                            sourceRow.Visibility = Visibility.Collapsed;
                            return;
                        }
                        if (activeTab == 2)
                        {
                            if (!_deck.HasXtream)
                            {
                                sourceRow.Visibility = Visibility.Collapsed;
                                return;
                            }
                            options.Add(new DeckItem("Xtream — Movies", XtreamClient.MoviesAll));
                            foreach (XtreamCategory cat in _deck.VisibleXtreamMovieCategories)
                                options.Add(new DeckItem($"Xtream Movies — {cat.Name}", XtreamClient.MoviesCategory(cat.Id)));
                        }
                        else
                        {
                            if (_deck.HasXtream)
                            {
                                options.Add(new DeckItem("Xtream — Live TV", XtreamClient.LiveAll));
                                foreach (XtreamCategory cat in _deck.VisibleXtreamLiveCategories)
                                    options.Add(new DeckItem($"Xtream Live — {cat.Name}", XtreamClient.LiveCategory(cat.Id)));
                            }
                            foreach (SavedSource saved in _deck.Memory.SavedChannelLists)
                                options.Add(new DeckItem(saved.Name, DeckRules.SavedTvPrefix + saved.Id));
                            options.AddRange(DeckRules.TvDirectories);
                        }
                    }
                    else if (band == DialBand.Radio)
                    {
                        if (activeTab == 0)
                        {
                            sourceRow.Visibility = Visibility.Collapsed;
                            return;
                        }
                        foreach (SavedSource saved in _deck.Memory.SavedRadioLists)
                            options.Add(new DeckItem(saved.Name, DeckRules.SavedRadioPrefix + saved.Id));
                        options.AddRange(DeckRules.RadioDirectories);
                    }
                    else
                    {
                        sourceRow.Visibility = Visibility.Collapsed;
                        return;
                    }

                    sourceRow.Visibility = options.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
                    sourcePicker.ItemsSource = options;
                    DeckItem picked = options.FirstOrDefault(o => string.Equals(o.Source, activeUrl, StringComparison.OrdinalIgnoreCase)) ?? options.FirstOrDefault();
                    sourcePicker.SelectedItem = picked;
                    string savedPrefix = band == DialBand.Radio ? DeckRules.SavedRadioPrefix : DeckRules.SavedTvPrefix;
                    removeSavedBtn.Visibility = picked != null && picked.Source.StartsWith(savedPrefix, StringComparison.OrdinalIgnoreCase)
                        ? Visibility.Visible : Visibility.Collapsed;

                    string filterScope = band == DialBand.Tv ? _deck.ActiveChannelFilterScope(activeTab == 2) : null;
                    filterCatsBtn.Visibility = filterScope != null ? Visibility.Visible : Visibility.Collapsed;
                    if (filterScope != null)
                    {
                        bool hasFilter = _deck.Memory.CategoryFilters != null && _deck.Memory.CategoryFilters.ContainsKey(filterScope);
                        filterCatsBtn.Content = hasFilter ? AutoTranslate.Text("Filter (active)") : AutoTranslate.Text("Filter...");
                        string fk = hasFilter && Application.Current?.TryFindResource("RodaButtonHot") != null ? "RodaButtonHot" : "RodaButton";
                        if (Application.Current?.TryFindResource(fk) != null)
                            filterCatsBtn.SetResourceReference(StyleProperty, fk);
                    }
                }
                finally { suppressPicker = false; }
            }

            filterCatsBtn.Click += (s, e) =>
            {
                string scope = _deck.ActiveChannelFilterScope(activeTab == 2);
                if (scope == null) return;
                var cats = _deck.BuildFilterCategories(scope);
                if (cats.Count == 0) return;
                CategoryFilter existing = _deck.Memory.CategoryFilters != null && _deck.Memory.CategoryFilters.TryGetValue(scope, out CategoryFilter f) ? f : null;
                string dlgTitle = scope == XtreamClient.FilterScopeLive ? AutoTranslate.Text("Filter Live TV Categories")
                    : scope == XtreamClient.FilterScopeMovies ? AutoTranslate.Text("Filter Movie Categories")
                    : AutoTranslate.Text("Filter Playlist Groups");
                _list.StaysOpen = true;
                try
                {
                    var dlg = new CategoryFilterWindow(dlgTitle, cats, existing);
                    if (dlg.ShowDialog() == true)
                    {
                        _deck.SaveCategoryFilter(scope, dlg.ResultFilter);
                        RebuildSourcePicker();
                    }
                }
                finally { _list.StaysOpen = false; }
            };

            removeSavedBtn.Click += (s, e) =>
            {
                if (sourcePicker.SelectedItem is not DeckItem picked) return;
                if (band == DialBand.Radio && picked.Source.StartsWith(DeckRules.SavedRadioPrefix, StringComparison.OrdinalIgnoreCase))
                    _deck.RemoveSavedRadioList(picked.Source.Substring(DeckRules.SavedRadioPrefix.Length));
                else if (band == DialBand.Tv && picked.Source.StartsWith(DeckRules.SavedTvPrefix, StringComparison.OrdinalIgnoreCase))
                    _deck.RemoveSavedChannelList(picked.Source.Substring(DeckRules.SavedTvPrefix.Length));
                RebuildSourcePicker();
            };

            sourcePicker.SelectionChanged += (s, e) =>
            {
                if (suppressPicker || sourcePicker.SelectedItem is not DeckItem picked) return;
                string savedPrefix = band == DialBand.Radio ? DeckRules.SavedRadioPrefix : DeckRules.SavedTvPrefix;
                removeSavedBtn.Visibility = picked.Source.StartsWith(savedPrefix, StringComparison.OrdinalIgnoreCase)
                    ? Visibility.Visible : Visibility.Collapsed;
                if (band == DialBand.Radio) _ = _deck.SetRadioDirectory(picked.Source);
                else _ = _deck.SetChannels(picked.Source);
            };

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

            var emptyNotice = new TextBlock
            {
                Text = "Sign in to Xtream Codes to browse movies.",
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.MediumSize,
                Opacity = 0.72,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(4, 16, 4, 16),
                HorizontalAlignment = HorizontalAlignment.Center,
                Visibility = Visibility.Collapsed,
            };
            emptyNotice.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");

            var list = new ListBox
            {
                Height = 252,
                BorderThickness = new Thickness(1),
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.MediumSize,
                HorizontalContentAlignment = HorizontalAlignment.Stretch,
                AllowDrop = true,
            };
            VirtualizingPanel.SetIsVirtualizing(list, true);

            int lastCount = -1;
            bool lastLoading = false;
            string lastSourceKey = null;
            int lastFavVersion = -1;
            int lastCatCount = -1;
            int favVersion = 0;

            var rowTemplate = new DataTemplate(typeof(TvListRow));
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
                if ((s as FrameworkElement)?.DataContext is not TvListRow r) return;
                favVersion++;
                if (band == DialBand.Tv) _deck.RemoveFavouriteChannel(r.Index);
                else _deck.RemoveStation(r.Index);
            }));
            rowFactory.AppendChild(MakeBtn("DownGlyph", "DownTip", "MoveBrush", "FavOnlyVis", "CanMoveDown", (s, e) =>
            {
                e.Handled = true;
                if ((s as FrameworkElement)?.DataContext is not TvListRow r) return;
                favVersion++;
                if (band == DialBand.Tv) _deck.MoveFavouriteChannel(r.Index, r.Index + 1);
                else _deck.MoveSavedStation(r.Index, r.Index + 1);
            }));
            rowFactory.AppendChild(MakeBtn("UpGlyph", "UpTip", "MoveBrush", "FavOnlyVis", "CanMoveUp", (s, e) =>
            {
                e.Handled = true;
                if ((s as FrameworkElement)?.DataContext is not TvListRow r) return;
                favVersion++;
                if (band == DialBand.Tv) _deck.MoveFavouriteChannel(r.Index, r.Index - 1);
                else _deck.MoveSavedStation(r.Index, r.Index - 1);
            }));
            rowFactory.AppendChild(MakeBtn("StarGlyph", "StarTip", "StarBrush", "DirOnlyVis", null, (s, e) =>
            {
                e.Handled = true;
                if ((s as FrameworkElement)?.DataContext is not TvListRow r) return;
                favVersion++;
                if (band == DialBand.Tv) _deck.ToggleFavouriteChannel(r.Item);
                else _deck.ToggleSavedStation(r.Item);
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

            rowTemplate.VisualTree = rowFactory;
            list.ItemTemplate = rowTemplate;

            void Fill()
            {
                StyleTabs();
                hint.Visibility = find.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
                bool loading = (band == DialBand.Radio && _deck.LoadingRadio) || (band == DialBand.Tv && _deck.LoadingChannels);
                bool needXtreamForMovies = band == DialBand.Tv && activeTab == 2 && !_deck.HasXtream;
                emptyNotice.Visibility = needXtreamForMovies ? Visibility.Visible : Visibility.Collapsed;
                list.Visibility = needXtreamForMovies ? Visibility.Collapsed : Visibility.Visible;
                searchBox.Visibility = needXtreamForMovies ? Visibility.Collapsed : Visibility.Visible;

                IReadOnlyList<DeckItem> names = band == DialBand.Radio
                    ? (activeTab == 0 ? (IReadOnlyList<DeckItem>)_deck.Memory.Stations : _deck.RadioDirectoryStations)
                    : _deck.Names;
                int current = _deck.Tuned;
                bool favMode = activeTab == 0 && (band == DialBand.Tv || band == DialBand.Radio);
                lastCount = names.Count;
                lastLoading = loading;
                lastSourceKey = band == DialBand.Radio ? _deck.Memory.RadioDirectory : _deck.Memory.Channels;
                lastFavVersion = favVersion;
                lastCatCount = _deck.XtreamLiveCategories.Count + _deck.XtreamMovieCategories.Count;

                if (needXtreamForMovies)
                {
                    countText.Text = "";
                    return;
                }

                bool canReorder = favMode && find.Text.Length == 0;
                int total = names.Count;
                HashSet<string> savedSet = favMode ? null : new HashSet<string>(
                    (band == DialBand.Tv ? _deck.Memory.FavouriteChannels : _deck.Memory.Stations).Select(f => f.Source),
                    StringComparer.OrdinalIgnoreCase);

                var rows = new List<TvListRow>(total);
                int sel = -1;
                for (int i = 0; i < total; i++)
                {
                    if (find.Text.Length > 0 && !names[i].Name.Contains(find.Text, StringComparison.CurrentCultureIgnoreCase))
                        continue;
                    if (band == DialBand.Tv && i == current) sel = rows.Count;
                    else if (band == DialBand.Radio && current >= 0 && current < _deck.Names.Count && string.Equals(names[i].Source, _deck.Names[current].Source, StringComparison.OrdinalIgnoreCase))
                        sel = rows.Count;
                    bool starred = favMode || savedSet.Contains(names[i].Source);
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

            if (band == DialBand.Tv)
            {
                MakeTabButton("Favourites", 0, () =>
                {
                    activeTab = 0;
                    _ = _deck.SetChannels(DeckRules.FavouritesSource);
                    RebuildSourcePicker();
                    Fill();
                });
                MakeTabButton("Live TV", 1, () =>
                {
                    activeTab = 1;
                    bool lastIsLive = !string.IsNullOrWhiteSpace(_deck.Memory.LastChannelDirectory)
                        && !(XtreamClient.TryParseSource(_deck.Memory.LastChannelDirectory, out bool wasVod, out _) && wasVod);
                    string target = lastIsLive ? _deck.Memory.LastChannelDirectory
                        : _deck.HasXtream ? XtreamClient.LiveAll
                        : DeckRules.DefaultTvDirectory(System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName);
                    _ = _deck.SetChannels(target);
                    RebuildSourcePicker();
                    Fill();
                });
                MakeTabButton("Movies", 2, () =>
                {
                    activeTab = 2;
                    if (_deck.HasXtream) _ = _deck.SetChannels(XtreamClient.MoviesAll);
                    RebuildSourcePicker();
                    Fill();
                });
            }
            else if (band == DialBand.Radio)
            {
                MakeTabButton("My stations", 0, () =>
                {
                    activeTab = 0;
                    RebuildSourcePicker();
                    Fill();
                });
                MakeTabButton("Directory", 1, () =>
                {
                    activeTab = 1;
                    if (string.IsNullOrEmpty(_deck.Memory.RadioDirectory))
                        _ = _deck.SetRadioDirectory(DeckRules.DefaultRadioDirectory(System.Globalization.RegionInfo.CurrentRegion.TwoLetterISORegionName));
                    else
                        _ = _deck.ReadRadioDirectory();
                    RebuildSourcePicker();
                    Fill();
                });
            }

            RebuildSourcePicker();
            find.TextChanged += (s, e) => Fill();
            Fill();

            // Drag-and-drop reordering in Favourites / My stations tab (when filter is empty)
            Point dragStart = default;
            int dragIndex = -1;
            list.PreviewMouseLeftButtonDown += (s, e) =>
            {
                dragStart = e.GetPosition(list);
                dragIndex = -1;
                if (activeTab != 0 || find.Text.Length > 0) return;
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
                int maxCount = band == DialBand.Tv ? _deck.Memory.FavouriteChannels.Count : _deck.Memory.Stations.Count;
                int to = targetItem != null ? list.ItemContainerGenerator.IndexFromContainer(targetItem) : maxCount - 1;
                if (from >= 0 && to >= 0 && from != to)
                {
                    favVersion++;
                    if (band == DialBand.Tv) _deck.MoveFavouriteChannel(from, to);
                    else _deck.MoveSavedStation(from, to);
                }
                e.Handled = true;
            };

            // Refresh in-place when directory, loading, categories, or favourites change (never yank scroll during playback ticks)
            void OnDeckChanged()
            {
                if (!_list.IsOpen || _deck.Band != band) return;
                bool loading = (band == DialBand.Radio && _deck.LoadingRadio) || (band == DialBand.Tv && _deck.LoadingChannels);
                string sourceKey = band == DialBand.Radio ? _deck.Memory.RadioDirectory : _deck.Memory.Channels;
                int catCount = _deck.XtreamLiveCategories.Count + _deck.XtreamMovieCategories.Count;
                if (catCount != lastCatCount) RebuildSourcePicker();
                IReadOnlyList<DeckItem> curList = band == DialBand.Radio
                    ? (activeTab == 0 ? (IReadOnlyList<DeckItem>)_deck.Memory.Stations : _deck.RadioDirectoryStations)
                    : _deck.Names;
                if (curList.Count != lastCount || loading != lastLoading || sourceKey != lastSourceKey || favVersion != lastFavVersion || catCount != lastCatCount)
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
                DeckItem item = (list.SelectedItem as TvListRow)?.Item;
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

            var stack = new StackPanel { Width = 396 };
            stack.Children.Add(headerRow);
            stack.Children.Add(sourceRow);
            stack.Children.Add(searchBox);
            stack.Children.Add(emptyNotice);
            stack.Children.Add(list);

            // Slim single-row Roda footer bar for setup actions (keeps everyday browsing uncluttered)
            var footerRule = new Border { Height = 1, Margin = new Thickness(0, 8, 0, 7), Opacity = 0.35 };
            footerRule.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            stack.Children.Add(footerRule);

            var footer = new WrapPanel { Orientation = Orientation.Horizontal };
            Button FooterButton(string header, Action click, bool hot = false)
            {
                var b = new Button
                {
                    Content = header,
                    Margin = new Thickness(0, 0, 6, 0),
                    Padding = new Thickness(10, 4, 10, 4),
                    FontFamily = RodaFonts.Small,
                    FontSize = RodaFonts.SmallSize,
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
                footer.Children.Add(FooterButton("Add station", () =>
                {
                    var box = new DeckAddressBox("Add a station", withName: true);
                    if (box.ShowDialog() == true)
                    {
                        _deck.AddStation(box.EnteredName, box.Address);
                        OpenList();
                    }
                }));
                footer.Children.Add(FooterButton("M3U URL", () =>
                {
                    var box = new DeckAddressBox("Radio station list (M3U)", withName: false);
                    if (box.ShowDialog() == true)
                    {
                        _ = _deck.SetRadioDirectory(box.Address);
                        OpenList();
                    }
                }));
            }
            else if (band == DialBand.Tv)
            {
                footer.Children.Add(FooterButton("Xtream", () =>
                {
                    var box = new DeckXtreamBox(_deck);
                    if (box.ShowDialog() == true) OpenList();
                }, hot: !_deck.HasXtream && activeTab == 2));
                footer.Children.Add(FooterButton("M3U URL", () =>
                {
                    var box = new DeckAddressBox("TV channel list (M3U)", withName: false);
                    if (box.ShowDialog() == true)
                    {
                        _ = _deck.SetChannels(box.Address);
                        OpenList();
                    }
                }));
                footer.Children.Add(FooterButton("M3U File", () =>
                {
                    PickList("TV channel list", f =>
                    {
                        _ = _deck.SetChannels(f);
                        OpenList();
                    });
                }));
            }
            stack.Children.Add(footer);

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
            // Dual-state per-band jewel LEDs: emerald green = playing, amber = paused, cyan = browsing/selected, dark = idle
            DialBand? activeBand = _deck.ActiveBand;
            foreach (var pair in _bands)
            {
                DialBand b = pair.Key;
                pair.Value.IsChecked = b == band;
                bool isBandPlaying = activeBand == b && _deck.ActiveBandPlaying;
                bool isBandPaused = activeBand == b && !_deck.ActiveBandPlaying;
                bool isBandSelected = b == band;
                if (_bandDots.TryGetValue(b, out Border dot) && _bandHalos.TryGetValue(b, out Border halo))
                {
                    if (isBandPlaying)
                    {
                        dot.Background = DeckPaint.Solid("#5CF28E");
                        dot.BorderBrush = DeckPaint.Solid("#9CFFB9");
                        halo.Background = DeckPaint.Solid("#5550F088");
                    }
                    else if (isBandPaused)
                    {
                        dot.Background = DeckPaint.Solid("#FFAA3B");
                        dot.BorderBrush = DeckPaint.Solid("#FFD591");
                        halo.Background = DeckPaint.Solid("#55FFAA3B");
                    }
                    else if (isBandSelected)
                    {
                        dot.Background = DeckPaint.Solid("#6EE8FF");
                        dot.BorderBrush = DeckPaint.Solid("#C8F8FF");
                        halo.Background = DeckPaint.Solid("#446EE8FF");
                    }
                    else
                    {
                        dot.Background = DeckPaint.Solid("#23282D");
                        dot.BorderBrush = DeckPaint.Solid("#555D66");
                        halo.Background = Brushes.Transparent;
                    }
                }
            }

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
            if (msg == 0x0319) // WM_APPCOMMAND: hardware keyboard & headset media keys
            {
                int cmd = ((int)lParam >> 16) & 0xFFF;
                if (cmd == 14) { _deck.PlayPause(); handled = true; return new IntPtr(1); }
                if (cmd == 11) { _deck.Skip(true); handled = true; return new IntPtr(1); }
                if (cmd == 12) { _deck.Skip(false); handled = true; return new IntPtr(1); }
                if (cmd == 13) { _deck.Stop(); handled = true; return new IntPtr(1); }
            }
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

    /// <summary>Xtream Codes sign-in dialog (Server, Username, Password, optional User-Agent) in Roda's dialog look.</summary>
    internal sealed class DeckXtreamBox : Window
    {
        private readonly TextBox _server = new TextBox { Width = 380, FontFamily = RodaFonts.Text, FontSize = RodaFonts.MediumSize };
        private readonly TextBox _user = new TextBox { Width = 380, FontFamily = RodaFonts.Text, FontSize = RodaFonts.MediumSize };
        private readonly PasswordBox _password = new PasswordBox { Width = 380, FontFamily = RodaFonts.Text, FontSize = RodaFonts.MediumSize };
        private readonly TextBox _agent = new TextBox { Width = 380, FontFamily = RodaFonts.Text, FontSize = RodaFonts.SmallSize };
        private readonly TextBlock _status = new TextBlock { FontFamily = RodaFonts.Small, FontSize = RodaFonts.SmallSize, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 8, 0, 0), MaxWidth = 380 };

        public DeckXtreamBox(DeckController deck)
        {
            Title = "Xtream Codes";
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

            if (deck.Memory.Xtream is XtreamAccount existing)
            {
                _server.Text = existing.Server ?? "";
                _user.Text = existing.Username ?? "";
                _password.Password = existing.ReadPassword();
                _agent.Text = existing.EffectiveUserAgent;
            }
            else
            {
                _agent.Text = XtreamClient.DefaultUserAgent;
            }

            // Auto-split if the user pastes a full get.php?username=...&password=... M3U link into Server address
            _server.TextChanged += (s, e) =>
            {
                if (XtreamClient.TrySplitM3uUrl(_server.Text, out string srv, out string u, out string p))
                {
                    _server.Text = srv;
                    _user.Text = u;
                    _password.Password = p;
                }
            };

            var stack = new StackPanel { Margin = new Thickness(18, 16, 18, 18) };
            stack.Children.Add(new TextBlock
            {
                Text = "Xtream Codes",
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.LargeSize,
                FontWeight = FontWeights.SemiBold,
                Margin = new Thickness(0, 0, 0, 10),
            });

            void Row(string label, Control field)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = label,
                    FontFamily = RodaFonts.Small,
                    FontSize = RodaFonts.SmallSize,
                    Opacity = 0.78,
                    Margin = new Thickness(0, 6, 0, 3),
                });
                field.Padding = new Thickness(8, 5, 8, 5);
                stack.Children.Add(field);
            }

            Row("Server address", _server);
            Row("Username", _user);
            Row("Password", _password);
            Row("User-Agent", _agent);
            stack.Children.Add(_status);

            var connect = new Button
            {
                Content = "Connect",
                IsDefault = true,
                Padding = new Thickness(16, 5, 16, 5),
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.MediumSize,
            };
            if (Application.Current?.TryFindResource("RodaButtonHot") != null)
                connect.SetResourceReference(StyleProperty, "RodaButtonHot");
            connect.Click += async (s, e) =>
            {
                if (string.IsNullOrWhiteSpace(_server.Text) || string.IsNullOrWhiteSpace(_user.Text) || string.IsNullOrWhiteSpace(_password.Password))
                    return;
                connect.IsEnabled = false;
                _status.Text = "Connecting...";
                string ua = string.Equals(_agent.Text.Trim(), XtreamClient.DefaultUserAgent, StringComparison.Ordinal) ? null : _agent.Text.Trim();
                var (ok, err) = await deck.ConnectXtreamAsync(_server.Text, _user.Text, _password.Password, ua);
                if (ok) { DialogResult = true; return; }
                _status.Text = err;
                connect.IsEnabled = true;
            };

            var cancel = new Button
            {
                Content = "Cancel",
                IsCancel = true,
                Margin = new Thickness(8, 0, 0, 0),
                Padding = new Thickness(14, 5, 14, 5),
                FontFamily = RodaFonts.Text,
                FontSize = RodaFonts.MediumSize,
            };

            var buttons = new DockPanel { Margin = new Thickness(0, 14, 0, 0) };
            if (deck.HasXtream)
            {
                var disconnect = new Button
                {
                    Content = "Disconnect",
                    Padding = new Thickness(12, 5, 12, 5),
                    FontFamily = RodaFonts.Text,
                    FontSize = RodaFonts.MediumSize,
                };
                disconnect.Click += (s, e) => { deck.DisconnectXtream(); DialogResult = false; };
                DockPanel.SetDock(disconnect, Dock.Left);
                buttons.Children.Add(disconnect);
            }
            var rightBtns = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            rightBtns.Children.Add(connect);
            rightBtns.Children.Add(cancel);
            buttons.Children.Add(rightBtns);
            stack.Children.Add(buttons);

            Content = stack;
            Loaded += (s, e) => { _server.Focus(); Keyboard.Focus(_server); };
        }
    }
}
#endif
