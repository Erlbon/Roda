using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Services;

namespace Roda
{
    // Roda addition (27 Dec 2026, 4279A): "Swipes on the touchpad" on the Keys page: what each swipe with three and four fingers does.
    // The work is TouchpadSwipeService's. Desktop build only.
    public partial class SettingsUI
    {
#if !RODAPE
        private void loadSwipes()
        {
            var state = Note("");
            void ShowState()
            {
                state.Text = TouchpadSwipeService.WindowsKeeps
                    ? "This Windows does not let go of its own swipes, so they stay as they are and Roda does nothing."
                    : "\"As Windows does\" leaves a swipe alone. Windows' own swipe is off only while Roda does something else with it, and comes back when Roda closes.";
            }
            System.Action changed = () => Dispatcher.BeginInvoke(ShowState);
            TouchpadSwipeService.WindowsKeepsChanged += changed;
            Closed += (s, e) => TouchpadSwipeService.WindowsKeepsChanged -= changed;
            ShowState();

            pnlSwipes.Children.Add(new TextBlock { Text = "Swipes on the touchpad", Style = GroupHeader });
            if (!Roda.MenuBar.SettingsMenuReader.HasTouchpad())
                pnlSwipes.Children.Add(Note("Roda finds no touchpad it can read on this PC. The choices are used when one is there."));
            pnlSwipes.Children.Add(state);

            var grid = new Grid { HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 0, 5, 5) };
            for (int column = 0; column < 3; column++) grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            for (int row = 0; row < 5; row++) grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            void Place(FrameworkElement element, int row, int column)
            {
                element.Margin = new Thickness(0, 2, 12, 2);
                element.VerticalAlignment = VerticalAlignment.Center;
                Grid.SetRow(element, row);
                Grid.SetColumn(element, column);
                grid.Children.Add(element);
            }

            string[] fingers = { "Three fingers", "Four fingers" };
            var directions = new[] { (SwipeDirection.Up, "Up"), (SwipeDirection.Down, "Down"), (SwipeDirection.Left, "Left"), (SwipeDirection.Right, "Right") };
            var choices = new[]
            {
                (SwipeDoes.Windows, "As Windows does"), (SwipeDoes.NextDesktop, "Next desktop"), (SwipeDoes.PreviousDesktop, "Previous desktop"),
                (SwipeDoes.WindowList, "Window list"), (SwipeDoes.ShowDesktop, "Show the desktop"), (SwipeDoes.StatusPanel, "Status panel"),
            };
            var chosen = TouchpadSwipes.Read(_settings.TouchpadSwipes);
            for (int f = 0; f < fingers.Length; f++) Place(new TextBlock { Text = fingers[f], FontWeight = FontWeights.Bold }, 0, f + 1);
            for (int d = 0; d < directions.Length; d++)
            {
                (SwipeDirection direction, string name) = directions[d];
                Place(new TextBlock { Text = name }, d + 1, 0);
                for (int f = 0; f < fingers.Length; f++)
                {
                    var swipe = new TouchpadSwipe(TouchpadSwipes.FingerCounts[f], direction);
                    var box = new ComboBox { Width = 160, ItemsSource = choices.Select(c => DisplayString.Translate(c.Item2)).ToArray() };
                    box.SelectedIndex = System.Array.FindIndex(choices, c => c.Item1 == chosen.GetValueOrDefault(swipe));
                    AutomationProperties.SetName(box, $"{DisplayString.Translate(fingers[f])}, {DisplayString.Translate(name)}");
                    box.SelectionChanged += (s, e) => _settings.TouchpadSwipes = TouchpadSwipes.With(_settings.TouchpadSwipes, swipe, choices[box.SelectedIndex].Item1);
                    Place(box, d + 1, f + 1);
                }
            }
            pnlSwipes.Children.Add(grid);
        }
#endif
    }
}
