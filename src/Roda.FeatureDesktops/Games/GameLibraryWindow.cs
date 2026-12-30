// Roda addition (new file, 7 Dec 2026, the games desktop 2237B, 2239A, 2240B, 2248A). Licensed under the Apache
// License 2.0.
// The library: Roda's own window filling the games screen between the bars, always under every other window, so a game
// covers it and it is there again when the game closes (2239A). The selected game's backdrop large with its logo, its
// line under it (last played, play time, size, Play and the rest), and the wide pictures in a row (2237B). One click
// selects, Play, a double click or Enter starts (2240B). Pictures only from Steam's own cache; a drawn card where there
// is none (2248A). Until a game is picked the Games poster is the startup screen over the games (the owner, 11 Dec 2026).

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using static Roda.FeatureDesktops.RoomBar;

namespace Roda.FeatureDesktops.Games
{
    /// <summary>What the library asks the host to do.</summary>
    public enum GameAction
    {
        Play,
        OpenFolder,
        StorePage,
        Properties,
        GamePage,
    }

    public sealed class GameLibraryWindow : Window
    {
        private static readonly Brush Back = Frozen(Color.FromRgb(0x0e, 0x14, 0x20));
        private static readonly Brush Panel = Frozen(Color.FromRgb(0x16, 0x21, 0x3a));
        private static readonly Brush Line = Frozen(Color.FromRgb(0x2c, 0x3d, 0x63));
        private static readonly Brush Text = Frozen(Color.FromRgb(0xdf, 0xe6, 0xf2));
        private static readonly Brush Dim = Frozen(Color.FromRgb(0x9f, 0xb0, 0xcc));
        private static readonly Brush Accent = Frozen(Color.FromRgb(0x6f, 0xb3, 0xff));

        private readonly Grid _hero = new Grid { ClipToBounds = true };
        private readonly StackPanel _line = new StackPanel { Margin = new Thickness(28, 14, 28, 14) };
        private readonly WrapPanel _row = new WrapPanel { Margin = new Thickness(24, 8, 24, 18) };
        private readonly ScrollViewer _rowScroll;
        private readonly TextBlock _empty = new TextBlock { Foreground = Text, FontSize = Roda.Common.RodaFonts.LargeSize, TextWrapping = TextWrapping.Wrap };
        private readonly StackPanel _emptyButtons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 14, 0, 0) };
        private readonly StackPanel _emptyPanel = new StackPanel();
        private readonly Grid _content;
        private readonly Border _lineBorder;
        private readonly Grid _poster = new Grid();        // the startup screen: until a game is picked
        private readonly Grid _emptyPoster = new Grid();   // the same with no games, over the whole screen
        private readonly Dictionary<string, ImageSource> _images = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);

        private List<SteamGame> _games = new List<SteamGame>();
        private uint _selected;
        private bool _selectedIsShortcut;
        private System.Drawing.Rectangle _place;

        /// <summary>A game's action was asked for (Play, folder, store page, properties).</summary>
        public event Action<SteamGame, GameAction> ActionAsked;

        /// <summary>Open Steam (false) or Steam's store (true), from the empty library's buttons.</summary>
        public event Action<bool> SteamAsked;

        /// <summary>The library came to the front (a click on it): the bars come back (2245B).</summary>
        public event Action<GameLibraryWindow> CameForward;

        public FeatureDesktop Desktop { get; }

