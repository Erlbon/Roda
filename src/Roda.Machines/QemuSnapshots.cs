// Roda addition (10 Dec 2026, 2616A). Licensed under the Apache License 2.0, like the rest of this tree.
// Snapshots live inside the machine's qcow2 disk. Their list comes as JSON from qemu-img info (machine off) or from
// QMP query-block (machine running); both give the same "snapshots" array. Roda names a snapshot with a plain tag
// (roda-20261210-140512) and keeps the name typed for it in machine.json, so any name can be typed and Rename works
// (qcow2 snapshots cannot be renamed).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json.Nodes;

namespace Roda.Machines
{
    public sealed class QemuSnapshot
    {
        public string Id { get; set; }
        public string Tag { get; set; }

        /// <summary>The name shown: the one typed in Roda, else the tag.</summary>
        public string Name { get; set; }

        /// <summary>Size of the running state kept with it; 0 for a disk-only snapshot (taken while off).</summary>
        public long VmStateSize { get; set; }

        public DateTime Taken { get; set; }

        public bool HasRunningState => VmStateSize > 0;

        public override string ToString() => $"{Tag} {Name} {Taken:yyyy-MM-dd HH:mm}";
    }

    public static class QemuSnapshots
    {
        /// <summary>Reads the "snapshots" array of an image's information (qemu-img info --output=json, or one
        /// entry's "inserted"/"image" of query-block). Newest first. Names from <paramref name="names"/>.</summary>
        public static List<QemuSnapshot> FromImageInfo(JsonNode image, IDictionary<string, string> names = null)
        {
            var list = new List<QemuSnapshot>();
            if (image?["snapshots"] is not JsonArray array) return list;
            foreach (var s in array)
            {
                if (s == null) continue;
                string tag = (string)s["name"] ?? "";
                long seconds = Number(s["date-sec"]);
                var snap = new QemuSnapshot
                {
                    Id = s["id"]?.ToString() ?? "",
                    Tag = tag,
                    VmStateSize = Number(s["vm-state-size"]),
                    Taken = DateTimeOffset.FromUnixTimeSeconds(seconds).LocalDateTime,
                };
                snap.Name = names != null && names.TryGetValue(tag, out var n) && !string.IsNullOrWhiteSpace(n) ? n : tag;
                list.Add(snap);
            }
            return list.OrderByDescending(s => s.Taken).ThenByDescending(s => s.Id, StringComparer.Ordinal).ToList();
        }

        /// <summary>The disk's list, where a snapshot holds the running state when any of the machine's images keeps
        /// it under the same tag: QEMU writes the running state into one drive only, and on a modern machine that is
        /// often the UEFI settings store, not the disk (seen 10 Dec 2026).</summary>
        public static List<QemuSnapshot> FromImages(JsonNode disk, IEnumerable<JsonNode> others, IDictionary<string, string> names = null)
        {
            var list = FromImageInfo(disk, names);
            foreach (var other in others ?? Enumerable.Empty<JsonNode>())
            {
                foreach (var s in FromImageInfo(other))
                {
                    var mine = list.FirstOrDefault(x => x.Tag == s.Tag);
                    if (mine != null && s.VmStateSize > mine.VmStateSize) mine.VmStateSize = s.VmStateSize;
                }
            }
            return list;
        }

        /// <summary>The disk's image in QMP query-block's answer (the drive called disk0).</summary>
        public static JsonNode DiskImageFromQueryBlock(JsonNode queryBlock) => ImagesFromQueryBlock(queryBlock).disk;

        /// <summary>The disk's image and the other drives' images in QMP query-block's answer.</summary>
        public static (JsonNode disk, List<JsonNode> others) ImagesFromQueryBlock(JsonNode queryBlock)
        {
            JsonNode disk = null;
            var others = new List<JsonNode>();
            if (queryBlock is not JsonArray devices) return (null, others);
            foreach (var d in devices)
            {
                var image = d?["inserted"]?["image"];
                if (image == null) continue;
                if ((string)d["device"] == "disk0") disk = image;
                else others.Add(image);
            }
            return (disk, others);
        }

        private static long Number(JsonNode n)
        {
            if (n == null) return 0;
            try { return n.GetValue<long>(); }
            catch { return long.TryParse(n.ToString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long v) ? v : 0; }
        }

        /// <summary>A tag for a new snapshot: roda-yyyyMMdd-HHmmss, with -2, -3 when taken.</summary>
        public static string NewTag(DateTime now, IEnumerable<string> taken)
        {
            var set = new HashSet<string>(taken ?? Enumerable.Empty<string>(), StringComparer.Ordinal);
            string tag = "roda-" + now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture);
            if (!set.Contains(tag)) return tag;
            for (int i = 2; ; i++) if (!set.Contains($"{tag}-{i}")) return $"{tag}-{i}";
        }

        /// <summary>HMP savevm/loadvm/delvm print nothing when they work, and an error line when not.</summary>
        public static string HmpFailure(string output)
        {
            string text = (output ?? "").Trim();
            return text.Length == 0 ? null : text;
        }
    }
}
