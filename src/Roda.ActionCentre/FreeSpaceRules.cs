// Roda addition (14 Dec 2026, 3070B 3071B 3072A 3073B 3074A). Licensed under the Apache License 2.0, like the rest of
// this tree. The rules behind "Free up space" (FreeSpaceWindow), free of windows and processes so they can be tested:
// PEroxide's list of items and its result (Erlbon/Ianitor, peroxide/peroxide.py), and gdu's lean export
// (Erlbon/gdu, docs/lean-export.md) read into a tree of folders.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Roda.ActionCentre
{
    /// <summary>One kind of junk PEroxide can clean (its "list"), with what the last look found.</summary>
    public sealed class CleanItem
    {
        public string Id { get; init; }
        public string Group { get; init; }
        public string Note { get; init; }
        public bool DefaultOn { get; init; }
        public long Bytes { get; set; }
        /// <summary>3073B: true when part of it lies in Windows' own folders, which the look cannot read without an
        /// administrator; more may be found when Clean runs.</summary>
        public bool NeedsAdministrator => FreeSpaceRules.AdministratorItems.Contains(Id);
    }

    /// <summary>What one PEroxide run (look or clean) reported.</summary>
    public sealed class CleanResult
    {
        public long TotalBytes { get; init; }
        public IReadOnlyDictionary<string, long> Bytes { get; init; }
        public int Errors { get; init; }
    }

    /// <summary>A folder or file in gdu's export; "small files" stands for the files too small to list one by one.</summary>
    public sealed class DiskEntry
    {
        public string Name { get; init; }
        public string Path { get; init; }
        public long Size { get; init; }
        public bool IsFolder { get; init; }
        public bool IsSmallFiles { get; init; }
        public DiskEntry Parent { get; init; }
        /// <summary>Biggest first.</summary>
        public List<DiskEntry> Children { get; } = new List<DiskEntry>();
    }

    public static class FreeSpaceRules
    {
        /// <summary>The items that reach into Windows' own folders (its temporary folder, update downloads, servicing
        /// logs, Delivery Optimization, Defender, every user's Recycle Bin): their size grows once an administrator runs it.</summary>
        public static readonly IReadOnlyCollection<string> AdministratorItems = new HashSet<string>(StringComparer.Ordinal)
        {
            "system.tmp", "system.logs", "peroxide.update_download", "peroxide.delivery_optimization", "peroxide.cbs_logs",
            "peroxide.recycle_bin", "windows_defender.temp", "windows_defender.backup", "windows_defender.logs",
        };

        /// <summary>Reads "peroxide.py list": [{"id", "group", "default", "note"}, ...]. Empty when it cannot be read.</summary>
        public static List<CleanItem> ReadItems(string listJson)
        {
            var items = new List<CleanItem>();
            try
            {
                using var doc = JsonDocument.Parse(listJson ?? "");
                if (doc.RootElement.ValueKind != JsonValueKind.Array) return items;
                foreach (var e in doc.RootElement.EnumerateArray())
                {
                    string id = Str(e, "id");
                    if (id == null) continue;
                    items.Add(new CleanItem
                    {
                        Id = id,
                        Group = Str(e, "group") ?? "Other",
                        Note = Str(e, "note") ?? id,
                        DefaultOn = e.TryGetProperty("default", out var d) && d.ValueKind == JsonValueKind.True,
                    });
                }
            }
            catch (JsonException) { }
            return items;
        }

        /// <summary>The newest {"ev":"item","n","of","id"} line of PEroxide's progress.jsonl: item n of "of" has started.
        /// Null when there is none yet. A half-written last line is ignored.</summary>
        public static (int N, int Of, string Id)? ReadProgress(string jsonl)
        {
            (int, int, string)? last = null;
            foreach (string line in (jsonl ?? "").Split('\n'))
            {
                try
                {
                    using var doc = JsonDocument.Parse(line);
                    var e = doc.RootElement;
                    if (Str(e, "ev") == "item" && e.TryGetProperty("n", out var n) && n.TryGetInt32(out int nn)
                        && e.TryGetProperty("of", out var of) && of.TryGetInt32(out int total) && total > 0)
                        last = (nn, total, Str(e, "id"));
                }
                catch (JsonException) { }
            }
            return last;
        }

        /// <summary>Reads the result file of "peroxide.py run" (--out); null when it cannot be read.</summary>
        public static CleanResult ReadResult(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json ?? "");
                var r = doc.RootElement;
                if (r.ValueKind != JsonValueKind.Object) return null;
                var bytes = new Dictionary<string, long>(StringComparer.Ordinal);
                if (r.TryGetProperty("options", out var opts) && opts.ValueKind == JsonValueKind.Object)
                    foreach (var o in opts.EnumerateObject())
                        if (o.Value.ValueKind == JsonValueKind.Object && o.Value.TryGetProperty("bytes", out var b) && b.TryGetInt64(out long n))
                            bytes[o.Name] = n;
                return new CleanResult
                {
                    TotalBytes = r.TryGetProperty("total_bytes", out var t) && t.TryGetInt64(out long total) ? total : bytes.Values.Sum(),
                    Bytes = bytes,
                    Errors = r.TryGetProperty("errors", out var er) && er.TryGetInt32(out int errors) ? errors : 0,
                };
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>The command line for PEroxide's look (mode "preview") or clean (mode "clean") of the running Windows.</summary>
        public static string PeroxideArgs(string script, string mode, IEnumerable<string> ids, string driveRoot, string work, string outJson) =>
            $"-I \"{script}\" run --live --target {DriveArg(driveRoot)} --mode {mode} --opts {string.Join(",", ids)} --work \"{work}\" --out \"{outJson}\"";

        /// <summary>gdu's command line: no screen (-n), the lean export (--ianitor; the file table as administrator, else a walk
        /// of the folders) to a file. Without -p a gdu newer than ianitor-2026-12-09 says how much it has counted.</summary>
        public static string GduArgs(string driveRoot, string outJson) => $"-n --ianitor -o \"{outJson}\" {DriveArg(driveRoot)}";

        /// <summary>How far the folder count is, from gdu's line {"counted":bytes} against the drive's used space; null for any
        /// other line. Never 100 %: the drive can hold less than gdu counts (hard links), and it is not done until it ends.</summary>
        public static string FolderPercent(string line, long used)
        {
            try
            {
                using var doc = JsonDocument.Parse(line);
                return doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("counted", out var c) && c.TryGetInt64(out long counted)
                    ? $"{Math.Min(99, counted * 100 / used)} %" : null;
            }
            catch (JsonException) { return null; }
        }

        // a root ending in \ before a closing quote would escape the quote: C:\ goes without quotes (a root has no space)
        private static string DriveArg(string driveRoot) => driveRoot.Substring(0, 2) + "\\";

#if !RODAPE
        /// <summary>Reads gdu's export into folders with their paths. Null when it cannot be read.</summary>
        public static DiskEntry ReadGdu(string json)
        {
            var root = GduExport.Read(json ?? "");
            return root == null ? null : ToEntry(root, null, root.Name);
        }

        private static DiskEntry ToEntry(SpaceItem item, DiskEntry parent, string path)
        {
            var entry = new DiskEntry { Name = item.Name, Path = path, Size = item.Size, IsFolder = item.Kind == SpaceKind.Folder, IsSmallFiles = item.Kind == SpaceKind.SmallFiles, Parent = parent };
            foreach (var c in item.Children)
                entry.Children.Add(ToEntry(c, entry, c.Kind == SpaceKind.SmallFiles ? path : System.IO.Path.Combine(path, c.Name)));
            return entry;
        }
#endif

        /// <summary>A size as people read it: 4.2 GB, 830 MB, 12 KB.</summary>
        public static string Size(long bytes)
        {
            var c = CultureInfo.CurrentCulture;
            if (bytes >= 1L << 30) return (bytes / (double)(1L << 30)).ToString(bytes >= 100L << 30 ? "0" : "0.0", c) + " GB";
            if (bytes >= 1L << 20) return (bytes / (double)(1L << 20)).ToString("0", c) + " MB";
            return (bytes > 0 ? Math.Max(1, bytes / 1024) : 0).ToString(c) + " KB";
        }

        private static string Str(JsonElement e, string name) =>
            e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;
    }
}