#if !RODAPE   // console games are a desktop-build part (Spoke-Otium is not in RodaPE)
        /// <summary>The console games' library (2805C), shown instead of Steam's on every tab but Steam (3704A).</summary>
        public ConsoleLibraryView Consoles { get; } = new ConsoleLibraryView();

        /// <summary>The web games' library, every package on one tab.</summary>
        public WebGamesView WebGames { get; } = new WebGamesView();

        /// <summary>The switch was turned to a tab (3704A: each tab its own library).</summary>
        public event Action<LibraryArea> LibraryChosen;

        private static readonly (LibraryArea Area, string Name)[] Areas =
        {
            (LibraryArea.Steam, "Steam"), (LibraryArea.Epic, "Epic"), (LibraryArea.Gog, "GOG"),
            (LibraryArea.Consoles, "Consoles"), (LibraryArea.ScummVm, "ScummVM"), (LibraryArea.Dos, "DOS"),
            (LibraryArea.WebGames, "Web Games"),
        };

        /// <summary>4400A: whose work the tab leans on.</summary>
        private static string CreditOf(LibraryArea area) => area switch
        {
            LibraryArea.Consoles => "ares",
            LibraryArea.ScummVm => "ScummVM, GeneralUser GS",
            LibraryArea.Dos => "DOSBox Staging",
            LibraryArea.WebGames => "LittleJS, Puzzles",
            _ => null,
        };

        private readonly Border _credit = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(20, 5, 20, 6) };
        private readonly List<Button> _areaButtons = new List<Button>();
        private LibraryArea _area = LibraryArea.Steam;
        private (IReadOnlyList<SteamGame> Games, string Empty, bool Found)? _steamList;
        private readonly Dictionary<LibraryArea, (IReadOnlyList<SteamGame> Games, string Empty)> _storeLists = new Dictionary<LibraryArea, (IReadOnlyList<SteamGame>, string)>();

        /// <summary>The tabs that show the console view; Steam, Epic and GOG show the Steam-style list, Web Games its own.</summary>
        private bool ShowingConsoles => _area is LibraryArea.Consoles or LibraryArea.ScummVm or LibraryArea.Dos;

        /// <summary>3983A: the games of another store (Epic or GOG), shown on that store's tab.</summary>
        public void SetStoreGames(LibraryArea area, IReadOnlyList<SteamGame> games, string emptyText)
        {
            _storeLists[area] = (games, emptyText);
            if (_area == area) ShowList(games, emptyText, false);
        }

        /// <summary>Shows one tab's library and lights its side of the switch.</summary>
        public void ShowArea(LibraryArea area)
        {
            _area = area;
            _credit.Child = CreditOf(area) is { } credit ? new CreditLine { Credit = credit } : null;
            _credit.Visibility = _credit.Child == null ? Visibility.Collapsed : Visibility.Visible;
            Consoles.Visibility = ShowingConsoles ? Visibility.Visible : Visibility.Collapsed;
            if (ShowingConsoles) Consoles.Area = area;
            WebGames.Visibility = area == LibraryArea.WebGames ? Visibility.Visible : Visibility.Collapsed;
            for (int i = 0; i < Areas.Length; i++) _areaButtons[i].Tag = Areas[i].Area == area ? "sel" : null;
            if (ShowingConsoles) Consoles.Focus();
            else if (area == LibraryArea.WebGames) WebGames.Focus();
            else if (area == LibraryArea.Steam) { if (_steamList != null) ShowList(_steamList.Value.Games, _steamList.Value.Empty, _steamList.Value.Found); }
            else if (_storeLists.TryGetValue(area, out var store)) ShowList(store.Games, store.Empty, false);
            else ShowList(null, "", false);
        }

        private UIElement Switch()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var (area, name) in Areas)
            {
                var b = new Button { Content = name };
                _areaButtons.Add(b);
                b.SetResourceReference(StyleProperty, "RodaSegment");
                b.Padding = new Thickness(14, 4, 14, 4);
                b.Focusable = false;
                b.Click += (s, e) =>
                {
                    ShowArea(area);
                    LibraryChosen?.Invoke(area);
                };
                row.Children.Add(b);
            }
            ShowArea(LibraryArea.Steam);
            var frame = new Border
            {
                Child = row,
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(5),
                Padding = new Thickness(2),
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Top,
                Margin = new Thickness(0, 16, 20, 0),
            };
            // the buttons' text is the theme's, so what is behind it is the theme's too
            frame.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            frame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return frame;
        }
