// Roda addition (10 Dec 2026, Spoke Manager first slice: 2621A 2623B 2624A 2626A 2629A 2630A 2670A). Licensed under
// the Apache License 2.0, like the rest of this tree. What each row of the Spokes page says and offers, the record of
// what the manager put on this PC, and the folder work behind Add, Update and Remove. No network, no windows.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Text.Json;
using Roda.Common.Helpers;
using Roda.Common.Updates;

namespace Roda.Common.Spokes
{
    public enum PartStatus
    {
        /// <summary>On this PC and as new as Roda knows (or never looked up).</summary>
        Installed,
        /// <summary>On this PC, and a newer release that fits this Roda is out.</summary>
        UpdateReady,
        /// <summary>Not on this PC; Add can fetch it (its size once a check has looked it up).</summary>
        NotInstalled,
        /// <summary>Its repository has no release with the file yet, or is private (2623B).</summary>
        NotReleased,
        /// <summary>The list or its release asks for a newer Roda (2626A).</summary>
        NeedsNewerRoda,
        /// <summary>The list says it is not for this Roda any more.</summary>
        NotForThisRoda,
    }

    /// <summary>What a check found for one part's release.</summary>
    public sealed class PartLookup
    {
        public bool NoRelease { get; init; }
        /// <summary>Why the last look failed; Release and File are then an earlier look's, when there was one.</summary>
        public string Error { get; init; }
        public GitHubRelease Release { get; init; }
        /// <summary>The release's file for the part (the entry's asset); null when the release has none.</summary>
        public ReleaseFile File { get; init; }
        /// <summary>The release's file with its own .NET, for when the .NET the Spokes share cannot be fetched; null when
        /// <see cref="File"/> does not need that.</summary>
        public ReleaseFile FullFile { get; init; }
        /// <summary>2626A: false when the release's part.json says it does not fit this Roda.</summary>
        public bool Fits { get; init; } = true;
        public bool NewerRodaFits { get; init; }
    }

    /// <summary>One part as the manager put it on this PC.</summary>
    public sealed class InstalledPart
    {
        public string Version { get; set; }
        public string Tag { get; set; }
        public string File { get; set; }
        public DateTime When { get; set; }
        /// <summary>The part's name and the folder it was put in (2674A: the uninstaller's list); null in records from
        /// before the second slice.</summary>
        public string Name { get; set; }
        public string Folder { get; set; }
    }

    /// <summary>One row of the Spokes page.</summary>
    public sealed class PartState
    {
        public PartStatus Status { get; init; }
        /// <summary>The version on this PC; null when it is not there or came some other way (the setup, by hand).</summary>
        public Version Installed { get; init; }
        /// <summary>The release's version, once a check has looked it up.</summary>
        public Version Available { get; init; }
        /// <summary>The two as people read them: the versions, or the release tags where the versions are missing or the same
        /// (ares's "v148"; "v11.1.93-roda1" and "v11.1.93-roda2"). Null when not known.</summary>
        public string InstalledName { get; init; }
        public string AvailableName { get; init; }
        /// <summary>The release file's size; 0 when not looked up.</summary>
        public long Size { get; init; }
        /// <summary>On this PC with a newer release out that needs a newer Roda (2626A).</summary>
        public bool NewerNeedsRoda { get; init; }
        /// <summary>Why the last look-up failed; null when it did not fail.</summary>
        public string LookupError { get; init; }
        public bool CanAdd { get; init; }
        public bool CanUpdate { get; init; }
        public bool CanRemove { get; init; }
        /// <summary>2625B: a Spoke its own setup put on this PC; Roda neither updates nor removes it.</summary>
        public bool OwnSetup { get; init; }
    }

    public static class PartRules
    {
        /// <summary>
        /// The row for one part. <paramref name="record"/> is the manager's record (null when it did not put it here),
        /// <paramref name="filesThere"/> whether its check file is in its folder, <paramref name="lookup"/> the last
        /// check (null when none this session). In RodaPE the page only shows what is on the stick (2629A).
        /// </summary>
        public static PartState StateOf(PartEntry e, InstalledPart record, bool filesThere, PartLookup lookup, Version roda, bool readOnly) =>
            StateOf(e, record, filesThere, lookup, roda, readOnly, ownSetup: false, ownVersion: null);

