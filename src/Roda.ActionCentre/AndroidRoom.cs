// Roda addition (10 Dec 2026, 2662A-2669A, ROADMAP 3ad). Licensed under the Apache License 2.0.
// The program panel holds rooms (2662A, 2663A): Programs, and Android, the first room of its own. The Android room
// copies Android's own app drawer (the owner: "copy the menu system from Android"): a search bar, then a grid of app
// icons with the name in small text beneath each, A to Z. The panel only draws it; the work (Aesop Fenestra, shortcuts,
// dialogs) is done by an IAndroidRoom that Roda registers in AndroidRooms.Current, so this library needs no reference
// to the engine's code.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using Roda.Common.Updates;

namespace Roda.ActionCentre
{
    /// <summary>The window size an app starts with (2661B): Phone, Large phone, Tablet.</summary>
    public enum AndroidTileSize { Phone = 0, LargePhone = 1, Tablet = 2 }

    /// <summary>Where an app opens from the room (2664C, 4242A): by its size (Phone and Large phone in the panel, Tablet in a
    /// window of its own), or as chosen on its menu, remembered per app.</summary>
    public enum AndroidPlace { Auto = 0, Docked = 1, OwnWindow = 2 }

    /// <summary>What a press on an app does (AndroidDocking.Open).</summary>
    public enum AndroidOpen { Dock, OwnWindow, ShowDocked, BringForward }

    /// <summary>One app in the Android room.</summary>
    public sealed class AndroidTile
    {
        public string Package { get; set; }
        public string Name { get; set; }
        public string Version { get; set; }

        /// <summary>The APK's size in bytes.</summary>
        public long AppSize { get; set; }

        /// <summary>The app's data in bytes; -1 = not known.</summary>
        public long DataSize { get; set; } = -1;

        /// <summary>An ImageSource, or null (a lettered circle is drawn instead).</summary>
        public object Icon { get; set; }

        public bool IsRunning { get; set; }
        public AndroidTileSize Size { get; set; }
        public AndroidPlace Place { get; set; }

        /// <summary>The app runs docked in the panel (shown, or hidden with the panel).</summary>
        public bool IsDocked { get; set; }
    }

    /// <summary>What the Android room does; Roda's implementation calls Aesop Fenestra (2656A).</summary>
    public interface IAndroidRoom
    {
        /// <summary>The apps, A to Z.</summary>
        IReadOnlyList<AndroidTile> Apps { get; }

        /// <summary>A line above the grid when something is missing ("Aesop Fenestra is not set up yet"); null otherwise.</summary>
        string Problem { get; }

        /// <summary>The apps or their state changed (from any thread).</summary>
        event EventHandler Changed;

        /// <summary>Reads the apps again (in the background; Changed follows).</summary>
        void Refresh();

        /// <summary>A click: starts the app, or brings its window forward when it runs.</summary>
        void Open(AndroidTile app);

        /// <summary>"Add APK..." (2652B): a file picker; offers to get Aesop Fenestra first when it is missing (2666A).</summary>
        void AddApk();

        /// <summary>APK files dropped on the panel or opened from Explorer (2652B).</summary>
        void AddFiles(IEnumerable<string> apks);

        void Pin(AndroidTile app);
        void Stop(AndroidTile app);
        void OpenFiles(AndroidTile app);
        void SetSize(AndroidTile app, AndroidTileSize size);

        /// <summary>Asks first (2660B): keeps the data unless "Also remove its settings and data" is ticked.</summary>
        void Remove(AndroidTile app);

        bool CanClearCache { get; }
        bool CanClearData { get; }
        bool CanSetSize { get; }

        // ---- Apps docked in the panel (2664C, 4240A-4244A) ----

        /// <summary>This Aesop Fenestra can start an app at a place on screen without a title bar.</summary>
        bool CanDock { get; }

        /// <summary>The app shown in the panel now; null when none runs docked or none is picked.</summary>
        AndroidTile Docked { get; }

        /// <summary>The windows of the apps that run docked, shown or hidden: the window bar keeps a button for each (2664C).</summary>
        IReadOnlyList<IntPtr> DockedWindows { get; }

        /// <summary>The shown docked app's window; zero until it has one.</summary>
        IntPtr DockedWindow { get; }

