namespace Roda.Common
{
    // Roda addition (6 Dec 2026): the menu bar's options (1900B-1906A) and the clock (1903A, 1907C-1923B). Kept in a
    // file of its own so the theme settings in Settings.cs and these never meet. String lists are string[]: Set()
    // compares by reference, so assign a new array to save a change.
    public partial class Settings
    {
        #region Menu bar items (1900B, 1901C)

        private bool _enableMenuExtraKeyboardLayout = true;
        public bool EnableMenuExtraKeyboardLayout
        {
            get => _enableMenuExtraKeyboardLayout;
            set => Set(ref _enableMenuExtraKeyboardLayout, value);
        }

        // 2891B (13 Dec 2026): the mouse and keyboard item; it shows only while a Logitech device answers
        private bool _enableMenuExtraMouse = true;
        public bool EnableMenuExtraMouse
        {
            get => _enableMenuExtraMouse;
            set => Set(ref _enableMenuExtraMouse, value);
        }

        // 935A: the sign that the microphone or camera is in use; it shows only while one is
        private bool _enableMenuExtraInUse = true;
        public bool EnableMenuExtraInUse
        {
            get => _enableMenuExtraInUse;
            set => Set(ref _enableMenuExtraInUse, value);
        }

        // 1927A: the Now Playing item is its note sign alone, the title is in the tooltip
        private bool _nowPlayingTitleOnHover = false;
        public bool NowPlayingTitleOnHover
        {
            get => _nowPlayingTitleOnHover;
            set => Set(ref _nowPlayingTitleOnHover, value);
        }

        // 2892A (13 Dec 2026): the speed and wheel chosen in Roda per device, given back to a device that forgot them
        // while it slept: "MX Master 3S=1600,16" (LogitechDeviceLogic in Roda.MenuBarExtensions)
        private string _logitechDeviceChoices = "";
        public string LogitechDeviceChoices
        {
            get => _logitechDeviceChoices;
            set => Set(ref _logitechDeviceChoices, value);
        }

        // The action-centre button on the bar; the panel itself stays on EnableMenuExtraActionCenter.
        private bool _showActionCentreButton = true;
        public bool ShowActionCentreButton
        {
            get => _showActionCentreButton;
            set => Set(ref _showActionCentreButton, value);
        }

        // The camera item only; EnableScreenGrabber still gates the screen grabber and its keys.
        private bool _enableMenuExtraScreenGrab = true;
        public bool EnableMenuExtraScreenGrab
        {
            get => _enableMenuExtraScreenGrab;
            set => Set(ref _enableMenuExtraScreenGrab, value);
        }

        // "Programs;Places;...;Tray;Camera;...": the menus' and the right side's order (MenuBarItemOrder helper). Empty = the default order.
        private string _menuBarItemOrder = "";
        public string MenuBarItemOrder
        {
            get => _menuBarItemOrder;
            set => Set(ref _menuBarItemOrder, value ?? "");
        }

        // 4216: the groups made in the Tasks window, a line each (OwnTaskGroups in Roda.InfoStamp)
        private string[] _taskGroups = new string[0];
        public string[] TaskGroups
        {
            get => _taskGroups;
            set => Set(ref _taskGroups, value ?? new string[0]);
        }

        #endregion

        #region Roda menu (1902B)

        // Ids of the Roda menu's own commands that are hidden; new commands default to shown.
        private string[] _rodaMenuHidden = { };
        public string[] RodaMenuHidden
        {
            get => _rodaMenuHidden;
            set => Set(ref _rodaMenuHidden, value ?? new string[0]);
        }

        // Your own entries at the top, in system-menu.txt's line format: "Label|Target|Arguments", "-" a separator.
        private string[] _rodaMenuEntries = { };
        public string[] RodaMenuEntries
        {
            get => _rodaMenuEntries;
            set => Set(ref _rodaMenuEntries, value ?? new string[0]);
        }

        #endregion

        #region Files menu (3840A-3845A)

        // The Files menu's boxes in order (FilesMenuList keys and folder paths); null = FilesMenuList.Standard.
        private string[] _filesMenuFolders;
        public string[] FilesMenuFolders
        {
            get => _filesMenuFolders;
            set => Set(ref _filesMenuFolders, value);
        }