        /// <summary>As above, for a part whose place is known (2625B): <paramref name="ownSetup"/> for a Spoke its own setup
        /// put there, with the version its record gives; <paramref name="carried"/> for the starting copy in Roda's own
        /// folder, which is updated but not removed.</summary>
        public static PartState StateOf(PartEntry e, InstalledPart record, bool filesThere, PartLookup lookup, Version roda, bool readOnly,
            bool ownSetup, string ownVersion, bool carried = false)
        {
            if (e == null) return null;

            bool releaseOk = lookup?.Release != null && lookup.File != null;
            Version available = releaseOk ? lookup.Release.Version : null;
            string availableName = releaseOk ? available?.ToString() ?? lookup.Release.Tag : null;
            long size = releaseOk ? lookup.File.Size : 0;
            string error = releaseOk ? null : lookup?.Error;   // a failed look does not cover what an earlier one found

            if (filesThere && ownSetup)
            {
                // 2625B: its own setup updates and removes it; the page only says it is there
                return new PartState
                {
                    Status = PartStatus.Installed,
                    Installed = UpdateRules.ParsePartVersion(ownVersion),
                    InstalledName = UpdateRules.ParsePartVersion(ownVersion)?.ToString(),
                    Available = available,
                    AvailableName = availableName,
                    Size = size,
                    LookupError = error,
                    OwnSetup = true,
                };
            }

            if (filesThere)
            {
                // a part that came another way (the setup's wallpapers, a QEMU fetched before the manager) has no
                // version on record, so no update is offered: an existing install keeps what it has (2672C)
                // the tag first: a Roda that dropped the fourth number recorded 0.1.2.1 as 0.1.2
                Version installed = record != null ? ReleaseRules.VersionFromAnyTag(record.Tag) ?? UpdateRules.ParsePartVersion(record.Version) : null;
                bool newer = releaseOk && IsNewerRelease(installed, record?.Tag, available, lookup.Release.Tag);
                bool byTag = newer && Equals(installed, available);
                bool fits = newer && lookup.Fits && SpokeList.FitsRoda(e, roda);
                return new PartState
                {
                    Status = newer && fits && !readOnly ? PartStatus.UpdateReady : PartStatus.Installed,
                    Installed = installed,
                    InstalledName = byTag ? record.Tag : installed?.ToString() ?? record?.Tag,
                    Available = available,
                    AvailableName = byTag ? lookup.Release.Tag : availableName,
                    Size = size,
                    NewerNeedsRoda = newer && !fits,
                    LookupError = error,
                    CanUpdate = newer && fits && !readOnly,
                    CanRemove = !readOnly && !carried,
                };
            }

            if (roda != null && e.MaxRoda != null && roda.CompareTo(e.MaxRoda) > 0)
                return new PartState { Status = PartStatus.NotForThisRoda };
            if (!SpokeList.FitsRoda(e, roda))
                return new PartState { Status = PartStatus.NeedsNewerRoda };
            if (lookup == null)
                return new PartState { Status = PartStatus.NotInstalled, CanAdd = !readOnly };
            if (error != null)
                return new PartState { Status = PartStatus.NotInstalled, LookupError = error, CanAdd = !readOnly };
            if (lookup.NoRelease || !releaseOk)
                return new PartState { Status = PartStatus.NotReleased };
            if (!lookup.Fits)
                return new PartState { Status = lookup.NewerRodaFits ? PartStatus.NeedsNewerRoda : PartStatus.NotForThisRoda, Available = available, AvailableName = availableName, Size = size };
            return new PartState { Status = PartStatus.NotInstalled, Available = available, AvailableName = availableName, Size = size, CanAdd = !readOnly };
        }

