// Roda addition (20 Dec 2026, Milestone A phone backups, cards 3870A-3877A). Licensed under the Apache License 2.0.
// Pure domain types, provider seam (3877A), path/skip rules, stat parser, and plain-English summary.html generator
// for everyday user phone backups (not forensic imaging).
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.Json.Serialization;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    /// <summary>Categories a user can include in a phone backup (3873A).</summary>
    [Flags]
    public enum PhoneBackupCategory
    {
        None = 0,
        Photos = 1 << 0,
        DownloadsAndDocuments = 1 << 1,
        Contacts = 1 << 2,
        Messages = 1 << 3,
        CallHistory = 1 << 4,
        AppList = 1 << 5,

        /// <summary>3873A: everything readable is included by default.</summary>
        AllDefault = Photos | DownloadsAndDocuments | Contacts | Messages | CallHistory | AppList,

        /// <summary>Storage-only categories (Slice 1, and zero-setup MTP fallback 3874A).</summary>
        StorageOnly = Photos | DownloadsAndDocuments,
    }

    public enum PhoneBackupFileStatus
    {
        Copied,
        HardLinked,
        Resumed,
        Skipped,
        Failed,
    }

    public enum PhoneBackupSnapshotMode
    {
        /// <summary>NTFS: dated snapshot folders with hard-linked unchanged files (3875A).</summary>
        HardLinkedSnapshot,

        /// <summary>exFAT / FAT32 fallback: flat Files mirror with _Replaced history (3875A).</summary>
        FlatMirror,
    }

    /// <summary>One plain-English limitation shown upfront and inside summary.html (3876A).</summary>
    public sealed class PhoneBackupLimit
    {
        public string Title { get; init; }
        public string Detail { get; init; }
    }

    /// <summary>A file discovered on the phone ready to be backed up.</summary>
    public sealed class PhoneRemoteFile
    {
        /// <summary>Provider-specific source path (e.g. "/sdcard/DCIM/Camera/IMG_001.jpg").</summary>
        public string SourcePath { get; init; }

        /// <summary>Clean relative path inside the backup folder (forward slashes, e.g. "Photos/DCIM/Camera/IMG_001.jpg").</summary>
        public string RelativePath { get; init; }

        public PhoneBackupCategory Category { get; init; }
        public long Size { get; init; }
        public DateTime ModifiedUtc { get; init; }
    }

    /// <summary>Result of probing a connected phone before running a backup.</summary>
    public sealed class PhoneBackupProbe
    {
        public bool Ready { get; init; }
        public string PhoneName { get; init; }
        public string PhoneId { get; init; }
        public string ProviderId { get; init; }
        public PhoneBackupCategory AvailableCategories { get; init; }
        public string ReasonIfNotReady { get; init; }
    }

    /// <summary>Options for one backup run.</summary>
    public sealed class PhoneBackupOptions
    {
        /// <summary>Root folder for all phone backups (default: RodaDrive.PhoneBackups, 3872A).</summary>
        public string BackupRoot { get; init; }

        /// <summary>The phone's display name (used for the subfolder and summary report).</summary>
        public string PhoneName { get; init; }

        /// <summary>Stable identifier for the phone (serial or device id).</summary>
        public string PhoneId { get; init; }

        /// <summary>Categories requested by the user (default: AllDefault, 3873A).</summary>
        public PhoneBackupCategory Categories { get; init; } = PhoneBackupCategory.AllDefault;

        /// <summary>Override UTC timestamp (for deterministic tests).</summary>
        public DateTime? UtcNow { get; init; }

        /// <summary>Override NTFS check (for testing exFAT/FAT32 FlatMirror fallback on NTFS drives).</summary>
        public Func<string, bool> IsNtfsVolume { get; init; }
    }

    /// <summary>Live progress reported to the Phone room UI during a backup.</summary>
    public sealed class PhoneBackupProgress
    {
        public string Phase { get; init; }
        public string CurrentFile { get; init; }
        public int CompletedFiles { get; init; }
        public int TotalFiles { get; init; }
        public long CompletedBytes { get; init; }
        public long TotalBytes { get; init; }
        public int HardLinkedFiles { get; init; }
        public int ResumedFiles { get; init; }
        public int SkippedFiles { get; init; }

        public double Fraction => TotalFiles > 0 ? Math.Min(1.0, (double)CompletedFiles / TotalFiles) : 0.0;
    }

    /// <summary>One entry recorded in backup-manifest.json (3875A).</summary>
    public sealed class PhoneBackupFileEntry
    {
        public string RelativePath { get; set; }
        public PhoneBackupCategory Category { get; set; }
        public long Size { get; set; }
        public DateTime ModifiedUtc { get; set; }
        public string Sha256 { get; set; }
        public PhoneBackupFileStatus Status { get; set; }
        public string Note { get; set; }
    }

    /// <summary>Manifest written to backup-manifest.json for resumability, incremental diffing, and verification (3875A).</summary>
    public sealed class PhoneBackupManifest
    {
        public int FormatVersion { get; set; } = 1;
        public string PhoneName { get; set; }
        public string PhoneId { get; set; }
        public string ProviderId { get; set; }
        public PhoneBackupSnapshotMode Mode { get; set; }
        public DateTime StartedUtc { get; set; }
        public DateTime? CompletedUtc { get; set; }
        public bool Complete { get; set; }
        public PhoneBackupCategory RequestedCategories { get; set; }
        public PhoneBackupCategory CoveredCategories { get; set; }
        public List<PhoneBackupLimit> Limits { get; set; } = new List<PhoneBackupLimit>();
        public List<PhoneBackupFileEntry> Files { get; set; } = new List<PhoneBackupFileEntry>();

        [JsonIgnore]
        public int CopiedCount => Files.Count(f => f.Status == PhoneBackupFileStatus.Copied);

        [JsonIgnore]
        public int HardLinkedCount => Files.Count(f => f.Status == PhoneBackupFileStatus.HardLinked);

        [JsonIgnore]
        public int ResumedCount => Files.Count(f => f.Status == PhoneBackupFileStatus.Resumed);

        [JsonIgnore]
        public int SkippedCount => Files.Count(f => f.Status == PhoneBackupFileStatus.Skipped);

        [JsonIgnore]
        public int FailedCount => Files.Count(f => f.Status == PhoneBackupFileStatus.Failed);

        [JsonIgnore]
        public long SavedBytes => Files
            .Where(f => f.Status == PhoneBackupFileStatus.Copied || f.Status == PhoneBackupFileStatus.HardLinked || f.Status == PhoneBackupFileStatus.Resumed)
            .Sum(f => f.Size);
    }

    /// <summary>Outcome of a completed or interrupted backup run.</summary>
    public sealed class PhoneBackupRunResult
    {
        public string PhoneFolder { get; init; }
        public string SnapshotFolder { get; init; }
        public string ManifestPath { get; init; }
        public string SummaryPath { get; init; }
        public PhoneBackupManifest Manifest { get; init; }
        public bool ResumedPreviousRun { get; init; }
    }

    /// <summary>Outcome of verifying a snapshot against its backup-manifest.json (3875A).</summary>
    public sealed class PhoneBackupVerifyResult
    {
        public string SnapshotFolder { get; init; }
        public int CheckedFiles { get; init; }
        public int OkFiles { get; init; }
        public List<string> MissingFiles { get; init; } = new List<string>();
        public List<string> MismatchedFiles { get; init; } = new List<string>();

        public bool AllOk => MissingFiles.Count == 0 && MismatchedFiles.Count == 0;
    }

    /// <summary>
    /// 3877A: clean provider seam for user phone backups.
    /// Slice 1 implements Android ADB; Slice 4 adds zero-setup Windows MTP (3874A); future candidate A7 plugs in iOS
    /// (libimobiledevice / idevicebackup2 as an optional LGPL-separated part/Spoke) without touching the UI or engine.
    /// </summary>
    public interface IPhoneBackupProvider
    {
        string Id { get; }
        string DisplayName { get; }
        bool RequiresSetup { get; }
        PhoneBackupCategory SupportedCategories { get; }
        IReadOnlyList<PhoneBackupLimit> Limits { get; }

        Task<PhoneBackupProbe> ProbeAsync(CancellationToken cancel = default);

        Task<IReadOnlyList<PhoneRemoteFile>> ListFilesAsync(
            string phoneId,
            PhoneBackupCategory categories,
            CancellationToken cancel = default);

        /// <summary>Copies one file from the phone to <paramref name="localPartPath"/>. Returns true on success.</summary>
        Task<bool> PullFileAsync(
            string phoneId,
            PhoneRemoteFile file,
            string localPartPath,
            CancellationToken cancel = default);

        /// <summary>Exports structured data (Contacts, Messages, Call history, App list) as ready-to-save files (Slice 2).</summary>
        Task<IReadOnlyList<PhoneStructuredExport>> ExportStructuredAsync(
            string phoneId,
            string phoneName,
            PhoneBackupCategory categories,
            CancellationToken cancel = default);
    }

    /// <summary>Pure path, exclusion, and formatting rules for phone backups (tested without a phone).</summary>
    public static class PhoneBackupRules
    {
        public const string ManifestFileName = "backup-manifest.json";
        public const string SummaryFileName = "summary.html";
        public const string PartSuffix = ".roda-part";

        /// <summary>3876A: plain-English limits for stock Android over USB/Wi-Fi (zero engine jargon).</summary>
        public static readonly IReadOnlyList<PhoneBackupLimit> StockAndroidLimits = new[]
        {
            new PhoneBackupLimit
            {
                Title = "App sign-ins and passwords",
                Detail = "Android keeps account logins and saved sessions locked to the phone.",
            },
            new PhoneBackupLimit
            {
                Title = "Encrypted chats (WhatsApp, Signal, and similar)",
                Detail = "Chat apps store their history in locked private folders. Use each app's own backup if you need its chat history.",
            },
            new PhoneBackupLimit
            {
                Title = "Private app data and game saves",
                Detail = "Settings and progress stored inside individual apps cannot be read over a cable on a normal Android phone.",
            },
        };

        private static readonly HashSet<string> ReservedWindowsNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "CON", "PRN", "AUX", "NUL",
            "COM1", "COM2", "COM3", "COM4", "COM5", "COM6", "COM7", "COM8", "COM9",
            "LPT1", "LPT2", "LPT3", "LPT4", "LPT5", "LPT6", "LPT7", "LPT8", "LPT9",
        };

        private static readonly char[] InvalidFileChars = Path.GetInvalidFileNameChars()
            .Concat(new[] { ':', '*', '?', '"', '<', '>', '|' })
            .Distinct()
            .ToArray();

        /// <summary>True when a file path is cache or thumbnail junk that should be skipped by default (3873A).</summary>
        public static bool ShouldSkip(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath)) return true;
            string norm = relativePath.Replace('\\', '/');
            string[] parts = norm.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (parts.Length == 0) return true;

            foreach (string seg in parts)
            {
                if (seg.Equals(".thumbnails", StringComparison.OrdinalIgnoreCase)) return true;
                if (seg.Equals(".thumbdata", StringComparison.OrdinalIgnoreCase)) return true;
                if (seg.Equals("cache", StringComparison.OrdinalIgnoreCase)) return true;
                if (seg.Equals("code_cache", StringComparison.OrdinalIgnoreCase)) return true;
            }

            string file = parts[parts.Length - 1];
            if (file.StartsWith(".thumbdata", StringComparison.OrdinalIgnoreCase)) return true;
            if (file.EndsWith(".tmp", StringComparison.OrdinalIgnoreCase)) return true;
            if (file.EndsWith(PartSuffix, StringComparison.OrdinalIgnoreCase)) return true;
            if (file.Equals(".nomedia", StringComparison.OrdinalIgnoreCase)) return true;
            return false;
        }

        /// <summary>Sanitizes a phone name or single path segment for Windows NTFS/exFAT.</summary>
        public static string SafeSegment(string name, string fallback = "Phone")
        {
            if (string.IsNullOrWhiteSpace(name)) return fallback;
            var sb = new StringBuilder(name.Length);
            foreach (char c in name.Trim())
                sb.Append(Array.IndexOf(InvalidFileChars, c) >= 0 || c < ' ' ? '_' : c);
            string clean = sb.ToString().Trim(' ', '.');
            if (clean.Length == 0 || clean == "." || clean == "..") return fallback;
            string stem = clean.Contains('.') ? clean.Substring(0, clean.IndexOf('.')) : clean;
            if (ReservedWindowsNames.Contains(stem)) clean = "_" + clean;
            return clean;
        }

        /// <summary>
        /// Converts a relative path (forward slashes) into a safe Windows relative path under a root folder.
        /// Returns null when the path is empty or attempts traversal ("..").
        /// </summary>
        public static string SafeRelativeWindowsPath(string relativePath)
        {
            if (string.IsNullOrWhiteSpace(relativePath)) return null;
            string norm = relativePath.Replace('\\', '/').TrimStart('/');
            string[] rawParts = norm.Split('/', StringSplitOptions.RemoveEmptyEntries);
            if (rawParts.Length == 0) return null;
            var safe = new List<string>(rawParts.Length);
            foreach (string part in rawParts)
            {
                if (part == "." || part == "..") return null;
                safe.Add(SafeSegment(part, "_"));
            }
            return Path.Combine(safe.ToArray());
        }

        /// <summary>Plain-English label for a category (zero engine words).</summary>
        public static string CategoryLabel(PhoneBackupCategory category) => category switch
        {
            PhoneBackupCategory.Photos => "Photos & videos",
            PhoneBackupCategory.DownloadsAndDocuments => "Downloads & documents",
            PhoneBackupCategory.Contacts => "Contacts",
            PhoneBackupCategory.Messages => "Messages (SMS & MMS)",
            PhoneBackupCategory.CallHistory => "Call history",
            PhoneBackupCategory.AppList => "List of installed apps",
            _ => "Other files",
        };

        /// <summary>Human-readable size ("14.2 GB", "840 KB").</summary>
        public static string FormatBytes(long bytes)
        {
            if (bytes < 0) bytes = 0;
            string[] units = { "B", "KB", "MB", "GB", "TB" };
            double value = bytes;
            int unit = 0;
            while (value >= 1024 && unit < units.Length - 1) { value /= 1024.0; unit++; }
            return unit == 0
                ? $"{bytes.ToString(CultureInfo.InvariantCulture)} B"
                : $"{value.ToString(value >= 10 ? "0.0" : "0.00", CultureInfo.InvariantCulture)} {units[unit]}";
        }
    }

    /// <summary>Parses "stat -c '%s|%Y|%n'" output from Android's toybox/busybox shell. Pure (tested without adb).</summary>
    public static class PhoneBackupParse
    {
        public static IReadOnlyList<PhoneRemoteFile> ParseStatLines(
            string output,
            string remoteRoot,
            string categoryFolder,
            PhoneBackupCategory category)
        {
            var results = new List<PhoneRemoteFile>();
            if (string.IsNullOrWhiteSpace(output)) return results;
            string rootPrefix = (remoteRoot ?? "").TrimEnd('/') + "/";

            foreach (string raw in output.Replace("\r\n", "\n").Split('\n'))
            {
                string line = raw.Trim();
                if (line.Length == 0) continue;
                int p1 = line.IndexOf('|');
                if (p1 <= 0) continue;
                int p2 = line.IndexOf('|', p1 + 1);
                if (p2 <= p1 + 1 || p2 >= line.Length - 1) continue;

                if (!long.TryParse(line.Substring(0, p1), NumberStyles.Integer, CultureInfo.InvariantCulture, out long size) || size < 0)
                    continue;
                if (!long.TryParse(line.Substring(p1 + 1, p2 - p1 - 1), NumberStyles.Integer, CultureInfo.InvariantCulture, out long epoch))
                    continue;

                string sourcePath = line.Substring(p2 + 1);
                if (!sourcePath.StartsWith("/", StringComparison.Ordinal)) continue;

                string subPath = sourcePath.StartsWith(rootPrefix, StringComparison.Ordinal)
                    ? sourcePath.Substring(rootPrefix.Length)
                    : sourcePath.TrimStart('/');
                if (string.IsNullOrWhiteSpace(subPath)) continue;

                string relative = string.IsNullOrWhiteSpace(categoryFolder)
                    ? subPath
                    : categoryFolder.Trim('/') + "/" + subPath;

                if (PhoneBackupRules.ShouldSkip(relative)) continue;

                DateTime modifiedUtc = epoch > 0
                    ? DateTimeOffset.FromUnixTimeSeconds(epoch).UtcDateTime
                    : DateTime.UnixEpoch;

                results.Add(new PhoneRemoteFile
                {
                    SourcePath = sourcePath,
                    RelativePath = relative,
                    Category = category,
                    Size = size,
                    ModifiedUtc = modifiedUtc,
                });
            }
            return results;
        }
    }

    /// <summary>Generates the standalone plain-English summary.html written inside every backup (3876A).</summary>
    public static class PhoneBackupSummary
    {
        public static string RenderHtml(PhoneBackupManifest manifest)
        {
            if (manifest == null) throw new ArgumentNullException(nameof(manifest));
            string phone = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(manifest.PhoneName) ? "Your phone" : manifest.PhoneName);
            string when = (manifest.CompletedUtc ?? manifest.StartedUtc).ToLocalTime().ToString("dd MMM yyyy, HH:mm", CultureInfo.InvariantCulture);
            string statusText = manifest.Complete ? "Completed" : "Paused — safe to resume next time";
            int savedCount = manifest.CopiedCount + manifest.HardLinkedCount + manifest.ResumedCount;

            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\">");
            sb.AppendLine($"<title>Phone backup — {phone}</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("body{margin:0;padding:28px;background:#E2E4E8;color:#1D2330;font-family:'Jost','Segoe UI',system-ui,sans-serif;font-size:14px;line-height:1.5;}");
            sb.AppendLine(".wrap{max-width:760px;margin:0 auto;background:#F2F3F5;border:1px solid #8E949C;padding:22px 26px;}");
            sb.AppendLine("h1{margin:0 0 4px;font-size:24px;}h2{margin:18px 0 6px;font-size:15px;border-bottom:1px solid #8E949C;padding-bottom:4px;}");
            sb.AppendLine(".meta{color:#5A616C;font-size:12px;margin-bottom:14px;}.rule{height:3px;border-top:1px solid #8E949C;border-bottom:1px solid #B4B9C1;margin:12px 0;}");
            sb.AppendLine("table{width:100%;border-collapse:collapse;font-size:13px;}th,td{text-align:left;padding:6px 8px;border-bottom:1px solid #CFD2D7;}th{font-weight:600;color:#5A616C;}");
            sb.AppendLine(".limits{background:#E9EBEE;border-left:3px solid #3C5F86;padding:10px 14px;margin-top:12px;}.limits li{margin:4px 0;}");
            sb.AppendLine(".note{color:#5A616C;font-size:12px;margin-top:16px;}");
            sb.AppendLine("</style></head><body><div class=\"wrap\">");
            sb.AppendLine($"<h1>Phone backup: {phone}</h1>");
            sb.AppendLine($"<div class=\"meta\">{WebUtility.HtmlEncode(when)} · {WebUtility.HtmlEncode(statusText)} · {savedCount.ToString(CultureInfo.InvariantCulture)} files saved ({WebUtility.HtmlEncode(PhoneBackupRules.FormatBytes(manifest.SavedBytes))})</div>");
            sb.AppendLine("<div class=\"rule\"></div>");

            sb.AppendLine("<h2>Summary</h2>");
            sb.AppendLine("<table><thead><tr><th>Category</th><th>Files saved</th><th>Size</th><th>Skipped / failed</th></tr></thead><tbody>");
            foreach (PhoneBackupCategory cat in new[]
            {
                PhoneBackupCategory.Photos,
                PhoneBackupCategory.DownloadsAndDocuments,
                PhoneBackupCategory.Contacts,
                PhoneBackupCategory.Messages,
                PhoneBackupCategory.CallHistory,
                PhoneBackupCategory.AppList,
            })
            {
                var items = manifest.Files.Where(f => f.Category == cat).ToList();
                if (items.Count == 0 && (manifest.RequestedCategories & cat) == 0) continue;
                int ok = items.Count(f => f.Status == PhoneBackupFileStatus.Copied || f.Status == PhoneBackupFileStatus.HardLinked || f.Status == PhoneBackupFileStatus.Resumed);
                long bytes = items.Where(f => f.Status == PhoneBackupFileStatus.Copied || f.Status == PhoneBackupFileStatus.HardLinked || f.Status == PhoneBackupFileStatus.Resumed).Sum(f => f.Size);
                int issues = items.Count(f => f.Status == PhoneBackupFileStatus.Skipped || f.Status == PhoneBackupFileStatus.Failed);
                sb.AppendLine($"<tr><td>{WebUtility.HtmlEncode(PhoneBackupRules.CategoryLabel(cat))}</td><td>{ok.ToString(CultureInfo.InvariantCulture)}</td><td>{WebUtility.HtmlEncode(PhoneBackupRules.FormatBytes(bytes))}</td><td>{issues.ToString(CultureInfo.InvariantCulture)}</td></tr>");
            }
            sb.AppendLine("</tbody></table>");

            var problemFiles = manifest.Files.Where(f => f.Status == PhoneBackupFileStatus.Skipped || f.Status == PhoneBackupFileStatus.Failed).ToList();
            if (problemFiles.Count > 0)
            {
                sb.AppendLine("<h2>Items not copied</h2><ul>");
                foreach (var item in problemFiles.Take(50))
                {
                    string reason = string.IsNullOrWhiteSpace(item.Note) ? "Could not be read from the phone" : item.Note;
                    sb.AppendLine($"<li><strong>{WebUtility.HtmlEncode(item.RelativePath)}</strong> — {WebUtility.HtmlEncode(reason)}</li>");
                }
                if (problemFiles.Count > 50)
                    sb.AppendLine($"<li>...and {(problemFiles.Count - 50).ToString(CultureInfo.InvariantCulture)} more items.</li>");
                sb.AppendLine("</ul>");
            }

            sb.AppendLine("<h2>What is not included</h2>");
            sb.AppendLine("<div class=\"limits\"><ul>");
            var limits = manifest.Limits != null && manifest.Limits.Count > 0
                ? manifest.Limits
                : PhoneBackupRules.StockAndroidLimits.ToList();
            foreach (var limit in limits)
            {
                sb.AppendLine($"<li><strong>{WebUtility.HtmlEncode(limit.Title)}:</strong> {WebUtility.HtmlEncode(limit.Detail)}</li>");
            }
            sb.AppendLine("</ul></div>");

            sb.AppendLine($"<div class=\"note\">New files copied: {manifest.CopiedCount.ToString(CultureInfo.InvariantCulture)} · Unchanged files kept from previous backup: {(manifest.HardLinkedCount + manifest.ResumedCount).ToString(CultureInfo.InvariantCulture)} · Every saved file can be opened directly in this folder.</div>");
            sb.AppendLine("</div></body></html>");
            return sb.ToString();
        }
    }
}
