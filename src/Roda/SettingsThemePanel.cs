using Roda.Common;
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;

namespace Roda
{
    // Roda addition (6 Dec 2026): the General page's theme rows under the theme list, built in code so the XAML keeps
    // one host panel each. 1879B 1880A 1891B pnlSeeThrough (the theme's own see-through step; "Blur behind" greyed
    // while Off); 1875B 1876A 1887C 1892C pnlFollowWindows (the "Follow Windows" tick, the two lists, the light/dark
    // switch and the "Windows colours..." link). Windows PE has neither a light/dark mode nor blur: hidden there.
    public partial class SettingsUI
    {
        private ComboBox _cboSeeThrough;
        private ComboBox _cboWhenDark;
        private ComboBox _cboWhenLight;
        private TextBlock _txtWindowsMode;
        private Button _btnLightDark;
        private bool _loadingThemeModes;

#if RODAPE
        private const bool ThemePanelPe = true;
#else
        private const bool ThemePanelPe = false;
#endif

        private void loadThemeModes()
        {
            if (ThemePanelPe)
            {
                pnlSeeThrough.Visibility = Visibility.Collapsed;
                chkEnableMenuBarBlur.Visibility = Visibility.Collapsed;
                pnlFollowWindows.Visibility = Visibility.Collapsed;
                return;
            }

            buildSeeThrough();
            buildFollowWindows();
            buildIconSets();
            refreshThemeModes();

            PropertyChangedEventHandler changed = (s, e) =>
            {
                if (e.PropertyName == "Theme" || e.PropertyName == "SeeThroughSteps" ||
                    e.PropertyName == "ThemeWhenDark" || e.PropertyName == "ThemeWhenLight")
                {
                    Dispatcher.BeginInvoke(new Action(refreshThemeModes));
                }
            };
            _settings.PropertyChanged += changed;
            Closed += (s, e) => _settings.PropertyChanged -= changed;
            Activated += (s, e) => refreshThemeModes();   // Windows' mode may have changed in Windows' own Settings
        }

        // the icon set (12 Dec 2026): the thin one Roda has always had, or the coloured one with the brass buttons
        private void buildIconSets()
        {
            if (!(pnlSeeThrough.Parent is Panel page)) return;
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 4, 0, 4) };
            row.Children.Add(new TextBlock
            {
                Text = "Icons:",
                ToolTip = "Thin lines, or colour with brass buttons for sleep, sign out, restart and shut down.",
                VerticalAlignment = VerticalAlignment.Center
            });
            var box = new ComboBox { IsEditable = false, Margin = new Thickness(8, 0, 0, 0) };
            box.Items.Add("Thin lines");
            box.Items.Add("Colour and brass");
            box.SelectedIndex = string.Equals(_settings.IconSet, IconSets.Colour, StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            box.SelectionChanged += (s, e) => _settings.IconSet = box.SelectedIndex == 1 ? IconSets.Colour : IconSets.Thin;
            row.Children.Add(box);
            page.Children.Insert(page.Children.IndexOf(pnlSeeThrough), row);
        }

        private void buildSeeThrough()
        {
            pnlSeeThrough.Children.Add(new TextBlock
            {
                Text = "See-through:",
                ToolTip = "How much of what is behind shows through the menu bar, the status panel, the program panel and the window bar. Each theme keeps its own step; Glass starts at Strong."
            });
            // the steps carry their own translations (ThemeModes.StepName), so the automatic translation leaves the box alone
            // (the steps are numbered 0 to 3 in the order they are added, so a step is its box position)
            _cboSeeThrough = new ComboBox { IsEditable = false };
            Roda.Common.Localization.AutoTranslate.SetKeep(_cboSeeThrough, true);
            foreach (SeeThroughStep step in Enum.GetValues(typeof(SeeThroughStep))) _cboSeeThrough.Items.Add(ThemeModes.StepName(step));
            _cboSeeThrough.SelectionChanged += (s, e) =>
            {
                if (_loadingThemeModes || _cboSeeThrough.SelectedIndex < 0) return;
                var step = (SeeThroughStep)_cboSeeThrough.SelectedIndex;
                if (ThemeModes.StepFor(_settings.SeeThroughSteps, _settings.Theme) == step) return;
                _settings.SeeThroughSteps = ThemeModes.WithStep(_settings.SeeThroughSteps, _settings.Theme, step, ThemePanelPe);
            };
            pnlSeeThrough.Children.Add(_cboSeeThrough);
        }