        /// <summary>
        /// True when GitHub's latest release is another than the one on record and not an older version. The version alone
        /// misses a release: "v148" holds none Roda can read, and "roda2" after "roda1" reads as the same.
        /// </summary>
        private static bool IsNewerRelease(Version installed, string installedTag, Version available, string availableTag)
        {
            if (installed != null && available != null && !installed.Equals(available)) return available > installed;
            return installedTag != null && installedTag != availableTag;
        }

        /// <summary>What to keep after a look: a look that failed does not take away what an earlier one found.</summary>
        public static PartLookup AfterLook(PartLookup before, PartLookup now) =>
            now.Error == null || before?.File == null ? now : new PartLookup
            {
                Release = before.Release,
                File = before.File,
                FullFile = before.FullFile,
                Fits = before.Fits,
                NewerRodaFits = before.NewerRodaFits,
                Error = now.Error,
            };

        /// <summary>2624A: the parts a check found newer releases for ("Update all").</summary>
        public static IEnumerable<string> UpdatesReady(IEnumerable<(PartEntry entry, PartState state)> rows) =>
            rows.Where(r => r.state?.Status == PartStatus.UpdateReady).Select(r => r.entry.Id);
    }

    /// <summary>The record of the parts the manager put on this PC (%LOCALAPPDATA%\Roda\parts-installed.json).</summary>
    public sealed class PartRecords
    {
        private readonly string _path;
        private Dictionary<string, InstalledPart> _parts;

        public PartRecords(string path) { _path = path; }

        public string Path => _path;

        public InstalledPart Get(string id) => Read().TryGetValue(id ?? "", out var p) ? p : null;

        /// <summary>Every part on record, by id.</summary>
        public IReadOnlyDictionary<string, InstalledPart> All() => new Dictionary<string, InstalledPart>(Read(), StringComparer.Ordinal);

        public void Set(string id, InstalledPart part)
        {
            var all = Read();
            if (_readFailed) throw new IOException("the record of the parts on this PC could not be read, so it is not changed");
            if (part == null) all.Remove(id); else all[id] = part;
            Directory.CreateDirectory(System.IO.Path.GetDirectoryName(_path));
            AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(all, new JsonSerializerOptions { WriteIndented = true }));
        }

        private Dictionary<string, InstalledPart> Read()
        {
            if (_parts != null) return _parts;
            var parts = new Dictionary<string, InstalledPart>(StringComparer.Ordinal);
            _readFailed = false;
            try
            {
                if (File.Exists(_path))
                {
                    var read = JsonSerializer.Deserialize<Dictionary<string, InstalledPart>>(File.ReadAllText(_path));
                    if (read != null) foreach (var p in read) if (p.Value != null) parts[p.Key] = p.Value;
                }
            }
            catch (JsonException)
            {
                // a broken record is kept as .bad and counts as empty: every part is then judged by its files alone
                try { File.Move(_path, _path + ".bad", true); } catch (IOException) { }
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
            {
                // a lock, not a bad file: answer empty for now, read again next time, and let nothing be saved over it
                _readFailed = true;
                return parts;
            }
            return _parts = parts;
        }

        private bool _readFailed;
    }

    /// <summary>The folder work behind Add, Update and Remove.</summary>
    public static class PartFiles
    {
        /// <summary>True when the part's check file is in its folder.</summary>
        public static bool IsThere(string folder, string checkFile) =>
            !string.IsNullOrEmpty(folder) && !string.IsNullOrEmpty(checkFile) && File.Exists(System.IO.Path.Combine(folder, checkFile));

        /// <summary>3381C: puts a checked single file (not a package) in the part's folder under its check name, replacing
        /// an older copy; the folder and anything else in it are kept.</summary>
        public static void PlaceFile(string file, string target, string name)
        {
            Directory.CreateDirectory(target);
            File.Copy(file, System.IO.Path.Combine(target, name), overwrite: true);
        }

