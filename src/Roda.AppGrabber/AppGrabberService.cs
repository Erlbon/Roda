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

        /// <summary>Roda addition (2 Dec 2026, card 485; 8 Dec 2026, 2370C): every installed program (both Start Menu
        /// folders and the Store apps), including the helpers (Uninstall, Help...; IsHelper) the search still finds.
        /// One shared list, read once and kept: this returns it at once when it has been read, otherwise it waits for
        /// the read (starting it if none is running). Safe on any thread; the list is a copy.</summary>
        public List<ApplicationInfo> GetInstalledApps()
        {
            List<ApplicationInfo> cached = _installed;
            if (cached != null) return new List<ApplicationInfo>(cached);
            try
            {
                return new List<ApplicationInfo>(StartInstalledRead().GetAwaiter().GetResult() ?? new List<ApplicationInfo>());
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"AppGrabberService: reading the installed programs failed: {ex.Message}");
                return new List<ApplicationInfo>();
            }
        }

        #region The shared program list (Roda, 8 Dec 2026, 2370C 2371A)
        private volatile List<ApplicationInfo> _installed;
        private System.Threading.Tasks.Task<List<ApplicationInfo>> _reading;
        private bool _readAgain;
        private readonly object _cacheLock = new object();
        private readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        private System.Threading.Timer _changeTimer;
        private bool _watching;
        private static readonly TimeSpan ChangeQuiet = TimeSpan.FromSeconds(2);

        /// <summary>The shared list of installed programs, or null before the first read is done.</summary>
        public IReadOnlyList<ApplicationInfo> InstalledApps => _installed;

        /// <summary>Raised (on the reading thread) after the list has been read, at start and after each change.</summary>
        public event EventHandler InstalledAppsChanged;

        /// <summary>
        /// Starts reading the installed programs in the background (on an STA thread of its own: the Start Menu is read
        /// through shell folders), unless a read is running; returns that read. The first call also starts watching both
        /// Start Menu folders and the Store-app registrations, so the list is read again only when something changes
        /// (2371A).
        /// </summary>
        public System.Threading.Tasks.Task<List<ApplicationInfo>> StartInstalledRead()
        {
            lock (_cacheLock)
            {
                if (_reading != null && !_reading.IsCompleted) return _reading;
                var done = new System.Threading.Tasks.TaskCompletionSource<List<ApplicationInfo>>();
                _reading = done.Task;
                var thread = new System.Threading.Thread(() => ReadInstalled(done))
                {
                    IsBackground = true,
                    Name = "Roda installed programs",
                    Priority = System.Threading.ThreadPriority.Normal
                };
                thread.SetApartmentState(System.Threading.ApartmentState.STA);
                thread.Start();
                if (!_watching)
                {
                    _watching = true;
                    StartWatching();
                }
                return _reading;
            }
        }

        private void ReadInstalled(System.Threading.Tasks.TaskCompletionSource<List<ApplicationInfo>> done)
        {
            List<ApplicationInfo> list = null;
            try
            {
                var clock = Stopwatch.StartNew();
                list = GetApps()
                    .Where(a => a != null && !string.IsNullOrEmpty(a.Name))
                    .OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                    .ToList();
                FindLeftOut(list);
                _installed = list;
                ShellLogger.Info($"AppGrabberService: the shared program list was read in {clock.ElapsedMilliseconds} ms ({list.Count(a => !a.IsHelper)} programs, {list.Count(a => a.IsHelper)} helpers)");
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"AppGrabberService: reading the installed programs failed: {ex.Message}");
            }
            finally
            {
                done.TrySetResult(list ?? _installed ?? new List<ApplicationInfo>());
            }

            try { InstalledAppsChanged?.Invoke(this, EventArgs.Empty); }
            catch (Exception ex) { ShellLogger.Warning($"AppGrabberService: InstalledAppsChanged: {ex}"); }

            bool again;
            lock (_cacheLock) { again = _readAgain; _readAgain = false; }
            if (again) ScheduleRead();
        }

        #region What the menu leaves out (Roda, 11 Dec 2026)
        private volatile Dictionary<string, string> _leftOut;
        private HashSet<string> _kept;
        private readonly object _filterLock = new object();

        /// <summary>The entries the menu leaves out, key -> reason (ProgramFilter); what the last read found, kept between
        /// starts.</summary>
        public IReadOnlyDictionary<string, string> LeftOut
        {
            get
            {
                if (_leftOut == null) lock (_filterLock) { _leftOut ??= ProgramFilter.ReadLeftOut(); }
                return _leftOut;
            }
        }

        /// <summary>What the user put back in the menu.</summary>
        public IReadOnlyCollection<string> Kept { get { lock (_filterLock) { return (_kept ??= ProgramFilter.ReadKept()).ToList(); } } }

        private void FindLeftOut(List<ApplicationInfo> list)
        {
            lock (_filterLock)
            {
                _kept ??= ProgramFilter.ReadKept();
                Dictionary<string, string> found = ProgramFilter.Find(list, _kept);
                foreach (ApplicationInfo app in list)
                    if (app.IsHelper && _kept.Contains(ProgramSorter.KeyOf(app))) app.IsHelper = false;
                Dictionary<string, string> before = _leftOut ?? ProgramFilter.ReadLeftOut();
                _leftOut = found;
                if (before.Count != found.Count || found.Any(f => !before.TryGetValue(f.Key, out string r) || r != f.Value)) ProgramFilter.WriteLeftOut(found);
            }
        }

        /// <summary>Puts an entry back in the menu, or leaves it out again.</summary>
        public void KeepProgram(ApplicationInfo app, bool keep)
        {
            if (ReferenceEquals(app, null)) return;
            string key = ProgramSorter.KeyOf(app);
            lock (_filterLock)
            {
                _kept ??= ProgramFilter.ReadKept();
                if (keep) _kept.Add(key); else _kept.Remove(key);
                ProgramFilter.WriteKept(_kept);
                if (keep && app.IsHelper)
                {
                    app.IsHelper = false;
                    ProgramSorter.SortAll(CategoryList, new[] { app },
                        a => ProgramClassifier.Classify(ProgramFacts.Read(a), null, ProgramTable.Shipped), ProgramSorter.ReadMoves());
                    Save();
                }
                // (an entry that was a helper is one again once the list has been read again)
                var found = new Dictionary<string, string>(LeftOut, StringComparer.Ordinal);
                if (keep) found.Remove(key);
                else found[key] = ProgramFilter.Find(_installed ?? new List<ApplicationInfo>(), _kept).TryGetValue(key, out string reason) ? reason : ProgramFilter.Helper;
                _leftOut = found;
                ProgramFilter.WriteLeftOut(found);
            }
            if (!keep) ScheduleRead();
        }
        #endregion

        /// <summary>Something changed: read again once things have been quiet for two seconds (an install writes many
        /// files); a change during a read reads again after it.</summary>
        private void ScheduleRead()
        {
            lock (_cacheLock)
            {
                if (_reading != null && !_reading.IsCompleted)
                {
                    _readAgain = true;
                    return;
                }
                if (_changeTimer == null)
                    _changeTimer = new System.Threading.Timer(_ => StartInstalledRead(), null, ChangeQuiet, System.Threading.Timeout.InfiniteTimeSpan);
                else
                    _changeTimer.Change(ChangeQuiet, System.Threading.Timeout.InfiniteTimeSpan);
            }
        }

        private void StartWatching()
        {
            foreach (string location in searchLocations)
            {
                try
                {
                    if (string.IsNullOrEmpty(location) || !Directory.Exists(location)) continue;
                    var w = new FileSystemWatcher(location)
                    {
                        IncludeSubdirectories = true,
                        NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite
                    };
                    w.Created += (s, e) => ScheduleRead();
                    w.Deleted += (s, e) => ScheduleRead();
                    w.Renamed += (s, e) => ScheduleRead();
                    w.Changed += (s, e) => ScheduleRead();
                    w.Error += (s, e) => ShellLogger.Warning($"AppGrabberService: the watch on {location} failed: {e.GetException()?.Message}");
                    w.EnableRaisingEvents = true;
                    _watchers.Add(w);
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"AppGrabberService: could not watch {location}: {ex.Message}");
                }
            }
