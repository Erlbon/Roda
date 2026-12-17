using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.Clipboard;
using Xunit;

namespace Roda.Clipboard.Tests
{
    public sealed class ClipboardHistoryStoreTests : IDisposable
    {
        private readonly string _tempDir;

        public ClipboardHistoryStoreTests()
        {
            _tempDir = Path.Combine(Path.GetTempPath(), "roda-clip-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempDir);
        }

        public void Dispose()
        {
            try { Directory.Delete(_tempDir, recursive: true); } catch { }
        }

        [Fact]
        public void CsvCodec_round_trips_newlines_quotes_commas_and_unicode()
        {
            string[] row1 = { "id1", "Text", "abc", "2026-12-13T10:00:00Z", "hello, \"world\"\r\nline 2 — æøå", "" };
            string[] row2 = { "id2", "Files", "def", "2026-12-13T10:01:00Z", "C:\\Temp\\a,b.txt\nC:\\Temp\\c.txt", "trail" };
            string csv = CsvCodec.FormatRow(row1) + "\r\n" + CsvCodec.FormatRow(row2) + "\r\n";

            List<List<string>> parsed = CsvCodec.Parse(csv);
            Assert.Equal(2, parsed.Count);
            Assert.Equal(row1, parsed[0].ToArray());
            Assert.Equal(row2, parsed[1].ToArray());
        }

        [Fact]
        public void AddOrBump_persists_text_reloads_across_restart_and_deduplicates()
        {
            var t0 = new DateTimeOffset(2026, 12, 13, 10, 0, 0, TimeSpan.Zero);
            var store = new ClipboardHistoryStore(_tempDir);
            store.Load(t0);

            var first = store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "First\r\nwith, \"quotes\"", SourceApp = "notepad.exe" }, t0);
            var second = store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "Second", SourceApp = "Code" }, t0.AddMinutes(1));
            Assert.NotNull(first);
            Assert.NotNull(second);

            // Re-copying first bumps it to top without creating a third row
            var bumped = store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "First\r\nwith, \"quotes\"", SourceApp = "msedge" }, t0.AddMinutes(2));
            Assert.Equal(first!.Id, bumped!.Id);
            Assert.Equal("msedge", bumped.SourceApp);

            // Reload from plain history.csv in a fresh store instance
            var reloaded = new ClipboardHistoryStore(_tempDir);
            reloaded.Load(t0.AddMinutes(3));
            var all = reloaded.GetAll();
            Assert.Equal(2, all.Count);
            Assert.Equal(first.Id, all[0].Id);
            Assert.Equal("First\r\nwith, \"quotes\"", reloaded.GetFullText(all[0]));
            Assert.Equal("Second", reloaded.GetFullText(all[1]));
            Assert.True(File.Exists(reloaded.CsvPath));
        }

        [Fact]
        public void A_save_waits_out_another_program_briefly_holding_history_csv()
        {
            var store = new ClipboardHistoryStore(_tempDir);
            store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "First" });

            // Like a virus scanner reading the file just saved: open without delete sharing, let go shortly after.
            var held = new FileStream(store.CsvPath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            var release = System.Threading.Tasks.Task.Delay(60).ContinueWith(_ => held.Dispose());

            store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "Second" });
            release.Wait();

            var reloaded = new ClipboardHistoryStore(_tempDir);
            reloaded.Load();
            Assert.Equal(2, reloaded.GetAll().Count);
        }

        [Fact]
        public void Large_text_spills_to_blob_and_remains_searchable()
        {
            var store = new ClipboardHistoryStore(_tempDir, new ClipboardHistoryOptions { LargeTextThresholdChars = 300 });
            string big = new string('a', 400) + " NEEDLE_TOKEN " + new string('b', 400);

            ClipboardEntry? entry = store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = big, SourceApp = "Code" });
            Assert.NotNull(entry);
            Assert.StartsWith("txt_", entry!.BlobFile);
            Assert.True(File.Exists(store.GetBlobFullPath(entry)!));
            Assert.Equal(big, store.GetFullText(entry));

            var found = store.Search("needle_token");
            Assert.Single(found);
            Assert.Equal(entry.Id, found[0].Id);
        }

        [Fact]
        public void Images_and_files_round_trip_and_deduplicate_by_pixel_hash()
        {
            var store = new ClipboardHistoryStore(_tempDir);
            byte[] png1 = { 0x89, 0x50, 0x4E, 0x47, 1, 2, 3, 4 };
            byte[] png2DifferentMetadata = { 0x89, 0x50, 0x4E, 0x47, 9, 9, 9, 9 };

            var img1 = store.AddOrBump(new ClipboardCapture
            {
                Kind = ClipboardItemKind.Image,
                PngBytes = png1,
                ImageWidth = 640,
                ImageHeight = 480,
                PixelHash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"
            });
            var img2 = store.AddOrBump(new ClipboardCapture
            {
                Kind = ClipboardItemKind.Image,
                PngBytes = png2DifferentMetadata,
                ImageWidth = 640,
                ImageHeight = 480,
                PixelHash = "0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef"
            });
            Assert.NotNull(img1);
            Assert.Equal(img1!.Id, img2!.Id);
            Assert.Equal("640x480", img1.Preview);
            Assert.True(File.Exists(store.GetBlobFullPath(img1)!));

            var files = store.AddOrBump(new ClipboardCapture
            {
                Kind = ClipboardItemKind.Files,
                FilePaths = new[] { @"C:\Work\report.pdf", @"C:\Work\slides.pptx" },
                SourceApp = "explorer"
            });
            Assert.NotNull(files);
            Assert.Equal(2, files!.Size);

            var reloaded = new ClipboardHistoryStore(_tempDir);
            reloaded.Load();
            Assert.Single(reloaded.Search("", ClipboardFilter.Images));
            var reloadedFiles = reloaded.Search("", ClipboardFilter.Files);
            Assert.Single(reloadedFiles);
            Assert.Equal(new[] { @"C:\Work\report.pdf", @"C:\Work\slides.pptx" }, reloaded.GetFilePaths(reloadedFiles[0]).ToArray());
        }

        [Fact]
        public void Retention_cap_and_age_protect_pinned_items()
        {
            var t0 = new DateTimeOffset(2026, 11, 1, 12, 0, 0, TimeSpan.Zero);
            var store = new ClipboardHistoryStore(_tempDir, new ClipboardHistoryOptions
            {
                MaxItems = 2,
                RetentionDays = 30
            });

            var pinnedOld = store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "keep me forever" }, t0)!;
            store.TogglePin(pinnedOld.Id);

            store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "old unpinned" }, t0.AddDays(1));
            store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "recent 1" }, t0.AddDays(35));
            store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "recent 2" }, t0.AddDays(36));
            store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "recent 3" }, t0.AddDays(37));

            var all = store.GetAll();
            Assert.Equal(3, all.Count); // 1 pinned + 2 newest unpinned
            Assert.Contains(all, e => e.Id == pinnedOld.Id && e.Pinned);
            Assert.Contains(all, e => e.Preview == "recent 3");
            Assert.Contains(all, e => e.Preview == "recent 2");
            Assert.DoesNotContain(all, e => e.Preview == "old unpinned");
            Assert.DoesNotContain(all, e => e.Preview == "recent 1");
        }

        [Fact]
        public void Delete_and_ClearAll_preserve_blobs_until_Undo_or_DismissUndo()
        {
            var store = new ClipboardHistoryStore(_tempDir);
            byte[] png = { 0x89, 0x50, 0x4E, 0x47, 5, 6, 7, 8 };
            var img = store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Image, PngBytes = png, ImageWidth = 10, ImageHeight = 10 })!;
            var pinned = store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "pinned" })!;
            store.TogglePin(pinned.Id);
            string blobPath = store.GetBlobFullPath(img)!;

            // Delete image, verify blob kept for Undo, then Undo
            Assert.True(store.Delete(img.Id));
            Assert.True(store.CanUndo);
            Assert.True(File.Exists(blobPath));
            Assert.Equal(1, store.Undo());
            Assert.Contains(store.GetAll(), e => e.Id == img.Id);
            Assert.False(store.CanUndo);

            // ClearAll keeps pinned by default, supports Undo
            int cleared = store.ClearAll(includePinned: false);
            Assert.Equal(1, cleared);
            Assert.Single(store.GetAll());
            Assert.Equal(pinned.Id, store.GetAll()[0].Id);
            Assert.True(File.Exists(blobPath));

            Assert.Equal(1, store.Undo());
            Assert.Equal(2, store.GetAll().Count);

            // Delete again and DismissUndo -> orphan blob is cleaned up
            store.Delete(img.Id);
            store.DismissUndo();
            Assert.False(File.Exists(blobPath));
        }

        [Fact]
        public void Privacy_filter_honors_windows_flags_and_excluded_apps()
        {
            var store = new ClipboardHistoryStore(_tempDir, new ClipboardHistoryOptions { ExcludedApps = new[] { "KeePassXC", "Bitwarden" } });

            Assert.Null(store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "secret1", ExcludeFromMonitor = true }));
            Assert.Null(store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "secret2", CanIncludeInHistory = false }));
            Assert.Null(store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "secret3", SourceApp = "KeePassXC.exe" }));
            Assert.Null(store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "secret4", SourceExePath = @"C:\Program Files\Bitwarden\Bitwarden.exe" }));
            Assert.NotNull(store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "public text", SourceApp = "notepad" }));
            Assert.Single(store.GetAll());
        }

        [Fact]
        public void An_unreadable_history_with_no_backup_is_kept_aside_not_saved_over()
        {
            File.WriteAllText(Path.Combine(_tempDir, "history.csv"), "CORRUPTED_GARBAGE");
            var store = new ClipboardHistoryStore(_tempDir);
            store.Load();
            store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "after" });
            Assert.Equal("CORRUPTED_GARBAGE", File.ReadAllText(Path.Combine(_tempDir, "history.csv.corrupt")));
            Assert.Single(store.GetAll());
        }

        [Fact]
        public void Corrupted_primary_csv_recovers_from_backup()
        {
            var store = new ClipboardHistoryStore(_tempDir);
            store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "first item" });
            store.AddOrBump(new ClipboardCapture { Kind = ClipboardItemKind.Text, Text = "second item" });
            Assert.True(File.Exists(store.BackupPath));

            // Corrupt primary history.csv
            File.WriteAllText(store.CsvPath, "CORRUPTED_GARBAGE");

            var warnings = new List<string>();
            var recovered = new ClipboardHistoryStore(_tempDir, logWarning: w => warnings.Add(w));
            recovered.Load();

            Assert.NotEmpty(warnings);
            Assert.Single(recovered.GetAll()); // backup had state before second save
            Assert.Equal("first item", recovered.GetAll()[0].Preview);
        }

        [Fact]
        public void PreviewImageCache_evicts_least_recently_used()
        {
            var evicted = new List<string>();
            var cache = new PreviewImageCache<string, string>(capacity: 2, onEvict: v => evicted.Add(v));
            cache.Set("a", "valA");
            cache.Set("b", "valB");
            Assert.True(cache.TryGet("a", out string got)); // 'a' becomes MRU
            Assert.Equal("valA", got);

            cache.Set("c", "valC"); // 'b' evicted
            Assert.Equal(new[] { "valB" }, evicted.ToArray());
            Assert.False(cache.TryGet("b", out _));
            Assert.True(cache.TryGet("a", out _));
            Assert.True(cache.TryGet("c", out _));
        }
    }
}
