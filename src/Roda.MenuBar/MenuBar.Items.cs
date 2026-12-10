using Roda.ActionCentre;
using Roda.Common;
using Roda.Infrastructure.ObjectModel;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.MenuBar
{
    // Roda addition (6 Dec 2026): the right side's items.
    // 1900B: right-click an empty part of the bar for the same switches as the "Menu bar items" list, and
    //        "Menu bar settings..." at the bottom.
    // 1901C: the right side follows the saved order (MenuBarItemOrder); drag an item along the bar to move it. The
    //        movable five (with the action centre on) keep their own drag (bar <-> panel); dropped on the bar they also
    //        take the place in the row where they land.
    // 1905C: a short bar (a screen set to Short) shows the clock only on the right.
    public partial class MenuBar
    {
        private const string ItemDragFormat = "Roda.MenuBarItem";

        private Point? _itemDragStart;
        private FrameworkElement _itemDragChild;
        private string _dropBeforeId;
        private bool _dropBeforeKnown;

        private bool IsShortBar =>
            Screen != null && !Screen.Primary &&
            MenuBarScreenModes.ModeFor(_settings.MenuBarScreenModes, Screen.DeviceName, false, _settings.EnableMenuBarMultiMon) == MenuBarScreenMode.Short;

        /// <summary>2119A (7 Dec 2026): the bar of a feature desktop's screen is short: the Roda menu, the clock and the
        /// tray, without Programs, Places or the stacks. The feature desktop's own bar sits under it (2142A).</summary>
        private bool IsFeatureBar => Screen != null && ScreenRoles.IsFeature(Screen.DeviceName);

        private void ScreenRoles_Changed(object sender, EventArgs e) => Dispatcher.BeginInvoke(new Action(() =>
        {
            setupProgramsMenu();
            setupPlacesMenu();
            setupMachinesMenu();   // 2120
            stacksContainer.Visibility = IsFeatureBar ? Visibility.Collapsed : Visibility.Visible;
#if !RODAPE
            updateHead();   // 2613A: a feature desktop's bar has no column
#endif
            StopMenuBarExtensions();
            SetupMenuBarExtensions();
        }));

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool ShowWindow(IntPtr hwnd, int cmd);

        /// <summary>2245B (7 Dec 2026): on a games screen the bar steps aside while a game is in front, and comes back
        /// when the library is in front or the pointer rests at the top edge. Only hidden, never closed: its place on
        /// the screen stays reserved, so nothing moves when it comes back.</summary>
        private void ScreenRoles_BarsAside(string deviceName, bool aside) => Dispatcher.BeginInvoke(new Action(() =>
        {
            if (Screen == null || !string.Equals(Screen.DeviceName, deviceName, StringComparison.OrdinalIgnoreCase)) return;
            IntPtr hwnd = new System.Windows.Interop.WindowInteropHelper(this).Handle;
            if (hwnd != IntPtr.Zero) ShowWindow(hwnd, aside ? 0 /* hide */ : 4 /* show, no activate */);
        }));

        private IEnumerable<UserControlMenuBarExtension> OrderedMenuBarExtensions()
        {
            var order = MenuBarItemOrder.Parse(_settings.MenuBarItemOrder);
            bool featureBar = IsFeatureBar;
            bool shortBar = !featureBar && IsShortBar;
            return _rodaApplication.MenuBarExtensions.OfType<UserControlMenuBarExtension>()
                .Select((x, i) => (x, i))
                .Where(p => !featureBar || p.x.ItemId == MenuBarItemOrder.Clock || p.x.ItemId == MenuBarItemOrder.Tray)
                .Where(p => !shortBar || p.x.ItemId == MenuBarItemOrder.Clock)
                .OrderBy(p => MenuBarItemOrder.IndexOf(order, p.x.ItemId))
                .ThenBy(p => p.i)
                .Select(p => p.x)
                .ToList();
        }

        private void SetupMenuBarItemsUi()
        {
            RodaMenuBarContainer.MouseRightButtonUp += OnBarRightButtonUp;

            MenuExtrasHost.PreviewMouseLeftButtonDown += OnItemPreviewMouseDown;
            MenuExtrasHost.PreviewMouseLeftButtonUp += (s, e) => { _itemDragStart = null; _itemDragChild = null; };
            MenuExtrasHost.PreviewMouseMove += OnItemPreviewMouseMove;

            // after the window's own object-drop handlers (they mark the event handled), so handledEventsToo
            AllowDrop = true;
            AddHandler(DragDrop.PreviewDragOverEvent, new DragEventHandler(OnItemDragOver), true);
            AddHandler(DragDrop.PreviewDropEvent, new DragEventHandler(OnItemDrop), true);
        }

        #region Right-click menu (1900B)

        private void OnBarRightButtonUp(object sender, MouseButtonEventArgs e)
        {
            if (e.Handled || !IsEmptyPartOfBar(e.OriginalSource as DependencyObject)) return;

            var menu = new ContextMenu();
            foreach (MenuBarItemSwitch sw in MenuBarItemSwitches.For(_settings))
            {
                string header = sw.Kind == MenuBarItemSwitchKind.Place ? $"{sw.Label} in the menu bar" : sw.Label;
                if (!sw.Available) header += " (" + sw.Note + ")";
                var item = new MenuItem { Header = header, IsCheckable = true, IsChecked = sw.On, IsEnabled = sw.Available };
                MenuBarItemSwitch captured = sw;
                item.Click += (s2, e2) => captured.Set(item.IsChecked);
                menu.Items.Add(item);
            }
            menu.Items.Add(new Separator());
            // Roda addition (7 Dec 2026, 1960C): "Make this screen a feature desktop" (desktop build; empty in RodaPE)
            if (ScreenRoles.FillScreenMenu != null && Screen != null)
            {
                int before = menu.Items.Count;
                ScreenRoles.FillScreenMenu(menu, Screen.DeviceName);
                if (menu.Items.Count > before) menu.Items.Add(new Separator());
            }
            var settingsItem = new MenuItem { Header = "Menu bar settings..." };
            settingsItem.Click += (s2, e2) => _settingsUiService.Show("menubar");
            menu.Items.Add(settingsItem);

            menu.PlacementTarget = this;
            menu.Placement = PlacementMode.MousePoint;
            menu.IsOpen = true;
            e.Handled = true;
        }

        /// <summary>True when the click was on the bar itself, not on a menu, an item or a stack.</summary>
        private bool IsEmptyPartOfBar(DependencyObject source)
        {
            for (DependencyObject d = source; d != null; d = VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d))
            {
                if (d is MenuItem || d is ButtonBase || d is TextBoxBase) return false;
                if (d is FrameworkElement fe && fe.Parent == MenuExtrasHost) return false;
                if (d == RodaMenuBarContainer) return true;
            }
            return false;
        }

        #endregion

        #region Roda menu (1902B)

        /// <summary>Roda's own commands in the Roda menu, in order; "" is a separator. Each has a tick in Settings.</summary>
        public static readonly string[] RodaMenuCommandIds =
        {
#if RODAPE
            // RodaPE change: "AboutRoda", "CheckForUpdates" and their separator removed (not registered in RodaPE).
            // RodaPE change (1 Dec 2026, 173B): only what works in a WinPE. Dropped: OpenAppGrabber,
            // OpenControlPanel, OpenWindowsSettings, Sleep, Hibernate, Lock, LogOff.
            // RodaPE change (1 Dec 2026, 175A): ExitRoda dropped too - in a PE it only empties the screen (the
            // panel restarts the shell; there is no Explorer to fall back to).
            // Roda change (3 Dec 2026): Roda's own Settings is back (Erlend), so the RodaBar switches (841A, 842B)
            // and the other look settings can be changed in the PE. Its shell-change part is hidden in the PE build
            // (SettingsUI). Changes live in X:'s RAM and are gone after a reboot.
            "OpenRodaSettings",
            "",
            "ShowRunDialog",
            "StartTaskManager",
            "",
            "Restart",
            "ShutDown"
#else
            // Roda change (2 Dec 2026, card 483): the desktop build keeps the full menu (the short list above was
            // the PE's, and the desktop build had lost Sleep, Lock, Sign out and the settings with it). An item
            // whose command says it is not available (for example Windows Settings while Roda is the shell,
            // card 484, or Exit while Roda is the shell) stays hidden as before.
            "OpenRodaSettings",
            "OpenWindowsSettings",
            "OpenControlPanel",
            "ShowWhatIsWhere",   // Roda addition (6 Dec 2026, 2012)
            "CheckForUpdates",   // Roda addition (7 Dec 2026, 2315C): opens Settings at Updates
            "OpenSpokes",        // Roda addition (10 Dec 2026, 2621A): opens Settings at Spokes
            "",
            "ShowRunDialog",
            "StartTaskManager",
            "",
            "Sleep",
            "Hibernate",
            "Lock",
            "LogOff",
            "Restart",
            "ShutDown",
            "",
            "ExitRoda"
#endif
        };

        /// <summary>A plain name for each command id, for the Settings list (the menu itself uses the command's label).</summary>
        public static string RodaMenuCommandName(string id)
        {
            switch (id)
            {
                case "OpenRodaSettings": return "Roda Settings";
                case "OpenWindowsSettings": return "Windows Settings";
                case "OpenControlPanel": return "Control Panel";
                case "ShowWhatIsWhere": return "What is where...";
                case "CheckForUpdates": return "Check for updates";
                case "OpenSpokes": return "Spokes...";
                case "ShowRunDialog": return "Run...";
                case "StartTaskManager": return "Task Manager";
                case "Sleep": return "Sleep";
                case "Hibernate": return "Hibernate";
                case "Lock": return "Lock";
                case "LogOff": return "Sign out";
                case "Restart": return "Restart";
                case "ShutDown": return "Shut down";
                case "ExitRoda": return "Exit Roda";
                default: return id;
            }
        }

        private void AddOwnRodaMenuEntries()
        {
            int before = RodaMenu.Items.Count;
            foreach (string line in _settings.RodaMenuEntries)
            {
                RodaMenuEntry entry = RodaMenuEntry.Parse(line);
                if (entry.IsSeparator)
                {
                    RodaMenu.Items.Add(new Separator());
                    continue;
                }
                if (string.IsNullOrWhiteSpace(entry.Target)) continue;
                string label = string.IsNullOrWhiteSpace(entry.Label) ? System.IO.Path.GetFileNameWithoutExtension(entry.Target) : entry.Label;
                var item = new MenuItem { Header = label.Replace("_", "__") };
                item.Click += (s, e) => LaunchMenuFileEntry("Roda menu", entry.Target, entry.Arguments);
                RodaMenu.Items.Add(item);
            }
            if (RodaMenu.Items.Count > before && !(RodaMenu.Items[RodaMenu.Items.Count - 1] is Separator))
            {
                RodaMenu.Items.Add(new Separator());
            }
        }

        #endregion

        #region Drag along the bar (1901C)

        private string IdOf(FrameworkElement child)
        {
            foreach (var pair in _loadedMenuExtras)
            {
                if (pair.Value == child) return pair.Key.ItemId;
            }
            return null;
        }

        private FrameworkElement ChildOf(DependencyObject source)
        {
            for (DependencyObject d = source; d != null; d = VisualTreeHelper.GetParent(d) ?? LogicalTreeHelper.GetParent(d))
            {
                if (d is FrameworkElement fe && MenuExtrasHost.Children.Contains(fe)) return fe;
                if (d == MenuExtrasHost) return null;
            }
            return null;
        }

        private void OnItemPreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            _itemDragChild = ChildOf(e.OriginalSource as DependencyObject);
            _itemDragStart = _itemDragChild == null ? (Point?)null : e.GetPosition(this);
        }

        private void OnItemPreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (_itemDragStart == null || _itemDragChild == null || e.LeftButton != MouseButtonState.Pressed) return;
            Vector d = e.GetPosition(this) - _itemDragStart.Value;
            if (Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance * 2 &&
                Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance * 2) return;

            FrameworkElement child = _itemDragChild;
            _itemDragStart = null;
            _itemDragChild = null;

            string id = IdOf(child);
            if (id == null) return;
            // the movable five, with the action centre on, start their own drag (they can also go to the panel)
            if (MenuBarItemSwitches.PanelOn(_settings) && Enum.TryParse(id, out BarObject _)) return;

            CloseSubmenus(child);
            Mouse.Capture(null);
            DragDrop.DoDragDrop(child, new DataObject(ItemDragFormat, id), DragDropEffects.Move);
        }

        private static void CloseSubmenus(DependencyObject root)
        {
            if (root is MenuItem mi && mi.IsSubmenuOpen) mi.IsSubmenuOpen = false;
            int n = VisualTreeHelper.GetChildrenCount(root);
            for (int i = 0; i < n; i++) CloseSubmenus(VisualTreeHelper.GetChild(root, i));
        }

        private void OnItemDragOver(object sender, DragEventArgs e)
        {
            string dragged = DraggedId(e.Data);
            if (dragged == null) return;

            // the item the drop goes before: the first other item whose middle is right of the pointer
            double x = e.GetPosition(MenuExtrasHost).X;
            _dropBeforeId = null;
            foreach (FrameworkElement child in MenuExtrasHost.Children.OfType<FrameworkElement>())
            {
                string id = IdOf(child);
                if (id == null || id == dragged) continue;
                Point left = child.TranslatePoint(new Point(0, 0), MenuExtrasHost);
                if (left.X + child.ActualWidth / 2 > x) { _dropBeforeId = id; break; }
            }
            _dropBeforeKnown = true;

            if (e.Data.GetDataPresent(ItemDragFormat))
            {
                e.Effects = DragDropEffects.Move;
                e.Handled = true;
            }
        }

        private void OnItemDrop(object sender, DragEventArgs e)
        {
            string dragged = DraggedId(e.Data);
            if (dragged == null || !_dropBeforeKnown) return;
            _dropBeforeKnown = false;
            if (_dropBeforeId == dragged) return;

            string order = MenuBarItemOrder.MoveBefore(_settings.MenuBarItemOrder, dragged, _dropBeforeId);
            if (order != MenuBarItemOrder.Format(MenuBarItemOrder.Parse(_settings.MenuBarItemOrder)))
            {
                _settings.MenuBarItemOrder = order;
            }
            e.Handled = true;
        }

        private static string DraggedId(IDataObject data)
        {
            if (data.GetDataPresent(ItemDragFormat)) return data.GetData(ItemDragFormat) as string;
            if (data.GetDataPresent(BarObjectUi.DragFormat)) return data.GetData(BarObjectUi.DragFormat) as string;
            return null;
        }

        #endregion
    }
}
