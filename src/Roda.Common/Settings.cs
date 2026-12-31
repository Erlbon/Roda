using Roda.Common.Logging;
using ManagedShell.AppBar;
using ManagedShell.Common.Enums;
using ManagedShell.WindowsTray;
using System;
using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Runtime.CompilerServices;
using System.Text.Json.Serialization;

namespace Roda.Common
{
    public partial class Settings : INotifyPropertyChanged
    {
        private static readonly object _instanceLock = new object();
        private static Settings instance;

        public static Settings Instance
        {
            get
            {
                if (instance == null)
                {
                    lock (_instanceLock)
                    {
                        if (instance == null)
                        {
                            instance = _settingsFile.Settings;
                            _isInitializing = false;
#if !RODAPE
                            // after _isInitializing, so a change is saved at once
                            if (instance.MoveOldProgramText())
                                ManagedShell.Common.Logging.ShellLogger.Info("Settings: the window bar's second line moved from the file name to the program's own name (2592A)");
#endif
                        }
                    }
                }

                return instance;
            }
        }

        // RodaPE change (2 Dec 2026, card 439A): %LOCALAPPDATA%\Roda\settings.json; the old Cairo Desktop folder's
        // settings.json is copied over once when the Roda folder does not exist yet.
        private static string _settingsPath = RodaPaths.SettingsFile;
        private static bool _isInitializing = true;
#if RODAPE
        // RodaPE change (3 Dec 2026): X: is a RAM disk, so the PE build also keeps settings.json on the Ianitor stick
        // (<stick>\ianitorpe\roda\settings.json) and reads that copy first; without it every change was lost at reboot.
        private static SettingsFile<Settings> _settingsFile = new SettingsFile<Settings>(_settingsPath, new Settings(), RodaStick.SettingsCopyPath);
#else
        private static SettingsFile<Settings> _settingsFile = new SettingsFile<Settings>(_settingsPath, new Settings());
#endif
        
        public event PropertyChangedEventHandler PropertyChanged;

        // This should not be used directly! Unfortunately it must be public for JsonSerializer.
        public Settings()
        {
            PropertyChanged += Settings_PropertyChanged;
        }

        /// <summary>See <see cref="SettingsFile{T}.StartedOver"/>.</summary>
        public static bool StartedOver => _settingsFile.StartedOver;

        /// <summary>See <see cref="SettingsFile{T}.SaveAgain"/>.</summary>
        public void ReplaceBackups() => _settingsFile.SaveAgain();

        private void Settings_PropertyChanged(object sender, PropertyChangedEventArgs e)
        {
            // Roda change (11 Dec 2026): only the live settings (Instance) save to settings.json. Another Settings object
            // (a test's, one read from JSON) used to save over the real file once Instance had been read in the process.
            if (_isInitializing || !ReferenceEquals(this, instance))
            {
                return;
            }

            _settingsFile.Settings = this;
        }

        private void OnPropertyChanged([CallerMemberName] string propertyName = "")
        {
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
        }

        protected void Set<T>(ref T field, T value, [CallerMemberName] string propertyName = "")
        {
            if (!System.Collections.Generic.EqualityComparer<T>.Default.Equals(field, value))
            {
                field = value;
                OnPropertyChanged(propertyName);
            }
        }

        protected void SetEnum<T>(ref T field, T value, [CallerMemberName] string propertyName = "") where T : Enum
        {
            if (!field.Equals(value))
            {
                if (!Enum.IsDefined(typeof(T), value))
                {
                    return;
                }

                field = value;
                OnPropertyChanged(propertyName);
            }
        }

        #region Public properties

        #region General
        private bool _isFirstRun = true;
        public bool IsFirstRun
        {
            get => _isFirstRun;
            set => Set(ref _isFirstRun, value);
        }

        private string _theme = "Default";
        public string Theme
        {
            get => _theme;
            set => Set(ref _theme, value);
        }

        // Roda addition (12 Dec 2026): the icon set in use (IconSets): "Thin", or the name of a file in IconSets
        private string _iconSet = IconSets.Thin;
        public string IconSet
        {
            get => _iconSet;
            set => Set(ref _iconSet, value);
        }

        public const string DefaultLanguage = "en_US";

        private string _language = "";
        public string Language
        {
            get
            {
                // Roda change (7 Dec 2026, 2255A): a new install starts in English, whatever Windows' language;
                // another language only when picked (Settings or the first-run window)
                if (string.IsNullOrEmpty(_language))
                {
                    _language = DefaultLanguage;
                }

                return _language;
            }
            set
            {
                if (string.IsNullOrEmpty(value))
                {
                    Set(ref _language, DefaultLanguage);
                }
                else if (_language != value)
                {
                    Set(ref _language, value);
                }
            }
        }

