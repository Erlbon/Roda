using Roda.Common;
using Roda.Common.Localization;
using ManagedShell.Common.Enums;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;
using ManagedShell.ShellFolders;
using ManagedShell.ShellFolders.Interfaces;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Data;

namespace Roda.AppGrabber
{
    public class AppGrabberService : DependencyObject, IAppGrabber, IDisposable
    {
        // TODO: Do something better than static properties here

        private static DependencyProperty programsListProperty = DependencyProperty.Register("ProgramsList", typeof(List<ApplicationInfo>), typeof(AppGrabberService), new PropertyMetadata(new List<ApplicationInfo>()));


        private static readonly string[] excludedNames = { "documentation", "help", "install", "more info", "read me", "read first", "readme", "remove", "setup", "what's new", "support", "on the web", "safe mode" };

        public static readonly string[] ExecutableExtensions = {
                ".exe",
                ".bat",
                ".com",
                ".lnk",
                ".msc",
                ".appref-ms",
                ".url"
            };

        private static readonly string[] searchLocations = {
                ShellHelper.UsersStartMenuPath,
                ShellHelper.AllUsersStartMenuPath
        };

        public CategoryList CategoryList { get; set; }

        public List<ApplicationInfo> ProgramList
        {
            get
            {
                ProgramList = GetApps();
                var retObject = GetValue(programsListProperty) as List<ApplicationInfo>;

                return retObject;
            }
            private set
            {
                if (Dispatcher.CheckAccess())
                {
                    SetValue(programsListProperty, value);
                }
                else
                {
                    Dispatcher.Invoke((Action)(() => ProgramList = value), null);
                }
            }
        }

        public List<ApplicationInfo> NewApps { get; private set; }

        private Category _quickLaunch = null;
        public Category QuickLaunch
        {
            get
            {
                if (_quickLaunch == null)
                    _quickLaunch = CategoryList.GetSpecialCategory(AppCategoryType.QuickLaunch);

                return _quickLaunch;
            }
        }

        public string ConfigFile { get; set; }

        /// <summary>Roda addition (6 Dec 2026, 2026A): true when there was no Programs-list file at start (the first
        /// run): the list holds only the Windows taskbar's pins, and the programs are still to be sorted in.</summary>
        public bool IsNewList { get; private set; }

        private readonly string _oldConfigFile;   // card 439A: CairoAppConfig.xml, read only while ConfigFile is missing

        // RodaPE change (2 Dec 2026, card 413): QuickLaunchManager removed (only Cairo's deleted dock and the
        // Programs menu's "Add to Quick Launch" used it). The Quick Launch category itself stays in the model.

        public AppGrabberService()
            : this(null) { }

        public AppGrabberService(string configFile)
        {
            // RodaPE change (2 Dec 2026, card 439A): %APPDATA%\Roda\AppConfig.xml (was %APPDATA%\CairoAppConfig.xml,
            // which Load still reads while the new file does not exist; Save always writes the new one).
            ConfigFile = configFile ?? RodaPaths.AppConfigFile;
            _oldConfigFile = configFile == null ? RodaPaths.OldAppConfigFile : null;

            Load();
            NewApps = new List<ApplicationInfo>();
        }

        public void Load()
        {
            // RodaPE change (2 Dec 2026, card 424): a damaged file no longer stops the shell from starting. It is
            // renamed to <name>.bad (replacing an older one) and the defaults are used.
            string readFile = RodaPaths.ReadPath(ConfigFile, _oldConfigFile);   // card 439A: old name as fallback
            if (ShellHelper.Exists(readFile))
            {
                try
                {
                    CategoryList = CategoryList.Deserialize(readFile);
                    return;
                }
                catch (Exception ex)
                {
                    ShellLogger.Error($"AppGrabberService: {readFile} could not be read ({ex.GetType().Name}: {ex.Message}); renaming it to .bad and using the defaults.");
                    try
                    {
                        System.IO.File.Move(readFile, readFile + ".bad", true);
                    }
                    catch (Exception moveEx)
                    {
                        ShellLogger.Error($"AppGrabberService: could not rename {readFile}: {moveEx.Message}");
                    }
                }
            }

            {
                // config file not initialized, run first start logic
                CategoryList = new CategoryList(true);
                IsNewList = true;   // Roda addition (6 Dec 2026, 2026A 2030A): ProgramsMenuFillService sorts and saves it

                getPinnedApps();
            }
        }

