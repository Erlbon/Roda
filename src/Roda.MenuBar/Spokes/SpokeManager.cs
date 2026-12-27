// Roda addition (10 Dec 2026, Spoke Manager first slice: 2620C 2621A 2623B 2624A 2626A 2629A 2630A 2670A 2671A 2672C).
// Licensed under the Apache License 2.0, like the rest of this tree. The Spoke Manager behind Settings' Spokes page and
// the Updates page: the list of parts (spokes.json), what each row says, the one check, Add, Update and Remove.
//
// Card 411 stands: nothing here runs by itself. A check runs only from "Check for updates"; Add and Update download only
// after a question that shows the size. Every file comes from a GitHub release and is checked against that release's
// SHA256SUMS and GitHub's own fingerprint before it is unpacked (ReleaseFetch, 2623B 2627A).
//
// Desktop build only for changes: in RodaPE the page shows what is on the stick, read-only (2629A).
//
// Second slice (11 Dec 2026: 2625B 2627A 2628A 2673A 2674A 2675A 2677A): a Spoke's registry record (SpokeRecords), the
// uninstaller's list of what the manager put outside Roda's folder, the signature check for parts with a "signer"
// (PartSignature), and Roda's Aesop Fenestra as a part.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Common.Spokes;
using Roda.Common.Updates;
using Roda.Machines;

namespace Roda.MenuBar.Spokes
{
    public sealed class SpokeManager
    {
        public static SpokeManager Instance { get; } = new SpokeManager();

        /// <summary>Opens Settings' Spokes page at a part (2671A: "Get Roda's QEMU..."; later "Get it...", 2628A). Set by
        /// Roda's settings service.</summary>
        public static Action<string> ShowPage { get; set; }

        /// <summary>As <see cref="ShowPage"/>, and starts the part's Add there ("Get Spoke-Quadrum..."). Set beside it.</summary>
        public static Action<string> AddPart { get; set; }

        /// <summary>As <see cref="AddPart"/> for several parts, after one question (3954A: both packages of web games).</summary>
        public static Action<string[]> AddParts { get; set; }

        /// <summary>Runs one update check from the Roda menu header card. Set by Roda's settings service.</summary>
        public static Func<Task> CheckForUpdates { get; set; }

        /// <summary>Opens the dedicated Update window from the Roda menu header card. Set by Roda's settings service.</summary>
        public static Action ShowUpdater { get; set; }

        /// <summary>Plain error from the most recent update check, or null when it succeeded.</summary>
        public static string LastUpdateError { get; set; }

        /// <summary>When the last update check succeeded, for display in the Roda menu header card.</summary>
        public static DateTime? LastCheckedAt { get; set; }

        /// <summary>3253A: for a part's program that may be running, the question to ask before Update or Remove (null when
        /// nothing runs), and what stops it. Set by Roda's settings service.</summary>
        public static Func<string, string> RunningQuestion { get; set; }

        public static Func<Task> StopRunning { get; set; }

        /// <summary>Ends a part's program that Roda itself keeps running, right before its files are replaced or removed;
        /// <see cref="Changed"/> follows.</summary>
        public static Action<string> LetGo { get; set; }

        /// <summary>Raised after a check, an Add, an Update or a Remove, with the part's id (null after a check).</summary>
        public event Action<string> Changed;

#if RODAPE
        public static bool ReadOnly => true;
#else
        public static bool ReadOnly => false;
#endif

        private readonly System.Collections.Concurrent.ConcurrentDictionary<string, PartLookup> _lookups =
            new System.Collections.Concurrent.ConcurrentDictionary<string, PartLookup>(StringComparer.Ordinal);
        private readonly SemaphoreSlim _checkLock = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim _downloadSlots = new SemaphoreSlim(3, 3);
        private readonly SemaphoreSlim _commitLock = new SemaphoreSlim(1, 1);
        private readonly SemaphoreSlim _dotNetLock = new SemaphoreSlim(1, 1);

        private SpokeManager()
        {
            Records = new PartRecords(Path.Combine(RodaPaths.DataFolder, "parts-installed.json"));
        }

        /// <summary>The parts: the list built into Roda, or the newer one a check read from Roda's latest release.</summary>
        public IReadOnlyList<PartEntry> Parts { get; private set; } = SpokeList.BuiltInList();

