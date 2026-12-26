using Roda.ActionCentre;
using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Application.Structs;
using Roda.Common;
using ManagedShell;
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using Roda.Infrastructure.ObjectModel;
using ManagedShell.AppBar;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using ManagedShell.Common.Enums;
using System.Windows.Threading;
using ManagedShell.ShellFolders;
using Microsoft.Extensions.Hosting;
using Roda.Infrastructure.Services;
using System.Collections.Generic;

namespace Roda.MenuBar
{
    public partial class MenuBar : RodaAppBarWindow, IMenuBar
    {
        internal readonly IAppGrabber _appGrabber;
        private readonly IApplicationUpdateService _applicationUpdateService;
        private readonly ISettingsUIService _settingsUiService;
        internal readonly ICommandService _commandService;
        internal readonly IHost _host;
        private readonly Settings _settings;
        private readonly AppBarEventService _appBarEventService;
        private readonly Dictionary<INotifyPropertyChanged, PropertyChangedEventHandler> _commandPropertyChangedHandlers = new Dictionary<INotifyPropertyChanged, PropertyChangedEventHandler>();
        private readonly Dictionary<UserControlMenuBarExtension, UserControl> _loadedMenuExtras = new Dictionary<UserControlMenuBarExtension, UserControl>();

        private bool isRodaMenuInitialized;
        private bool isPlacesMenuInitialized;
        private MenuBarShadow shadow;
        private System.Collections.ObjectModel.ObservableCollection<FullScreenApp> _fullScreenApps;              // card 427
        private System.Collections.Specialized.NotifyCollectionChangedEventHandler _fullScreenAppsChanged; // card 427

        #region Switching menus on the bar
        // Roda change (12 Dec 2026, the owner: "the program menu is super slippery"): while a menu is open, WPF opens the
        // menu of every other button the pointer crosses on the bar; on the way from Programs to its right-hand columns
        // that was Places, so Programs vanished. Another button's menu now opens only once the pointer rests on it.
        private const int MenuSwitchDelayMs = 250;
        private const int MenuSwitchClickMs = 500;
        private static readonly DispatcherTimer _menuSwitchTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(MenuSwitchDelayMs) };
        private static MenuItem _menuSwitchPending;
        private static MenuItem _menuSwitchLetThrough;
        private static MenuItem _menuSwitched;   // whose menu the rest opened last, and when
        private static long _menuSwitchedAt;

        static MenuBar()
        {
            _menuSwitchTimer.Tick += MenuSwitchTimer_Tick;
            EventManager.RegisterClassHandler(typeof(MenuItem), Mouse.MouseEnterEvent, new MouseEventHandler(BarItem_MouseEnter));
            EventManager.RegisterClassHandler(typeof(MenuItem), Mouse.MouseLeaveEvent, new MouseEventHandler(BarItem_MouseLeave));
            EventManager.RegisterClassHandler(typeof(MenuItem), Mouse.PreviewMouseDownEvent, new MouseButtonEventHandler(BarItem_PreviewMouseDown));
            EventManager.RegisterClassHandler(typeof(MenuItem), MenuItem.SubmenuOpenedEvent, new RoutedEventHandler(BarMenu_Opened));
        }

        /// <summary>Runs before WPF's own handling: a bar button entered while another button's menu is open waits.</summary>
        private static void BarItem_MouseEnter(object sender, MouseEventArgs e)
        {
            if (!(sender is MenuItem item) || ReferenceEquals(item, _menuSwitchLetThrough) || !IsOtherMenuOpen(item)) return;
            e.Handled = true;
            _menuSwitchPending = item;
            _menuSwitchTimer.Stop();
            _menuSwitchTimer.Start();
        }

        private static void BarItem_MouseLeave(object sender, MouseEventArgs e)
        {
            if (!ReferenceEquals(sender, _menuSwitchPending)) return;
            _menuSwitchPending = null;
            _menuSwitchTimer.Stop();
        }

        /// <summary>A click on another button opens its menu (3153A). WPF opens it as the button takes the focus, and closes it again
        /// with the same press; the click that comes just after the rest has opened it would close it too.</summary>
        private static void BarItem_PreviewMouseDown(object sender, MouseButtonEventArgs e)
        {
            var item = (MenuItem)sender;
            if (!new Rect(item.RenderSize).Contains(e.GetPosition(item))) return;   // on a line of its menu
            bool justOpened = item.IsSubmenuOpen && ReferenceEquals(item, _menuSwitched) && Environment.TickCount64 - _menuSwitchedAt < MenuSwitchClickMs;
            _menuSwitched = null;
            if (!justOpened && !IsOtherMenuOpen(item)) return;
            _menuSwitchPending = null;
            _menuSwitchTimer.Stop();
            if (e.ChangedButton != MouseButton.Left || item.Role != MenuItemRole.TopLevelHeader) return;
            e.Handled = true;
            if (justOpened) return;   // its search box has the keyboard
            item.Focus();
            item.IsSubmenuOpen = true;
        }

        private static bool IsOtherMenuOpen(MenuItem item) =>
            ItemsControl.ItemsControlFromItemContainer(item) is Menu menu && GetWindow(menu) is MenuBar
            && Enumerable.Range(0, menu.Items.Count).Any(i => menu.ItemContainerGenerator.ContainerFromIndex(i) is MenuItem other && other != item && other.IsSubmenuOpen);