#endif

        /// <summary>3703A: a game that is running has a tab, with its own window in it; the "Library" tab is this window's
        /// own content.</summary>
        public Tabs.TabHost Tabs { get; } = new Tabs.TabHost("Library");

        public GameLibraryWindow(FeatureDesktop desktop)
        {
            Desktop = desktop;
            Title = "Roda Games library";
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Background = Back;
            Foreground = Text;
            FontSize = Roda.Common.RodaFonts.MediumSize;
            Focusable = true;

            var root = new Grid();
            root.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            root.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetRow(_hero, 0);
            _lineBorder = new Border { Background = Panel, BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 1), Child = _line };
            Grid.SetRow(_lineBorder, 1);
            _rowScroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
                VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
                Content = _row,
                Focusable = false,
            };
            Grid.SetRow(_rowScroll, 2);
            root.Children.Add(_hero);
            root.Children.Add(_lineBorder);
            root.Children.Add(_rowScroll);
            _content = root;

            var outer = new Grid();
            outer.Children.Add(root);
            // with no games: the reason, and while Steam is on the PC, Open Steam and Steam Store to install some
            _emptyButtons.Children.Add(SteamButton("Open Steam", true, false));
            _emptyButtons.Children.Add(SteamButton("Steam Store", false, true));
            _emptyPanel.Children.Add(_empty);
            _emptyPanel.Children.Add(_emptyButtons);
            FeaturePoster.Band(_poster, FeatureKinds.Games);
            FeaturePoster.Fill(_emptyPoster, FeatureKinds.Games).Children.Add(_emptyPanel);   // under the name
            outer.Children.Add(_emptyPoster);
#if !RODAPE
            // 2805C: console games have a library of their own beside Steam's, behind a switch in the upper right corner
            Consoles.Visibility = Visibility.Collapsed;
            outer.Children.Add(Consoles);
            WebGames.Visibility = Visibility.Collapsed;
            outer.Children.Add(WebGames);
            outer.Children.Add(Switch());
            outer.RowDefinitions.Add(new RowDefinition());
            outer.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _credit.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            _credit.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            Grid.SetRow(_credit, 1);
            Grid.SetRowSpan(Tabs, 2);
            outer.Children.Add(_credit);