        /// <summary>
        /// Unpacks a checked package into the part's folder, replacing what is there; the folder itself (and so its
        /// permissions, as C:\Roda\QEMU's) is kept. The package may hold one top folder; its contents go straight in.
        /// Throws, with the folder left as it was, when the package does not hold <paramref name="mustHave"/>, when
        /// <paramref name="vet"/> (given the unpacked package's folder) gives a reason (2675A: the signature check), or when
        /// a file in it cannot be moved (3424: the old files are put back).
        /// </summary>
        public static void UnpackInto(string zip, string target, string mustHave, Func<string, string> vet = null)
        {
            Directory.CreateDirectory(target);
            string unpack = System.IO.Path.Combine(target, ".new-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            string old = System.IO.Path.Combine(target, ".old-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                if (zip.EndsWith(".7z", StringComparison.OrdinalIgnoreCase)) Unpack7z(zip, unpack);
                else ZipFile.ExtractToDirectory(zip, unpack);   // refuses entries that would land outside the folder
                string root = File.Exists(System.IO.Path.Combine(unpack, mustHave)) ? unpack
                    : Directory.GetDirectories(unpack).FirstOrDefault(d => File.Exists(System.IO.Path.Combine(d, mustHave)));
                if (root == null) throw new InvalidDataException($"the package has no {mustHave}");
                string why = vet?.Invoke(root);
                if (why != null) throw new InvalidDataException(why);
                // The old files go aside first and are deleted only when the new ones are in place; a running exe cannot be
                // moved or deleted, and then the old files come back (card 3424).
                var moved = new List<string>();
                var placed = new List<string>();
                try
                {
                    Directory.CreateDirectory(old);
                    foreach (var entry in Directory.GetFileSystemEntries(target))
                    {
                        if (string.Equals(entry, unpack, StringComparison.OrdinalIgnoreCase) || string.Equals(entry, old, StringComparison.OrdinalIgnoreCase)) continue;
                        if (System.IO.Path.GetFileName(entry).StartsWith(".old-", StringComparison.Ordinal)) { DeleteOld(entry); continue; }
                        try { MoveEntry(entry, System.IO.Path.Combine(old, System.IO.Path.GetFileName(entry))); }
                        catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                        {
                            throw new IOException(string.Format(Roda.Common.Localization.AutoTranslate.Text("{0} is in use. Close the program or app that uses it, then try again."), System.IO.Path.GetFileName(entry)), e);
                        }
                        moved.Add(entry);
                    }
                    foreach (var entry in Directory.GetFileSystemEntries(root))
                    {
                        string to = System.IO.Path.Combine(target, System.IO.Path.GetFileName(entry));
                        MoveEntry(entry, to);
                        placed.Add(to);
                    }
                }
                catch
                {
                    foreach (var p in placed)
                        if (Directory.Exists(p)) Directory.Delete(p, true); else File.Delete(p);
                    foreach (var entry in moved)
                        MoveEntry(System.IO.Path.Combine(old, System.IO.Path.GetFileName(entry)), entry);
                    throw;
                }
                DeleteOld(old);
            }
            finally
            {
                if (Directory.Exists(unpack)) Directory.Delete(unpack, true);
                if (Directory.Exists(old) && !Directory.EnumerateFileSystemEntries(old).Any()) Directory.Delete(old);
            }
        }

        private static void DeleteOld(string folder)
        {
            try { Directory.Delete(folder, true); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }   // a running old exe: the folder is cleared by the next update
        }

        /// <summary>Unpacks a .7z (ImageMagick's, 4354A) with Windows' own tar, which refuses entries that would land outside
        /// the folder. The tar of an older Windows does not read .7z. It also loses letters outside the PC's code page in a
        /// path it is given, so it works in the folder, on a copy with a plain name.</summary>
        private static void Unpack7z(string file, string folder)
        {
            Directory.CreateDirectory(folder);
            string copy = System.IO.Path.Combine(folder, ".package.7z");
            File.Copy(file, copy);
            var start = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "tar.exe"), new[] { "-xf", ".package.7z" })
            {
                WorkingDirectory = folder,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            using var tar = Process.Start(start);
            string error = tar.StandardError.ReadToEnd().Trim();
            tar.WaitForExit();
            if (tar.ExitCode != 0) throw new InvalidDataException($"Windows could not unpack {System.IO.Path.GetFileName(file)}: {error}");
            File.Delete(copy);
        }