        /// <summary>The pointer has rested on the button: WPF gets the mouse-enter it was kept from, and switches.</summary>
        private static void MenuSwitchTimer_Tick(object sender, EventArgs e)
        {
            _menuSwitchTimer.Stop();
            MenuItem item = _menuSwitchPending;
            _menuSwitchPending = null;
            if (item == null || !item.IsMouseOver) return;
            _menuSwitched = item;
            _menuSwitchedAt = Environment.TickCount64;
            _menuSwitchLetThrough = item;
            try { item.RaiseEvent(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = Mouse.MouseEnterEvent }); }
            finally { _menuSwitchLetThrough = null; }
        }
        #endregion

        #region See-through system menus
        /// <summary>2880A 2881A 2882A (12 Dec 2026): a menu dropping from the bar gets Windows' blur behind it while the theme
        /// is see-through and "Blur behind" is on (SurfaceGlass); its ground comes from the theme (MenuDropBack).</summary>
        private static void BarMenu_Opened(object sender, RoutedEventArgs e)
        {
            if (!(sender is MenuItem item) || !ReferenceEquals(e.OriginalSource, item) || item.Role != MenuItemRole.TopLevelHeader) return;
            if (!(GetWindow(item) is MenuBar) || !(item.Template?.FindName("SubMenuPopup", item) is Popup popup)
                || !(item.Template.FindName("SubMenuBorder", item) is Border menu)) return;
            item.Dispatcher.BeginInvoke(DispatcherPriority.Loaded, new Action(() => SurfaceGlass.UnderMenu(popup, menu)));
        }
        #endregion

        public MenuBar(IRodaApplication rodaApplication, AppBarEventService appBarEventService, ShellManager shellManager, IWindowManager windowManager, IHost host, IAppGrabber appGrabber, IApplicationUpdateService applicationUpdateService, ISettingsUIService settingsUiService, ICommandService commandService, Settings settings, AppBarScreen screen, AppBarEdge edge, AppBarMode mode) : base(rodaApplication, shellManager, windowManager, screen, edge, mode, StatusColumn.MenuBarHeight)
        {
            _appBarEventService = appBarEventService;
            _appGrabber = appGrabber;
            _applicationUpdateService = applicationUpdateService;
            _settingsUiService = settingsUiService;
            _commandService = commandService;
            _host = host;
            _settings = settings;

            object menuBarWindowAllowsTransparencyResource = TryFindResource("MenuBarWindowAllowsTransparency");
            if (menuBarWindowAllowsTransparencyResource is bool resourceValue)
                AllowsTransparency = resourceValue;

            InitializeComponent();
            Roda.ActionCentre.SurfaceGlass.Follow(this, SetBlur);   // 1878B (6 Dec 2026): blur follows the theme service

#if !RODAPE
            _tasks = shellManager.Tasks;
            // Roda change (5 Dec 2026, 1765): an object dragged out of the action centre can be dropped on the bar
            Roda.ActionCentre.BarObjectUi.AcceptDrops(this, Roda.ActionCentre.BarPlace.MenuBar);
#endif
            SetupMenuBarItemsUi(); // Roda addition (6 Dec 2026, 1900B, 1901C): right-click menu, drag along the bar
#if !RODAPE
            // Roda addition (10 Dec 2026, ROADMAP 3ad): the program panel's Android room, once per Roda
            try { AndroidRoomService.Start(settings, appGrabber); }
            catch (Exception ex) { ShellLogger.Warning($"MenuBar: the Android room did not start: {ex.Message}"); }
            // Roda addition (11 Dec 2026, 2740A): the Phone room, next to it
            try { PhoneRoomService.Start(settings); }
            catch (Exception ex) { ShellLogger.Warning($"MenuBar: the Phone room did not start: {ex.Message}"); }
            Roda.ActionCentre.SendPlaces.Read = SendPlaceList.ReadAsync;   // 4258A: the drop slot's names
#endif

            // RodaPE change (1 Dec 2026): log when the bar hides or shows, to tell a hidden bar (full-screen detection)
            // from a hung one (the keyboard list "brought the whole bar down" in the PE, with the process still alive).
            // RodaPE change (2 Dec 2026, card 434A): this line and the full-screen line below are at Debug level now.
            IsVisibleChanged += (s, e) => ShellLogger.Debug($"MenuBar: visible = {e.NewValue}");
            try
            {
                // full-screen detection hides/lowers the bars: log every change, with the window's title
                // RodaPE change (2 Dec 2026, card 427): the handler is kept and removed in CustomClosing; before, every
                // display change left the old bar hooked to the shared list (kept alive, and logging).
                _fullScreenApps = shellManager.FullScreenHelper.FullScreenApps;
                _fullScreenAppsChanged = (s, e) =>
                {
                    string titles = string.Join(" | ", _fullScreenApps.Select(a => a?.ToString() ?? "?"));
                    ShellLogger.Debug($"MenuBar: full-screen apps now {_fullScreenApps.Count}: {titles}");
                };
                _fullScreenApps.CollectionChanged += _fullScreenAppsChanged;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"MenuBar: cannot watch full-screen apps: {ex.Message}");
            }

            AutoHideShowDelayMs = _settings.AutoHideShowDelayMs;
            RequiresScreenEdge = true;

            setupChildren();

            _settings.PropertyChanged += Settings_PropertyChanged;

            // Set element that should be transformed for auto-hide
            AutoHideElement = MenuBarWindow;
        }