        /// <summary>The newer Roda the last check found (3024A: the Roda menu says so), or null.</summary>
        public Version RodaReady { get; set; }

        /// <summary>How many Android apps have an update that waits for a press (4233A); the Android room sets it.</summary>
        public int AppsReady
        {
            get => _appsReady;
            set
            {
                if (Interlocked.Exchange(ref _appsReady, value) != value) Changed?.Invoke(null);
            }
        }
        private int _appsReady;

        /// <summary>Where the list came from: null for the one built into Roda, else the release's tag.</summary>
        public string ListFrom { get; private set; }

        public PartRecords Records { get; }

        /// <summary>The Spokes' registry records (2625B 2673A): HKCU\Software\Spokes.</summary>
        public ISpokeRegistry Registry { get; set; } = new WindowsSpokeRegistry();

        /// <summary>The signature check for parts with a "signer" (2675A): WinVerifyTrust.</summary>
        public ISignatureCheck Signatures { get; set; } = new WinTrustCheck();

        /// <summary>The uninstaller's list of what the manager added outside Roda's folder (2674A).</summary>
        public static string OutsideListPath => Path.Combine(RodaPaths.DataFolder, SpokeRecords.OutsideFileName);

        /// <summary>True when the last check could not look up one part or more, so it is made again within the hour.</summary>
        public bool LookFailed => Parts.Any(p => LookupOf(p)?.Error != null);

        /// <summary>When the last check ran (this session only).</summary>
        public DateTime? LastLooked { get; private set; }

        /// <summary>The running Roda's version; Roda's settings sets it (RodaUpdater.RunningVersion), else read from Roda.exe.</summary>
        public Version RodaVersion { get; set; } = UpdateRules.ParseVersion(
            Assembly.GetEntryAssembly()?.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion);

        public static string DownloadFolder => Path.Combine(RodaPaths.DataFolder, "Updates");

        public PartPlaces Places => new PartPlaces
        {
            RodaFolder = AppContext.BaseDirectory,
            DriveRoot = RodaDrive.Root,
            SpokesFolder = Roda.Places.RodaFolder.Spokes,
            // where Spokes went before 2771B: looked in, never put in
            ProgramsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
            DataRoot = Path.GetDirectoryName(Roda.Common.Ego.EgoCallerManifest.DefaultDataDirectory),   // the folder above Spoke-Ego's own, where it keeps its vault
        };

        public PartEntry Find(string id) => Parts.FirstOrDefault(p => p.Id == id);

        public string FolderOf(PartEntry e) => e == null ? null : SpokeList.ResolveFolder(e.Folder, Places);

        /// <summary>True when the part goes in the Roda folder, so its first add asks where that is (2773).</summary>
        public bool InRodaFolder(PartEntry e)
        {
            string folder = FolderOf(e);
            return folder != null && Roda.Places.RodaFolderMove.IsInside(folder, Roda.Places.RodaFolder.Root);
        }

        public string DataFolderOf(PartEntry e) => e?.Data == null ? null : SpokeList.ResolveFolder(e.Data, Places, data: true);

        /// <summary>Where a part is (2625B): a Spoke by its registry record first, then by its own folder, then the
        /// starting copy Roda's setup carries.</summary>
        public PartPlace PlaceOf(PartEntry e) => e == null ? new PartPlace()
            : SpokeRecords.OrCarried(e, SpokeRecords.Locate(e, FolderOf(e), Registry, SpokeList.OldSpokeFolder(e.Folder, Places),
                    e.Setup != null ? PartFiles.OwnSetupFolder(e.Setup, e.Check) : null),
                AppContext.BaseDirectory, exe => Version.TryParse(FileVersionInfo.GetVersionInfo(exe).FileVersion, out var v) ? v : new Version());

        public bool IsThere(PartEntry e) => e != null && PlaceOf(e).There;

        public PartLookup LookupOf(PartEntry e) => e != null && _lookups.TryGetValue(e.Id, out var l) ? l : null;

