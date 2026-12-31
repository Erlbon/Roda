// Roda addition (10 Dec 2026, Spoke Manager first slice: 2620C 2621A 2623B 2626A 2629A 2630A 2670A 2671A 2672C).
// Licensed under the Apache License 2.0, like the rest of this tree. The rules behind the Spokes page, kept free of
// windows and the network so they can be tested.
//
// A part is anything the manager can add (2620C): a Spoke, one of Roda's own optional pieces (the wallpapers), or an
// outside program we build (Roda's QEMU). The list of parts is spokes.json (2623B): a copy is built into Roda, and the
// copy put up with the latest Roda release is used once a check has read it, so a new Spoke needs only a new list.
//
// spokes.json, format 1:
//   { "format": 1,
//     "parts": [
//       { "id": "wallpapers",              short, lower case, unique; the key in the record of installed parts
//         "name": "Roda's wallpapers",     shown on the page
//         "about": "...",                  what it does, one line
//         "kind": "roda" | "program" | "spoke",
//                                          roda: a file on Roda's own release (the wallpapers, 2672C);
//                                          program / spoke: a file on the part's own repository's release
//         "repository": "Erlbon/Roda",     whose releases hold it (2623B)
//         "asset": "Roda-wallpapers*.zip", the release file to fetch, a .zip or a .7z; "*" for any run of characters
//         "folder": "roda:Wallpapers",     where it goes (see PartPlaces): roda:<name> next to Roda.exe, drive:<name>
//                                          in C:\Roda (QEMU, 2642B), programs:Spoke-<name> in the Roda folder's
//                                          Spokes\<name> (2771B; was %LOCALAPPDATA%\Programs\Spoke-<name>, 2625B)
//         "check": "wallpapers.json",      a file that is there when the part is (and that the package must hold);
//                                          it may be in one folder in there, "bin\\ffmpeg.exe"
//         "opens": true,                   optional: "check" is a program with a window of its own that starts without
//                                          options; its row then has an Open button (24 Dec 2026)
//         "asksFolder": "Choose the ...",  optional, with "opens": the program works in the folder it starts from, so Open
//                                          asks for one first, with this title
//         "jobs": [ { "text": "...", "words": "...", "command": "..." } ],   optional (4259A): what it can be started
//                                          straight into, for "Do" in Centre Search: the job, more words that find it, and
//                                          the Roda command that starts it; without "command" the "check" program starts,
//                                          with "arguments" when there are some
//         "data": "data:Spoke-Vigil",      optional: its settings and data, taken only with the tick (2630A)
//         "dataStays": "%LOCALAPPDATA%\\purple",   optional, instead of "data": a data folder that is not the part's own
//                                          alone (Garrio's is libpurple's), or that other parts keep their secrets in (Spoke-Ego's
//                                          vault): Remove says where it is and never takes it
//         "needs": "scrcpy",               optional: the id of a part it cannot work without; its Add adds that first (3664A)
//         "licence": "...", "neededBy": "...", optional, for the row's short page (2621A)
//         "minRoda": "0.4.770", "maxRoda": "0.9.0",    optional: which Roda versions it fits (2623B)
//         "setup": "{AppId}",              optional: the release file is the part's own Inno Setup program (Dossier): Roda
//                                          runs it silently into the folder, and has its uninstaller take it away; the
//                                          AppId finds a copy its own setup put elsewhere (16 Dec 2026)
//         "download": "https://.../{version}/x-{version}.zip",   optional, instead of "asset" (3341A, 17 Dec 2026): the
//                                          project's own server has the zip, its GitHub releases only the version (the
//                                          latest tag); the zip is checked against "<zip>.sha256" beside it
//         "sha256": "<64 hex>", "version": "2.0.3",   optional, with "download" (3381C, 17 Dec 2026): a project with no
//                                          release or tag at all (GeneralUser GS): "download" is one fixed https file (no
//                                          "{version}", any kind of file), checked against this SHA-256 and copied into the
//                                          folder as it is; its name is the "check"; a newer file needs a new list. A .zip
//                                          whose name is not the "check" is unpacked (VLC 4342B, ffmpeg 4402A); a Roda
//                                          from before that leaves the part out
//         "packages": [ { "url": "https://...zip", "sha512": "<128 hex>", "size": 1 } ], "version": "10.0.16",
//                                          optional, instead of "asset" (26 Dec 2026): .NET, whose zips come from Microsoft,
//                                          checked against the SHA-512 Microsoft publishes; a newer one needs a new list
//         "shared": "Spoke-Quadrum-*-win-x64-net10.zip",   optional, beside "asset" (26 Dec 2026): the release's small file,
//                                          without .NET in it, for the .NET the Spokes share (the part "dotnet"); a Roda
//                                          that does not know this word takes "asset", which has its own .NET
//         "signer": "Example Signer" } optional: the name on the certificate its .exe and .dll files must be signed
//                                          with; switches the signature check on for this part (2627A 2675A)
//     ] }
//
// A part's own release may carry part.json (2626A): { "channels": [1], "minRoda": "0.4.770" }: the channel versions
// it speaks, and the oldest Roda it works with. Without part.json a release fits every Roda the list allows.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.RegularExpressions;
using Roda.Common.Updates;

