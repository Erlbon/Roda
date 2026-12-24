// Roda addition (10 Dec 2026, 2650-2669, ROADMAP 3ad). Licensed under the Apache License 2.0, like the rest of this tree.
// The Android room's work: Roda's side of the program panel's Android room. It calls our Aesop Fenestra (an outside program,
// 2656A) with Roda's prefix C:\Roda\Android (2654B), keeps a Start menu shortcut per app (2651A) and a copy of each
// app's icon, and asks before anything is fetched or taken away (2657A, 2660B). Desktop build only.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.AppGrabber;
using Roda.Common;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    public sealed partial class AndroidRoomService : IAndroidRoom
    {
        public const string Repository = "Erlbon/aesop-fenestra";
        private const int IconPixels = 192;

        private static AndroidRoomService _instance;
        public static AndroidRoomService Instance => _instance;

        private readonly Settings _settings;
        private readonly IAppGrabber _appGrabber;
        private readonly object _gate = new object();
        private AesopFenestra _engine;
        private string _engineExe;
        private List<AndroidTile> _apps = new List<AndroidTile>();
        private string _problem;
        private bool _refreshing, _again;
        private readonly HashSet<string> _opening = new HashSet<string>(StringComparer.Ordinal);

        public event EventHandler Changed;

        /// <summary>Starts the Android room once per Roda and registers it with the program panel.</summary>
        public static AndroidRoomService Start(Settings settings, IAppGrabber appGrabber)
        {
            if (_instance != null) return _instance;
            _instance = new AndroidRoomService(settings, appGrabber);
            AndroidRooms.Current = _instance;
            _instance.Refresh();
            RegisterApkFiles();
            // a docked app's window is hidden while the panel is closed; when Roda ends with the panel open or closed (also its own
            // restart after an error, which ends in Environment.Exit) the apps get their title bars back and do not outlive it hidden
            AppDomain.CurrentDomain.ProcessExit += (s, e) => _instance?.LeaveDocks(bringForward: false);
            return _instance;
        }

        /// <summary>2652B: Roda opens .apk files for this account. Only an installed Roda.exe registers itself (not a test
        /// run or a build in a work folder).</summary>
        private static void RegisterApkFiles()
        {
            try
            {
                string exe = Environment.ProcessPath;
                if (exe == null || !string.Equals(Path.GetFileName(exe), "Roda.exe", StringComparison.OrdinalIgnoreCase)) return;
                if (exe.IndexOf(@"\bin\Debug\", StringComparison.OrdinalIgnoreCase) >= 0 || exe.IndexOf(@"\bin\Release\", StringComparison.OrdinalIgnoreCase) >= 0) return;
                if (!AndroidShortcuts.ApkRegistered(exe)) AndroidShortcuts.RegisterApk(exe);
            }
            catch (Exception ex) { ShellLogger.Warning("Android room: .apk files: " + ex.Message); }
        }

        private AndroidRoomService(Settings settings, IAppGrabber appGrabber)
        {
            _settings = settings;
            _appGrabber = appGrabber;
            _settings.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(Settings.AesopFenestraPath)) EngineChanged();
            };
            // 2677A: Roda's Aesop Fenestra is a part; the room reads it again when the Spokes page adds, updates or removes it
            Roda.MenuBar.Spokes.SpokeManager.Instance.Changed += id =>
            {
                if (id == "aesopfenestra") EngineChanged();
            };
        }

        private void EngineChanged()
        {
            lock (_gate) _engine = null;
            Refresh();
            if (Store is StoreState store) OpenStore(store.Words);
        }

        public IReadOnlyList<AndroidTile> Apps { get { lock (_gate) return _apps.ToList(); } }
        public string Problem { get { lock (_gate) return _problem; } }

        /// <summary>The prefix's shared storage (2655A): what apps save for other apps to open.</summary>
        public static string StorageFolder => Path.Combine(RodaDrive.Android, "storage");

        /// <summary>Roda's copies of the apps' icons (2659A).</summary>
        private static string IconFolder => Path.Combine(RodaDrive.Android, "RodaIcons");

        /// <summary>True once an Android app has been added on this PC (the Places item shows then, 2655A).</summary>
        public bool HasApps { get { lock (_gate) return _apps.Count > 0; } }

        // ---- The engine ----

        /// <summary>aesopfenestra.exe as found now; null when there is none (2657A).</summary>
        private AesopFenestra Engine()
        {
            string exe = AesopFenestraFinder.Find(string.IsNullOrWhiteSpace(_settings.AesopFenestraPath) ? null : _settings.AesopFenestraPath);
            lock (_gate)
            {
                if (exe == null) { _engine = null; _engineExe = null; return null; }
                if (_engine == null || !string.Equals(_engineExe, exe, StringComparison.OrdinalIgnoreCase))
                {
                    _engine = new AesopFenestra(exe, RodaDrive.Android);
                    _engineExe = exe;
                }
                return _engine;
            }
        }

        private bool Can(string feature)
        {
            AesopFenestra e;
            lock (_gate) e = _engine;
            try { return e != null && e.Can(feature); }
            catch { return false; }
        }

        public bool CanClearCache => Can(AesopFenestraFeature.ClearCache);
        public bool CanClearData => Can(AesopFenestraFeature.ClearData);
        public bool CanSetSize => Can(AesopFenestraFeature.Size);

        // ---- Reading the apps ----

        public void Refresh()
        {
            lock (_gate)
            {
                if (_refreshing) { _again = true; return; }
                _refreshing = true;
            }
            Task.Run(() =>
            {
                do
                {
                    lock (_gate) _again = false;
                    ReadApps();
                }
                while (Again());
            });
        }

        private bool Again()
        {
            lock (_gate)
            {
                if (_again) return true;
                _refreshing = false;
                return false;
            }
        }

        private void ReadApps()
        {
            var tiles = new List<AndroidTile>();
            string problem = null;
            try
            {
                AesopFenestra engine = Engine();
                if (engine == null)
                {
                    problem = L("Android apps are not set up yet. \"Add app...\" offers to set them up.");
                }
                else if (!Directory.Exists(RodaDrive.Android))
                {
                    // nothing added yet: Aesop Fenestra is not asked (it would make the prefix)
                }
                else
                {
                    bool canGet = engine.Can(AesopFenestraFeature.FDroid);   // asks for the features once, off the UI thread
                    lock (_gate) _storeNeedsNewer = !canGet;
                    Dictionary<string, int> sizes = Sizes();
                    Dictionary<string, int> places = Places();
                    HashSet<string> shortcuts = new HashSet<string>(SafeShortcuts());
                    List<Process> running = AesopFenestraProcesses();
                    try
                    {
                    foreach (AndroidApp app in engine.List())
                    {
                        string png = EnsureIcon(engine, app.Package);
                        // repaired, made by a terminal install, or of another size than the app has now
                        if (!shortcuts.Contains(AesopFenestraArgs.ShortcutArguments(RodaDrive.Android, app.Package, SizeFor(engine, app.Package)))) WriteShortcut(engine, app, png);
                        bool docked = IsDockedRunning(app.Package);
                        tiles.Add(new AndroidTile
                        {
                            Package = app.Package,
                            Name = app.DisplayName,
                            Version = app.VersionName,
                            AppSize = app.SourceSize,
                            DataSize = app.DataSize,
                            Icon = LoadIcon(png),
                            IsRunning = docked || FindWindow(running, app) != IntPtr.Zero,
                            IsDocked = docked,
                            Size = sizes.TryGetValue(app.Package, out int s) ? (AndroidTileSize)s : AndroidTileSize.Phone,
                            Place = places.TryGetValue(app.Package, out int place) ? (AndroidPlace)place : AndroidPlace.Auto,
                        });
                    }
                    }
                    finally { foreach (Process p in running) p.Dispose(); }
                }
            }
            catch (Exception ex)
            {
                problem = L("Aesop Fenestra could not list the apps: {0}", ex.Message);
                ShellLogger.Warning("Android room: " + ex.Message);
            }
            lock (_gate)
            {
                _apps = tiles.OrderBy(t => t.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
                _problem = problem;
                ChangeStoreApps(a => true, Installed);
            }
            Changed?.Invoke(this, EventArgs.Empty);
            StoreHasChanged();
        }

        private static IEnumerable<string> SafeShortcuts()
        {
            try { return AndroidShortcuts.Arguments(); }
            catch { return Array.Empty<string>(); }
        }

        /// <summary>The app's icon, exported by Aesop Fenestra once into Roda's copy (2659A); null when it cannot.</summary>
        private static string EnsureIcon(AesopFenestra engine, string package)
        {
            string png = Path.Combine(IconFolder, package + ".png");
            if (File.Exists(png)) return png;
            try
            {
                if (!engine.Can(AesopFenestraFeature.Icon)) return null;
                Directory.CreateDirectory(IconFolder);
                if (!engine.ExportIcon(package, png, IconPixels)) return null;
                File.WriteAllBytes(Path.ChangeExtension(png, ".ico"), AndroidShortcuts.IcoFromPng(File.ReadAllBytes(png)));
                return png;
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Android room: no icon for {package}: {ex.Message}");
                return null;
            }
        }

        private static ImageSource LoadIcon(string png)
        {
            if (png == null || !File.Exists(png)) return null;
            try
            {
                var bmp = new BitmapImage();
                bmp.BeginInit();
                bmp.CacheOption = BitmapCacheOption.OnLoad;   // the file is not kept open
                bmp.CreateOptions = BitmapCreateOptions.IgnoreImageCache;   // an updated app's new picture has the old one's path
                bmp.DecodePixelWidth = 96;
                bmp.UriSource = new Uri(png);
                bmp.EndInit();
                bmp.Freeze();
                return bmp;
            }
            catch { return null; }
        }

        private void WriteShortcut(AesopFenestra engine, AndroidApp app, string png)
        {
            try
            {
                string ico = png == null ? null : Path.ChangeExtension(png, ".ico");
                AndroidShortcuts.Write(app, AesopFenestraFinder.ForShortcut(engine.Exe), RodaDrive.Android, SizeFor(engine, app.Package), ico != null && File.Exists(ico) ? ico : null);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Android room: no Start menu shortcut for {app.Package}: {ex.Message}");
            }
        }

        // ---- Sizes (2661B) ----

        private Dictionary<string, int> Sizes()
        {
            try
            {
                return string.IsNullOrWhiteSpace(_settings.AndroidSizes) ? new Dictionary<string, int>()
                    : JsonSerializer.Deserialize<Dictionary<string, int>>(_settings.AndroidSizes) ?? new Dictionary<string, int>();
            }
            catch { return new Dictionary<string, int>(); }
        }

        /// <summary>The size in the app's shortcut, the same as Open's; null when this Aesop Fenestra takes none.</summary>
        private AndroidSize? SizeFor(AesopFenestra engine, string package)
        {
            if (!engine.Can(AesopFenestraFeature.Size)) return null;
            return Sizes().TryGetValue(package, out int s) ? (AndroidSize)s : AndroidSize.Phone;
        }

        public void SetSize(AndroidTile app, AndroidTileSize size)
        {
            Dictionary<string, int> sizes = Sizes();
            if (size == AndroidTileSize.Phone) sizes.Remove(app.Package); else sizes[app.Package] = (int)size;
            _settings.AndroidSizes = sizes.Count == 0 ? "" : JsonSerializer.Serialize(sizes);
            lock (_gate)
            {
                AndroidTile t = _apps.FirstOrDefault(a => a.Package == app.Package);
                if (t != null) t.Size = size;
            }
            Changed?.Invoke(this, EventArgs.Empty);
            Refresh();   // the shortcut's size
        }

        // ---- Running apps ----

        private static List<Process> AesopFenestraProcesses() =>
            Process.GetProcessesByName("aesopfenestra").Concat(Process.GetProcessesByName("aesopfenestraw")).ToList();

        /// <summary>The app's window: Aesop Fenestra's title is "package - activity" today, and the app's name in ours (2658A).</summary>
        private static IntPtr FindWindow(IEnumerable<Process> processes, AndroidApp app) =>
            FindWindow(processes, app.Package, app.Label);

        private static IntPtr FindWindow(IEnumerable<Process> processes, string package, string label)
        {
            foreach (Process p in processes)
            {
                try
                {
                    IntPtr h = p.MainWindowHandle;
                    if (h == IntPtr.Zero) continue;
                    string title = p.MainWindowTitle ?? "";
                    if (title.StartsWith(package + " - ", StringComparison.Ordinal) || title == package ||
                        (!string.IsNullOrEmpty(label) && title == label))
                        return h;
                }
                catch { }
            }
            return IntPtr.Zero;
        }

        private static Process FindProcess(AndroidTile app)
        {
            Process found = null;
            foreach (Process p in AesopFenestraProcesses())
            {
                if (found == null && FindWindow(new[] { p }, app.Package, app.Name) != IntPtr.Zero) found = p;
                else p.Dispose();   // the ones after the match too: returning inside the loop left them undisposed
            }
            return found ?? _instance?.DockedProcess(app.Package);   // a hidden docked window has no title to find it by
        }

        [DllImport("user32.dll")] private static extern bool SetForegroundWindow(IntPtr hwnd);
        [DllImport("user32.dll")] private static extern bool ShowWindow(IntPtr hwnd, int cmd);
        [DllImport("user32.dll")] private static extern bool IsIconic(IntPtr hwnd);

        public void Open(AndroidTile app)
        {
            if (IsBeingChanged(app.Package))
            {
                RodaMessage.Show(L("{0} is being updated. Open it again in a moment.", app.Name), L("Android apps"), RodaMessageImage.Information);
                return;
            }
            if (IsDockedRunning(app.Package))
            {
                IntPtr docked = DockedWindowOf(app.Package);
                if (docked != IntPtr.Zero) Roda.Interop.DockedWindows.Show(docked);   // the panel opens on it
                return;
            }
            using (Process p = FindProcess(app))
            {
                if (p != null)
                {
                    IntPtr h = p.MainWindowHandle;
                    if (IsIconic(h)) ShowWindow(h, 9);   // SW_RESTORE
                    ToFront(h);
                    return;
                }
            }
            AesopFenestra engine = Engine();
            if (engine == null) { OfferAesopFenestra(); return; }
            lock (_gate) if (!_opening.Add(app.Package)) return;   // the second press of a double-click: two copies would share one data folder
            Task.Run(() =>
            {
                try
                {
                    string errorFile = engine.Can(AesopFenestraFeature.ErrorFile) ? Path.Combine(Path.GetTempPath(), "roda-launch-" + Guid.NewGuid().ToString("N") + ".txt") : null;
                    Process started = engine.Launch(app.Package, (AndroidSize)(int)app.Size, errorFile);
                    if (errorFile == null) started.Dispose();
                    else
                    {
                        started.EnableRaisingEvents = true;
                        started.Exited += (s, e) => { started.Dispose(); SayWhyItClosed(app, errorFile); };
                    }
                    WaitUntilShown(app);
                    Refresh();   // the running mark
                }
                catch (Exception ex)
                {
                    Ui(() => RodaMessage.Show(L("{0} could not be started: {1}", app.Name, ex.Message), L("Android apps"), RodaMessageImage.Error));
                }
                finally { lock (_gate) _opening.Remove(app.Package); }
            });
        }

        /// <summary>Until the app's window is there, or its program has ended; 30 seconds at most.</summary>
        private static void WaitUntilShown(AndroidTile app)
        {
            for (int i = 0; i < 60; i++)
            {
                System.Threading.Thread.Sleep(500);
                using Process running = RunningApp(app.Package);
                using Process shown = FindProcess(app);
                if (shown != null) ToFront(shown.MainWindowHandle);   // after a double-click Windows opens it behind the others
                if (running == null || shown != null) return;
            }
        }

        /// <summary>The app's window in front, and the program panel off it. The panel closes only now, not at the press: the
        /// second press of a double-click would land on what lies behind it. A pinned one has its own room on the screen.</summary>
        private static void ToFront(IntPtr window)
        {
            SetForegroundWindow(window);
            Ui(() => { if (AppBarHost.Instance is { Pinned: false } bar) bar.ClosePanel(); });
        }

        /// <summary>F1: the engine writes why an app could not start, or stopped on an error, to the file it was given.</summary>
        private static void SayWhyItClosed(AndroidTile app, string errorFile)
        {
            try
            {
                if (!File.Exists(errorFile)) return;
                string text = File.ReadAllText(errorFile);
                File.Delete(errorFile);
                string why = AesopFenestraOutput.LaunchError(text);
                if (why == null) return;
                ShellLogger.Warning($"Android room: {app.Package} closed with an error: {text.Trim()}");
                Ui(() => RodaMessage.Show(L("{0} closed because of an error: {1}", app.Name, why), L("Android apps"), RodaMessageImage.Error));
            }
            catch (Exception ex) { ShellLogger.Warning($"Android room: the error file of {app.Package}: {ex.Message}"); }
        }

        public void Stop(AndroidTile app)
        {
            Task.Run(() =>
            {
                using Process p = FindProcess(app);
                if (p == null) return;
                try
                {
                    CloseApp(p, app.Package);
                    if (!p.WaitForExit(3000)) p.Kill();   // as Android's "Force stop"
                }
                catch (Exception ex) { ShellLogger.Warning($"Android room: stop {app.Package}: {ex.Message}"); }
                Refresh();
            });
        }

        // ---- Adding (2652B) ----

        public void AddApk()
        {
            if (Engine() == null) { OfferAesopFenestra(); if (Engine() == null) return; }
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = L("Add Android app"), Filter = $"{L("Android apps")} (*.apk;*.apks;*.apkm;*.xapk)|*.apk;*.apks;*.apkm;*.xapk", Multiselect = true };
            if (dlg.ShowDialog() != true) return;
            AddFiles(dlg.FileNames, ask: false);
        }

        public void AddFiles(IEnumerable<string> apks) => AddFiles(apks, ask: false);

        /// <summary>A double-click on an APK in Explorer ("Roda.exe /add-apk", 2652B): asks first.</summary>
        public void AddFromExplorer(string apk) => AddFiles(new[] { apk }, ask: true);

        private void AddFiles(IEnumerable<string> apks, bool ask)
        {
            List<string> list = apks?.Where(File.Exists).ToList() ?? new List<string>();
            if (list.Count == 0) return;
            if (Engine() == null) { OfferAesopFenestra(); if (Engine() == null) return; }
            AesopFenestra engine = Engine();
            Task.Run(() =>
            {
                try
                {
                    foreach (string apk in list)
                    {
                        try { Install(engine, apk, ask); }
                        catch (Exception ex) { AddFailed(apk, ex); }
                    }
                }
                finally { Refresh(); }
            });
        }

        private static void AddFailed(string apk, Exception ex)
        {
            ShellLogger.Warning("Android room: adding " + apk + ": " + ex.Message);
            Ui(() => RodaMessage.Show(L("{0} could not be added: {1}", Path.GetFileName(apk), ex.Message), L("Android apps"), RodaMessageImage.Error));
        }

        /// <summary>Up to the question. With <paramref name="ask"/> the question is Roda's own message, which does not wait
        /// for the answer, so what follows a yes is <see cref="Add"/>, started by the answer.</summary>
        private void Install(AesopFenestra engine, string apk, bool ask)
        {
            // The file itself names the app (ApkFile, ported from WSA-Next), with no Aesop Fenestra needed; Aesop Fenestra's
            // inspect only when the file cannot be read that way.
            ApkFileInfo file = ApkFile.Read(apk, _settings.Language);
            AndroidApp info = null;
            if (file == null) { try { info = engine.Inspect(apk); } catch { } }
            string package = file?.Package ?? info?.Package;
            string label = file?.DisplayName ?? info?.DisplayName;
            string version = file != null ? file.VersionName : info?.VersionName;
            long code = file?.VersionCode ?? info?.VersionCode ?? 0;
            string name = label == null ? Path.GetFileNameWithoutExtension(apk)
                : string.IsNullOrEmpty(version) ? label : label + " " + version;

            // Split APKs (.apks, .apkm, .xapk): Aesop Fenestra takes one APK, so Roda says so before anything is added.
            if (file != null && file.Kind != ApkFileKind.Apk)
            {
                Ui(() => RodaMessage.Show(L("{0} comes as several files (split APKs). Roda cannot add apps like that yet.", name),
                    L("Android apps"), RodaMessageImage.Information));
                return;
            }

            // Newer updates, the same version adds it again, an older one is refused: Android does not go back.
            AndroidApp installed = null;
            if (package != null) { try { installed = engine.List().FirstOrDefault(a => a.Package == package); } catch { } }
            ApkVersionStanding standing = installed == null || installed.VersionCode <= 0 || code <= 0
                ? ApkVersionStanding.NotInstalled : ApkFile.Compare(installed.VersionCode, code);
            if (standing == ApkVersionStanding.Older)
            {
                Ui(() => RodaMessage.Show(L("{0} is older than the installed version {1}. Android does not go back to an older version of an app; remove the installed one first to use this file.",
                    name, installed.VersionName ?? ""), L("Android apps"), RodaMessageImage.Information));
                return;
            }
            string question = standing switch
            {
                ApkVersionStanding.Newer => L("Update {0} from {1} to {2}?", label, installed.VersionName ?? "", version ?? ""),
                ApkVersionStanding.Same => L("{0} is already added. Add it again?", name),
                _ => L("Add {0} to Roda?", name),
            };
            if (!ask) { Add(engine, apk, name, package); return; }
            Ui(() => RodaMessage.Show(question, L("Android apps"), MessageBoxButton.YesNo, RodaMessageImage.Information, yes =>
            {
                if (yes != true) return;
                Task.Run(() =>
                {
                    try { Add(engine, apk, name, package); }
                    catch (Exception ex) { AddFailed(apk, ex); }
                    finally { Refresh(); }
                });
            }, toFront: true));   // F2: the question of a double-click came up behind the window in front
        }

        /// <summary>What follows a yes: the folder, the install and the shortcut.</summary>
        private void Add(AesopFenestra engine, string apk, string name, string package)
        {
            if (!EnsureAndroidFolder()) return;
            AesopFenestraResult r = engine.Install(apk);
            if (!r.Ok)
            {
                // 2667A: Aesop Fenestra refuses an update from another signer; Roda says why
                string why = r.Message;
                if (why.IndexOf("sign", StringComparison.OrdinalIgnoreCase) >= 0)
                    why += "\n\n" + L("It is signed by someone else than the installed app. Remove the old one first if you trust it.");
                Ui(() => RodaMessage.Show(L("{0} could not be added: {1}", name, why), L("Android apps"), RodaMessageImage.Error));
                return;
            }
            AddShortcut(engine, package);
        }

        /// <summary>The folder for the apps, asked for once (2773) and private to the account (2654B); false when it is not there.</summary>
        private static bool EnsureAndroidFolder()
        {
            if (!Ui(() => RodaFolderQuestion.EnsureChosen(null))) return false;
            try
            {
                RodaDrive.EnsurePrivateFolder(RodaDrive.Android);
                return true;
            }
            catch (Exception ex)
            {
                Ui(() => RodaMessage.Show(L("{0} could not be made: {1}", RodaDrive.Android, ex.Message), L("Android apps"), RodaMessageImage.Error));
                return false;
            }
        }

        private void AddShortcut(AesopFenestra engine, string package)
        {
            try
            {
                AndroidApp added = engine.List().FirstOrDefault(a => package == null || a.Package == package);
                if (added != null) WriteShortcut(engine, added, EnsureIcon(engine, added.Package));
            }
            catch (Exception ex) { ShellLogger.Warning("Android room: after adding: " + ex.Message); }
        }

        // ---- Getting Aesop Fenestra (2657A, 2666A) ----

        /// <summary>"Android apps need Aesop Fenestra": Get Roda's Aesop Fenestra, or Use one I have. Modal; returns when done.</summary>
        public void OfferAesopFenestra() => Ui(() => { new AesopFenestraSetupWindow(_settings).ShowDialog(); return true; });

        // ---- The rest of the menu ----

        public void Pin(AndroidTile app)
        {
            string lnk = AndroidShortcuts.Find(app.Package);
            if (lnk != null) _appGrabber?.AddByPath(lnk, AppCategoryType.QuickLaunch);
        }

        public void OpenFiles(AndroidTile app)
        {
            string folder = Path.Combine(RodaDrive.Android, "apps", app.Package);
            if (!Directory.Exists(folder)) folder = StorageFolder;
            if (!Directory.Exists(folder)) folder = RodaDrive.Android;
            try { Process.Start(new ProcessStartInfo("explorer.exe", "\"" + folder + "\"") { UseShellExecute = true }); }
            catch (Exception ex) { ShellLogger.Warning("Android room: open files: " + ex.Message); }
        }

        public void ClearCache(AndroidTile app) => RunAndRefresh(app, e => e.ClearCache(app.Package), L("The cache of {0} could not be cleared: {1}"));

        public void ClearData(AndroidTile app) =>
            RodaMessage.ShowOkCancel(L("Clear the data of {0}? Its settings, accounts and files inside the app are deleted. This cannot be undone.", app.Name), L("Android apps"),
                RodaMessageImage.Warning, L("Clear data"), null, result =>
                {
                    if (result == true) RunAndRefresh(app, e => e.ClearData(app.Package), L("The data of {0} could not be cleared: {1}"));
                });

        /// <summary>2660B: asks, keeping the app's data unless "Also remove its settings and data" is ticked.</summary>
        public void Remove(AndroidTile app)
        {
            AesopFenestra engine = Engine();
            if (engine == null) { OfferAesopFenestra(); return; }
            RemoveAndroidAppWindow asked = System.Windows.Application.Current.Windows.OfType<RemoveAndroidAppWindow>().FirstOrDefault(q => q.Package == app.Package);
            if (asked != null) { asked.Activate(); return; }
            bool canKeep = engine.Can(AesopFenestraFeature.KeepData);
            var w = new RemoveAndroidAppWindow(app.Package, app.Name, canKeep);
            if (w.ShowDialog() != true) return;
            bool alsoData = w.AlsoData || !canKeep;
            StopJobOf(app.Package);   // an update that waits for the app to close would install it again once "Remove" has closed it
            Task.Run(() =>
            {
                using (Process p = FindProcess(app)) { try { if (p != null) { CloseApp(p, app.Package); if (!p.WaitForExit(3000)) p.Kill(); } } catch { } }
                AesopFenestraResult r = engine.Uninstall(app.Package, keepData: !alsoData);
                if (!r.Ok)
                {
                    Ui(() => RodaMessage.Show(L("{0} could not be removed: {1}", app.Name, r.Message), L("Android apps"), RodaMessageImage.Error));
                    return;
                }
                Ui(() => { Unpin(app.Package); return true; });
                try { AndroidShortcuts.Remove(app.Package); } catch (Exception ex) { ShellLogger.Warning("Android room: shortcut: " + ex.Message); }
                if (alsoData)
                {
                    foreach (string f in new[] { ".png", ".ico" })
                        try { File.Delete(Path.Combine(IconFolder, app.Package + f)); } catch { }
                }
                Refresh();
            });
        }

        private void Unpin(string package)
        {
            Category pins = _appGrabber?.QuickLaunch;
            if (pins == null) return;
            ApplicationInfo pin = pins.ToList().FirstOrDefault(a => a != null && a.IsAndroid && AndroidShortcuts.PackageOf(a.Path) == package);
            if (pin != null && pins.Remove(pin)) _appGrabber.Save();
        }

        private void RunAndRefresh(AndroidTile app, Func<AesopFenestra, AesopFenestraResult> run, string failure)
        {
            AesopFenestra engine = Engine();
            if (engine == null) return;
            Task.Run(() =>
            {
                AesopFenestraResult r = run(engine);
                if (!r.Ok) Ui(() => RodaMessage.Show(string.Format(failure, app.Name, r.Message), L("Android apps"), RodaMessageImage.Error));
                Refresh();
            });
        }

        // ---- The UI thread ----

        private static T Ui<T>(Func<T> f)
        {
            var d = System.Windows.Application.Current?.Dispatcher;
            if (d == null || d.CheckAccess()) return f();
            return d.Invoke(f);
        }

        private static void Ui(Action a) => Ui(() => { a(); return true; });
    }

    /// <summary>"Android apps need Aesop Fenestra" (2657A, 2666A): Get Roda's Aesop Fenestra (from a release of Erlbon/aesop-fenestra
    /// with its SHA256SUMS, on a yes after the size is shown), or Use one I have.</summary>
    internal sealed class AesopFenestraSetupWindow : Window
    {
        private readonly Settings _settings;
        private readonly TextBlock _status = new TextBlock { TextWrapping = TextWrapping.Wrap, MaxWidth = 440, Margin = new Thickness(0, 8, 0, 0), Visibility = Visibility.Collapsed };
        private readonly Button _get = new Button { Content = L("Get Roda's Aesop Fenestra..."), Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 8, 0) };
        private readonly Button _pick = new Button { Content = L("Use one I have..."), Padding = new Thickness(10, 2, 10, 2), Margin = new Thickness(0, 0, 8, 0) };

        public AesopFenestraSetupWindow(Settings settings)
        {
            _settings = settings;
            DialogRows.Dialog(this, L("Android apps"));
            var panel = new StackPanel { Margin = new Thickness(14), MinWidth = 420 };
            panel.Children.Add(new TextBlock { Text = L("Android apps need Aesop Fenestra."), FontWeight = FontWeights.SemiBold });
            panel.Children.Add(DialogRows.Hint(L("Aesop Fenestra is a program of its own (GPL-3.0): Roda starts it and reads its answers, and never changes it. Get Roda's Aesop Fenestra puts it in {0}; the apps and their data go in {1}.", RodaDrive.AesopFenestra, RodaDrive.Android)));
            var buttons = new WrapPanel { Margin = new Thickness(0, 12, 0, 0) };
            buttons.Children.Add(_get);
            buttons.Children.Add(_pick);
            panel.Children.Add(buttons);
            panel.Children.Add(_status);
            var close = new Button { Content = L("Close"), IsCancel = true, MinWidth = 80, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 12, 0, 0) };
            panel.Children.Add(close);
            ButtonLook.Use(this);
            Content = panel;
            _get.Click += (s, e) => GetRodas();
            _pick.Click += (s, e) => Pick();
        }

        private void Status(string text)
        {
            _status.Text = text ?? "";
            _status.Visibility = string.IsNullOrEmpty(text) ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Pick()
        {
            var dlg = new Microsoft.Win32.OpenFileDialog { Title = L("An Aesop Fenestra on this PC"), Filter = "aesopfenestra.exe|aesopfenestra.exe" };
            if (dlg.ShowDialog(this) != true) return;
            _settings.AesopFenestraPath = dlg.FileName;
            DialogResult = true;
        }

        // 2677A (11 Dec 2026): Roda's Aesop Fenestra is a part, as QEMU is (2671A). "Get Roda's Aesop Fenestra..." opens Settings'
        // Spokes page at Aesop Fenestra, where Add shows the size and downloads only on a yes; one download path, still into
        // C:\Roda\AesopFenestra, and its updates come with the one "Check for updates". The Android room reads it again when
        // the part changes (SpokeManager.Changed).
        private void GetRodas()
        {
            if (Roda.MenuBar.Spokes.SpokeManager.ShowPage == null) { Status(L("Roda and its parts could not be opened.")); return; }
            Status(null);
            Roda.MenuBar.Spokes.SpokeManager.ShowPage("aesopfenestra");
            DialogResult = false;
        }
    }

    /// <summary>"Remove OpenCalc?" (2660B, as 2630A): keeps the app's settings and data unless the tick is set.</summary>
    internal sealed class RemoveAndroidAppWindow : Window
    {
        private readonly CheckBox _alsoData;

        public string Package { get; }
        public bool AlsoData => _alsoData.IsChecked == true;

        public RemoveAndroidAppWindow(string package, string name, bool canKeepData)
        {
            Package = package;
            DialogRows.Dialog(this, L("Remove {0}", name));
            var panel = new StackPanel { Margin = new Thickness(14), MinWidth = 380 };
            panel.Children.Add(new TextBlock { Text = L("Remove {0}?", name), FontWeight = FontWeights.SemiBold });
            string kept = L("Its settings and data are kept: adding the app again brings them back. Files it saved in the Android storage stay.");
            TextBlock hint = DialogRows.Hint(canKeepData ? kept
                : L("This Aesop Fenestra cannot keep an app's data yet, so its settings and data go too. Files it saved in the Android storage stay."));
            hint.Width = hint.MaxWidth;   // the window and its buttons stay where they are when the tick changes the words
            panel.Children.Add(hint);
            _alsoData = new CheckBox { Content = L("Also remove its settings and data"), Margin = new Thickness(0, 10, 0, 0), IsChecked = !canKeepData, IsEnabled = canKeepData };
            _alsoData.Checked += (s, e) => hint.Text = L("Its settings and data are removed too. This cannot be undone. Files it saved in the Android storage stay.");
            _alsoData.Unchecked += (s, e) => hint.Text = kept;
            panel.Children.Add(_alsoData);
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 14, 0, 0) };
            var remove = new Button { Content = L("Remove"), MinWidth = 80, Margin = new Thickness(0, 0, 8, 0) };
            var cancel = new Button { Content = L("Cancel"), MinWidth = 80, IsCancel = true, IsDefault = true };
            remove.Click += (s, e) => DialogResult = true;
            buttons.Children.Add(remove);
            buttons.Children.Add(cancel);
            panel.Children.Add(buttons);
            ButtonLook.Use(this);
            Content = panel;
        }
    }
}
#endif
