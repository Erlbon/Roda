using System.Collections.Generic;
using System.Runtime.CompilerServices;

namespace Roda.Common.Localization
{
    public class DisplayString
    {
        // Roda change (6 Dec 2026, 2009): every language but English is marked "(partly translated)": Roda's own words
        // (the action centre, the app bar, themes, RodaBar) are in English only until 909 brings the tables up to date.
        public static List<KeyValuePair<string, string>> Languages = new List<KeyValuePair<string, string>>()
        {
            new KeyValuePair<string, string>("Chinese (Simplified) 简体中文 (partly translated)", "zh_CN"),
            new KeyValuePair<string, string>("Chinese (Traditional) 繁體中文 (partly translated)", "zh_TW"),
            new KeyValuePair<string, string>("Czech (partly translated)", "cs_CZ"),
            new KeyValuePair<string, string>("Dutch (Nederlands) (partly translated)", "nl_NL"),
            new KeyValuePair<string, string>("English", "en_US"),
            new KeyValuePair<string, string>("Français (partly translated)", "fr_FR"),
            new KeyValuePair<string, string>("German (partly translated)", "de_DE"),
            new KeyValuePair<string, string>("Italiano (partly translated)", "it_IT"),
            new KeyValuePair<string, string>("Norsk bokmål (partly translated)", "nb_NO"),
            new KeyValuePair<string, string>("Polski (partly translated)", "pl_PL"),
            new KeyValuePair<string, string>("Português (Brasil) (partly translated)", "pt_BR"),
            new KeyValuePair<string, string>("Русский (partly translated)", "ru_RU"),
            new KeyValuePair<string, string>("Español (España) (partly translated)", "es_ES"),
            new KeyValuePair<string, string>("Svenska (partly translated)", "sv_SE"),
            new KeyValuePair<string, string>("Turkish (Türkçe) (partly translated)", "tr_TR"),
            new KeyValuePair<string, string>("한국어 (partly translated)", "ko_KR"),
            new KeyValuePair<string, string>("Magyar (Hungarian) (partly translated)", "hu_HU"),
			new KeyValuePair<string, string>("Slovenščina (Slovensko) (partly translated)", "sl_SI")
        };

        public DisplayString()
        {

        }

        // RodaPE change (2 Dec 2026, card 448): the chosen table is kept and picked again only when the Language setting
        // changes (each text lowered the language name and ran up to 17 StartsWith tests). Same fallback to English.
        private sealed class TableChoice
        {
            public string Key;
            public Dictionary<string, string> Table;
            public bool IsDefault;
        }

        private static TableChoice _choice;

        private static string getString([CallerMemberName]string stringName = null)
        {
            string key = Settings.Instance.Language;
            TableChoice choice = _choice;
            if (choice == null || !string.Equals(choice.Key, key, System.StringComparison.Ordinal))
            {
                Dictionary<string, string> table = pickTable(key, out bool isDefault);
                choice = new TableChoice { Key = key, Table = table, IsDefault = isDefault };
                _choice = choice;
            }

            if (choice.Table.TryGetValue(stringName, out string text))
                return text;

            // Roda addition (7 Dec 2026): a key the language's table lacks may be in texts.json
            if (!choice.IsDefault && TextsFile.Lookup(key, stringName) is string extra)
                return extra;

            // default is en_US - return string from there if not found in set language
            if (!choice.IsDefault && Language.en_US.TryGetValue(stringName, out text))
                return text;

            return stringName;
        }

        /// <summary>Roda addition (7 Dec 2026): a text written in English in the code, in the chosen language when
        /// texts.json has it, otherwise the English as it is.</summary>
        public static string Translate(string english)
        {
            if (string.IsNullOrEmpty(english)) return english;
            return TextsFile.Translate(Settings.Instance.Language, english);
        }

        /// <summary>Roda addition (8 Dec 2026, 2382C): a DisplayString key's text in every language Roda has (to know
        /// a group the code named in some language, whatever the language is now).</summary>
        public static IEnumerable<string> EveryLanguage(string key)
        {
            var found = new List<string>();
            foreach (var p in typeof(Language).GetProperties(System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Static))
            {
                if (p.GetValue(null) is Dictionary<string, string> table && table.TryGetValue(key, out string text) && !string.IsNullOrEmpty(text))
                    found.Add(text);
            }
            if (TextsFile.Lookup("nb_NO", key) is string nb) found.Add(nb);
            return found;
        }

