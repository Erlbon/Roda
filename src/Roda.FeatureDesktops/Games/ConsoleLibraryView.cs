// Roda addition (new file, 16 Dec 2026, roadmap 3ao: 2801A, 2803A, 2805C then B, step E2). Licensed under the Apache
// License 2.0.
// The console games' own library in the Games room, behind the "Steam · Consoles" switch (2805C), with a shelf per
// console (2805B). It looks and works as the Steam library does (2237B, 2240B): the picked game large with its line
// under it, one click selects, Play, a double click or Enter starts. With no games folder yet it asks for one (2801A).
// The games and their consoles come from Spoke-Otium (OtiumClient.cs); this view only shows them.

#if !RODAPE   // Spoke-Otium is not in RodaPE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Roda.Common;
using Roda.Common.Localization;
using static Roda.FeatureDesktops.FeatureBar;

namespace Roda.FeatureDesktops.Games
{
    /// <summary>What the console library asks the host to do with a game.</summary>
    public enum ConsoleAction
    {
        Play,
        OpenFolder,
        /// <summary>3671A: pick the program that starts a DOS game.</summary>
        ChooseProgram,
        /// <summary>3673A: run a DOS game's own setup.</summary>
        RunSetup,
        /// <summary>3672A: switch a DOS game between General MIDI and MT-32 music.</summary>
        SwitchMusic,
    }

    /// <summary>How a console's games can be started on this PC, for the game's line.</summary>
    public sealed class StarterState
    {
        /// <summary>The program that starts them ("ares", "Dolphin"); null when the console is not known.</summary>
        public string Name { get; init; }

        /// <summary>True when that program is on the PC.</summary>
        public bool Found { get; init; }

        /// <summary>The part on the Spokes page that brings the program (ares), for "Get ..." when it is not there.</summary>
        public string PartId { get; init; }

        /// <summary>The emulator's id, for "Point at ..." when it was not found.</summary>
        public string EmulatorId { get; init; }
    }

    public sealed class ConsoleLibraryView : Grid
    {
        internal static readonly Brush Back = Frozen(Color.FromRgb(0x12, 0x17, 0x1F));
        internal static readonly Brush Panel = Frozen(Color.FromRgb(0x1E, 0x25, 0x35));
        internal static readonly Brush Line = Frozen(Color.FromRgb(0x31, 0x3B, 0x4F));
        internal static readonly Brush Text = Frozen(Color.FromRgb(0xD8, 0xDD, 0xE6));
        internal static readonly Brush Dim = Frozen(Color.FromRgb(0xAB, 0xB5, 0xC5));
        internal static readonly Brush Accent = Frozen(Color.FromRgb(0xE8, 0xA3, 0x3D));

        private const double TileWidth = 132, TileHeight = 184;   // box pictures stand about 5 by 7

        private readonly Grid _hero = new Grid { ClipToBounds = true };
        private readonly StackPanel _line = new StackPanel { Margin = new Thickness(28, 14, 28, 14) };
        private readonly Border _lineBorder;
        private readonly StackPanel _shelves = new StackPanel { Margin = new Thickness(20, 6, 20, 18) };
        private readonly ScrollViewer _shelvesScroll;
        private readonly Grid _content = new Grid();
        private readonly Grid _poster = new Grid();
        private readonly Grid _emptyPoster = new Grid();
        private readonly StackPanel _emptyPanel = new StackPanel();
        private readonly Dictionary<string, ImageSource> _images = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private readonly List<(GameSystem System, List<GameEntry> Games)> _groups = new List<(GameSystem, List<GameEntry>)>();

        private List<GameEntry> _games = new List<GameEntry>();
        private ConsoleScan _scan = ConsoleScan.None;
        private LibraryArea _area = LibraryArea.Consoles;
        private string _selected;
        private GameMusicView _player;
        private string _playerFor;   // the game whose player is open in the big space (4224A)
        private bool? _covers;
        private IReadOnlyList<string> _folders = Array.Empty<string>();
        private bool _scanning;