        #endregion

        #region Desktop
        private bool _enableDesktop = true;
        public bool EnableDesktop
        {
            get => _enableDesktop;
            set => Set(ref _enableDesktop, value);
        }

        private string _desktopDirectory;
        public string DesktopDirectory
        {
            get => _desktopDirectory;
            set => Set(ref _desktopDirectory, value);
        }

        private int _desktopLabelPosition;
        public int DesktopLabelPosition
        {
            get => _desktopLabelPosition;
            set => Set(ref _desktopLabelPosition, value);
        }

        private IconSize _desktopIconSize = IconSize.ExtraLarge;
        public IconSize DesktopIconSize
        {
            get => _desktopIconSize;
            set => SetEnum(ref _desktopIconSize, value);
        }

        private bool _enableDesktopOverlayHotKey = true;
        public bool EnableDesktopOverlayHotKey
        {
            get => _enableDesktopOverlayHotKey;
            set => Set(ref _enableDesktopOverlayHotKey, value);
        }

        private string[] _desktopOverlayHotKey = { "Win", "Shift", "D" };
        public string[] DesktopOverlayHotKey
        {
            get => _desktopOverlayHotKey;
            set => Set(ref _desktopOverlayHotKey, value);
        }

        private string _desktopBackgroundType = "windowsDefaultBackground";
        public string DesktopBackgroundType
        {
            get => _desktopBackgroundType;
            // 1869A (6 Dec 2026): the image background was "cairoImageWallpaper"; a settings.json from before, or one
            // written by Ianitor's builder, still says so and gets the new value.
            set => Set(ref _desktopBackgroundType, value == "cairoImageWallpaper" ? "imageWallpaper" : value);
        }

        private string _backgroundImagePath;
        public string BackgroundImagePath
        {
            get => _backgroundImagePath;
            set => Set(ref _backgroundImagePath, value);
        }

        private int _backgroundImageStyle = 4;
        public int BackgroundImageStyle
        {
            get => _backgroundImageStyle;
            set => Set(ref _backgroundImageStyle, value);
        }

        // Roda change (5 Dec 2026, 1649A, the owner): CairoBackgroundVideoPath removed with the video wallpaper (an old
        // settings file that still has it loads: unknown keys are skipped)

        // RodaPE change (2 Dec 2026, card 442): whether the desktop and the folder stacks load folders on a background
        // thread (ManagedShell's loadAsync; Cairo's behaviour, the default). False loads them on the UI thread, which
        // may make the PE's extra COM proxy DLL unnecessary (open VM test 4, 1 Dec). Set in settings.json; no UI.
        private bool _shellFolderLoadAsync = true;
        public bool ShellFolderLoadAsync
        {
            get => _shellFolderLoadAsync;
            set => Set(ref _shellFolderLoadAsync, value);
        }
        #endregion

        #region Taskbar
        private bool _enableTaskbar = true;
        public bool EnableTaskbar
        {
            get => _enableTaskbar;
            set => Set(ref _enableTaskbar, value);
        }

        /// <summary>933: window bar mode 3 hides the bar only while the window in front reaches under it (mode 2 hides it always).</summary>
        public const int WindowBarHidesWhenNeeded = 3;

        private int _taskbarMode;
        // 867: not the old name in the file. The window bar did not follow the choice until then, so an old file can hold a 2
        // that nobody saw work, and the bar would begin to hide after an update.
        [JsonPropertyName("WindowBarMode")]
        public int TaskbarMode
        {
            get => _taskbarMode;
            set
            {
                if (_taskbarMode != value)
                {
                    if (value >= 2 && EnableMenuBarAutoHide && TaskbarEdge == MenuBarEdge)
                    {
                        // We cannot have multiple auto-hide bars on the same screen edge
                        EnableMenuBarAutoHide = false;
                    }

                    Set(ref _taskbarMode, value);
                }
            }
        }

        private AppBarEdge _TaskbarEdge = AppBarEdge.Bottom;
        public AppBarEdge TaskbarEdge
        {
            get => _TaskbarEdge;
            set
            {
                if (_TaskbarEdge != value)
                {
                    if (value == AppBarEdge.Left || value == AppBarEdge.Right)
                    {
                        // Vertical orientation is not supported
                        return;
                    }

                    if (EnableMenuBarAutoHide && TaskbarMode >= 2 && value == MenuBarEdge)
                    {
                        // We cannot have multiple auto-hide bars on the same screen edge
                        EnableMenuBarAutoHide = false;
                    }

                    SetEnum(ref _TaskbarEdge, value);
                }
            }
        }

