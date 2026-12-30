using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Common;
using ManagedShell.Interop;
using Roda.SupportingClasses;
using ManagedShell;
using ManagedShell.WindowsTray;
using Microsoft.Win32;
using System;
using System.Collections.Generic;
using System.Drawing.Imaging;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using Roda.DynamicDesktop.Wallpaper;
using Roda.Infrastructure.Services;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using OpenFileDialog = System.Windows.Forms.OpenFileDialog;
using ManagedShell.Common.Enums;
using Roda.Services;
using ManagedShell.AppBar;

namespace Roda
{
    /// <summary>
    /// Interaction logic for SettingsUI.xaml
    /// </summary>
    public partial class SettingsUI : Window
    {
        private readonly IAppGrabber _appGrabber;
        private readonly IApplicationUpdateService _applicationUpdateService;
        private readonly IRodaApplication _rodaApplication;
        private readonly ICommandService _commandService;
        private readonly ShellManager _shellManager;
        private readonly IThemeService _themeService;
        private readonly SettingsUIService _uiService;
        private readonly Settings _settings;
        // the language this Roda draws with, from the first card opened: shared, so two cards restart Roda once (3521)
        private static string _languageDrawn;

        internal SettingsUI(IRodaApplication rodaApplication,
            SettingsUIService uiService,
            ShellManagerService shellManagerService,
            IApplicationUpdateService applicationUpdateService,
            IAppGrabber appGrabber,
            IThemeService themeService,
            ICommandService commandService,
            Settings settings)
        {
            InitializeComponent();
            this.KeepInWorkArea();
            // the keyboard stays on the tab that is clicked: WPF would move it into the page, where the mouse wheel then turns the first box's value
            SettingsTabs.PreviewMouseLeftButtonDown += (s, e) =>
                (ItemsControl.ContainerFromElement(SettingsTabs, (DependencyObject)e.OriginalSource) as TabItem)?.Focus();
#if !RODAPE
            chkShowStacksRemovableDrives.Visibility = Visibility.Collapsed;   // the desktop build has no drive buttons
#endif
#if RODAPE
            cboRodaBarProgramText.Items.RemoveAt(3);   // 2592A: the program's own name is not in RodaPE (the file name is the useful fact)
            SettingsTabs.Items.Remove(TabClipboard);   // clipboard history is desktop build only
#endif

            _appGrabber = appGrabber;
            _applicationUpdateService = applicationUpdateService;
            _rodaApplication = rodaApplication;
            _commandService = commandService;
            _shellManager = shellManagerService.ShellManager;
            _themeService = themeService;
            _uiService = uiService;
            _settings = settings;

            DataContext = _settings;
            _languageDrawn ??= _settings.Language;
            ShowFileManagerChoice();

            // Roda change (4 Dec 2026, VM round boot 1: Settings opened but never drew): each start step is timed in
            // Roda's log, and the first frame on screen is logged, so a window that freezes again names its step.
            Step("themes", loadThemes);
            Step("theme modes", loadThemeModes);   // Roda addition (6 Dec 2026, 1875B-1880A, 1887C): SettingsThemePanel.cs
#if !RODAPE
            // Roda addition (11 Dec 2026): Roda's mouse cursors
            Step("mouse cursors", () =>
            {
                var cursors = new CursorPicker(_settings);
                pnlCursors.Children.Add(cursors);
                cursors.Attach(this);
            });
#endif
            Step("languages", loadLanguages);
            Step("radio groups", loadRadioGroups);
            Step("desktop background", loadDesktopBackgroundSettings);
            Step("wheel wallpaper", loadWheel);   // Roda addition (7 Dec 2026, 1995D 2032-2039): SettingsWheelPanel.cs
            Step("desktopWallpapers", loadDesktopWallpapers);   // Roda addition (26 Dec 2026, 1852A): SettingsDesktopWallpaperPanel.cs
            Step("info stamp", loadInfoStamp);   // Roda addition (6 Dec 2026, 2015-2025): SettingsInfoStampPanel.cs
            Step("feature desktops", loadFeatureDesktops);   // Roda addition (7 Dec 2026, 2165A): SettingsFeatureDesktopsPanel.cs
            Step("statuspanel",loadStatusPanelTab);   // Roda addition (9 Dec 2026): SettingsStatusPanelTab.cs
            Step("ai", loadAiPage);             // Roda addition (7 Dec 2026, 2140A): SettingsAiPanel.cs
            Step("chat history", loadHistoryKey);   // Roda addition (16 Dec 2026, 3230A): SettingsHistoryKeyPanel.cs
            Step("games", loadGames);   // Roda addition (17 Dec 2026, 3385A): SettingsGamesPanel.cs
            Step("updates", loadUpdates);        // Roda addition (7 Dec 2026, 2315C-2320A): SettingsUpdatesPanel.cs
#if !RODAPE
            Step("box colours", () => pnlBoxColours.Children.Add(Roda.MenuBar.BoxColoursPanel.Create()));   // 2980A
            Step("machineScreens", () => pgScreens.Children.Add(new Roda.MenuBar.MachineScreensPanel()));   // 2354C
#endif
#if !RODAPE
            Step("swipes", loadSwipes);   // Roda addition (27 Dec 2026, 4279A): SettingsSwipesPanel.cs
#endif
            Step("roda folder", loadRodaFolder);   // Roda addition (13 Dec 2026, 2772A 2773): SettingsRodaFolderPanel.cs
            Step("spokes", loadSpokes);          // Roda addition (10 Dec 2026, 2621A): SettingsSpokesPanel.cs, before Updates
            Step("hot keys", loadHotKeys);
            Step("notification area", loadNotificationSettings);
            Step("shell settings", loadShellDependentSettings);
            Step("version settings", loadVersionDependentSettings);
            Step("screen grab", loadScreenGrabSettings);   // Roda addition (4 Dec 2026, 919A-925B)
            // Roda change (6 Dec 2026, 1900B-1906A, 1903A): the Menu Bar page's lists (the action centre's place list
            // of 1765 is now part of the items list)
            Step("menu bar lists", loadMenuBarPanels);
            Step("what applies", showWhatApplies);

            Step("starting roda", showStartPick);   // 3012A

            ContentRendered += (s, e) => ShellLogger.Info("Settings: first frame drawn");
            Loaded += (s, e) => ShellLogger.Info("Settings: loaded");

            _settings.PropertyChanged += Settings_PropertyChanged;
        }

        /// <summary>Handled in code with 3as (13 Dec 2026): a line that cannot apply is hidden, not greyed: the other
        /// screens' lines with one screen, the shadow of a bar that hides itself, the window bar's screens while it is
        /// on one screen only.</summary>
        private void showWhatApplies()
        {
            bool screens = System.Windows.Forms.Screen.AllScreens.Length > 1;
            Visibility Shown(bool on) => on ? Visibility.Visible : Visibility.Collapsed;
            chkEnableMenuBarShadow.Visibility = Shown(!_settings.EnableMenuBarAutoHide);
            chkEnableMenuBarMultiMon.Visibility = Shown(screens);
            tabScreens.Visibility = Shown(screens);
            tabColours.Visibility = Shown(pnlBoxColours.Children.Count > 0);   // desktop build only (2980A)
            chkEnableTaskbarMultiMon.Visibility = Shown(screens);
            pnlTaskbarMultiMonMode.Visibility = Shown(screens && _settings.EnableTaskbarMultiMon);
            txtWindowBarBehavior.Visibility = pnlTaskbarMultiMonMode.Visibility;   // the group's only line shown today
        }