        /// <summary>A game's action was asked for.</summary>
        public event Action<GameEntry, ConsoleAction> ActionAsked;

        /// <summary>The person named the console of a game Roda could not tell.</summary>
        public event Action<GameEntry, GameSystem> ConsoleNamed;

        /// <summary>Choose a games folder (2801A), from the empty library and the Games menu.</summary>
        public event Action FolderAsked;

        /// <summary>The answer about covers: fetch them (true) or not (false).</summary>
        public event Action<bool> CoversAnswered;

        /// <summary>Point at an emulator Roda did not find: its id.</summary>
        public event Action<string> EmulatorAsked;

        /// <summary>Get a part from the Spokes page (ares): its id.</summary>
        public event Action<string> PartAsked;

        /// <summary>How a console's games are started on this PC.</summary>
        public Func<GameSystem, StarterState> Starter { get; set; } = s => new StarterState();

        /// <summary>3981A: how many minutes Roda has seen a game run.</summary>
        public Func<GameEntry, int> PlayMinutes { get; set; } = g => 0;

        /// <summary>3672A: a DOS game's music, true for MT-32; null when there are no MT-32 ROMs, and no choice is shown.</summary>
        public Func<GameEntry, bool?> DosMt32 { get; set; } = g => null;

        /// <summary>4224A: a ScummVM game's music, for the player in the big space.</summary>
        public GameMusicSource Music { get; set; }

        public ConsoleLibraryView()
        {
            SetResourceReference(BackgroundProperty, "RodaBarBack");
            _content.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            _content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(_hero, 0);
            _lineBorder = new Border { BorderThickness = new Thickness(0, 1, 0, 1), Child = _line };
            _lineBorder.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            _lineBorder.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            Grid.SetRow(_lineBorder, 1);
            _shelvesScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = _shelves,
                Focusable = false,
            };
            Grid.SetRow(_shelvesScroll, 2);
            _content.Children.Add(_hero);
            _content.Children.Add(_lineBorder);
            _content.Children.Add(_shelvesScroll);
            Children.Add(_content);

            FeaturePoster.Band(_poster, FeatureKinds.Games);
            FeaturePoster.Fill(_emptyPoster, FeatureKinds.Games).Children.Add(_emptyPanel);
            Children.Add(_emptyPoster);
            Focusable = true;
            PreviewKeyDown += OnKey;
        }

        /// <summary>Shows the games, grouped by console in shelf order; the games Roda could not place come last. The
        /// selection stays on the same game where it can.</summary>
        public void SetGames(ConsoleScan scan, IReadOnlyList<string> folders, bool? covers, bool scanning)
        {
            _scan = scan;
            _folders = folders ?? Array.Empty<string>();
            _covers = covers;
            _scanning = scanning;
            ShowGames();
        }

        /// <summary>The part of the console library this view shows (3704A): ScummVM's games, DOS games, or the rest (the
        /// consoles, and the games Roda could not place).</summary>
        public LibraryArea Area
        {
            get => _area;
            set { _area = value; ShowGames(); }
        }

        private void ShowGames()
        {
            _games = _scan.Games.Where(g => _area == LibraryArea.ScummVm ? g.IsScummVm : _area == LibraryArea.Dos ? g.Dos != null : !g.IsScummVm && g.Dos == null).ToList();
            _groups.Clear();
            foreach (var group in _games.GroupBy(g => g.System))
                _groups.Add((group.Key, group.ToList()));
            _groups.Sort((a, b) => Order(a.System).CompareTo(Order(b.System)));
            if (_games.All(g => g.Path != _selected)) _selected = null;

            bool empty = _games.Count == 0;
            _emptyPoster.Visibility = empty ? Visibility.Visible : Visibility.Collapsed;
            _content.Visibility = empty ? Visibility.Collapsed : Visibility.Visible;
            if (empty) DrawEmpty();
            else Redraw();
        }