        private static Dictionary<string, string> pickTable(string language, out bool isDefault)
        {
            Dictionary<string, string> lang;
            isDefault = false;
            string useLang = language.ToLower();

            if (useLang.StartsWith("fr_"))
            {
                lang = Language.fr_FR;
            }else if (useLang.StartsWith("it_"))
            {
                lang = Language.it_IT;
            }
            else if (useLang.StartsWith("pt_"))
            {
                lang = Language.pt_BR;
            }
            else if (useLang.StartsWith("sv_"))
            {
                lang = Language.sv_SE;
            }
            else if (useLang.StartsWith("zh_"))
            {
                if (useLang.StartsWith("zh_tw"))
                    lang = Language.zh_TW;
                else
                    lang = Language.zh_CN;
            }
            else if (useLang.StartsWith("cs_"))
            {
                lang = Language.cs_CZ;
            }
            else if (useLang.StartsWith("de_"))
            {
                lang = Language.de_DE;
            }
            else if (useLang.StartsWith("es_"))
            {
                lang = Language.es_ES;
            }
            else if (useLang.StartsWith("nb_"))
            {
                lang = Language.nb_NO;
            }
            else if (useLang.StartsWith("nl_"))
            {
                lang = Language.nl_NL;
            }
            else if (useLang.StartsWith("ru_"))
            {
                lang = Language.ru_RU;
            }
            else if (useLang.StartsWith("pl_"))
            {
                lang = Language.pl_PL;
            }
            else if (useLang.StartsWith("tr_"))
            {
                lang = Language.tr_TR;
            }
            else if (useLang.StartsWith("ko_"))
            {
                lang = Language.ko_KR;
            }
            else if (useLang.StartsWith("hu_"))
            {
                lang = Language.hu_HU;
            }
			else if (useLang.StartsWith("sl_"))
			{
				lang = Language.sl_SI;
			}
            else
            {
                lang = Language.en_US;
                isDefault = true;
            }

            return lang;
        }

        public static string sProgramsMenu => getString();

        public static string sPlacesMenu => getString();

        public static string sRodaMenu_AboutRoda => getString();

        public static string sRodaMenu_CheckForUpdates => getString();

        public static string sRodaMenu_RodaSettings => getString();

        public static string sRodaMenu_WindowsControlPanel => getString();

        public static string sRodaMenu_WindowsSettings => getString();

        public static string sRodaMenu_Run => getString();

        public static string sRodaMenu_TaskManager => getString();

        public static string sRodaMenu_ExitRoda => getString();

        public static string sRodaMenu_Hibernate => getString();

        public static string sRodaMenu_Sleep => getString();

        public static string sRodaMenu_Restart => getString();

        public static string sRodaMenu_ShutDown => getString();

        public static string sRodaMenu_Lock => getString();

        public static string sRodaMenu_LogOff => getString();

        public static string sAbout_Version => getString();

        public static string sAbout_PreRelease => getString();

        public static string sAbout_Copyright => getString();

        public static string sInterface_OK => getString();

        public static string sInterface_Cancel => getString();

        public static string sInterface_Continue => getString();

        public static string sInterface_Finish => getString();

        public static string sInterface_Yes => getString();

        public static string sInterface_No => getString();

        public static string sInterface_Open => getString();

        public static string sInterface_OpenWith => getString();

        public static string sInterface_OpenAsAdministrator => getString();

        public static string sInterface_RunAsUser => getString();

        public static string sInterface_AddToStacks => getString();

        public static string sInterface_RemoveFromStacks => getString();

        public static string sInterface_Copy => getString();

        public static string sInterface_Paste => getString();

        public static string sInterface_Delete => getString();

        public static string sInterface_Rename => getString();

        public static string sInterface_Properties => getString();

        public static string sInterface_Browse => getString();

        public static string sInterface_Go => getString();

        public static string sInterface_MoveDown => getString();

        public static string sInterface_MoveUp => getString();

