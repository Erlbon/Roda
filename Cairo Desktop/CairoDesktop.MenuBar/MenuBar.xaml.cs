using CairoDesktop.AppGrabber;
using CairoDesktop.Application.Interfaces;
using CairoDesktop.Application.Structs;
using CairoDesktop.Common;
using ManagedShell;
using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using CairoDesktop.Infrastructure.ObjectModel;
using ManagedShell.AppBar;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using ManagedShell.Interop;
using ManagedShell.Common.Enums;
using NativeMethods = ManagedShell.Interop.NativeMethods;
using System.Windows.Threading;
using ManagedShell.ShellFolders;
using Microsoft.Extensions.Hosting;
using CairoDesktop.Infrastructure.Services;
using System.Collections.Generic;

namespace CairoDesktop.MenuBar
{
    public partial class MenuBar : CairoAppBarWindow, IMenuBar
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

        private bool isCairoMenuInitialized;
        private bool isPlacesMenuInitialized;
        private MenuBarShadow shadow;
        private System.Collections.ObjectModel.ObservableCollection<FullScreenApp> _fullScreenApps;              // card 427
        private System.Collections.Specialized.NotifyCollectionChangedEventHandler _fullScreenAppsChanged; // card 427

        public MenuBar(ICairoApplication cairoApplication, AppBarEventService appBarEventService, ShellManager shellManager, IWindowManager windowManager, IHost host, IAppGrabber appGrabber, IApplicationUpdateService applicationUpdateService, ISettingsUIService settingsUiService, ICommandService commandService, Settings settings, AppBarScreen screen, AppBarEdge edge, AppBarMode mode) : base(cairoApplication, shellManager, windowManager, screen, edge, mode, 29)   // 1803A: 29 px, was 23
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

#if !RODAPE
            // Roda change (5 Dec 2026, 1765): an object dragged out of the action centre can be dropped on the bar
            Roda.ActionCentre.BarObjectUi.AcceptDrops(this, Roda.ActionCentre.BarPlace.MenuBar);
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

        private void setupChildren()
        {
            stacksContainer.MenuBar = this;
            programsMenuControl.MenuBar = this;

            setupPlacesMenu();
            setupProgramsMenu();
        }