#endif
            outer.Children.Add(Tabs);   // 3703A: on top of the library; its strip shows only while a game has a tab
            Content = outer;

            PreviewKeyDown += OnKey;
            Activated += (s, e) => CameForward?.Invoke(this);
            SourceInitialized += (s, e) =>
            {
                HwndSource.FromHwnd(new WindowInteropHelper(this).Handle)?.AddHook(WndProc);
                Place(_place);
                var newOnTop = new NewWindowsOnTop(StayAtBottom);
                Closed += (_, _) => newOnTop.Dispose();
            };
        }

        /// <summary>Moves only when out of place: each move is itself a change of order, which calls this again.</summary>
        internal void StayAtBottom()
        {
            if (!InRoom && AboveDesktop(new WindowInteropHelper(this).Handle) != IntPtr.Zero) Place(_place);
        }

        #region Place and z-order (2239A)

        /// <summary>The library of a room in a window: the host keeps it over that window, not just above the desktop.</summary>
        public bool InRoom { get; set; }

        /// <summary>Fills this rectangle (screen pixels: the screen's area between the bars).</summary>
        public void Place(System.Drawing.Rectangle r)
        {
            _place = r;
            IntPtr hwnd = new WindowInteropHelper(this).Handle;
            if (hwnd == IntPtr.Zero || r.Width <= 0) return;
            SetWindowPos(hwnd, AboveDesktop(hwnd), r.Left, r.Top, r.Width, r.Height, SWP_NOACTIVATE);
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct WINDOWPOS
        {
            public IntPtr hwnd, hwndInsertAfter;
            public int x, y, cx, cy;
            public uint flags;
        }

        private const int WM_WINDOWPOSCHANGING = 0x0046;
        private const uint SWP_NOZORDER = 0x0004, SWP_NOACTIVATE = 0x0010;
        private static readonly IntPtr HWND_BOTTOM = new IntPtr(1);

        [DllImport("user32.dll")] private static extern IntPtr GetWindow(IntPtr hwnd, uint cmd);
        [DllImport("user32.dll")] private static extern bool SetWindowPos(IntPtr hwnd, IntPtr after, int x, int y, int cx, int cy, uint flags);

        /// <summary>The window to put the library under so that it sits just above the desktop: the window directly
        /// above the shell's desktop window. Under the desktop itself (HWND_BOTTOM) it would be hidden by it. Zero when it
        /// is there already.</summary>
        private static IntPtr AboveDesktop(IntPtr self)
        {
            IntPtr shell = Roda.Interop.TheDesktop.Window;
            if (shell == IntPtr.Zero) return Neighbour(self, self, 2 /* GW_HWNDNEXT */) == IntPtr.Zero ? IntPtr.Zero : HWND_BOTTOM;
            IntPtr prev = Neighbour(shell, self, 3 /* GW_HWNDPREV */);
            return prev == IntPtr.Zero || prev == self ? IntPtr.Zero : prev;
        }

        /// <summary>The next window that way, stepping over the hidden owner WPF gives a window without a taskbar button: the
        /// owner always lies right under the library, so the library itself is never next to the desktop.</summary>
        private static IntPtr Neighbour(IntPtr of, IntPtr self, uint way)
        {
            IntPtr next = GetWindow(of, way);
            return next != IntPtr.Zero && next == GetWindow(self, 4 /* GW_OWNER */) ? GetWindow(next, way) : next;
        }

        /// <summary>Every change of place in the z-order is turned into "just above the desktop", so the library never
        /// comes over a game or another window, also when it is clicked.</summary>
        private IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == WM_WINDOWPOSCHANGING && lParam != IntPtr.Zero)
            {
                var pos = Marshal.PtrToStructure<WINDOWPOS>(lParam);
                if (!InRoom && (pos.flags & SWP_NOZORDER) == 0)
                {
                    IntPtr after = AboveDesktop(hwnd);
                    if (after == IntPtr.Zero) pos.flags |= SWP_NOZORDER;
                    else pos.hwndInsertAfter = after;
                    Marshal.StructureToPtr(pos, lParam, false);
                }
            }
            return IntPtr.Zero;
        }

        #endregion

        #region Showing the games

        /// <summary>Shows the games in this order, none picked to start with (the startup poster); the selection stays on the same game where it can. With none, the
        /// empty text, and Open Steam and Steam Store while Steam is on the PC.</summary>
        public void SetGames(IReadOnlyList<SteamGame> games, string emptyText, bool steamFound)
        {
#if !RODAPE
            _steamList = (games, emptyText, steamFound);
            if (_area != LibraryArea.Steam) return;   // another tab shows; Steam's list is drawn when its tab comes back
#endif
            ShowList(games, emptyText, steamFound);
        }

        private void ShowList(IReadOnlyList<SteamGame> games, string emptyText, bool steamFound)
        {
            _games = games?.ToList() ?? new List<SteamGame>();
            _empty.Text = _games.Count == 0 ? emptyText : "";
            _emptyPoster.Visibility = _games.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _emptyButtons.Visibility = steamFound ? Visibility.Visible : Visibility.Collapsed;
            _content.Visibility = _games.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (_games.Count == 0) return;
            Redraw();
        }

        private SteamGame Selected => _games.FirstOrDefault(g => g.AppId == _selected && g.IsShortcut == _selectedIsShortcut);

        private void Select(SteamGame g, bool scrollTo)
        {
            if (g == null) return;
            _selected = g.AppId;
            _selectedIsShortcut = g.IsShortcut;
            Redraw();
            if (scrollTo)
            {
                int i = _games.IndexOf(g);
                if (i >= 0 && i < _row.Children.Count && _row.Children[i] is FrameworkElement fe) fe.BringIntoView();
            }
        }

        private void Redraw()
        {
            SteamGame sel = Selected;
            // the startup poster takes its share of the screen and the games the rest, on as many rows as they need; a
            // picked game's picture takes what its line and the one row of games leave
            bool start = sel == null;
            _content.RowDefinitions[0].Height = new GridLength(start ? FeaturePoster.Share : 1, GridUnitType.Star);
            _content.RowDefinitions[2].Height = start ? new GridLength(1 - FeaturePoster.Share, GridUnitType.Star) : GridLength.Auto;
            _rowScroll.HorizontalScrollBarVisibility = start ? ScrollBarVisibility.Disabled : ScrollBarVisibility.Auto;
            _rowScroll.VerticalScrollBarVisibility = start ? ScrollBarVisibility.Auto : ScrollBarVisibility.Disabled;
            DrawHero(sel);
            DrawLine(sel);
            DrawRow(sel);
        }

        private void DrawHero(SteamGame g)
        {
            _hero.Children.Clear();
            _hero.Background = Back;
            if (g == null)
            {
                _hero.Children.Add(_poster);
                return;
            }
            ImageSource hero = LoadPicture(_images, g.HeroPath, 1920);
            if (hero != null)
                _hero.Children.Add(new Image { Source = hero, Stretch = Stretch.UniformToFill, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center });
            else
                _hero.Background = new LinearGradientBrush(Color.FromRgb(0x2b, 0x3f, 0x66), Color.FromRgb(0x0e, 0x14, 0x20), 90);
            // a soft shade at the foot of the picture, so the logo stands out
            _hero.Children.Add(new Border
            {
                Background = new LinearGradientBrush(Color.FromArgb(0, 0, 0, 0), Color.FromArgb(0xa0, 0x0e, 0x14, 0x20), 90),
                VerticalAlignment = VerticalAlignment.Bottom,
                Height = 160,
            });
            ImageSource logo = LoadPicture(_images, g.LogoPath, 800);
            if (logo != null)
                _hero.Children.Add(new Image { Source = logo, MaxHeight = 140, MaxWidth = 520, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(36, 0, 0, 26) });
            else
            {
                var name = new TextBlock { Text = g.Name, FontSize = Roda.Common.RodaFonts.LargeTitleSize, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(36, 0, 0, 26) };
                AutoTranslate.SetKeep(name, true);
                _hero.Children.Add(name);
            }
        }

        /// <summary>4250B: the frames per second of a game's latest play, as its line says it; null for none.</summary>
        public Func<SteamGame, string> Frames { get; set; } = g => null;

        private void DrawLine(SteamGame g)
        {
            _line.Children.Clear();
            _lineBorder.Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            if (g == null) return;
            var name = new TextBlock { Text = g.Name, FontSize = Roda.Common.RodaFonts.MediumTitleSize, FontWeight = FontWeights.SemiBold, Foreground = Text };
            AutoTranslate.SetKeep(name, true);
            _line.Children.Add(name);
            // each fact its own run, so Roda's translation (AutoTranslate) finds every one of them in texts.json
            var facts = new TextBlock { Foreground = Dim, Margin = new Thickness(0, 2, 0, 8) };
            List<string> parts = FactParts(g);
            if (Frames(g) is { } frames) parts.Add(frames);
            for (int i = 0; i < parts.Count; i++)
            {
                if (i > 0) facts.Inlines.Add(new System.Windows.Documents.Run(" · "));
                facts.Inlines.Add(new System.Windows.Documents.Run(parts[i]));
            }
            _line.Children.Add(facts);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(MakeButton("Play", true, g, GameAction.Play, g.FullyInstalled));
            buttons.Children.Add(MakeButton("Open its folder", false, g, GameAction.OpenFolder, Directory.Exists(g.InstallPath ?? "")));
            if (!g.IsShortcut)
            {
                buttons.Children.Add(MakeButton("Game page", false, g, GameAction.GamePage, true));
                buttons.Children.Add(MakeButton("Store page", false, g, GameAction.StorePage, true));
                buttons.Children.Add(MakeButton("Properties in Steam", false, g, GameAction.Properties, true));
            }
            _line.Children.Add(buttons);
        }

        /// <summary>"Last played 27 Apr 2026 · 206 h played · 15.0 GB on C:"; with "Updating 41%" while Steam works on it.</summary>
        public static string Facts(SteamGame g) => string.Join(" · ", FactParts(g));

        /// <summary>The facts one by one, each a whole text with its {0} places filled, as texts.json lists them.</summary>
        public static List<string> FactParts(SteamGame g)
        {
            var parts = new List<string>();
            if (g.Store != null)
            {
                parts.Add("From " + g.Store);
                string storeSize = GameText.Size(g.SizeOnDisk);
                if (storeSize != null) parts.Add(storeSize);
                return parts;
            }
            parts.Add(g.LastPlayed == null ? "Never played"
                : string.Format(CultureInfo.InvariantCulture, "Last played {0}", g.LastPlayed.Value.ToLocalTime().ToString("d MMM yyyy", CultureInfo.InvariantCulture)));
            if (!g.IsShortcut) parts.Add(GameText.Playtime(g.PlaytimeMinutes));
            string size = GameText.Size(g.SizeOnDisk);
            if (size != null)
            {
                string drive = null;
                try { drive = Path.GetPathRoot(g.LibraryPath)?.TrimEnd('\\').ToUpperInvariant(); } catch (ArgumentException) { }
                parts.Add(string.IsNullOrEmpty(drive) ? size : string.Format(CultureInfo.InvariantCulture, "{0} on {1}", size, drive));
            }
            if (g.IsShortcut) parts.Add("Added in Steam");
            if (g.Progress != null)
                parts.Add(string.Format(CultureInfo.InvariantCulture, g.FullyInstalled ? "Updating {0}%" : "Installing {0}%", Math.Round(g.Progress.Value * 100)));
            return parts;
        }

        private Button MakeButton(string text, bool hot, SteamGame g, GameAction action, bool enabled)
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
            b.Click += (s, e) => ActionAsked?.Invoke(g, action);
            return b;
        }

        private Button SteamButton(string text, bool hot, bool store)
        {
            var b = new Button
            {
                Content = text,
                Padding = new Thickness(14, 5, 14, 5),
                Margin = new Thickness(0, 0, 8, 0),
                Focusable = false,
            };
            b.SetResourceReference(StyleProperty, hot ? "RodaButtonHot" : "RodaButton");
            b.Click += (s, e) => SteamAsked?.Invoke(store);
            return b;
        }

        private const double TileWidth = 230, TileHeight = 107.5;   // Steam's wide picture is 460 x 215

        private void DrawRow(SteamGame sel)
        {
            _row.Children.Clear();
            foreach (SteamGame g in _games)
            {
                ImageSource pic = LoadPicture(_images, g.HeaderPath, 460);
                UIElement inner;
                if (pic != null) inner = new Image { Source = pic, Stretch = Stretch.UniformToFill };
                else
                {
                    // 2248A: a drawn card with the name
                    inner = new Border
                    {
                        Background = new LinearGradientBrush(Color.FromRgb(0x2b, 0x3f, 0x66), Color.FromRgb(0x16, 0x22, 0x38), 70),
                        Child = new TextBlock { Text = g.Name, Foreground = Text, FontWeight = FontWeights.SemiBold, FontSize = Roda.Common.RodaFonts.LargeSize, TextWrapping = TextWrapping.Wrap, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(10, 0, 10, 10) },
                    };
                    AutoTranslate.SetKeep(inner, true);
                }
                bool isSel = g == sel;
                var tile = new Border
                {
                    Width = TileWidth,
                    Height = TileHeight,
                    Margin = new Thickness(4),
                    CornerRadius = new CornerRadius(4),
                    BorderThickness = new Thickness(isSel ? 3 : 0),
                    BorderBrush = Accent,
                    ClipToBounds = true,
                    Child = inner,
                    Cursor = Cursors.Hand,
                    Opacity = g.FullyInstalled ? 1 : 0.5,
                };
                tile.SetBinding(ToolTipProperty, new Binding { Source = g.Name });
                tile.MouseLeftButtonDown += (s, e) =>
                {
                    if (e.ClickCount >= 2) ActionAsked?.Invoke(g, GameAction.Play);   // 2240B
                    else Select(g, false);
                    e.Handled = true;
                };
                tile.ContextMenu = MenuFor(g);
                AccessibleNames.Say(tile, g.Name);
                _row.Children.Add(tile);
            }
        }

        private ContextMenu MenuFor(SteamGame g)
        {
            var m = new ContextMenu();
            void Add(string text, GameAction a, bool enabled)
            {
                var item = new MenuItem { Header = text, IsEnabled = enabled };
                item.Click += (s, e) => ActionAsked?.Invoke(g, a);
                m.Items.Add(item);
            }
            Add("Play", GameAction.Play, g.FullyInstalled);
            Add("Open its folder", GameAction.OpenFolder, true);
            if (!g.IsShortcut)
            {
                Add("Game page", GameAction.GamePage, true);
                Add("Store page", GameAction.StorePage, true);
                Add("Properties in Steam", GameAction.Properties, true);
            }
            m.Opened += (s, e) => Select(g, false);
            return m;
        }

        private void OnKey(object sender, KeyEventArgs e)
        {
#if !RODAPE
            // the other libraries read their own keys; a web game in front has them all
            if (ShowingConsoles || _area == LibraryArea.WebGames || Tabs.ShowsContent) return;
#endif
            if (HandleKey(e.Key)) e.Handled = true;
        }