namespace Roda.Common.Spokes
{
    public enum PartKind { Roda, Program, Spoke }

    /// <summary>One zip of a part whose files the list itself names (.NET, from Microsoft).</summary>
    public sealed record PartPackage(string Url, string Sha512, long Size);

    /// <summary>One line of spokes.json.</summary>
    public sealed class PartEntry
    {
        public string Id { get; init; }
        public string Name { get; init; }
        /// <summary>The name in the user's language (texts.json), for showing; Name stays the key.</summary>
        public string ShownName => Roda.Common.Localization.DisplayString.Translate(Name);
        public string About { get; init; }
        public PartKind Kind { get; init; }
        public string Repository { get; init; }
        public string Asset { get; init; }
        /// <summary>The release's file without .NET in it, for the .NET the Spokes share; null when it has none.</summary>
        public string Shared { get; init; }
        /// <summary>The zips of a part whose files the list itself names; never null.</summary>
        public IReadOnlyList<PartPackage> Packages { get; init; } = Array.Empty<PartPackage>();
        public string Folder { get; init; }
        public string Check { get; init; }
        /// <summary>True when Check is a program that the person can open by itself: its row has an Open button.</summary>
        public bool Opens { get; init; }
        /// <summary>The title of the question for a folder that Open asks first, for a program that works in the folder it
        /// starts from; null when Open starts the program in its own folder.</summary>
        public string AsksFolder { get; init; }
        /// <summary>4259A: what the part can be started straight into; never null.</summary>
        public IReadOnlyList<PartJob> Jobs { get; init; } = Array.Empty<PartJob>();
        public string Data { get; init; }
        /// <summary>A data folder Remove only names: other programs use it or keep their secrets in it, so there is no tick to take it.</summary>
        public string DataStays { get; init; }
        /// <summary>Where that data is now: a Spoke moves it to its folder in the account's home (31 Dec 2026), an older one still has it in DataStays.</summary>
        public string DataPlace
        {
            get
            {
                if (DataStays == null || !Name.StartsWith("Spoke-", StringComparison.Ordinal) || Directory.Exists(DataStays)) return DataStays;
                string moved = Path.Combine(Roda.Places.RodaFolder.Home, Name.Substring("Spoke-".Length));
                return Directory.Exists(moved) ? moved : DataStays;
            }
        }
        /// <summary>3664A: the id of a part this one cannot work without, added first by its Add; null for none.</summary>
        public string Needs { get; init; }
        public string Licence { get; init; }
        public string NeededBy { get; init; }
        public Version MinRoda { get; init; }
        public Version MaxRoda { get; init; }
        /// <summary>2675A: the name on the certificate the part's .exe and .dll files must carry; null = no signature check.</summary>
        public string Signer { get; init; }
        /// <summary>The Inno Setup AppId (with its braces) of a part whose release file is its own setup program, which Roda
        /// runs silently into the part's folder; null for a part that is a zip.</summary>
        public string Setup { get; init; }

        /// <summary>3341A: for a project whose GitHub releases carry no files (ScummVM), where its own server has the
        /// file: an https address with "{version}" for the version in the project's latest GitHub tag. The file is
        /// checked against the "&lt;file&gt;.sha256" published beside it. Null for a part whose file is on its release.</summary>
        public string Download { get; init; }

        /// <summary>3381C, 17 Dec 2026: for a project with no GitHub release or tag (GeneralUser GS), the SHA-256 of the
        /// one fixed file "download" names; the file is checked against it. Null for every other part.</summary>
        public string Sha256 { get; init; }

        /// <summary>The version of the files the list itself names; with <see cref="Sha256"/> or <see cref="Packages"/> only.</summary>
        public string PinnedVersion { get; init; }

        /// <summary>True for a part whose one fixed file and its SHA-256 are in the list itself.</summary>
        public bool IsPinned => Sha256 != null;