        // 4254A: the folder last gone to from the Files menu, offered beside other programs' Open and Save boxes; null = none yet.
        private string _filesMenuLastFolder;
        public string FilesMenuLastFolder
        {
            get => _filesMenuLastFolder;
            set => Set(ref _filesMenuLastFolder, value);
        }

        // 4313A: the strip of folders beside other programs' Open and Save boxes (4254A), on by default; desktop build only.
        private bool _enableFolderStrip = true;
        public bool EnableFolderStrip
        {
            get => _enableFolderStrip;
            set => Set(ref _enableFolderStrip, value);
        }

        #endregion

        #region Settings menu (2040A-2051A)

        // Roda addition (7 Dec 2026, 2040A): the word menu "Settings" after Machines, on by default; desktop build only.
        private bool _enableSettingsMenu = true;
        public bool EnableSettingsMenu
        {
            get => _enableSettingsMenu;
            set => Set(ref _enableSettingsMenu, value);
        }

        // Roda addition (10 Dec 2026, 1925A): the front program's name in bold at the end of the menu bar's left side, on
        // the screen where its window is, with the window menu; on by default; desktop build only.
        private bool _enableFrontProgramMenu = true;
        public bool EnableFrontProgramMenu
        {
            get => _enableFrontProgramMenu;
            set => Set(ref _enableFrontProgramMenu, value);
        }

        // 2047A: the pinned lines' ids in order (WindowsSettingsPages ids); a new install starts with Control Panel and
        // Windows Update.
        private string[] _settingsMenuPins = { "controlpanel", "windowsupdate" };
        public string[] SettingsMenuPins
        {
            get => _settingsMenuPins;
            set => Set(ref _settingsMenuPins, value ?? new string[0]);
        }

        // 3085B: the Settings menu's boxes folded to their heading (WindowsSettingsPages ids); all start open.
        private string[] _settingsMenuFolded = new string[0];
        public string[] SettingsMenuFolded
        {
            get => _settingsMenuFolded;
            set => Set(ref _settingsMenuFolded, value ?? new string[0]);
        }

        // The Settings menu's Edit mode: how many columns of boxes (1-4; 0 = two or more, as the screen's height needs).
        private int _settingsMenuColumns;
        public int SettingsMenuColumns
        {
            get => _settingsMenuColumns;
            set => Set(ref _settingsMenuColumns, value);
        }

        // Edit mode's rows and boxes never shown (page ids), and those shown only in the expert view.
        private string[] _settingsMenuHidden = new string[0];
        public string[] SettingsMenuHidden
        {
            get => _settingsMenuHidden;
            set => Set(ref _settingsMenuHidden, value ?? new string[0]);
        }

        private string[] _settingsMenuExpert = new string[0];
        public string[] SettingsMenuExpert
        {
            get => _settingsMenuExpert;
            set => Set(ref _settingsMenuExpert, value ?? new string[0]);
        }

        private bool _settingsMenuExpertView;
        public bool SettingsMenuExpertView
        {
            get => _settingsMenuExpertView;
            set => Set(ref _settingsMenuExpertView, value);
        }

        #endregion

        #region Programs menu (11 Dec 2026)

        // "Groups" (by category) or "AtoZ" (one list)
        private string _programsMenuView = "Groups";
        public string ProgramsMenuView
        {
            get => _programsMenuView;
            set => Set(ref _programsMenuView, value ?? "Groups");
        }

        // the categories that are folded to their heading (freedesktop names, or the name of a group of the user's own)
#if RODAPE
        private string[] _programsMenuFolded = new string[0];
#else
        private string[] _programsMenuFolded = { "Development", "Settings", "System" };
#endif
        public string[] ProgramsMenuFolded
        {
            get => _programsMenuFolded;
            set => Set(ref _programsMenuFolded, value ?? new string[0]);
        }

        // 26 Dec 2026: the boxes' order as the user moved them ("*icons" and "*used" are the two with icons, the others as
        // in ProgramsMenuFolded); empty: the categories' own order under the icons
        private string[] _programsMenuOrder = new string[0];
        public string[] ProgramsMenuOrder
        {
            get => _programsMenuOrder;
            set => Set(ref _programsMenuOrder, value ?? new string[0]);
        }