        /// <summary>Starts the app docked at this place (device pixels), or, when it runs docked already, makes it the one
        /// shown. The app shown before keeps running, hidden.</summary>
        void Dock(AndroidTile app, int x, int y, int width, int height);

        /// <summary>A press in the window bar on a docked app: it becomes the one the room shows. False when the window is not one.</summary>
        bool ShowDocked(IntPtr window);

        /// <summary>"Open in its own window" (4243A) or "Dock it in the panel": remembered per app. A docked app that runs
        /// leaves the panel for a window of its own.</summary>
        void SetPlace(AndroidTile app, AndroidPlace place);

        /// <summary>The panel ends (Roda quits, or the panel is turned off): every docked app gets its own window back and keeps
        /// running, rather than staying hidden with nothing to show it.</summary>
        void LeaveDocks();

        void ClearCache(AndroidTile app);

        /// <summary>Asks first.</summary>
        void ClearData(AndroidTile app);

        // ---- "Get apps" (2669A) ----

        /// <summary>What "Get apps" shows now; null while it is closed.</summary>
        StoreState Store { get; }

        /// <summary>What is being fetched now: an app each, and F-Droid's list (no package). They go on when "Get apps"
        /// or the panel closes.</summary>
        IReadOnlyList<StoreJob> StoreJobs { get; }

        /// <summary>Set once the room knows that this Aesop Fenestra is too old for "Get apps".</summary>
        bool StoreNeedsNewer { get; }

        /// <summary>The page or a job's step changed (from any thread). Progress within a step is only in StoreJobs, so a
        /// download does not redraw the page several times a second.</summary>
        event EventHandler StoreChanged;

        /// <summary>Opens the page at these words, or looks again at what it can do.</summary>
        void OpenStore(string words);
        void CloseStore();

        /// <summary>No words = the most recently updated apps (4232A).</summary>
        void SearchStore(string words);
        void MoreInStore();

        /// <summary>Shows an app's own page; null goes back to the apps.</summary>
        void ShowInStore(StoreApp app);

        /// <summary>Fetches F-Droid's list; the press on its button is the yes to the first download.</summary>
        void FetchStoreList();

        /// <summary>Gets an app, or its update. The size stands beside the button, so the press is the yes.</summary>
        void Get(StoreApp app);
        void Stop(StoreJob job);

        /// <summary>The apps on this PC with a newer version in F-Droid, as the last look found them.</summary>
        IReadOnlyList<StoreApp> AppUpdates { get; }

        /// <summary>4233A: Roda looks once a day and updates the apps. Turned off, what it began by itself is stopped.</summary>
        bool UpdatesByItself { get; set; }

        /// <summary>The offer to get the engine, or to pick one (2666A).</summary>
        void OfferAesopFenestra();

        /// <summary>Roda's own engine, on the page where it is added and updated.</summary>
        void ShowEnginePart();

        /// <summary>Leaves the engine picked with "Use one I have..." for Roda's own.</summary>
        void UseRodasEngine();
    }

    /// <summary>One app in "Get apps", as F-Droid's list has it.</summary>
    public sealed record StoreApp
    {
        public string Package { get; init; }
        public string Name { get; init; }
        public string Summary { get; init; }
        public string Version { get; init; }

        /// <summary>The download in bytes; -1 = not known.</summary>
        public long Size { get; init; } = -1;

        /// <summary>An ImageSource, or null (a lettered circle is drawn instead).</summary>
        public object Icon { get; init; }

        /// <summary>The version on this PC; null when the app is not here.</summary>
        public string InstalledVersion { get; init; }
        public bool Installed { get; init; }

        /// <summary>Aesop Fenestra offers a newer version than the one it saw here.</summary>
        public bool Newer { get; init; }
        public bool Update => Newer && Installed && InstalledVersion != Version;

        /// <summary>False when it needs another Android than Roda's.</summary>
        public bool Runs { get; init; } = true;

        /// <summary>What to know before getting it, in plain words (4234A, 4235A).</summary>
        public IReadOnlyList<StoreWarning> Warnings { get; init; } = Array.Empty<StoreWarning>();

        public string Licence { get; init; }