        public static string sInterface_Dismiss => getString();


        public static string sAppGrabber_PleaseWait => getString();

        public static string sAppGrabber_Page1Title => getString();

        public static string sAppGrabber_Page1Line1 => getString();

        public static string sAppGrabber_Page1Line2 => getString();

        public static string sAppGrabber_ProgramsMenuItems => getString();

        public static string sAppGrabber_InstalledApplications => getString();

        public static string sAppGrabber_Page2Title => getString();

        public static string sAppGrabber_Page2Line1 => getString();

        public static string sAppGrabber_Page2Line2 => getString();

        public static string sAppGrabber_Page2Directions => getString();

        public static string sAppGrabber_Page2Directions1 => getString();

        public static string sAppGrabber_Page2Directions2 => getString();

        public static string sAppGrabber_Page2Directions3 => getString();

        public static string sAppGrabber_Page2Directions4 => getString();

        public static string sAppGrabber_Page2Directions5 => getString();

        public static string sAppGrabber_Page2Directions6 => getString();

        public static string sAppGrabber_ProgramCategories => getString();

        public static string sAppGrabber_Hide => getString();

        public static string sAppGrabber_QuickLaunch => getString();

        public static string sAppGrabber_Uncategorized => getString();

        public static string sAppGrabber_All => getString();

        public static string sAppGrabber_Untitled => getString();

        public static string sAppGrabber_Category_Accessories => getString();

        public static string sAppGrabber_Category_Productivity => getString();

        public static string sAppGrabber_Category_Development => getString();

        public static string sAppGrabber_Category_Graphics => getString();

        public static string sAppGrabber_Category_Media => getString();

        public static string sAppGrabber_Category_Internet => getString();

        public static string sAppGrabber_Category_Games => getString();

        public static string sRun_Title => getString();

        public static string sRun_Info => getString();

        public static string sExitRoda_Title => getString();

        public static string sExitRoda_Info => getString();

        public static string sExitRoda_ExitRoda => getString();

        public static string sLogoff_Title => getString();

        public static string sLogoff_Info => getString();

        public static string sLogoff_Logoff => getString();

        public static string sRestart_Title => getString();

        public static string sRestart_Info => getString();

        public static string sRestart_Restart => getString();

        public static string sShutDown_Title => getString();

        public static string sShutDown_Info => getString();

        public static string sShutDown_ShutDown => getString();

        public static string sProgramsMenu_Empty => getString();

        public static string sProgramsMenu_UninstallAProgram => getString();

        public static string sProgramsMenu_RemoveFromMenu => getString();

        public static string sProgramsMenu_RemoveTitle => getString();

        public static string sProgramsMenu_RemoveInfo => getString();

        public static string sProgramsMenu_AlwaysAdminTitle => getString();

        public static string sProgramsMenu_AlwaysAdminInfo => getString();

        public static string sProgramsMenu_Remove => getString();

        public static string sProgramsMenu_UWPInfo => getString();


        public static string sProgramsMenu_ChangeCategory => getString();

        public static string sProgramsMenu_AddToNewCategory => getString();

        public static string sProgramsMenu_AddCategoryTitle => getString();

        public static string sProgramsMenu_AddCategoryInfo => getString();

        public static string sProgramsMenu_DeleteCategoryTitle => getString();

        public static string sProgramsMenu_DeleteCategoryInfo => getString();

        public static string sProgramsMenu_RenameTitle => getString();

        public static string sProgramsMenu_RenameAppInfo => getString();

        public static string sProgramsMenu_RenameCategoryInfo => getString();

        public static string sStacks_Tooltip => getString();

        public static string sStacks_OpenInNewWindow => getString();

        public static string sStacks_OpenOnDesktop => getString();

        public static string sStacks_Remove => getString();

        public static string sStacks_Empty => getString();

        public static string sMenuBar_OpenDateTimeSettings => getString();

        public static string sMenuBar_OpenActionCenter => getString();

        public static string sMenuBar_ToggleNotificationArea => getString();

        public static string sMenuBar_Volume => getString();

        public static string sMenuBar_OpenSoundSettings => getString();

        public static string sMenuBar_OpenVolumeMixer => getString();