        public PartState StateOf(PartEntry e)
        {
            var place = PlaceOf(e);
            var record = place.Carried != null ? new InstalledPart { Version = place.Carried.ToString(), Tag = "v" + place.Carried } : Records.Get(e?.Id);
            return PartRules.StateOf(e, record, place.There, LookupOf(e), RodaVersion, ReadOnly, place.OwnSetup, place.OwnVersion, place.Carried != null);
        }

        /// <summary>The parts with a newer release ready (2624A), each after the part it cannot work without when that one is not
        /// on this PC (4402A: a Garrio without ffmpeg in it).</summary>
        public IReadOnlyList<PartEntry> UpdatesReady() => Parts.Where(p => StateOf(p).Status == PartStatus.UpdateReady)
            .SelectMany(p => MissingFor(p) is { } needed ? new[] { needed, p } : new[] { p }).Distinct().ToList();

        /// <summary>The part this one cannot work without, when it is not on this PC; else null.</summary>
        public PartEntry MissingFor(PartEntry part) => part.Needs != null && Find(part.Needs) is { } needed && !IsThere(needed) ? needed : null;

        /// <summary>
        /// The one check (2624A), for the parts: reads the list put up with Roda's latest release (when it has one) and
        /// looks up each separate part's release. <paramref name="rodaRelease"/> is the release Roda's own check found
        /// (null when it found none), so Roda's repository is asked once.
        /// </summary>
        public async Task CheckAsync(GitHubRelease rodaRelease, CancellationToken cancel = default)
        {
            if (ReadOnly) return;
            await _checkLock.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                // a Roda newer than the latest release (a try build) keeps its own list: the older one can call a part built in that no longer is
                if (rodaRelease?.Find(SpokeList.FileName) is ReleaseFile listFile && !UpdateRules.IsNewer(rodaRelease.Version, RodaVersion))
                {
                    var (text, error) = await ReleaseFetch.DownloadCheckedTextAsync(rodaRelease, listFile, DownloadFolder, cancel).ConfigureAwait(false);
                    var list = text != null ? SpokeList.Parse(text) : null;
                    if (list != null && list.Count > 0)
                    {
                        Parts = list;
                        ListFrom = rodaRelease.Tag;
                        ShellLogger.Info($"Spokes: using the list of parts from {rodaRelease.Tag} ({list.Count} parts)");
                    }
                    else
                    {
                        ShellLogger.Warning($"Spokes: the list on {rodaRelease.Tag} could not be used ({error ?? "unreadable or a newer format"}); keeping the list built into Roda");
                    }
                }

                var answers = new Dictionary<string, LatestAnswer>(StringComparer.OrdinalIgnoreCase);
                if (rodaRelease != null) answers[rodaRelease.Repository ?? $"{UpdateRules.Owner}/{UpdateRules.Repo}"] = new LatestAnswer { Release = rodaRelease };
                foreach (var part in Parts)
                {
                    cancel.ThrowIfCancellationRequested();
                    var lookup = await LookUpAsync(part, answers, cancel).ConfigureAwait(false);
                    _lookups[part.Id] = PartRules.AfterLook(LookupOf(part), lookup);
                }
                LastLooked = DateTime.Now;
            }
            finally
            {
                _checkLock.Release();
            }
            Changed?.Invoke(null);
        }