        public void Save()
        {
            CategoryList.Serialize(ConfigFile);
        }

        private void getPinnedApps()
        {
            // add Windows taskbar pinned apps to QuickLaunch
            string pinnedPath = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData) + @"\Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar";

            if (ShellHelper.Exists(pinnedPath))
                QuickLaunch.AddRange(generateAppList(pinnedPath));
        }

        /// <summary>Roda addition (2 Dec 2026, card 485): every installed program (both Start Menu folders and the Store
        /// apps), read fresh. Unlike ProgramList it touches no dependency property, so it can run on a worker thread
        /// (an STA thread: the Start Menu is read through shell folders).</summary>
        public List<ApplicationInfo> GetInstalledApps() => GetApps();

        // Roda change (6 Dec 2026, first run): reads take turns. At start the Programs menu, the search box and the
        // first-run sorter could all read at once, and two reads at the same moment both failed with "Index was outside
        // the bounds of the array". A second caller now waits for the first read to finish.
        private static readonly object _readLock = new object();

        private List<ApplicationInfo> GetApps()
        {
            lock (_readLock)
            {
                return GetAppsUnlocked();
            }
        }

        private List<ApplicationInfo> GetAppsUnlocked()
        {
            // Roda change (4 Dec 2026, the search-box freeze): each part is timed in the log, so a part that hangs shows
            // as a "reading" line with no "read" line after it.
            List<List<ApplicationInfo>> listsToMerge = new List<List<ApplicationInfo>>();
            foreach (string location in searchLocations)
            {
                var clock = Stopwatch.StartNew();
                ShellLogger.Info($"AppGrabberService: reading the Start menu folder {location}");
                var found = generateAppList(location);
                ShellLogger.Info($"AppGrabberService: read {found.Count} programs from {location} in {clock.ElapsedMilliseconds} ms");
                listsToMerge.Add(found);
            }

#if RODAPE
            // RodaPE change (4 Dec 2026, the search-box freeze): WinPE has no Store apps and no AppX service, so the
            // Store-app catalog (PackageManager) is not asked at all; asking it there is the likely hang.
#else
            {
                var clock = Stopwatch.StartNew();
                ShellLogger.Info("AppGrabberService: reading the Store apps");
                var storeApps = getStoreApps();
                ShellLogger.Info($"AppGrabberService: read {storeApps.Count} Store apps in {clock.ElapsedMilliseconds} ms");
                listsToMerge.Add(storeApps);
            }
#endif

            return mergeLists(listsToMerge);
        }

        private List<ApplicationInfo> getStoreApps()
        {
            List<ApplicationInfo> storeApps = new List<ApplicationInfo>();

            if (!EnvironmentHelper.IsWindows8OrBetter || EnvironmentHelper.IsServerCore)
            {
                // Package management components are not available before Windows 8 or on Server Core installations
                // Just return an empty list
                return storeApps;
            }

            // Fetch all store apps
            ManagedShell.UWPInterop.StoreAppHelper.AppList.FetchApps();

            foreach (ManagedShell.UWPInterop.StoreApp app in ManagedShell.UWPInterop.StoreAppHelper.AppList)
            {
                ApplicationInfo ai = ApplicationInfo.FromStoreApp(app);

                if (ai.Name != "")
                    storeApps.Add(ai);
            }

            return storeApps;
        }

