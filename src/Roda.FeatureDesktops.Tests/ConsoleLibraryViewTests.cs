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
    /// <summary>26 Dec 2026: the console library's surfaces followed the theme and its words did not, so in Light the games'
    /// names were pale grey on white.</summary>
    public class ConsoleLibraryViewTests
    {
        [Fact]
        public void Every_word_beside_the_games_has_a_colour_of_the_theme()
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try { Look(); }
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

        /// <summary>What the view shows, but for the page without games, which stands on the dark poster.</summary>
        private static IEnumerable<DependencyObject> Parts(DependencyObject under) => LogicalTreeHelper.GetChildren(under).OfType<DependencyObject>()
            .Where(child => !(child is Button) && !(child is UIElement { Visibility: Visibility.Collapsed }))
            .SelectMany(child => Parts(child).Prepend(child));
    }
}