#if RODAPE
        private StacksContainer stacksContainer;
#endif

        private void setupChildren()
        {
            // 2590A (10 Dec 2026): the left items are flat at rest, a box only under the pointer and while open
            foreach (MenuItem left in new[] { RodaMenu, ProgramsMenu, PlacesMenu, AboutMenu }) Roda.Common.FlatMenuButton.Apply(left);
#if !RODAPE
            setupCentre();   // Roda addition (10 Dec 2026, 2612B): left, middle (the desktop button) and right
#endif
#if RODAPE
            stacksContainer = new StacksContainer { MenuBar = this };
            RodaMenuBarContainer.Children.Add(stacksContainer);
#endif
            programsMenuControl.MenuBar = this;
            programsMenuControl.Prepare();   // Roda (8 Dec 2026, 2370C): built at start, hidden, so the first open is instant

            setupPlacesMenu();
            setupProgramsMenu();
            ScreenRoles.Changed += ScreenRoles_Changed;   // 2119A: a feature screen's bar is short
            ScreenRoles.BarsAside += ScreenRoles_BarsAside;   // 2245B: steps aside while a game is in front
#if RODAPE
            stacksContainer.Visibility = IsFeatureBar ? Visibility.Collapsed : Visibility.Visible;
#endif
            setupMachinesMenu();
            setupTaskMenu();
            setupSettingsMenu();
            setupStickButton();   // Roda addition (25 Dec 2026, 4319C)
            setupDesktopMenu();   // Roda addition (7 Dec 2026, 1824B, 2195A): in the middle since 10 Dec (2610C)
            setupFrontProgramMenu();   // Roda addition (10 Dec 2026, 1925A): right of the middle since 10 Dec (2612B)
            setupPowerTools();   // Roda addition (22 Dec 2026, 3986A)
#if !RODAPE
            iconifyLeftSide();   // Roda addition (10 Dec 2026, 2616A)
            orderLeftSide();
            FolderStrip.Start();   // Roda addition (25 Dec 2026, 4254A): folders beside other programs' Open and Save boxes
#endif
        }

#if !RODAPE
        private MachinesMenu _machinesMenu;
        private TaskMenu _taskMenu;
        private SettingsMenu _settingsMenu;
        private StickButton _stick;
        private HotKey _settingsMenuHotKey;
#endif

        /// <summary>4319C: after the menus on the left; there only while a stick is in. Not on a feature desktop's short bar.</summary>
        private void setupStickButton()
        {
#if !RODAPE
            if (_stick == null)
            {
                _stick = new StickButton(DriveList.Shared, root => _commandService.InvokeCommand("OpenLocationInWindow", ("Path", root)));
                _stick.Root.IsVisibleChanged += (s, e) => queueRoomCheck();
                ((Menu)RodaMenu.Parent).Items.Add(_stick.Root);
                DriveList.Shared.Read();
            }
            _stick.Wanted = !IsFeatureBar;
#endif
        }

        // Roda addition (7 Dec 2026, 2040A): the word menu "Settings" right after Machines (or after Places, the About
        // menu here, while Machines is not on the bar), before the stacks. Its tick is EnableSettingsMenu; its key
        // (1906A, off by default) is held by the main screen's bar. Not in RodaPE (2050).
        private void setupSettingsMenu()
        {
#if !RODAPE
            if (_settingsMenu == null)
            {
                _settingsMenu = new SettingsMenu(_settings);
                Roda.Common.FlatMenuButton.Apply(_settingsMenu.Root);   // 2590A
                if (AboutMenu.Parent is Menu left)
                {
                    int after = _machinesMenu != null && left.Items.Contains(_machinesMenu.Root)
                        ? left.Items.IndexOf(_machinesMenu.Root)
                        : left.Items.IndexOf(AboutMenu);
                    left.Items.Insert(after + 1, _settingsMenu.Root);
                }
                if (Screen.Primary)
                {
                    // developer tools: "/ctl settingsmenu open|close|state|type|submenu" opens this bar's menu (1804A)
                    var menu = _settingsMenu;
                    SettingsMenuHost.Control = (action, text) => menu.Control(action, text, OpenSettingsMenu);
                }
            }
            _settingsMenu.Root.Visibility = _settings.EnableSettingsMenu ? Visibility.Visible : Visibility.Collapsed;
            registerSettingsMenuHotKey();
#endif
        }

#if !RODAPE
        private void OpenSettingsMenu()
        {
            if (_settingsMenu == null || !_settings.EnableSettingsMenu) return;
            MenuKeyboard.Take(_settingsMenu.Root);
            UnAutoHideBeforeAction(() => _settingsMenu.Root.IsSubmenuOpen = true);
        }

        private void registerSettingsMenuHotKey()
        {
            if (!Screen.Primary) return;
            HotKeyManager.UnregisterHotKey(_settingsMenuHotKey);
            _settingsMenuHotKey = null;
            if (_settingsMenu != null && _settings.EnableSettingsMenu && _settings.EnableSettingsMenuHotKey)
            {
                _settingsMenuHotKey = HotKeyManager.RegisterHotKey(_settings.SettingsMenuHotKey,
                    k => _settingsMenu?.Toggle(OpenSettingsMenu), "Settings menu");
            }
            HotKeyStatus.Report(HotKeyStatus.SettingsMenu, _settingsMenuHotKey);
        }