        private async Task<PartLookup> LookUpAsync(PartEntry part, Dictionary<string, LatestAnswer> answers, CancellationToken cancel)
        {
            if (part.Packages.Count > 0)
            {
                var listed = ReleaseRules.Listed(part.Repository, part.PinnedVersion, part.Packages);
                return new PartLookup { Release = listed, File = new ReleaseFile { Name = listed.Assets[0].Name, Size = listed.Assets.Sum(a => a.Size) }, Fits = true };
            }
            if (part.IsPinned)
            {
                // 3381C: one fixed file whose SHA-256 is in the list; the project has no release to ask about
                var (pinnedSize, pinnedError) = await ReleaseFetch.SizeAsync(part.Download, cancel).ConfigureAwait(false);
                if (pinnedError != null) return new PartLookup { Error = pinnedError };
                if (pinnedSize == null) return new PartLookup { NoRelease = true };
                var pinned = ReleaseRules.Pinned(part.Repository, part.PinnedVersion, part.Download, part.Sha256, pinnedSize.Value);
                ShellLogger.Info($"Spokes: {part.Id}: {part.PinnedVersion}, fixed file {part.Download}");
                return new PartLookup { Release = pinned, File = pinned.Assets[0], Fits = true };
            }
            if (!answers.TryGetValue(part.Repository, out var answer))
            {
                answer = await ReleaseFetch.LatestAsync(part.Repository, cancel).ConfigureAwait(false);
                answers[part.Repository] = answer;
            }
            if (answer.Error != null) return new PartLookup { Error = answer.Error };
            if (answer.NoRelease || answer.Release == null) return new PartLookup { NoRelease = true };
            var release = answer.Release;
            if (part.Download != null)
            {
                // 3341A: the version from the GitHub tag, the file from the project's own server
                string url = ReleaseRules.DownloadUrl(part.Download, release.Tag);
                if (url == null)
                {
                    ShellLogger.Warning($"Spokes: {part.Id}: no download address from the tag {release.Tag}");
                    return new PartLookup { Error = "Roda cannot make a download address from the project's latest tag" };
                }
                var (size, sizeError) = await ReleaseFetch.SizeAsync(url, cancel).ConfigureAwait(false);
                if (sizeError != null) return new PartLookup { Error = sizeError };
                var own = ReleaseRules.OnOwnServer(release, url, size ?? 0);
                ShellLogger.Info($"Spokes: {part.Id}: {release.Repository} {release.Tag}, file {(size != null ? url : "not on the server yet")}");
                return new PartLookup { Release = own, File = size != null ? own.Assets[0] : null, Fits = true };
            }
            var file = release.Find(part.Asset);
            bool fits = true, newerRodaFits = false;
            if (file != null && release.Find(SpokeList.PartFileName) is ReleaseFile partFile)
            {
                var (text, error) = await ReleaseFetch.DownloadCheckedTextAsync(release, partFile, DownloadFolder, cancel).ConfigureAwait(false);
                if (text == null) return new PartLookup { Error = error };
                (fits, newerRodaFits) = SpokeList.FitsRelease(text, RodaVersion);
            }
            var small = part.Shared != null && Find(SpokeList.DotNetId) is PartEntry net && SpokeRecords.MayShare(part, IsThere(net), AppContext.BaseDirectory)
                ? release.Find(part.Shared) : null;
            ShellLogger.Info($"Spokes: {part.Id}: {release.Repository} {release.Tag}, file {(small ?? file)?.Name ?? "none"}{(fits ? "" : ", does not fit this Roda")}");
            return new PartLookup { Release = release, File = small ?? file, FullFile = small == null ? null : file, Fits = fits, NewerRodaFits = newerRodaFits };
        }

        /// <summary>Looks up one part's release (for Add before any check). The answer is kept for the page.</summary>
        public async Task<PartLookup> LookUpAsync(PartEntry part, CancellationToken cancel = default)
        {
            var lookup = await LookUpAsync(part, new Dictionary<string, LatestAnswer>(StringComparer.OrdinalIgnoreCase), cancel).ConfigureAwait(false);
            _lookups[part.Id] = lookup = PartRules.AfterLook(LookupOf(part), lookup);
            Changed?.Invoke(part.Id);
            return lookup;
        }

        /// <summary>
        /// Add or Update: downloads the part's file from its release (looked up by the last check, or now) in parallel
        /// (up to 3 downloads at once), then checks, unpacks and records it under a short commit lock so concurrent
        /// updates never race or freeze each other. Returns null when done, else the reason.
        /// </summary>
        public Task<string> InstallAsync(PartEntry part, IProgress<double> progress, CancellationToken cancel = default, Action<string> stage = null) =>
            part.Id == SpokeList.DotNetId ? EnsureDotNetAsync(progress, cancel, stage) : PutInPlaceAsync(part, progress, cancel, stage);

