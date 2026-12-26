using Roda.Common;
using Roda.DynamicDesktop.InfoStamp;
using Roda.InfoStamp;
using System;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using WinForms = System.Windows.Forms;

namespace Roda
{
    // Roda addition (6 Dec 2026, 2002C, cards 2015-2025): the Desktop page's "Information stamp" section, built in code so
    // the XAML keeps one host panel (pnlInfoStamp). On or off (2022C), where it sits (2017D), which screens (2020C), which
    // rows (2015C), and W11PPI's panel (2025D): what it does now, with the way to switch it off and to give it back.
    public partial class SettingsUI
    {
#if RODAPE
        private const bool StampPanelPe = true;
#else
        private const bool StampPanelPe = false;
#endif

        private StackPanel _stampDetails;
        private TextBlock _txtW11ppi;
        private Button _btnW11ppi;
        private bool _loadingStamp;

        private void loadInfoStamp()
        {
            pnlInfoStamp.Children.Add(new TextBlock { Text = "Info stamp", Style = TryFindResource("SettingGroupHeader") as Style });

            var on = new CheckBox
            {
                Content = new Label { Content = "Show a stamp of information about this PC on the desktop" },
                ToolTip = "The host name, network addresses, Windows, uptime, disks and more, kept up to date. Right-click the stamp to copy from it.",
                IsChecked = _settings.InfoStampOn == true,
            };
            on.Checked += (s, e) => _settings.InfoStampOn = true;   // not Click: a screen reader's toggle raises none
            on.Unchecked += (s, e) => _settings.InfoStampOn = false;
            pnlInfoStamp.Children.Add(on);

            _stampDetails = new StackPanel { Orientation = Orientation.Vertical, Margin = new Thickness(20, 0, 0, 0) };
            pnlInfoStamp.Children.Add(_stampDetails);
            buildStampSpot();
            buildStampScreens();
            buildStampRows();
            if (!StampPanelPe) buildStampW11ppi();
            _stampDetails.Visibility = _settings.InfoStampOn == true ? Visibility.Visible : Visibility.Collapsed;   // hidden while off (3as)

            PropertyChangedEventHandler changed = (s, e) =>
            {
                if (e.PropertyName == nameof(Settings.InfoStampOn))
                {
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        on.IsChecked = _settings.InfoStampOn == true;
                        _stampDetails.Visibility = _settings.InfoStampOn == true ? Visibility.Visible : Visibility.Collapsed;   // hidden while off (3as)
                    }));
                }
            };
            _settings.PropertyChanged += changed;
            Closed += (s, e) => _settings.PropertyChanged -= changed;
        }

        private void buildStampSpot()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = "Where:", ToolTip = "Always clear of the menu bar and the program panel. Roda's own pictures keep the wheel, the torch and the jugs clear on the right edge." });
            var cbo = new ComboBox { IsEditable = false };
            foreach (StampSpot spot in Enum.GetValues(typeof(StampSpot)))
                cbo.Items.Add(new ComboBoxItem { Content = StampPlacement.SpotName(spot), Tag = spot });
            StampSpot now = StampPlacement.ParseSpot(_settings.InfoStampSpot);
            cbo.SelectedItem = cbo.Items.Cast<ComboBoxItem>().First(i => (StampSpot)i.Tag == now);
            cbo.SelectionChanged += (s, e) =>
            {
                if (cbo.SelectedItem is ComboBoxItem i && i.Tag is StampSpot spot)
                    _settings.InfoStampSpot = spot == StampSpot.Auto ? null : spot.ToString();
            };
            row.Children.Add(cbo);
            _stampDetails.Children.Add(row);
        }

        private void buildStampScreens()
        {
            WinForms.Screen[] screens = WinForms.Screen.AllScreens;
            if (screens.Length < 2) return;   // one screen: nothing to choose
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = "Screens:", VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(5, 3, 5, 4) });
            var list = new StackPanel { Orientation = Orientation.Vertical };
            var all = screens.Select(s => (s.DeviceName, s.Primary)).ToList();
            int n = 0;
            foreach (WinForms.Screen s in screens.OrderBy(x => x.Bounds.X).ThenBy(x => x.Bounds.Y))
            {
                n++;
                string device = s.DeviceName;
                var box = new CheckBox
                {
                    Content = new Label { Content = $"Screen {n}{(s.Primary ? " (main)" : "")}, {s.Bounds.Width}x{s.Bounds.Height}" },
                    ToolTip = device,
                    IsChecked = StampPlacement.ShowOn(device, s.Primary, _settings.InfoStampScreens),
                };
                RoutedEventHandler changed = (o, e) => _settings.InfoStampScreens = StampPlacement.WithScreen(_settings.InfoStampScreens, all, device, box.IsChecked == true);
                box.Checked += changed;
                box.Unchecked += changed;
                list.Children.Add(box);
            }
            row.Children.Add(list);
            _stampDetails.Children.Add(row);
        }

        // 2335A (7 Dec 2026): the rows under their groups; a group's own tick ticks all its rows on or off, and shows
        // half-ticked when only some are on.
        private void buildStampRows()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(new TextBlock { Text = "Rows:", VerticalAlignment = VerticalAlignment.Top, Margin = new Thickness(5, 3, 5, 4),
                ToolTip = "Access check, unexpected restarts, disk errors, install passwords and updates show only on a PC W11PPI has set up (they read W11PPI's status files)." });
            var columns = new WrapPanel { Orientation = Orientation.Vertical, MaxHeight = 330 };
            var kindBoxes = new System.Collections.Generic.Dictionary<string, CheckBox>();
            var groupBoxes = new System.Collections.Generic.Dictionary<string, CheckBox>();

            void syncGroups()
            {
                _loadingStamp = true;   // the ticks follow the setting here; only a tick taken by the user writes it
                var hidden = StampRows.HiddenKinds(_settings.InfoStampHiddenRows);
                foreach (var kv in kindBoxes) kv.Value.IsChecked = !hidden.Contains(kv.Key);
                foreach (var kv in groupBoxes)
                {
                    var keys = StampRows.KindsOf(kv.Key).Where(kindBoxes.ContainsKey).ToList();
                    int on = keys.Count(k => !hidden.Contains(k));
                    kv.Value.IsChecked = on == keys.Count ? true : on == 0 ? false : (bool?)null;
                }
                _loadingStamp = false;
            }

            CheckBox kindBox(StampKind kind, double indent)
            {
                string key = kind.Key;
                var box = new CheckBox { Content = new Label { Content = kind.Name }, MinWidth = 240, Margin = new Thickness(indent, 0, 0, 0) };
                RoutedEventHandler changed = (o, e) =>
                {
                    if (_loadingStamp) return;
                    string next = StampRows.WithKind(_settings.InfoStampHiddenRows, key, box.IsChecked == true);
                    _settings.InfoStampHiddenRows = next.Length == 0 ? null : next;
                    syncGroups();
                };
                box.Checked += changed;
                box.Unchecked += changed;
                kindBoxes[key] = box;
                return box;
            }

            // the header's user first, then each group with its rows
            foreach (StampKind kind in StampRows.Kinds.Where(k => k.Group.Length == 0 && (!StampPanelPe || k.InPe)))
                columns.Children.Add(kindBox(kind, 0));
            foreach (string group in StampRows.Groups)
            {
                var kinds = StampRows.Kinds.Where(k => k.Group == group && (!StampPanelPe || k.InPe)).ToList();
                if (kinds.Count == 0) continue;
                var groupBox = new CheckBox { Content = new Label { Content = group, FontWeight = FontWeights.SemiBold }, MinWidth = 240 };
                RoutedEventHandler changed = (o, e) =>
                {
                    if (_loadingStamp) return;
                    // a click on a half-ticked group ticks all its rows on
                    bool show = StampRows.GroupShownAfterToggle(_settings.InfoStampHiddenRows, kinds.Select(k => k.Key), groupBox.IsChecked);
                    string next = StampRows.WithKinds(_settings.InfoStampHiddenRows, kinds.Select(k => k.Key), show);
                    _settings.InfoStampHiddenRows = next.Length == 0 ? null : next;
                    syncGroups();
                };
                groupBox.Checked += changed;
                groupBox.Unchecked += changed;
                groupBoxes[group] = groupBox;
                columns.Children.Add(groupBox);
                foreach (StampKind kind in kinds) columns.Children.Add(kindBox(kind, 20));
            }
            syncGroups();
            row.Children.Add(columns);
            _stampDetails.Children.Add(row);
        }

        private void buildStampW11ppi()
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            _txtW11ppi = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 430, VerticalAlignment = VerticalAlignment.Center };
            _btnW11ppi = new Button { Padding = new Thickness(10, 0, 10, 0), Margin = new Thickness(8, 0, 0, 0), Visibility = Visibility.Collapsed };
            _btnW11ppi.Click += async (s, e) =>
            {
                bool giveBack = _btnW11ppi.Tag as string == "on";
                _btnW11ppi.IsEnabled = false;
                await System.Threading.Tasks.Task.Run(() => InfoStampService.SwitchW11ppiPanel(giveBack));
                _btnW11ppi.IsEnabled = true;
                refreshStampW11ppi();
            };
            row.Children.Add(_txtW11ppi);
            row.Children.Add(_btnW11ppi);
            _stampDetails.Children.Add(row);
            refreshStampW11ppi();
            Activated += (s, e) => refreshStampW11ppi();
        }

        private void refreshStampW11ppi()
        {
            if (_txtW11ppi == null) return;
            PanelState state = InfoStampService.PanelStateNow();
            bool rodaSwitchedOff = File.Exists(W11ppiHandover.OffNotePath(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)));
            _btnW11ppi.Visibility = Visibility.Collapsed;
            switch (state)
            {
                case PanelState.None:
                    _txtW11ppi.Text = "W11PPI's info panel: not on this PC.";
                    break;
                case PanelState.StepsAside:
                    _txtW11ppi.Text = "W11PPI's info panel is hidden while the stamp is on, for your account only. It comes back when the stamp is off or Roda is not running.";
                    break;
                case PanelState.RunsOld:
                    _txtW11ppi.Text = "W11PPI's info panel on this PC does not know the stamp yet and will draw over the wallpaper. Switching it off is for every user on this PC (administrator).";
                    _btnW11ppi.Content = "Switch W11PPI's panel off...";
                    _btnW11ppi.Tag = "off";
                    _btnW11ppi.Visibility = Visibility.Visible;
                    break;
                case PanelState.Off:
                    _txtW11ppi.Text = rodaSwitchedOff
                        ? "W11PPI's info panel is switched off by Roda for every user on this PC. Removing Roda switches it on again."
                        : "W11PPI's info panel is switched off on this PC.";
                    if (rodaSwitchedOff)
                    {
                        _btnW11ppi.Content = "Give the panel back to W11PPI...";
                        _btnW11ppi.Tag = "on";
                        _btnW11ppi.Visibility = Visibility.Visible;
                    }
                    break;
            }
        }
    }
}
