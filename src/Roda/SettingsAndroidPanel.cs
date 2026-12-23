#if !RODAPE
using Roda.ActionCentre;
using Roda.Common.Localization;
using Roda.Common.Updates;
using Roda.MenuBar;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda
{
    // Roda addition (23 Dec 2026, 2669A, 4233A): the Android apps on "Roda and its parts", above the parts. They show only
    // while there is something to say: a look at F-Droid that runs or failed, and the apps with a newer version. The looking
    // and the updating are the Android room's (AndroidRoomService); the size stands on the row, so the press is the yes (411).
    public partial class SettingsUI
    {
        private readonly StackPanel _pnlAndroidApps = new StackPanel();
        private readonly DispatcherTimer _androidSecond = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };   // the elapsed times; runs only while something does
        private readonly List<Action> _androidTicks = new List<Action>();

        private void loadAndroidApps()
        {
            pnlParts.Children.Add(_pnlAndroidApps);
            if (AndroidRoomService.Instance is not AndroidRoomService room) return;
            void changed(object s, EventArgs e) => Dispatcher.BeginInvoke(new Action(() => showAndroidApps(room)));
            room.StoreChanged += changed;
            _androidSecond.Tick += (s, e) => { foreach (Action tick in _androidTicks) tick(); };
            Closed += (s, e) => { room.StoreChanged -= changed; _androidSecond.Stop(); };
            showAndroidApps(room);
        }

        private void showAndroidApps(AndroidRoomService room)
        {
            _pnlAndroidApps.Children.Clear();
            _androidTicks.Clear();
            IReadOnlyList<StoreJob> jobs = room.StoreJobs;
            StoreJob list = jobs.FirstOrDefault(j => j.Package == null);
            string problem = list == null ? room.UpdatesProblem : null;
            IReadOnlyList<StoreApp> updates = room.AppUpdates;
            if (list != null || problem != null || updates.Count > 0)
                _pnlAndroidApps.Children.Add(new TextBlock { Text = DisplayString.Translate("Android apps"), FontWeight = FontWeights.SemiBold, Margin = new Thickness(5, 8, 5, 4) });
            if (list != null)
                _pnlAndroidApps.Children.Add(androidRow("F-Droid", null, list, null, () => room.Stop(list), room));
            if (problem != null)
                _pnlAndroidApps.Children.Add(new TextBlock
                {
                    Text = $"{DisplayString.Translate("Could not look for newer versions of the Android apps.")} {DisplayString.Translate(problem)}",
                    TextWrapping = TextWrapping.Wrap,
                    Margin = new Thickness(5, 0, 5, 6),
                });
            foreach (StoreApp app in updates)
            {
                StoreJob job = jobs.FirstOrDefault(j => j.Package == app.Package);
                string state = string.Format(DisplayString.Translate("Installed: {0}. Update ready: {1} ({2})."), app.InstalledVersion, app.Version, UpdateRules.SizeText(Math.Max(0, app.Size)));
                _pnlAndroidApps.Children.Add(androidRow(app.Name, state, job, app.Problem, () => { if (job != null) room.Stop(job); else room.Get(app); }, room));
            }
            _androidSecond.IsEnabled = _androidTicks.Count > 0;
        }

        /// <summary>Laid out as a part's row: the name, its state beside it, its one button, and what is being done under them.</summary>
        private FrameworkElement androidRow(string name, string state, StoreJob job, string problem, Action press, AndroidRoomService room)
        {
            var grid = new Grid { Margin = new Thickness(5, 4, 5, 4) };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(190) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto, MinWidth = 70 });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            AutoTranslate.SetKeep(grid, true);   // the app's own name; Roda's words in it are translated here

            var called = new TextBlock { FontWeight = FontWeights.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
            if (state != null) called.Inlines.Add(new Run("\u25CF ") { Foreground = TryFindResource("SettingsTabSelectedMarker") as Brush ?? Brushes.Orange });
            called.Inlines.Add(new Run(name));
            grid.Children.Add(called);

            var stateLine = new TextBlock { Text = state, TextWrapping = TextWrapping.Wrap, FontWeight = FontWeights.SemiBold, Margin = new Thickness(10, 0, 0, 0) };
            Grid.SetColumn(stateLine, 1);
            grid.Children.Add(stateLine);

            var under = new TextBlock { TextWrapping = TextWrapping.Wrap, Opacity = 0.8 };
            Grid.SetRow(under, 1);
            Grid.SetColumnSpan(under, 3);
            grid.Children.Add(under);
            if (job != null)
            {
                void tick()
                {
                    StoreJob now = room.StoreJobs.FirstOrDefault(j => j.Package == job.Package);
                    if (now != null) under.Text = AutoTranslate.Text(StoreRules.JobText(now, DateTime.UtcNow));
                }
                tick();
                _androidTicks.Add(tick);
            }
            else if (problem != null) under.Text = DisplayString.Translate(problem);
            else under.Visibility = Visibility.Collapsed;

            if (job?.Step != StoreStep.Install)
            {
                var b = new Button
                {
                    Content = DisplayString.Translate(job != null ? "Stop" : "Update"),
                    Padding = new Thickness(10, 2, 10, 2),
                    Margin = new Thickness(10, 0, 6, 0),
                    VerticalAlignment = VerticalAlignment.Top,
                };
                System.Windows.Automation.AutomationProperties.SetName(b, $"{b.Content}: {name}");
                b.Click += (s, e) => press();
                Grid.SetColumn(b, 2);
                grid.Children.Add(b);
            }

            var border = new Border { Child = grid, BorderThickness = new Thickness(0, 0, 0, 1), Padding = new Thickness(0, 2, 0, 4) };
            border.SetResourceReference(Border.BorderBrushProperty, "SettingsButtonBorder");
            return border;
        }
    }
}
#endif