        private IconSize _taskbarIconSize = IconSize.Medium;
        public IconSize TaskbarIconSize
        {
            get => _taskbarIconSize;
            set => SetEnum(ref _taskbarIconSize, value);
        }

        private int _taskbarGroupingStyle;
        public int TaskbarGroupingStyle
        {
            get => _taskbarGroupingStyle;
            set => Set(ref _taskbarGroupingStyle, value);
        }

        private bool _showTaskbarBadges = true;
        public bool ShowTaskbarBadges
        {
            get => _showTaskbarBadges;
            set => Set(ref _showTaskbarBadges, value);
        }

        private bool _showTaskbarLabels = true;
        public bool ShowTaskbarLabels
        {
            get => _showTaskbarLabels;
            set => Set(ref _showTaskbarLabels, value);
        }

        // Roda addition (3 Dec 2026, 841A): the names beside the icons on RodaBar's buttons (Show desktop, Window list,
        // Switch, On top). Off: icons only; the tooltips keep the names. Settings > Taskbar.
        private bool _showRodaBarButtonNames = true;
        public bool ShowRodaBarButtonNames
        {
            get => _showRodaBarButtonNames;
            set => Set(ref _showRodaBarButtonNames, value);
        }

        // Roda addition (12 Dec 2026, 2680A; the owner: "The setting would have been A, but B is the default"): the names beside
        // the icons on the menu bar's five fixed buttons (Roda menu, Programs, Places, Machines, Settings). Off: icons only,
        // the names in the tooltips, as 2616A. Settings > Menu bar > Appearance.
        private bool _showMenuBarButtonNames = false;
        public bool ShowMenuBarButtonNames
        {
            get => _showMenuBarButtonNames;
            set => Set(ref _showMenuBarButtonNames, value);
        }

        // Roda addition (8 Dec 2026, the owner: "Switch off by default (it's not doing anything right now, need to build a task
        // switcher for Roda later)"): the Switch button on RodaBar. Off by default; Settings > Taskbar turns it on.
        private bool _showRodaBarSwitch = false;
        public bool ShowRodaBarSwitch
        {
            get => _showRodaBarSwitch;
            set => Set(ref _showRodaBarSwitch, value);
        }

        // Roda addition (16 Dec 2026, the owner: show the bar without buttons around the programs): off draws each window
        // entry flat, no box at rest; hover and the active window still get their box. Settings > Taskbar.
        private bool _rodaBarFlatEntries = false;
        public bool RodaBarFlatEntries
        {
            get => _rodaBarFlatEntries;
            set => Set(ref _rodaBarFlatEntries, value);
        }

        // Roda addition (3 Dec 2026, 842B): the line under each window title on RodaBar.
        // 0 = nothing, 1 = the program's file name (dossier.exe, the old behaviour), 2 = its full path,
        // 3 = what the program calls itself (2592A, 10 Dec 2026; the default on the desktop build, not in RodaPE).
        // The tooltip and the Window list always show the full path. Settings > Taskbar.
#if RODAPE
        private int _rodaBarProgramText = 1;
#else
        private int _rodaBarProgramText = 3;
#endif
        public int RodaBarProgramText
        {
            get => _rodaBarProgramText;
            set => Set(ref _rodaBarProgramText, value);
        }

        // Roda addition (11 Dec 2026, make it just work; PR 77's known limit): 2592A made the program's own name (3) the
        // desktop build's default, but a settings.json written before it holds 1, the old default, so the window bar kept
        // showing file names until the user changed it by hand. Once, at start, a 1 from before becomes 3. The marker is
        // saved with it, so a 1 the user picks later is kept. Not called in RodaPE, where the file name is the default.
        private bool _rodaBarProgramTextMoved = false;
        public bool RodaBarProgramTextMoved
        {
            get => _rodaBarProgramTextMoved;
            set => Set(ref _rodaBarProgramTextMoved, value);
        }

        /// <summary>The one-time move of an old file-name default (1) to the program's own name (3). Returns true when it
        /// changed the line's setting. Runs once per settings file: the marker is set either way.</summary>
        public bool MoveOldProgramText()
        {
            if (RodaBarProgramTextMoved) return false;
            bool moved = RodaBarProgramText == 1;
            if (moved) RodaBarProgramText = 3;
            RodaBarProgramTextMoved = true;
            return moved;
        }

        private int _taskbarButtonWidth = 140;
        public int TaskbarButtonWidth
        {
            get => _taskbarButtonWidth;
            set => Set(ref _taskbarButtonWidth, value);
        }