        private int Order(GameSystem s)
        {
            if (s == null) return int.MaxValue;
            for (int i = 0; i < _scan.Systems.Count; i++) if (_scan.Systems[i] == s) return i;
            return int.MaxValue - 1;
        }

        /// <summary>Forgets the pictures, so a cover fetched since is read.</summary>
        public void ForgetPictures() => _images.Clear();

        private GameEntry Selected => _games.FirstOrDefault(g => g.Path == _selected);

        private void Select(GameEntry g, bool scrollTo)
        {
            if (g == null) return;
            _selected = g.Path;
            Redraw();
            if (scrollTo && _tiles.TryGetValue(g.Path, out FrameworkElement tile)) tile.BringIntoView();
        }

        private readonly Dictionary<string, FrameworkElement> _tiles = new Dictionary<string, FrameworkElement>(StringComparer.OrdinalIgnoreCase);

        private void Redraw()
        {
            GameEntry sel = Selected;
            bool start = sel == null;
            _content.RowDefinitions[0].Height = new GridLength(start ? FeaturePoster.Share : 1, GridUnitType.Star);
            // a picked game leaves room for one shelf, and for the covers question above it while that is asked
            _content.RowDefinitions[2].Height = start ? new GridLength(1 - FeaturePoster.Share, GridUnitType.Star)
                : new GridLength(TileHeight + 76 + (AskingCovers ? CoversQuestionHeight : 0));
            DrawHero(sel);
            DrawLine(sel);
            DrawShelves(sel);
        }

        #region The empty library (2801A)

        private void DrawEmpty()
        {
            _emptyPanel.Children.Clear();
            string text = _scanning ? "Looking for console games..."
                : _folders.Count == 0 ? "Console games live in a folder of your choice. Roda looks through it and puts each game on its console's shelf."
                : string.Format(CultureInfo.InvariantCulture,
                    _area == LibraryArea.ScummVm ? "No ScummVM games were found in {0}." : _area == LibraryArea.Dos ? "No DOS games were found in {0}." : "No console games were found in {0}.",
                    string.Join(", ", _folders));
            _emptyPanel.Children.Add(new TextBlock { Text = text, Foreground = Text, FontSize = RodaFonts.LargeSize, TextWrapping = TextWrapping.Wrap, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left });
            if (!_scanning)
            {
                var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
                buttons.Children.Add(Flat(_folders.Count == 0 ? "Choose a games folder..." : "Add another folder...", true, true, () => FolderAsked?.Invoke()));
                _emptyPanel.Children.Add(buttons);
            }
            _emptyPanel.Children.Add(new TextBlock
            {
                Text = "Games for the NES, Super Nintendo, Nintendo 64, Game Boy, Mega Drive, PlayStation, Saturn and more start in ares. This is a separate program that Roda downloads when you say yes. Games for newer consoles start in their own emulator when it is on this PC: Dolphin, PCSX2, PPSSPP, RPCS3, Cemu and others.",
                Foreground = Dim,
                TextWrapping = TextWrapping.Wrap,
                MaxWidth = 900,
                HorizontalAlignment = HorizontalAlignment.Left,
                Margin = new Thickness(0, 18, 0, 0),
            });
        }

        #endregion

        #region The picked game