        public static string sSearch_Title => getString();

        public static string sSearch_ViewAllResults => getString();

        public static string sSearch_LastModified => getString();

        public static string sSearch_Error => getString();

        public static string sDesktop_DisplaySettings => getString();

        public static string sDesktop_Personalize => getString();

        public static string sDesktop_DeleteTitle => getString();

        public static string sDesktop_DeleteInfo => getString();

        public static string sDesktop_BrowseTitle => getString();

        public static string sDesktop_CurrentFolder => getString();

        public static string sDesktop_Back => getString();

        public static string sDesktop_Forward => getString();

        public static string sDesktop_Browse => getString();

        public static string sDesktop_Home => getString();

        public static string sDesktop_Up => getString();

        public static string sDesktop_SetHome => getString();

        public static string sDesktop_ClearHistory => getString();

        public static string sDesktop_ResetPosition => getString();

        public static string sDesktop_GoToFolderMenu => getString();

        public static string sDesktop_GoToFolderTitle => getString();

        public static string sDesktop_GoToFolderMessage => getString();

        public static string sTaskbar_Empty => getString();

        public static string sTaskbar_Minimize => getString();

        public static string sTaskbar_Restore => getString();

        public static string sTaskbar_Move => getString();

        public static string sTaskbar_Size => getString();

        public static string sTaskbar_Maximize => getString();

        public static string sTaskbar_NewWindow => getString();

        public static string sTaskbar_Close => getString();

        public static string sTaskbar_TaskView => getString();

        public static string sTaskbar_TaskListToolTip => getString();

        public static string sTaskbar_DesktopOverlayToolTip => getString();

        public static string sError_OhNo => getString();

        public static string sError_FileNotFoundInfo => getString();

        public static string sError_CantOpenAppWiz => getString();

        public static string sSettings_General => getString();

        public static string sSettings_MenuBar => getString();

        public static string sSettings_Desktop => getString();

        public static string sSettings_Taskbar => getString();

        public static string sSettings_Appearance => getString();

        public static string sSettings_Advanced => getString();

        public static string sSettings_Behavior => getString();

        public static string sSettings_Default => getString();

        public static string sSettings_RestartRoda => getString();

        public static string sSettings_Restarting => getString();

        public static string sSettings_General_UpdateCheck => getString();

        public static string sSettings_General_RunAtLogOn => getString();

        public static string sSettings_General_Language => getString();

        public static string sSettings_General_Theme => getString();

        public static string sSettings_General_ThemeTooltip => getString();

        public static string sSettings_General_TimeFormat => getString();

        public static string sSettings_General_TimeFormatTooltip => getString();

        public static string sSettings_General_DateFormat => getString();

        public static string sSettings_General_DateFormatTooltip => getString();

        public static string sSettings_General_FilesAndFolders => getString();

        public static string sSettings_General_ShowFileExtensions => getString();

        public static string sSettings_General_ForceSoftwareRendering => getString();

        public static string sSettings_General_FileManager => getString();

        public static string sSettings_General_FoldersOpenDesktopOverlay => getString();

        public static string sSettings_MenuBar_DefaultProgramsCategory => getString();

        public static string sSettings_MenuBar_EnableMenuBarAutoHide => getString();

        public static string sSettings_MenuBar_EnableMenuBarShadow => getString();

        public static string sSettings_MenuBar_MenuBarEdge => getString();

        public static string sSettings_MenuBar_NotificationArea => getString();

        public static string sSettings_MenuBar_EnableNotificationArea => getString();

        public static string sSettings_MenuBar_ShowNotifyIcons => getString();

        public static string sSettings_MenuBar_ShowNotifyIconsCollapsed => getString();

        public static string sSettings_MenuBar_ShowNotifyIconsAlways => getString();

        public static string sSettings_MenuBar_CollapsibleIcons => getString();

        public static string sSettings_MenuBar_PinnedIcons => getString();

        public static string sSettings_MenuBar_NotificationAreaPinHelp => getString();

        public static string sSettings_MenuBar_EnableRodaMenuHotKey => getString();

        public static string sSettings_MenuBar_EnableWinKey => getString();

        public static string sSettings_MenuBar_EnableMenuBarBlur => getString();