        // the boxes with icons that are taken off the menu (a category taken off is hidden in the category list)
        private string[] _programsMenuOff = new string[0];
        public string[] ProgramsMenuOff
        {
            get => _programsMenuOff;
            set => Set(ref _programsMenuOff, value ?? new string[0]);
        }

        // the boxes that start open, or folded, each time the menu opens; one in neither starts as it was left
        private string[] _programsMenuStartOpen = new string[0];
        public string[] ProgramsMenuStartOpen
        {
            get => _programsMenuStartOpen;
            set => Set(ref _programsMenuStartOpen, value ?? new string[0]);
        }

        private string[] _programsMenuStartFolded = new string[0];
        public string[] ProgramsMenuStartFolded
        {
            get => _programsMenuStartFolded;
            set => Set(ref _programsMenuStartFolded, value ?? new string[0]);
        }

        #endregion

        #region Screens (1905C)

        // "\\.\DISPLAY2=Short;\\.\DISPLAY3=Off"; the main screen is always Full; unlisted screens follow
        // EnableMenuBarMultiMon (on: the short bar, 7 Dec 2026; off: no bar).
        private string _menuBarScreenModes = "";
        public string MenuBarScreenModes
        {
            get => _menuBarScreenModes;
            set => Set(ref _menuBarScreenModes, value ?? "");
        }

        #endregion

        #region Keys (1906A)

        private bool _enableCalendarHotKey = true;
        public bool EnableCalendarHotKey
        {
            get => _enableCalendarHotKey;
            set => Set(ref _enableCalendarHotKey, value);
        }

        private string[] _calendarHotKey = { "Win", "Alt", "D" };
        public string[] CalendarHotKey
        {
            get => _calendarHotKey;
            set => Set(ref _calendarHotKey, value);
        }

        private bool _enableSearchHotKey = true;
        public bool EnableSearchHotKey
        {
            get => _enableSearchHotKey;
            set => Set(ref _enableSearchHotKey, value);
        }

        private string[] _searchHotKey = { "Win", "None", "S" };
        public string[] SearchHotKey
        {
            get => _searchHotKey;
            set => Set(ref _searchHotKey, value);
        }

        // Roda addition (11 Dec 2026, 1629B): the search in the centre of the screen. Alt+Space is also Windows' own
        // window menu (move, size, close); while Roda holds the key that menu is reached by right-clicking a title bar.
        private bool _enableCentreSearchHotKey = true;
        public bool EnableCentreSearchHotKey
        {
            get => _enableCentreSearchHotKey;
            set => Set(ref _enableCentreSearchHotKey, value);
        }

        private string[] _centreSearchHotKey = { "Alt", "None", "Space" };
        public string[] CentreSearchHotKey
        {
            get => _centreSearchHotKey;
            set => Set(ref _centreSearchHotKey, value);
        }

        private bool _enableActionCentreHotKey = false;
        public bool EnableActionCentreHotKey
        {
            get => _enableActionCentreHotKey;
            set => Set(ref _enableActionCentreHotKey, value);
        }

        private string[] _actionCentreHotKey = { "Win", "Alt", "A" };
        public string[] ActionCentreHotKey
        {
            get => _actionCentreHotKey;
            set => Set(ref _actionCentreHotKey, value);
        }

        // Roda addition (7 Dec 2026, 2040A): the Settings menu's key, off by default (every menu that can open by key
        // is in the Keys list, "a key you set or Off").
        private bool _enableSettingsMenuHotKey = false;
        public bool EnableSettingsMenuHotKey
        {
            get => _enableSettingsMenuHotKey;
            set => Set(ref _enableSettingsMenuHotKey, value);
        }

        private string[] _settingsMenuHotKey = { "Win", "Alt", "I" };
        public string[] SettingsMenuHotKey
        {
            get => _settingsMenuHotKey;
            set => Set(ref _settingsMenuHotKey, value);
        }

        #endregion

        #region Clock (1903A, 1907C-1923B)

        // The time format itself stays TimeFormat (Advanced); the Clock group's ticks compose it.

