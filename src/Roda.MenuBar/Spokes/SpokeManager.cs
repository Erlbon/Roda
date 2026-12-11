// Roda addition (10 Dec 2026, Spoke Manager first slice: 2620C 2621A 2623B 2624A 2626A 2629A 2630A 2670A 2671A 2672C).
// Licensed under the Apache License 2.0, like the rest of this tree. The Spoke Manager behind Settings' Spokes page and
// the Updates page: the list of parts (spokes.json), what each row says, the one check, Add, Update and Remove.
//
// Card 411 stands: nothing here runs by itself. A check runs only from "Check for updates"; Add and Update download only
// after a question that shows the size. Every file comes from a GitHub release and is checked against that release's
// SHA256SUMS and GitHub's own fingerprint before it is unpacked (ReleaseFetch, 2623B 2627A).
//
// Desktop build only for changes: in RodaPE the page shows what is on the stick, read-only (2629A).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Roda.Common;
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

        /// <summary>Raised after a check, an Add, an Update or a Remove, with the part's id (null after a check).</summary>
        public event Action<string> Changed;

#if RODAPE
        public static bool ReadOnly => true;
#else
        public static bool ReadOnly => false;
#endif

        private readonly Dictionary<string, PartLookup> _lookups = new Dictionary<string, PartLookup>(StringComparer.Ordinal);
        private readonly SemaphoreSlim _one = new SemaphoreSlim(1, 1);

        private SpokeManager()
        {
            Records = new PartRecords(Path.Combine(RodaPaths.DataFolder, "parts-installed.json"));
        }

        /// <summary>The parts: the list built into Roda, or the newer one a check read from Roda's latest release.</summary>
        public IReadOnlyList<PartEntry> Parts { get; private set; } = SpokeList.BuiltInList();

        /// <summary>Where the list came from: null for the one built into Roda, else the release's tag.</summary>
        public string ListFrom { get; private set; }

        public PartRecords Records { get; }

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
            ProgramsFolder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Programs"),
            DataRoot = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        };

        public PartEntry Find(string id) => Parts.FirstOrDefault(p => p.Id == id);

        public string FolderOf(PartEntry e) => e == null ? null : SpokeList.ResolveFolder(e.Folder, Places);

        public string DataFolderOf(PartEntry e) => e?.Data == null ? null : SpokeList.ResolveFolder(e.Data, Places, data: true);

        public bool IsThere(PartEntry e) => e != null && e.IsSeparate && PartFiles.IsThere(FolderOf(e), e.Check);

        public PartLookup LookupOf(PartEntry e) => e != null && _lookups.TryGetValue(e.Id, out var l) ? l : null;

        public PartState StateOf(PartEntry e) =>
            PartRules.StateOf(e, e == null ? null : Records.Get(e.Id), IsThere(e), LookupOf(e), RodaVersion, ReadOnly);

        /// <summary>The parts with a newer release ready (2624A).</summary>
        public IReadOnlyList<PartEntry> UpdatesReady() => Parts.Where(p => StateOf(p).Status == PartStatus.UpdateReady).ToList();

        /// <summary>
        /// The one check (2624A), for the parts: reads the list put up with Roda's latest release (when it has one) and
        /// looks up each separate part's release. <paramref name="rodaRelease"/> is the release Roda's own check found
        /// (null when it found none), so Roda's repository is asked once.
        /// </summary>
        public async Task CheckAsync(GitHubRelease rodaRelease, CancellationToken cancel = default)
        {
            if (ReadOnly) return;
            await _one.WaitAsync(cancel).ConfigureAwait(false);
            try
            {
                if (rodaRelease?.Find(SpokeList.FileName) is ReleaseFile listFile)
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
                foreach (var part in Parts.Where(p => p.IsSeparate))
                {
                    cancel.ThrowIfCancellationRequested();
                    _lookups[part.Id] = await LookUpAsync(part, answers, cancel).ConfigureAwait(false);
                }
                LastLooked = DateTime.Now;
            }
            finally
            {
                _one.Release();
            }
            Changed?.Invoke(null);
        }

        private async Task<PartLookup> LookUpAsync(PartEntry part, Dictionary<string, LatestAnswer> answers, CancellationToken cancel)
        {
            if (!answers.TryGetValue(part.Repository, out var answer))
            {
                answer = await ReleaseFetch.LatestAsync(part.Repository, cancel).ConfigureAwait(false);
                answers[part.Repository] = answer;
            }
            if (answer.Error != null) return new PartLookup { Error = answer.Error };
            if (answer.NoRelease || answer.Release == null) return new PartLookup { NoRelease = true };
            var release = answer.Release;
            var file = release.Find(part.Asset);
            bool fits = true, newerRodaFits = false;
            if (file != null && release.Find(SpokeList.PartFileName) is ReleaseFile partFile)
            {
                var (text, error) = await ReleaseFetch.DownloadCheckedTextAsync(release, partFile, DownloadFolder, cancel).ConfigureAwait(false);
                if (text == null) return new PartLookup { Error = error };
                (fits, newerRodaFits) = SpokeList.FitsRelease(text, RodaVersion);
            }
            ShellLogger.Info($"Spokes: {part.Id}: {release.Repository} {release.Tag}, file {file?.Name ?? "none"}{(fits ? "" : ", does not fit this Roda")}");
            return new PartLookup { Release = release, File = file, Fits = fits, NewerRodaFits = newerRodaFits };
        }

        /// <summary>Looks up one part's release (for Add before any check). The answer is kept for the page.</summary>
        public async Task<PartLookup> LookUpAsync(PartEntry part, CancellationToken cancel = default)
        {
            var lookup = await LookUpAsync(part, new Dictionary<string, LatestAnswer>(StringComparer.OrdinalIgnoreCase), cancel).ConfigureAwait(false);
            _lookups[part.Id] = lookup;
            Changed?.Invoke(part.Id);
            return lookup;
        }

        /// <summary>
        /// Add or Update: downloads the part's file from its release (looked up by the last check, or now), checks it,
        /// unpacks it into the part's folder and records the version. Returns null when done, else the reason.
        /// </summary>
        public async Task<string> InstallAsync(PartEntry part, IProgress<double> progress, CancellationToken cancel = default)
        {
            if (ReadOnly) return "Roda's parts are changed on the PC that builds the stick";
            if (part == null || !part.IsSeparate) return "this part is built into Roda";
            var lookup = LookupOf(part);
            if (lookup == null || lookup.Error != null) lookup = await LookUpAsync(part, cancel).ConfigureAwait(false);
            if (lookup.Error != null) return lookup.Error;
            if (lookup.NoRelease || lookup.Release == null || lookup.File == null) return "it is not released yet";
            if (!lookup.Fits || !SpokeList.FitsRoda(part, RodaVersion)) return "it needs a newer Roda";
            string folder = FolderOf(part);
            if (folder == null) return "its folder is not one Roda can use";

            await _one.WaitAsync(cancel).ConfigureAwait(false);
            string zip = null;
            try
            {
                var (path, error) = await ReleaseFetch.DownloadCheckedAsync(lookup.Release, lookup.File, DownloadFolder, progress, cancel).ConfigureAwait(false);
                if (path == null) return error;
                zip = path;
                // C:\Roda\QEMU gets Roda's permissions (2642B); the other places are the account's own folders
                if (part.Folder.StartsWith("drive:", StringComparison.Ordinal)) RodaDrive.EnsureProgramFolder(folder);
                await Task.Run(() => PartFiles.UnpackInto(zip, folder, part.Check), cancel).ConfigureAwait(false);
                Records.Set(part.Id, new InstalledPart
                {
                    Version = lookup.Release.Version?.ToString(),
                    Tag = lookup.Release.Tag,
                    File = lookup.File.Name,
                    When = DateTime.Now,
                });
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
                if (zip != null) ReleaseFetch.TryDelete(zip);
                _one.Release();
                Changed?.Invoke(part.Id);
            }
        }

        /// <summary>Remove (2630A): takes the part's folder away; its settings and data only when asked. Returns null when
        /// done, else the reason.</summary>
        public string Remove(PartEntry part, bool alsoData)
        {
            if (ReadOnly) return "Roda's parts are changed on the PC that builds the stick";
            if (part == null || !part.IsSeparate) return "this part is built into Roda";
            string folder = FolderOf(part);
            try
            {
                PartFiles.Remove(folder, DataFolderOf(part), alsoData);
                Records.Set(part.Id, null);
                ShellLogger.Info($"Spokes: {part.Id} removed from {folder}{(alsoData ? ", with its settings and data" : "")}");
                return null;
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Spokes: {part.Id} could not be removed from {folder}: {e.Message}");
                return e.Message;
            }
            finally
            {
                Changed?.Invoke(part.Id);
            }
        }
    }
}