        private void DrawHero(GameEntry g)
        {
            _hero.Children.Clear();
            _hero.Background = Back;
            if (g == null)
            {
                _hero.Children.Add(_poster);
                return;
            }
            _hero.SetResourceReference(BackgroundProperty, "RodaBarRise");
            if (_playerFor == g.Path)
            {
                _hero.Children.Add(_player);
                _player.ShowPlaying();   // a missing part may have come
                return;
            }
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(36, 24, 36, 26) };
            ImageSource cover = GameLibraryWindow.LoadPicture(_images, g.Cover, 600);
            if (cover != null)
                row.Children.Add(new Image { Source = cover, MaxHeight = 420, MaxWidth = 420, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 28, 0) });
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            words.Children.Add(Ink(new TextBlock { Text = g.System?.Name ?? "Console not known", FontSize = RodaFonts.LargeSize, FontWeight = FontWeights.SemiBold }, "RodaBarAmber"));
            TextBlock name = Ink(new TextBlock { Text = g.Name, FontSize = RodaFonts.LargeTitleSize, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, MaxWidth = 900 }, "RodaBarText");
            AutoTranslate.SetKeep(name, true);
            words.Children.Add(name);
            row.Children.Add(words);
            _hero.Children.Add(row);
        }

        private void DrawLine(GameEntry g)
        {
            _line.Children.Clear();
            _lineBorder.Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            if (g == null) return;
            TextBlock name = Ink(new TextBlock { Text = g.Name, FontSize = RodaFonts.MediumTitleSize, FontWeight = FontWeights.SemiBold }, "RodaBarText");
            AutoTranslate.SetKeep(name, true);
            _line.Children.Add(name);
            // each fact its own run, so Roda's translation (AutoTranslate) finds every one of them in texts.json
            TextBlock facts = Ink(new TextBlock { Margin = new Thickness(0, 2, 0, 8) }, "RodaBarMuted");
            List<string> parts = FactParts(g, PlayMinutes(g));
            for (int i = 0; i < parts.Count; i++)
            {
                if (i > 0) facts.Inlines.Add(new System.Windows.Documents.Run(" · "));
                facts.Inlines.Add(new System.Windows.Documents.Run(parts[i]));
            }
            _line.Children.Add(facts);

            StarterState starter = g.System == null ? new StarterState() : Starter(g.System);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(Flat("Play", true, g.System != null && starter.Found, () => ActionAsked?.Invoke(g, ConsoleAction.Play)));
            if (g.System == null) buttons.Children.Add(ConsoleMenuButton(g));
            else if (!starter.Found && starter.PartId != null)
                buttons.Children.Add(Flat(string.Format(CultureInfo.InvariantCulture, "Get {0}...", starter.Name), true, true, () => PartAsked?.Invoke(starter.PartId)));
            else if (!starter.Found && starter.EmulatorId != null)
                buttons.Children.Add(Flat(string.Format(CultureInfo.InvariantCulture, "Point at {0}...", starter.Name), false, true, () => EmulatorAsked?.Invoke(starter.EmulatorId)));
            if (g.HasSounds) buttons.Children.Add(Flat("Music", _playerFor == g.Path, true, () => ToggleMusic(g)));
            buttons.Children.Add(Flat("Open its folder", false, true, () => ActionAsked?.Invoke(g, ConsoleAction.OpenFolder)));
            foreach (var (header, action, isChecked) in DosLines(g))
                buttons.Children.Add(Flat(isChecked == null ? header : isChecked.Value ? "Music: MT-32" : "Music: General MIDI", false, starter.Found, () => ActionAsked?.Invoke(g, action)));
            _line.Children.Add(buttons);

            string note = g.System == null ? "Roda cannot tell which console this game is for. Say which, and Roda remembers it."
                : !starter.Found && starter.PartId != null ? string.Format(CultureInfo.InvariantCulture, "{0} games start in {1}, a separate program. Get it, and Roda downloads it from its makers' releases.", g.System.Name, starter.Name)
                : !starter.Found && starter.Name != null ? string.Format(CultureInfo.InvariantCulture, "{0} games start in {1}, which is not on this PC. Install it, or point at it if it is somewhere Roda did not look.", g.System.Name, starter.Name)
                : null;
            if (note != null) _line.Children.Add(Ink(new TextBlock { Text = note, Margin = new Thickness(0, 8, 0, 0), TextWrapping = TextWrapping.Wrap }, "RodaBarAmber"));
        }

        private void ToggleMusic(GameEntry g)
        {
            bool open = _playerFor != g.Path;
            _playerFor = open ? g.Path : null;
            _player = open ? new GameMusicView(Music, g) : null;
            Redraw();
        }

        /// <summary>"NES · Last played 27 Apr 2026 · 512 KB · Started with ares".</summary>
        public static List<string> FactParts(GameEntry g, int playedMinutes = 0)
        {
            var parts = new List<string>();
            parts.Add(g.LastPlayed == null ? "Never played"
                : string.Format(CultureInfo.InvariantCulture, "Last played {0}", g.LastPlayed.Value.ToLocalTime().ToString("d MMM yyyy", CultureInfo.InvariantCulture)));
            if (playedMinutes > 0) parts.Add(GameText.Playtime(playedMinutes));
            string size = Size(g.Size);
            if (size != null) parts.Add(size);
            return parts;
        }

        /// <summary>"512 KB", "24.5 MB", "4.3 GB": a cartridge is small.</summary>
        public static string Size(long bytes) =>
            bytes <= 0 ? null
            : bytes < 1048576 ? string.Format(CultureInfo.InvariantCulture, "{0} KB", Math.Max(1, bytes / 1024))
            : bytes < 1073741824 ? string.Format(CultureInfo.InvariantCulture, "{0} MB", (bytes / 1048576.0).ToString("0.#", CultureInfo.InvariantCulture))
            : string.Format(CultureInfo.InvariantCulture, "{0} GB", (bytes / 1073741824.0).ToString("0.0", CultureInfo.InvariantCulture));

        private Button ConsoleMenuButton(GameEntry g)
        {
            Button b = Flat("Which console?", false, true, null);
            b.Click += (s, e) =>
            {
                ContextMenu m = ConsoleMenu(g);
                m.PlacementTarget = b;
                m.IsOpen = true;
            };
            return b;
        }

        /// <summary>The consoles a file can be named as; never ScummVM, whose games only its own detection names (3340A).</summary>
        private IEnumerable<GameSystem> NameableSystems => _scan.Systems.Where(s => s.Nameable);

        /// <summary>A DOS game's own lines (3671A-3673A): its program, its setup, its music. Empty for any other game.</summary>
        private List<(string Header, ConsoleAction Action, bool? Checked)> DosLines(GameEntry g)
        {
            var lines = new List<(string, ConsoleAction, bool?)>();
            if (g.Dos == null) return lines;
            if (g.Dos.Floppy == null) lines.Add(("Choose program...", ConsoleAction.ChooseProgram, null));
            if (g.Dos.Setups.Count > 0) lines.Add(("Run setup", ConsoleAction.RunSetup, null));
            if (DosMt32(g) is bool mt32) lines.Add(("MT-32 music", ConsoleAction.SwitchMusic, mt32));
            return lines;
        }

        private ContextMenu ConsoleMenu(GameEntry g)
        {
            var m = new ContextMenu();
            foreach (GameSystem s in NameableSystems)
            {
                var item = new MenuItem { Header = s.Name };
                GameSystem captured = s;
                item.Click += (o, e) => ConsoleNamed?.Invoke(g, captured);
                m.Items.Add(item);
            }
            return m;
        }

        #endregion

        #region The shelves (2805B)

        private void DrawShelves(GameEntry sel)
        {
            _shelves.Children.Clear();
            _tiles.Clear();
            if (AskingCovers) _shelves.Children.Add(CoversQuestion());
            foreach (var (system, games) in _groups)
            {
                TextBlock heading = Ink(Shelves.Heading(system?.Name ?? "Not sorted yet", games.Count), "RodaBarText");
                heading.Inlines.LastInline.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "RodaBarMuted");
                _shelves.Children.Add(heading);
                _shelves.Children.Add(Shelves.Row(games.Select(g => Tile(g, g == sel))));
            }
        }

        private bool AskingCovers => _covers == null && _games.Any(g => g.System?.Covers == true);

        private const double CoversQuestionHeight = 60;

        private UIElement CoversQuestion()
        {
            var panel = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(4, 8, 0, 4) };
            panel.Children.Add(Ink(new TextBlock
            {
                Text = "Covers: Roda can download each game's box picture from libretro's collection on the internet.",
                VerticalAlignment = VerticalAlignment.Center,
                Margin = new Thickness(0, 0, 14, 0),
            }, "RodaBarText"));
            panel.Children.Add(Flat("Download covers", true, true, () => CoversAnswered?.Invoke(true)));
            panel.Children.Add(Flat("Not now", false, true, () => CoversAnswered?.Invoke(false)));
            var coversBox = new DecoBorder { BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4), Padding = new Thickness(10, 6, 10, 6), Child = panel };
            coversBox.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            coversBox.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return coversBox;
        }

        /// <summary>The surfaces follow the theme, so the words on them do too. The page without games keeps the light words:
        /// it stands on the poster, which is dark in every theme.</summary>
        private static TextBlock Ink(TextBlock words, string brush)
        {
            words.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return words;
        }

        private FrameworkElement Tile(GameEntry g, bool isSel)
        {
            ImageSource pic = GameLibraryWindow.LoadPicture(_images, g.Cover, 300);
            UIElement inner;
            if (pic != null) inner = new Image { Source = pic, Stretch = Stretch.UniformToFill };
            else
            {
                // a drawn card with the name and the console, as for a Steam game without a picture (2248A)
                var words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10, 0, 10, 10) };
                words.Children.Add(Ink(new TextBlock { Text = g.System?.Name ?? "?", FontSize = RodaFonts.SmallSize }, "RodaBarMuted"));
                TextBlock name = Ink(new TextBlock { Text = g.Name, FontWeight = FontWeights.SemiBold, FontSize = RodaFonts.LargeSize, TextWrapping = TextWrapping.Wrap }, "RodaBarText");
                AutoTranslate.SetKeep(name, true);
                words.Children.Add(name);
                var card = new Border { Child = words };
                card.SetResourceReference(Border.BackgroundProperty, "RodaBarActive");
                inner = card;
            }
            var tile = new DecoBorder
            {
                Width = TileWidth,
                Height = TileHeight,
                Margin = new Thickness(4),
                CornerRadius = new CornerRadius(4),
                BorderThickness = new Thickness(isSel ? 2 : 1),
                ClipContent = true,
                Child = inner,
                Cursor = Cursors.Hand,
            };
            tile.SetResourceReference(Border.BorderBrushProperty, isSel ? "RodaBarAmber" : "RodaBarLine");
            tile.SetBinding(ToolTipProperty, new Binding { Source = g.Name });
            tile.MouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount >= 2 && g.System != null) ActionAsked?.Invoke(g, ConsoleAction.Play);   // 2240B
                else Select(g, false);
                e.Handled = true;
            };
            tile.ContextMenu = MenuFor(g);
            AccessibleNames.Say(tile, g.Name);
            _tiles[g.Path] = tile;
            return tile;
        }

        private ContextMenu MenuFor(GameEntry g)
        {
            var m = new ContextMenu();
            var play = new MenuItem { Header = "Play", IsEnabled = g.System != null };
            play.Click += (s, e) => ActionAsked?.Invoke(g, ConsoleAction.Play);
            m.Items.Add(play);
            var folder = new MenuItem { Header = "Open its folder" };
            folder.Click += (s, e) => ActionAsked?.Invoke(g, ConsoleAction.OpenFolder);
            m.Items.Add(folder);
            foreach (var (header, action, isChecked) in DosLines(g))
            {
                var item = new MenuItem { Header = header, IsCheckable = isChecked != null, IsChecked = isChecked == true };
                if (item.IsCheckable) item.OnTick(() => ActionAsked?.Invoke(g, action));
                else item.Click += (s, e) => ActionAsked?.Invoke(g, action);
                m.Items.Add(item);
            }
            if (g.Dos != null)
            {
                m.Opened += (s, e) => Select(g, false);
                return m;
            }
            var console = new MenuItem { Header = g.System == null ? "Which console?" : "Another console" };
            foreach (GameSystem s in NameableSystems)
            {
                var item = new MenuItem { Header = s.Name, IsChecked = s == g.System };
                GameSystem captured = s;
                item.Click += (o, e) => ConsoleNamed?.Invoke(g, captured);
                console.Items.Add(item);
            }
            m.Items.Add(console);
            m.Opened += (s, e) => Select(g, false);
            return m;
        }

        #endregion

        #region Keys (2240B)

        private void OnKey(object sender, KeyEventArgs e)
        {
            if (_hero.IsKeyboardFocusWithin) return;   // the player's own keys, and a track's new name
            if (HandleKey(e.Key)) e.Handled = true;
        }

        /// <summary>A key, or a pad's press as the key it stands for (3330A). True when it did something.</summary>
        public bool HandleKey(Key key)
        {
            if (_games.Count == 0) return false;
            GameEntry sel = Selected;
            if (sel != null && key == Key.Enter)
            {
                if (sel.System == null) return false;
                ActionAsked?.Invoke(sel, ConsoleAction.Play);
                return true;
            }
            if (!Shelves.TryStep(_groups.Select(x => x.Games).ToList(), sel, key, out GameEntry next)) return false;
            Select(next, true);
            return true;
        }

        #endregion

        internal static Button Flat(string text, bool hot, bool enabled, Action click)
        {
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(14, 5, 14, 5),
                Margin = new Thickness(0, 0, 8, 0),
                IsEnabled = enabled,
                Focusable = false,
            };
            b.SetResourceReference(StyleProperty, hot ? "RodaButtonHot" : "RodaButton");
            if (click != null) b.Click += (s, e) => click();
            return b;
        }
    }

    /// <summary>The shelves both libraries with shelves draw and walk (2805B, 3952B).</summary>
    internal static class Shelves
    {
        public static TextBlock Heading(string name, int count)
        {
            var heading = new TextBlock { Foreground = ConsoleLibraryView.Text, FontSize = RodaFonts.LargeSize, FontWeight = FontWeights.SemiBold, Margin = new Thickness(4, 12, 0, 4) };
            heading.Inlines.Add(new System.Windows.Documents.Run(name));
            heading.Inlines.Add(new System.Windows.Documents.Run("  " + count.ToString(CultureInfo.InvariantCulture)) { Foreground = ConsoleLibraryView.Dim, FontWeight = FontWeights.Normal });
            return heading;
        }

        public static ScrollViewer Row(IEnumerable<UIElement> tiles)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (UIElement tile in tiles) row.Children.Add(tile);
            var shelf = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = row,
                Focusable = false,
            };
            // a ScrollViewer keeps the wheel even when it cannot scroll that way, so it is passed on to the library
            shelf.PreviewMouseWheel += (s, e) =>
            {
                e.Handled = true;
                ((UIElement)shelf.Parent).RaiseEvent(new MouseWheelEventArgs(e.MouseDevice, e.Timestamp, e.Delta) { RoutedEvent = UIElement.MouseWheelEvent });
            };
            return shelf;
        }

        /// <summary>Where a key moves the pick on these shelves (2240B). With nothing picked a key picks the first game
        /// (End the last). False when the key moves nothing.</summary>
        public static bool TryStep<T>(List<List<T>> shelves, T picked, Key key, out T next) where T : class
        {
            next = null;
            if (picked == null)
            {
                if (key is Key.Left or Key.Right or Key.Up or Key.Down or Key.Home or Key.End or Key.Enter)
                    next = key == Key.End ? shelves[^1][^1] : shelves[0][0];
                return next != null;
            }
            int shelf = shelves.FindIndex(s => s.Contains(picked));
            int place = shelves[shelf].IndexOf(picked);
            T Near(int i) => shelves[i][Math.Min(place, shelves[i].Count - 1)];
            next = key switch
            {
                Key.Left => shelves[shelf][Math.Max(0, place - 1)],
                Key.Right => shelves[shelf][Math.Min(shelves[shelf].Count - 1, place + 1)],
                Key.Up when shelf > 0 => Near(shelf - 1),
                Key.Down when shelf < shelves.Count - 1 => Near(shelf + 1),
                Key.Home => shelves[0][0],
                Key.End => shelves[^1][^1],
                _ => null,
            };
            return next != null;
        }
    }
}
#endif