        /// <summary>A fixed file that is the part itself, copied as it is; a fixed zip is unpacked, and holds
        /// <see cref="Check"/>.</summary>
        public bool IsOneFile => IsPinned && ReleaseRules.PinnedName(Download) == Check;
    }

    /// <summary>The folders a part's "folder" and "data" may name, one root per kind of place.</summary>
    public sealed class PartPlaces
    {
        /// <summary>The folder Roda.exe runs from: roda:&lt;name&gt; (the wallpapers).</summary>
        public string RodaFolder { get; init; }
        /// <summary>C:\Roda: drive:&lt;name&gt; (QEMU, 2642B).</summary>
        public string DriveRoot { get; init; }
        /// <summary>The Roda folder's Spokes folder: programs:Spoke-&lt;name&gt; goes in SpokesFolder\&lt;name&gt; (2771B).</summary>
        public string SpokesFolder { get; init; }
        /// <summary>%LOCALAPPDATA%\Programs, where Spokes went before 2771B (and where their own setups may still put
        /// them): looked in, never put in.</summary>
        public string ProgramsFolder { get; init; }
        /// <summary>%LOCALAPPDATA%: data:Spoke-&lt;name&gt;, a Spoke's settings and data (2630A).</summary>
        public string DataRoot { get; init; }
    }

    public static class SpokeList
    {
        /// <summary>The newest spokes.json format this Roda reads; a list in a newer format is not used.</summary>
        public const int Format = 1;

        /// <summary>The channel version this Roda speaks with separate Spokes (2626A).</summary>
        public const int ChannelVersion = 1;

        /// <summary>The part that is the .NET the Spokes share.</summary>
        public const string DotNetId = "dotnet";

        /// <summary>The list file's name, inside Roda and on every Roda release (2623B).</summary>
        public const string FileName = "spokes.json";

        /// <summary>A part release's own file saying which channels and Rodas it fits (2626A).</summary>
        public const string PartFileName = "part.json";

        /// <summary>The list built into this Roda (the embedded spokes.json); never null.</summary>
        public static IReadOnlyList<PartEntry> BuiltInList()
        {
            try
            {
                using var stream = typeof(SpokeList).Assembly.GetManifestResourceStream("Roda.Common.Spokes.spokes.json");
                if (stream == null) return Array.Empty<PartEntry>();
                using var reader = new StreamReader(stream);
                return Parse(reader.ReadToEnd()) ?? (IReadOnlyList<PartEntry>)Array.Empty<PartEntry>();
            }
            catch (IOException)
            {
                return Array.Empty<PartEntry>();
            }
        }

        private static readonly Regex IdRx = new Regex("^[a-z0-9][a-z0-9-]{0,39}$", RegexOptions.CultureInvariant);
        private static readonly Regex Sha256Rx = new Regex("^[0-9a-f]{64}$", RegexOptions.CultureInvariant);
        private static readonly Regex Sha512Rx = new Regex("^[0-9a-f]{128}$", RegexOptions.CultureInvariant);
        private static readonly Regex FolderNameRx = new Regex(@"^[A-Za-z0-9][A-Za-z0-9 _.-]{0,63}$", RegexOptions.CultureInvariant);

        // a file name, or one folder and a file name
        private static readonly Regex CheckRx = new Regex(@"^([^\\/:]+\\)?[^\\/:]+$", RegexOptions.CultureInvariant);

        /// <summary>
        /// Reads spokes.json. Null when it cannot be read or is in a newer format than this Roda knows. A line that
        /// breaks a rule (no id, an id twice, a folder outside the places, no repository for a separate part) is left
        /// out; the rest are kept.
        /// </summary>
        public static IReadOnlyList<PartEntry> Parse(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using var doc = JsonDocument.Parse(json);
                var root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object) return null;
                if (!root.TryGetProperty("format", out var f) || !f.TryGetInt32(out int format) || format < 1 || format > Format) return null;
                if (!root.TryGetProperty("parts", out var parts) || parts.ValueKind != JsonValueKind.Array) return null;
                var list = new List<PartEntry>();
                var seen = new HashSet<string>(StringComparer.Ordinal);
                foreach (var p in parts.EnumerateArray())
                {
                    var e = ReadEntry(p);
                    if (e != null && seen.Add(e.Id)) list.Add(e);
                }
                return list;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static List<PartJob> ReadJobs(JsonElement p)
        {
            var jobs = new List<PartJob>();
            if (!p.TryGetProperty("jobs", out var list) || list.ValueKind != JsonValueKind.Array) return jobs;
            foreach (var j in list.EnumerateArray())
            {
                if (j.ValueKind != JsonValueKind.Object || Str(j, "text") == null) continue;
                jobs.Add(new PartJob { Text = Str(j, "text"), Words = Str(j, "words"), Command = Str(j, "command"), Arguments = Str(j, "arguments") });
            }
            return jobs;
        }