        // Each face's switch, "Text=Bar;Round=Off;Words=Box;...;Calendar=Off" (ClockFaceModes helper).
        private string _clockFaces = "";
        public string ClockFaces
        {
            get => _clockFaces;
            set => Set(ref _clockFaces, value ?? "");
        }

        // The other calendar shown beside today's date (1918C), by its ClockCalendars id ("Julian", "Hebrew", ...).
        private string _clockOtherCalendar = "Julian";
        public string ClockOtherCalendar
        {
            get => _clockOtherCalendar;
            set => Set(ref _clockOtherCalendar, value ?? "Julian");
        }

        // Counts (1919B): "name|yyyy-MM-ddTHH:mm|yearly|mode|switch", mode Days/Near/Working, switch Off/Box/Bar.
        private string[] _clockCounts = { };
        public string[] ClockCounts
        {
            get => _clockCounts;
            set => Set(ref _clockCounts, value ?? new string[0]);
        }

        // World clocks (1910B): "name|Windows time zone id|bar" (bar = 1 shows it on the bar, dimmer).
        private string[] _worldClocks = { };
        public string[] WorldClocks
        {
            get => _worldClocks;
            set => Set(ref _worldClocks, value ?? new string[0]);
        }

        // The working-day line (1913A), off by default.
        private bool _showWorkingDayLine = false;
        public bool ShowWorkingDayLine
        {
            get => _showWorkingDayLine;
            set => Set(ref _showWorkingDayLine, value);
        }

        private string _workingHours = "08:00-16:00";
        public string WorkingHours
        {
            get => _workingHours;
            set => Set(ref _workingHours, value ?? "08:00-16:00");
        }

        private string _workingFreeDays = "Sat;Sun";
        public string WorkingFreeDays
        {
            get => _workingFreeDays;
            set => Set(ref _workingFreeDays, value ?? "");
        }

        // .ics files read into the month view (1909B), read only.
        private string[] _clockIcsFiles = { };
        public string[] ClockIcsFiles
        {
            get => _clockIcsFiles;
            set => Set(ref _clockIcsFiles, value ?? new string[0]);
        }

        // Named alarms (1911B, 1922A): "name|HH:mm|Mon,Tue|on"; no days = once.
        private string[] _alarms = { };
        public string[] Alarms
        {
            get => _alarms;
            set => Set(ref _alarms, value ?? new string[0]);
        }

        // Running and paused timers and the stopwatch, carried through a restart (2177A); see Roda.Clock.ClockTimers.StateLines.
        private string[] _clockTimerState = { };
        public string[] ClockTimerState
        {
            get => _clockTimerState;
            set => Set(ref _clockTimerState, value ?? new string[0]);
        }

        // The action centre's three timer presets (2182B): a length in the search box's words, then an optional name ("4 Tea").
        private string[] _timerPresets = { "5", "10", "25" };
        public string[] TimerPresets
        {
            get => _timerPresets;
            set => Set(ref _timerPresets, value ?? new string[0]);
        }

        // The egg timer's lengths for Soft, Medium and Hard (7 Dec 2026), in the search box's words: minutes in boiling water.
        private string[] _eggTimes = { "6", "8", "10" };
        public string[] EggTimes
        {
            get => _eggTimes;
            set => Set(ref _eggTimes, value ?? new string[0]);
        }

        // The status panel's big clock (2548C, 9 Dec 2026): "FaceAndDigits" (start), "FaceOnly" or "DigitsOnly"
        // (Roda.Clock.BigClockLook).
        private string _statusPanelBigClock = "FaceAndDigits";
        public string StatusPanelBigClock
        {
            get => _statusPanelBigClock;
            set => Set(ref _statusPanelBigClock, value ?? "FaceAndDigits");
        }

        // What the block with the big clock shows beyond the bar (14 Dec 2026), in TimeFormat's words
        // (Roda.Clock.ClockShows); it starts as what the block showed before.
        private string _statusPanelClockFormat = "'w'W d MMM yyyy HH:mm:ss";
        public string StatusPanelClockFormat
        {
            get => _statusPanelClockFormat;
            set => Set(ref _statusPanelClockFormat, value ?? "");
        }

