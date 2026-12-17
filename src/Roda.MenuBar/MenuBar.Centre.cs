// Roda addition (10 Dec 2026, cards 2610C, 2612B, 2616A). Licensed under the Apache License 2.0, like the rest of this
// tree. The menu bar in three parts: the left side's icon buttons and folders, the desktop button in the middle of the
// screen (its name part is the front program, 3160A), and the right side with the hardware icons. Desktop build only: RodaPE keeps its bar.
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.MenuBar
{
    public partial class MenuBar
    {
#if !RODAPE
        private Grid _barGrid;
        private Menu _centreMenu;

        /// <summary>The desktop button's cell: it sits in the bar's middle and never moves (2612B). The bar is a grid of
        /// three: two equal halves (stars) round a middle that is as wide as the button, so the middle is the screen's
        /// middle whatever is on the left and right. The left half holds the icon buttons and the folders, the right
        /// half the right side's items (the front program's name is the desktop button's name part since 3160A).</summary>
        private void setupCentre()
        {
            if (_barGrid != null) return;
            RodaMenuBarContainer.Children.Remove(RodaMenuBar);
            RodaMenuBarContainer.Children.Remove(MenuExtrasHost);

            _barGrid = new Grid();
            _barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            _barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            _barGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

            var left = new DockPanel { LastChildFill = true };
            left.Children.Add(RodaMenuBar);
            Grid.SetColumn(left, 0);
            _leftHalf = left;

            var style = (Style)FindResource("RodaMenuBarMainContainerStyle");
            _centreMenu = new Menu { Style = style, VerticalAlignment = VerticalAlignment.Top };
            Grid.SetColumn(_centreMenu, 1);

            var right = new DockPanel { LastChildFill = true };
            // 2613A, 2789C: the right side ends where the status panel's rail begins, so its items stay clear of the rail.
            _head = new Border { HorizontalAlignment = HorizontalAlignment.Right };
            DockPanel.SetDock(_head, Dock.Right);
            MenuExtrasHost.HorizontalAlignment = HorizontalAlignment.Right;
            _head.Child = MenuExtrasHost;
            right.Children.Add(_head);
            Grid.SetColumn(right, 2);

            _barGrid.Children.Add(left);
            _barGrid.Children.Add(_centreMenu);
            _barGrid.Children.Add(right);
            RodaMenuBarContainer.Children.Add(_barGrid);

            updateHead();
            _headSettingsHandler = (s, e) =>
            {
                if (e.PropertyName == nameof(Roda.Common.Settings.EnableMenuExtraActionCenter)) updateHead();
                else if (e.PropertyName == nameof(Roda.Common.Settings.ShowMenuBarButtonNames)) applyButtonNames();   // 2680A
            };
            _settings.PropertyChanged += _headSettingsHandler;
            if (Screen.Primary) StatusColumn.HeadUsedWidth = () => MenuExtrasHost.ActualWidth;   // 2615A: how full the head is
            ActionCentreHost.Started += OnPanelStarted;
            StatusColumn.Changed += OnColumnChanged;
            Spokes.SpokeManager.Instance.Changed += OnPartsChanged;
        }

        /// <summary>3024A: a look or an update changed what is ready; the mark and the menu's card follow.</summary>
        private void OnPartsChanged(string part) => Dispatcher.BeginInvoke(new System.Action(() =>
        {
            showUpdateMark();
            ClearCommandHandlers();   // the card is built again on the next opening
        }));

        private void showUpdateMark()
        {
            var spokes = Spokes.SpokeManager.Instance;
            BarIcons.SetDot(RodaMenu, spokes.RodaReady != null || spokes.UpdatesReady().Count > 0);
        }

        protected override System.IntPtr WndProc(System.IntPtr hwnd, int msg, System.IntPtr wParam, System.IntPtr lParam, ref bool handled)
        {
            StatusColumn.BarMessage(hwnd, msg, lParam);   // 2788B: the rail goes back on top of the bar's end
            return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
        }

        private void OnColumnChanged() => Dispatcher.BeginInvoke(new System.Action(updateHead));

        /// <summary>12 Dec 2026: the status panel starts from a queued step, after the menu bar has made its items (seen in
        /// the Roda-Test VM: "menu bar shown", then "action centre" 3 s later). The panel's button is made only when the
        /// panel is there, so it was left out; the right side is made again once the panel has started.</summary>
        private void OnPanelStarted(object sender, System.EventArgs e) => Dispatcher.BeginInvoke(new System.Action(() =>
        {
            if (System.Windows.PresentationSource.FromVisual(this) == null) return;   // not shown yet: its own setup finds the panel
            StopMenuBarExtensions();
            SetupMenuBarExtensions();
        }));

        private Border _head;
        private DockPanel _leftHalf;
        private System.ComponentModel.PropertyChangedEventHandler _headSettingsHandler;

        /// <summary>2789C, 2795B: where the status panel's rail runs down the right edge (a full bar with a free right edge and
        /// the panel on), the right side ends where the rail begins: 60 DIP from the edge, and the whole panel's width
        /// while it is open, so the arrow stays just left of the rail and can close it. Closed, a time wider than the rail
        /// (2950) pushes it further left.</summary>
        private void updateHead()
        {
            if (_head == null) return;
            bool belongs = StatusColumn.BelongsOn(MenuBarItemSwitches.PanelOn(_settings), IsShortBar, IsFeatureBar, StatusColumn.PanelEdgeIsFreeFor(Screen.DeviceName));
            double rail = belongs ? (StatusColumn.IsOpen ? StatusColumn.PanelWidth : StatusColumn.CornerWidth) : 0;
            // swapped sides: the rail is at the left edge and the bar's left half keeps clear of it instead
            _head.Margin = new Thickness(0, 0, StatusColumn.OnLeft ? 0 : rail, 0);
            _leftHalf.Margin = new Thickness(StatusColumn.OnLeft ? rail : 0, 0, 0, 0);
        }

        private void closeCentre()
        {
            if (_headSettingsHandler != null) _settings.PropertyChanged -= _headSettingsHandler;
            _headSettingsHandler = null;
            ActionCentreHost.Started -= OnPanelStarted;
            StatusColumn.Changed -= OnColumnChanged;
            Spokes.SpokeManager.Instance.Changed -= OnPartsChanged;
            if (Screen.Primary) StatusColumn.HeadUsedWidth = null;
        }

        /// <summary>2616A: every item on the left side is an icon button, about 30 DIP, in a thin box; the name is the
        /// tooltip.</summary>
        private void iconifyLeftSide()
        {
            bool names = _settings.ShowMenuBarButtonNames;   // 2680A: off by default
            _leftButtons.Clear();
            BarIcons.MakeWheelButton(RodaMenu, "Roda menu", names);
            _leftButtons.Add(RodaMenu);
            BarIcons.MakeIconButton(ProgramsMenu, DisplayString.sProgramsMenu, IconSets.Programs, names);
            _leftButtons.Add(ProgramsMenu);
            BarIcons.MakeIconButton(PlacesMenu, DisplayString.sPlacesMenu, IconSets.Places, names);
            _leftButtons.Add(PlacesMenu);
            if (_machinesMenu != null) { BarIcons.MakeIconButton(_machinesMenu.Root, "Machines", IconSets.Machines, names); _leftButtons.Add(_machinesMenu.Root); }
            if (_settingsMenu != null) { BarIcons.MakeIconButton(_settingsMenu.Root, "Settings", IconSets.Settings, names); _leftButtons.Add(_settingsMenu.Root); }
            showUpdateMark();
        }

        private readonly System.Collections.Generic.List<MenuItem> _leftButtons = new System.Collections.Generic.List<MenuItem>();

        /// <summary>2680A: the setting changed; the five buttons take or lose their names at once.</summary>
        private void applyButtonNames()
        {
            foreach (var button in _leftButtons) BarIcons.ShowName(button, _settings.ShowMenuBarButtonNames);
        }
#endif
    }
}