        /// <summary>Plain text; null until the app's own page has read it.</summary>
        public string Description { get; init; }

        /// <summary>Why the last try to get it failed; null otherwise.</summary>
        public string Problem { get; init; }
    }

    /// <summary>A warning in plain words, with F-Droid's own reason on the app's page when there is one.</summary>
    public sealed record StoreWarning(string Text, string Reason = null);

    public enum StoreStage
    {
        /// <summary>Asking Aesop Fenestra what it can do.</summary>
        Asking,
        NoEngine,
        TooOld,

        /// <summary>Too old, and picked with "Use one I have...": updating Roda's own would change nothing.</summary>
        PickedTooOld,

        /// <summary>F-Droid's list has never been fetched.</summary>
        NoList,
        Ready,
    }

    /// <summary>What "Get apps" shows.</summary>
    public sealed record StoreState
    {
        public StoreStage Stage { get; init; }
        public string Words { get; init; } = "";
        public IReadOnlyList<StoreApp> Apps { get; init; } = Array.Empty<StoreApp>();

        /// <summary>How many apps match in all; more than Apps holds when there is a "Show more".</summary>
        public int Total { get; init; }

        /// <summary>When F-Droid made the list; null when that is not known.</summary>
        public DateTime? ListMade { get; init; }

        /// <summary>Roda has not fetched a newer list for a day or more.</summary>
        public bool ListIsOld { get; init; }

        /// <summary>The search or the look at the engine that runs now; null when none does.</summary>
        public StoreJob Reading { get; init; }

        /// <summary>The fetch of the apps' pictures that runs now; null when none does.</summary>
        public StoreJob Pictures { get; init; }

        /// <summary>Why the last search failed; null otherwise.</summary>
        public string Problem { get; init; }

        /// <summary>Why the last fetch of the list failed; null otherwise.</summary>
        public string ListProblem { get; init; }

        /// <summary>The app whose own page is shown; null = the apps.</summary>
        public StoreApp Page { get; init; }
        public StoreJob ReadingPage { get; init; }
    }

    /// <summary>InstallSilent: an install that has said nothing for half an hour, so Stop is there (it ends the job only when pressed).</summary>
    public enum StoreStep { Starting, Searching, Details, Pictures, Waiting, WaitingUntilClosed, Download, Check, Store, Install, InstallSilent }

    /// <summary>Something that takes time, so the page can say what it is and how long it has run.</summary>
    public sealed record StoreJob
    {
        /// <summary>Null for F-Droid's list.</summary>
        public string Package { get; init; }
        public string Name { get; init; }
        public StoreStep Step { get; init; }
        public long Done { get; init; }

        /// <summary>0 = not known.</summary>
        public long Total { get; init; }
        public DateTime Started { get; init; } = DateTime.UtcNow;

        /// <summary>When something last came from it.</summary>
        public DateTime Heard { get; init; } = DateTime.UtcNow;

        /// <summary>An update Roda began without a press (4233A).</summary>
        public bool ByItself { get; init; }
    }

    /// <summary>A look for newer versions: none now, in the list on this PC, or in a newer list from F-Droid.</summary>
    public enum StoreLook { None, OnThisPC, Fetch }

    public enum StoreButton { Get, Update, Open, Stop, None }

    /// <summary>The rules behind "Get apps" (2669A, 4230A-4235A). Pure (the tests use it).</summary>
    public static class StoreRules
    {
        /// <param name="picked">The engine is one picked with "Use one I have...".</param>
        /// <param name="folder">The Android folder is there; without it nothing has been fetched.</param>
        /// <param name="code">Aesop Fenestra's word for why a search failed, or null.</param>
        public static StoreStage Stage(bool engine, bool canGet, bool picked, bool folder, string code) =>
            !engine ? StoreStage.NoEngine :
            !canGet ? picked ? StoreStage.PickedTooOld : StoreStage.TooOld :
            !folder || code == "no_index" ? StoreStage.NoList : StoreStage.Ready;