        /// <summary>
        /// Puts .NET's checked zips in its folder, each version beside those already there, so a running Spoke keeps its
        /// files and one started later takes the newest. Older versions with the same first number go when nothing runs
        /// on them. <paramref name="mustHave"/> goes in last: without it the part counts as not there.
        /// </summary>
        public static void UnpackDotNet(IEnumerable<string> zips, string target, string mustHave)
        {
            Directory.CreateDirectory(target);
            string unpack = System.IO.Path.Combine(target, ".new-" + Guid.NewGuid().ToString("N").Substring(0, 8));
            try
            {
                foreach (string zip in zips) ZipFile.ExtractToDirectory(zip, unpack, overwriteFiles: true);
                if (!File.Exists(System.IO.Path.Combine(unpack, mustHave))) throw new InvalidDataException($"the package has no {mustHave}");
                foreach (string from in VersionFolders(unpack))
                {
                    string to = System.IO.Path.Combine(target, System.IO.Path.GetRelativePath(unpack, from));
                    if (Directory.Exists(to)) FillIn(from, to);   // what an interrupted removal left
                    else
                    {
                        Directory.CreateDirectory(System.IO.Path.GetDirectoryName(to));
                        MoveEntry(from, to);
                    }
                    RemoveOlder(to);
                }
                foreach (string file in Directory.GetFiles(unpack).OrderBy(f => System.IO.Path.GetFileName(f) == mustHave))
                    File.Move(file, System.IO.Path.Combine(target, System.IO.Path.GetFileName(file)), overwrite: true);
            }
            finally
            {
                if (Directory.Exists(unpack)) Directory.Delete(unpack, true);
            }
        }

        // host\fxr\10.0.16, shared\Microsoft.NETCore.App\10.0.16, ...
        private static IEnumerable<string> VersionFolders(string root) =>
            new[] { "host", "shared" }.Select(d => System.IO.Path.Combine(root, d)).Where(Directory.Exists)
                .SelectMany(Directory.GetDirectories).SelectMany(Directory.GetDirectories);