#endif

        // Roda addition (21 Dec 2026): the word menu "Tasks" right after Machines (or after Places, the About menu here, while
        // Machines is not on the bar), before Settings. Its tick is EnableTaskMenu. Not in RodaPE.
        private void setupTaskMenu()
        {
#if !RODAPE
            if (_taskMenu == null)
            {
                _taskMenu = new TaskMenu();
                Roda.Common.FlatMenuButton.Apply(_taskMenu.Root);   // 2590A
                if (AboutMenu.Parent is Menu left)
                {
                    int after = _machinesMenu != null && left.Items.Contains(_machinesMenu.Root)
                        ? left.Items.IndexOf(_machinesMenu.Root)
                        : left.Items.IndexOf(AboutMenu);
                    left.Items.Insert(after + 1, _taskMenu.Root);
                }
            }
            bool on = _settings.EnableTaskMenu && !IsFeatureBar;
            _taskMenu.Root.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            _taskMenu.Hold(on);
#endif
        }

        // Roda addition (7 Dec 2026, 1930A): the word menu "Machines" right after Places (the About menu here), before
        // the stacks; always there while its tick is on, whatever the PC has. Not in RodaPE.
        private void setupMachinesMenu()
        {
#if !RODAPE
            if (_machinesMenu == null)
            {
                _machinesMenu = new MachinesMenu();
                Roda.Common.FlatMenuButton.Apply(_machinesMenu.Root);   // 2590A
                _ = MachinesMenu.Service;   // starts the reading now, so 1936B alerts come even before the menu opens
                if (Screen.Primary)
                {
                    // developer tools: "/ctl machines open|close|state" opens this bar's menu (1804A)
                    var menu = _machinesMenu;
                    Roda.Machines.MachinesHost.Control = action => menu.Control(action, () =>
                    {
                        MenuKeyboard.Take(menu.Root);
                        UnAutoHideBeforeAction(() => menu.Root.IsSubmenuOpen = true);
                    });
                }
                if (AboutMenu.Parent is Menu left)
                {
                    left.Items.Insert(left.Items.IndexOf(AboutMenu) + 1, _machinesMenu.Root);
                }
            }
            // 2120: not on a feature desktop's short bar (2119A); the machines desktop, when it comes, shows it there
            _machinesMenu.Root.Visibility = _settings.EnableMachinesMenu && !IsFeatureBar ? Visibility.Visible : Visibility.Collapsed;
#endif
        }

        // RodaPE change: Places is replaced by the About menu. The EnablePlacesMenu setting now shows/hides About, and
        // About is also hidden when about-menu.txt has no entries.
        // Roda change (7 Dec 2026, roadmap 3t): that swap is RodaPE only. The desktop build shows Places again (the
        // EnablePlacesMenu tick shows and hides it) and never About.
        private void setupPlacesMenu()
        {
            // 2119A: neither on a feature desktop's short bar
#if RODAPE
            PlacesMenu.Visibility = Visibility.Collapsed;
            AboutMenu.Visibility = _settings.EnablePlacesMenu && !IsFeatureBar && ReadAboutMenuEntries().Count > 0 ? Visibility.Visible : Visibility.Collapsed;
#else
            AboutMenu.Visibility = Visibility.Collapsed;
            PlacesMenu.Visibility = _settings.EnablePlacesMenu && !IsFeatureBar ? Visibility.Visible : Visibility.Collapsed;
            // 2833 (B5): the folders are read now, off the UI thread, so the first open finds them ready
            if (PlacesMenu.Visibility == Visibility.Visible)
            {
                _filesMenu ??= new FilesMenu(PlacesMenu, _commandService, _rodaApplication);
                _filesMenu.ReadAhead();
            }
#endif
        }

        private static string AboutMenuFile => System.IO.Path.Combine(AppContext.BaseDirectory, "about-menu.txt");

        // about-menu.txt: one entry per line, "Label|Target|Arguments" (Arguments optional); a line "-" is a separator;
        // blank lines and lines starting with # are ignored. A null entry in the result is a separator.
        private static List<string[]> ReadAboutMenuEntries() => ReadMenuFile(AboutMenuFile);

        // RodaPE change (1 Dec 2026, 173B): system-menu.txt (same format) puts entries at the TOP of the system menu (the
        // left-most button, Cairo's logo menu); Ianitor puts "Ianitor panel" there.
        private static string SystemMenuFile => System.IO.Path.Combine(AppContext.BaseDirectory, "system-menu.txt");

        /// <summary>RodaPE change (2 Dec 2026, card 431): one launch for system-menu.txt and about-menu.txt entries. A
        /// relative target ("tool.exe", "Tools\x.cmd") is looked for beside Roda first, so it is not whatever the search
        /// path finds first; otherwise it is passed on as written (a program on the path, a URL, a shell: link).
        /// The command run is logged.</summary>
        internal static void LaunchMenuFileEntry(string menu, string target, string arguments)
        {
            string resolved = ResolveMenuTarget(target);
            try
            {
                ShellLogger.Info($"{menu}: starting \"{resolved}\"" + (string.IsNullOrEmpty(arguments) ? "" : $" {arguments}"));
                System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(resolved, arguments) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"{menu}: unable to start {resolved}: {ex.Message}");
            }
        }

        private static string ResolveMenuTarget(string target)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(target) || System.IO.Path.IsPathRooted(target) || target.Contains(":"))
                {
                    return target;
                }

                string beside = System.IO.Path.GetFullPath(System.IO.Path.Combine(AppContext.BaseDirectory, target));
                return System.IO.File.Exists(beside) || System.IO.Directory.Exists(beside) ? beside : target;
            }
            catch
            {
                return target;
            }
        }

        private static List<string[]> ReadMenuFile(string file)
        {
            var entries = new List<string[]>();
            try
            {
                if (!System.IO.File.Exists(file))
                {
                    return entries;
                }

                foreach (var raw in System.IO.File.ReadAllLines(file))
                {
                    var line = raw.Trim();
                    if (line.Length == 0 || line.StartsWith("#"))
                    {
                        continue;
                    }

                    if (line == "-")
                    {
                        entries.Add(null);
                        continue;
                    }

                    var parts = line.Split('|');
                    if (parts.Length < 2 || string.IsNullOrWhiteSpace(parts[0]) || string.IsNullOrWhiteSpace(parts[1]))
                    {
                        continue;
                    }

                    entries.Add(new[] { parts[0].Trim(), parts[1].Trim(), parts.Length > 2 ? parts[2].Trim() : string.Empty });
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"Unable to read {file}: {ex.Message}");
            }

            return entries;
        }

        private void SetupMenuBarExtensions()
        {
            // Roda change (6 Dec 2026, 1901C, 1905C): in the saved order; a short bar has the clock only (1927A: and Now Playing)
            // 3952A: a thin double line between two groups
            Placements placed = Placements.Parse(_settings.ActionCentrePlacements);
            string lastGroup = null;
            foreach (var userControlMenuBarExtension in OrderedMenuBarExtensions())
            {
                if (_noRoom.Contains(userControlMenuBarExtension.ItemId)) continue;   // on the status panel's rail meanwhile
                try
                {
                    var menuExtra = userControlMenuBarExtension.StartControl(this);
                    if (menuExtra != null)
                    {
                        string group = placed.GroupOfItem(userControlMenuBarExtension.ItemId);
                        if (group != null && lastGroup != null && group != lastGroup) MenuExtrasHost.Children.Add(GroupLine());
                        if (group != null) lastGroup = group;
                        MenuExtrasHost.Children.Add(menuExtra);
                        _loadedMenuExtras.Add(userControlMenuBarExtension, menuExtra);
#if !RODAPE
                        if (menuExtra.Content is IBarTitle title) title.TitleChanged += queueRoomCheck;
#endif
                    }
                }
                catch (Exception ex)
                {
                    ShellLogger.Error($"Unable to start UserControl menu bar extension due to exception in {ex.TargetSite?.Module}: {ex.Message}");
                }
            }
        }

        private void StopMenuBarExtensions()
        {
            MenuExtrasHost.Children.Clear();

            foreach (var extra in _loadedMenuExtras)
            {
                try
                {
                    extra.Key.StopControl(this, extra.Value);
                }
                catch (Exception ex)
                {
                    ShellLogger.Error($"Unable to stop UserControl menu bar extension due to exception in {ex.TargetSite?.Module}: {ex.Message}");
                }
            }

            _loadedMenuExtras.Clear();
        }

        private void ClearCommandHandlers()
        {
            foreach (var handler in _commandPropertyChangedHandlers)
            {
                handler.Key.PropertyChanged -= handler.Value;
            }

            _commandPropertyChangedHandlers.Clear();
            isRodaMenuInitialized = false;
        }

        private void RodaMenu_Opened(object sender, RoutedEventArgs e)
        {
            if (isRodaMenuInitialized)
            {
                return;
            }

            RodaMenu.Items.Clear();
            MenuBoxes.SetOn(RodaMenu, true);
#if !RODAPE
            MenuBoxes.SetColumns(RodaMenu, 2);   // the boxes fill two columns under the card, as the Files menu (3022B as changed)
            AddRodaCard();
#endif

            // RodaPE change (1 Dec 2026, 173B): entries from system-menu.txt first, then your own entries (Settings, 6 Dec
            // 2026, 1902B). Roda change (11 Dec 2026): the menu in titled boxes; a box with no visible entry is not drawn.
            RodaMenu.Items.Add(RodaMenuTitle("Your own"));
            foreach (var entry in ReadMenuFile(SystemMenuFile))
            {
                if (entry == null)
                {
                    RodaMenu.Items.Add(new Separator());
                    continue;
                }

                var target = entry[1];
                var arguments = entry[2];
                MenuItem fileItem = RodaMenuLine(null, entry[0]);
                fileItem.Click += (_sender, _e) => LaunchMenuFileEntry("System menu", target, arguments);
                RodaMenu.Items.Add(fileItem);
            }
            AddOwnRodaMenuEntries();

            // Roda's commands, each with a tick in Settings (RodaMenuHidden); RodaMenuBoxes (MenuBar.Items.cs) lists them
            foreach (var box in RodaMenuBoxes)
            {
                RodaMenu.Items.Add(RodaMenuTitle(box.Title));
                foreach (string identifier in box.Ids)
                {
                    if (identifier.Length == 0)
                    {
                        // TODO: Extensions should instead define Commands, and the user can add them to the Roda menu
                        foreach (var extension in _rodaApplication.RodaMenu)
                        {
                            if (_settings.RodaMenuHidden.Contains(extension.Header)) continue; // 1902B
                            MenuItem extensionItem = RodaMenuLine(identifier, extension.Header);
                            extensionItem.Click += extension.MenuItem_Click;
                            RodaMenu.Items.Add(extensionItem);
                        }
                        continue;
                    }

                    if (_settings.RodaMenuHidden.Contains(identifier))
                    {
                        continue;
                    }

                    var command = _commandService.Commands.FirstOrDefault(cmd => cmd.Identifier == identifier);
                    if (command == null)
                    {
                        continue;
                    }
                    MenuItem menuItem = RodaMenuLine(identifier, command.Label);
                    menuItem.Visibility = command.IsAvailable ? Visibility.Visible : Visibility.Collapsed;
                    menuItem.Click += (_sender, _e) => _commandService.InvokeCommand(command.Identifier);
                    // Roda addition (16 Dec 2026, 3242A): grey with the reason beside the label (the Spoke rule)
                    MenuItem getItem = null;
                    if (command is IRodaCommandGreyed) getItem = RodaMenuLine(identifier, "");
                    Action applyGrey = () =>
                    {
                        string why = (command as IRodaCommandGreyed)?.GreyedReason;
                        menuItem.IsEnabled = why == null;
                        menuItem.Header = why == null ? command.Label : command.Label + "  (" + why + ")";
                        if (getItem == null) return;
                        // 3251A: "Get Spoke-Garrio..." under the greyed line, only where parts can be added (not in RodaPE)
                        string getId = why == null ? null : ((IRodaCommandGreyed)command).GetPartId;
                        var part = getId == null || Roda.MenuBar.Spokes.SpokeManager.ReadOnly ? null : Roda.MenuBar.Spokes.SpokeManager.Instance.Find(getId);
                        getItem.Visibility = part != null ? Visibility.Visible : Visibility.Collapsed;
                        getItem.Tag = getId;
                        if (part != null) getItem.Header = string.Format(Roda.Common.Localization.DisplayString.Translate("Get {0}..."), part.ShownName);
                    };
                    if (getItem != null) getItem.Click += (_sender, _e) => Roda.MenuBar.Spokes.SpokeManager.AddPart?.Invoke(getItem.Tag as string);
                    applyGrey();
                    if (command is INotifyPropertyChanged notifyPropertyChangedCommand)
                    {
                        PropertyChangedEventHandler changeHandler = (_sender, _e) =>
                        {
                            if (_e.PropertyName == "Label" || _e.PropertyName == "GreyedReason")
                            {
                                applyGrey();
                            }
                            if (_e.PropertyName == "IsAvailable")
                            {
                                menuItem.Visibility = command.IsAvailable ? Visibility.Visible : Visibility.Collapsed;
                            }
                        };
                        notifyPropertyChangedCommand.PropertyChanged += changeHandler;
                        _commandPropertyChangedHandlers.Add(notifyPropertyChangedCommand, changeHandler);
                    }
                    RodaMenu.Items.Add(menuItem);
                    if (getItem != null) RodaMenu.Items.Add(getItem);
                }
            }

            isRodaMenuInitialized = true;
        }

        // RodaPE change: replaces PlacesMenu_Opened. Builds the About menu from about-menu.txt; each entry is started with
        // the shell (so a .lnk target works), and a failure is logged rather than taking the shell down.
        private void AboutMenu_Opened(object sender, RoutedEventArgs e)
        {
            if (isPlacesMenuInitialized)
            {
                return;
            }

            AboutMenu.Items.Clear();

            foreach (var entry in ReadAboutMenuEntries())
            {
                if (entry == null)
                {
                    AboutMenu.Items.Add(new Separator());
                    continue;
                }

                var label = entry[0];
                var target = entry[1];
                var arguments = entry[2];
                var menuItem = new MenuItem { Header = label };
                menuItem.Click += (_sender, _e) => LaunchMenuFileEntry("About menu", target, arguments);
                AboutMenu.Items.Add(menuItem);
            }

            isPlacesMenuInitialized = true;
        }