        public static string sSettings_MenuBar_EnableMenuBarMultiMon => getString();

        public static string sSettings_MenuBar_ShowHibernate => getString();

        public static string sSettings_MenuBar_ShowStacksRemovableDrives => getString();

        public static string sSettings_MenuBar_ProgramsMenuLayout => getString();

        public static string sSettings_MenuBar_ProgramsMenuLayoutRight => getString();

        public static string sSettings_MenuBar_ProgramsMenuLayoutLeft => getString();

        public static string sSettings_MenuBar_MenuExtras => getString();

        public static string sSettings_MenuBar_EnableMenuExtraVolume => getString();

        public static string sSettings_MenuBar_EnableMenuExtraActionCenter => getString();

        public static string sSettings_MenuBar_EnableMenuExtraClock => getString();

        public static string sSettings_MenuBar_EnableMenuExtraSearch => getString();

        public static string sSettings_MenuBar_EnableMenuExtraNetwork => getString();

        public static string sSettings_Desktop_EnableDesktop => getString();

        public static string sSettings_Desktop_DesktopHome => getString();

        public static string sSettings_Desktop_LabelPosition => getString();

        public static string sSettings_Desktop_LabelPositionRight => getString();

        public static string sSettings_Desktop_LabelPositionBottom => getString();



        public static string sSettings_Desktop_EnableDesktopOverlayHotKey => getString();


        public static string sSettings_Desktop_DesktopBackgroundSettings => getString();

        public static string sSettings_Desktop_BackgroundType => getString();

        public static string sSettings_Desktop_BackgroundType_windowsDefaultBackground => getString();

        public static string sSettings_Desktop_BackgroundType_imageWallpaper => getString();



        public static string sSettings_Desktop_Background_Path => getString();

        public static string sSettings_Desktop_Background_Style => getString();

        public static string sSettings_Desktop_BackgroundStyle_Tile => getString();

        public static string sSettings_Desktop_BackgroundStyle_Center => getString();

        public static string sSettings_Desktop_BackgroundStyle_Fit => getString();

        public static string sSettings_Desktop_BackgroundStyle_Fill => getString();

        public static string sSettings_Desktop_BackgroundStyle_Stretch => getString();

        public static string sSettings_Desktop_BackgroundStyle_Span => getString();

        public static string sSettings_IconSize => getString();

        public static string sSettings_IconSizeLarge => getString();

        public static string sSettings_IconSizeMedium => getString();

        public static string sSettings_IconSizeSmall => getString();

        public static string sSettings_Taskbar_EnableTaskbar => getString();

        public static string sSettings_Taskbar_TaskbarEdge => getString();

        public static string sSettings_PositionBottom => getString();

        public static string sSettings_PositionTop => getString();

        public static string sSettings_Taskbar_DisplayMode => getString();

        public static string sSettings_Taskbar_DisplayModeAppBar => getString();

        public static string sSettings_Taskbar_DisplayModeOverlap => getString();

        public static string sSettings_Taskbar_DisplayModeAutoHide => getString();

        public static string sSettings_Taskbar_EnableTaskbarMultiMon => getString();

        public static string sSettings_Taskbar_FullWidthTaskBar => getString();

        public static string sSettings_Taskbar_MiddleClick => getString();

        public static string sSettings_Taskbar_MiddleClickNewWindow => getString();

        public static string sSettings_Taskbar_MiddleClickCloseWindow => getString();

        public static string sSettings_Taskbar_GroupBy => getString();

        public static string sSettings_Taskbar_GroupByProgramsMenuCategory => getString();

        public static string sSettings_Taskbar_GroupByApplication => getString();

        public static string sSettings_Taskbar_GroupByApplicationCombined => getString();

        public static string sSettings_Taskbar_ShowBadges => getString();

        public static string sSettings_Taskbar_ShowLabels => getString();

        public static string sSettings_Taskbar_EnableThumbnails => getString();

        public static string sSettings_Taskbar_MultiMonMode => getString();

        public static string sSettings_Taskbar_MultiMonMode_All => getString();

        public static string sSettings_Taskbar_MultiMonMode_Primary => getString();

