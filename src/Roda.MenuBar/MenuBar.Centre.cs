// Roda addition (10 Dec 2026, cards 2610C, 2612B, 2616A). Licensed under the Apache License 2.0, like the rest of this
// tree. The menu bar in three parts: the left side's icon buttons and folders, the desktop button in the middle of the
// screen (its name part is the front program, 3160A), and the right side with the hardware icons. Desktop build only: RodaPE keeps its bar.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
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
                else if (e.PropertyName == nameof(Roda.Common.Settings.ShowMenuBarButtonNames)) showButtonNames(_settings.ShowMenuBarButtonNames);   // 2680A
                queueRoomCheck();   // a button ticked on or off, or its name, changes what fits
            };
            _settings.PropertyChanged += _headSettingsHandler;
            if (Screen.Primary)
            {
                // 2615A: how full the head is. 1927A: Now Playing counts as one icon, or its title would refuse every move while music plays
                StatusColumn.HeadUsedWidth = () => MenuExtrasHost.ActualWidth - _loadedMenuExtras
                    .Where(x => x.Key.ItemId == MenuBarItemOrder.NowPlaying).Sum(x => Math.Max(0, x.Value.ActualWidth - StatusColumn.ItemWidth));
                StatusColumn.HeadRoom = () => headRoom(StatusColumn.IsPinned);
            }
            _barGrid.SizeChanged += (s, e) => queueRoomCheck();
            MenuExtrasHost.SizeChanged += (s, e) => queueRoomCheck();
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
            BarIcons.SetDot(RodaMenu, spokes.RodaReady != null || spokes.UpdatesReady().Count > 0 || spokes.AppsReady > 0);
        }

        protected override System.IntPtr WndProc(System.IntPtr hwnd, int msg, System.IntPtr wParam, System.IntPtr lParam, ref bool handled)
        {
            StatusColumn.BarMessage(hwnd, msg, lParam);   // 2788B: the rail goes back on top of the bar's end
            if (msg == 0x0219 /* WM_DEVICECHANGE */ && Screen.Primary) DriveList.Shared.OnDeviceChange(wParam, lParam);   // 4319C
            return base.WndProc(hwnd, msg, wParam, lParam, ref handled);
        }

        private void OnColumnChanged() => Dispatcher.BeginInvoke(new System.Action(updateHead));

        /// <summary>12 Dec 2026: the status panel starts from a queued step, after the menu bar has made its items (seen in
        /// the Roda-Test VM: "menu bar shown", then "action centre" 3 s later). The panel's button is made only when the
        /// panel is there, so it was left out; the right side is made again once the panel has started.</summary>
        private void OnPanelStarted(object sender, System.EventArgs e) => Dispatcher.BeginInvoke(new System.Action(() =>
        {
            if (System.Windows.PresentationSource.FromVisual(this) == null) return;   // not shown yet: its own setup finds the panel
            updateHead();   // the time comes from the new panel
            StopMenuBarExtensions();
            SetupMenuBarExtensions();
            queueRoomCheck();   // the new panel has not been told yet
        }));

        private Border _head;
        private DockPanel _leftHalf;
        private System.ComponentModel.PropertyChangedEventHandler _headSettingsHandler;

        /// <summary>2789C, 3890C: where the status panel's rail runs down a screen edge (a full bar with that edge free and
        /// the panel on), the bar's end on that side keeps clear of the time at the corner (2950), open or closed, as the
        /// panel starts under the bar. With the bar at the bottom or hiding itself, the open panel covers that end and the
        /// whole panel's width is kept clear.</summary>
        private void updateHead()
        {
            if (_head == null || _centreClosed) return;
            showTime(MenuBarItemSwitches.PanelOn(_settings) && !StatusColumn.PanelIsOn(Screen.DeviceName) ? ActionCentreHost.Instance : null);
            double rail = railTakes(StatusColumn.IsOpen);
            // swapped sides: the rail is at the left edge and the bar's left half keeps clear of it instead
            _head.Margin = new Thickness(0, 0, StatusColumn.OnLeft ? 0 : rail, 0);
            _leftHalf.Margin = new Thickness(StatusColumn.OnLeft ? rail : 0, 0, 0, 0);
            queueRoomCheck();
        }

        private double railTakes(bool open)
        {
            bool belongs = StatusColumn.BelongsOn(MenuBarItemSwitches.PanelOn(_settings), IsShortBar, IsFeatureBar, StatusColumn.PanelIsOn(Screen.DeviceName));
            return belongs ? StatusColumn.BarEndTakes(open) : _time?.ActualWidth ?? 0;
        }

        private ClockPlate _time;
        private ActionCentreHost _timeFrom;

        /// <summary>4341A (25 Dec 2026): on a screen without the status panel the date and time stand at the end of the bar where
        /// the panel's screen has them. <paramref name="from"/> is the panel they come from; null takes them away.</summary>
        private void showTime(ActionCentreHost from)
        {
            if (from == _timeFrom) return;
            if (_time != null)
            {
                _timeFrom.SecondPassed -= _time.Tick;
                _barGrid.Children.Remove(_time);
                _time = null;
            }
            _timeFrom = from;
            if (from == null) return;
            _time = from.TimeForOtherBar();
            _time.HorizontalAlignment = StatusColumn.OnLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right;
            _time.SizeChanged += (s, e) => updateHead();
            from.SecondPassed += _time.Tick;
            Grid.SetColumn(_time, StatusColumn.OnLeft ? 0 : 2);
            _barGrid.Children.Add(_time);
        }

        /// <summary>The right side's room: its half of the bar, less what the status panel takes of it.</summary>
        private double headRoom(bool open) => _barGrid.ColumnDefinitions[2].ActualWidth - (StatusColumn.OnLeft ? 0 : railTakes(open));

        // 1928A: what the right side cannot hold would be cut off, so it is on the status panel's rail until it fits
        private readonly Dictionary<string, double> _itemWidths = new Dictionary<string, double>();
        private bool _centreClosed;

        // Background: after the new items' layout and their Loaded handlers, which hide the icons that are not shown
        private void queueRoomCheck() => Dispatcher.BeginInvoke(DispatcherPriority.Background, new Action(checkRoom));

        // 2680A: names that the left half has no room for leave the icons alone until there is room again (3890C)
        private void fitButtonNames()
        {
            double room = _barGrid.ColumnDefinitions[0].ActualWidth - _leftHalf.Margin.Left;
            if (!_settings.ShowMenuBarButtonNames || room <= 0) return;
            showButtonNames(true);
            UpdateLayout();
            // the menu's own width: the stack panel it is in does not limit it to the half
            if (RodaMenuBar.Children[0].DesiredSize.Width > room) showButtonNames(false);
        }

        private void checkRoom()
        {
            if (!_centreClosed) fitButtonNames();
            ActionCentreHost panel = ActionCentreHost.Instance;
            if (_centreClosed || panel == null || PresentationSource.FromVisual(this) == null) return;
            MenuExtrasHost.UpdateLayout();
            if (_barGrid.ColumnDefinitions[2].ActualWidth <= 0) return;

            Placements placed = Placements.Parse(_settings.ActionCentrePlacements);
            var items = new List<(string Id, double Width, bool CanGo)>();
            foreach (var extension in OrderedMenuBarExtensions())
            {
                string id = extension.ItemId;
                bool canGo = Enum.TryParse(id, out BarObject o) && placed.IsInMenuBar(o);
                if (_loadedMenuExtras.TryGetValue(extension, out UserControl control))
                {
                    var passing = control.Content as IPassingWidth ?? control as IPassingWidth;
                    double width = control.DesiredSize.Width - (passing?.PassingWidth ?? 0);
                    if (canGo) _itemWidths[id] = width;
                    items.Add((id, width, canGo));
                }
                else if (canGo && _noRoom.Contains(id) && !items.Any(i => i.Id == id))
                {
                    items.Add((id, _itemWidths[id], true));   // as wide as when it was last on the bar
                }
            }

            var gone = BarLayout.NoRoom(items, headRoom(StatusColumn.IsOpen));
            if (!_noRoom.SetEquals(gone))
            {
                _noRoom.Clear();
                _noRoom.UnionWith(gone);
                StopMenuBarExtensions();
                SetupMenuBarExtensions();
            }
            // 1927A: a title gives way first: the items above are counted without it. After the rebuild, which makes the item anew
            double lineWidth = MenuExtrasHost.Children.OfType<FrameworkElement>().Where(x => IdOf(x) == null).Sum(x => x.DesiredSize.Width);
            foreach (IBarTitle title in _loadedMenuExtras.Values.Select(x => x.Content).OfType<IBarTitle>())
                title.HasRoom = BarLayout.TitleFits(items, title.TitleWidth + lineWidth, headRoom(StatusColumn.IsOpen));
            if (Screen.Primary) panel.SetNoRoomOnBar(_noRoom.Select(id => (BarObject)Enum.Parse(typeof(BarObject), id)));

            List<FrameworkElement> row = MenuExtrasHost.Children.OfType<FrameworkElement>().ToList();
            bool[] lines = BarLayout.LinesShown(row.Select(x => (IdOf(x) == null, placed.GroupOfItem(IdOf(x)), x.Visibility == Visibility.Visible)).ToList());
            for (int i = 0; i < row.Count; i++)
                if (IdOf(row[i]) == null) row[i].Visibility = lines[i] ? Visibility.Visible : Visibility.Collapsed;
        }

        private void closeCentre()
        {
            _centreClosed = true;
            if (_headSettingsHandler != null) _settings.PropertyChanged -= _headSettingsHandler;
            _headSettingsHandler = null;
            showTime(null);
            ActionCentreHost.Started -= OnPanelStarted;
            StatusColumn.Changed -= OnColumnChanged;
            Spokes.SpokeManager.Instance.Changed -= OnPartsChanged;
            if (Screen.Primary)
            {
                StatusColumn.HeadUsedWidth = null;
                StatusColumn.HeadRoom = null;
            }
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
            if (_taskMenu != null) { BarIcons.MakeIconButton(_taskMenu.Root, "Tasks", new LoadBars(), names); _leftButtons.Add(_taskMenu.Root); }
            if (_settingsMenu != null) { BarIcons.MakeIconButton(_settingsMenu.Root, "Settings", IconSets.Settings, names); _leftButtons.Add(_settingsMenu.Root); }
            BarIcons.MakeIconButton(_stick.Root, "USB stick", IconSets.Stick, names);
            _leftButtons.Add(_stick.Root);
            showUpdateMark();
        }

        /// <summary>4212: the menus in the saved order, right after the Roda menu.</summary>
        private void orderLeftSide()
        {
            var menus = new Dictionary<string, MenuItem>
            {
                [MenuBarItemOrder.Programs] = ProgramsMenu, [MenuBarItemOrder.Places] = PlacesMenu, [MenuBarItemOrder.Machines] = _machinesMenu.Root,
                [MenuBarItemOrder.Tasks] = _taskMenu.Root, [MenuBarItemOrder.SettingsMenu] = _settingsMenu.Root
            };
            ItemCollection left = ((Menu)RodaMenu.Parent).Items;
            int at = left.IndexOf(_powerTools) + 1;   // the invisible item after the Roda menu
            foreach (string id in MenuBarItemOrder.Parse(_settings.MenuBarItemOrder).Where(menus.ContainsKey))
            {
                if (left.IndexOf(menus[id]) != at)
                {
                    left.Remove(menus[id]);
                    left.Insert(at, menus[id]);
                }
                at++;
            }
        }

        private readonly System.Collections.Generic.List<MenuItem> _leftButtons = new System.Collections.Generic.List<MenuItem>();

        /// <summary>2680A: the five buttons take or lose their names at once.</summary>
        private void showButtonNames(bool show)
        {
            foreach (var button in _leftButtons) BarIcons.ShowName(button, show);
        }
#endif
    }
}