        private static void FillIn(string from, string to)
        {
            foreach (string file in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
            {
                string there = System.IO.Path.Combine(to, System.IO.Path.GetRelativePath(from, file));
                if (File.Exists(there) && new FileInfo(there).Length == new FileInfo(file).Length) continue;
                Directory.CreateDirectory(System.IO.Path.GetDirectoryName(there));
                File.Move(file, there, overwrite: true);
            }
        }

        private static void RemoveOlder(string kept)
        {
            if (!Version.TryParse(System.IO.Path.GetFileName(kept), out var version)) return;
            foreach (string folder in Directory.GetDirectories(System.IO.Path.GetDirectoryName(kept)))
            {
                if (!Version.TryParse(System.IO.Path.GetFileName(folder), out var other) || other.Major != version.Major || other >= version) continue;
                try
                {
                    DeleteUnused(folder);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }   // the next update tries again
            }
        }

        // Throws, with nothing deleted, while a program runs from the folder: its files cannot be opened for writing, though
        // Windows lets the folder be renamed.
        private static void DeleteUnused(string folder)
        {
            foreach (string file in Directory.GetFiles(folder, "*", SearchOption.AllDirectories)) File.OpenWrite(file).Dispose();
            Directory.Delete(folder, true);
        }

        private static void MoveEntry(string from, string to)
        {
            // a folder cannot be renamed while another program still reads a file just unpacked into it (21 Dec 2026)
            for (int attempt = 1; ; attempt++)
            {
                try
                {
                    if (Directory.Exists(from)) Directory.Move(from, to); else File.Move(from, to);
                    return;
                }
                catch (Exception e) when (attempt < 20 && (e is IOException || e is UnauthorizedAccessException))
                {
                    System.Threading.Thread.Sleep(250);
                }
            }
        }

        /// <summary>An Inno Setup AppId as the setup script writes it: a GUID in braces.</summary>
        public static bool SetupIdOk(string id) =>
            id != null && System.Text.RegularExpressions.Regex.IsMatch(id, @"^\{[0-9A-Fa-f]{8}(-[0-9A-Fa-f]{4}){3}-[0-9A-Fa-f]{12}\}$");

        /// <summary>The command line that installs a part's own Inno Setup silently into <paramref name="target"/>: no
        /// questions, no windows, no restart, and none of the optional tasks (no file-type offers, no PATH, no desktop icon).</summary>
        public static string SetupArguments(string target) => $"/VERYSILENT /SUPPRESSMSGBOXES /NORESTART /TASKS=\"\" /DIR=\"{target}\"";

        /// <summary>Where a copy installed by the part's own setup (not by Roda) is, read from Windows' list of installed
        /// programs; null when there is none or it is not there any more.</summary>
        public static string OwnSetupFolder(string setupId, string mustHave)
        {
            if (!SetupIdOk(setupId)) return null;
            foreach (var hive in new[] { Microsoft.Win32.Registry.CurrentUser, Microsoft.Win32.Registry.LocalMachine })
            {
                using var key = hive.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\" + setupId + "_is1");
                string where = (key?.GetValue("InstallLocation") as string)?.TrimEnd('\\');
                if (!string.IsNullOrEmpty(where) && IsThere(where, mustHave)) return where;
            }
            return null;
        }

        /// <summary>Runs the part's setup silently into the folder and checks the program is there. Throws with the reason.</summary>
        public static void RunSetup(string setup, string target, string mustHave)
        {
            Directory.CreateDirectory(target);
            using var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(setup, SetupArguments(target)) { UseShellExecute = false, CreateNoWindow = true })
                ?? throw new InvalidOperationException("its setup would not start");
            if (!process.WaitForExit((int)TimeSpan.FromMinutes(10).TotalMilliseconds)) throw new InvalidOperationException("its setup took too long");
            if (process.ExitCode != 0) throw new InvalidOperationException($"its setup ended with code {process.ExitCode}");
            if (!IsThere(target, mustHave)) throw new InvalidDataException($"its setup did not put {mustHave} in the folder");
        }

        /// <summary>Has the part's own uninstaller (Inno's unins000.exe, in its folder) take it away, silently. Inno's
        /// uninstaller hands over to a copy of itself and returns at once, so this waits until the program is gone.</summary>
        public static void RunUninstall(string folder, string mustHave)
        {
            string uninstaller = System.IO.Path.Combine(folder, "unins000.exe");
            if (!File.Exists(uninstaller)) return;
            using (var process = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uninstaller, "/VERYSILENT /SUPPRESSMSGBOXES /NORESTART") { UseShellExecute = false, CreateNoWindow = true }))
            {
                if (!process.WaitForExit((int)TimeSpan.FromMinutes(2).TotalMilliseconds)) process.Kill(entireProcessTree: true);
            }
            for (int i = 0; i < 120 && IsThere(folder, mustHave); i++) System.Threading.Thread.Sleep(500);
            if (IsThere(folder, mustHave)) throw new IOException("its uninstaller did not take it away");
        }

        /// <summary>2630A: takes the part's folder away, and its settings and data folder only when asked. Throws, with nothing
        /// deleted, while a program runs from the folder.</summary>
        public static void Remove(string folder, string dataFolder, bool alsoData)
        {
            for (int tries = 1; !string.IsNullOrEmpty(folder) && Directory.Exists(folder); tries++)
            {
                try
                {
                    DeleteUnused(folder);
                }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                {
                    if (tries == 20)
                        throw new IOException(string.Format(Roda.Common.Localization.AutoTranslate.Text("{0} is in use. Close the program or app that uses it, then try again."), System.IO.Path.GetFileName(folder.TrimEnd('\\'))), e);
                    System.Threading.Thread.Sleep(100);   // Windows holds a program's files for a moment after it has ended
                }
            }
            if (alsoData && !string.IsNullOrEmpty(dataFolder) && Directory.Exists(dataFolder)) Directory.Delete(dataFolder, true);
        }
    }
}
