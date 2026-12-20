// Roda addition (20 Dec 2026, Milestone A phone backups, cards 3872A-3877A). Licensed under the Apache License 2.0.
// Incremental, resumable, verifiable user phone backup engine:
// - NTFS: dated browsable snapshots (yyyy-MM-dd) with CreateHardLinkW for unchanged files (zero duplicate disk space).
// - exFAT / FAT32 fallback: flat Files mirror with replaced versions moved into _Replaced\yyyy-MM-dd.
// - Atomic .roda-part writes + SHA-256 manifest + plain-English summary.html + VerifyAsync.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    public sealed class PhoneBackupEngine
    {
        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNameCaseInsensitive = true,
        };

        private const int ManifestFlushEvery = 25;

        /// <summary>Runs an incremental, resumable backup using <paramref name="provider"/>.</summary>
        public async Task<PhoneBackupRunResult> RunAsync(
            IPhoneBackupProvider provider,
            PhoneBackupOptions options,
            IProgress<PhoneBackupProgress> progress = null,
            CancellationToken cancel = default)
        {
            if (provider == null) throw new ArgumentNullException(nameof(provider));
            if (options == null) throw new ArgumentNullException(nameof(options));

            DateTime nowUtc = options.UtcNow ?? DateTime.UtcNow;
            string backupRoot = string.IsNullOrWhiteSpace(options.BackupRoot) ? RodaDrive.PhoneBackups : options.BackupRoot;
            string phoneName = string.IsNullOrWhiteSpace(options.PhoneName) ? "Phone" : options.PhoneName;
            string phoneFolder = EnsurePhoneFolder(backupRoot, phoneName);

            bool isNtfs = (options.IsNtfsVolume ?? DetectNtfs)(phoneFolder);
            PhoneBackupSnapshotMode mode = isNtfs
                ? PhoneBackupSnapshotMode.HardLinkedSnapshot
                : PhoneBackupSnapshotMode.FlatMirror;

            PhoneBackupCategory requested = options.Categories == PhoneBackupCategory.None
                ? PhoneBackupCategory.AllDefault
                : options.Categories;
            PhoneBackupCategory covered = requested & provider.SupportedCategories;

            // Locate an incomplete snapshot to resume, and the newest completed snapshot for incremental dedupe.
            var (snapshotFolder, filesRoot, manifestPath, existingIncomplete, previousCompleteFolder, previousComplete) =
                PrepareFolders(phoneFolder, mode, nowUtc);

            bool resumedRun = existingIncomplete != null;
            var manifest = existingIncomplete ?? new PhoneBackupManifest
            {
                FormatVersion = 1,
                PhoneName = phoneName,
                PhoneId = options.PhoneId,
                ProviderId = provider.Id,
                Mode = mode,
                StartedUtc = nowUtc,
                Complete = false,
                RequestedCategories = requested,
                CoveredCategories = covered,
                Limits = provider.Limits?.ToList() ?? PhoneBackupRules.StockAndroidLimits.ToList(),
                Files = new List<PhoneBackupFileEntry>(),
            };

            // Index files already saved in this in-progress snapshot (resume) and in the previous completed snapshot (hard-link / skip).
            var alreadyDone = new Dictionary<string, PhoneBackupFileEntry>(StringComparer.OrdinalIgnoreCase);
            foreach (var entry in manifest.Files)
            {
                if (!string.IsNullOrEmpty(entry.RelativePath) &&
                    (entry.Status == PhoneBackupFileStatus.Copied || entry.Status == PhoneBackupFileStatus.HardLinked || entry.Status == PhoneBackupFileStatus.Resumed))
                {
                    alreadyDone[entry.RelativePath] = entry;
                }
            }

            var prevIndex = new Dictionary<string, PhoneBackupFileEntry>(StringComparer.OrdinalIgnoreCase);
            if (previousComplete != null)
            {
                foreach (var entry in previousComplete.Files)
                {
                    if (!string.IsNullOrEmpty(entry.RelativePath) &&
                        !string.IsNullOrEmpty(entry.Sha256) &&
                        (entry.Status == PhoneBackupFileStatus.Copied || entry.Status == PhoneBackupFileStatus.HardLinked || entry.Status == PhoneBackupFileStatus.Resumed))
                    {
                        prevIndex[entry.RelativePath] = entry;
                    }
                }
            }

            progress?.Report(new PhoneBackupProgress { Phase = "Scanning phone..." });
            IReadOnlyList<PhoneRemoteFile> remoteFiles = await provider.ListFilesAsync(options.PhoneId, covered, cancel).ConfigureAwait(false);
            long totalBytes = remoteFiles.Sum(f => Math.Max(0, f.Size));

            // Rebuild manifest entries cleanly while preserving resumed ones.
            var updatedEntries = new List<PhoneBackupFileEntry>(remoteFiles.Count);
            int completedFiles = 0, hardLinked = 0, resumed = 0, skipped = 0;
            long completedBytes = 0;
            int sinceFlush = 0;

            string dateTag = nowUtc.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);

            foreach (PhoneRemoteFile remote in remoteFiles)
            {
                cancel.ThrowIfCancellationRequested();

                string safeRel = PhoneBackupRules.SafeRelativeWindowsPath(remote.RelativePath);
                if (safeRel == null || PhoneBackupRules.ShouldSkip(remote.RelativePath))
                {
                    skipped++;
                    updatedEntries.Add(new PhoneBackupFileEntry
                    {
                        RelativePath = remote.RelativePath,
                        Category = remote.Category,
                        Size = remote.Size,
                        ModifiedUtc = remote.ModifiedUtc,
                        Status = PhoneBackupFileStatus.Skipped,
                        Note = "Skipped temporary or unsupported path",
                    });
                    completedFiles++;
                    continue;
                }

                string targetPath = Path.Combine(filesRoot, safeRel);
                string targetDir = Path.GetDirectoryName(targetPath);
                if (!string.IsNullOrEmpty(targetDir)) Directory.CreateDirectory(targetDir);

                // Clean up any stale .roda-part from an interrupted earlier run.
                string partPath = targetPath + PhoneBackupRules.PartSuffix;
                TryDelete(partPath);

                // 1. Resume check: already verified in this in-progress snapshot.
                if (alreadyDone.TryGetValue(remote.RelativePath, out var priorInRun) &&
                    File.Exists(targetPath) &&
                    new FileInfo(targetPath).Length == remote.Size &&
                    !string.IsNullOrEmpty(priorInRun.Sha256))
                {
                    string existingHash = await HashFileAsync(targetPath, cancel).ConfigureAwait(false);
                    if (string.Equals(existingHash, priorInRun.Sha256, StringComparison.OrdinalIgnoreCase))
                    {
                        updatedEntries.Add(new PhoneBackupFileEntry
                        {
                            RelativePath = remote.RelativePath,
                            Category = remote.Category,
                            Size = remote.Size,
                            ModifiedUtc = remote.ModifiedUtc,
                            Sha256 = existingHash,
                            Status = PhoneBackupFileStatus.Resumed,
                        });
                        resumed++;
                        completedFiles++;
                        completedBytes += remote.Size;
                        ReportProgress();
                        continue;
                    }
                }

                // 2. Incremental check against previous completed backup.
                if (prevIndex.TryGetValue(remote.RelativePath, out var prevEntry) &&
                    prevEntry.Size == remote.Size &&
                    Math.Abs((prevEntry.ModifiedUtc - remote.ModifiedUtc).TotalSeconds) <= 2.0)
                {
                    if (mode == PhoneBackupSnapshotMode.HardLinkedSnapshot && !string.IsNullOrEmpty(previousCompleteFolder))
                    {
                        string prevFile = Path.Combine(previousCompleteFolder, safeRel);
                        if (File.Exists(prevFile) && new FileInfo(prevFile).Length == remote.Size)
                        {
                            TryDelete(targetPath);
                            if (CreateHardLinkW(targetPath, prevFile, IntPtr.Zero))
                            {
                                updatedEntries.Add(new PhoneBackupFileEntry
                                {
                                    RelativePath = remote.RelativePath,
                                    Category = remote.Category,
                                    Size = remote.Size,
                                    ModifiedUtc = remote.ModifiedUtc,
                                    Sha256 = prevEntry.Sha256,
                                    Status = PhoneBackupFileStatus.HardLinked,
                                });
                                hardLinked++;
                                completedFiles++;
                                completedBytes += remote.Size;
                                sinceFlush++;
                                MaybeFlush();
                                ReportProgress();
                                continue;
                            }
                        }
                    }
                    else if (mode == PhoneBackupSnapshotMode.FlatMirror &&
                             File.Exists(targetPath) &&
                             new FileInfo(targetPath).Length == remote.Size)
                    {
                        updatedEntries.Add(new PhoneBackupFileEntry
                        {
                            RelativePath = remote.RelativePath,
                            Category = remote.Category,
                            Size = remote.Size,
                            ModifiedUtc = remote.ModifiedUtc,
                            Sha256 = prevEntry.Sha256,
                            Status = PhoneBackupFileStatus.Resumed,
                        });
                        resumed++;
                        completedFiles++;
                        completedBytes += remote.Size;
                        sinceFlush++;
                        MaybeFlush();
                        ReportProgress();
                        continue;
                    }
                }

                // 3. Pull into .roda-part, hash, and atomically move into place.
                bool pulled;
                try
                {
                    pulled = await provider.PullFileAsync(options.PhoneId, remote, partPath, cancel).ConfigureAwait(false);
                }
                catch (OperationCanceledException)
                {
                    TryDelete(partPath);
                    manifest.Files = updatedEntries;
                    SaveManifest(manifestPath, manifest);
                    throw;
                }

                if (!pulled || !File.Exists(partPath))
                {
                    TryDelete(partPath);
                    updatedEntries.Add(new PhoneBackupFileEntry
                    {
                        RelativePath = remote.RelativePath,
                        Category = remote.Category,
                        Size = remote.Size,
                        ModifiedUtc = remote.ModifiedUtc,
                        Status = PhoneBackupFileStatus.Failed,
                        Note = "Could not copy file from the phone",
                    });
                    completedFiles++;
                    sinceFlush++;
                    MaybeFlush();
                    ReportProgress();
                    continue;
                }

                string sha256 = await HashFileAsync(partPath, cancel).ConfigureAwait(false);
                long actualSize = new FileInfo(partPath).Length;
                if (remote.ModifiedUtc > DateTime.UnixEpoch)
                {
                    try { File.SetLastWriteTimeUtc(partPath, remote.ModifiedUtc); } catch (IOException) { } catch (ArgumentOutOfRangeException) { }
                }

                // In FlatMirror mode, archive any replaced previous file under _Replaced\<date>\ before overwriting.
                if (mode == PhoneBackupSnapshotMode.FlatMirror && File.Exists(targetPath))
                {
                    string replacedPath = Path.Combine(phoneFolder, "_Replaced", dateTag, safeRel);
                    string replacedDir = Path.GetDirectoryName(replacedPath);
                    if (!string.IsNullOrEmpty(replacedDir)) Directory.CreateDirectory(replacedDir);
                    File.Move(targetPath, replacedPath, overwrite: true);
                }

                File.Move(partPath, targetPath, overwrite: true);

                updatedEntries.Add(new PhoneBackupFileEntry
                {
                    RelativePath = remote.RelativePath,
                    Category = remote.Category,
                    Size = actualSize,
                    ModifiedUtc = remote.ModifiedUtc,
                    Sha256 = sha256,
                    Status = PhoneBackupFileStatus.Copied,
                });

                completedFiles++;
                completedBytes += actualSize;
                sinceFlush++;
                MaybeFlush();
                ReportProgress();
            }

            // 4. Structured categories (Slice 2: Contacts, Messages, Call history, Installed app list).
            PhoneBackupCategory structuredRequested = covered & (PhoneBackupCategory.Contacts | PhoneBackupCategory.Messages | PhoneBackupCategory.CallHistory | PhoneBackupCategory.AppList);
            if (structuredRequested != PhoneBackupCategory.None)
            {
                progress?.Report(new PhoneBackupProgress
                {
                    Phase = "Saving contacts, messages & lists...",
                    CompletedFiles = completedFiles,
                    TotalFiles = remoteFiles.Count,
                    CompletedBytes = completedBytes,
                    TotalBytes = totalBytes,
                    HardLinkedFiles = hardLinked,
                    ResumedFiles = resumed,
                    SkippedFiles = skipped,
                });

                IReadOnlyList<PhoneStructuredExport> exports = await provider
                    .ExportStructuredAsync(options.PhoneId, phoneName, structuredRequested, cancel)
                    .ConfigureAwait(false);

                foreach (PhoneStructuredExport export in exports ?? Array.Empty<PhoneStructuredExport>())
                {
                    cancel.ThrowIfCancellationRequested();
                    if (export.Blocked)
                    {
                        skipped++;
                        updatedEntries.Add(new PhoneBackupFileEntry
                        {
                            RelativePath = PhoneBackupRules.CategoryLabel(export.Category),
                            Category = export.Category,
                            Size = 0,
                            ModifiedUtc = nowUtc,
                            Status = PhoneBackupFileStatus.Skipped,
                            Note = string.IsNullOrWhiteSpace(export.Note) ? "Your phone did not share this item over USB" : export.Note,
                        });
                        continue;
                    }

                    foreach (var (relPath, content) in export.Artifacts ?? new List<(string, byte[])>())
                    {
                        string safeRel = PhoneBackupRules.SafeRelativeWindowsPath(relPath);
                        if (safeRel == null || content == null) continue;
                        string targetPath = Path.Combine(filesRoot, safeRel);
                        string targetDir = Path.GetDirectoryName(targetPath);
                        if (!string.IsNullOrEmpty(targetDir)) Directory.CreateDirectory(targetDir);

                        string partPath = targetPath + PhoneBackupRules.PartSuffix;
                        TryDelete(partPath);
                        await File.WriteAllBytesAsync(partPath, content, cancel).ConfigureAwait(false);
                        string sha256 = await HashFileAsync(partPath, cancel).ConfigureAwait(false);

                        if (mode == PhoneBackupSnapshotMode.FlatMirror && File.Exists(targetPath))
                        {
                            string replacedPath = Path.Combine(phoneFolder, "_Replaced", dateTag, safeRel);
                            string replacedDir = Path.GetDirectoryName(replacedPath);
                            if (!string.IsNullOrEmpty(replacedDir)) Directory.CreateDirectory(replacedDir);
                            File.Move(targetPath, replacedPath, overwrite: true);
                        }

                        File.Move(partPath, targetPath, overwrite: true);
                        updatedEntries.Add(new PhoneBackupFileEntry
                        {
                            RelativePath = relPath,
                            Category = export.Category,
                            Size = content.Length,
                            ModifiedUtc = nowUtc,
                            Sha256 = sha256,
                            Status = PhoneBackupFileStatus.Copied,
                        });
                        completedBytes += content.Length;
                    }
                }
            }

            manifest.Files = updatedEntries;
            manifest.Complete = true;
            manifest.CompletedUtc = options.UtcNow ?? DateTime.UtcNow;
            SaveManifest(manifestPath, manifest);

            string summaryPath = Path.Combine(snapshotFolder, PhoneBackupRules.SummaryFileName);
            File.WriteAllText(summaryPath, PhoneBackupSummary.RenderHtml(manifest), new UTF8Encoding(false));

            return new PhoneBackupRunResult
            {
                PhoneFolder = phoneFolder,
                SnapshotFolder = snapshotFolder,
                ManifestPath = manifestPath,
                SummaryPath = summaryPath,
                Manifest = manifest,
                ResumedPreviousRun = resumedRun,
            };

            void MaybeFlush()
            {
                if (sinceFlush >= ManifestFlushEvery)
                {
                    manifest.Files = updatedEntries;
                    SaveManifest(manifestPath, manifest);
                    sinceFlush = 0;
                }
            }

            void ReportProgress()
            {
                progress?.Report(new PhoneBackupProgress
                {
                    Phase = "Copying files",
                    CurrentFile = updatedEntries.Count > 0 ? updatedEntries[updatedEntries.Count - 1].RelativePath : null,
                    CompletedFiles = completedFiles,
                    TotalFiles = remoteFiles.Count,
                    CompletedBytes = completedBytes,
                    TotalBytes = totalBytes,
                    HardLinkedFiles = hardLinked,
                    ResumedFiles = resumed,
                    SkippedFiles = skipped,
                });
            }
        }

        /// <summary>Re-hashes every saved file in <paramref name="snapshotFolder"/> against its manifest (3875A).</summary>
        public async Task<PhoneBackupVerifyResult> VerifyAsync(string snapshotFolder, CancellationToken cancel = default)
        {
            if (string.IsNullOrWhiteSpace(snapshotFolder)) throw new ArgumentNullException(nameof(snapshotFolder));
            string manifestPath = Path.Combine(snapshotFolder, PhoneBackupRules.ManifestFileName);
            PhoneBackupManifest manifest = LoadManifest(manifestPath)
                ?? throw new FileNotFoundException("Backup manifest not found.", manifestPath);

            string filesRoot = manifest.Mode == PhoneBackupSnapshotMode.FlatMirror
                ? Path.Combine(snapshotFolder, "Files")
                : snapshotFolder;

            var missing = new List<string>();
            var mismatched = new List<string>();
            int checkedCount = 0, okCount = 0;

            foreach (var entry in manifest.Files)
            {
                cancel.ThrowIfCancellationRequested();
                if (entry.Status != PhoneBackupFileStatus.Copied &&
                    entry.Status != PhoneBackupFileStatus.HardLinked &&
                    entry.Status != PhoneBackupFileStatus.Resumed)
                    continue;
                if (string.IsNullOrEmpty(entry.Sha256)) continue;

                string safeRel = PhoneBackupRules.SafeRelativeWindowsPath(entry.RelativePath);
                if (safeRel == null) continue;
                string fullPath = Path.Combine(filesRoot, safeRel);

                checkedCount++;
                if (!File.Exists(fullPath))
                {
                    missing.Add(entry.RelativePath);
                    continue;
                }
                string actual = await HashFileAsync(fullPath, cancel).ConfigureAwait(false);
                if (string.Equals(actual, entry.Sha256, StringComparison.OrdinalIgnoreCase)) okCount++;
                else mismatched.Add(entry.RelativePath);
            }

            return new PhoneBackupVerifyResult
            {
                SnapshotFolder = snapshotFolder,
                CheckedFiles = checkedCount,
                OkFiles = okCount,
                MissingFiles = missing,
                MismatchedFiles = mismatched,
            };
        }

        public static PhoneBackupManifest LoadManifest(string manifestPath)
        {
            if (string.IsNullOrWhiteSpace(manifestPath) || !File.Exists(manifestPath)) return null;
            try
            {
                return JsonSerializer.Deserialize<PhoneBackupManifest>(File.ReadAllText(manifestPath, Encoding.UTF8), JsonOptions);
            }
            catch (Exception e) when (e is IOException || e is JsonException || e is UnauthorizedAccessException)
            {
                return null;
            }
        }

        private static void SaveManifest(string manifestPath, PhoneBackupManifest manifest)
        {
            string tmp = manifestPath + ".tmp";
            string json = JsonSerializer.Serialize(manifest, JsonOptions);
            File.WriteAllText(tmp, json, new UTF8Encoding(false));
            File.Move(tmp, manifestPath, overwrite: true);
        }

        private static string EnsurePhoneFolder(string backupRoot, string phoneName)
        {
            string safeName = PhoneBackupRules.SafeSegment(phoneName, "Phone");
            string phoneFolder = Path.Combine(backupRoot, safeName);
            // When under RodaDrive.Root, apply private ACLs via RodaDrive.EnsurePrivateFolder (3872A).
            if (backupRoot.StartsWith(RodaDrive.Root, StringComparison.OrdinalIgnoreCase))
                return RodaDrive.EnsurePrivateFolder(phoneFolder);
            Directory.CreateDirectory(phoneFolder);
            return phoneFolder;
        }

        private static (string snapshotFolder, string filesRoot, string manifestPath, PhoneBackupManifest existingIncomplete,
                        string previousCompleteFolder, PhoneBackupManifest previousComplete)
            PrepareFolders(string phoneFolder, PhoneBackupSnapshotMode mode, DateTime nowUtc)
        {
            if (mode == PhoneBackupSnapshotMode.FlatMirror)
            {
                string filesRoot = Path.Combine(phoneFolder, "Files");
                Directory.CreateDirectory(filesRoot);
                string manifestPath = Path.Combine(phoneFolder, PhoneBackupRules.ManifestFileName);
                PhoneBackupManifest existing = LoadManifest(manifestPath);
                if (existing != null && !existing.Complete)
                    return (phoneFolder, filesRoot, manifestPath, existing, null, null);
                return (phoneFolder, filesRoot, manifestPath, null, phoneFolder, existing);
            }

            // NTFS dated snapshots: inspect existing snapshot directories in reverse chronological order.
            PhoneBackupManifest latestIncomplete = null;
            string latestIncompleteDir = null;
            PhoneBackupManifest latestComplete = null;
            string latestCompleteDir = null;

            foreach (string dir in Directory.GetDirectories(phoneFolder).OrderByDescending(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase))
            {
                string name = Path.GetFileName(dir);
                if (name.StartsWith("_", StringComparison.Ordinal)) continue;
                var m = LoadManifest(Path.Combine(dir, PhoneBackupRules.ManifestFileName));
                if (m == null) continue;
                if (!m.Complete && latestIncomplete == null)
                {
                    latestIncomplete = m;
                    latestIncompleteDir = dir;
                }
                else if (m.Complete && latestComplete == null)
                {
                    latestComplete = m;
                    latestCompleteDir = dir;
                }
            }

            if (latestIncomplete != null)
            {
                return (latestIncompleteDir, latestIncompleteDir, Path.Combine(latestIncompleteDir, PhoneBackupRules.ManifestFileName),
                        latestIncomplete, latestCompleteDir, latestComplete);
            }

            string baseName = nowUtc.ToLocalTime().ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            string snapshotDir = Path.Combine(phoneFolder, baseName);
            if (Directory.Exists(snapshotDir))
            {
                string stamped = nowUtc.ToLocalTime().ToString("yyyy-MM-dd_HHmmss", CultureInfo.InvariantCulture);
                snapshotDir = Path.Combine(phoneFolder, stamped);
                int suffix = 2;
                while (Directory.Exists(snapshotDir))
                {
                    snapshotDir = Path.Combine(phoneFolder, stamped + "_" + suffix.ToString(CultureInfo.InvariantCulture));
                    suffix++;
                }
            }
            Directory.CreateDirectory(snapshotDir);
            return (snapshotDir, snapshotDir, Path.Combine(snapshotDir, PhoneBackupRules.ManifestFileName),
                    null, latestCompleteDir, latestComplete);
        }

        private static bool DetectNtfs(string folder)
        {
            try
            {
                string root = Path.GetPathRoot(Path.GetFullPath(folder));
                if (string.IsNullOrEmpty(root)) return false;
                return string.Equals(new DriveInfo(root).DriveFormat, "NTFS", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception e) when (e is IOException || e is ArgumentException || e is UnauthorizedAccessException)
            {
                return false;
            }
        }

        private static async Task<string> HashFileAsync(string path, CancellationToken cancel)
        {
            using var sha = SHA256.Create();
            using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 81920, useAsync: true);
            byte[] hash = await sha.ComputeHashAsync(stream, cancel).ConfigureAwait(false);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        private static void TryDelete(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool CreateHardLinkW(string lpFileName, string lpExistingFileName, IntPtr lpSecurityAttributes);
    }
}