        private int _taskbarButtonHeight = 29;
        public int TaskbarButtonHeight
        {
            get => _taskbarButtonHeight;
            set => Set(ref _taskbarButtonHeight, value);
        }

#if RODAPE
        private bool _enableTaskbarMultiMon;
#else
        // Roda change (2 Dec 2026, card 491): the desktop build puts a RodaBar on every screen by default
        private bool _enableTaskbarMultiMon = true;
#endif
        public bool EnableTaskbarMultiMon
        {
            get => _enableTaskbarMultiMon;
            set => Set(ref _enableTaskbarMultiMon, value);
        }

        private bool _fullWidthTaskBar;
        public bool FullWidthTaskBar
        {
            get => _fullWidthTaskBar;
            set => Set(ref _fullWidthTaskBar, value);
        }

        private int _taskbarMiddleClick;
        public int TaskbarMiddleClick
        {
            get => _taskbarMiddleClick;
            set => Set(ref _taskbarMiddleClick, value);
        }

        private bool _enableTaskbarThumbnails = true;
        public bool EnableTaskbarThumbnails
        {
            get => _enableTaskbarThumbnails;
            set => Set(ref _enableTaskbarThumbnails, value);
        }

        private int _taskbarMultiMonMode = 1;
        public int TaskbarMultiMonMode
        {
            get => _taskbarMultiMonMode;
            set => Set(ref _taskbarMultiMonMode, value);
        }
        #endregion

        #region Menu Bar
        private bool _enableMenuBar = true;
        public bool EnableMenuBar
        {
            get => _enableMenuBar;
            set => Set(ref _enableMenuBar, value);
        }

        private bool _enablePlacesMenu = true;
        public bool EnablePlacesMenu
        {
            get => _enablePlacesMenu;
            set => Set(ref _enablePlacesMenu, value);
        }

        // Roda addition (7 Dec 2026, 1930A): the Machines menu after Places, on by default; like the left side's other
        // menus it has a tick (1900B: the left side keeps its ticks). Desktop build only.
        private bool _enableMachinesMenu = true;
        public bool EnableMachinesMenu
        {
            get => _enableMachinesMenu;
            set => Set(ref _enableMachinesMenu, value);
        }

        // Roda addition (21 Dec 2026): the Tasks menu after Machines, on by default, with a tick like the left side's other menus.
        private bool _enableTaskMenu = true;
        public bool EnableTaskMenu
        {
            get => _enableTaskMenu;
            set => Set(ref _enableTaskMenu, value);
        }

        private bool _enableProgramsMenu = true;
        public bool EnableProgramsMenu
        {
            get => _enableProgramsMenu;
            set => Set(ref _enableProgramsMenu, value);
        }

        private bool _enableMenuBarShadow = true;
        public bool EnableMenuBarShadow
        {
            get => _enableMenuBarShadow;
            set => Set(ref _enableMenuBarShadow, value);
        }

        private bool _enableSysTray = true;
        public bool EnableSysTray
        {
            get => _enableSysTray;
            set => Set(ref _enableSysTray, value);
        }

        private bool _sysTrayAlwaysExpanded;
        public bool SysTrayAlwaysExpanded
        {
            get => _sysTrayAlwaysExpanded;
            set => Set(ref _sysTrayAlwaysExpanded, value);
        }

        // 13 Dec 2026 (the owner): the programs' tray icons in grey, so their colours do not stand out; off at first
        private bool _greyTrayIcons;
        public bool GreyTrayIcons
        {
            get => _greyTrayIcons;
            set => Set(ref _greyTrayIcons, value);
        }

        private bool _enableMenuHotKey = true;
        public bool EnableMenuHotKey
        {
            get => _enableMenuHotKey;
            set => Set(ref _enableMenuHotKey, value);
        }

        private string[] _menuHotKey = { "Win", "Shift", "Z" };
        public string[] MenuHotKey
        {
            get => _menuHotKey;
            set => Set(ref _menuHotKey, value);
        }

        // 1869A (6 Dec 2026): the old names of four settings. A settings.json from before the rename, or one written by
        // Ianitor's builder, still carries them. They are read from the file into the new settings; their private
        // getters always give null, which the save skips, so they are never written back, and "/ctl setting list"
        // lists only settings with a public getter.
        [JsonInclude, JsonPropertyName("CairoBackgroundImagePath")]
        public string OldBackgroundImagePath { private get => null; set { if (value != null) BackgroundImagePath = value; } }

        [JsonInclude, JsonPropertyName("CairoBackgroundImageStyle")]
        public int? OldBackgroundImageStyle { private get => null; set { if (value.HasValue) BackgroundImageStyle = value.Value; } }