        /// <summary>What Roda does when it could look for newer versions, once an hour (4233A). Never before the first press on
        /// "Get the list". The list on this PC is read once after a start, also without the tick, since a restarted Roda does
        /// not know what the last one found.</summary>
        /// <param name="asked">"Check now" was pressed.</param>
        public static StoreLook Look(bool asked, bool byItself, DateTime? fetchedAt, bool looked, DateTime now) =>
            fetchedAt == null ? StoreLook.None :
            asked || (byItself && UpdateRules.LookIsDue(true, fetchedAt, now)) ? StoreLook.Fetch :
            looked ? StoreLook.None : StoreLook.OnThisPC;

        /// <summary>The one button beside an app; None = nothing can be done with it now.</summary>
        public static StoreButton Button(StoreApp app, StoreJob job) =>
            job != null ? job.Step == StoreStep.Install ? StoreButton.None : StoreButton.Stop :
            app.Update && app.Runs ? StoreButton.Update :
            app.Installed ? StoreButton.Open :
            app.Runs ? StoreButton.Get : StoreButton.None;

        /// <summary>The small line under an app's name: the size of what Get fetches, both versions of an update, or that
        /// it is here.</summary>
        public static string Standing(StoreApp app)
        {
            string size = app.Size >= 0 ? AndroidDrawer.Bytes(app.Size) : "";
            if (!app.Installed) return size;
            return app.Update ? $"{app.InstalledVersion} \u2192 {app.Version} \u00B7 {size}" : "Installed";
        }

        /// <summary>What to know before getting an app: on its row and on its page (4234A, 4235A).</summary>
        public static IReadOnlyList<StoreWarning> Warnings(bool runs, bool mayNotWork, bool google, IEnumerable<StoreWarning> fromFDroid)
        {
            var list = new List<StoreWarning>();
            if (!runs) list.Add(new StoreWarning("Needs another Android than Roda's"));
            else if (mayNotWork) list.Add(new StoreWarning("This app may not work in Roda"));
            if (google) list.Add(new StoreWarning("May need Google's services, which Roda does not have"));
            list.AddRange(fromFDroid);
            return list;
        }

        /// <summary>What a job is doing and for how long, also when its size is not known.</summary>
        public static string JobText(StoreJob job, DateTime utcNow)
        {
            TimeSpan t = utcNow - job.Started;
            string elapsed = $"{(int)t.TotalMinutes}:{t.Seconds:00}";
            switch (job.Step)
            {
                case StoreStep.Searching: return $"Searching... {elapsed}";
                case StoreStep.Details: return $"Reading about the app... {elapsed}";
                case StoreStep.Pictures: return $"Getting the pictures... {elapsed}";
                case StoreStep.Waiting: return $"Waiting for its turn... {elapsed}";
                case StoreStep.WaitingUntilClosed: return $"It is open now. It is updated when you close it. {elapsed}";
                case StoreStep.Install: return $"Installing... {elapsed}";
                case StoreStep.InstallSilent: return $"Installing... Nothing has come for a long time. {elapsed}";
            }
            if (utcNow - job.Heard >= TimeSpan.FromSeconds(20)) return $"Still waiting for an answer... {elapsed}";
            switch (job.Step)
            {
                case StoreStep.Check: return $"Checking what came... {elapsed}";
                case StoreStep.Store: return $"Putting the list in place... {elapsed}";
                case StoreStep.Download when job.Total > 0: return $"Getting {Percent(job)} % of {AndroidDrawer.Bytes(job.Total)} · {elapsed}";
                case StoreStep.Download: return $"Getting {AndroidDrawer.Bytes(job.Done)} · {elapsed}";
                default: return $"Starting... {elapsed}";
            }
        }

        public static int Percent(StoreJob job) => (int)Math.Clamp(100 * job.Done / job.Total, 0, 100);

        /// <summary>Why something failed, from Aesop Fenestra's word for it; its own message when the word says nothing here.</summary>
        public static string Problem(string code, string message) => code switch
        {
            "offline" => "No connection.",
            "server" or "gone" or "truncated" => "F-Droid did not answer as it should. Try again later.",
            "index_signature" or "index_rollback" or "index_format" or "hash_mismatch" or "apk_mismatch" =>
                "What came was not what F-Droid put its signature on, so Roda did not use it.",
            "index_stale" => "F-Droid's own list is too old to be trusted. Try again later.",
            "signer_mismatch" => "It is signed by someone else than the installed app. Remove the old one first if you trust it.",
            "not_found" => "F-Droid does not have this app any more.",
            "incompatible" => "This app does not run in Roda.",
            "downgrade" => "The installed version is newer than F-Droid's.",
            "no_launcher" => "This app has nothing to open, so Roda cannot use it.",
            "busy" => "The Android apps are being changed by another program. Try again in a moment.",
            "disk" => "There is no room on the disk, or it cannot be written to.",
            _ => message,
        };