#if !RODAPE
        // 3000A and 3003A (13 Dec 2026): the Places menu is the Files menu, in boxes side by side (FilesMenu.cs). Until
        // then it was Cairo's list of folders (roadmap 3t), with Android storage (2655A), which is now on its top line.
        private FilesMenu _filesMenu;
#endif

        private void PlacesMenu_Opened(object sender, RoutedEventArgs e)
        {
#if !RODAPE
            if (e.OriginalSource == PlacesMenu) _filesMenu?.Opened();
#endif
        }

        private void setupShadow()
        {
            if (_settings.EnableMenuBarShadow && shadow == null && AppBarMode != AppBarMode.AutoHide)
            {
                shadow = new MenuBarShadow(_rodaApplication, _windowManager, this);
                shadow.Show();
            }
        }

        protected override void OnSourceInitialized(object sender, EventArgs e)
        {
            base.OnSourceInitialized(sender, e);
            MenuKeyboard.Follow(this);
            
            SetupMenuBarExtensions();

            // 1878B 1880A (6 Dec 2026): blur behind the bar only while the theme is see-through and "Blur behind"
            // (EnableMenuBarBlur) is on; the theme service sets RodaSurfaceBlur, SurfaceGlass follows it
            SetBlur(TryFindResource("RodaSurfaceBlur") is bool blur && blur);

            setupShadow();

            DockOthersAgain();   // a bar made while the window bar is already there (switched on again, a new screen mode)
        }

        #region Programs menu
        internal bool HasProgramsMenu => _settings.EnableProgramsMenu && !IsFeatureBar;

        private void setupProgramsMenu()
        {
            ProgramsMenu.Visibility = HasProgramsMenu ? Visibility.Visible : Visibility.Collapsed;
        }

        internal void OpenProgramsMenu()
        {
            if (ProgramsMenu.IsSubmenuOpen || !_settings.EnableProgramsMenu) { return; }

            MenuKeyboard.Take(ProgramsMenu);
            UnAutoHideBeforeAction(() => ProgramsMenu.IsSubmenuOpen = true);
        }

        internal void ToggleProgramsMenu()
        {
            if (!ProgramsMenu.IsSubmenuOpen)
            {
                OpenProgramsMenu();
            }
            else
            {
                ProgramsMenu.IsSubmenuOpen = false;
                MenuKeyboard.GiveBack();
            }
        }

        private void ProgramsMenu_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(DataFormats.FileDrop))
            {
                e.Effects = DragDropEffects.Link;
            }
            else if (!e.Data.GetDataPresent(typeof(ApplicationInfo)))
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        private void ProgramsMenu_Drop(object sender, DragEventArgs e)
        {
            string[] fileNames = e.Data.GetData(DataFormats.FileDrop) as string[];
            if (fileNames != null)
            {
                _appGrabber.AddByPath(fileNames, AppCategoryType.Uncategorized);
            }
            else if (e.Data.GetDataPresent(typeof(ApplicationInfo)))
            {
                ApplicationInfo dropData = e.Data.GetData(typeof(ApplicationInfo)) as ApplicationInfo;

                _appGrabber.AddByPath(dropData.Path, AppCategoryType.Uncategorized);
            }
        }
        #endregion

        #region Events

        public override bool UpdatePosition()
        {
            var changed = base.UpdatePosition();
            setShadowPosition();   // also when the bar has its place already: a new scale may have moved it there
            return changed;
        }

        private void setShadowPosition()
        {
            shadow?.SetPosition();
        }

        private void closeShadow()
        {
            if (shadow != null && !shadow.IsClosing)
            {
                shadow.AllowClose = true;
                shadow.Close();
                shadow = null;
            }
        }

        private void Window_LocationChanged(object sender, EventArgs e)
        {
            setShadowPosition();
            PositionChanged?.Invoke(sender, e);
        }

        protected override void CustomClosing()
        {
            if (!_windowManager.IsSettingDisplays && !AllowClose)
            {
                return;
            }

            closeShadow();
            _settings.PropertyChanged -= Settings_PropertyChanged;
            ScreenRoles.Changed -= ScreenRoles_Changed;
            ScreenRoles.BarsAside -= ScreenRoles_BarsAside;
            if (_fullScreenApps != null && _fullScreenAppsChanged != null)
            {
                _fullScreenApps.CollectionChanged -= _fullScreenAppsChanged; // RodaPE change (2 Dec 2026, card 427)
                _fullScreenAppsChanged = null;
            }
            StopMenuBarExtensions();
            ClearCommandHandlers();
            try { programsMenuControl?.Detach(); } catch { }
#if !RODAPE
            if (Screen.Primary) Roda.Machines.MachinesHost.Control = null;
            _taskMenu?.Detach();
            _stick?.Detach();   // 4319C
            // Roda addition (7 Dec 2026, 2040A): this bar's Settings menu lets go of the settings, its key and the channel
            if (_settingsMenu != null)
            {
                _settingsMenu.Detach();
                if (Screen.Primary)
                {
                    HotKeyManager.UnregisterHotKey(_settingsMenuHotKey);
                    _settingsMenuHotKey = null;
                    HotKeyStatus.Report(HotKeyStatus.SettingsMenu, null);
                    SettingsMenuHost.Control = null;
                }
            }
            closeDesktopMenu();   // Roda addition (7 Dec 2026, 2195A): the desktop item and its keys
            closeFrontProgramMenu();   // 1925A
            closeCentre();   // 2613A
            FolderStrip.Stop();   // 4254A
#endif
        }

        private void UnAutoHideBeforeAction(Action action)
        {
            if (AppBarMode == AppBarMode.AutoHide && AllowAutoHide)
            {
                DispatcherTimer timer = new DispatcherTimer();
                timer.Interval = TimeSpan.FromMilliseconds(AutoHideShowAnimationMs);
                timer.Tick += (object sender, EventArgs e) =>
                {
                    action();
                    timer.Stop();
                };

                PeekDuringAutoHide();
                timer.Start();
            }
            else
            {
                action();
            }
        }

        internal void ToggleRodaMenu()
        {
            if (!RodaMenu.IsSubmenuOpen)
            {
                MenuKeyboard.Take(RodaMenu);
                UnAutoHideBeforeAction(() => RodaMenu.IsSubmenuOpen = true);
            }
            else
            {
                RodaMenu.IsSubmenuOpen = false;
                MenuKeyboard.GiveBack();
            }
        }

        private void MenuBar_OnMouseEnter(object sender, MouseEventArgs e)
        {
            _appBarEventService.NotifyAppBarEvent(this, AppBarEventReason.MouseEnter);
        }

        private void MenuBar_OnMouseLeave(object sender, MouseEventArgs e)
        {
            _appBarEventService.NotifyAppBarEvent(this, AppBarEventReason.MouseLeave);
        }

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            if (e != null && !string.IsNullOrWhiteSpace(e.PropertyName))
            {
                switch (e.PropertyName)
                {
                    // EnableMenuBarBlur (1880A): the theme service sets RodaSurfaceBlur, which the bar follows
                    case "EnableMenuBarShadow":
                        if (_settings.EnableMenuBarShadow)
                        {
                            setupShadow();
                        }
                        else
                        {
                            closeShadow();
                        }
                        break;
                    case "EnableMenuBarAutoHide":
                        AppBarMode = _settings.EnableMenuBarAutoHide ? AppBarMode.AutoHide : AppBarMode.Normal;
                        if (AppBarMode == AppBarMode.AutoHide)
                        {
                            closeShadow();
                        }
                        else
                        {
                            setupShadow();
                        }
                        DockOthersAgain();
                        break;
                    case "AutoHideShowDelayMs":
                        AutoHideShowDelayMs = _settings.AutoHideShowDelayMs;
                        break;
                    case "Theme":
                        PeekDuringAutoHide();
#if !RODAPE
                        _desktopMenu?.UpdateHeader();   // it mixes its colours from the theme's
#endif
                        break;
                    case "MenuBarEdge":
                        PeekDuringAutoHide();
                        AppBarEdge = _settings.MenuBarEdge;
                        UpdatePosition();
                        if (EnvironmentHelper.IsAppRunningAsShell) _appBarManager.SetWorkArea(Screen);
                        DockOthersAgain();
                        break;
                    case nameof(_settings.RodaMenuHidden):    // Roda change (6 Dec 2026, 1902B): built again on opening
                    case nameof(_settings.RodaMenuEntries):
                        ClearCommandHandlers(); // also marks the menu to be built again
                        break;
                    default:
                        // Roda change (6 Dec 2026, 1900B, 1901C, 1905C): every item switch, the order and the screen
                        // modes rebuild the right side at once, no restart
                        if (MenuBarItemSwitches.Rebuilds(e.PropertyName))
                        {
                            _noRoom.Clear();   // the items may differ now: asked again once they are made
                            StopMenuBarExtensions();
                            SetupMenuBarExtensions();
#if !RODAPE
                            if (e.PropertyName == nameof(_settings.MenuBarItemOrder)) orderLeftSide();
#endif
                        }
                        break;
                    case nameof(_settings.EnablePlacesMenu):
                        setupPlacesMenu();
                        break;
                    case nameof(_settings.EnableProgramsMenu):
                        setupProgramsMenu();
                        break;
                    case nameof(_settings.EnableMachinesMenu):
                        setupMachinesMenu();
                        break;
                    case nameof(_settings.EnableTaskMenu):
                        setupTaskMenu();
                        break;
                    case nameof(_settings.EnableSettingsMenu):        // Roda addition (7 Dec 2026, 2040A)
                    case nameof(_settings.EnableSettingsMenuHotKey):
                    case nameof(_settings.SettingsMenuHotKey):
                        setupSettingsMenu();
                        break;
                    case nameof(_settings.EnableDesktopMenu):         // Roda addition (7 Dec 2026, 2195A, 2198B)
                    case nameof(_settings.EnableDesktopListHotKey):
                    case nameof(_settings.DesktopListHotKey):
                    case nameof(_settings.EnableGoToDesktopHotKeys):
                    case nameof(_settings.GoToDesktopHotKeyModifiers):
                    case nameof(_settings.EnableMoveWindowDesktopHotKeys):
                    case nameof(_settings.MoveWindowDesktopHotKeyModifiers):
                        setupDesktopMenu();
                        break;
                    case nameof(_settings.EnableFrontProgramMenu):    // Roda addition (10 Dec 2026, 1925A)
                        setupFrontProgramMenu();
                        break;
#if !RODAPE
                    case nameof(_settings.EnableFolderStrip):         // Roda addition (25 Dec 2026, 4313A)
                        FolderStrip.FollowSetting();
                        break;
#endif
                }
            }
        }

        #endregion
        
        #region IMenuExtraHost
        public event EventHandler PositionChanged;

        public IntPtr GetHandle()
        {
            return Handle;
        }

        public bool GetIsPrimaryDisplay()
        {
            return Screen.Primary;
        }

        public MenuBarDimensions GetDimensions()
        {
            return new MenuBarDimensions
            {
                ScreenEdge = (int)AppBarEdge,
                DpiScale = DpiScale,
                Height = Height,
                Width = Width,
                Left = Left,
                Top = Top
            };
        }
        #endregion

        #region IMenuBar
        void IMenuBar.PeekDuringAutoHide(int msToPeek)
        {
            PeekDuringAutoHide(msToPeek);
        }
        #endregion
    }
}