        private async Task<string> PutInPlaceAsync(PartEntry part, IProgress<double> progress, CancellationToken cancel, Action<string> stage)
        {
            if (ReadOnly) return "Roda's parts are changed on the PC that builds the stick";
            // an update that would take ffmpeg out of Garrio waits until ffmpeg is there
            if (MissingFor(part) is { } missing) return string.Format(AutoTranslate.Text("it needs {0}, which is not on this PC"), missing.ShownName);
            var before = PlaceOf(part);
            if (before.OwnSetup) return "its own setup put it on this PC and updates it";
            bool rodaPutIt = before.Carried == null && Records.Get(part.Id) != null;   // only a copy Roda put there may be taken away after a move
            var lookup = LookupOf(part);
            if (lookup == null || (lookup.Error != null && lookup.File == null)) lookup = await LookUpAsync(part, cancel).ConfigureAwait(false);
            if (lookup.Error != null && lookup.File == null) return lookup.Error;
            if (lookup.NoRelease || lookup.Release == null || lookup.File == null) return "it is not released yet";
            if (!lookup.Fits || !SpokeList.FitsRoda(part, RodaVersion)) return "it needs a newer Roda";
            string folder = FolderOf(part);
            if (folder == null) return "its folder is not one Roda can use";
            // a part whose own setup is the release file: a second copy would take over that setup's record of where it is
            string ownCopy = part.Setup != null ? PartFiles.OwnSetupFolder(part.Setup, part.Check) : null;
            if (ownCopy != null && !SamePath(ownCopy, folder))
                return $"it is already on this PC, in {ownCopy}, put there by its own setup, which also updates it";

            var file = lookup.File;
            if (UsesSharedDotNet(part, file.Name))
            {
                long net = DotNetToFetch;
                string why = await EnsureDotNetAsync(ShareOf(progress, 0, net, net + file.Size), cancel, stage).ConfigureAwait(false);
                if (cancel.IsCancellationRequested) return "cancelled";
                if (why == null) progress = ShareOf(progress, net, file.Size, net + file.Size);
                else if (lookup.FullFile == null) return why;
                else
                {
                    ShellLogger.Warning($"Spokes: {part.Id}: the shared .NET could not be put in place ({why}); using {lookup.FullFile.Name}, which has its own");
                    file = lookup.FullFile;
                }
            }

            if (_downloadSlots.CurrentCount == 0) stage?.Invoke("Waiting for a download slot...");
            await _downloadSlots.WaitAsync(cancel).ConfigureAwait(false);
            var zips = new List<string>();
            bool commitHeld = false;
            try
            {
                stage?.Invoke("Downloading");
                long fetched = 0;
                foreach (var f in part.Packages.Count > 0 ? lookup.Release.Assets : new[] { file })
                {
                    var (path, error) = await ReleaseFetch.DownloadCheckedAsync(lookup.Release, f, DownloadFolder, ShareOf(progress, fetched, f.Size, file.Size), cancel).ConfigureAwait(false);
                    if (path == null) return error;
                    zips.Add(path);
                    fetched += f.Size;
                }
                string zip = zips[0];

                if (_commitLock.CurrentCount == 0) stage?.Invoke("Waiting to install...");
                await _commitLock.WaitAsync(cancel).ConfigureAwait(false);
                commitHeld = true;
                stage?.Invoke("Installing...");

                // C:\Roda\QEMU and the Spokes get Roda's permissions (2642B, 2771B); Roda's own folder keeps its own
                if (part.Folder.StartsWith("drive:", StringComparison.Ordinal) || part.Folder.StartsWith("programs:", StringComparison.Ordinal))
                    RodaDrive.EnsureProgramFolder(folder);
                // 2675A: a part with a signer is put in place only when every .exe and .dll in it is signed by that name
                Func<string, string> vet = part.Signer == null ? null : root => PartSignature.WhyNotSigned(root, part.Signer, Signatures);
                if (part.Setup != null)
                {
                    string why = part.Signer == null ? null : PartSignature.WhyFileNotSigned(zip, file.Name, part.Signer, Signatures);
                    if (why != null) throw new InvalidDataException(why);
                    await Task.Run(() => PartFiles.RunSetup(zip, folder, part.Check), cancel).ConfigureAwait(false);   // the release file is its own setup
                    if (part.Signer != null) ShellLogger.Info($"Spokes: {part.Id}: the setup is signed by {part.Signer}");
                }
                else if (part.Packages.Count > 0)
                {
                    await Task.Run(() => PartFiles.UnpackDotNet(zips, folder, part.Check), cancel).ConfigureAwait(false);
                }
                else if (part.IsPinned && file.Name == part.Check)
                {
                    await Task.Run(() => PartFiles.PlaceFile(zip, folder, part.Check), cancel).ConfigureAwait(false);   // 3381C: the file as it is
                }
                else
                {
                    LetGo?.Invoke(part.Id);
                    await Task.Run(() => PartFiles.UnpackInto(zip, folder, part.Check, vet), cancel).ConfigureAwait(false);
                    if (part.Signer != null) ShellLogger.Info($"Spokes: {part.Id}: every .exe and .dll is signed by {part.Signer}");
                }
                string version = lookup.Release.Version?.ToString();
                Records.Set(part.Id, new InstalledPart
                {
                    Version = version,
                    Tag = lookup.Release.Tag,
                    File = file.Name,
                    When = DateTime.Now,
                    Name = part.Name,
                    Folder = folder,
                });
                // 2625B 2673A: a Spoke's registry record says where it is and that Roda put it there
                string spoke = SpokeRecords.NameOf(part);
                if (spoke != null) TryRegistry(() => Registry.Write(spoke, SpokeRecords.ByManager(folder, version)), part.Id);
                // 2771B: a Spoke Roda put in the old place has moved with this update; the old copy goes
                if (rodaPutIt && before.There && before.Folder != null && !SamePath(before.Folder, folder)) RemoveOldCopy(part, before.Folder);
                WriteOutsideList();
                ShellLogger.Info($"Spokes: {part.Id} {lookup.Release.Tag} is in {folder}");
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is InvalidDataException || e is InvalidOperationException)
            {
                ShellLogger.Warning($"Spokes: {part.Id} could not be put in {folder}: {e.Message}");
                return e.Message;
            }
            finally
            {
                if (commitHeld) _commitLock.Release();
                foreach (string zip in zips) ReleaseFetch.TryDelete(zip);
                _downloadSlots.Release();
                Changed?.Invoke(part.Id);
            }
        }