        // null when a package breaks a rule: the part is then left out, never fetched in part
        private static List<PartPackage> ReadPackages(JsonElement p)
        {
            var packages = new List<PartPackage>();
            if (!p.TryGetProperty("packages", out var list)) return packages;
            if (list.ValueKind != JsonValueKind.Array || list.GetArrayLength() == 0) return null;
            foreach (var j in list.EnumerateArray())
            {
                if (j.ValueKind != JsonValueKind.Object) return null;
                string url = Str(j, "url"), sha = Str(j, "sha512")?.ToLowerInvariant();
                if (ReleaseRules.PinnedName(url)?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) != true || sha == null || !Sha512Rx.IsMatch(sha)) return null;
                if (!j.TryGetProperty("size", out var s) || !s.TryGetInt64(out long size) || size <= 0) return null;
                packages.Add(new PartPackage(url, sha, size));
            }
            return packages;
        }

        private static PartEntry ReadEntry(JsonElement p)
        {
            if (p.ValueKind != JsonValueKind.Object) return null;
            string id = Str(p, "id");
            string name = Str(p, "name");
            if (id == null || !IdRx.IsMatch(id) || string.IsNullOrWhiteSpace(name)) return null;
            PartKind kind;
            switch (Str(p, "kind"))
            {
                case "roda": kind = PartKind.Roda; break;
                case "program": kind = PartKind.Program; break;
                case "spoke": kind = PartKind.Spoke; break;
                default: return null;
            }
            string repository = Str(p, "repository");
            if (repository != null && !ReleaseRules.IsRepository(repository)) return null;
            var packages = ReadPackages(p);
            if (packages == null) return null;
            var e = new PartEntry
            {
                Id = id,
                Name = name.Trim(),
                About = Str(p, "about"),
                Kind = kind,
                Repository = repository,
                Asset = Str(p, "asset"),
                Shared = Str(p, "shared"),
                Packages = packages,
                Folder = Str(p, "folder"),
                Check = Str(p, "check"),
                Opens = p.TryGetProperty("opens", out var opens) && opens.ValueKind == JsonValueKind.True,
                AsksFolder = Str(p, "asksFolder"),
                Jobs = ReadJobs(p),
                Data = Str(p, "data"),
                DataStays = Str(p, "dataStays") is { } stays ? Environment.ExpandEnvironmentVariables(stays) : null,
                Needs = Str(p, "needs"),
                Licence = Str(p, "licence"),
                NeededBy = Str(p, "neededBy"),
                MinRoda = UpdateRules.ParseVersion(Str(p, "minRoda")),
                MaxRoda = UpdateRules.ParseVersion(Str(p, "maxRoda")),
                Signer = Str(p, "signer")?.Trim(),
                Setup = Str(p, "setup")?.Trim(),
                Download = Str(p, "download")?.Trim(),
                Sha256 = Str(p, "sha256")?.Trim().ToLowerInvariant(),
                PinnedVersion = Str(p, "version")?.Trim(),
            };
            // a part the manager fetches must say from where, what and to where, all within the rules
            if (e.Repository == null) return null;
            if (e.Packages.Count > 0)
            {
                if (e.Setup != null || e.Asset != null || e.Download != null || e.Sha256 != null || UpdateRules.ParseVersion(e.PinnedVersion) == null) return null;
            }
            else if (e.IsPinned)
            {
                if (e.Setup != null || e.Asset != null || !Sha256Rx.IsMatch(e.Sha256) || UpdateRules.ParseVersion(e.PinnedVersion) == null) return null;
                if (!e.IsOneFile && ReleaseRules.PinnedName(e.Download)?.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) != true) return null;
            }
            else if (e.PinnedVersion != null) return null;
            else if (e.Download != null)
            {
                if (e.Setup != null || ReleaseRules.DownloadUrl(e.Download, "v1.0.0") == null) return null;
            }
            else if (string.IsNullOrWhiteSpace(e.Asset)) return null;
            else if (e.Setup == null ? !(e.Asset.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) || e.Asset.EndsWith(".7z", StringComparison.OrdinalIgnoreCase))
                                : !(e.Asset.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) && PartFiles.SetupIdOk(e.Setup))) return null;
            if (!FolderTokenOk(e.Folder, data: false)) return null;
            if (e.Data != null && !FolderTokenOk(e.Data, data: true)) return null;
            if (e.Needs != null && (!IdRx.IsMatch(e.Needs) || e.Needs == e.Id)) return null;
            if (string.IsNullOrWhiteSpace(e.Check) || !CheckRx.IsMatch(e.Check) || e.Check.Contains("..")) return null;
            if (e.Opens && !e.Check.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return null;
            return e;
        }

        /// <summary>
        /// True for a folder a part may use: roda:&lt;name&gt;, drive:&lt;name&gt; or programs:Spoke-&lt;name&gt; (one folder
        /// name, never a path); for its settings and data only data:Spoke-&lt;name&gt;, so a tick can never reach Roda's own
        /// settings.
        /// </summary>
        public static bool FolderTokenOk(string token, bool data)
        {
            if (string.IsNullOrEmpty(token)) return false;
            int colon = token.IndexOf(':');
            if (colon <= 0) return false;
            string place = token.Substring(0, colon);
            string name = token.Substring(colon + 1);
            if (!FolderNameRx.IsMatch(name) || name.Contains("..") || name.EndsWith(".") || name.EndsWith(" ")) return false;
            bool spokeName = name.StartsWith("Spoke-", StringComparison.Ordinal) && name.Length > "Spoke-".Length;
            if (data) return place == "data" && spokeName;
            switch (place)
            {
                case "roda": return true;
                case "drive": return true;
                case "programs": return spokeName;
                default: return false;
            }
        }

        /// <summary>The full path for a folder token; null when the token breaks the rules or its root is unknown.</summary>
        public static string ResolveFolder(string token, PartPlaces places, bool data = false)
        {
            if (places == null || !FolderTokenOk(token, data)) return null;
            int colon = token.IndexOf(':');
            string place = token.Substring(0, colon);
            string name = token.Substring(colon + 1);
            string root = place switch
            {
                "roda" => places.RodaFolder,
                "drive" => places.DriveRoot,
                "programs" => places.SpokesFolder,
                "data" => places.DataRoot,
                _ => null,
            };
            if (place == "programs")
                return string.IsNullOrEmpty(places.SpokesFolder) ? null : Path.Combine(places.SpokesFolder, name.Substring("Spoke-".Length));
            return string.IsNullOrEmpty(root) ? null : Path.Combine(root, name);
        }

        /// <summary>2771B: where a Spoke went before, %LOCALAPPDATA%\Programs\Spoke-&lt;name&gt;; null for any other part.</summary>
        public static string OldSpokeFolder(string token, PartPlaces places)
        {
            if (places == null || string.IsNullOrEmpty(places.ProgramsFolder) || !FolderTokenOk(token, data: false)) return null;
            if (!token.StartsWith("programs:", StringComparison.Ordinal)) return null;
            return Path.Combine(places.ProgramsFolder, token.Substring("programs:".Length));
        }

        /// <summary>2623B: true when the list says the part fits this Roda (no limits: every Roda).</summary>
        public static bool FitsRoda(PartEntry e, Version roda)
        {
            if (e == null) return false;
            if (roda == null) return e.MinRoda == null && e.MaxRoda == null;
            if (e.MinRoda != null && roda.CompareTo(e.MinRoda) < 0) return false;
            if (e.MaxRoda != null && roda.CompareTo(e.MaxRoda) > 0) return false;
            return true;
        }

        /// <summary>
        /// 2626A: reads a part release's part.json. Returns whether it fits this Roda, and whether a newer Roda would
        /// fit it (false for a release that speaks only channels this Roda has outgrown). A missing or unreadable
        /// part.json fits.
        /// </summary>
        public static (bool fits, bool newerRodaFits) FitsRelease(string partJson, Version roda, int channel = ChannelVersion)
        {
            if (string.IsNullOrWhiteSpace(partJson)) return (true, false);
            try
            {
                using var doc = JsonDocument.Parse(partJson);
                var r = doc.RootElement;
                if (r.ValueKind != JsonValueKind.Object) return (true, false);
                var min = UpdateRules.ParseVersion(Str(r, "minRoda"));
                if (min != null && (roda == null || roda.CompareTo(min) < 0)) return (false, true);
                if (r.TryGetProperty("channels", out var ch) && ch.ValueKind == JsonValueKind.Array)
                {
                    var channels = ch.EnumerateArray().Where(c => c.TryGetInt32(out _)).Select(c => c.GetInt32()).ToList();
                    if (channels.Count > 0 && !channels.Contains(channel)) return (false, channels.Max() > channel);
                }
                return (true, false);
            }
            catch (JsonException)
            {
                return (true, false);
            }
        }

        internal static string Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(v.GetString()) ? v.GetString() : null;
    }
}
