// Roda addition (new file, 21 Dec 2026, cards 3950-3954). Licensed under the Apache License 2.0.
// The web games' library on its tab of the Games room: every package's games together, on shelves by kind, each game a
// card with the picture its package holds (3952B). One click picks, Play, a double click or Enter starts (2240B). One
// button adds the packages that are not on the PC (3954A).

#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using ManagedShell.Common.Logging;
using Roda.Common.Localization;
using static Roda.FeatureDesktops.FeatureBar;
using static Roda.FeatureDesktops.Games.ConsoleLibraryView;

namespace Roda.FeatureDesktops.Games
{
    /// <summary>One line of a package's games.json: its page is a path inside the package's folder.</summary>
    public sealed record WebGame(string Name, string Page, string Kind, string PartId, string Folder);

    public sealed class WebGamesView : Grid
    {
        private const double TileWidth = 176, PictureHeight = 132, TileHeight = PictureHeight + 26;

        private readonly Grid _hero = new Grid { ClipToBounds = true };
        private readonly StackPanel _line = new StackPanel { Margin = new Thickness(28, 14, 28, 14) };
        private readonly Border _lineBorder;
        private readonly StackPanel _shelves = new StackPanel { Margin = new Thickness(20, 6, 20, 18) };
        private readonly Grid _content = new Grid();
        private readonly Grid _poster = new Grid();
        private readonly Grid _emptyPoster = new Grid();
        private readonly Dictionary<string, ImageSource> _images = new Dictionary<string, ImageSource>(StringComparer.OrdinalIgnoreCase);
        private readonly Dictionary<WebGame, FrameworkElement> _tiles = new Dictionary<WebGame, FrameworkElement>();

        private List<WebGame> _games = new List<WebGame>();
        private WebGame _selected;
        private WebGame _clicked;   // the pick moves the cards, so a double click's second press is not on the card (2240B)
        private int _perRow;

        /// <summary>The packages (parts in spokes.json) and whom their games are from, in the shelves' order.</summary>
        private static readonly (string PartId, string From)[] Packages =
        {
            ("east-delta", "Erlbon"), ("littlejs", "LittleJS Arcade"), ("puzzles", "Simon Tatham"),
        };

        private string[] _missing = Array.Empty<string>();

        public event Action<WebGame> PlayAsked;

        /// <summary>The person asked for these parts, the ones not on the PC, to be added.</summary>
        public event Action<string[]> GetAsked;

        public WebGamesView()
        {
            Background = Back;
            _content.RowDefinitions.Add(new RowDefinition());
            _content.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            _content.RowDefinitions.Add(new RowDefinition());
            _lineBorder = new Border { Background = ConsoleLibraryView.Panel, BorderBrush = Line, BorderThickness = new Thickness(0, 1, 0, 1), Child = _line };
            SetRow(_lineBorder, 1);
            var scroll = new ScrollViewer
            {
                HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
                VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
                Content = _shelves,
                Focusable = false,
            };
            SetRow(scroll, 2);
            _content.Children.Add(_hero);
            _content.Children.Add(_lineBorder);
            _content.Children.Add(scroll);
            Children.Add(_content);

            FeaturePoster.Band(_poster, FeatureKinds.Games);
            var empty = new StackPanel();
            empty.Children.Add(new TextBlock { Text = "Puzzles and small games that play without the internet once they are on this PC.", Foreground = ConsoleLibraryView.Text, FontSize = Roda.Common.RodaFonts.LargeSize, TextWrapping = TextWrapping.Wrap, MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left });
            var add = Flat("Add the games", true, true, () => GetAsked?.Invoke(_missing));
            add.HorizontalAlignment = HorizontalAlignment.Left;
            add.Margin = new Thickness(0, 14, 0, 0);
            empty.Children.Add(add);
            FeaturePoster.Fill(_emptyPoster, FeatureKinds.Games).Children.Add(empty);
            Children.Add(_emptyPoster);

            Focusable = true;
            PreviewKeyDown += (s, e) => e.Handled = HandleKey(e.Key);
            PreviewMouseLeftButtonDown += (s, e) =>
            {
                if (e.ClickCount == 1) _clicked = null;
                else if (e.ClickCount == 2 && _clicked != null)
                {
                    PlayAsked?.Invoke(_clicked);
                    e.Handled = true;
                }
            };
            // one kind of game is wrapped into rows as wide as the library
            SizeChanged += (s, e) => { if (_games.Count > 0 && PerRow != _perRow) Redraw(); };
        }