        [JsonInclude, JsonPropertyName("EnableCairoMenuHotKey")]
        public bool? OldEnableMenuHotKey { private get => null; set { if (value.HasValue) EnableMenuHotKey = value.Value; } }

        [JsonInclude, JsonPropertyName("CairoMenuHotKey")]
        public string[] OldMenuHotKey { private get => null; set { if (value != null) MenuHotKey = value; } }

        private bool _enableMenuBarBlur = true;
        public bool EnableMenuBarBlur
        {
            get => _enableMenuBarBlur;
            set => Set(ref _enableMenuBarBlur, value);
        }

        // Roda change (7 Dec 2026, the owner: "short bar on the other screens by default"): on for a new install, so the
        // other screens get the short bar (MenuBarScreenModes.ModeFor); a saved setting is kept.
        private bool _enableMenuBarMultiMon = true;
        public bool EnableMenuBarMultiMon
        {
            get => _enableMenuBarMultiMon;
            set => Set(ref _enableMenuBarMultiMon, value);
        }

        // 3024A (13 Dec 2026): when Roda last looked for a newer Roda and its parts; it looks again a day later
        private DateTime? _updatesLookedAt;
        public DateTime? UpdatesLookedAt
        {
            get => _updatesLookedAt;
            set => Set(ref _updatesLookedAt, value);
        }


        // 21 Dec 2026: the owner asked for a tick to turn the daily look off; on for a new install
        private bool _autoCheckUpdates = true;
        public bool AutoCheckUpdates
        {
            get => _autoCheckUpdates;
            set => Set(ref _autoCheckUpdates, value);
        }

        // 21 Dec 2026: opt-in, off by default; ticking it is the press card 411 asks for
        private bool _autoInstallUpdates;
        public bool AutoInstallUpdates
        {
            get => _autoInstallUpdates;
            set => Set(ref _autoInstallUpdates, value);
        }

        private string[] _pinnedNotifyIcons = { NotificationArea.HEALTH_GUID, NotificationArea.POWER_GUID, NotificationArea.NETWORK_GUID, NotificationArea.VOLUME_GUID };
        public string[] PinnedNotifyIcons
        {
            get => _pinnedNotifyIcons;
            set => Set(ref _pinnedNotifyIcons, value);
        }

        private bool _enableMenuExtraVolume = true;
        public bool EnableMenuExtraVolume
        {
            get => _enableMenuExtraVolume;
            set => Set(ref _enableMenuExtraVolume, value);
        }

        private bool _enableMenuExtraActionCenter = true;
        public bool EnableMenuExtraActionCenter
        {
            get => _enableMenuExtraActionCenter;
            set => Set(ref _enableMenuExtraActionCenter, value);
        }

        // Roda change (6 Dec 2026, 1806B): "Developer tools", the control channel for scripts and AI assistants
        // (1804A, 1805A). Off until ticked; the desktop build only (RodaPE never has it).
        private bool _enableDeveloperTools;
        public bool EnableDeveloperTools
        {
            get => _enableDeveloperTools;
            set => Set(ref _enableDeveloperTools, value);
        }

        // 2815A, 3056A (14 Dec 2026): the developer channel is off again at the next start unless this is ticked
        private bool _keepDeveloperChannelOn;
        public bool KeepDeveloperChannelOn
        {
            get => _keepDeveloperChannelOn;
            set => Set(ref _keepDeveloperChannelOn, value);
        }

        // Roda change (5 Dec 2026, 1760A, 1763): the action centre's pin and its manual do-not-disturb switch.
        // The action centre itself is switched on and off by EnableMenuExtraActionCenter (the "Action Center" tick).
        private bool _actionCentrePinned;
        public bool ActionCentrePinned
        {
            get => _actionCentrePinned;
            set => Set(ref _actionCentrePinned, value);
        }

        // 23 Dec 2026: the same pin, put in while the panel was closed
        private bool _actionCentrePinnedClosed;
        public bool ActionCentrePinnedClosed
        {
            get => _actionCentrePinnedClosed;
            set => Set(ref _actionCentrePinnedClosed, value);
        }

        // Roda change (5 Dec 2026, 1761, 1765, 1775): where Wi-Fi, volume, battery, Bluetooth and brightness sit,
        // "WiFi=MenuBar;Battery=MenuBar". Empty = all five in the action centre (a fresh install).
        private string _actionCentrePlacements = "";
        public string ActionCentrePlacements
        {
            get => _actionCentrePlacements;
            set => Set(ref _actionCentrePlacements, value ?? "");
        }