        // Roda addition (4 Dec 2026): one start step, timed; "starting" with no "done" after it is the step that hung
        private static void Step(string name, Action step)
        {
            var clock = System.Diagnostics.Stopwatch.StartNew();
            ShellLogger.Info($"Settings: starting {name}");
            step();
            ShellLogger.Info($"Settings: done {name} in {clock.ElapsedMilliseconds} ms");
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case "DesktopLabelPosition":
                case "DesktopIconSize":
                case "MenuBarEdge":
                case "TaskbarMode":
                case "TaskbarEdge":
                case "TaskbarIconSize":
                case "TaskbarMiddleClick":
                case "TaskbarGroupingStyle":
                case "TaskbarMultiMonMode":
                case "SysTrayAlwaysExpanded":
                    loadRadioGroups();
                    break;
                case nameof(Settings.Language):
                    pnlLanguageNote.Visibility = _settings.Language != _languageDrawn ? Visibility.Visible : Visibility.Collapsed;
                    break;
                case nameof(Settings.EnableSysTray):   // the icon lists follow the switch at once, without a restart
                    loadNotificationSettings();
                    break;
                case nameof(Settings.EnableMenuBarAutoHide):
                case nameof(Settings.EnableTaskbarMultiMon):
                    showWhatApplies();
                    break;
                case nameof(Settings.DesktopBackgroundType):   // the colour goes when a picture or the wheel is picked (1854A)
                    selectBackgroundType();
                    break;
#if !RODAPE
                case nameof(Settings.PictureEach):
                case nameof(Settings.ScreenPictures):
                    showWays();
                    break;
#endif
            }
        }

        private bool _loadingRadios;   // set while the radios are ticked from the settings: that must not write them back

        private void loadRadioGroups()
        {
            _loadingRadios = true;
            switch (_settings.DesktopLabelPosition)
            {
                case 0:
                    radDesktopLabelPos0.IsChecked = true;
                    radDesktopLabelPos1.IsChecked = false;
                    break;
                case 1:
                    radDesktopLabelPos0.IsChecked = false;
                    radDesktopLabelPos1.IsChecked = true;
                    break;
                default:
                    break;
            }

            switch (_settings.DesktopIconSize)
            {
                case IconSize.Large:
                    radDesktopIconSize0.IsChecked = true;
                    radDesktopIconSize2.IsChecked = false;
                    break;
                case IconSize.ExtraLarge:
                    radDesktopIconSize0.IsChecked = false;
                    radDesktopIconSize2.IsChecked = true;
                    break;
                default:
                    break;
            }

            switch (_settings.MenuBarEdge)
            {
                case AppBarEdge.Top:
                    radMenuBarEdgeTop.IsChecked = true;
                    radMenuBarEdgeBottom.IsChecked = false;
                    break;
                case AppBarEdge.Bottom:
                    radMenuBarEdgeTop.IsChecked = false;
                    radMenuBarEdgeBottom.IsChecked = true;
                    break;
                default:
                    break;
            }

            switch (_settings.TaskbarMode)
            {
                case 0:
                    radTaskbarMode0.IsChecked = true;
                    radTaskbarMode1.IsChecked = false;
                    radTaskbarMode2.IsChecked = false;
                    break;
                case 1:
                    radTaskbarMode0.IsChecked = false;
                    radTaskbarMode1.IsChecked = true;
                    radTaskbarMode2.IsChecked = false;
                    break;
                case 2:
                    radTaskbarMode0.IsChecked = false;
                    radTaskbarMode1.IsChecked = false;
                    radTaskbarMode2.IsChecked = true;
                    break;
                case Settings.WindowBarHidesWhenNeeded:
                    radTaskbarMode3.IsChecked = true;
                    break;
                default:
                    break;
            }

            switch (_settings.TaskbarEdge)
            {
                case AppBarEdge.Bottom:
                    radTaskbarPosBottom.IsChecked = true;
                    radTaskbarPosTop.IsChecked = false;
                    break;
                case AppBarEdge.Top:
                    radTaskbarPosBottom.IsChecked = false;
                    radTaskbarPosTop.IsChecked = true;
                    break;
                default:
                    break;
            }

            switch (_settings.TaskbarIconSize)
            {
                case IconSize.Large:
                    radTaskbarSize0.IsChecked = true;
                    radTaskbarSize10.IsChecked = false;
                    radTaskbarSize1.IsChecked = false;
                    break;
                case IconSize.Small:
                    radTaskbarSize0.IsChecked = false;
                    radTaskbarSize10.IsChecked = false;
                    radTaskbarSize1.IsChecked = true;
                    break;
                case IconSize.Medium:
                    radTaskbarSize0.IsChecked = false;
                    radTaskbarSize10.IsChecked = true;
                    radTaskbarSize1.IsChecked = false;
                    break;
                default:
                    break;
            }

            switch (_settings.TaskbarMiddleClick)
            {
                case 0:
                    radTaskbarMiddleClick0.IsChecked = true;
                    radTaskbarMiddleClick1.IsChecked = false;
                    break;
                case 1:
                    radTaskbarMiddleClick0.IsChecked = false;
                    radTaskbarMiddleClick1.IsChecked = true;
                    break;
                default:
                    break;
            }

            switch (_settings.TaskbarGroupingStyle)
            {
                case 0:
                    radTaskbarGrouping0.IsChecked = true;
                    radTaskbarGrouping1.IsChecked = false;
                    radTaskbarGrouping2.IsChecked = false;
                    break;
                case 1:
                    radTaskbarGrouping0.IsChecked = false;
                    radTaskbarGrouping1.IsChecked = true;
                    radTaskbarGrouping2.IsChecked = false;
                    break;
                case 2:
                    radTaskbarGrouping0.IsChecked = false;
                    radTaskbarGrouping1.IsChecked = false;
                    radTaskbarGrouping2.IsChecked = true;
                    break;
                default:
                    break;
            }

            switch (_settings.TaskbarMultiMonMode)
            {
                case 0:
                    radTaskbarMultiMonMode0.IsChecked = true;
                    radTaskbarMultiMonMode1.IsChecked = false;
                    radTaskbarMultiMonMode2.IsChecked = false;
                    break;
                case 1:
                    radTaskbarMultiMonMode0.IsChecked = false;
                    radTaskbarMultiMonMode1.IsChecked = true;
                    radTaskbarMultiMonMode2.IsChecked = false;
                    break;
                case 2:
                    radTaskbarMultiMonMode0.IsChecked = false;
                    radTaskbarMultiMonMode1.IsChecked = false;
                    radTaskbarMultiMonMode2.IsChecked = true;
                    break;
                default:
                    break;
            }

            switch (_settings.SysTrayAlwaysExpanded)
            {
                case false:
                    radTrayMode0.IsChecked = true;
                    radTrayMode1.IsChecked = false;
                    break;
                case true:
                    radTrayMode0.IsChecked = false;
                    radTrayMode1.IsChecked = true;
                    break;
            }
            _loadingRadios = false;
        }

