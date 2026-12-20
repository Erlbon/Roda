// Roda addition (20 Dec 2026, Milestone A phone backups, Slice 1, cards 3870A-3877A). Licensed under the Apache License 2.0.
// Unit tests for PhoneBackupRules, PhoneBackupParse, PhoneBackupSummary, PhoneBackupEngine (NTFS hard-linked
// snapshots, exFAT/FAT32 FlatMirror fallback, resumable .roda-part pulls, SHA-256 VerifyAsync). No real phone needed.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Roda.Machines;
using Xunit;

namespace Roda.Machines.Tests
{
    public class PhoneBackupTests : IDisposable
    {
        private readonly string _tempRoot;

        public PhoneBackupTests()
        {
            _tempRoot = Path.Combine(Path.GetTempPath(), "roda-phone-backup-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_tempRoot);
        }

        public void Dispose()
        {
            try { if (Directory.Exists(_tempRoot)) Directory.Delete(_tempRoot, recursive: true); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        [Fact]
        public void ParseStatLines_ReadsPathsWithSpacesAndPipes_AndSkipsCaches()
        {
            const string output =
                "1024|1734652800|/sdcard/DCIM/Camera/IMG 001|final.jpg\n" +
                "2048|1734652900|/sdcard/DCIM/.thumbnails/thumb1.jpg\n" +
                "512|1734652900|/sdcard/DCIM/Camera/.nomedia\n" +
                "999|1734652950|/sdcard/DCIM/Camera/temp.tmp\n" +
                "4096|1734653000|/sdcard/DCIM/Screenshots/Screen Shot 1.png\n" +
                "stat: cannot stat '/sdcard/DCIM/locked': Permission denied\n";

            var files = PhoneBackupParse.ParseStatLines(output, "/sdcard/DCIM", "Photos/DCIM", PhoneBackupCategory.Photos);

            Assert.Equal(2, files.Count);
            Assert.Equal("Photos/DCIM/Camera/IMG 001|final.jpg", files[0].RelativePath);
            Assert.Equal(1024, files[0].Size);
            Assert.Equal(DateTimeOffset.FromUnixTimeSeconds(1734652800).UtcDateTime, files[0].ModifiedUtc);
            Assert.Equal("Photos/DCIM/Screenshots/Screen Shot 1.png", files[1].RelativePath);
        }

        [Fact]
        public void PathSafety_SanitizesIllegalCharsAndRejectsTraversal()
        {
            Assert.Null(PhoneBackupRules.SafeRelativeWindowsPath("../secrets.txt"));
            Assert.Null(PhoneBackupRules.SafeRelativeWindowsPath("Photos/../../etc/passwd"));
            Assert.Equal(Path.Combine("Photos", "IMG_12_30_.jpg"), PhoneBackupRules.SafeRelativeWindowsPath("Photos/IMG:12?30*.jpg"));
            Assert.Equal("_CON", PhoneBackupRules.SafeSegment("CON"));
            Assert.Equal("Pixel 8", PhoneBackupRules.SafeSegment("Pixel 8"));
        }

        [Fact]
        public void RodaDrive_PhoneBackups_LivesUnderRodaRoot()
        {
            string prev = RodaDrive.RootOverride;
            try
            {
                RodaDrive.RootOverride = _tempRoot;
                Assert.Equal(Path.Combine(_tempRoot, "Backups", "Phones"), RodaDrive.PhoneBackups);
            }
            finally
            {
                RodaDrive.RootOverride = prev;
            }
        }

        [Fact]
        public async Task NtfsSnapshot_CopiesVerifies_AndHardLinksUnchangedFilesOnSecondRun()
        {
            var t1 = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
            var t2 = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
            var mtimeA = new DateTime(2026, 12, 19, 8, 0, 0, DateTimeKind.Utc);
            var mtimeB1 = new DateTime(2026, 12, 19, 9, 0, 0, DateTimeKind.Utc);
            var mtimeB2 = new DateTime(2026, 12, 21, 9, 0, 0, DateTimeKind.Utc);

            var provider = new FakeBackupProvider
            {
                Files =
                {
                    ("Photos/DCIM/a.jpg", PhoneBackupCategory.Photos, Encoding.UTF8.GetBytes("photo-a-bytes"), mtimeA),
                    ("Documents/notes.txt", PhoneBackupCategory.DownloadsAndDocuments, Encoding.UTF8.GetBytes("version-1"), mtimeB1),
                },
            };

            var engine = new PhoneBackupEngine();
            var run1 = await engine.RunAsync(provider, new PhoneBackupOptions
            {
                BackupRoot = _tempRoot,
                PhoneName = "Pixel 8",
                PhoneId = "SER1",
                UtcNow = t1,
                IsNtfsVolume = _ => true,
            });

            Assert.True(run1.Manifest.Complete);
            Assert.Equal(PhoneBackupSnapshotMode.HardLinkedSnapshot, run1.Manifest.Mode);
            Assert.Equal(2, run1.Manifest.CopiedCount);
            Assert.Equal(2, provider.PulledPaths.Count);
            Assert.True(File.Exists(run1.SummaryPath));

            var verify1 = await engine.VerifyAsync(run1.SnapshotFolder);
            Assert.True(verify1.AllOk);
            Assert.Equal(2, verify1.OkFiles);

            // Second run next day: a.jpg unchanged, notes.txt modified, c.jpg added.
            provider.PulledPaths.Clear();
            provider.Files[1] = ("Documents/notes.txt", PhoneBackupCategory.DownloadsAndDocuments, Encoding.UTF8.GetBytes("version-2-longer"), mtimeB2);
            provider.Files.Add(("Photos/DCIM/c.jpg", PhoneBackupCategory.Photos, Encoding.UTF8.GetBytes("photo-c-bytes"), mtimeB2));

            var run2 = await engine.RunAsync(provider, new PhoneBackupOptions
            {
                BackupRoot = _tempRoot,
                PhoneName = "Pixel 8",
                PhoneId = "SER1",
                UtcNow = t2,
                IsNtfsVolume = _ => true,
            });

            Assert.NotEqual(run1.SnapshotFolder, run2.SnapshotFolder);
            Assert.Equal(1, run2.Manifest.HardLinkedCount);
            Assert.Equal(2, run2.Manifest.CopiedCount);
            Assert.DoesNotContain("Photos/DCIM/a.jpg", provider.PulledPaths);
            Assert.Contains("Documents/notes.txt", provider.PulledPaths);
            Assert.Contains("Photos/DCIM/c.jpg", provider.PulledPaths);

            var verify2 = await engine.VerifyAsync(run2.SnapshotFolder);
            Assert.True(verify2.AllOk);
            Assert.Equal(3, verify2.OkFiles);
        }

        [Fact]
        public async Task FlatMirrorFallback_ExFat_ArchivesReplacedFilesAndVerifies()
        {
            var t1 = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
            var t2 = new DateTime(2026, 12, 21, 10, 0, 0, DateTimeKind.Utc);
            var m1 = new DateTime(2026, 12, 19, 8, 0, 0, DateTimeKind.Utc);
            var m2 = new DateTime(2026, 12, 21, 8, 0, 0, DateTimeKind.Utc);

            var provider = new FakeBackupProvider
            {
                Files =
                {
                    ("Photos/a.jpg", PhoneBackupCategory.Photos, Encoding.UTF8.GetBytes("same"), m1),
                    ("Documents/doc.txt", PhoneBackupCategory.DownloadsAndDocuments, Encoding.UTF8.GetBytes("old-doc"), m1),
                },
            };

            var engine = new PhoneBackupEngine();
            var run1 = await engine.RunAsync(provider, new PhoneBackupOptions
            {
                BackupRoot = _tempRoot,
                PhoneName = "Pixel 8",
                PhoneId = "SER1",
                UtcNow = t1,
                IsNtfsVolume = _ => false,
            });

            Assert.Equal(PhoneBackupSnapshotMode.FlatMirror, run1.Manifest.Mode);
            Assert.Equal(2, run1.Manifest.CopiedCount);

            provider.PulledPaths.Clear();
            provider.Files[1] = ("Documents/doc.txt", PhoneBackupCategory.DownloadsAndDocuments, Encoding.UTF8.GetBytes("new-doc-v2"), m2);

            var run2 = await engine.RunAsync(provider, new PhoneBackupOptions
            {
                BackupRoot = _tempRoot,
                PhoneName = "Pixel 8",
                PhoneId = "SER1",
                UtcNow = t2,
                IsNtfsVolume = _ => false,
            });

            Assert.Equal(1, run2.Manifest.ResumedCount);
            Assert.Equal(1, run2.Manifest.CopiedCount);
            Assert.Single(provider.PulledPaths);
            string archived = Path.Combine(run2.PhoneFolder, "_Replaced", t2.ToLocalTime().ToString("yyyy-MM-dd"), "Documents", "doc.txt");
            Assert.True(File.Exists(archived));
            Assert.Equal("old-doc", File.ReadAllText(archived));

            var verify = await engine.VerifyAsync(run2.SnapshotFolder);
            Assert.True(verify.AllOk);
            Assert.Equal(2, verify.OkFiles);
        }

        [Fact]
        public async Task InterruptedRun_ResumesWithoutRepullingVerifiedFiles_AndCleansPartFiles()
        {
            var t1 = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc);
            var m1 = new DateTime(2026, 12, 19, 8, 0, 0, DateTimeKind.Utc);
            var cts = new CancellationTokenSource();

            var provider = new FakeBackupProvider
            {
                Files =
                {
                    ("Photos/one.jpg", PhoneBackupCategory.Photos, Encoding.UTF8.GetBytes("first-file"), m1),
                    ("Photos/two.jpg", PhoneBackupCategory.Photos, Encoding.UTF8.GetBytes("second-file"), m1),
                },
                CancelOnPullIndex = 1, // cancel when starting the 2nd file
                CancelSource = cts,
            };

            var engine = new PhoneBackupEngine();
            await Assert.ThrowsAnyAsync<OperationCanceledException>(() => engine.RunAsync(provider, new PhoneBackupOptions
            {
                BackupRoot = _tempRoot,
                PhoneName = "Pixel 8",
                PhoneId = "SER1",
                UtcNow = t1,
                IsNtfsVolume = _ => true,
            }, cancel: cts.Token));

            // Leave a stale .roda-part beside two.jpg to confirm cleanup.
            string phoneFolder = Path.Combine(_tempRoot, "Pixel 8");
            string snapshotDir = Directory.GetDirectories(phoneFolder).Single();
            string stalePart = Path.Combine(snapshotDir, "Photos", "two.jpg" + PhoneBackupRules.PartSuffix);
            File.WriteAllText(stalePart, "partial-junk");

            provider.PulledPaths.Clear();
            provider.CancelOnPullIndex = -1;

            var resumed = await engine.RunAsync(provider, new PhoneBackupOptions
            {
                BackupRoot = _tempRoot,
                PhoneName = "Pixel 8",
                PhoneId = "SER1",
                UtcNow = t1.AddMinutes(5),
                IsNtfsVolume = _ => true,
            });

            Assert.True(resumed.ResumedPreviousRun);
            Assert.Equal(snapshotDir, resumed.SnapshotFolder);
            Assert.Equal(1, resumed.Manifest.ResumedCount);
            Assert.Equal(1, resumed.Manifest.CopiedCount);
            Assert.Equal(new[] { "Photos/two.jpg" }, provider.PulledPaths);
            Assert.False(File.Exists(stalePart));

            var verify = await engine.VerifyAsync(resumed.SnapshotFolder);
            Assert.True(verify.AllOk);
            Assert.Equal(2, verify.OkFiles);
        }

        [Fact]
        public async Task VerifyAsync_DetectsCorruptedAndMissingFiles()
        {
            var m1 = new DateTime(2026, 12, 19, 8, 0, 0, DateTimeKind.Utc);
            var provider = new FakeBackupProvider
            {
                Files =
                {
                    ("Photos/ok.jpg", PhoneBackupCategory.Photos, Encoding.UTF8.GetBytes("good"), m1),
                    ("Photos/bad.jpg", PhoneBackupCategory.Photos, Encoding.UTF8.GetBytes("original"), m1),
                    ("Photos/gone.jpg", PhoneBackupCategory.Photos, Encoding.UTF8.GetBytes("will-delete"), m1),
                },
            };

            var engine = new PhoneBackupEngine();
            var run = await engine.RunAsync(provider, new PhoneBackupOptions
            {
                BackupRoot = _tempRoot,
                PhoneName = "Pixel 8",
                PhoneId = "SER1",
                IsNtfsVolume = _ => true,
            });

            File.WriteAllText(Path.Combine(run.SnapshotFolder, "Photos", "bad.jpg"), "tampered!");
            File.Delete(Path.Combine(run.SnapshotFolder, "Photos", "gone.jpg"));

            var verify = await engine.VerifyAsync(run.SnapshotFolder);
            Assert.False(verify.AllOk);
            Assert.Equal(3, verify.CheckedFiles);
            Assert.Equal(1, verify.OkFiles);
            Assert.Equal(new[] { "Photos/gone.jpg" }, verify.MissingFiles);
            Assert.Equal(new[] { "Photos/bad.jpg" }, verify.MismatchedFiles);
        }

        [Fact]
        public void SummaryHtml_IsPlainEnglish_AndContainsUpfrontLimitsWithNoEngineJargon()
        {
            var manifest = new PhoneBackupManifest
            {
                PhoneName = "Pixel 8",
                StartedUtc = new DateTime(2026, 12, 20, 10, 0, 0, DateTimeKind.Utc),
                CompletedUtc = new DateTime(2026, 12, 20, 10, 2, 0, DateTimeKind.Utc),
                Complete = true,
                RequestedCategories = PhoneBackupCategory.AllDefault,
                CoveredCategories = PhoneBackupCategory.StorageOnly,
                Limits = PhoneBackupRules.StockAndroidLimits.ToList(),
                Files =
                {
                    new PhoneBackupFileEntry { RelativePath = "Photos/a.jpg", Category = PhoneBackupCategory.Photos, Size = 2048, Status = PhoneBackupFileStatus.Copied },
                },
            };

            string html = PhoneBackupSummary.RenderHtml(manifest);
            Assert.Contains("Pixel 8", html);
            Assert.Contains("What is not included", html);
            Assert.Contains("WhatsApp", html);
            Assert.Contains("App sign-ins and passwords", html);
            Assert.DoesNotContain("adb", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("/sdcard", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("SHA-256", html, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("content://", html, StringComparison.OrdinalIgnoreCase);
        }

        [Fact]
        public void ParseContentQuery_HandlesCommasAndNewlinesInSmsBody_AndDetectsBlocks()
        {
            const string sms =
                "Row: 0 address=+4712345678, date=1734652800000, type=1, body=Hello, world!\nSecond line, still same SMS\n" +
                "Row: 1 address=+4799887766, date=1734652900000, type=2, body=See you at 18:00, ok?\n";

            var messages = PhoneStructuredParse.ParseSms(sms);
            Assert.Equal(2, messages.Count);
            Assert.Equal("+4712345678", messages[0].Address);
            Assert.Equal("Received", messages[0].Direction);
            Assert.Equal("Hello, world!\nSecond line, still same SMS", messages[0].Body);
            Assert.Equal("Sent", messages[1].Direction);
            Assert.Equal("See you at 18:00, ok?", messages[1].Body);

            Assert.True(PhoneStructuredParse.IsBlockedOutput("Error while accessing provider:sms\njava.lang.SecurityException: Permission Denial"));
            Assert.False(PhoneStructuredParse.IsBlockedOutput(sms));
        }

        [Fact]
        public void Contacts_Mms_CallLog_AndAppList_ExportCleanFormats()
        {
            const string contactsRaw =
                "Row: 0 contact_id=7, display_name=Ada Lovelace, mimetype=vnd.android.cursor.item/phone_v2, data1=+47 900 11 222\n" +
                "Row: 1 contact_id=7, display_name=Ada Lovelace, mimetype=vnd.android.cursor.item/email_v2, data1=ada@example.org\n" +
                "Row: 2 contact_id=7, display_name=Ada Lovelace, mimetype=vnd.android.cursor.item/organization, data1=Engines, Ltd.\n";

            var contacts = PhoneStructuredParse.ParseContacts(contactsRaw);
            Assert.Single(contacts);
            string vcf = PhoneStructuredParse.RenderVCard(contacts);
            Assert.Contains("BEGIN:VCARD", vcf);
            Assert.Contains("FN:Ada Lovelace", vcf);
            Assert.Contains("TEL;TYPE=CELL:+47 900 11 222", vcf);
            Assert.Contains("EMAIL:ada@example.org", vcf);
            Assert.Contains("ORG:Engines\\, Ltd.", vcf);

            const string mmsRaw = "Row: 0 _id=12, date=1734652800, msg_box=1, sub=NULL\n";
            const string partsRaw = "Row: 0 mid=12, ct=text/plain, text=Group photo text\nRow: 1 mid=12, ct=image/jpeg, text=NULL\n";
            var mms = PhoneStructuredParse.ParseMms(mmsRaw, partsRaw);
            Assert.Single(mms);
            Assert.Equal("Group photo text", mms[0].Body);
            Assert.Contains("Group photo text", PhoneStructuredParse.RenderMessagesHtml("Pixel 8", mms));

            const string callsRaw = "Row: 0 number=+4712345678, name=Ada, date=1734652800000, duration=42, type=3\n";
            var calls = PhoneStructuredParse.ParseCallLog(callsRaw);
            Assert.Single(calls);
            Assert.Equal("Missed", calls[0].Direction);
            Assert.Contains("Missed,+4712345678,Ada,42", PhoneStructuredParse.RenderCallLogCsv(calls));

            var appsCsv = PhoneStructuredParse.RenderAppListCsv(new[]
            {
                new PhoneApp { Name = "Firefox", Package = "org.mozilla.firefox", System = false },
                new PhoneApp { Name = "Camera", Package = "com.android.camera2", System = true },
            });
            Assert.Contains("Firefox,org.mozilla.firefox,Installed", appsCsv);
            Assert.Contains("Camera,com.android.camera2,Built-in", appsCsv);
        }

        [Fact]
        public async Task Engine_WritesStructuredExports_VerifiesThem_AndReportsBlockedCategoryHonestly()
        {
            var m1 = new DateTime(2026, 12, 19, 8, 0, 0, DateTimeKind.Utc);
            var provider = new FakeBackupProvider
            {
                Supported = PhoneBackupCategory.AllDefault,
                Files =
                {
                    ("Photos/a.jpg", PhoneBackupCategory.Photos, Encoding.UTF8.GetBytes("img"), m1),
                },
                StructuredExports =
                {
                    new PhoneStructuredExport
                    {
                        Category = PhoneBackupCategory.Contacts,
                        Artifacts = { ("Contacts/contacts.vcf", Encoding.UTF8.GetBytes("BEGIN:VCARD\r\nVERSION:3.0\r\nFN:Ada\r\nEND:VCARD\r\n")) },
                    },
                    new PhoneStructuredExport
                    {
                        Category = PhoneBackupCategory.CallHistory,
                        Blocked = true,
                        Note = "Your phone did not share call history over USB.",
                    },
                },
            };

            var engine = new PhoneBackupEngine();
            var run = await engine.RunAsync(provider, new PhoneBackupOptions
            {
                BackupRoot = _tempRoot,
                PhoneName = "Pixel 8",
                PhoneId = "SER1",
                Categories = PhoneBackupCategory.AllDefault,
                IsNtfsVolume = _ => true,
            });

            Assert.True(run.Manifest.Complete);
            Assert.Equal(2, run.Manifest.CopiedCount);   // photo + contacts.vcf
            Assert.Equal(1, run.Manifest.SkippedCount);  // blocked call history
            Assert.True(File.Exists(Path.Combine(run.SnapshotFolder, "Contacts", "contacts.vcf")));

            string summary = File.ReadAllText(run.SummaryPath);
            Assert.Contains("Your phone did not share call history over USB.", summary);

            var verify = await engine.VerifyAsync(run.SnapshotFolder);
            Assert.True(verify.AllOk);
            Assert.Equal(2, verify.OkFiles);
        }

        [Fact]
        public void MtpBackupRules_MatchesStorageRoots_BuildsSafePaths_AndSkipsCaches()
        {
            var dcim = MtpBackupRules.MatchRootFolder("dcim");
            Assert.NotNull(dcim);
            Assert.Equal(PhoneBackupCategory.Photos, dcim.Value.Category);
            Assert.Equal("Photos/DCIM", dcim.Value.CategoryFolder);

            var download = MtpBackupRules.MatchRootFolder("Download");
            Assert.NotNull(download);
            Assert.Equal(PhoneBackupCategory.DownloadsAndDocuments, download.Value.Category);
            Assert.Equal("Downloads", download.Value.CategoryFolder);

            Assert.Null(MtpBackupRules.MatchRootFolder("Android"));
            Assert.Null(MtpBackupRules.MatchRootFolder("Alarms"));

            Assert.Equal("Photos/DCIM/Camera/IMG_001.jpg", MtpBackupRules.BuildRelativePath("Photos/DCIM", new[] { "Camera", "IMG_001.jpg" }));
            Assert.Null(MtpBackupRules.BuildRelativePath("Photos/DCIM", new[] { ".thumbnails", "thumb.jpg" }));
            Assert.Null(MtpBackupRules.BuildRelativePath("Photos/DCIM", Array.Empty<string>()));
        }

        [Fact]
        public async Task MtpProvider_ExposesOnlyStorageAndReportsStructuredCategoriesBlocked()
        {
            var mtp = new MtpPhoneBackupProvider();
            Assert.False(mtp.RequiresSetup);
            Assert.Equal(PhoneBackupCategory.StorageOnly, mtp.SupportedCategories);
            Assert.Contains(mtp.Limits, l => l.Title.Contains("Contacts", StringComparison.OrdinalIgnoreCase));

            var exports = await mtp.ExportStructuredAsync("dev1", "Pixel 8", PhoneBackupCategory.AllDefault);
            Assert.Equal(4, exports.Count);
            Assert.All(exports, e =>
            {
                Assert.True(e.Blocked);
                Assert.Contains("USB debugging", e.Note);
            });
        }

        private sealed class FakeBackupProvider : IPhoneBackupProvider
        {
            public List<(string RelPath, PhoneBackupCategory Category, byte[] Content, DateTime ModifiedUtc)> Files { get; } = new();
            public List<PhoneStructuredExport> StructuredExports { get; } = new();
            public List<string> PulledPaths { get; } = new();
            public int CancelOnPullIndex { get; set; } = -1;
            public CancellationTokenSource CancelSource { get; set; }
            public PhoneBackupCategory Supported { get; set; } = PhoneBackupCategory.StorageOnly;
            private int _pullCalls;

            public string Id => "fake-android";
            public string DisplayName => "Fake Android";
            public bool RequiresSetup => false;
            public PhoneBackupCategory SupportedCategories => Supported;
            public IReadOnlyList<PhoneBackupLimit> Limits => PhoneBackupRules.StockAndroidLimits;

            public Task<PhoneBackupProbe> ProbeAsync(CancellationToken cancel = default) =>
                Task.FromResult(new PhoneBackupProbe { Ready = true, PhoneName = "Pixel 8", PhoneId = "SER1", ProviderId = Id, AvailableCategories = SupportedCategories });

            public Task<IReadOnlyList<PhoneRemoteFile>> ListFilesAsync(string phoneId, PhoneBackupCategory categories, CancellationToken cancel = default)
            {
                IReadOnlyList<PhoneRemoteFile> list = Files
                    .Where(f => (categories & f.Category) != 0)
                    .Select(f => new PhoneRemoteFile
                    {
                        SourcePath = "/sdcard/" + f.RelPath,
                        RelativePath = f.RelPath,
                        Category = f.Category,
                        Size = f.Content.Length,
                        ModifiedUtc = f.ModifiedUtc,
                    })
                    .ToList();
                return Task.FromResult(list);
            }

            public Task<bool> PullFileAsync(string phoneId, PhoneRemoteFile file, string localPartPath, CancellationToken cancel = default)
            {
                int call = _pullCalls++;
                if (CancelOnPullIndex >= 0 && call == CancelOnPullIndex)
                {
                    CancelSource?.Cancel();
                    cancel.ThrowIfCancellationRequested();
                }

                var match = Files.FirstOrDefault(f => f.RelPath == file.RelativePath);
                if (match.Content == null) return Task.FromResult(false);
                File.WriteAllBytes(localPartPath, match.Content);
                PulledPaths.Add(file.RelativePath);
                return Task.FromResult(true);
            }

            public Task<IReadOnlyList<PhoneStructuredExport>> ExportStructuredAsync(
                string phoneId,
                string phoneName,
                PhoneBackupCategory categories,
                CancellationToken cancel = default)
            {
                IReadOnlyList<PhoneStructuredExport> list = StructuredExports
                    .Where(e => (categories & e.Category) != 0)
                    .ToList();
                return Task.FromResult(list);
            }
        }
    }
}
