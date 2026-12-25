using Roda.Common;
using Roda.Common.Localization;
using Roda.DynamicDesktop.Wallpaper;
using ManagedShell.Common.Helpers;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;

namespace Roda
{
    // Roda addition (7 Dec 2026, 1995D 2032-2039): the Desktop page's "Wallpaper" section (2036A), built in code so the
    // XAML keeps one host panel (pnlWheel). Two ticks (2038B): Roda's wheel as the wallpaper, and the bars following the
    // time of day; the picture for each theme (1995D, each can be changed); and what is shown now. It moves to the
    // wallpaper page when that is built (1850B).
    public partial class SettingsUI
    {
        private TextBlock _txtWheelNow;

        private void loadWheel()
        {
#if RODAPE
            pnlWheel.Visibility = Visibility.Collapsed;   // RodaPE ships no wheel pictures
            return;
#endif
            bool shell = EnvironmentHelper.IsAppRunningAsShell;
            pnlWheel.Children.Add(new TextBlock { Text = "Wallpaper", Style = TryFindResource("SettingGroupHeader") as Style });

            var wheel = new CheckBox
            {
                Content = new Label { Content = "Use Roda's wheel as the wallpaper" },
                ToolTip = shell
                    ? "Roda's desktop shows the picture and fades to the next over a minute."
                    : "Roda sets Windows' wallpaper. Your picture before is kept and comes back when you untick this.",
                IsChecked = _settings.WheelShows(shell),
            };
            bool filling = false;   // set while the ticks follow the settings: BarsFollowDay may be unset, and showing it must not set it
            RoutedEventHandler wheelChanged = (s, e) => 
            {
                if (filling) return;
                if (wheel.IsChecked == true) _settings.PickWheel();
                else _settings.WheelWallpaper = false;
            };   // not Click: a screen reader's toggle raises none
            wheel.Checked += wheelChanged;
            wheel.Unchecked += wheelChanged;
            pnlWheel.Children.Add(wheel);

            var bars = new CheckBox
            {
                Content = new Label { Content = "Light and dark bars follow the time of day (light 10-16, dark the rest)" },
                ToolTip = "Like the light/dark switch: Windows' own light/dark mode goes with it, and Roda takes the theme from the \"when light\" or \"when dark\" list on the Look page.",
                IsChecked = DayCycle.IsOn(_settings.BarsFollowDay, shell),
            };
            RoutedEventHandler barsChanged = (s, e) => { if (!filling) _settings.BarsFollowDay = bars.IsChecked == true; };
            bars.Checked += barsChanged;
            bars.Unchecked += barsChanged;
            pnlWheel.Children.Add(bars);

            var pictures = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(20, 0, 0, 0) };
            pnlWheel.Children.Add(pictures);
            foreach (string theme in _themeService.GetThemes())
                pictures.Children.Add(wheelPictureRow(theme));

            _txtWheelNow = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 460, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(5, 4, 5, 8), Opacity = 0.8 };
            pnlWheel.Children.Add(_txtWheelNow);
            showWheelNow();