        // Roda change (6 Dec 2026, 1883B 1884A): the list shows Dark, Light, Glass, Metal Light, Metal Dark; the saved
        // name stays the old one for Dark and Light until Ianitor pins (ThemeNames.ToSaved).
        private bool _loadingThemes;

        private void loadThemes()
        {
            _loadingThemes = true;
            cboThemeSelect.Items.Clear();
            foreach (var theme in _themeService.GetThemes())
            {
                cboThemeSelect.Items.Add(theme);
            }
            cboThemeSelect.SelectedItem = ThemeNames.ToDisplay(_settings.Theme);
            _loadingThemes = false;
        }

        private void cboThemeSelect_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_loadingThemes || !(cboThemeSelect.SelectedItem is string picked)) return;
            if (ThemeNames.ToDisplay(_settings.Theme) == picked) return;   // the same theme: keep the saved name as it is
#if RODAPE
            _settings.Theme = ThemeNames.ToSaved(picked, true);
#else
            _settings.Theme = ThemeNames.ToSaved(picked, false);
#endif
        }

        private void loadLanguages()
        {
            cboLangSelect.DisplayMemberPath = "Key";
            cboLangSelect.SelectedValuePath = "Value";
            foreach (KeyValuePair<string, string> lang in Common.Localization.DisplayString.Languages)
            {
                cboLangSelect.Items.Add(lang);
            }
        }

        private void loadHotKeys()
        {
            string[] modifiers = { "Win", "Shift", "Alt", "Ctrl" };
            string[] keys = { "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L", "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z" };

            cboRodaMenuHotKeyMod2.Items.Add("None");
            cboDesktopOverlayHotKeyMod2.Items.Add("None");

            foreach (string modifier in modifiers)
            {
                cboRodaMenuHotKeyMod1.Items.Add(modifier);
                cboRodaMenuHotKeyMod2.Items.Add(modifier);
                cboDesktopOverlayHotKeyMod1.Items.Add(modifier);
                cboDesktopOverlayHotKeyMod2.Items.Add(modifier);
            }

            foreach (string key in keys)
            {
                cboRodaMenuHotKeyKey.Items.Add(key);
                cboDesktopOverlayHotKeyKey.Items.Add(key);
            }
        }

        private void loadNotificationSettings()
        {
            bool on = _settings.EnableSysTray;
            PinnedIcons.ItemsSource = on ? _shellManager.NotificationArea.PinnedIcons : null;
            UnpinnedIcons.ItemsSource = on ? _shellManager.NotificationArea.UnpinnedIcons : null;
            pnlTraySettings.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
        }

        private void loadVersionDependentSettings()
        {
            if (!EnvironmentHelper.IsWindows10OrBetter)
            {
                chkEnableMenuBarBlur.Visibility = Visibility.Collapsed;
                chkEnableMenuExtraActionCenter.Visibility = Visibility.Collapsed;
            }
            else if (EnvironmentHelper.IsWindows10OrBetter && EnvironmentHelper.IsAppRunningAsShell)
            {
                chkEnableMenuExtraActionCenter.Visibility = Visibility.Collapsed;
            }

#if !RODAPE
            // 3931: only where the screens can have desktops of their own: the feature is started and there is a second screen
            chkScreenDesktops.Visibility = Roda.VirtualDesktops.ScreenDesktops.Current != null && System.Windows.Forms.Screen.AllScreens.Length > 1 ? Visibility.Visible : Visibility.Collapsed;
#endif
#if RODAPE
            chkScreenDesktops.Visibility = Visibility.Collapsed;         // no desktops for each screen in RodaPE (3931)
            chkEnableDeveloperTools.Visibility = Visibility.Collapsed;   // 1806B: never in RodaPE (it runs as SYSTEM)
            chkKeepDeveloperChannelOn.Visibility = Visibility.Collapsed;
            chkEnableAppBar.Visibility = Visibility.Collapsed;           // the app bar is desktop-build only (1798A)
            chkEnableMachinesMenu.Visibility = Visibility.Collapsed;     // no Machines menu in RodaPE (1930A)
            chkEnableTaskMenu.Visibility = Visibility.Collapsed;         // no Tasks menu in RodaPE
            chkNowPlayingTitleOnHover.Visibility = Visibility.Collapsed; // no Now Playing item in RodaPE
            chkEnableSettingsMenu.Visibility = Visibility.Collapsed;     // no Settings menu in RodaPE (2050)
            chkEnableDesktopMenu.Visibility = Visibility.Collapsed;      // no virtual desktops in RodaPE (2195A)
            chkEnableFrontProgramMenu.Visibility = Visibility.Collapsed; // no front-program menu in RodaPE (1925A)
            txtDesktopReach.Visibility = Visibility.Collapsed;
            chkEnableFolderStrip.Visibility = Visibility.Collapsed;      // no strip beside Open and Save boxes in RodaPE (4313A)
            // RodaPE change (2 Dec 2026, card 418): the Volume item is not in the PE build, and (1179B) the network item
            // is always on there: the "Menu bar items" list greys both in the PE (MenuBarItemSwitches, 6 Dec 2026)
            // Roda change (4 Dec 2026, 3B): the PE has no Action Center item, so no tick for it
            chkEnableMenuExtraActionCenter.Visibility = Visibility.Collapsed;
#endif
        }

        // Roda addition (4 Dec 2026, 919A-925B): the Screenshots group. Format and delay are stored as "jpg"/"png" and
        // seconds, so these two lists are filled by hand; the after-grab list binds its index directly.
        private static readonly int[] ScreenGrabDelays = { 0, 3, 5, 10 };

        // Roda change (6 Dec 2026, 1900B): the action centre's place list (1765) is now the "Menu bar items" list,
        // SettingsMenuBarPanels.cs

        private void loadScreenGrabSettings()
        {
            cboScreenGrabFormat.SelectedIndex = string.Equals(_settings.ScreenGrabFormat, "png", StringComparison.OrdinalIgnoreCase) ? 1 : 0;
            int d = Array.IndexOf(ScreenGrabDelays, _settings.ScreenGrabDelay);
            cboScreenGrabDelay.SelectedIndex = d < 0 ? 0 : d;
#if RODAPE
            // RodaPE has no Send to AI, so no tick for it either
            chkScreenGrabShowSendToAi.Visibility = Visibility.Collapsed;
#endif
        }

        private void cboScreenGrabFormat_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_settings == null || cboScreenGrabFormat.SelectedIndex < 0) return;
            _settings.ScreenGrabFormat = cboScreenGrabFormat.SelectedIndex == 1 ? "png" : "jpg";
        }

        private void cboScreenGrabDelay_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (_settings == null || cboScreenGrabDelay.SelectedIndex < 0) return;
            _settings.ScreenGrabDelay = ScreenGrabDelays[cboScreenGrabDelay.SelectedIndex];
        }

        private void loadShellDependentSettings()
        {
            if (EnvironmentHelper.IsAppRunningAsShell)
            {
                chkEnableWinKey.Visibility = Visibility.Visible;
            }
        }


        #region Notification area icon drag and drop

        private Point? startPoint = null;
        private bool inDrag = false;

        // receive drop functions
        private void UnpinnedIcons_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(NotifyIcon)))
            {
                NotifyIcon dropData = e.Data.GetData(typeof(NotifyIcon)) as NotifyIcon;

                if (dropData.IsPinned) e.Effects = DragDropEffects.Move;
                else e.Effects = DragDropEffects.None;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        private void PinnedIcons_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(NotifyIcon)))
            {
                e.Effects = DragDropEffects.Move;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        private void UnpinnedIcons_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(NotifyIcon)))
            {
                NotifyIcon dropData = e.Data.GetData(typeof(NotifyIcon)) as NotifyIcon;

                if (dropData.IsPinned)
                {
                    dropData.Unpin();
                    _settings.PinnedNotifyIcons = _shellManager.NotificationArea.PinnedNotifyIcons;
                }
            }

            e.Handled = true;
        }

        private void PinnedIcons_Drop(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(NotifyIcon)))
            {
                NotifyIcon dropData = e.Data.GetData(typeof(NotifyIcon)) as NotifyIcon;

                dropData.Pin();
                _settings.PinnedNotifyIcons = _shellManager.NotificationArea.PinnedNotifyIcons;
            }

            e.Handled = true;
        }

        private void icon_DragOver(object sender, DragEventArgs e)
        {
            if (e.Data.GetDataPresent(typeof(NotifyIcon)))
            {
                Border border = sender as Border;
                NotifyIcon existingNotifyIcon = border.DataContext as NotifyIcon;
                NotifyIcon dropData = e.Data.GetData(typeof(NotifyIcon)) as NotifyIcon;

                // allow move if we are dragging into pinned items, out of pinned items, or we are rearranging inside pinned items
                if (dropData.IsPinned || existingNotifyIcon.IsPinned) e.Effects = DragDropEffects.Move;
                else e.Effects = DragDropEffects.None;
            }
            else
            {
                e.Effects = DragDropEffects.None;
            }

            e.Handled = true;
        }

        private void icon_Drop(object sender, DragEventArgs e)
        {
            Border border = sender as Border;
            NotifyIcon existingNotifyIcon = border.DataContext as NotifyIcon;

            if (e.Data.GetDataPresent(typeof(NotifyIcon)))
            {
                NotifyIcon dropData = e.Data.GetData(typeof(NotifyIcon)) as NotifyIcon;

                if (existingNotifyIcon.IsPinned)
                {
                    // pinned area; allow sorting
                    dropData.Pin(existingNotifyIcon.PinOrder);
                }
                else
                {
                    // non-pinned icons area
                    dropData.Unpin();
                }

                _settings.PinnedNotifyIcons = _shellManager.NotificationArea.PinnedNotifyIcons;
            }

            e.Handled = true;
        }

        // send drag functions
        private void icon_PreviewMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
        {
            // Store the mouse position
            startPoint = e.GetPosition(this);
        }

        private void icon_PreviewMouseMove(object sender, MouseEventArgs e)
        {
            if (!inDrag && startPoint != null)
            {
                inDrag = true;

                Point mousePos = e.GetPosition(this);
                Vector diff = (Point)startPoint - mousePos;

                if (mousePos.Y <= ActualHeight && ((Point)startPoint).Y <= ActualHeight && e.LeftButton == MouseButtonState.Pressed && (Math.Abs(diff.X) > SystemParameters.MinimumHorizontalDragDistance || Math.Abs(diff.Y) > SystemParameters.MinimumVerticalDragDistance))
                {
                    Border border = sender as Border;
                    NotifyIcon notifyIcon = border.DataContext as NotifyIcon;

                    try
                    {
                        DragDrop.DoDragDrop(border, notifyIcon, DragDropEffects.Move);
                    }
                    catch { }

                    // reset the stored mouse position
                    startPoint = null;
                }
                else if (e.LeftButton != MouseButtonState.Pressed)
                {
                    // reset the stored mouse position
                    startPoint = null;
                }

                inDrag = false;
            }

            e.Handled = true;
        }

        #endregion

        #region Starting Roda (3012A)

        private enum StartWay { WindowsOnly, BesideWindows, AsDesktop }

        /// <summary>3012A (13 Dec 2026): "When you sign in", one pick in three cards: Windows only, Roda beside Windows,
        /// Roda as your desktop. It replaces the sign-in tick and the shell switch (card 490).</summary>
        private void showStartPick()
        {
#if RODAPE
            SettingsTabs.Items.Remove(TabStarting);   // in a PE Roda is always the desktop, and its folder is the stick's
#else
            StartWay now = StartWay.WindowsOnly;
            try
            {
                now = ShellSwitch.IsRodaTheShell() ? StartWay.AsDesktop : SignInStart.IsOn() ? StartWay.BesideWindows : StartWay.WindowsOnly;
            }
            catch (Exception e)
            {
                ShellLogger.Error($"SettingsWindow: Unable to read how Roda starts: {e.Message}");
            }
            pnlStartPick.Children.Clear();
            var cards = new System.Windows.Controls.Primitives.UniformGrid { Columns = 3, Margin = new Thickness(5, 4, 5, 4) };
            cards.Children.Add(startCard(StartWay.WindowsOnly, "Windows only", "Roda starts when you open it.", now));
            cards.Children.Add(startCard(StartWay.BesideWindows, "Roda beside Windows", "Roda starts when you sign in. Windows' taskbar and Explorer stay underneath.", now));
            cards.Children.Add(startCard(StartWay.AsDesktop, "Roda as your desktop", "From the next sign-in Roda is the whole desktop.", now));
            pnlStartPick.Children.Add(cards);
            pnlStartPick.Children.Add(new TextBlock
            {
                Text = "If Roda as your desktop cannot start, Windows' desktop comes back by itself. \"Go back to Explorer\" in the Start menu also brings it back.",
                Margin = new Thickness(5, 2, 5, 8), TextWrapping = TextWrapping.Wrap, MaxWidth = 560, Opacity = 0.75, HorizontalAlignment = HorizontalAlignment.Left,
            });
#endif
        }

