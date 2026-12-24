using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;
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
        private string _dropGroup;
        // the items (by id) the right side has no room for now; filled by MenuBar.Centre.cs
        private readonly HashSet<string> _noRoom = new HashSet<string>();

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
#if RODAPE
            stacksContainer.Visibility = IsFeatureBar ? Visibility.Collapsed : Visibility.Visible;
#endif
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

        /// <summary>3952A (21 Dec 2026): the rail's thin double line between groups, standing upright on the bar.</summary>
        private static UIElement GroupLine()
        {
            var line = new StackPanel { Orientation = Orientation.Horizontal, Height = 16, Margin = new Thickness(4, 0, 4, 0), VerticalAlignment = VerticalAlignment.Center, IsHitTestVisible = false };
            for (int i = 0; i < 2; i++)
            {
                var rule = new Border { Width = 1, Margin = new Thickness(i == 0 ? 0 : 1, 0, 0, 0) };
                rule.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
                line.Children.Add(rule);
            }
            return line;
        }

        private IEnumerable<UserControlMenuBarExtension> OrderedMenuBarExtensions()
        {
            var order = MenuBarItemOrder.Parse(_settings.MenuBarItemOrder);
            bool featureBar = IsFeatureBar;
            bool shortBar = !featureBar && IsShortBar;
            Placements placed = Placements.Parse(_settings.ActionCentrePlacements);   // 3952A: an item sits on the bar inside its group
            return _rodaApplication.MenuBarExtensions.OfType<UserControlMenuBarExtension>()
                .Select((x, i) => (x, i))
                .Where(p => !featureBar || p.x.ItemId == MenuBarItemOrder.Clock || p.x.ItemId == MenuBarItemOrder.Tray)
                .Where(p => !shortBar || p.x.ItemId == MenuBarItemOrder.Clock)
                .OrderBy(p => placed.BarGroupIndex(p.x.ItemId))
                .ThenBy(p => MenuBarItemOrder.IndexOf(order, p.x.ItemId))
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
            var arrangeItem = new MenuItem { Header = "Arrange the menu bar" };
            arrangeItem.Click += (s2, e2) => ArrangeWindow.Open(_settings);
            menu.Items.Add(arrangeItem);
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
            for (DependencyObject d = source; d != null;
                d = (d is Visual || d is System.Windows.Media.Media3D.Visual3D ? VisualTreeHelper.GetParent(d) : null) ?? LogicalTreeHelper.GetParent(d))
            {
                if (d is MenuItem || d is ButtonBase || d is TextBoxBase) return false;
                if (d is FrameworkElement fe && fe.Parent == MenuExtrasHost) return false;
                if (d == RodaMenuBarContainer) return true;
            }
            return false;
        }

        #endregion

        #region Roda menu (1902B)

        /// <summary>Roda's own commands in the Roda menu, box by box (11 Dec 2026), each box under its title. Each has a
        /// tick in Settings. "" in a box is where the extensions' own entries (Find files...) go.</summary>
        // RodaPE (1 Dec 2026, 173B, 175A): only what works in a WinPE, and no ExitRoda - in a PE it only empties the screen
        // (the panel restarts the shell; there is no Explorer to fall back to). Roda's Settings is there since 3 Dec 2026.
        // The desktop build keeps the full menu (2 Dec 2026, card 483). An item whose command says it is not available (for
        // example Windows Settings while Roda is the shell, card 484, or Exit while Roda is the shell) stays hidden.
        private static readonly (string Title, string[] Ids)[] RodaMenuBoxes =
        {
#if RODAPE
            ("Roda", new[] { "OpenRodaSettings" }),
            ("Tools", new[] { "", "ShowPowerTools", "ShowRunDialog", "StartTaskManager" }),
            ("This PC", new[] { "Restart", "ShutDown" }),
#else
            // 3022B as changed (13 Dec 2026): under the Roda card, in two columns; Check for updates, Spokes, Windows
            // Settings and Control Panel left the menu; Check this PC came with 2503C (the card says when an update is ready, 3024A)
            ("This PC", new[] { "Lock", "Sleep", "Hibernate", "SwitchUser", "LogOff", "Restart", "ShutDown" }),
            ("Roda", new[] { "OpenRodaSettings", "ShowWhatIsWhere", "OpenChangeBoard", "ExitRoda" }),
            ("Tools", new[] { "", "FindDuplicates", "CheckThisPc", "OpenStartupList", "OpenSoMe", "OpenQuaero", "ShowPowerTools", "ShowRunDialog", "StartTaskManager" }),
#endif
        };

        /// <summary>The commands in order, for the Settings list.</summary>
        public static readonly string[] RodaMenuCommandIds = RodaMenuBoxes.SelectMany(b => b.Ids).Where(id => id.Length > 0).ToArray();

        /// <summary>The icon of an entry in the Roda menu, on a 16 x 16 square; null for one without.</summary>
        private static string RodaMenuIcon(string id)
        {
            switch (id)
            {
                case "OpenRodaSettings": return "M2,5 h7 M12,5 h2 M2,11 h2 M7,11 h7 M9,5 a1.5,1.5 0 1 0 3,0 a1.5,1.5 0 1 0 -3,0 z M4,11 a1.5,1.5 0 1 0 3,0 a1.5,1.5 0 1 0 -3,0 z";
                case "ShowWhatIsWhere": return "M2,3 l4,-1 l4,1.5 l4,-1.5 v11 l-4,1.5 l-4,-1.5 l-4,1.5 z M6,2 v11 M10,3.5 v11";
                case "OpenChangeBoard": return "M2,3 h3.5 v10 h-3.5 z M6.5,3 h3 v6 h-3 z M10.5,3 h3.5 v8 h-3.5 z";
                case "ExitRoda": return "M9,2 h-5.5 v12 h5.5 M7,8 h7 M11,5 l3,3 l-3,3";
                case "RodaReady": return "M8,2 v8.5 M4.5,7 l3.5,3.5 l3.5,-3.5 M2.5,13.5 h11";
                case "": return "M6.5,1.5 a5,5 0 1 1 -0.01,0 z M10.2,10.2 L14.5,14.5";
                case "FindDuplicates": return "M2.5,4.5 h6 v8 h-6 z M7.5,2.5 h6 v8 h-2";
                case "CheckThisPc": return "M8,2 l5,2 v4 c0,3.2 -2.2,5.3 -5,6 c-2.8,-0.7 -5,-2.8 -5,-6 v-4 z M5.8,8.2 l1.6,1.6 l3,-3.2";
                case "OpenStartupList": return "M2,4 h12 M2,8 h12 M2,12 h8 M12,10.5 l2,1.5 l-2,1.5 z";
                case "OpenSoMe": return "M2,3 h12 v8 h-7 l-3,3 v-3 h-2 z";
                case "OpenQuaero": return "M2,3 h12 v10 h-12 z M2,6.5 h12 M2,10 h12 M6,3 v10";
                case "ShowRunDialog": return "M3,4 l4,4 l-4,4 M8,12 h5";
                case "StartTaskManager": return "M1.5,8 h3 l2,-5 l3,10 l2,-5 h3";
                case "Sleep": return "M13,9.5 a5.5,5.5 0 1 1 -6.5,-6.5 a4.5,4.5 0 0 0 6.5,6.5 z";
                case "Hibernate": return "M8,2 v12 M2.8,5 l10.4,6 M13.2,5 l-10.4,6";
                case "Lock": return "M4,7.5 h8 v6 h-8 z M5.5,7.5 v-2.5 a2.5,2.5 0 0 1 5,0 v2.5";
                case "LogOff": return "M8,8 a3,3 0 1 0 -0.01,0 z M2.5,14 a5.5,5 0 0 1 11,0";
                case "SwitchUser": return "M5.5,7 a2.2,2.2 0 1 0 -0.01,0 z M1.5,13.5 a4,4 0 0 1 8,0 M11.5,6 a2,2 0 1 0 -0.01,0 z M10.5,10 a3.5,3.5 0 0 1 4,3.5";
                case "Restart": return "M13.5,8 a5.5,5.5 0 1 1 -1.6,-3.9 M12.2,1.6 v3 h-3";
                case "ShutDown": return "M8,2 v6 M5,3.9 a5.3,5.3 0 1 0 6,0";
                default: return null;
            }
        }

        /// <summary>A few words on what a less obvious entry does.</summary>
        private static string RodaMenuHint(string id)
        {
            switch (id)
            {
                case "ShowWhatIsWhere": return AutoTranslate.Text("Tour of the screen");
                case "OpenChangeBoard": return AutoTranslate.Text("Cards for a project's changes");
                case "FindDuplicates": return AutoTranslate.Text("Copies, empty folders, broken files");
                case "CheckThisPc": return AutoTranslate.Text("Run Vigil checks");
                case "OpenStartupList": return AutoTranslate.Text("What starts by itself");
                case "OpenSoMe": return AutoTranslate.Text("Chat and messages");
                case "OpenQuaero": return AutoTranslate.Text("SQL on CSV files");
                case "ShowRunDialog": return AutoTranslate.Text("Start by name");
                case "StartTaskManager": return AutoTranslate.Text("See what's running");
                default: return null;
            }
        }

        private static MenuItem RodaMenuLine(string id, object header)
        {
            var item = new MenuItem { Header = header, MinHeight = 27, Padding = new Thickness(0, 5, 0, 0) };
            string data = RodaMenuIcon(id);
            if (data != null)
            {
                var icon = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse(data), Width = 16, Height = 16, StrokeThickness = 1.2, Stretch = Stretch.None,
                    StrokeLineJoin = PenLineJoin.Round, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round,
                };
                icon.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "MenuItemForeground");
                item.Icon = icon;
            }
            string hint = RodaMenuHint(id);
            if (hint != null) item.InputGestureText = hint;
            return item;
        }

