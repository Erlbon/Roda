// Roda addition (20 Dec 2026, Milestone A phone backups, Slice 1, cards 3873A-3877A). Licensed under the Apache License 2.0.
// Android ADB backup provider: reuses the Phone room's existing adb.exe (from the scrcpy part in spokes.json, over
// USB or paired Wi-Fi). Slice 1 covers user storage (Photos & videos, Downloads & documents); Slice 2 adds structured
// categories (Contacts, SMS/MMS, Call history, App list).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    public sealed class AdbPhoneBackupProvider : IPhoneBackupProvider
    {
        private readonly Func<Adb> _findAdb;

        /// <summary>Storage roots mapped per category on stock Android user storage.</summary>
        public static readonly IReadOnlyList<(PhoneBackupCategory Category, string RemoteRoot, string CategoryFolder)> StorageRoots = new[]
        {
            (PhoneBackupCategory.Photos, "/sdcard/DCIM", "Photos/DCIM"),
            (PhoneBackupCategory.Photos, "/sdcard/Pictures", "Photos/Pictures"),
            (PhoneBackupCategory.Photos, "/sdcard/Movies", "Photos/Movies"),
            (PhoneBackupCategory.DownloadsAndDocuments, "/sdcard/Download", "Downloads"),
            (PhoneBackupCategory.DownloadsAndDocuments, "/sdcard/Documents", "Documents"),
        };

        public AdbPhoneBackupProvider(Func<Adb> findAdb = null)
        {
            _findAdb = findAdb ?? Adb.Find;
        }

        public string Id => "android-adb";
        public string DisplayName => "Android";
        public bool RequiresSetup => true;

        /// <summary>Slice 1: user storage files. Slice 2 adds Contacts, Messages, CallHistory, and AppList.</summary>
        public PhoneBackupCategory SupportedCategories => PhoneBackupCategory.StorageOnly;

        public IReadOnlyList<PhoneBackupLimit> Limits => PhoneBackupRules.StockAndroidLimits;

        public async Task<PhoneBackupProbe> ProbeAsync(CancellationToken cancel = default)
        {
            Adb adb = _findAdb();
            if (adb == null)
            {
                return new PhoneBackupProbe
                {
                    Ready = false,
                    ProviderId = Id,
                    ReasonIfNotReady = "Phone tools are not added yet.",
                };
            }

            IReadOnlyList<Phone> phones = await adb.PhonesAsync(cancel).ConfigureAwait(false);
            Phone ready = phones.FirstOrDefault(p => p.State == PhoneState.Ready && !PhoneParse.IsFixedPort(p.Serial));
            if (ready == null)
            {
                Phone unauth = phones.FirstOrDefault(p => p.State == PhoneState.Unauthorized);
                return new PhoneBackupProbe
                {
                    Ready = false,
                    ProviderId = Id,
                    PhoneName = unauth?.DisplayName,
                    PhoneId = unauth?.Serial,
                    ReasonIfNotReady = unauth != null
                        ? "Allow USB debugging on the phone first."
                        : "No Android phone is ready right now.",
                };
            }

            return new PhoneBackupProbe
            {
                Ready = true,
                ProviderId = Id,
                PhoneName = ready.DisplayName,
                PhoneId = ready.Serial,
                AvailableCategories = SupportedCategories,
            };
        }

        public async Task<IReadOnlyList<PhoneRemoteFile>> ListFilesAsync(
            string phoneId,
            PhoneBackupCategory categories,
            CancellationToken cancel = default)
        {
            Adb adb = _findAdb();
            if (adb == null || string.IsNullOrWhiteSpace(phoneId)) return Array.Empty<PhoneRemoteFile>();

            var all = new List<PhoneRemoteFile>();
            foreach (var (category, remoteRoot, categoryFolder) in StorageRoots)
            {
                if ((categories & category) == 0) continue;
                cancel.ThrowIfCancellationRequested();

                // Only list directories that exist; silence permission errors on OEM subfolders so one folder never aborts the scan.
                string cmd = $"if [ -d '{remoteRoot}' ]; then find '{remoteRoot}' -type f -exec stat -c '%s|%Y|%n' {{}} + 2>/dev/null; fi";
                var (_, output) = await adb.ShellOutputAsync(phoneId, cmd, 120000, cancel).ConfigureAwait(false);
                if (string.IsNullOrWhiteSpace(output)) continue;
                all.AddRange(PhoneBackupParse.ParseStatLines(output, remoteRoot, categoryFolder, category));
            }
            return all;
        }

        public async Task<bool> PullFileAsync(
            string phoneId,
            PhoneRemoteFile file,
            string localPartPath,
            CancellationToken cancel = default)
        {
            Adb adb = _findAdb();
            if (adb == null || file == null || string.IsNullOrWhiteSpace(file.SourcePath)) return false;
            return await adb.PullFileAsync(phoneId, file.SourcePath, localPartPath, 300000, cancel).ConfigureAwait(false);
        }
    }
}