#if !RODAPE
        private Border startCard(StartWay way, string title, string text, StartWay now)
        {
            bool on = way == now;
            var body = new StackPanel { Orientation = Orientation.Vertical };
            body.Children.Add(new TextBlock { Text = title, FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 0, 3) });
            body.Children.Add(new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, Opacity = 0.8 });
            var card = new DecoBorder
            {
                Child = body,
                Padding = new Thickness(10, 8, 10, 10),
                Margin = new Thickness(0, 0, 8, 0),
                BorderThickness = new Thickness(on ? 2 : 1),
                Cursor = System.Windows.Input.Cursors.Hand,
            };
            card.SetResourceReference(Border.BorderBrushProperty, on ? "RodaAccent" : "RodaBarLine");
            if (on) card.SetResourceReference(Border.BackgroundProperty, "RodaBarActive");
            else card.Background = System.Windows.Media.Brushes.Transparent;
            card.MouseLeftButtonUp += (s, e) => pickStart(way, now);
            IconFrame.MakeKeyboardButton(card, () => pickStart(way, now), title);
            card.SetResourceReference(FocusVisualStyleProperty, "RodaKeyFocus");
            System.Windows.Automation.AutomationProperties.SetItemStatus(card, on ? Roda.Common.Localization.AutoTranslate.Text("Selected") : "");
            return card;
        }

        private void pickStart(StartWay way, StartWay now)
        {
            if (way == now) return;
            try
            {
                if (way == StartWay.AsDesktop)
                {
                    if (ShellSwitch.MakeRodaTheShell()) ShellSwitch.OfferSignOut(Roda.Common.Localization.AutoTranslate.Text("Roda becomes your whole desktop."));
                }
                else if (now != StartWay.AsDesktop || ShellSwitch.MakeExplorerTheShell())
                {
                    // Roda change (11 Dec 2026): a sign-in task in place of the Run value, which Windows delays
                    SignInStart.Set(way == StartWay.BesideWindows);
                    if (now == StartWay.AsDesktop)
                        ShellSwitch.OfferSignOut(Roda.Common.Localization.AutoTranslate.Text(way == StartWay.BesideWindows
                            ? "Windows' desktop comes back, with Roda beside it."
                            : "Windows' desktop comes back."));
                }
            }
            catch (Exception exception)
            {
                ShellLogger.Error($"SettingsWindow: Unable to change how Roda starts: {exception.Message}");
            }
            showStartPick();
        }