        private void buildFollowWindows()
        {
            var follow = new CheckBox { Content = new Label { Content = "Follow Windows' light/dark setting" } };
            follow.SetBinding(System.Windows.Controls.Primitives.ToggleButton.IsCheckedProperty,
                new System.Windows.Data.Binding(nameof(Roda.Common.Settings.FollowWindowsMode))
                {
                    Source = _settings,
                    UpdateSourceTrigger = System.Windows.Data.UpdateSourceTrigger.PropertyChanged
                });
            follow.ToolTip = "Roda changes theme when Windows changes between light and dark (Windows mode: the taskbar and Start).";
            pnlFollowWindows.Children.Add(follow);

            var themes = _themeService.GetThemes();
            _cboWhenDark = listRow("When Windows is dark:", ThemeModes.DarkList(themes), picked =>
                _settings.ThemeWhenDark = ThemeNames.ToSaved(picked, ThemePanelPe));
            _cboWhenLight = listRow("When Windows is light:", ThemeModes.LightList(themes), picked =>
                _settings.ThemeWhenLight = ThemeNames.ToSaved(picked, ThemePanelPe));

            // 1887C: the switch and the link
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 0, 4) };
            _txtWindowsMode = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
            _btnLightDark = new Button { Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(10, 0, 0, 0) };
            _btnLightDark.ToolTip = "Switches Windows mode and App mode together; Roda takes the theme in the matching list.";
            _btnLightDark.Click += (s, e) =>
            {
                _themeService.SwitchLightDark();
                refreshThemeModes();
            };
            var link = new Hyperlink(new Run("Windows colours...")) { ToolTip = "Windows Settings, Personalisation, Colours" };
            link.Click += (s, e) =>
            {
                try { Process.Start(new ProcessStartInfo("ms-settings:colors") { UseShellExecute = true }); }
                catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning($"Settings: could not open Windows colours: {ex.Message}"); }
            };
            row.Children.Add(_txtWindowsMode);
            row.Children.Add(_btnLightDark);
            row.Children.Add(new TextBlock(link) { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 0, 0) });
            pnlFollowWindows.Children.Add(row);
        }

        private ComboBox listRow(string label, System.Collections.Generic.List<string> names, Action<string> save)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(20, 2, 0, 2) };
            // handled in code with 3as (13 Dec 2026): shown only while Follow Windows is ticked (it was live while off)
            row.SetBinding(VisibilityProperty, new System.Windows.Data.Binding(nameof(Roda.Common.Settings.FollowWindowsMode))
            {
                Source = _settings, Converter = new BooleanToVisibilityConverter(),
            });
            row.Children.Add(new TextBlock { Text = label });
            var box = new ComboBox { IsEditable = false };
            foreach (string name in names) box.Items.Add(name);
            box.SelectionChanged += (s, e) =>
            {
                if (_loadingThemeModes || !(box.SelectedItem is string picked)) return;
                save(picked);
            };
            row.Children.Add(box);
            pnlFollowWindows.Children.Add(row);
            return box;
        }

        private void refreshThemeModes()
        {
            if (_cboSeeThrough == null) return;
            _loadingThemeModes = true;
            try
            {
                SeeThroughStep step = ThemeModes.StepFor(_settings.SeeThroughSteps, _settings.Theme);
                _cboSeeThrough.SelectedIndex = (int)step;
                // 1880A; handled in code with 3as (13 Dec 2026): hidden while Off, not greyed
                chkEnableMenuBarBlur.Visibility = step != SeeThroughStep.Off ? Visibility.Visible : Visibility.Collapsed;

                selectIn(_cboWhenDark, ThemeModes.WhenDark(_settings.ThemeWhenDark));
                selectIn(_cboWhenLight, ThemeModes.WhenLight(_settings.ThemeWhenLight));

                bool light = _themeService.WindowsIsLight;
                _txtWindowsMode.Text = light ? "Windows is light now." : "Windows is dark now.";
                _btnLightDark.Content = light ? "Switch to dark" : "Switch to light";
            }
            finally
            {
                _loadingThemeModes = false;
            }
        }

        private static void selectIn(ComboBox box, string name)
        {
            object item = box.Items.Cast<object>().FirstOrDefault(i => string.Equals(i as string, name, StringComparison.OrdinalIgnoreCase));
            box.SelectedItem = item;
        }
    }
}