#if !RODAPE
        /// <summary>3022B as changed (13 Dec 2026): the card across the top of the Roda menu, Roda's mark, its version and
        /// how it runs on this PC; under it, only while an update is ready, the line that opens Updates (3024A).</summary>
        private void AddRodaCard()
        {
            var wheel = new WheelMark();
            wheel.SetResourceReference(WheelMark.InkProperty, "MenuItemForeground");
            wheel.SetResourceReference(WheelMark.HubProperty, "Icon.WheelHub");
            var name = new TextBlock { Text = string.Format("Roda {0}", Spokes.SpokeManager.Instance.RodaVersion), FontSize = 17, FontWeight = FontWeights.SemiBold };
            var about = new TextBlock
            {
                Text = RodaCardText.Line(RodaSince, DateTime.Today, WindowsName.Value, ManagedShell.Common.Helpers.EnvironmentHelper.IsAppRunningAsShell),
                FontSize = 13, Opacity = 0.75,
            };
            var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(12, 0, 0, 0), Children = { name, about } };
            var check = new Button { Content = AutoTranslate.Text("Check for updates"), Padding = new Thickness(12, 3, 12, 3), Margin = new Thickness(14, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, Style = (Style)FindResource("RodaButton") };
            check.Click += (s, e) =>
            {
                RodaMenu.IsSubmenuOpen = false;
                _commandService.InvokeCommand("OpenRodaSettings", ("TabIdentifier", "updates:check"));
            };
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 6, 8, 6), Children = { new Viewbox { Width = 34, Height = 34, Child = wheel }, words, check } };
            var card = new MenuItem { Header = row, StaysOpenOnClick = true, Focusable = false };
            MenuBoxes.SetLead(card, true);   // 16 Dec 2026: the card heads the left column, This PC under it; Roda and Tools stand right
            RodaMenu.Items.Add(card);

            var spokes = Spokes.SpokeManager.Instance;
            string ready = RodaCardText.Ready(spokes.RodaReady, spokes.UpdatesReady().Count, spokes.AppsReady);
            if (ready == null) return;
            MenuItem line = RodaMenuLine("RodaReady", ready);
            line.FontWeight = FontWeights.SemiBold;
            line.Click += (s, e) => _commandService.InvokeCommand("OpenRodaSettings", ("TabIdentifier", "updates"));
            MenuBoxes.SetPlain(line, true);
            RodaMenu.Items.Add(line);
        }

        /// <summary>When Roda came to this PC: its folder's creation date, which an update keeps.</summary>
        private static DateTime RodaSince => System.IO.Directory.GetCreationTime(AppContext.BaseDirectory);

        private static readonly Lazy<string> WindowsName = new Lazy<string>(() =>
        {
            using var key = Microsoft.Win32.Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows NT\CurrentVersion");
            int.TryParse(key?.GetValue("CurrentBuildNumber") as string, out int build);
            return RodaCardText.WindowsName(key?.GetValue("ProductName") as string, build);
        });