#endif
        #endregion

        // 2884A (13 Dec 2026): filter settings tabs by keyword in the sidebar search box, keeping RodaPE-hidden tabs hidden.
        private readonly HashSet<TabItem> _hiddenByFilter = new HashSet<TabItem>();
        private readonly HashSet<TabItem> _shownByFilter = new HashSet<TabItem>();

        /// <summary>3010A: a part's own page, hidden in the list (Tag "part" in SettingsUI.xaml or where it is made).</summary>
        internal static bool IsPartPage(TabItem tab) => Equals(tab.Tag, "part");

        private void txtSettingsFilter_PreviewKeyDown(object sender, System.Windows.Input.KeyEventArgs e)
        {
            if (e.Key == System.Windows.Input.Key.Escape && !string.IsNullOrEmpty(txtSettingsFilter.Text))
            {
                txtSettingsFilter.Text = "";
                e.Handled = true;
            }
        }

        private void txtSettingsFilter_TextChanged(object sender, TextChangedEventArgs e)
        {
            string query = (txtSettingsFilter.Text ?? "").Trim();
            txtSettingsFilterHint.Visibility = query.Length == 0 ? Visibility.Visible : Visibility.Collapsed;

            // restore tabs previously hidden or shown by this filter before applying the new query
            foreach (TabItem hidden in _hiddenByFilter) hidden.Visibility = Visibility.Visible;
            _hiddenByFilter.Clear();
            foreach (TabItem shown in _shownByFilter) shown.Visibility = Visibility.Collapsed;
            _shownByFilter.Clear();

            if (query.Length == 0) return;

            // 3010A: the five pages and every part's own page (hidden in the list until a search finds it)
            TabItem firstMatch = null;
            foreach (object obj in SettingsTabs.Items)
            {
                if (!(obj is TabItem tab)) continue;
                bool part = IsPartPage(tab);
                if (!part && tab.Visibility != Visibility.Visible) continue;
                bool match = TabMatches(tab, query);
                if (match && firstMatch == null) firstMatch = tab;
                if (match && part)
                {
                    tab.Visibility = Visibility.Visible;
                    _shownByFilter.Add(tab);
                }
                else if (!match && !part)
                {
                    tab.Visibility = Visibility.Collapsed;
                    _hiddenByFilter.Add(tab);
                }
            }

            if (firstMatch != null && (SettingsTabs.SelectedItem is TabItem sel && sel.Visibility != Visibility.Visible))
                SettingsTabs.SelectedItem = firstMatch;
        }

        private static bool TabMatches(TabItem tab, string query)
        {
            if (ContainsText(tab.Header, query)) return true;
            return ElementMatches(tab.Content, query);
        }

        private static bool ElementMatches(object node, string query)
        {
            if (node == null) return false;
            if (node is string s) return s.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            if (node is UIElement ui && ui.Visibility != Visibility.Visible) return false;
            if (node is TextBlock tb && ContainsText(tb.Text, query)) return true;
            if (node is ContentControl cc && ContainsText(cc.Content, query)) return true;
            if (node is HeaderedContentControl hcc && ContainsText(hcc.Header, query)) return true;
            if (node is DependencyObject dep)
            {
                foreach (object child in LogicalTreeHelper.GetChildren(dep))
                    if (ElementMatches(child, query)) return true;
            }
            return false;
        }

        private static bool ContainsText(object obj, string query)
        {
            if (obj is string s) return s.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            if (obj is TextBlock tb && !string.IsNullOrEmpty(tb.Text)) return tb.Text.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            if (obj is Label lb && lb.Content is string ls) return ls.IndexOf(query, StringComparison.OrdinalIgnoreCase) >= 0;
            return false;
        }

        /// <summary>
        /// Handles the Closing event of the window to save the settings.
        /// </summary>
        /// <param name="sender">The source of the event.</param>
        /// <param name="e">Arguments for the event.</param>
        private void Window_Closing(object sender, System.ComponentModel.CancelEventArgs e)
        {
            _settings.PropertyChanged -= Settings_PropertyChanged;
            if (_uiService.SettingsUi == this) _uiService.SettingsUi = null;   // a part's card is not Roda settings
            // handled in code with 3as (13 Dec 2026): a new language is drawn by a new Roda, started as the window closes
            if (_settings.Language != _languageDrawn && _rodaApplication.RestartRoda()) _languageDrawn = _settings.Language;   // one restart, whatever number of cards close
        }

        private void Window_SourceInitialized(object sender, EventArgs e)
        {
            WindowInteropHelper helper = new WindowInteropHelper(this);
            HwndSource source = HwndSource.FromHwnd(helper.Handle);
            source?.AddHook(WndProc);

            cboDesktopBackgroundType_SelectionChanged(null, null);

            NativeMethods.SetForegroundWindow(helper.Handle);

        }

        public IntPtr WndProc(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            if (msg == (int)NativeMethods.WM.SETTINGCHANGE &&
                wParam.ToInt32() == (int)NativeMethods.SPI.SETDESKWALLPAPER)
            {
                loadDesktopBackgroundSettings();

                handled = true;
                return new IntPtr(NativeMethods.MA_NOACTIVATE);
            }

            return IntPtr.Zero;
        }

        // Roda addition (16 Dec 2026, 121B): the file manager pick. Dossier is found where Roda's Spokes page puts it, then
        // where its own setup puts it (per user, or for all users). The row stays hidden when there is no Dossier.
        private string _dossierPath;
        private bool _fileManagerShown;

        private void ShowFileManagerChoice()
        {
            _dossierPath = FindDossier();
            bool dossierPicked = FileManagerChoice.IsDossier(_settings.FileManager);
            if (_dossierPath == null && !dossierPicked) return;
            bool explorerPicked = string.Equals(Path.GetFileName(Environment.ExpandEnvironmentVariables(_settings.FileManager ?? "")),
                "explorer.exe", StringComparison.OrdinalIgnoreCase);
            cboFileManager.SelectedIndex = dossierPicked ? 1 : explorerPicked ? 0 : -1;   // another program set by hand: neither shown, nothing changed
            pnlFileManager.Visibility = Visibility.Visible;
            _fileManagerShown = true;
        }

        private static string FindDossier()
        {
            var manager = Roda.MenuBar.Spokes.SpokeManager.Instance;
            var part = manager.Find("dossier");
            var places = new List<string>();
            if (part != null && manager.IsThere(part)) places.Add(Path.Combine(manager.PlaceOf(part).Folder, "dossier.exe"));
            places.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs", "Dossier", "dossier.exe"));
            places.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "Dossier", "dossier.exe"));
            return places.FirstOrDefault(File.Exists);
        }

        private void cboFileManager_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (!_fileManagerShown || cboFileManager.SelectedIndex < 0) return;
            if (cboFileManager.SelectedIndex == 1)
            {
                if (_dossierPath != null) _settings.FileManager = _dossierPath;
            }
            else
            {
                _settings.FileManager = FileManagerChoice.Explorer;
            }
        }

        // 3931: through the manager, which also gives each screen its desktop, or gives them back (it ignores a value it already has, as the binding ticks the box on opening)
        private void chkScreenDesktops_Changed(object sender, RoutedEventArgs e)
        {
#if !RODAPE
            if (Roda.VirtualDesktops.ScreenDesktops.Current is { } screens) screens.Enabled = chkScreenDesktops.IsChecked == true;
#endif
        }

        private void btnDesktopHomeSelect_Click(object sender, RoutedEventArgs e)
        {
            System.Windows.Forms.FolderBrowserDialog fbd = new System.Windows.Forms.FolderBrowserDialog();
            fbd.Description = Common.Localization.DisplayString.sDesktop_BrowseTitle;
            fbd.ShowNewFolderButton = false;
            fbd.SelectedPath = _settings.DesktopDirectory;

            if (fbd.ShowDialog() == System.Windows.Forms.DialogResult.OK)
            {
                _settings.DesktopDirectory = fbd.SelectedPath;
                txtDesktopHome.Text = fbd.SelectedPath;
            }
        }

        private void radMenuBarEdgeTop_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.MenuBarEdge = AppBarEdge.Top;
            _settings.TaskbarEdge = AppBarEdge.Bottom;   // the picture shows the window bar on the other edge
        }

        private void radMenuBarEdgeBottom_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.MenuBarEdge = AppBarEdge.Bottom;
            _settings.TaskbarEdge = AppBarEdge.Top;
        }

        private void radTaskbarMode0_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarMode = 0;
        }

        private void radTaskbarMode1_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarMode = 1;
        }

        private void radTaskbarMode2_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarMode = 2;
        }

        private void radTaskbarMode3_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarMode = Settings.WindowBarHidesWhenNeeded;
        }

        private void btnSwapBars_Click(object sender, RoutedEventArgs e)
        {
            _settings.SwapBarEdges();
        }

        private void btnSwapPanels_Click(object sender, RoutedEventArgs e)
        {
            _settings.SwapPanelSides = !_settings.SwapPanelSides;
        }

        private void radTaskbarPosBottom_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarEdge = AppBarEdge.Bottom;
        }

        private void radTaskbarPosTop_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarEdge = AppBarEdge.Top;
        }

        private void radTaskbarSize0_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarIconSize = IconSize.Large;
        }

        private void radTaskbarSize1_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarIconSize = IconSize.Small;
        }

        private void radTaskbarSize10_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarIconSize = IconSize.Medium;
        }

        private void radTaskbarMiddleClick0_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarMiddleClick = 0;
        }

        private void radTaskbarMiddleClick1_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarMiddleClick = 1;
        }

        private void radTaskbarGrouping0_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarGroupingStyle = 0;
        }

        private void radTaskbarGrouping1_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarGroupingStyle = 1;
        }

        private void radTaskbarGrouping2_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarGroupingStyle = 2;
        }

        private void radTaskbarMultiMonMode0_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarMultiMonMode = 0;
        }

        private void radTaskbarMultiMonMode1_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarMultiMonMode = 1;
        }

        private void radTaskbarMultiMonMode2_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.TaskbarMultiMonMode = 2;
        }

        private void radDesktopLabelPos0_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.DesktopLabelPosition = 0;
        }

        private void radDesktopLabelPos1_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.DesktopLabelPosition = 1;
        }

        private void radDesktopIconSize0_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.DesktopIconSize = IconSize.Large;
        }

        private void radDesktopIconSize2_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.DesktopIconSize = IconSize.ExtraLarge;
        }

        private void radTrayMode0_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.SysTrayAlwaysExpanded = false;
        }

        private void radTrayMode1_Checked(object sender, RoutedEventArgs e)
        {
            if (_loadingRadios) return;
            _settings.SysTrayAlwaysExpanded = true;
        }

        private void cboRodaMenuHotKey_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cboRodaMenuHotKeyMod1.SelectedValue == null || cboRodaMenuHotKeyMod2.SelectedValue == null || cboRodaMenuHotKeyKey.SelectedValue == null)
            {
                return;
            }
            string[] hotkey = { cboRodaMenuHotKeyMod1.SelectedValue.ToString(), cboRodaMenuHotKeyMod2.SelectedValue.ToString(), cboRodaMenuHotKeyKey.SelectedValue.ToString() };

            if (_settings.MenuHotKey[0] == hotkey[0] && _settings.MenuHotKey[1] == hotkey[1] && _settings.MenuHotKey[2] == hotkey[2])
            {
                return;
            }
            _settings.MenuHotKey = hotkey;
        }

        private void cboDesktopOverlayHotKey_OnSelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cboDesktopOverlayHotKeyMod1.SelectedValue == null || cboDesktopOverlayHotKeyMod2.SelectedValue == null || cboDesktopOverlayHotKeyKey.SelectedValue == null)
            {
                return;
            }
            string[] hotkey = { cboDesktopOverlayHotKeyMod1.SelectedValue.ToString(), cboDesktopOverlayHotKeyMod2.SelectedValue.ToString(), cboDesktopOverlayHotKeyKey.SelectedValue.ToString() };

            if (_settings.DesktopOverlayHotKey[0] == hotkey[0] && _settings.DesktopOverlayHotKey[1] == hotkey[1] && _settings.DesktopOverlayHotKey[2] == hotkey[2])
            {
                return;
            }
            _settings.DesktopOverlayHotKey = hotkey;
        }

        private void btnOpenLogsFolder_OnClick(object sender, RoutedEventArgs e)
        {
            _commandService.InvokeCommand("OpenLocationInWindow", ("Path", RodaApplication.LogsFolder));
        }

        // 1850B: the desktop's right-click opens the Wallpaper page; the Desktop page is one click further
        private void btnDesktopSettings_Click(object sender, RoutedEventArgs e) => _commandService.InvokeCommand("OpenRodaSettings", ("TabIdentifier", "desktop"));

        #region Desktop Background
        private void loadDesktopBackgroundSettings()
        {
            cboDesktopBackgroundType.Items.Clear();
            cboWindowsBackgroundStyle.Items.Clear();
            cboRodaBackgroundStyle.Items.Clear();

            #region windowsDefaultBackground

            ComboBoxItem windowsDefaultBackgroundItem = new ComboBoxItem()
            {
                Name = "windowsDefaultBackground",
#if RODAPE
                Content = Common.Localization.DisplayString.sSettings_Desktop_BackgroundType_windowsDefaultBackground,
#else
                Content = "A picture",   // 1850B: Windows' picture; or the picture of Roda's own that was saved before, as the shell (pictureType)
#endif
                Tag = windowsImageBackgroundStackPanel
            };

            cboDesktopBackgroundType.Items.Add(windowsDefaultBackgroundItem);

            RodaWallpaperStyle style = WindowsWallpaper.Fit();

            showWindowsPicture();

            #endregion

            foreach (var backgroundStyleItem in Enum.GetValues(typeof(RodaWallpaperStyle)).Cast<RodaWallpaperStyle>())
            {
                string display;

                switch (backgroundStyleItem)
                {
                    case RodaWallpaperStyle.Center:
                        display = Common.Localization.DisplayString.sSettings_Desktop_BackgroundStyle_Center;
                        break;
                    case RodaWallpaperStyle.Fill:
                        display = Common.Localization.DisplayString.sSettings_Desktop_BackgroundStyle_Fill;
                        break;
                    case RodaWallpaperStyle.Fit:
                        display = Common.Localization.DisplayString.sSettings_Desktop_BackgroundStyle_Fit;
                        break;
                    case RodaWallpaperStyle.Span:
                        display = Common.Localization.DisplayString.sSettings_Desktop_BackgroundStyle_Span;
                        break;
                    case RodaWallpaperStyle.Stretch:
                        display = Common.Localization.DisplayString.sSettings_Desktop_BackgroundStyle_Stretch;
                        break;
                    case RodaWallpaperStyle.Tile:
                        display = Common.Localization.DisplayString.sSettings_Desktop_BackgroundStyle_Tile;
                        break;
                    default:
                        display = backgroundStyleItem.ToString();
                        break;
                }

                // windows
                bool windowsFit = true;
#if !RODAPE
                windowsFit = backgroundStyleItem != RodaWallpaperStyle.Span;   // Span is one of the three ways of the Screens line, not a fit (1851C)
#endif
                if (windowsFit)
                {
                    ComboBoxItem cboWindowsItem = new ComboBoxItem()
                    {
                        Tag = backgroundStyleItem,
                        Content = display
                    };
                    cboWindowsBackgroundStyle.Items.Add(cboWindowsItem);

                    if (backgroundStyleItem == style) cboWindowsItem.IsSelected = true;
                }

                if (EnvironmentHelper.IsAppRunningAsShell)
                {
                    // image
                    ComboBoxItem cboImageItem = new ComboBoxItem()
                    {
                        Tag = backgroundStyleItem,
                        Content = display
                    };
                    cboRodaBackgroundStyle.Items.Add(cboImageItem);

                    if (backgroundStyleItem == (RodaWallpaperStyle)_settings.BackgroundImageStyle) cboImageItem.IsSelected = true;
                }
            }

            if (EnvironmentHelper.IsAppRunningAsShell)
            {
                #region  imageWallpaper
                ComboBoxItem rodaImageWallpaperItem = new ComboBoxItem()
                {
                    Name = "imageWallpaper",
                    Content = Common.Localization.DisplayString.sSettings_Desktop_BackgroundType_imageWallpaper,
                    Tag = rodaImageBackgroundStackPanel
                };
#if RODAPE
                cboDesktopBackgroundType.Items.Add(rodaImageWallpaperItem);
#endif
                txtRodaBackgroundPath.Text = _settings.BackgroundImagePath;
                #endregion

                // Roda change (5 Dec 2026, 1649A, the owner): no video wallpaper (Cairo's "Video" choice is removed)
                // RodaPE change (5 Dec 2026, the owner): no Bing picture of the day in either build (was desktop-only, card 412)
            }

#if !RODAPE
            cboDesktopBackgroundType.Items.Add(new ComboBoxItem { Name = Settings.SolidColour, Content = "Solid colour" });   // 1854A
            cboDesktopBackgroundType.Items.Add(new ComboBoxItem { Name = Settings.SlideshowType, Content = "Slideshow" });   // 1853A
            buildSlideshowPanel();
            buildWays();
#endif
            if (cboDesktopBackgroundType.Items.Count == 1) desktopBackgroundTypeStackPanel.Visibility = Visibility.Collapsed;
            selectBackgroundType();
        }

        private void showWindowsPicture() => txtWindowsBackgroundPath.Text = WindowsWallpaper.Current();

        private void selectBackgroundType()
        {
            _loadingBackground = true;   // showing the item must not replace the saved type (card 3426)
            string saved = _settings.DesktopBackgroundType;
#if !RODAPE
            if (saved == ImageWallpaper) saved = Settings.WindowsBackground;   // "A picture" is both (1850B)
#endif
            cboDesktopBackgroundType.SelectedItem = cboDesktopBackgroundType.Items.Cast<ComboBoxItem>().FirstOrDefault(i => i.Name == saved)
                ?? cboDesktopBackgroundType.Items[0];
            _loadingBackground = false;
        }

        private const string ImageWallpaper = "imageWallpaper";

        /// <summary>1850B: Roda's own picture saved before is kept as it is, and "A picture" shows it, until a new picture is picked.
        /// It is drawn only as the shell.</summary>
        private string pictureType() => EnvironmentHelper.IsAppRunningAsShell && !string.IsNullOrEmpty(_settings.BackgroundImagePath) ? ImageWallpaper : Settings.WindowsBackground;

        private void showBackgroundColour()
        {
#if !RODAPE
            showColourLine();
            showSlideshowPanel((cboDesktopBackgroundType.SelectedItem as ComboBoxItem)?.Name == Settings.SlideshowType);
            showWays();
#endif
        }

        /// <summary>1854A: the colour's line is there for a solid colour, and for a picture with edges around it.</summary>
        private void showColourLine()
        {
#if !RODAPE
            var type = cboDesktopBackgroundType.SelectedItem as ComboBoxItem;
            ComboBox styles = _settings.DesktopBackgroundType == ImageWallpaper ? cboRodaBackgroundStyle : cboWindowsBackgroundStyle;
            bool edges = (styles.SelectedItem as ComboBoxItem)?.Tag is RodaWallpaperStyle.Fit or RodaWallpaperStyle.Center;
            backgroundColourStackPanel.Visibility = type?.Name == Settings.SolidColour || edges ? Visibility.Visible : Visibility.Collapsed;
            backgroundColourSwatch.Background = new System.Windows.Media.SolidColorBrush(WindowsWallpaper.Colour());
#endif
        }

        private void btnBackgroundColour_Click(object sender, RoutedEventArgs e)
        {
            var now = WindowsWallpaper.Colour();
            using var picker = new System.Windows.Forms.ColorDialog { FullOpen = true, Color = System.Drawing.Color.FromArgb(now.R, now.G, now.B) };
            if (picker.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
            WindowsWallpaper.SetColour(System.Windows.Media.Color.FromRgb(picker.Color.R, picker.Color.G, picker.Color.B));
            showBackgroundColour();
        }

        private void btnWindowsBackgroundFileBrowse_Click(object sender, RoutedEventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = GetImageFilter()
            })
            {
                if (dlg.SafeShowDialog() == System.Windows.Forms.DialogResult.OK) setWindowsPicture(dlg.FileName);
            }
        }

        private void setWindowsPicture(string file)
        {
#if !RODAPE
            if (_settings.DesktopBackgroundType == ImageWallpaper)
            {
                // 1850B: a new picture ends Roda's own: it is Windows' picture now, with the fit it had
                var (style, tile) = WindowsWallpaper.StyleValues((RodaWallpaperStyle)_settings.BackgroundImageStyle);
                Registry.SetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallpaperStyle", style);
                Registry.SetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "TileWallpaper", tile);
                _settings.BackgroundImagePath = null;
                _settings.DesktopBackgroundType = Settings.WindowsBackground;
            }
