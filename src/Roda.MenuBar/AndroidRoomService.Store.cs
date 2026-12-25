// Roda addition (23 Dec 2026, 2669A, 4230A-4235A, ROADMAP 3ad). Licensed under the Apache License 2.0, like the rest of this tree.
// "Get apps from F-Droid": Roda's side of Aesop Fenestra's "fdroid" commands (item 9 of the contract in
// docs/android-room-handover.md). Aesop Fenestra fetches, checks and installs; Roda asks it and shows the answers, and
// fetches nothing from F-Droid itself, not even the pictures. Every call runs off the UI thread. The work lives here and
// not in the panel, so it goes on when the panel closes.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Common.Updates;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    public sealed partial class AndroidRoomService
    {
        private const int StoreRows = 50;
        private const int PicturesAtATime = 10;   // the pictures of one run come all at once, so the first rows get theirs early

        // Aesop Fenestra answers "busy" to a second refresh, get or images, so these take turns
        private readonly SemaphoreSlim _oneRun = new SemaphoreSlim(1, 1);

        private StoreState _store;
        private int _storeRows;
        private bool _storeNeedsNewer;
        private List<StoreJob> _jobs = new List<StoreJob>();
        private readonly Dictionary<string, CancellationTokenSource> _stops = new Dictionary<string, CancellationTokenSource>(StringComparer.Ordinal);
        private readonly HashSet<string> _noPicture = new HashSet<string>(StringComparer.Ordinal);

        private List<StoreApp> _updates = new List<StoreApp>();
        private string _updatesProblem;
        private bool _looked;

        // the newest question of each kind; an answer to an older one is dropped
        private CancellationTokenSource _asked, _askedPage, _askedPictures;

        public event EventHandler StoreChanged;

        public StoreState Store { get { lock (_gate) return _store; } }
        public IReadOnlyList<StoreJob> StoreJobs { get { lock (_gate) return _jobs.ToList(); } }
        public bool StoreNeedsNewer { get { lock (_gate) return _storeNeedsNewer; } }

        private string Locale => _settings.Language.Replace('_', '-');

        private void StoreHasChanged()
        {
            StoreChanged?.Invoke(this, EventArgs.Empty);
            Roda.MenuBar.Spokes.SpokeManager.Instance.AppsReady = UpdatesReady.Count;
        }

        // ---- The page ----

        public void OpenStore(string words)
        {
            lock (_gate)
            {
                if (_store == null) _storeRows = StoreRows;
                _store = (_store ?? new StoreState()) with { Words = words ?? "", Reading = new StoreJob() };
            }
            StoreHasChanged();
            Task.Run(() =>
            {
                AesopFenestra engine = Engine();
                bool canGet = engine != null && engine.Can(AesopFenestraFeature.FDroid);
                bool picked = engine != null && string.Equals(engine.Exe, _settings.AesopFenestraPath, StringComparison.OrdinalIgnoreCase);
                StoreStage stage = StoreRules.Stage(engine != null, canGet, picked, Directory.Exists(RodaDrive.Android), null);
                lock (_gate)
                {
                    _storeNeedsNewer = engine != null && !canGet;
                    if (_store == null) return;
                    if (stage != StoreStage.Ready) _store = new StoreState { Stage = stage, Words = _store.Words };
                }
                if (stage == StoreStage.Ready) ReadStore();
                else StoreHasChanged();
            });
        }

        public void CloseStore()
        {
            lock (_gate)
            {
                _store = null;
                _asked?.Cancel();
                _askedPage?.Cancel();
                _askedPictures?.Cancel();
            }
            StoreHasChanged();
        }

        public void SearchStore(string words)
        {
            lock (_gate)
            {
                if (_store == null) return;
                _store = _store with { Words = words ?? "" };
                _storeRows = StoreRows;
                if (_store.Stage != StoreStage.Ready) return;   // read once the list is there
            }
            ReadStore();
        }

        public void MoreInStore()
        {
            lock (_gate) _storeRows += StoreRows;
            ReadStore();
        }

        /// <summary>Reads the list for the page's words, from the list on this PC.</summary>
        private void ReadStore()
        {
            var mine = new CancellationTokenSource();
            string words;
            int rows;
            lock (_gate)
            {
                if (_store == null) return;
                _asked?.Cancel();
                _asked = mine;
                words = _store.Words;
                rows = _storeRows;
                _store = _store with { Reading = new StoreJob { Step = StoreStep.Searching } };
            }
            StoreHasChanged();
            Task.Run(() =>
            {
                FDroidResult r = RunFDroid(e => e.RunFDroid(AesopFenestraArgs.FDroidSearch(words, Locale, rows), stop: mine.Token));
                FDroidList list = r.Ok ? FDroidOutput.List(r.Answer) : null;
                List<StoreApp> apps = list?.Apps.Select(ToStore).ToList();
                bool old = list != null && (list.Stale || UpdateRules.LookIsDue(true, _settings.AndroidListFetchedAt, DateTime.Now));
                lock (_gate)
                {
                    if (_asked != mine || _store == null) return;
                    StoreStage stage = StoreRules.Stage(true, true, false, true, r.Code);
                    _store = apps == null
                        ? _store with { Stage = stage, Reading = null, Problem = stage == StoreStage.Ready ? ProblemOf(r) : null }
                        : _store with { Stage = stage, Reading = null, Problem = null, Apps = apps.Select(Installed).ToList(), Total = list.Total, ListMade = list.Made, ListIsOld = old };
                }
                StoreHasChanged();
                FetchPictures();
            });
        }

        public void ShowInStore(StoreApp app)
        {
            var mine = new CancellationTokenSource();
            lock (_gate)
            {
                if (_store == null) return;
                _askedPage?.Cancel();
                _askedPage = mine;
                _store = _store with { Page = app, ReadingPage = app == null ? null : new StoreJob { Step = StoreStep.Details } };
            }
            StoreHasChanged();
            if (app == null) return;
            Task.Run(() =>
            {
                FDroidResult r = RunFDroid(e => e.RunFDroid(AesopFenestraArgs.FDroidInfo(app.Package, Locale), stop: mine.Token));
                StoreApp page = r.Ok && FDroidOutput.App(r.Answer) is FDroidApp info ? ToStore(info) : null;
                lock (_gate)
                {
                    if (_askedPage != mine || _store?.Page == null) return;
                    _store = _store with
                    {
                        ReadingPage = null,
                        Page = page != null ? Installed(page) with { Icon = page.Icon ?? _store.Page.Icon, Problem = _store.Page.Problem } : _store.Page with { Problem = ProblemOf(r) },
                    };
                }
                StoreHasChanged();
            });
        }

        /// <summary>The pictures Aesop Fenestra has not fetched yet, some at a time. A Get or a newer list goes first.</summary>
        private void FetchPictures()
        {
            var mine = new CancellationTokenSource();
            List<string> missing;
            lock (_gate)
            {
                if (_store == null) return;
                _askedPictures?.Cancel();
                _askedPictures = mine;
                missing = _store.Apps.Where(a => a.Icon == null && !_noPicture.Contains(a.Package)).Select(a => a.Package).ToList();
                if (missing.Count == 0) return;
                _store = _store with { Pictures = new StoreJob { Step = StoreStep.Pictures } };
            }
            StoreHasChanged();
            Task.Run(async () =>
            {
                try
                {
                    foreach (string[] some in missing.Chunk(PicturesAtATime))
                    {
                        FDroidResult r;
                        await _oneRun.WaitAsync(mine.Token);
                        try { r = RunFDroid(e => e.RunFDroid(AesopFenestraArgs.FDroidImages(some, Locale), stop: mine.Token)); }
                        finally { _oneRun.Release(); }
                        if (!r.Ok)
                        {
                            if (r.Code != FDroidResult.Stopped) ShellLogger.Warning("Android room: the pictures did not come: " + r.Message);
                            break;
                        }
                        Dictionary<string, string> files = FDroidOutput.Pictures(r.Answer);
                        HashSet<string> again = FDroidOutput.PicturesToTryAgain(r.Answer);
                        foreach (string package in some)
                        {
                            object picture = files.TryGetValue(package, out string file) ? LoadIcon(file) : null;
                            lock (_gate)
                            {
                                if (picture != null) ChangeStoreApps(a => a.Package == package, a => a with { Icon = picture });
                                else if (!again.Contains(package)) _noPicture.Add(package);
                            }
                        }
                        StoreHasChanged();
                        if (again.Count > 0)
                        {
                            ShellLogger.Warning("Android room: " + again.Count + " pictures did not come; the next read of the list asks again");
                            break;   // the line or F-Droid is down: more chunks would only wait for their time-out one by one
                        }
                    }
                }
                catch (OperationCanceledException) { }
                lock (_gate)
                {
                    if (_askedPictures != mine || _store == null) return;
                    _store = _store with { Pictures = null };
                }
                StoreHasChanged();
            });
        }

        // ---- Fetching ----

        public void FetchStoreList()
        {
            if (EnsureAndroidFolder()) _ = FetchListAsync();
        }

        private async Task FetchListAsync()
        {
            using CancellationTokenSource stop = Begin(null, null);
            if (stop == null) return;
            FDroidResult r = await InTurnAsync(null, stop.Token, e => FetchList(e, null, stop.Token));
            lock (_gate)
            {
                _updatesProblem = ProblemOf(r);
                if (_store != null) _store = _store with { ListProblem = _updatesProblem };
            }
            End(null);
            if (!r.Ok) return;
            ReadStore();
            await ReadUpdatesAsync();
        }

        private FDroidResult FetchList(AesopFenestra engine, string forPackage, CancellationToken stop)
        {
            FDroidResult r = engine.RunFDroid(AesopFenestraArgs.FDroidRefresh(), p => Report(forPackage, p), stop);
            if (r.Ok) _settings.AndroidListFetchedAt = DateTime.Now;
            return r;
        }

        public void Get(StoreApp app) => _ = GetAsync(app, byItself: false);

        private async Task GetAsync(StoreApp app, bool byItself)
        {
            using CancellationTokenSource stop = Begin(app.Package, app.Name, byItself);
            if (stop == null) return;
            FDroidResult r = await InTurnAsync(app.Package, stop.Token, e =>
            {
                FDroidResult got = e.RunFDroid(AesopFenestraArgs.FDroidGet(app.Package), p => Report(app.Package, p), stop.Token);
                if (got.Code is "index_stale" or "gone")   // Aesop Fenestra does not refresh: a list too old to fetch from, or one that names a file F-Droid no longer has, gets a newer list first, then the app
                {
                    FDroidResult list = FetchList(e, app.Package, stop.Token);
                    got = list.Ok ? e.RunFDroid(AesopFenestraArgs.FDroidGet(app.Package), p => Report(app.Package, p), stop.Token) : list;
                }
                if (got.Ok)
                {
                    foreach (string end in new[] { ".png", ".ico" })
                        try { File.Delete(Path.Combine(IconFolder, app.Package + end)); } catch { }   // the new version may have a new picture
                    AddShortcut(e, app.Package);
                }
                return got;
            });
            if (!r.Ok && r.Code != FDroidResult.Stopped) ShellLogger.Warning($"Android room: getting {app.Package}: {r.Code}: {r.Message}");
            lock (_gate)
            {
                bool later = byItself && r.Code == "offline";
                if (later) _looked = false;   // tried again within the hour
                ChangeStoreApps(a => a.Package == app.Package, a => r.Ok
                    ? a with { Installed = true, InstalledVersion = FDroidOutput.App(r.Answer)?.VersionName ?? a.Version, Problem = null }
                    : a with { Problem = later ? null : ProblemOf(r) });
            }
            End(app.Package);
            if (r.Ok) Refresh();
            FetchPictures();   // the Get went before them
        }

        public void Stop(StoreJob job) => StopJobOf(job.Package);

        /// <summary>Ends the app's own job, one that waits for it to close as well.</summary>
        private void StopJobOf(string package)
        {
            lock (_gate) if (_stops.TryGetValue(package ?? "", out CancellationTokenSource stop)) stop.Cancel();
        }

        /// <summary>A new job, with what stops it; null when the same one runs already.</summary>
        private CancellationTokenSource Begin(string package, string name, bool byItself = false)
        {
            var stop = new CancellationTokenSource();
            lock (_gate)
            {
                if (!_stops.TryAdd(package ?? "", stop)) return null;
                _jobs.Add(new StoreJob { Package = package, Name = name, Step = StoreStep.Waiting, ByItself = byItself });
                if (package == null && _store != null) _store = _store with { ListProblem = null };
                ChangeStoreApps(a => a.Package == package, a => a with { Problem = null });
            }
            StoreHasChanged();
            return stop;
        }

        private void End(string package)
        {
            lock (_gate)
            {
                _stops.Remove(package ?? "");
                _jobs.RemoveAll(j => j.Package == package);
            }
            StoreHasChanged();
        }

        private void Report(string package, FDroidProgress p) => Report(package, p.Done, p.Total, p.Step switch
        {
            "download" => StoreStep.Download,
            "check" => StoreStep.Check,
            "store" => StoreStep.Store,
            "install" => StoreStep.Install,
            _ => StoreStep.Starting,
        });

        private void Report(string package, long done, long total, StoreStep step)
        {
            lock (_gate)
            {
                int i = _jobs.FindIndex(j => j.Package == package);
                if (i < 0) return;
                bool same = _jobs[i].Step == step;
                _jobs[i] = _jobs[i] with { Step = step, Done = done, Total = total, Heard = DateTime.UtcNow };
                if (same) return;
                if (step == StoreStep.Install) _ = WhenInstallIsSilentAsync(package);
            }
            StoreHasChanged();
        }

        /// <summary>An install cannot be stopped, but one that says nothing for half an hour may have hung, and every later
        /// app waits behind it: its job then gets the step that has Stop. Aesop Fenestra's run ends it only when Stop is pressed.</summary>
        private async Task WhenInstallIsSilentAsync(string package)
        {
            TimeSpan silence = TimeSpan.FromMilliseconds(AesopFenestra.InstallSilentMs);
            while (true)
            {
                TimeSpan left;
                lock (_gate)
                {
                    StoreJob job = _jobs.Find(j => j.Package == package);
                    if (job == null || job.Step != StoreStep.Install) return;
                    left = job.Heard + silence - DateTime.UtcNow;
                    if (left <= TimeSpan.Zero)
                    {
                        _jobs[_jobs.IndexOf(job)] = job with { Step = StoreStep.InstallSilent };
                        break;
                    }
                }
                await Task.Delay(left);
            }
            StoreHasChanged();
        }

        /// <summary>Runs one job when it is its turn, and an app's only while the app is closed (4233A): Aesop Fenestra changes
        /// the app where it lies.</summary>
        private async Task<FDroidResult> InTurnAsync(string package, CancellationToken stop, Func<AesopFenestra, FDroidResult> run)
        {
            lock (_gate) _askedPictures?.Cancel();
            try
            {
                while (true)
                {
                    await UntilClosedAsync(package, stop);
                    Report(package, 0, 0, StoreStep.Waiting);
                    await _oneRun.WaitAsync(stop);
                    try
                    {
                        using (Process opened = await Task.Run(() => RunningApp(package)))
                            if (opened != null) continue;
                        Report(package, 0, 0, StoreStep.Starting);
                        return await Task.Run(() => RunFDroid(run));
                    }
                    finally { _oneRun.Release(); }
                }
            }
            catch (OperationCanceledException) { return new FDroidResult { Code = FDroidResult.Stopped }; }
            catch (Exception ex) { return new FDroidResult { Message = ex.Message }; }
        }

        private async Task UntilClosedAsync(string package, CancellationToken stop)
        {
            while (await Task.Run(() => RunningApp(package)) is Process app)
                using (app)
                {
                    Report(package, 0, 0, StoreStep.WaitingUntilClosed);
                    await app.WaitForExitAsync(stop);
                }
        }

        /// <summary>The Aesop Fenestra that runs the app, by its command line: its window may not be there yet.</summary>
        private static Process RunningApp(string package)
        {
            Process found = null;
            if (package == null) return null;
            foreach (Process p in AesopFenestraProcesses())
            {
                if (found == null && AesopFenestraArgs.Launches(Remote.CommandLineOf(p.Id), package)) found = p;
                else p.Dispose();
            }
            return found;
        }

        private bool IsBeingChanged(string package)
        {
            lock (_gate) return _jobs.Any(j => j.Package == package && j.Step != StoreStep.Waiting && j.Step != StoreStep.WaitingUntilClosed);
        }

        private FDroidResult RunFDroid(Func<AesopFenestra, FDroidResult> run) =>
            Engine() is AesopFenestra engine ? run(engine) : new FDroidResult { Message = L("Android apps are not set up yet. \"Add app...\" offers to set them up.") };

        // ---- Updates (4233A) ----

        public IReadOnlyList<StoreApp> AppUpdates { get { lock (_gate) return _updates.Where(a => a.Update).ToList(); } }

        /// <summary>The updates that are not under way: what waits for a press.</summary>
        public IReadOnlyList<StoreApp> UpdatesReady
        {
            get { lock (_gate) return _updates.Where(a => a.Update && _jobs.All(j => j.Package != a.Package)).ToList(); }
        }

        /// <summary>Why the last look for newer versions failed; null otherwise.</summary>
        public string UpdatesProblem { get { lock (_gate) return _updatesProblem; } }

        public bool UpdatesByItself
        {
            get => _settings.AndroidUpdatesByItself;
            set
            {
                _settings.AndroidUpdatesByItself = value;
                if (value)
                {
                    lock (_gate) _looked = false;
                    LookForUpdates(asked: false);
                }
                else
                {
                    foreach (StoreJob job in StoreJobs.Where(j => j.ByItself)) Stop(job);
                }
            }
        }

        /// <summary>Once an hour from Roda's own look for updates, and from "Check now" (<paramref name="asked"/>). Returns at
        /// once.</summary>
        public void LookForUpdates(bool asked)
        {
            StoreLook look;
            lock (_gate)
            {
                if (!HasApps || _storeNeedsNewer) return;
                look = StoreRules.Look(asked, UpdatesByItself, _settings.AndroidListFetchedAt, _looked, DateTime.Now);
                _looked |= look != StoreLook.None;
            }
            if (look == StoreLook.Fetch) _ = FetchListAsync();
            else if (look == StoreLook.OnThisPC) _ = ReadUpdatesAsync();
        }

        /// <summary>Reads what has a newer version from the list on this PC, and with the tick on gets it. An app whose
        /// signature is another than F-Droid's is not among them (item 7 of the contract).</summary>
        private async Task ReadUpdatesAsync()
        {
            FDroidResult r = await Task.Run(() => RunFDroid(e => e.RunFDroid(AesopFenestraArgs.FDroidUpdates(Locale))));
            lock (_gate)
            {
                _updatesProblem = ProblemOf(r);
                if (r.Ok) _updates = FDroidOutput.Updates(r.Answer).Select(a => Installed(ToStore(a) with { Newer = true })).ToList();
            }
            StoreHasChanged();
            if (!UpdatesByItself) return;
            foreach (StoreApp app in AppUpdates) _ = GetAsync(app, byItself: true);
        }

        /// <summary>"Update all": ends when every app is done, or waits for its user to close it.</summary>
        public async Task UpdateAllAsync()
        {
            foreach (StoreApp app in UpdatesReady) Get(app);
            while (StoreJobs.Any(j => j.Package != null && j.Step != StoreStep.WaitingUntilClosed)) await Task.Delay(500);
        }

        // ---- The engine ----

        public void ShowEnginePart() => Roda.MenuBar.Spokes.SpokeManager.ShowPage?.Invoke("aesopfenestra");

        public void UseRodasEngine() => _settings.AesopFenestraPath = "";

        // ---- From Aesop Fenestra's words to the page's ----

        /// <summary>Changes apps among the updates, and on the page: in the list and on the app's own. Call it under the
        /// lock.</summary>
        private void ChangeStoreApps(Func<StoreApp, bool> which, Func<StoreApp, StoreApp> change)
        {
            _updates = _updates.Select(a => which(a) ? change(a) : a).ToList();
            if (_store == null) return;
            _store = _store with
            {
                Apps = _store.Apps.Select(a => which(a) ? change(a) : a).ToList(),
                Page = _store.Page != null && which(_store.Page) ? change(_store.Page) : _store.Page,
            };
        }

        /// <summary>The app as it stands against what is on this PC now. Call it under the lock.</summary>
        private StoreApp Installed(StoreApp app)
        {
            AndroidTile here = _apps.FirstOrDefault(t => t.Package == app.Package);
            return app with { Installed = here != null, InstalledVersion = here?.Version };
        }

        private static StoreApp ToStore(FDroidApp a) => new StoreApp
        {
            Package = a.Package,
            Name = a.DisplayName,
            Summary = a.Summary,
            Version = a.VersionName,
            Size = a.DownloadSize,
            Icon = LoadIcon(a.Icon),
            Newer = a.Update,
            Runs = a.Blocks.Count == 0,
            Warnings = StoreRules.Warnings(a.Blocks.Count == 0, a.Warnings.Count > 0, a.GoogleServices == "possible",
                a.AntiFeatures.Select(w => new StoreWarning(StoreRules.Warning(w.Id, w.Name), w.Reason))),
            Licence = a.License,
            Description = a.Description,
        };

        private static string ProblemOf(FDroidResult r) =>
            r.Ok || r.Code == FDroidResult.Stopped ? null : StoreRules.Problem(r.Code, r.Message);
    }
}
#endif
