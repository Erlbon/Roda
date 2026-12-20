// Roda addition (20 Dec 2026, Milestone A phone backups, Slice 1, cards 3873A-3877A). Licensed under the Apache License 2.0.
// Android ADB backup provider: reuses the Phone room's existing adb.exe (from the scrcpy part in spokes.json, over
// USB or paired Wi-Fi). Slice 1 covers user storage (Photos & videos, Downloads & documents); Slice 2 adds structured
// categories (Contacts, SMS/MMS, Call history, App list).
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    public sealed class AdbPhoneBackupProvider : IPhoneBackupProvider
    {
        private readonly Func<Adb> _findAdb;
        private readonly Func<string> _findScrcpy;

        /// <summary>Storage roots mapped per category on stock Android user storage.</summary>
        public static readonly IReadOnlyList<(PhoneBackupCategory Category, string RemoteRoot, string CategoryFolder)> StorageRoots = new[]
        {
            (PhoneBackupCategory.Photos, "/sdcard/DCIM", "Photos/DCIM"),
            (PhoneBackupCategory.Photos, "/sdcard/Pictures", "Photos/Pictures"),
            (PhoneBackupCategory.Photos, "/sdcard/Movies", "Photos/Movies"),
            (PhoneBackupCategory.DownloadsAndDocuments, "/sdcard/Download", "Downloads"),
            (PhoneBackupCategory.DownloadsAndDocuments, "/sdcard/Documents", "Documents"),
        };

        public AdbPhoneBackupProvider(Func<Adb> findAdb = null, Func<string> findScrcpy = null)
        {
            _findAdb = findAdb ?? Adb.Find;
            _findScrcpy = findScrcpy ?? Scrcpy.Find;
        }

        public string Id => "android-adb";
        public string DisplayName => "Android";
        public bool RequiresSetup => true;

        /// <summary>3873A: storage files + Contacts, Messages, Call history, and Installed app list.</summary>
        public PhoneBackupCategory SupportedCategories => PhoneBackupCategory.AllDefault;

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

        public async Task<IReadOnlyList<PhoneStructuredExport>> ExportStructuredAsync(
            string phoneId,
            string phoneName,
            PhoneBackupCategory categories,
            CancellationToken cancel = default)
        {
            var results = new List<PhoneStructuredExport>();
            Adb adb = _findAdb();
            if (adb == null || string.IsNullOrWhiteSpace(phoneId)) return results;

            if ((categories & PhoneBackupCategory.Contacts) != 0)
                results.Add(await ExportContactsAsync(adb, phoneId, cancel).ConfigureAwait(false));

            if ((categories & PhoneBackupCategory.Messages) != 0)
                results.Add(await ExportMessagesAsync(adb, phoneId, phoneName, cancel).ConfigureAwait(false));

            if ((categories & PhoneBackupCategory.CallHistory) != 0)
                results.Add(await ExportCallHistoryAsync(adb, phoneId, cancel).ConfigureAwait(false));

            if ((categories & PhoneBackupCategory.AppList) != 0)
                results.Add(await ExportAppListAsync(adb, phoneId, cancel).ConfigureAwait(false));

            return results;
        }

        private static async Task<PhoneStructuredExport> ExportContactsAsync(Adb adb, string serial, CancellationToken cancel)
        {
            var (ok, output) = await adb.ShellOutputAsync(
                serial,
                "content query --uri content://com.android.contacts/data --projection contact_id:display_name:mimetype:data1",
                60000, cancel).ConfigureAwait(false);

            if (!ok || PhoneStructuredParse.IsBlockedOutput(output))
            {
                return new PhoneStructuredExport
                {
                    Category = PhoneBackupCategory.Contacts,
                    Blocked = true,
                    Note = "Your phone did not share contacts over USB.",
                };
            }

            var contacts = PhoneStructuredParse.ParseContacts(output);
            var utf8 = new UTF8Encoding(false);
            return new PhoneStructuredExport
            {
                Category = PhoneBackupCategory.Contacts,
                Artifacts =
                {
                    ("Contacts/contacts.vcf", utf8.GetBytes(PhoneStructuredParse.RenderVCard(contacts))),
                    ("Contacts/contacts.csv", utf8.GetBytes(PhoneStructuredParse.RenderContactsCsv(contacts))),
                },
            };
        }

        private static async Task<PhoneStructuredExport> ExportMessagesAsync(Adb adb, string serial, string phoneName, CancellationToken cancel)
        {
            var (smsOk, smsOut) = await adb.ShellOutputAsync(
                serial,
                "content query --uri content://sms --projection address:date:type:body",
                60000, cancel).ConfigureAwait(false);

            if (!smsOk || PhoneStructuredParse.IsBlockedOutput(smsOut))
            {
                return new PhoneStructuredExport
                {
                    Category = PhoneBackupCategory.Messages,
                    Blocked = true,
                    Note = "Your phone did not share messages over USB.",
                };
            }

            var messages = new List<PhoneMessageRecord>(PhoneStructuredParse.ParseSms(smsOut));

            // MMS is optional; if blocked or empty we still keep SMS.
            var (mmsOk, mmsOut) = await adb.ShellOutputAsync(
                serial,
                "content query --uri content://mms --projection _id:date:msg_box:sub",
                60000, cancel).ConfigureAwait(false);
            if (mmsOk && !PhoneStructuredParse.IsBlockedOutput(mmsOut))
            {
                var (partOk, partOut) = await adb.ShellOutputAsync(
                    serial,
                    "content query --uri content://mms/part --projection mid:ct:text",
                    60000, cancel).ConfigureAwait(false);
                messages.AddRange(PhoneStructuredParse.ParseMms(mmsOut, partOk ? partOut : ""));
            }

            var utf8 = new UTF8Encoding(false);
            return new PhoneStructuredExport
            {
                Category = PhoneBackupCategory.Messages,
                Artifacts =
                {
                    ("Messages/messages.html", utf8.GetBytes(PhoneStructuredParse.RenderMessagesHtml(phoneName, messages))),
                    ("Messages/messages.csv", utf8.GetBytes(PhoneStructuredParse.RenderMessagesCsv(messages))),
                },
            };
        }

        private static async Task<PhoneStructuredExport> ExportCallHistoryAsync(Adb adb, string serial, CancellationToken cancel)
        {
            var (ok, output) = await adb.ShellOutputAsync(
                serial,
                "content query --uri content://call_log/calls --projection number:name:date:duration:type",
                60000, cancel).ConfigureAwait(false);

            if (!ok || PhoneStructuredParse.IsBlockedOutput(output))
            {
                return new PhoneStructuredExport
                {
                    Category = PhoneBackupCategory.CallHistory,
                    Blocked = true,
                    Note = "Your phone did not share call history over USB.",
                };
            }

            var calls = PhoneStructuredParse.ParseCallLog(output);
            var utf8 = new UTF8Encoding(false);
            return new PhoneStructuredExport
            {
                Category = PhoneBackupCategory.CallHistory,
                Artifacts =
                {
                    ("Calls/call-history.csv", utf8.GetBytes(PhoneStructuredParse.RenderCallLogCsv(calls))),
                },
            };
        }

        private async Task<PhoneStructuredExport> ExportAppListAsync(Adb adb, string serial, CancellationToken cancel)
        {
            IReadOnlyList<PhoneApp> apps = null;
            string scrcpyExe = _findScrcpy();
            if (!string.IsNullOrEmpty(scrcpyExe))
            {
                apps = await Scrcpy.AppsAsync(scrcpyExe, serial, cancel).ConfigureAwait(false);
            }

            if (apps == null || apps.Count == 0)
            {
                // Fallback to pm list packages when scrcpy --list-apps is unavailable.
                var (ok, output) = await adb.ShellOutputAsync(serial, "pm list packages -3", 30000, cancel).ConfigureAwait(false);
                if (!ok)
                {
                    return new PhoneStructuredExport
                    {
                        Category = PhoneBackupCategory.AppList,
                        Blocked = true,
                        Note = "Could not read the list of installed apps.",
                    };
                }
                apps = (output ?? "")
                    .Replace("\r\n", "\n")
                    .Split('\n', StringSplitOptions.RemoveEmptyEntries)
                    .Select(l => l.Trim())
                    .Where(l => l.StartsWith("package:", StringComparison.Ordinal))
                    .Select(l => l.Substring("package:".Length).Trim())
                    .Where(p => p.Length > 0)
                    .Select(p => new PhoneApp { Name = p, Package = p, System = false })
                    .ToList();
            }

            var utf8 = new UTF8Encoding(false);
            return new PhoneStructuredExport
            {
                Category = PhoneBackupCategory.AppList,
                Artifacts =
                {
                    ("Apps/installed-apps.csv", utf8.GetBytes(PhoneStructuredParse.RenderAppListCsv(apps))),
                },
            };
        }
    }
}