#if !RODAPE
            StoreAppWatch.Start(ScheduleRead);
#endif
        }

        /// <summary>Loads the icons of the menu's programs and of the shared list ahead of time, one at a time at the
        /// lowest priority on the UI thread's queue (each icon is then fetched on ManagedShell's icon thread), so the
        /// first open of the menu finds them ready (2370C). No icon cache on disk.</summary>
        public void PreloadIcons()
        {
            var apps = new List<ApplicationInfo>();
            try
            {
                apps.AddRange(CategoryList.FlatList);
                if (_installed != null) apps.AddRange(_installed.Where(a => !a.IsHelper));
            }
            catch (Exception ex)
            {
                ShellLogger.Debug($"AppGrabberService: icons ahead: {ex.Message}");
                return;
            }

            int next = 0;
            void One()
            {
                if (next >= apps.Count) return;
                try { _ = apps[next].Icon; } catch { }
                next++;
                Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.SystemIdle, (Action)One);
            }
            Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.SystemIdle, (Action)One);
        }
        #endregion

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
                        // Roda change (8 Dec 2026, 2380B): a shortcut that is not a program (Uninstall, Help, readme,
                        // a web link) is kept as a helper: hidden from the Programs menu, still found by search
                        ApplicationInfo app = PathToApp(file.Path, file.DisplayName, false, false);
                        if (ReferenceEquals(app, null))
                        {
                            app = PathToApp(file.Path, file.DisplayName, true, true);
                            if (!ReferenceEquals(app, null)) app.IsHelper = true;
                        }
                        else if (ProgramClassifier.IsHelper(app.Name, app.Path, app.Target))
                        {
                            app.IsHelper = true;
                        }
                        if (!ReferenceEquals(app, null))
                        {
                            // Roda addition (11 Dec 2026): which program a plain "Uninstall" or "Help" belongs to
                            if (app.IsHelper) app.Name = ProgramClassifier.HelperName(app.Name, app.Path);
                            rval.Add(app);
                        }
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
                        // 883: an advertised (Windows Installer) shortcut names no program file of its own
                        if (string.IsNullOrEmpty(target) || !File.Exists(target) || !ExecutableExtensions.Contains(Path.GetExtension(target), StringComparer.OrdinalIgnoreCase))
                            target = ResolveAdvertisedShortcut(filePath) ?? target;
                        // Roda addition (11 Dec 2026): for ProgramFilter
                        StringBuilder arguments = new StringBuilder(1024);
                        link.GetArguments(arguments, arguments.Capacity);
                        ai.Arguments = arguments.ToString();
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

        [DllImport("msi.dll", CharSet = CharSet.Unicode)]
        private static extern int MsiGetShortcutTarget(string shortcutPath, StringBuilder productCode, StringBuilder featureId, StringBuilder componentCode);

        [DllImport("msi.dll", CharSet = CharSet.Unicode)]
        private static extern int MsiGetComponentPath(string productCode, string componentCode, StringBuilder path, ref int pathLength);

        /// <summary>883: the program file an advertised (Windows Installer) shortcut starts, or null when the shortcut is
        /// not advertised or its program is not installed on this PC.</summary>
        public static string ResolveAdvertisedShortcut(string shortcutPath)
        {
            var product = new StringBuilder(39);
            var component = new StringBuilder(39);
            if (MsiGetShortcutTarget(shortcutPath, product, null, component) != 0) return null;
            int length = 260;
            var path = new StringBuilder(length);
            int state = MsiGetComponentPath(product.ToString(), component.ToString(), path, ref length);
            return state == 3 || state == 4 ? path.ToString() : null;   // INSTALLSTATE_LOCAL, INSTALLSTATE_SOURCE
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

            ClearNew(app);

            if (app.AllowRunAsAdmin && app.AlwaysAdmin)
            {
                LaunchProgramVerb(app, "runas");   // counts the start itself
            }
            // RodaPE change (2 Dec 2026, card 424): null-safe (an entry without <Target> crashed every launch in shell mode)
            else if (EnvironmentHelper.IsAppRunningAsShell && (app.Target ?? "").EndsWith("explorer.exe", StringComparison.OrdinalIgnoreCase))
            {
                LaunchCounts.Record(app);
                // special case: if we are shell and launching explorer, give it a parameter so that it doesn't do shell things.
                if (!ShellHelper.StartProcess(app.Path, ShellFolderPath.ComputerFolder.Value))
                {
                    RodaMessage.Show(DisplayString.sError_FileNotFoundInfo, DisplayString.sError_OhNo, MessageBoxButton.OK, RodaMessageImage.Error);
                }
            }
            else
            {
                LaunchCounts.Record(app);   // 878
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

        /// <summary>Roda addition (8 Dec 2026, 2378B): a program's blue "new" dot goes once it is opened, from wherever
        /// it is opened (the menu, All programs or the search).</summary>
        private void ClearNew(ApplicationInfo app)
        {
            try
            {
                string key = ProgramSorter.KeyOf(app);
                bool changed = false;
                foreach (ApplicationInfo inMenu in CategoryList.FlatList)
                {
                    if (inMenu.IsNew && (ReferenceEquals(inMenu, app) || ProgramSorter.KeyOf(inMenu) == key))
                    {
                        inMenu.IsNew = false;
                        changed = true;
                    }
                }
                if (app.IsNew) { app.IsNew = false; changed = true; }
                if (changed) Save();
            }
            catch (Exception ex)
            {
                ShellLogger.Debug($"AppGrabberService: could not clear the new mark of {app?.Name}: {ex.Message}");
            }
        }

        public void LaunchProgramVerb(ApplicationInfo app, string verb)
        {
            if (app == null)
            {
                return;
            }

            ClearNew(app);
            LaunchCounts.Record(app);   // 878

            string path = app.Path;

            if (path.EndsWith(".lnk") && !ShellHelper.Exists(app.Path) && !string.IsNullOrEmpty(app.Target) && ShellHelper.Exists(app.Target))
            {
                // Use target if the shortcut has been deleted
                path = app.Target;
            }

            // Roda change (12 Dec 2026): "Open as administrator" answered no in Windows' box is not "file not found"
            if (verb == "runas" && !app.IsStoreApp)
            {
                if (!Roda.Common.RunAsAdministrator.Start(path, getAppParentDirectory(app)) && !ShellHelper.Exists(path))
                {
                    RodaMessage.Show(DisplayString.sError_FileNotFoundInfo, DisplayString.sError_OhNo, MessageBoxButton.OK, RodaMessageImage.Error);
                }
                return;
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
            lock (_cacheLock)
            {
                _changeTimer?.Dispose();
                _changeTimer = null;
                foreach (FileSystemWatcher w in _watchers)
                {
                    try { w.EnableRaisingEvents = false; w.Dispose(); } catch { }
                }
                _watchers.Clear();
                _watching = false;
            }
        }
    }

    public interface IAppGrabber
    {
        CategoryList CategoryList { get; set; }
        Category QuickLaunch { get; }
        List<ApplicationInfo> ProgramList { get; }
        List<ApplicationInfo> GetInstalledApps();   // Roda addition (card 485)
        // Roda addition (8 Dec 2026, 2370C 2371A): the shared program list
        IReadOnlyList<ApplicationInfo> InstalledApps { get; }
        event EventHandler InstalledAppsChanged;
        System.Threading.Tasks.Task<List<ApplicationInfo>> StartInstalledRead();
        void PreloadIcons();
        // Roda addition (11 Dec 2026): what the menu leaves out, and what the user put back
        IReadOnlyDictionary<string, string> LeftOut { get; }
        IReadOnlyCollection<string> Kept { get; }
        void KeepProgram(ApplicationInfo app, bool keep);
        bool IsNewList { get; }   // Roda addition (6 Dec 2026, 2026A)

        void AddByPath(string[] fileNames, AppCategoryType categoryType);
        void AddByPath(string fileName, AppCategoryType categoryType);
        void AddStoreApp(string appUserModelId, AppCategoryType categoryType);
        void InsertByPath(string[] fileNames, int index, AppCategoryType categoryType);
        bool CanAddPathToCategory(string fileName, AppCategoryType categoryType);
        void LaunchProgram(ApplicationInfo app);
        void LaunchProgramAdmin(ApplicationInfo app);
        void LaunchProgramVerb(ApplicationInfo app, string verb);
        void RenameAppDialog(ApplicationInfo app, RodaMessage.DialogResultDelegate resultCallback);
        void Save();
        void ShowAppProperties(ApplicationInfo app);
    }
}