        // 3707A: the program icons the person took off the status panel's rail, see TrayRailIcons. Empty = none taken
        // off: every icon shows on the rail (it was "chosen for the rail" in 0.4.1375, which emptied the rail on update).
        // 3700A (17 Dec 2026): the program icons a room, or the main tray, was chosen for, see TrayRoomIcons.
        // The others are where Roda starts them (4322A, IconRooms).
        private string _trayRoomIcons = "";
        public string TrayRoomIcons
        {
            get => _trayRoomIcons;
            set => Set(ref _trayRoomIcons, value ?? "");
        }

        private string _trayRailOff = "";
        public string TrayRailOff
        {
            get => _trayRailOff;
            set => Set(ref _trayRailOff, value ?? "");
        }

        // 874: the order the person gave the program icons by dragging them, see TrayIconOrder. Empty = the order they arrive in.
        private string _trayIconOrder = "";
        public string TrayIconOrder
        {
            get => _trayIconOrder;
            set => Set(ref _trayIconOrder, value ?? "");
        }

        private bool _actionCentreFullAlert;
        public bool ActionCentreFullAlert
        {
            get => _actionCentreFullAlert;
            set => Set(ref _actionCentreFullAlert, value);
        }

        // Roda addition (16 Dec 2026, 3270A-3277B): Windows' notifications in the status panel
        private bool _mirrorWindowsToasts = true;
        public bool MirrorWindowsToasts
        {
            get => _mirrorWindowsToasts;
            set => Set(ref _mirrorWindowsToasts, value);
        }

        private string _toastLeaveOut = "";
        public string ToastLeaveOut
        {
            get => _toastLeaveOut;
            set => Set(ref _toastLeaveOut, value ?? "");
        }

        private string _toastUrgentApps = "";
        public string ToastUrgentApps
        {
            get => _toastUrgentApps;
            set => Set(ref _toastUrgentApps, value ?? "");
        }

        private bool _toastHideBanners;
        public bool ToastHideBanners
        {
            get => _toastHideBanners;
            set => Set(ref _toastHideBanners, value);
        }

        private bool _toastRefusedTold;
        public bool ToastRefusedTold
        {
            get => _toastRefusedTold;
            set => Set(ref _toastRefusedTold, value);
        }

        private bool _actionCentreDoNotDisturb;
        public bool ActionCentreDoNotDisturb
        {
            get => _actionCentreDoNotDisturb;
            set => Set(ref _actionCentreDoNotDisturb, value);
        }

        // Roda change (6 Dec 2026, 1798A, 1821A): the app bar at the left edge, on by default ("App bar" tick on the
        // Taskbar page; off = no app bar and no left strips), and its pin (1796A). Desktop build only.
        private bool _enableAppBar = true;
        public bool EnableAppBar
        {
            get => _enableAppBar;
            set => Set(ref _enableAppBar, value);
        }

        private bool _appBarPinned;
        public bool AppBarPinned
        {
            get => _appBarPinned;
            set => Set(ref _appBarPinned, value);
        }

        // Roda addition (7 Dec 2026, 1937C, 1960C): the feature desktops, as JSON text (Roda.FeatureDesktops'
        // FeatureDesktopSet): each one's monitor id, kind, layout and "Hide Roda's bars here". Empty = none.
        // Desktop build only.
        // Roda addition (16 Dec 2026, 2340A): a desktop of its own for each screen but the main one
        private bool _screenDesktops = true;
        public bool ScreenDesktops
        {
            get => _screenDesktops;
            set => Set(ref _screenDesktops, value);
        }

        private string _featureDesktops = "";
        public string FeatureDesktops
        {
            get => _featureDesktops;
            set => Set(ref _featureDesktops, value ?? "");
        }

        // Roda addition (27 Dec 2026, 1968A): the readings on the Hardware room's tiles, as JSON, in the order they were picked.
        // Empty until the person picks. The PC's own and not a room's: a room that is closed takes nothing with it.
        private string _hardwareReadings = "";
        public string HardwareReadings
        {
            get => _hardwareReadings;
            set => Set(ref _hardwareReadings, value ?? "");
        }

        // Roda addition (13 Dec 2026, 2870A): what a remote session did with the PC's screens (the desktops it made, the
        // windows it moved), as JSON, so it is undone back at the PC even after a restart. Empty = nothing to undo.
        private string _sessionScreens = "";
        public string SessionScreens
        {
            get => _sessionScreens;
            set => Set(ref _sessionScreens, value ?? "");
        }

        private bool _enableMenuExtraClock = true;
        public bool EnableMenuExtraClock
        {
            get => _enableMenuExtraClock;
            set => Set(ref _enableMenuExtraClock, value);
        }