#endif

        /// <summary>The heading of a box in the Roda menu.</summary>
        private static Separator RodaMenuTitle(string title)
        {
            var heading = new Separator();
            MenuBoxes.SetTitle(heading, AutoTranslate.Text(title));
            return heading;
        }

        /// <summary>A plain name for each command id, for the Settings list (the menu itself uses the command's label).</summary>
        public static string RodaMenuCommandName(string id)
        {
            switch (id)
            {
                case "OpenRodaSettings": return "Roda settings";
                case "ShowWhatIsWhere": return "What is where...";
                case "CheckThisPc": return "Check this PC";
                case "ShowPowerTools": return "Power tools";
                case "ShowRunDialog": return "Run...";
                case "StartTaskManager": return "Task Manager";
                case "Sleep": return "Sleep";
                case "Hibernate": return "Hibernate";
                case "Lock": return "Lock";
                case "LogOff": return "Sign out";
                case "SwitchUser": return "Switch user";
                case "Restart": return "Restart";
                case "ShutDown": return "Shut down";
                case "ExitRoda": return "Exit Roda";
                default: return id;
            }
        }

        private void AddOwnRodaMenuEntries()
        {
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
                var item = RodaMenuLine(null, label.Replace("_", "__"));
                item.Click += (s, e) => LaunchMenuFileEntry("Roda menu", entry.Target, entry.Arguments);
                RodaMenu.Items.Add(item);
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
            // 3952A: and the group it joins: the group of that item; the left half of a group line is the end of the group
            // before it, the right half the start of the group after it
            double x = e.GetPosition(MenuExtrasHost).X;
            Placements placed = Placements.Parse(_settings.ActionCentrePlacements);
            _dropBeforeId = null;
            _dropGroup = null;
            string lastGroup = null;
            bool found = false;
            foreach (FrameworkElement child in MenuExtrasHost.Children.OfType<FrameworkElement>())
            {
                string id = IdOf(child);
                Point left = child.TranslatePoint(new Point(0, 0), MenuExtrasHost);
                bool pointerBefore = left.X + child.ActualWidth / 2 > x;
                if (id == null)
                {
                    if (pointerBefore) break;   // a group line: the end of the group before it
                    continue;
                }
                if (id == dragged) continue;
                if (pointerBefore) { _dropBeforeId = id; _dropGroup = placed.GroupOfItem(id) ?? lastGroup; found = true; break; }
                lastGroup = placed.GroupOfItem(id) ?? lastGroup;
            }
            if (!found) _dropGroup = lastGroup;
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

            if (_dropGroup != null && Enum.TryParse(dragged, out BarObject o) && o.ToString() == dragged)
            {
                Placements placed = Placements.Parse(_settings.ActionCentrePlacements);
                placed.SetGroup(o, _dropGroup);
                if (placed.ToString() != _settings.ActionCentrePlacements) _settings.ActionCentrePlacements = placed.ToString();
            }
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