        public static string sSettings_Taskbar_MultiMonMode_PerMonitor => getString();

        public static string sSettings_Advanced_LoggingLevel => getString();

        public static string sSettings_Advanced_Shell => getString();

        public static string sSettings_Advanced_RodaIsShell => getString();

        public static string sSettings_Advanced_ExplorerIsShell => getString();

        public static string sSettings_Advanced_SetRodaAsShell => getString();

        public static string sSettings_Advanced_SetExplorerAsShell => getString();

        public static string sSettings_Advanced_ShellChanged => getString();

        public static string sSettings_Advanced_ShellChangedText => getString();

        public static string sSettings_Advanced_LogOffNow => getString();

        public static string sSettings_Advanced_LogOffLater => getString();

        public static string sSettings_Advanced_OpenLogsFolder => getString();

        public static string sSettings_Advanced_AutoHideShowDelayMs => getString();







        // Roda addition (6 Dec 2026, 2003-2014): the first run and "What is where"
        public static string sSetup_Title => getString();
        public static string sSetup_Intro => getString();
        public static string sSetup_Language => getString();
        public static string sSetup_LanguageAtStart => getString();
        public static string sSetup_Theme => getString();
        public static string sSetup_FollowWindows => getString();
        public static string sSetup_BarsFollowDay => getString();
        public static string sSetup_Wallpaper => getString();
        public static string sSetup_WheelWallpaper => getString();
        public static string sSetup_WheelBeside => getString();
        public static string sSetup_WheelShell => getString();
        public static string sSetup_Programs => getString();
        public static string sSetup_ProgramsSorted => getString();
        public static string sSetup_Pins => getString();
        public static string sSetup_WhatChanged => getString();
        public static string sSetup_ChangedBeside => getString();
        public static string sSetup_WaysBackBeside => getString();
        public static string sSetup_ChangedShell => getString();
        public static string sSetup_WaysBackShell => getString();
        public static string sSetup_Start => getString();
        public static string sSetup_ShowWhatIsWhere => getString();
        public static string sSetup_Close => getString();
        public static string sRodaMenu_WhatIsWhere => getString();
        public static string sWhatIsWhere_Title => getString();
        public static string sWhatIsWhere_Keys => getString();
        public static string sWhatIsWhere_NoKeys => getString();
        public static string sWhatIsWhere_Taken => getString();
        public static string sWhatIsWhere_RodaMenu => getString();
        public static string sWhatIsWhere_Programs => getString();
        public static string sWhatIsWhere_Places => getString();
        public static string sWhatIsWhere_Stacks => getString();
        public static string sWhatIsWhere_Search => getString();
        public static string sWhatIsWhere_ScreenGrabber => getString();
        public static string sWhatIsWhere_ActionCentre => getString();
        public static string sWhatIsWhere_AppBar => getString();
        public static string sWhatIsWhere_RodaBar => getString();
        public static string sWhatIsWhere_Overlay => getString();
        public static string sKeys_SearchBox => getString();
        public static string sKeys_CentreSearch => getString();
        public static string sKeys_Run => getString();
        public static string sKeys_ShowDesktop => getString();
        public static string sKeys_ThisPC => getString();
        public static string sKeys_ControlPanel => getString();
        public static string sKeys_SystemProperties => getString();
        public static string sKeys_RodaMenu => getString();
        public static string sKeys_ProgramsMenu => getString();
        public static string sKeys_Calendar => getString();
        public static string sKeys_ActionCentre => getString();
        public static string sKeys_DesktopOverlay => getString();
        public static string sKeys_GrabArea => getString();
        public static string sKeys_GrabWindow => getString();
        public static string sKeys_GrabScreen => getString();





























        public static string sCommand_OpenFile => getString();

        public static string sCommand_OpenLocation => getString();

        public static string sCommand_OpenDesktopOverlay => getString();

        public static string sCommand_CloseDesktopOverlay => getString();

        public static string sCommand_AddToPrograms => getString();


        public static string sCommand_ToggleRodaMenu => getString();

        public static string sCommand_ToggleProgramsMenu => getString();

        public static string sCommand_ToggleCalendar => getString();

        public static string sCommand_ToggleSearch => getString();
    }
}