        /// <summary>The games of the package in this folder, in the package's order. The file comes from outside Roda, so a
        /// line without a name, a kind or a page inside the package is left out.</summary>
        public static List<WebGame> ReadCatalogue(string partId, string folder)
        {
            var games = new List<WebGame>();
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(Path.Combine(folder, "games.json")));
                if (doc.RootElement.ValueKind != JsonValueKind.Array) return games;
                foreach (JsonElement e in doc.RootElement.EnumerateArray())
                {
                    if (e.ValueKind != JsonValueKind.Object) continue;
                    string Str(string name) => e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
                    string name = Str("name"), page = Str("page"), kind = Str("kind");
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(kind) || string.IsNullOrWhiteSpace(page)) continue;
                    if (page.Contains("..") || page.Contains(':') || page.StartsWith('/') || page.StartsWith('\\')) continue;
                    games.Add(new WebGame(name, page, kind, partId, folder));
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
            {
                ShellLogger.Warning($"Games: no list of games in {folder}: {ex.Message}");
            }
            return games;
        }

        /// <summary>Reads the packages again (part id to its folder, null when it is not on the PC); the pick stays on the
        /// same game where it can.</summary>
        public void Load(Func<string, string> folderOf)
        {
            var found = Packages.Select(p => (p.PartId, Folder: folderOf(p.PartId))).ToList();
            _missing = found.Where(p => p.Folder == null).Select(p => p.PartId).ToArray();
            _games = found.Where(p => p.Folder != null).SelectMany(p => ReadCatalogue(p.PartId, p.Folder)).ToList();
            _images.Clear();
            if (!_games.Contains(_selected)) _selected = null;
            _emptyPoster.Visibility = _games.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            _content.Visibility = _games.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
            if (_games.Count > 0) Redraw();
        }

        private int PerRow => Math.Max(1, (int)((ActualWidth - 40) / (TileWidth + 8)));

        private List<IGrouping<string, WebGame>> Kinds => _games.GroupBy(g => g.Kind).ToList();

        /// <summary>The shelves as walked: one per kind, and a single kind wrapped into rows.</summary>
        private List<List<WebGame>> Rows()
        {
            var kinds = Kinds;
            return kinds.Count == 1 ? _games.Chunk(PerRow).Select(c => c.ToList()).ToList() : kinds.Select(k => k.ToList()).ToList();
        }

        private void Select(WebGame g, bool scrollTo)
        {
            _selected = g;
            Redraw();
            if (scrollTo && _tiles.TryGetValue(g, out FrameworkElement tile)) tile.BringIntoView();
        }

        /// <summary>A key, or a pad's press as the key it stands for (3330A). True when it did something.</summary>
        public bool HandleKey(Key key)
        {
            if (_games.Count == 0) return false;
            if (_selected != null && key == Key.Enter)
            {
                PlayAsked?.Invoke(_selected);
                return true;
            }
            if (!Shelves.TryStep(Rows(), _selected, key, out WebGame next)) return false;
            Select(next, true);
            return true;
        }

        private ImageSource Picture(WebGame g) =>
            GameLibraryWindow.LoadPicture(_images, Path.Combine(g.Folder, "cards", Path.GetFileNameWithoutExtension(g.Page) + ".jpg"), 480);