        /// <summary>F-Droid's warning about an app in plain words (4235A); <paramref name="name"/> is F-Droid's own name for one
        /// that is new here.</summary>
        public static string Warning(string id, string name) => id switch
        {
            "Ads" => "Shows advertising",
            "Tracking" => "Reports what you do to others",
            "NonFreeNet" => "Uses a service on the internet that is not open source",
            "NonFreeAdd" => "Suggests other apps that are not open source",
            "NonFreeDep" => "Needs other apps that are not open source",
            "NonFreeAssets" => "Has pictures or sounds that are not free to use",
            "UpstreamNonFree" => "The maker's own version has parts that are not open source",
            "KnownVuln" => "Has a known security hole",
            "DisabledAlgorithm" => "Is signed in an old way that is not safe",
            "NoSourceSince" => "Its source code is not published any more",
            "NSFW" => "Has content that is not for everyone",
            "TetheredNet" => "Is tied to one service on the internet",
            _ => string.IsNullOrWhiteSpace(name) ? "F-Droid warns about this app" : name,
        };
    }

    /// <summary>Where Roda registers its Android room. Null = no Android room (RodaPE, or not set up by Roda).</summary>
    public static class AndroidRooms
    {
        private static IAndroidRoom _current;

        public static IAndroidRoom Current
        {
            get => _current;
            set { _current = value; CurrentChanged?.Invoke(null, EventArgs.Empty); }
        }

        public static event EventHandler CurrentChanged;
    }

    /// <summary>The program panel's rooms (2662A), and the Phone room next to them (2740A).</summary>
    public static class PanelRooms
    {
        public const string Programs = "Programs";
        public const string Android = "Android";
        public const string Phone = "Phone";

        /// <summary>The rooms to show as tabs, in this order: none when Programs is the only one (no tab row).</summary>
        public static IReadOnlyList<string> Tabs(bool androidRoom, bool phoneRoom = false)
        {
            var tabs = new List<string> { Programs };
            if (androidRoom) tabs.Add(Android);
            if (phoneRoom) tabs.Add(Phone);
            return tabs.Count > 1 ? tabs : (IReadOnlyList<string>)Array.Empty<string>();
        }

        /// <summary>The room to open: the one remembered, when it is still there; else Programs.</summary>
        public static string Pick(string remembered, bool androidRoom, bool phoneRoom = false) =>
            remembered == Android && androidRoom ? Android :
            remembered == Phone && phoneRoom ? Phone : Programs;
    }

    /// <summary>When an Android app is docked in the program panel (2664C, 4240A-4244A). Pure (the tests use it).</summary>
    public static class AndroidDocking
    {
        /// <summary>The engine's Back bar under every app window, in DIP (GUI_NAV_BAR_HEIGHT).</summary>
        public const double BackBarDip = 40;

        /// <summary>The app window's shape, height over width: the size's display (420 by 760, 480 by 900, 800 by 1280) and
        /// the Back bar under it.</summary>
        public static double Aspect(AndroidTileSize size) => size switch
        {
            AndroidTileSize.LargePhone => (900 + BackBarDip) / 480,
            AndroidTileSize.Tablet => (1280 + BackBarDip) / 800,
            _ => (760 + BackBarDip) / 420,
        };

        /// <summary>4242A: by its size, a Tablet opens in a window of its own unless docked from its menu; what the menu chose stays.</summary>
        public static bool Docks(AndroidTileSize size, AndroidPlace place) => place switch
        {
            AndroidPlace.Docked => true,
            AndroidPlace.OwnWindow => false,
            _ => size != AndroidTileSize.Tablet,
        };