        // ---- the .NET the Spokes share -----------------------------------------------------------------------------------

        private static bool UsesSharedDotNet(PartEntry part, string file) => part.Shared != null && file != null && ReleaseRules.NameFits(file, part.Shared);

        /// <summary>The bytes of .NET to fetch before a Spoke that shares it can run; 0 when the listed version is here.</summary>
        private long DotNetToFetch => Find(SpokeList.DotNetId) is PartEntry net && !(IsThere(net) && Records.Get(net.Id)?.Version == net.PinnedVersion)
            ? net.Packages.Sum(p => p.Size) : 0;

        /// <summary>The bytes of .NET that adding these parts also fetches, so the question before it can say so.</summary>
        public long DotNetWith(IReadOnlyCollection<PartEntry> parts) =>
            parts.Any(p => UsesSharedDotNet(p, LookupOf(p)?.File?.Name)) && !parts.Any(p => p.Id == SpokeList.DotNetId) ? DotNetToFetch : 0;

        /// <summary>True for .NET while a Spoke on this PC runs on it, so it cannot be removed.</summary>
        public bool IsNeeded(PartEntry part) => part.Id == SpokeList.DotNetId && Parts.Any(p => UsesSharedDotNet(p, Records.Get(p.Id)?.File) && IsThere(p));