        private void Redraw()
        {
            WebGame sel = _selected;
            var kinds = Kinds;
            _perRow = PerRow;
            _content.RowDefinitions[0].Height = new GridLength(sel == null ? FeaturePoster.Share : 1, GridUnitType.Star);
            // a picked game leaves room for one shelf; a single wrapped kind keeps half the screen
            _content.RowDefinitions[2].Height = sel == null ? new GridLength(1 - FeaturePoster.Share, GridUnitType.Star)
                : kinds.Count == 1 ? new GridLength(1, GridUnitType.Star)
                : new GridLength(TileHeight + 76);
            DrawHero(sel);
            DrawLine(sel);

            _shelves.Children.Clear();
            _tiles.Clear();
            if (kinds.Count == 1) _shelves.Children.Add(Shelves.Heading(kinds[0].Key, _games.Count));
            foreach (List<WebGame> row in Rows())
            {
                if (kinds.Count > 1) _shelves.Children.Add(Shelves.Heading(row[0].Kind, row.Count));
                _shelves.Children.Add(Shelves.Row(row.Select(g => Tile(g, g == sel))));
            }
            if (_missing.Length > 0)
            {
                var add = Flat("Add more games", true, true, () => GetAsked?.Invoke(_missing));
                add.HorizontalAlignment = HorizontalAlignment.Left;
                add.Margin = new Thickness(4, 14, 0, 0);
                _shelves.Children.Add(add);
            }
        }

        private void DrawHero(WebGame g)
        {
            _hero.Children.Clear();
            if (g == null)
            {
                _hero.Background = Back;
                _hero.Children.Add(_poster);
                return;
            }
            _hero.Background = new LinearGradientBrush(Color.FromRgb(0x2b, 0x3f, 0x66), Color.FromRgb(0x0e, 0x14, 0x20), 90);
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(36, 24, 36, 26) };
            if (Picture(g) is ImageSource pic)
                row.Children.Add(new Image { Source = pic, MaxHeight = 360, MaxWidth = 480, Stretch = Stretch.Uniform, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 28, 0) });
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Bottom };
            words.Children.Add(new TextBlock { Text = g.Kind, Foreground = Accent, FontSize = Roda.Common.RodaFonts.LargeSize, FontWeight = FontWeights.SemiBold });
            var name = new TextBlock { Text = g.Name, FontSize = Roda.Common.RodaFonts.LargeTitleSize, FontWeight = FontWeights.SemiBold, Foreground = Brushes.White, TextWrapping = TextWrapping.Wrap, MaxWidth = 900 };
            AutoTranslate.SetKeep(name, true);
            words.Children.Add(name);
            row.Children.Add(words);
            _hero.Children.Add(row);
        }

        private void DrawLine(WebGame g)
        {
            _line.Children.Clear();
            _lineBorder.Visibility = g == null ? Visibility.Collapsed : Visibility.Visible;
            if (g == null) return;
            var name = new TextBlock { Text = g.Name, FontSize = Roda.Common.RodaFonts.MediumTitleSize, FontWeight = FontWeights.SemiBold, Foreground = ConsoleLibraryView.Text };
            AutoTranslate.SetKeep(name, true);
            _line.Children.Add(name);
            _line.Children.Add(new TextBlock { Text = "From " + Packages.First(p => p.PartId == g.PartId).From, Foreground = Dim, Margin = new Thickness(0, 2, 0, 8) });
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            buttons.Children.Add(Flat("Play", true, true, () => PlayAsked?.Invoke(g)));
            _line.Children.Add(buttons);
        }

        private FrameworkElement Tile(WebGame g, bool isSel)
        {
            var panel = new StackPanel();
            var picture = new Border { Height = PictureHeight, Background = ConsoleLibraryView.Panel };
            if (Picture(g) is ImageSource pic) picture.Child = new Image { Source = pic, Stretch = Stretch.Uniform };
            panel.Children.Add(picture);
            panel.Children.Add(new TextBlock { Text = g.Name, Foreground = ConsoleLibraryView.Text, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(6, 3, 6, 3) });
            var tile = new Border
            {
                Width = TileWidth,
                Margin = new Thickness(4),
                BorderThickness = new Thickness(2),
                BorderBrush = isSel ? Accent : Line,
                Child = panel,
                ToolTip = g.Name,
                Cursor = Cursors.Hand,
            };
            tile.MouseLeftButtonDown += (s, e) =>
            {
                _clicked = g;
                Select(g, false);
                e.Handled = true;
            };
            AutoTranslate.SetKeep(tile, true);
            System.Windows.Automation.AutomationProperties.SetName(tile, g.Name);
            _tiles[g] = tile;
            return tile;
        }
    }
}
#endif
