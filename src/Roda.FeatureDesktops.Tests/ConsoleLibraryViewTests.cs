using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Common;
using Roda.FeatureDesktops.Games;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class ConsoleLibraryViewTests
    {
        /// <summary>26 Dec 2026: the console library's surfaces followed the theme and its words did not, so in Light the games'
        /// names were pale grey on white.</summary>
        [Fact]
        public void Every_word_beside_the_games_has_a_colour_of_the_theme() => OnWindowThread(Look);

        /// <summary>26 Dec 2026: only a strip one shelf high scrolled once a game was picked.</summary>
        [Fact]
        public void The_whole_page_scrolls_a_pick_moves_no_card_and_Play_stays_in_view() => OnWindowThread(Scroll);

        private static void OnWindowThread(Action test)
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try { test(); }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the test hung");
            Assert.Null(failed);
        }

        private static void Look()
        {
            var inks = new[] { "RodaBarText", "RodaBarMuted", "RodaBarAmber" }.ToDictionary(key => key, _ => (Brush)new SolidColorBrush(Colors.Black));
            var view = new ConsoleLibraryView();
            foreach (var (key, brush) in inks) view.Resources[key] = brush;
            var cube = new GameSystem("gc", "GameCube", true, false, null, null, "dolphin");
            var games = new[] { new GameEntry("C:/games/a.iso", cube, "Trial Game", 65536, null), new GameEntry("C:/games/b.bin", null, "Not placed", 10, null) };
            view.SetGames(new ConsoleScan(new[] { cube }, Array.Empty<GameEmulator>(), games), new[] { "C:/games" }, null, false);

            foreach (string name in games.Select(g => g.Name))
            {
                DecoBorder tile = Parts(view).OfType<DecoBorder>().Single(b => b.Cursor == Cursors.Hand && Parts(b).OfType<TextBlock>().Any(t => t.Text == name));
                tile.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
                List<TextBlock> words = Parts(view).OfType<TextBlock>().ToList();
                Assert.Equal(3, words.Count(t => t.Text == name));   // the picked game, its line, its tile
                foreach (TextBlock t in words)
                    foreach (Brush ink in t.Inlines.Select(run => run.Foreground).Append(t.Foreground))
                        Assert.True(inks.ContainsValue(ink), $"\"{new TextRange(t.ContentStart, t.ContentEnd).Text}\" is {ink}");
            }
        }

        private static void Scroll()
        {
            var systems = Enumerable.Range(1, 6).Select(i => new GameSystem("s" + i, "Console " + i, true, false, null, null, "dolphin")).ToArray();
            GameEntry[] games = systems.Select(s => new GameEntry($"C:/games/{s.Name}.iso", s, "Game on " + s.Name, 65536, null)).ToArray();
            var view = new ConsoleLibraryView();
            view.SetGames(new ConsoleScan(systems, Array.Empty<GameEmulator>(), games), new[] { "C:/games" }, false, false);
            var screen = new Size(1200, 800);
            view.Measure(screen);
            view.Arrange(new Rect(screen));
            view.UpdateLayout();

            DecoBorder Tile(GameEntry g) => Parts(view).OfType<DecoBorder>().Single(b => b.Cursor == Cursors.Hand && Parts(b).OfType<TextBlock>().Any(t => t.Text == g.Name));
            double Y(UIElement part) => part.TranslatePoint(new Point(), view).Y;
            double PlayY() => Y(Parts(view).OfType<StackPanel>().SelectMany(p => p.Children.OfType<Button>()).Single(b => Equals(b.Content, "Play")));

            double before = Y(Tile(games[0]));
            Tile(games[0]).RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonDownEvent });
            view.UpdateLayout();
            Assert.Equal(before, Y(Tile(games[0])), 1);
            double playAtTop = PlayY();

            view.HandleKey(Key.End);
            view.UpdateLayout();
            Assert.InRange(PlayY(), 0, 100);
            Assert.InRange(Y(Tile(games[^1])), PlayY(), screen.Height - Tile(games[^1]).ActualHeight);

            view.HandleKey(Key.Home);
            view.UpdateLayout();
            Assert.Equal(before, Y(Tile(games[0])), 1);
            Assert.Equal(playAtTop, PlayY(), 1);
        }

        /// <summary>What the view shows, but for the page without games, which stands on the dark poster.</summary>
        private static IEnumerable<DependencyObject> Parts(DependencyObject under) => LogicalTreeHelper.GetChildren(under).OfType<DependencyObject>()
            .Where(child => !(child is Button) && !(child is UIElement { Visibility: Visibility.Collapsed }))
            .SelectMany(child => Parts(child).Prepend(child));
    }
}
