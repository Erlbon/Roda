// Roda addition (13 Dec 2026, ROADMAP 1643A, 2923A-2926A). Licensed under the Apache License 2.0.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Roda.Clipboard
{
    public sealed class ClipboardHistoryStore
    {
        public const string CsvFileName = "history.csv";
        public const string BackupFileName = "history.csv.bak";
        public const string TempFileName = "history.csv.tmp";
        public const string BlobsFolderName = "blobs";

        private static readonly string[] Header =
        {
            "id", "kind", "hash", "created_utc", "last_accessed_utc",
            "pinned", "source_app", "size", "blob_file", "preview"
        };

        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);

        private readonly object _gate = new object();
        private readonly List<ClipboardEntry> _entries = new List<ClipboardEntry>();
        private readonly Action<string>? _logWarning;
        private UndoSnapshot? _undoSnapshot;
        private ClipboardHistoryOptions _options;

        public ClipboardHistoryStore(string folderPath, ClipboardHistoryOptions? options = null, Action<string>? logWarning = null)
        {
            if (string.IsNullOrWhiteSpace(folderPath)) throw new ArgumentException("Folder path is required.", nameof(folderPath));
            FolderPath = folderPath;
            CsvPath = Path.Combine(folderPath, CsvFileName);
            BackupPath = Path.Combine(folderPath, BackupFileName);
            TempPath = Path.Combine(folderPath, TempFileName);
            BlobsPath = Path.Combine(folderPath, BlobsFolderName);
            _options = options ?? new ClipboardHistoryOptions();
            _logWarning = logWarning;
        }

        public string FolderPath { get; }
        public string CsvPath { get; }
        public string BackupPath { get; }
        public string TempPath { get; }
        public string BlobsPath { get; }

        public bool IsPaused { get; set; }

        public bool CanUndo
        {
            get { lock (_gate) return _undoSnapshot != null && _undoSnapshot.Entries.Count > 0; }
        }

        public int UndoCount
        {
            get { lock (_gate) return _undoSnapshot?.Entries.Count ?? 0; }
        }

        public ClipboardHistoryOptions Options
        {
            get { lock (_gate) return _options; }
            set
            {
                lock (_gate)
                {
                    _options = value ?? new ClipboardHistoryOptions();
                }
            }
        }

        public event EventHandler? Changed;

        public void Load(DateTimeOffset? nowUtc = null)
        {
            bool pruned = false;
            lock (_gate)
            {
                _entries.Clear();
                _undoSnapshot = null;

                bool loaded = TryLoadFromFile(CsvPath);
                if (!loaded && File.Exists(BackupPath))
                {
                    _logWarning?.Invoke("Clipboard history: primary history.csv was unreadable; recovering from history.csv.bak.");
                    loaded = TryLoadFromFile(BackupPath);
                    if (loaded)
                    {
                        SaveLocked();
                    }
                }

                if (!loaded && File.Exists(CsvPath))
                {
                    // Not read and no backup: the file is put aside, never saved over by the first new copy (card 3432)
                    try
                    {
                        File.Move(CsvPath, CsvPath + ".corrupt", true);
                        _logWarning?.Invoke("Clipboard history: history.csv could not be read; kept as history.csv.corrupt.");
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                    {
                        _saveBlocked = true;
                        _logWarning?.Invoke($"Clipboard history: history.csv could not be read or moved ({ex.Message}); nothing is saved until Roda restarts.");
                    }
                }

                SortLocked();
                pruned = ApplyRetentionLocked(nowUtc ?? DateTimeOffset.UtcNow);
                if (pruned)
                {
                    SaveLocked();
                    CleanupOrphanBlobsLocked();
                }
            }

            Changed?.Invoke(this, EventArgs.Empty);
        }

        public ClipboardEntry? AddOrBump(ClipboardCapture capture, DateTimeOffset? nowUtc = null)
        {
            if (capture == null || IsPaused) return null;

            ClipboardEntry? result;
            lock (_gate)
            {
                if (ClipboardPrivacyFilter.ShouldExclude(capture, _options, out _))
                {
                    return null;
                }

                DateTimeOffset now = nowUtc ?? DateTimeOffset.UtcNow;
                string hash;
                long size;
                string blobFile = "";
                string preview;
                byte[]? blobBytes = null;
                string? blobText = null;

                switch (capture.Kind)
                {
                    case ClipboardItemKind.Text:
                    {
                        string text = capture.Text ?? "";
                        if (text.Length == 0) return null;
                        byte[] utf8 = Utf8NoBom.GetBytes(text);
                        hash = ComputeSha256Hex(utf8);
                        size = utf8.Length;
                        if (text.Length > Math.Max(256, _options.LargeTextThresholdChars))
                        {
                            blobFile = $"txt_{hash.Substring(0, 16)}.txt";
                            blobText = text;
                            preview = BuildTextPreview(text, 300);
                        }
                        else
                        {
                            preview = text;
                        }
                        break;
                    }
                    case ClipboardItemKind.Image:
                    {
                        if (capture.PngBytes == null || capture.PngBytes.Length == 0) return null;
                        hash = !string.IsNullOrWhiteSpace(capture.PixelHash)
                            ? capture.PixelHash!.Trim().ToLowerInvariant()
                            : ComputeSha256Hex(capture.PngBytes);
                        size = capture.PngBytes.Length;
                        blobFile = $"img_{hash.Substring(0, 16)}.png";
                        blobBytes = capture.PngBytes;
                        preview = capture.ImageWidth > 0 && capture.ImageHeight > 0
                            ? $"{capture.ImageWidth}x{capture.ImageHeight}"
                            : "PNG";
                        break;
                    }
                    case ClipboardItemKind.Files:
                    {
                        string[] paths = (capture.FilePaths ?? Array.Empty<string>())
                            .Where(p => !string.IsNullOrWhiteSpace(p))
                            .Select(p => p.Trim())
                            .Distinct(StringComparer.OrdinalIgnoreCase)
                            .ToArray();
                        if (paths.Length == 0) return null;
                        string joined = string.Join("\n", paths);
                        byte[] utf8 = Utf8NoBom.GetBytes(joined);
                        hash = ComputeSha256Hex(utf8);
                        size = paths.Length;
                        if (joined.Length > Math.Max(256, _options.LargeTextThresholdChars))
                        {
                            blobFile = $"files_{hash.Substring(0, 16)}.txt";
                            blobText = joined;
                            preview = string.Join("\n", paths.Take(5));
                        }
                        else
                        {
                            preview = joined;
                        }
                        break;
                    }
                    default:
                        return null;
                }

                string sourceApp = ClipboardPrivacyFilter.NormalizeProcessName(capture.SourceApp);

                ClipboardEntry? existing = _entries.FirstOrDefault(e =>
                    e.Kind == capture.Kind && string.Equals(e.Hash, hash, StringComparison.OrdinalIgnoreCase));

                if (existing != null)
                {
                    existing.LastAccessedUtc = now;
                    if (!string.IsNullOrEmpty(sourceApp))
                    {
                        existing.SourceApp = sourceApp;
                    }
                    EnsureBlobWrittenLocked(existing.BlobFile, blobBytes, blobText);
                    result = existing;
                }
                else
                {
                    EnsureBlobWrittenLocked(blobFile, blobBytes, blobText);
                    var entry = new ClipboardEntry
                    {
                        Id = Guid.NewGuid().ToString("N").Substring(0, 12),
                        Kind = capture.Kind,
                        Hash = hash,
                        CreatedUtc = now,
                        LastAccessedUtc = now,
                        Pinned = false,
                        SourceApp = sourceApp,
                        Size = size,
                        BlobFile = blobFile,
                        Preview = preview
                    };
                    _entries.Add(entry);
                    result = entry;
                }

                SortLocked();
                ApplyRetentionLocked(now);
                SaveLocked();
                CleanupOrphanBlobsLocked();
            }

            Changed?.Invoke(this, EventArgs.Empty);
            return result;
        }

        public bool Touch(string id, DateTimeOffset? nowUtc = null)
        {
            bool updated;
            lock (_gate)
            {
                ClipboardEntry? entry = _entries.FirstOrDefault(e => e.Id == id);
                if (entry == null) return false;
                entry.LastAccessedUtc = nowUtc ?? DateTimeOffset.UtcNow;
                SortLocked();
                SaveLocked();
                updated = true;
            }
            if (updated) Changed?.Invoke(this, EventArgs.Empty);
            return updated;
        }

        public bool TogglePin(string id)
        {
            lock (_gate)
            {
                ClipboardEntry? entry = _entries.FirstOrDefault(e => e.Id == id);
                if (entry == null) return false;
                entry.Pinned = !entry.Pinned;
                SaveLocked();
            }
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public bool SetPinned(string id, bool pinned)
        {
            lock (_gate)
            {
                ClipboardEntry? entry = _entries.FirstOrDefault(e => e.Id == id);
                if (entry == null) return false;
                if (entry.Pinned == pinned) return true;
                entry.Pinned = pinned;
                SaveLocked();
            }
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public bool Delete(string id)
        {
            lock (_gate)
            {
                int idx = _entries.FindIndex(e => e.Id == id);
                if (idx < 0) return false;
                ClipboardEntry removed = _entries[idx];
                _entries.RemoveAt(idx);
                _undoSnapshot = new UndoSnapshot(new[] { removed });
                SaveLocked();
                CleanupOrphanBlobsLocked();
            }
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        public int ClearAll(bool includePinned = false)
        {
            int removedCount;
            lock (_gate)
            {
                List<ClipboardEntry> toRemove = includePinned
                    ? _entries.ToList()
                    : _entries.Where(e => !e.Pinned).ToList();
                removedCount = toRemove.Count;
                if (removedCount == 0) return 0;

                _undoSnapshot = new UndoSnapshot(toRemove);
                if (includePinned)
                {
                    _entries.Clear();
                }
                else
                {
                    _entries.RemoveAll(e => !e.Pinned);
                }

                SaveLocked();
                CleanupOrphanBlobsLocked();
            }
            Changed?.Invoke(this, EventArgs.Empty);
            return removedCount;
        }

        public int Undo()
        {
            int restored = 0;
            lock (_gate)
            {
                if (_undoSnapshot == null || _undoSnapshot.Entries.Count == 0) return 0;

                foreach (ClipboardEntry item in _undoSnapshot.Entries)
                {
                    bool exists = _entries.Any(e =>
                        e.Id == item.Id || (e.Kind == item.Kind && string.Equals(e.Hash, item.Hash, StringComparison.OrdinalIgnoreCase)));
                    if (!exists)
                    {
                        _entries.Add(item);
                        restored++;
                    }
                }

                _undoSnapshot = null;
                SortLocked();
                SaveLocked();
                CleanupOrphanBlobsLocked();
            }

            if (restored > 0) Changed?.Invoke(this, EventArgs.Empty);
            return restored;
        }

        public void DismissUndo()
        {
            lock (_gate)
            {
                if (_undoSnapshot == null) return;
                _undoSnapshot = null;
                CleanupOrphanBlobsLocked();
            }
        }

        public IReadOnlyList<ClipboardEntry> GetAll()
        {
            lock (_gate) return _entries.ToArray();
        }

        public IReadOnlyList<ClipboardEntry> Search(string? query, ClipboardFilter filter = ClipboardFilter.All)
        {
            ClipboardEntry[] snapshot;
            lock (_gate) snapshot = _entries.ToArray();

            string needle = (query ?? "").Trim();
            var matches = new List<ClipboardEntry>(snapshot.Length);

            foreach (ClipboardEntry entry in snapshot)
            {
                if (!MatchesFilter(entry, filter)) continue;
                if (needle.Length > 0 && !MatchesQuery(entry, needle)) continue;
                matches.Add(entry);
            }
            return matches;
        }

        public string GetFullText(ClipboardEntry entry)
        {
            if (entry == null) return "";
            if (string.IsNullOrEmpty(entry.BlobFile)) return entry.Preview;
            string? path = GetBlobFullPath(entry);
            if (path != null && File.Exists(path))
            {
                try { return File.ReadAllText(path, Utf8NoBom); }
                catch (Exception ex) { _logWarning?.Invoke($"Clipboard history: could not read text blob {entry.BlobFile}: {ex.Message}"); }
            }
            return entry.Preview;
        }

        public IReadOnlyList<string> GetFilePaths(ClipboardEntry entry)
        {
            if (entry == null || entry.Kind != ClipboardItemKind.Files) return Array.Empty<string>();
            string raw = GetFullText(entry);
            return raw.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries)
                .Select(p => p.Trim())
                .Where(p => p.Length > 0)
                .ToArray();
        }

        public string? GetBlobFullPath(ClipboardEntry entry)
        {
            if (entry == null || string.IsNullOrWhiteSpace(entry.BlobFile)) return null;
            string safeName = Path.GetFileName(entry.BlobFile);
            if (string.IsNullOrEmpty(safeName)) return null;
            return Path.Combine(BlobsPath, safeName);
        }

        private bool MatchesFilter(ClipboardEntry entry, ClipboardFilter filter) => filter switch
        {
            ClipboardFilter.Pinned => entry.Pinned,
            ClipboardFilter.Images => entry.Kind == ClipboardItemKind.Image,
            ClipboardFilter.Text => entry.Kind == ClipboardItemKind.Text,
            ClipboardFilter.Files => entry.Kind == ClipboardItemKind.Files,
            _ => true
        };

        private bool MatchesQuery(ClipboardEntry entry, string needle)
        {
            if (entry.Preview.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if (!string.IsNullOrEmpty(entry.SourceApp) && entry.SourceApp.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            if ((entry.Kind == ClipboardItemKind.Text || entry.Kind == ClipboardItemKind.Files) && !string.IsNullOrEmpty(entry.BlobFile))
            {
                string full = GetFullText(entry);
                if (full.IndexOf(needle, StringComparison.OrdinalIgnoreCase) >= 0) return true;
            }
            return false;
        }

        private bool TryLoadFromFile(string path)
        {
            if (!File.Exists(path)) return false;
            try
            {
                string raw = File.ReadAllText(path, Utf8NoBom);
                List<List<string>> rows = CsvCodec.Parse(raw);
                if (rows.Count == 0) return false;

                // Validate header row
                List<string> header = rows[0];
                if (header.Count < Header.Length || !string.Equals(header[0].Trim(), "id", StringComparison.OrdinalIgnoreCase))
                {
                    return false;
                }

                var seenIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
                var seenKeys = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                for (int i = 1; i < rows.Count; i++)
                {
                    List<string> r = rows[i];
                    if (r.Count < Header.Length) continue;

                    string id = r[0].Trim();
                    if (id.Length == 0 || !seenIds.Add(id)) continue;

                    if (!Enum.TryParse(r[1].Trim(), ignoreCase: true, out ClipboardItemKind kind)) continue;
                    string hash = r[2].Trim().ToLowerInvariant();
                    if (hash.Length == 0) continue;
                    if (!seenKeys.Add($"{kind}:{hash}")) continue;

                    if (!DateTimeOffset.TryParse(r[3].Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset created))
                    {
                        created = DateTimeOffset.UtcNow;
                    }
                    if (!DateTimeOffset.TryParse(r[4].Trim(), CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTimeOffset accessed))
                    {
                        accessed = created;
                    }

                    bool pinned = string.Equals(r[5].Trim(), "true", StringComparison.OrdinalIgnoreCase) || r[5].Trim() == "1";
                    string sourceApp = r[6].Trim();
                    long.TryParse(r[7].Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out long size);
                    string blobFile = string.IsNullOrWhiteSpace(r[8]) ? "" : Path.GetFileName(r[8].Trim());
                    string preview = r[9];

                    _entries.Add(new ClipboardEntry
                    {
                        Id = id,
                        Kind = kind,
                        Hash = hash,
                        CreatedUtc = created,
                        LastAccessedUtc = accessed,
                        Pinned = pinned,
                        SourceApp = sourceApp,
                        Size = size,
                        BlobFile = blobFile,
                        Preview = preview
                    });
                }

                return true;
            }
            catch (Exception ex)
            {
                _logWarning?.Invoke($"Clipboard history: failed to read {Path.GetFileName(path)}: {ex.Message}");
                return false;
            }
        }

        private bool ApplyRetentionLocked(DateTimeOffset nowUtc)
        {
            int before = _entries.Count;
            int retentionDays = _options.RetentionDays;
            if (retentionDays > 0)
            {
                DateTimeOffset cutoff = nowUtc.AddDays(-retentionDays);
                _entries.RemoveAll(e => !e.Pinned && e.LastAccessedUtc < cutoff);
            }

            int maxItems = Math.Max(1, _options.MaxItems);
            int unpinnedSeen = 0;
            for (int i = 0; i < _entries.Count; i++)
            {
                if (_entries[i].Pinned) continue;
                unpinnedSeen++;
                if (unpinnedSeen > maxItems)
                {
                    _entries.RemoveAt(i);
                    i--;
                }
            }

            return _entries.Count != before;
        }

        private void SortLocked()
        {
            _entries.Sort((a, b) =>
            {
                int cmp = b.LastAccessedUtc.CompareTo(a.LastAccessedUtc);
                return cmp != 0 ? cmp : b.CreatedUtc.CompareTo(a.CreatedUtc);
            });
        }

        private void EnsureBlobWrittenLocked(string blobFile, byte[]? bytes, string? text)
        {
            if (string.IsNullOrEmpty(blobFile)) return;
            if (bytes == null && text == null) return;

            Directory.CreateDirectory(BlobsPath);
            string fullPath = Path.Combine(BlobsPath, Path.GetFileName(blobFile));
            if (File.Exists(fullPath)) return;

            string tmp = fullPath + ".tmp";
            if (bytes != null)
            {
                File.WriteAllBytes(tmp, bytes);
            }
            else if (text != null)
            {
                File.WriteAllText(tmp, text, Utf8NoBom);
            }

            try
            {
                File.Move(tmp, fullPath, overwrite: true);
            }
            catch
            {
                if (File.Exists(tmp)) try { File.Delete(tmp); } catch { }
                throw;
            }
        }

        private bool _saveBlocked;

        private void SaveLocked()
        {
            if (_saveBlocked) return;
            Directory.CreateDirectory(FolderPath);

            var sb = new StringBuilder();
            sb.Append(CsvCodec.FormatRow(Header)).Append("\r\n");
            foreach (ClipboardEntry e in _entries)
            {
                string[] row =
                {
                    e.Id,
                    e.Kind.ToString(),
                    e.Hash,
                    e.CreatedUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                    e.LastAccessedUtc.ToUniversalTime().ToString("O", CultureInfo.InvariantCulture),
                    e.Pinned ? "true" : "false",
                    e.SourceApp ?? "",
                    e.Size.ToString(CultureInfo.InvariantCulture),
                    e.BlobFile ?? "",
                    e.Preview ?? ""
                };
                sb.Append(CsvCodec.FormatRow(row)).Append("\r\n");
            }

            using (FileStream file = File.Create(TempPath))
            {
                file.Write(Utf8NoBom.GetBytes(sb.ToString()));
                file.Flush(flushToDisk: true);   // on the disk before the swap, or a power cut can leave an empty history
            }

            if (File.Exists(CsvPath))
            {
                // A virus scanner or the indexer can hold the file just saved for a moment; Replace then fails.
                for (int attempt = 1; ; attempt++)
                {
                    try
                    {
                        File.Replace(TempPath, CsvPath, BackupPath, ignoreMetadataErrors: true);
                        break;
                    }
                    catch (IOException) when (attempt < 6)
                    {
                        System.Threading.Thread.Sleep(25 * attempt);
                    }
                }
            }
            else
            {
                File.Move(TempPath, CsvPath);
            }
        }

        private void CleanupOrphanBlobsLocked()
        {
            if (!Directory.Exists(BlobsPath)) return;
            var keep = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (ClipboardEntry e in _entries)
            {
                if (!string.IsNullOrEmpty(e.BlobFile)) keep.Add(Path.GetFileName(e.BlobFile));
            }
            if (_undoSnapshot != null)
            {
                foreach (ClipboardEntry e in _undoSnapshot.Entries)
                {
                    if (!string.IsNullOrEmpty(e.BlobFile)) keep.Add(Path.GetFileName(e.BlobFile));
                }
            }

            try
            {
                foreach (string file in Directory.EnumerateFiles(BlobsPath))
                {
                    string name = Path.GetFileName(file);
                    if (!keep.Contains(name))
                    {
                        try { File.Delete(file); } catch { }
                    }
                }
            }
            catch (Exception ex)
            {
                _logWarning?.Invoke($"Clipboard history: blob cleanup warning: {ex.Message}");
            }
        }

        public static string ComputeSha256Hex(byte[] data)
        {
            byte[] hash = SHA256.HashData(data);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static string BuildTextPreview(string text, int maxChars)
        {
            if (text.Length <= maxChars) return text;
            return text.Substring(0, maxChars);
        }

        private sealed class UndoSnapshot
        {
            public UndoSnapshot(IReadOnlyList<ClipboardEntry> entries)
            {
                Entries = entries;
            }
            public IReadOnlyList<ClipboardEntry> Entries { get; }
        }
    }
}