        /// <summary>What a press on an app does. An app that runs in a window of its own is only brought forward, also when
        /// it would dock now: one copy of an app at a time (they share one data folder).</summary>
        /// <param name="docks">The app opens docked now: <see cref="Docks"/>, and the engine can.</param>
        public static AndroidOpen Open(bool running, bool runningDocked, bool docks) =>
            running ? runningDocked ? AndroidOpen.ShowDocked : AndroidOpen.BringForward
            : docks ? AndroidOpen.Dock : AndroidOpen.OwnWindow;

        /// <summary>4243A: the app takes the whole room, with a thin line above it, while the Android room shows and an app is
        /// docked. "All apps" (<paramref name="listWanted"/>), an app's page or "Get apps" show the list instead; the app
        /// keeps running.</summary>
        public static bool Shows(string room, bool docked, bool listWanted) => room == PanelRooms.Android && docked && !listWanted;

        /// <summary>4240A: the panel is as wide as the app at the room's height while the app shows; else <paramref name="narrow"/>.</summary>
        public static double PanelWidth(bool shows, double narrow, double docked) => shows ? docked : narrow;
    }

    /// <summary>The Android room's drawer rules, as Android's own app drawer. Pure (the tests use it).</summary>
    public static class AndroidDrawer
    {
        /// <summary>Icon size and cell width in DIP: four columns in the 260 DIP panel (1819A, 2665A).</summary>
        public const double IconDip = 44;
        public const double CellDip = 59;

        /// <summary>The columns that fit the width, at least one.</summary>
        public static int Columns(double widthDip) => Math.Max(1, (int)Math.Floor(widthDip / CellDip));

        /// <summary>The apps whose name or package holds the search words, A to Z by name (as Android's drawer).</summary>
        public static List<AndroidTile> Filter(IEnumerable<AndroidTile> apps, string search)
        {
            string s = (search ?? "").Trim();
            IEnumerable<AndroidTile> list = apps ?? Enumerable.Empty<AndroidTile>();
            if (s.Length > 0)
            {
                CompareInfo ci = CultureInfo.CurrentCulture.CompareInfo;
                list = list.Where(a => ci.IndexOf(a.Name ?? "", s, CompareOptions.IgnoreCase | CompareOptions.IgnoreNonSpace) >= 0 ||
                                       (a.Package ?? "").IndexOf(s, StringComparison.OrdinalIgnoreCase) >= 0);
            }
            return list.OrderBy(a => a.Name ?? a.Package, StringComparer.CurrentCultureIgnoreCase).ThenBy(a => a.Package, StringComparer.Ordinal).ToList();
        }

        /// <summary>The letter in the circle when an app has no icon (yet).</summary>
        public static string Letter(AndroidTile app) => Letter(app?.Name ?? app?.Package);

        public static string Letter(string name)
        {
            string n = (name ?? "").Trim();
            return n.Length == 0 ? "?" : char.ToUpper(n[0], CultureInfo.CurrentCulture).ToString();
        }

        /// <summary>"12.3 MB", "456 kB", "789 bytes"; "unknown" for -1.</summary>
        public static string Bytes(long n)
        {
            if (n < 0) return "unknown";
            if (n < 1024) return n + " bytes";
            if (n < 1024 * 1024) return Math.Round(n / 1024.0).ToString(CultureInfo.CurrentCulture) + " kB";
            if (n < 1024L * 1024 * 1024) return Math.Round(n / 1048576.0, 1).ToString(CultureInfo.CurrentCulture) + " MB";
            return Math.Round(n / 1073741824.0, 2).ToString(CultureInfo.CurrentCulture) + " GB";
        }

        public static string SizeName(AndroidTileSize size) => size switch
        {
            AndroidTileSize.LargePhone => "Large phone",
            AndroidTileSize.Tablet => "Tablet",
            _ => "Phone",
        };

        /// <summary>The Android app files among dropped files: APKs, and split APKs (.apks, .apkm, .xapk), which the
        /// room names and says it cannot add yet.</summary>
        public static List<string> Apks(IEnumerable<string> files) =>
            (files ?? Enumerable.Empty<string>()).Where(f => f != null && AppFileExtensions.Any(x => f.EndsWith(x, StringComparison.OrdinalIgnoreCase))).ToList();

        private static readonly string[] AppFileExtensions = { ".apk", ".apks", ".apkm", ".xapk" };
    }
}