#if !RODAPE
        /// <summary>A pad's press, as the key it stands for (3330A), on the side showing.</summary>
        public void PadKey(Key key)
        {
            if (ShowingConsoles) Consoles.HandleKey(key);
            else if (_area == LibraryArea.WebGames) WebGames.HandleKey(key);
            else HandleKey(key);
        }

        /// <summary>The pad's B turns the switch to the next tab (3333A, 3704A), as a click on it does.</summary>
        public void PadSwitchSide()
        {
            LibraryArea next = Areas[(Array.FindIndex(Areas, a => a.Area == _area) + 1) % Areas.Length].Area;
            ShowArea(next);
            LibraryChosen?.Invoke(next);
        }
#endif

        private bool HandleKey(Key key)
        {
            if (_games.Count == 0) return false;
            int i = _games.IndexOf(Selected);
            if (i < 0)
            {
                // the startup poster: a key picks the first game (End the last), and starts none
                if (key is not (Key.Left or Key.Right or Key.Home or Key.End or Key.Enter)) return false;
                Select(key == Key.End ? _games[^1] : _games[0], true);
                return true;
            }
            switch (key)
            {
                case Key.Left: Select(_games[Math.Max(0, i - 1)], true); break;
                case Key.Right: Select(_games[Math.Min(_games.Count - 1, i + 1)], true); break;
                case Key.Home: Select(_games[0], true); break;
                case Key.End: Select(_games[^1], true); break;
                case Key.Enter: ActionAsked?.Invoke(_games[i], GameAction.Play); break;
                default: return false;
            }
            return true;
        }

        /// <summary>A picture file, read once and kept in <paramref name="cache"/>; null when missing or unreadable (looked for again next time).</summary>
        internal static ImageSource LoadPicture(Dictionary<string, ImageSource> cache, string path, int width)
        {
            if (string.IsNullOrEmpty(path)) return null;
            if (cache.TryGetValue(path, out ImageSource cached)) return cached;
            ImageSource img = null;
            try
            {
                if (File.Exists(path))
                {
                    var b = new BitmapImage();
                    b.BeginInit();
                    b.CacheOption = BitmapCacheOption.OnLoad;   // the file is not kept open (Steam may replace it)
                    b.DecodePixelWidth = width;
                    b.UriSource = new Uri(path);
                    b.EndInit();
                    b.Freeze();
                    img = b;
                }
            }
            catch (Exception ex) { ShellLogger.Warning("Games: picture " + path + ": " + ex.Message); }
            if (img != null) cache[path] = img;
            return img;
        }

        /// <summary>Forgets the pictures, so a picture Steam has replaced is read again.</summary>
        public void ForgetPictures() => _images.Clear();

        #endregion
    }
}