        private List<ApplicationInfo> generateAppList(string directory)
        {
            List<ApplicationInfo> rval = new List<ApplicationInfo>();
            ShellFolder folder = null;

            try
            {
                folder = new ShellFolder(directory, IntPtr.Zero, false, false);

                foreach (var file in folder.Files)
                {
                    if (file.IsFolder)
                    {
                        if (!file.Path.ToLower().EndsWith("\\startup"))
                            rval.AddRange(generateAppList(file.Path));
                    }
                    else
                    {
                        ApplicationInfo app = PathToApp(file.Path, file.DisplayName, false, false);
                        if (!ReferenceEquals(app, null))
                            rval.Add(app);
                    }
                }
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"AppGrabberService: Unable to enumerate files: {e.Message}");
            }
            finally
            {
                folder?.Dispose();
            }

            return rval;
        }

        private string getAppParentDirectory(ApplicationInfo app)
        {
            if (app.IsStoreApp) return null;

            string parent = null;

            try
            {
                string path = app.Path;

                if (path.EndsWith(".lnk") && !ShellHelper.Exists(app.Path) && !string.IsNullOrEmpty(app.Target) && ShellHelper.Exists(app.Target))
                {
                    // Use target if the shortcut has been deleted
                    path = app.Target;
                }

                parent = Directory.GetParent(path).FullName;
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"AppGrabberService: Unable to get parent folder for {app.Path}: {e.Message}");
            }

            return parent;
        }

        public static ApplicationInfo PathToApp(string filePath, bool allowNonApps, bool allowExcludedNames)
        {
            string fileDisplayName = ShellHelper.GetDisplayName(filePath);

            if (filePath.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    string fileDescription = FileVersionInfo.GetVersionInfo(filePath).FileDescription;
                    if (!string.IsNullOrEmpty(fileDescription))
                    {
                        fileDisplayName = fileDescription;
                    }
                }
                catch (Exception e)
                {
                    ShellLogger.Warning($"AppGrabberService: Unable to get file description for {filePath}: {e.Message}");
                }
            }

            return PathToApp(filePath, fileDisplayName, allowNonApps, allowExcludedNames);
        }

        public static ApplicationInfo PathToApp(string filePath, string fileDisplayName, bool allowNonApps, bool allowExcludedNames)
        {
            ApplicationInfo ai = new ApplicationInfo();
            ai.AllowRunAsAdmin = true;
            string fileExt = Path.GetExtension(filePath);

            if (!(allowNonApps || ExecutableExtensions.Contains(fileExt, StringComparer.OrdinalIgnoreCase)))
            {
                return null;
            }

            try
            {
                ai.Name = fileDisplayName;
                ai.Path = filePath;
                string target;

                if (fileExt.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
                {
                    try
                    {
                        // Get the target from the link
                        IShellLink link = ShellLinkHelper.Load(IntPtr.Zero, filePath);

                        StringBuilder builder = new StringBuilder(260);
                        link.GetPath(builder, 260, out ManagedShell.ShellFolders.Structs.WIN32_FIND_DATA pfd, ManagedShell.ShellFolders.Enums.SLGP_FLAGS.SLGP_RAWPATH);

                        target = builder.ToString();
                        Marshal.FinalReleaseComObject(link);
                    }
                    catch (Exception ex)
                    {
                        ShellLogger.Error($"AppGrabberService: Error resolving link target for {filePath}", ex);
                        target = filePath;
                    }
                }
                else
                {
                    target = filePath;
                }

                ai.Target = target;

                // remove items that we can't execute.
                if (!allowNonApps)
                {
                    if (!string.IsNullOrEmpty(target) && !ExecutableExtensions.Contains(Path.GetExtension(target), StringComparer.OrdinalIgnoreCase))
                    {
                        ShellLogger.Debug($"AppGrabberService: Not an app: {filePath}: {target}");
                        return null;
                    }

                    // remove things that aren't apps (help, uninstallers, etc)
                    if (!allowExcludedNames)
                    {
                        foreach (string word in excludedNames)
                        {
                            if (ai.Name.ToLower().Contains(word))
                            {
                                ShellLogger.Debug($"AppGrabberService: Excluded item: {filePath}: {target}");
                                return null;
                            }
                        }
                    }
                }

                return ai;
            }
            catch (Exception ex)
            {
                ShellLogger.Error($"AppGrabberService: Error creating ApplicationInfo object: {ex.Message}");
                return null;
            }
        }

        private List<ApplicationInfo> mergeLists(List<List<ApplicationInfo>> listOfApplicationLists)
        {
            List<ApplicationInfo> rval = new List<ApplicationInfo>(listOfApplicationLists[0].Count);
            rval.AddRange(listOfApplicationLists[0]);
            for (int i = 1; i < listOfApplicationLists.Count; i++)
            {
                foreach (ApplicationInfo ai in listOfApplicationLists[i])
                {
                    if (!rval.Contains(ai))
                    {
                        rval.Add(ai);
                    }
                }
            }
            return rval;
        }

        // Roda change (6 Dec 2026, 2031B): ShowDialog (the App Grabber window) is deleted.

        public void LaunchProgram(ApplicationInfo app)
        {
            if (app == null)
            {
                return;
            }

            // so that we only prompt to always run as admin if it's done consecutively
            if (app.AskAlwaysAdmin)
            {
                app.AskAlwaysAdmin = false;
                Save();
            }

            if (app.AllowRunAsAdmin && app.AlwaysAdmin)
            {
                LaunchProgramVerb(app, "runas");
            }
            // RodaPE change (2 Dec 2026, card 424): null-safe (an entry without <Target> crashed every launch in shell mode)
            else if (EnvironmentHelper.IsAppRunningAsShell && (app.Target ?? "").EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase))
            {
                // special case: if we are shell and launching explorer, give it a parameter so that it doesn't do shell things.
                if (!ShellHelper.StartProcess(app.Path, ShellFolderPath.ComputerFolder.Value))
                {
                    RodaMessage.Show(DisplayString.sError_FileNotFoundInfo, DisplayString.sError_OhNo, MessageBoxButton.OK, RodaMessageImage.Error);
                }
            }
            else
            {
                // Store apps that are FullTrust can be activated, which works even without Explorer
                // Non-FullTrust apps will not launch without Explorer and will hang us, so don't use activation for them
                if (app.IsStoreApp && app.AllowRunAsAdmin)
                {
                    if (!ShellHelper.ActivateApplication(app.Target))
                    {
                        RodaMessage.Show(DisplayString.sError_FileNotFoundInfo, DisplayString.sError_OhNo, MessageBoxButton.OK, RodaMessageImage.Error);
                    }
                }
                else if (!ShellHelper.StartProcess(app.Path, workingDirectory: getAppParentDirectory(app)))
                {
                    // Retry with target if this is a shortcut
                    if (!app.Path.EndsWith(".lnk") || string.IsNullOrEmpty(app.Target) || !ShellHelper.StartProcess(app.Target, workingDirectory: getAppParentDirectory(app)))
                    {
                        RodaMessage.Show(DisplayString.sError_FileNotFoundInfo, DisplayString.sError_OhNo, MessageBoxButton.OK, RodaMessageImage.Error);
                    }
                }
            }
        }

        public void LaunchProgramVerb(ApplicationInfo app, string verb)
        {
            if (app == null)
            {
                return;
            }

            string path = app.Path;

            if (path.EndsWith(".lnk") && !ShellHelper.Exists(app.Path) && !string.IsNullOrEmpty(app.Target) && ShellHelper.Exists(app.Target))
            {
                // Use target if the shortcut has been deleted
                path = app.Target;
            }

            if (!ShellHelper.StartProcess(path, "", verb, getAppParentDirectory(app)))
            {
                RodaMessage.Show(DisplayString.sError_FileNotFoundInfo, DisplayString.sError_OhNo, MessageBoxButton.OK, RodaMessageImage.Error);
            }
        }

        public void LaunchProgramAdmin(ApplicationInfo app)
        {
            if (app == null)
            {
                return;
            }

            if (!app.AllowRunAsAdmin)
            {
                LaunchProgram(app);
                return;
            }

            if (!app.AlwaysAdmin && app.AskAlwaysAdmin)
            {
                app.AskAlwaysAdmin = false;
                Save();

                RodaMessage.Show(string.Format(DisplayString.sProgramsMenu_AlwaysAdminInfo, app.Name),
                    DisplayString.sProgramsMenu_AlwaysAdminTitle,
                    MessageBoxButton.YesNo, RodaMessageImage.Information,
                    result =>
                    {
                        if (result == true)
                        {
                            app.AlwaysAdmin = true;
                            Save();
                        }
                    });
            }
            else if (!app.AlwaysAdmin)
            {
                app.AskAlwaysAdmin = true;
                Save();
            }

            LaunchProgramVerb(app, "runas");
        }

        public void RemoveAppConfirm(ApplicationInfo app, RodaMessage.DialogResultDelegate resultCallback)
        {
            if (app == null)
            {
                return;
            }

            string menu;
            if (app.Category.Type == AppCategoryType.QuickLaunch)
                menu = DisplayString.sAppGrabber_QuickLaunch;
            else
                menu = DisplayString.sProgramsMenu;

            RodaMessage.ShowOkCancel(string.Format(DisplayString.sProgramsMenu_RemoveInfo, app.Name, menu),
                DisplayString.sProgramsMenu_RemoveTitle, RodaMessageImage.Warning,
                DisplayString.sProgramsMenu_Remove, DisplayString.sInterface_Cancel,
                result =>
                {
                    if (result == true)
                    {
                        app.Category.Remove(app);
                        Save();
                    }

                    resultCallback?.Invoke(result);
                });
        }

        public void RenameAppDialog(ApplicationInfo app, RodaMessage.DialogResultDelegate resultCallback)
        {
            if (app == null)
            {
                return;
            }

            Common.MessageControls.Input inputControl = new Common.MessageControls.Input();
            inputControl.Initialize(app.Name);

            RodaMessage.ShowControl(string.Format(DisplayString.sProgramsMenu_RenameAppInfo, app.Name),
                string.Format(DisplayString.sProgramsMenu_RenameTitle, app.Name),
                app.GetIconImageSource(app.IsStoreApp ? IconSize.Jumbo : IconSize.ExtraLarge),
                app.IsStoreApp,
                inputControl,
                DisplayString.sInterface_Rename,
                DisplayString.sInterface_Cancel,
                (bool? result) =>
                {
                    if (result == true)
                    {
                        Rename(app, inputControl.Text);
                    }

                    resultCallback?.Invoke(result);
                });
        }

        public void Rename(ApplicationInfo app, string newName)
        {
            if (app == null)
            {
                return;
            }

            app.Name = newName;
            Save();

            CollectionViewSource.GetDefaultView(CategoryList.GetSpecialCategory(AppCategoryType.All)).Refresh();
            CollectionViewSource.GetDefaultView(app.Category).Refresh();
        }

        public void ShowAppProperties(ApplicationInfo app)
        {
            if (app == null)
            {
                return;
            }

            if (app.IsStoreApp)
                RodaMessage.Show(DisplayString.sProgramsMenu_UWPInfo, app.Name, app.GetIconImageSource(IconSize.Jumbo), true);
            else
            {
                string path = app.Path;

                if (path.EndsWith(".lnk") && !ShellHelper.Exists(app.Path) && !string.IsNullOrEmpty(app.Target) && ShellHelper.Exists(app.Target))
                {
                    // Use target if the shortcut has been deleted
                    path = app.Target;
                }

                ShellHelper.ShowFileProperties(path);
            }
        }

        public bool CanAddPathToCategory(string fileName, AppCategoryType categoryType)
        {
            ApplicationInfo customApp = PathToApp(fileName, false, false);
            if (ReferenceEquals(customApp, null))
            {
                return false;
            }

            Category category = CategoryList.GetSpecialCategory(categoryType);
            return !category.Contains(customApp);
        }

        public void InsertByPath(string[] fileNames, int index, AppCategoryType categoryType)
        {
            int count = 0;
            foreach (string fileName in fileNames)
            {
                if (!ShellHelper.Exists(fileName))
                {
                    continue;
                }

                ApplicationInfo customApp = PathToApp(fileName, false, true);
                if (ReferenceEquals(customApp, null))
                {
                    continue;
                }

                Category category;

                if (categoryType == AppCategoryType.Uncategorized || categoryType == AppCategoryType.Standard)
                {
                    // if type is standard, drop in uncategorized
                    category = CategoryList.GetSpecialCategory(AppCategoryType.Uncategorized);
                    if (CategoryList.FlatList.Contains(customApp))
                    {
                        // disallow duplicates within all programs menu categories
                        ShellLogger.Debug($"AppGrabberService: Excluded duplicate item: {customApp.Name}: {customApp.Target}");
                        continue;
                    }
                }
                else
                {
                    category = CategoryList.GetSpecialCategory(categoryType);
                    if (category.Contains(customApp))
                    {
                        // disallow duplicates within the category
                        ShellLogger.Debug($"AppGrabberService: Excluded duplicate item: {customApp.Name}: {customApp.Target}");
                        continue;
                    }
                }

                if (index >= 0) category.Insert(index, customApp);
                else category.Add(customApp);
                count++;
            }

            if (count > 0)
                Save();
        }

        public void AddByPath(string fileName, AppCategoryType categoryType)
        {
            InsertByPath(new string[] { fileName }, -1, categoryType);
        }

        public void AddByPath(string[] fileNames, AppCategoryType categoryType)
        {
            InsertByPath(fileNames, -1, categoryType);
        }

        public void AddStoreApp(string appUserModelId, AppCategoryType categoryType)
        {
            var storeApp = ManagedShell.UWPInterop.StoreAppHelper.AppList.GetAppByAumid(appUserModelId);

            if (storeApp == null)
            {
                return;
            }

            ApplicationInfo ai = ApplicationInfo.FromStoreApp(storeApp);

            // add it
            if (!ReferenceEquals(ai, null))
            {
                CategoryList.GetSpecialCategory(categoryType).Add(ai);
                Save();
            }
        }

        public void Dispose()
        {
            // no work to do here
        }
    }

    public interface IAppGrabber
    {
        CategoryList CategoryList { get; set; }
        Category QuickLaunch { get; }
        List<ApplicationInfo> ProgramList { get; }
        List<ApplicationInfo> GetInstalledApps();   // Roda addition (card 485)
        bool IsNewList { get; }   // Roda addition (6 Dec 2026, 2026A)

        void AddByPath(string[] fileNames, AppCategoryType categoryType);
        void AddByPath(string fileName, AppCategoryType categoryType);
        void AddStoreApp(string appUserModelId, AppCategoryType categoryType);
        void InsertByPath(string[] fileNames, int index, AppCategoryType categoryType);
        bool CanAddPathToCategory(string fileName, AppCategoryType categoryType);
        void LaunchProgram(ApplicationInfo app);
        void LaunchProgramAdmin(ApplicationInfo app);
        void LaunchProgramVerb(ApplicationInfo app, string verb);
        void RemoveAppConfirm(ApplicationInfo app, RodaMessage.DialogResultDelegate resultCallback);
        void RenameAppDialog(ApplicationInfo app, RodaMessage.DialogResultDelegate resultCallback);
        void Save();
        void ShowAppProperties(ApplicationInfo app);
    }
}