        private bool _enableMenuExtraSearch = true;
        public bool EnableMenuExtraSearch
        {
            get => _enableMenuExtraSearch;
            set => Set(ref _enableMenuExtraSearch, value);
        }

        // Roda change (4 Dec 2026, 1179B): the network item in the menu bar (desktop build; always on in RodaPE)
        private bool _enableMenuExtraNetwork = true;
        public bool EnableMenuExtraNetwork
        {
            get => _enableMenuExtraNetwork;
            set => Set(ref _enableMenuExtraNetwork, value);
        }

        // Roda addition (4 Dec 2026, cards 919A-925B): the screen grabber. The tick turns on the Print Screen keys and
        // the camera item in the menu bar (desktop build). Settings > Menu Bar > Screenshots.
        private bool _enableScreenGrabber = true;
        public bool EnableScreenGrabber
        {
            get => _enableScreenGrabber;
            set => Set(ref _enableScreenGrabber, value);
        }

        // 922C: 0 = save and copy, 1 = save only, 2 = copy only. "Save" is always a Save As box (923).
        // Roda change (7 Dec 2026, the owner: "default behaviour should really be to put the screengrab into the
        // clipboard"): copy only is the default in the desktop build; RodaPE keeps save and copy (2220B: there saving
        // asks nothing and goes to the stick, which outlives the restart).
#if RODAPE
        private int _screenGrabAfter = 0;
#else
        private int _screenGrabAfter = 2;
#endif
        public int ScreenGrabAfter
        {
            get => _screenGrabAfter;
            set => Set(ref _screenGrabAfter, value);
        }

        // 2219A (7 Dec 2026): true once a stored "save and copy" (the old default) has been moved to copy only, so the
        // move happens once and a later choice of "save and copy" stays. Desktop build only.
        private bool _screenGrabCopyOnlyMoved;
        public bool ScreenGrabCopyOnlyMoved
        {
            get => _screenGrabCopyOnlyMoved;
            set => Set(ref _screenGrabCopyOnlyMoved, value);
        }

        // 925B: the delay before a grab, in seconds: 0, 3, 5 or 10.
        private int _screenGrabDelay;
        public int ScreenGrabDelay
        {
            get => _screenGrabDelay;
            set => Set(ref _screenGrabDelay, value);
        }

        // 925B: draw the mouse pointer into the grab (off by default).
        private bool _screenGrabIncludePointer;
        public bool ScreenGrabIncludePointer
        {
            get => _screenGrabIncludePointer;
            set => Set(ref _screenGrabIncludePointer, value);
        }

        // Roda addition (9 Dec 2026): "Send to AI" in the camera menu, shown or not (the owner: with copy to the clipboard,
        // that does the same job). Off by default (the owner: "tick off send to ai by default"); Shift+Print Screen has its
        // own tick in the Keys list (1906A).
        private bool _screenGrabShowSendToAi;
        public bool ScreenGrabShowSendToAi
        {
            get => _screenGrabShowSendToAi;
            set => Set(ref _screenGrabShowSendToAi, value);
        }

        // Roda addition (9 Dec 2026): the text extractor's reader ("Read as" in the camera menu): "" for Fanum's own
        // (4252A), "windows" for Windows' own choice (the first language in the Windows language list that has a reader), or
        // the language tag of one of Windows' readers, such as "fr-FR".
        private string _screenGrabTextLanguage = "";
        public string ScreenGrabTextLanguage
        {
            get => _screenGrabTextLanguage;
            set => Set(ref _screenGrabTextLanguage, value ?? "");
        }

        // Roda addition (29 Dec 2026, 4418A): the language you speak to Spoke-Enuntio, "no" or "en"; "" until you choose.
        private string _speechLanguage = "";
        public string SpeechLanguage
        {
            get => _speechLanguage;
            set => Set(ref _speechLanguage, value ?? "");
        }

        // 4419A: the voice that reads English text aloud ("alba", "jenny" or "aru").
        private string _speechVoice = "alba";
        public string SpeechVoice
        {
            get => _speechVoice;
            set => Set(ref _speechVoice, value ?? "");
        }

        // 4425A: the language of the captions used last, "no" or "en"; "" until they were on once.
        private string _captionsLanguage = "";
        public string CaptionsLanguage
        {
            get => _captionsLanguage;
            set => Set(ref _captionsLanguage, value ?? "");
        }

        // 4423B: where the captions were dragged to, as Enuntio says it; "" for low in the middle.
        private string _captionsPlace = "";
        public string CaptionsPlace
        {
            get => _captionsPlace;
            set => Set(ref _captionsPlace, value ?? "");
        }

