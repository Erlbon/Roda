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

        /// <summary>gdu's command line, as Ianitor's disk space GUI gives it: no screen (-n), no progress (-p), the lean export
        /// (--ianitor; the file table as administrator, else a walk of the folders) to a file.</summary>
        public static string GduArgs(string driveRoot, string outJson) => $"-n -p --ianitor -o \"{outJson}\" {DriveArg(driveRoot)}";

        // a root ending in \ before a closing quote would escape the quote: C:\ goes without quotes (a root has no space)
        private static string DriveArg(string driveRoot) => driveRoot.Substring(0, 2) + "\\";

        /// <summary>Reads gdu's export, [1, 2, {meta}, [{root}, entries...]], where a folder is [ {its line}, entries... ] and a
        /// file is {its line}. Null when it cannot be read.</summary>
        public static DiskEntry ReadGdu(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json ?? "", new JsonDocumentOptions { MaxDepth = 1024 });
                var r = doc.RootElement;
                if (r.ValueKind != JsonValueKind.Array || r.GetArrayLength() < 4) return null;
                var root = r[3];
                if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0) return null;
                string name = Str(root[0], "name") ?? "";
                return ReadFolder(root, null, name, name);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static DiskEntry ReadFolder(JsonElement folder, DiskEntry parent, string name, string path)
        {
            var line = folder[0];
            var entry = new DiskEntry { Name = name, Path = path, IsFolder = true, Parent = parent, Size = Num(line, "gdu_dsize") ?? Num(line, "dsize") ?? 0 };
            for (int i = 1; i < folder.GetArrayLength(); i++)
            {
                var child = folder[i];
                if (child.ValueKind == JsonValueKind.Array && child.GetArrayLength() > 0)
                {
                    string n = Str(child[0], "name") ?? "";
                    entry.Children.Add(ReadFolder(child, entry, n, System.IO.Path.Combine(path, n)));
                }
                else if (child.ValueKind == JsonValueKind.Object)
                {
                    string n = Str(child, "name") ?? "";
                    bool lump = child.TryGetProperty("ianitor_lump", out var l) && l.ValueKind == JsonValueKind.True;
                    entry.Children.Add(new DiskEntry
                    {
                        Name = n,
                        Path = lump ? path : System.IO.Path.Combine(path, n),
                        Size = Num(child, "dsize") ?? 0,
                        IsSmallFiles = lump,
                        Parent = entry,
                    });
                }
            }
            entry.Children.Sort((a, b) => b.Size.CompareTo(a.Size));
            return entry;
        }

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

        private static long? Num(JsonElement e, string name) =>
            e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.TryGetInt64(out long n) ? n : null;
    }
}