#endif
            txtWindowsBackgroundPath.Text = file;
            Registry.SetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "Wallpaper", file);

            NativeMethods.SystemParametersInfo(NativeMethods.SPI.SETDESKWALLPAPER, 0, file, (NativeMethods.SPIF.UPDATEINIFILE | NativeMethods.SPIF.SENDWININICHANGE));
#if !RODAPE
            _settings.PictureEach = false;   // one picture for every screen, as Windows does it
            showPicturePanels();
            showWays();
#endif
        }

        private void btnRodaBackgroundFileBrowse_Click(object sender, RoutedEventArgs e)
        {
            using (OpenFileDialog dlg = new OpenFileDialog
            {
                Filter = GetImageFilter()
            })
            {
                if (dlg.SafeShowDialog() != System.Windows.Forms.DialogResult.OK) return;
#if RODAPE
                txtRodaBackgroundPath.Text = dlg.FileName;
                _settings.BackgroundImagePath = dlg.FileName;
#else
                setWindowsPicture(dlg.FileName);
#endif
            }
        }

        private string GetImageFilter()
        {
            StringBuilder stringBuilder = new StringBuilder();
            stringBuilder.Append("Image Files|");
            foreach (var codec in ImageCodecInfo.GetImageEncoders())
            {
                stringBuilder.Append($"{codec.FilenameExtension};");
            }

            return stringBuilder.ToString();
        }

        private void cboDesktopBackgroundType_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            if (cboDesktopBackgroundType.SelectedItem != null)
            {
                ComboBoxItem item = cboDesktopBackgroundType.SelectedItem as ComboBoxItem;
                string type = item.Name;
#if !RODAPE
                if (type == Settings.WindowsBackground)   // already a picture: it stays what it is; from another choice it is the saved picture of Roda's own, if any
                    type = _settings.DesktopBackgroundType is ImageWallpaper or Settings.WindowsBackground ? _settings.DesktopBackgroundType : pictureType();
#endif
                if (!_loadingBackground) _settings.DesktopBackgroundType = type;
                showPicturePanels();
                showWindowsPicture();
            }
            showBackgroundColour();
        }

        private void showPicturePanels()
        {
            object panel = (cboDesktopBackgroundType.SelectedItem as ComboBoxItem)?.Tag;
#if !RODAPE
            if (panel == windowsImageBackgroundStackPanel && _settings.DesktopBackgroundType == ImageWallpaper) panel = rodaImageBackgroundStackPanel;
#endif
            windowsImageBackgroundStackPanel.Visibility = panel == windowsImageBackgroundStackPanel ? Visibility.Visible : Visibility.Collapsed;
            rodaImageBackgroundStackPanel.Visibility = panel == rodaImageBackgroundStackPanel ? Visibility.Visible : Visibility.Collapsed;
        }

        private bool _loadingBackground;

        private void cboWindowsBackgroundStyle_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            showColourLine();   // not showWays: it sets this list to Windows' style, which is still the old one here
            if (cboWindowsBackgroundStyle.SelectedItem != null)
            {
                var fit = (RodaWallpaperStyle)(cboWindowsBackgroundStyle.SelectedItem as ComboBoxItem).Tag;
                var (wallpaperStyle, tileWallpaper) = WindowsWallpaper.StyleValues(fit);
                string origWallpaperStyle = Registry
                    .GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallpaperStyle", "2").ToString();
                string origTileWallpaper = Registry
                    .GetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "TileWallpaper", "0").ToString();

                // since we run here when settings opens, don't set background if nothing changed
                if (origWallpaperStyle != wallpaperStyle || origTileWallpaper != tileWallpaper)
                {
                    showWindowsPicture();
                    if (txtWindowsBackgroundPath.Text.Length == 0) return;   // hidden by a solid colour (1854A), or none: setting "" would take the picture away

#if !RODAPE
                    if (_settings.PictureEach)   // a picture for each screen: setting the picture again would give every screen the same (1851C)
                    {
                        _ = Task.Run(() => WindowsWallpaper.SetFit(fit));
                        return;
                    }
#endif
                    Registry.SetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "WallpaperStyle", wallpaperStyle);
                    Registry.SetValue(@"HKEY_CURRENT_USER\Control Panel\Desktop", "TileWallpaper", tileWallpaper);

                    NativeMethods.SystemParametersInfo(NativeMethods.SPI.SETDESKWALLPAPER, 0,
                        txtWindowsBackgroundPath.Text,
                        (NativeMethods.SPIF.UPDATEINIFILE | NativeMethods.SPIF.SENDWININICHANGE));
                }
            }
        }

        private void cboRodaBackgroundStyle_SelectionChanged(object sender, SelectionChangedEventArgs e)
        {
            showBackgroundColour();
            if (cboRodaBackgroundStyle.SelectedItem != null)
            {
                int selected = (int)(cboRodaBackgroundStyle.SelectedItem as ComboBoxItem).Tag;
                if (_settings.BackgroundImageStyle != selected)
                    _settings.BackgroundImageStyle = selected;
            }
        }

        #endregion
    }
}