        // The big clock's face (9 Dec 2026, 2554A-2557A): "Minimal" (start since 13 Dec 2026), "Plain", "Classic" (saved as "Dress" before 10 Dec 2026), "Commander" or "Skeleton"; the 24-hour dial tick
        // (every face); the Commander's dial: "Black" (start), "Green", "Blue" or "Cream".
        private string _statusPanelFace = "Minimal";
        public string StatusPanelFace
        {
            get => _statusPanelFace;
            set => Set(ref _statusPanelFace, value ?? "Minimal");
        }

        private bool _statusPanelDial24;
        public bool StatusPanelDial24
        {
            get => _statusPanelDial24;
            set => Set(ref _statusPanelDial24, value);
        }

        private string _statusPanelCommanderDial = "Black";
        public string StatusPanelCommanderDial
        {
            get => _statusPanelCommanderDial;
            set => Set(ref _statusPanelCommanderDial, value ?? "Black");
        }

        // The Classic face's dial, "Silver" (start) or "Dark", and the Plain face's, "Light" (start) or "Dark". The saved
        // name keeps "Dress", the face's name until 10 Dec 2026, so a dial chosen before stays chosen.
        // (9 Dec 2026).
        private string _statusPanelDressDial = "Silver";
        public string StatusPanelDressDial
        {
            get => _statusPanelDressDial;
            set => Set(ref _statusPanelDressDial, value ?? "Silver");
        }

        // The Skeleton face's dial, "Steel" (start) or "Gold" (9 Dec 2026).
        private string _statusPanelSkeletonDial = "Steel";
        public string StatusPanelSkeletonDial
        {
            get => _statusPanelSkeletonDial;
            set => Set(ref _statusPanelSkeletonDial, value ?? "Steel");
        }

        // "Light" (start) or "Dark"; an older saved "Theme" reads as Light (StatusClock.PlainDials).
        private string _statusPanelPlainDial = "Light";
        public string StatusPanelPlainDial
        {
            get => _statusPanelPlainDial;
            set => Set(ref _statusPanelPlainDial, value ?? "Light");
        }

        // What the status panel's block was left on (2547A): "Month" or "Clock" (Roda.Clock.StatusBlockView).
        private string _statusPanelBlockView = "Month";
        public string StatusPanelBlockView
        {
            get => _statusPanelBlockView;
            set => Set(ref _statusPanelBlockView, value ?? "Month");
        }

        // The block folded to one line, the menu bar clock's text (the owner, 10 Dec 2026); its fold sign flips it.
        private bool _statusPanelBlockFolded;
        public bool StatusPanelBlockFolded
        {
            get => _statusPanelBlockFolded;
            set => Set(ref _statusPanelBlockFolded, value);
        }

        // The status panel's task list (2550A, 9 Dec 2026): the Markdown file the tasks are kept in. Empty (the start
        // value) = tasks.md in Roda's settings folder.
        private string _tasksFile = "";
        public string TasksFile
        {
            get => _tasksFile;
            set => Set(ref _tasksFile, (value ?? "").Trim());
        }

        /// <summary>The tasks file in use: the one set, else tasks.md beside settings.json.</summary>
        public static string TasksFileInUse(string set)
            => string.IsNullOrWhiteSpace(set) ? System.IO.Path.Combine(RodaPaths.DataFolder, "tasks.md") : set.Trim();

        // The day ("2026-12-09") the tasks' one alert of the day was last given (2552B).
        private string _tasksAlertDay = "";
        public string TasksAlertDay
        {
            get => _tasksAlertDay;
            set => Set(ref _tasksAlertDay, value ?? "");
        }

        // The pin of the box beneath the clock (1916A).
        private bool _clockBoxPinned = false;
        public bool ClockBoxPinned
        {
            get => _clockBoxPinned;
            set => Set(ref _clockBoxPinned, value);
        }

        // The time-sync check (1914A).
        private bool _enableTimeSyncCheck = true;
        public bool EnableTimeSyncCheck
        {
            get => _enableTimeSyncCheck;
            set => Set(ref _enableTimeSyncCheck, value);
        }

        #endregion
    }
}
