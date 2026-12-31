// Roda addition (new file, 31 Dec 2026). Licensed under the Apache License 2.0.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.Common;
using Roda.Common.Localization;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    /// <summary>The line under the screens in Settings: the screen the status panel and its rail stand on.</summary>
    public static class StatusPanelScreenPicker
    {
        public static FrameworkElement Create(Settings settings)
        {
            // the numbers of the drawing above
            var screens = System.Windows.Forms.Screen.AllScreens.OrderBy(s => s.Bounds.Left).ThenBy(s => s.Bounds.Top)
                .Select((s, i) => (Id: ScreenKey.IdOf(s.DeviceName), Number: i + 1, s.Primary)).ToList();
            return Create(screens, settings.StatusPanelScreen, key => settings.StatusPanelScreen = key);
        }

        internal static FrameworkElement Create(IReadOnlyList<(ScreenId Id, int Number, bool Main)> screens, string picked, Action<string> save)
        {
            var choices = screens.OrderByDescending(s => s.Main)
                .Select(s => (Key: s.Main ? "" : ScreenKey.Format(s.Id), s.Id.DeviceName, Text: s.Main ? L("Screen {0} (main)", s.Number) : L("Screen {0}", s.Number))).ToList();
            string device = ScreenKey.Find(ScreenKey.Parse(picked), screens.Select(s => s.Id).ToList());
            if (picked != "" && device == null) choices.Add((picked, null, L("A screen that is not connected")));

            var choice = new ComboBox { Width = 220, IsEditable = false };
            foreach (var c in choices) choice.Items.Add(c.Text);
            choice.SelectedIndex = picked == "" ? 0 : choices.FindIndex(c => c.DeviceName == device);
            choice.SelectionChanged += (s, e) => save(choices[choice.SelectedIndex].Key);
            System.Windows.Automation.AutomationProperties.SetName(choice, L("The screen the status panel stands on"));

            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 2, 0, 2) };
            row.Children.Add(new TextBlock { Text = L("Status panel"), Width = 200, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(choice);
            var panel = new StackPanel { Margin = new Thickness(0, 6, 0, 0) };
            AutoTranslate.SetKeep(panel, true);
            panel.Children.Add(row);
            panel.Children.Add(new TextBlock
            {
                Text = L("The status panel and its rail stand on this screen. While it is not connected, or is a room, they stand on the main screen."),
                TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Opacity = 0.8, Margin = new Thickness(5, 0, 5, 6),
            });
            return panel;
        }
    }
}
#endif