        // RodaPE change: Places is replaced by the About menu. The EnablePlacesMenu setting now shows/hides About, and
        // About is also hidden when about-menu.txt has no entries.
        private void setupPlacesMenu()
        {
            AboutMenu.Visibility = _settings.EnablePlacesMenu && ReadAboutMenuEntries().Count > 0 ? Visibility.Visible : Visibility.Collapsed;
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
                if (string.IsNullOrWhiteSpace(target) || System.IO.Path.IsPathRooted(target) || target.Contains("://") || target.Contains(":"))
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
            foreach (var userControlMenuBarExtension in _cairoApplication.MenuBarExtensions.OfType<UserControlMenuBarExtension>())
            {
                try
                {
                    var menuExtra = userControlMenuBarExtension.StartControl(this);
                    if (menuExtra != null)
                    {
                        MenuExtrasHost.Children.Add(menuExtra);
                        _loadedMenuExtras.Add(userControlMenuBarExtension, menuExtra);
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
            isCairoMenuInitialized = false;
        }

        private void CairoMenu_Opened(object sender, RoutedEventArgs e)
        {
            if (isCairoMenuInitialized)
            {
                return;
            }

            CairoMenu.Items.Clear();

            // RodaPE change (1 Dec 2026, 173B): entries from system-menu.txt first, then a separator.
            foreach (var entry in ReadMenuFile(SystemMenuFile))
            {
                if (entry == null)
                {
                    CairoMenu.Items.Add(new Separator());
                    continue;
                }

                var target = entry[1];
                var arguments = entry[2];
                var fileItem = new MenuItem { Header = entry[0].Replace("_", "__") };
                fileItem.Click += (_sender, _e) => LaunchMenuFileEntry("System menu", target, arguments);
                CairoMenu.Items.Add(fileItem);
            }

            if (CairoMenu.Items.Count > 0)
            {
                CairoMenu.Items.Add(new Separator());
            }

            // TODO: Make configurable
            var cairoMenuItems = new string[]
            {
#if RODAPE
                // RodaPE change: "AboutCairo", "CheckForUpdates" and their separator removed (not registered in RodaPE).
                // RodaPE change (1 Dec 2026, 173B): only what works in a WinPE. Dropped: OpenAppGrabber,
                // OpenCairoSettings, OpenControlPanel, OpenWindowsSettings, Sleep, Hibernate, Lock, LogOff.
                // RodaPE change (1 Dec 2026, 175A): ExitCairo dropped too - in a PE it only empties the screen (the
                // panel restarts the shell; there is no Explorer to fall back to).
                // Roda change (3 Dec 2026): Roda's own Settings is back (Erlend), so the RodaBar switches (841A, 842B)
                // and the other look settings can be changed in the PE. Its shell-change part is hidden in the PE build
                // (SettingsUI). Changes live in X:'s RAM and are gone after a reboot.
                "OpenCairoSettings",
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
                "OpenCairoSettings",
                "OpenWindowsSettings",
                "OpenControlPanel",
                "OpenAppGrabber",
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
                "ExitCairo"
#endif
            };

            foreach (var identifier in cairoMenuItems)
            {
                if (string.IsNullOrEmpty(identifier))
                {
                    CairoMenu.Items.Add(new Separator());
                    continue;
                }

                var command = _commandService.Commands.FirstOrDefault(cmd => cmd.Identifier == identifier);
                if (command == null)
                {
                    continue;
                }
                var menuItem = new MenuItem
                {
                    Header = command.Label,
                    Visibility = command.IsAvailable ? Visibility.Visible : Visibility.Collapsed
                };
                menuItem.Click += (_sender, _e) => _commandService.InvokeCommand(command.Identifier);
                if (command is INotifyPropertyChanged notifyPropertyChangedCommand)
                {
                    PropertyChangedEventHandler changeHandler = (_sender, _e) =>
                    {
                        if (_e.PropertyName == "Label")
                        {
                            menuItem.Header = command.Label;
                        }
                        if (_e.PropertyName == "IsAvailable")
                        {
                            menuItem.Visibility = command.IsAvailable ? Visibility.Visible : Visibility.Collapsed;
                            DeduplicateSeparators();
                        }
                    };
                    notifyPropertyChangedCommand.PropertyChanged += changeHandler;
                    _commandPropertyChangedHandlers.Add(notifyPropertyChangedCommand, changeHandler);
                }
                CairoMenu.Items.Add(menuItem);
            }

            // Add CairoMenu MenuItems
            // TODO: Extensions should instead define Commands, and the user can add them to the Cairo menu
            if (_cairoApplication.CairoMenu.Count > 0)
            {
                // RodaPE change: the anchor (OpenWindowsSettings) is gone; extension items go at the end.
                var insertIndex = CairoMenu.Items.Count;
                CairoMenu.Items.Insert(insertIndex, new Separator());
                foreach (var cairoMenuItem in _cairoApplication.CairoMenu)
                {
                    insertIndex += 1;
                    var menuItem = new MenuItem { Header = cairoMenuItem.Header };
                    menuItem.Click += cairoMenuItem.MenuItem_Click;
                    CairoMenu.Items.Insert(insertIndex, menuItem);
                }
            }

            DeduplicateSeparators();

            isCairoMenuInitialized = true;
        }

        private void DeduplicateSeparators()
        {
            Type previousType = null;
            foreach (UIElement item in CairoMenu.Items)
            {
                Type currentType = item.GetType();
                if (previousType == typeof(Separator) && currentType == typeof(Separator))
                {
                    ((Separator)item).Visibility = Visibility.Collapsed;
                }
                else if (currentType == typeof(Separator))
                {
                    ((Separator)item).Visibility = Visibility.Visible;
                }

                if (item.Visibility == Visibility.Visible)
                {
                    previousType = currentType;
                }
            }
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
                var menuItem = new MenuItem { Header = label.Replace("_", "__") };
                menuItem.Click += (_sender, _e) => LaunchMenuFileEntry("About menu", target, arguments);
                AboutMenu.Items.Add(menuItem);
            }

            isPlacesMenuInitialized = true;
        }

        private void setupShadow()
        {
            if (_settings.EnableMenuBarShadow && shadow == null && AppBarMode != AppBarMode.AutoHide)
            {
                shadow = new MenuBarShadow(_cairoApplication, _windowManager, this);
                shadow.Show();
            }
        }

        protected override void OnSourceInitialized(object sender, EventArgs e)
        {
            base.OnSourceInitialized(sender, e);
            
            SetupMenuBarExtensions();

            SetBlur(_settings.EnableMenuBarBlur);

            setupShadow();
        }

        #region Programs menu
        private void setupProgramsMenu()
        {
            ProgramsMenu.Visibility = _settings.EnableProgramsMenu ? Visibility.Visible : Visibility.Collapsed;
        }

        internal void OpenProgramsMenu()
        {
            if (ProgramsMenu.IsSubmenuOpen || !_settings.EnableProgramsMenu) { return; }

            NativeMethods.SetForegroundWindow(Handle);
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

            if (changed)
            {
                setShadowPosition();
            }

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
        }

        protected override void CustomClosing()
        {
            if (!_windowManager.IsSettingDisplays && !AllowClose)
            {
                return;
            }

            closeShadow();
            _settings.PropertyChanged -= Settings_PropertyChanged;
            if (_fullScreenApps != null && _fullScreenAppsChanged != null)
            {
                _fullScreenApps.CollectionChanged -= _fullScreenAppsChanged; // RodaPE change (2 Dec 2026, card 427)
                _fullScreenAppsChanged = null;
            }
            StopMenuBarExtensions();
            ClearCommandHandlers();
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

        internal void ToggleCairoMenu()
        {
            if (!CairoMenu.IsSubmenuOpen)
            {
                NativeMethods.SetForegroundWindow(Handle);
                UnAutoHideBeforeAction(() => CairoMenu.IsSubmenuOpen = true);
            }
            else
            {
                CairoMenu.IsSubmenuOpen = false;
            }
        }

        private void keyboardListener_OnKeyPressed(object sender, Common.KeyEventArgs e)
        {
            if (e.Key == Key.LWin || e.Key == Key.RWin)
            {
                ShellLogger.Debug(e.Key.ToString() + " Key Pressed");
                ToggleProgramsMenu();
                e.Handled = true;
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
                    case "EnableMenuBarBlur":
                        SetBlur(_settings.EnableMenuBarBlur);
                        break;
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
                        break;
                    case "AutoHideShowDelayMs":
                        AutoHideShowDelayMs = _settings.AutoHideShowDelayMs;
                        break;
                    case "Theme":
                        PeekDuringAutoHide();
                        break;
                    case "MenuBarEdge":
                        PeekDuringAutoHide();
                        AppBarEdge = _settings.MenuBarEdge;
                        UpdatePosition();
                        if (EnvironmentHelper.IsAppRunningAsShell) _appBarManager.SetWorkArea(Screen);
                        break;
                    case nameof(_settings.EnableMenuExtraActionCenter):
                    case nameof(_settings.ActionCentrePlacements):   // Roda change (5 Dec 2026, 1765): an object moved
                    case nameof(_settings.EnableMenuExtraClock):
                    case nameof(_settings.EnableMenuExtraSearch):
                    case nameof(_settings.EnableMenuExtraVolume):
                        StopMenuBarExtensions();
                        SetupMenuBarExtensions();
                        break;
                    case nameof(_settings.EnablePlacesMenu):
                        setupPlacesMenu();
                        break;
                    case nameof(_settings.EnableProgramsMenu):
                        setupProgramsMenu();
                        break;
                }
            }
        }

        #endregion
        
        #region IMenuExtraHost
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