            EventHandler<DayShare> shareChanged = (s, share) => Dispatcher.BeginInvoke(new Action(showWheelNow));
            DayClock.Shared.ShareChanged += shareChanged;
            PropertyChangedEventHandler changed = (s, e) =>
            {
                switch (e.PropertyName)
                {
                    case nameof(Settings.WheelWallpaper):
                    case nameof(Settings.DesktopBackgroundType):   // a solid colour lies over the wheel (1854A)
                    case nameof(Settings.BarsFollowDay):
                    case nameof(Settings.Theme):
                    case nameof(Settings.WheelPictures):
                        Dispatcher.BeginInvoke(new Action(() =>
                        {
                            filling = true;
                            wheel.IsChecked = _settings.WheelShows(shell);
                            bars.IsChecked = DayCycle.IsOn(_settings.BarsFollowDay, shell);
                            filling = false;
                            showWheelNow();
                        }));
                        break;
                }
            };
            _settings.PropertyChanged += changed;
            Closed += (s, e) =>
            {
                _settings.PropertyChanged -= changed;
                DayClock.Shared.ShareChanged -= shareChanged;
            };
        }

        /// <summary>One theme's picture: "Follow the day", one of the five, or a picture of one's own.</summary>
        private UIElement wheelPictureRow(string theme)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = DisplayString.Translate(theme) + ":", MinWidth = 90 });
            var cbo = new ComboBox { IsEditable = false, MinWidth = 260 };
            var choices = new List<string> { DayCycle.FollowTheDay };
            choices.AddRange(DayCycle.PictureKeys);
            foreach (string key in choices)
                cbo.Items.Add(new ComboBoxItem { Content = DayCycle.PictureName(key), Tag = key });
            const string browse = "?browse";
            cbo.Items.Add(new ComboBoxItem { Content = "A picture of my own...", Tag = browse });

            string now = DayCycle.ChoiceFor(_settings.WheelPictures, theme);
            void select(string choice)
            {
                ComboBoxItem item = cbo.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == choice);
                if (item == null)
                {
                    item = new ComboBoxItem { Content = Path.GetFileName(choice), Tag = choice, ToolTip = choice };
                    cbo.Items.Insert(cbo.Items.Count - 1, item);
                }
                cbo.SelectedItem = item;
            }
            select(now);

            cbo.SelectionChanged += (s, e) =>
            {
                if (!(cbo.SelectedItem is ComboBoxItem item) || !(item.Tag is string choice)) return;
                if (choice == browse)
                {
                    var dlg = new Microsoft.Win32.OpenFileDialog
                    {
                        Title = $"A picture for {theme}",
                        Filter = "Pictures|*.jpg;*.jpeg;*.png;*.bmp|All files|*.*",
                    };
                    if (dlg.ShowDialog(this) == true)
                    {
                        choice = dlg.FileName;
                        select(choice);
                    }
                    else
                    {
                        select(DayCycle.ChoiceFor(_settings.WheelPictures, theme));
                        return;
                    }
                }
                if (choice == DayCycle.ChoiceFor(_settings.WheelPictures, theme)) return;   // no picture was picked in the file window
                _settings.WheelPictures = DayCycle.WithChoice(_settings.WheelPictures, theme, choice, false);
                // the theme in use shows its picture at once, also when the wheel was off
                if (string.Equals(ThemeNames.ToDisplay(theme), ThemeNames.ToDisplay(_settings.Theme), StringComparison.OrdinalIgnoreCase)) _settings.PickWheel();
            };
            row.Children.Add(cbo);
            return row;
        }

        /// <summary>"Now: evening (16-22), Dark shows Dark barn (torch lit). Next: night (22-04) at 22:00." Whole sentences
        /// with holes, so AutoTranslate finds them in texts.json; the words in the holes are translated here.</summary>
        private void showWheelNow()
        {
            if (_txtWheelNow == null) return;
            DayShare share = DayClock.Shared.Share;
            DateTime next = DayCycle.NextChange(DayClock.Shared.Now);
            string theme = DisplayString.Translate(ThemeNames.ToDisplay(_settings.Theme));
            string picture = DayCycle.PictureNow(_settings.WheelPictures, _settings.Theme, share);
            string name = DayCycle.IsOwnPicture(picture) ? Path.GetFileName(picture) : DisplayString.Translate(DayCycle.PictureName(picture));
            string shareNow = DisplayString.Translate(DayCycle.ShareName(share));
            string shareNext = DisplayString.Translate(DayCycle.ShareName(DayCycle.ShareAt(next)));
            string at = next.ToString("HH:mm");
            bool on = _settings.WheelShows(EnvironmentHelper.IsAppRunningAsShell);
            string text = on
                ? $"Now: {shareNow}, {theme} shows {name}. Next: {shareNext} at {at}."
                : $"Now: {shareNow}, the wheel is off. Next: {shareNext} at {at}.";
            bool missing = on && WheelPictureFiles.PathFor(picture) == null;
            if (missing)
                text += "\n" + DisplayString.Translate($"The picture is missing from {WheelPictureFiles.Folder}.");
            _txtWheelNow.Text = text;
#if !RODAPE
            // 2628A (11 Dec 2026): "Get it..." opens the Spokes page at Roda's wallpapers; nothing is fetched until Add.
            // Not in RodaPE, where nothing can be added (2629A).
            if (missing)
            {
                var get = new System.Windows.Documents.Hyperlink(new System.Windows.Documents.Run(DisplayString.Translate("Get it...")));
                get.Click += (s, e) => ShowSpokes("wallpapers");
                _txtWheelNow.Inlines.Add(new System.Windows.Documents.Run(" "));
                _txtWheelNow.Inlines.Add(get);
            }
#endif
        }
    }
}