        // one at a time: "Update all" can bring it and several Spokes that share it
        private async Task<string> EnsureDotNetAsync(IProgress<double> progress, CancellationToken cancel, Action<string> stage)
        {
            await _dotNetLock.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                return DotNetToFetch == 0 ? null : await PutInPlaceAsync(Find(SpokeList.DotNetId), progress, cancel, stage).ConfigureAwait(false);
            }
            finally
            {
                _dotNetLock.Release();
            }
        }

        /// <summary>Progress of one piece of a larger download, reported as progress of the whole.</summary>
        private static IProgress<double> ShareOf(IProgress<double> whole, long before, long size, long total) =>
            whole == null || total <= 0 ? whole : new Share(p => whole.Report((before + p * size) / total));

        private sealed class Share(Action<double> report) : IProgress<double>
        {
            public void Report(double value) => report(value);
        }

        /// <summary>2674A: writes the uninstaller's list again (deleted when nothing is listed).</summary>
        public void WriteOutsideList()
        {
            try
            {
                var items = SpokeRecords.Outside(Records.All(), Parts, FolderOf, AppContext.BaseDirectory, Registry);
                string path = OutsideListPath;
                if (items.Count == 0) { ReleaseFetch.TryDelete(path); return; }
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                // UTF-16LE without a BOM: the uninstaller (Unicode NSIS) reads it with FileReadUTF16LE, so a folder with
                // letters such as ø in it comes through
                string text = SpokeRecords.Format(items);
                Roda.Common.Helpers.AtomicFile.Write(path, tmp => File.WriteAllText(tmp, text, new System.Text.UnicodeEncoding(false, false)));
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Spokes: the uninstaller's list could not be written: {e.Message}");
            }
        }

        /// <summary>2772A: after the Roda folder moved, the part records and the Spokes' own records name the new place.</summary>
        public void Rebase(string from, string to)
        {
            foreach (var (id, part) in Records.All())
            {
                string folder = Roda.Places.RodaFolderMove.Rebase(part.Folder, from, to);
                if (folder == part.Folder) continue;
                part.Folder = folder;
                Records.Set(id, part);
            }
            foreach (var e in Parts)
            {
                string name = SpokeRecords.NameOf(e);
                if (name == null) continue;
                var record = Registry.Read(name);
                if (record == null) continue;
                string folder = Roda.Places.RodaFolderMove.Rebase(record.Folder, from, to);
                if (folder == record.Folder) continue;
                var moved = new SpokeRecord { Folder = folder, Version = record.Version, PutBy = record.PutBy };
                TryRegistry(() => Registry.Write(name, moved), e.Id);
            }
            WriteOutsideList();
        }

        private static bool SamePath(string a, string b) =>
            string.Equals(Path.GetFullPath(a).TrimEnd('\\'), Path.GetFullPath(b).TrimEnd('\\'), StringComparison.OrdinalIgnoreCase);

        /// <summary>2771B: takes away the copy left in the old place after the part was put in its new folder. Its
        /// settings and data stay. A failure is logged, never shown: the part works from its new folder.</summary>
        private static void RemoveOldCopy(PartEntry part, string oldFolder)
        {
            try
            {
                PartFiles.Remove(oldFolder, null, alsoData: false);
                ShellLogger.Info($"Spokes: {part.Id} moved from {oldFolder}");
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Spokes: {part.Id}: the old copy in {oldFolder} could not be removed: {e.Message}");
            }
        }

        private static void TryRegistry(Action write, string id)
        {
            try { write(); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Security.SecurityException)
            {
                ShellLogger.Warning($"Spokes: {id}: the registry record could not be changed: {e.Message}");
            }
        }

        /// <summary>Remove (2630A): takes the part's folder away; its settings and data only when asked. Returns null when
        /// done, else the reason.</summary>
        public string Remove(PartEntry part, bool alsoData)
        {
            if (ReadOnly) return "Roda's parts are changed on the PC that builds the stick";
            var place = PlaceOf(part);
            if (place.OwnSetup) return "its own setup put it on this PC: remove it in Windows' Installed apps";
            if (place.Carried != null) return "it came with Roda's setup";   // its folder is Roda's own
            if (IsNeeded(part)) return "Spokes on this PC run on it";
            // where it is, which for a Spoke Roda put there before 2771B is the old place
            string folder = place.There && place.Folder != null ? place.Folder : FolderOf(part);
            _commitLock.Wait();
            try
            {
                if (part.Setup != null) PartFiles.RunUninstall(folder, part.Check);
                LetGo?.Invoke(part.Id);
                PartFiles.Remove(folder, DataFolderOf(part), alsoData);
                Records.Set(part.Id, null);
                string spoke = SpokeRecords.NameOf(part);
                if (spoke != null) TryRegistry(() => Registry.Delete(spoke), part.Id);
                WriteOutsideList();
                ShellLogger.Info($"Spokes: {part.Id} removed from {folder}{(alsoData ? ", with its settings and data" : "")}");
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception || e is InvalidOperationException)
            {
                ShellLogger.Warning($"Spokes: {part.Id} could not be removed from {folder}: {e.Message}");
                return e.Message;
            }
            finally
            {
                _commitLock.Release();
                Changed?.Invoke(part.Id);
            }
        }
    }
}