        // 924: the type the Save As box starts with, "jpg" (default) or "png".
        private string _screenGrabFormat = "jpg";
        public string ScreenGrabFormat
        {
            get => _screenGrabFormat;
            set => Set(ref _screenGrabFormat, value);
        }

        // 923: the folder the last grab was saved in; the Save As box opens there.
        private string _screenGrabLastFolder = "";
        public string ScreenGrabLastFolder
        {
            get => _screenGrabLastFolder;
            set => Set(ref _screenGrabLastFolder, value);
        }

        private bool _enableMenuBarAutoHide;
        public bool EnableMenuBarAutoHide
        {
            get => _enableMenuBarAutoHide;
            set
            {
                if (_enableMenuBarAutoHide != value)
                {
                    if (value && TaskbarEdge == MenuBarEdge && TaskbarMode >= 2)
                    {
                        // We cannot have multiple auto-hide bars on the same screen edge
                        TaskbarEdge = MenuBarEdge == AppBarEdge.Top ? AppBarEdge.Bottom : AppBarEdge.Top;
                    }

                    Set(ref _enableMenuBarAutoHide, value);
                }
            }
        }

        private AppBarEdge _menuBarEdge = AppBarEdge.Top;
        public AppBarEdge MenuBarEdge
        {
            get => _menuBarEdge;
            set
            {
                if (_menuBarEdge != value)
                {
                    if (value == AppBarEdge.Left || value == AppBarEdge.Right)
                    {
                        // Vertical orientation is not supported
                        return;
                    }

                    if (EnableMenuBarAutoHide && TaskbarEdge == value && TaskbarMode >= 2)
                    {
                        // We cannot have multiple auto-hide bars on the same screen edge
                        EnableMenuBarAutoHide = false;
                    }

                    SetEnum(ref _menuBarEdge, value);
                }
            }
        }

        /// <summary>Menu bar and window bar trade edges in one step. Set one at a time, the same-edge auto-hide rule in
        /// the setters would switch auto-hide off half way through; swapped together they never share an edge.</summary>
        public void SwapBarEdges()
        {
            AppBarEdge menu = _menuBarEdge;
            SetEnum(ref _menuBarEdge, _TaskbarEdge, nameof(MenuBarEdge));
            SetEnum(ref _TaskbarEdge, menu, nameof(TaskbarEdge));
        }

        private bool _swapPanelSides;
        /// <summary>The status panel on the left edge and the program panel on the right (for those who need it).</summary>
        public bool SwapPanelSides
        {
            get => _swapPanelSides;
            set => Set(ref _swapPanelSides, value);
        }

        private string _statusPanelScreen = "";
        /// <summary>The screen the status panel and its rail stand on (a <see cref="ScreenKey"/>), "" for the main one.</summary>
        public string StatusPanelScreen
        {
            get => _statusPanelScreen;
            set => Set(ref _statusPanelScreen, value ?? "");
        }

        private bool _showStacksRemovableDrives = false;
        public bool ShowStacksRemovableDrives
        {
            get => _showStacksRemovableDrives;
            set => Set(ref _showStacksRemovableDrives, value);
        }

        private bool _enableWinKey = true;
        public bool EnableWinKey
        {
            get => _enableWinKey;
            set => Set(ref _enableWinKey, value);
        }
        #endregion

        #region Advanced
        private string _timeFormat;
        public string TimeFormat
        {
            get
            {
                // if Null or Empty, get CurrentCulture
                if (string.IsNullOrEmpty(_timeFormat))
                {
                    _timeFormat = $"ddd {CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern}";
                }

                return _timeFormat;
            }
            set
            {
                if (string.IsNullOrEmpty(value))
                {
                    Set(ref _timeFormat, $"ddd {CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern}");
                }
                else if (_timeFormat != value)
                {
                    Set(ref _timeFormat, value);
                }
            }
        }

        private string _fileManager = "%WINDIR%\\explorer.exe";
        public string FileManager
        {
            get => _fileManager;
            set => Set(ref _fileManager, value);
        }

        private bool _forceSoftwareRendering;
        public bool ForceSoftwareRendering
        {
            get => _forceSoftwareRendering;
            set => Set(ref _forceSoftwareRendering, value);
        }

        private int _autoHideShowDelayMs = 250;
        public int AutoHideShowDelayMs
        {
            get => _autoHideShowDelayMs;
            set => Set(ref _autoHideShowDelayMs, value);
        }
        
        private LogSeverity _logSeverity = LogSeverity.Info;
        public LogSeverity LogSeverity
        {
            get => _logSeverity;
            set => SetEnum(ref _logSeverity, value);
        }
        #endregion

        #endregion
    }
}
