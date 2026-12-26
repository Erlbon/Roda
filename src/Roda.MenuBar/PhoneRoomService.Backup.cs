// Roda addition (20 Dec 2026, Milestone A phone backups, Slice 3, cards 3870A-3877A). Licensed under the Apache License 2.0.
// Wires PhoneBackupEngine + AdbPhoneBackupProvider into the Phone room:
// - Reads latest snapshot manifest for the phone's folder (C:\Roda\Backups\Phones\<phone> by default, 3872A).
// - Runs incremental/resumable backups and SHA-256 verification on a background thread with throttled UI updates.
// - Opens backup folder via FileManagerChoice (Dossier --explorer or Windows Explorer, 121B).
// - Posts a one-time calm status-panel offer on USB plug-in when no backup exists or the newest is > 7 days old (3871A).
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Microsoft.Win32;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Machines;
using static Roda.Machines.MachinesText;

namespace Roda.MenuBar
{
    public sealed partial class PhoneRoomService
    {
        private const string BackupOfferKey = "phone-backup-offer";

        private readonly PhoneBackupEngine _backupEngine = new PhoneBackupEngine();
        private readonly IPhoneBackupProvider _backupProvider = new AdbPhoneBackupProvider();
        private readonly IPhoneBackupProvider _mtpProvider = new MtpPhoneBackupProvider();
        private readonly HashSet<string> _backupOffered = new HashSet<string>(StringComparer.Ordinal);
        private PhoneBackupProbe _mtpProbe;
        private string _backupOfferSerial;
        private CancellationTokenSource _backupCancel;
        private bool _backupRunning, _backupVerifying, _openBackupView;
        private string _backupPhase, _backupCurrentFile, _backupVerifyMessage;
        private bool? _backupVerifyOk;
        private int _backupCompletedFiles, _backupTotalFiles;
        private double _backupFraction;
        private string _backupPhoneFolder, _backupLatestSnapshot, _backupLatestSummary;
        private PhoneBackupManifest _backupLatestManifest;

        public PhoneBackupViewState Backup
        {
            get
            {
                lock (_gate)
                {
                    bool adbReady = _stage == PhoneRoomStage.Ready && _phone != null;
                    bool mtpReady = !adbReady && _mtpProbe?.Ready == true;
                    IPhoneBackupProvider activeProvider = mtpReady ? _mtpProvider : _backupProvider;
                    string phoneName = adbReady
                        ? _phone.DisplayName
                        : mtpReady
                            ? _mtpProbe.PhoneName
                            : (string.IsNullOrWhiteSpace(_settings.PhoneName) ? "Phone" : _settings.PhoneName);
                    string root = ActiveBackupRoot();
                    string folder = string.IsNullOrWhiteSpace(_backupPhoneFolder)
                        ? Path.Combine(root, PhoneBackupRules.SafeSegment(phoneName, "Phone"))
                        : _backupPhoneFolder;

                    var m = _backupLatestManifest;
                    int saved = m == null ? 0 : m.CopiedCount + m.HardLinkedCount + m.ResumedCount;
                    int skipped = m == null ? 0 : m.SkippedCount + m.FailedCount;
                    int categories = SelectedBackupCategories();
                    bool expanded = !_settings.PhoneBackupLimitsFolded;

                    return new PhoneBackupViewState
                    {
                        Running = _backupRunning,
                        Verifying = _backupVerifying,
                        Phase = _backupPhase,
                        CurrentFile = _backupCurrentFile,
                        CompletedFiles = _backupCompletedFiles,
                        TotalFiles = _backupTotalFiles,
                        ProgressFraction = _backupFraction,
                        HasBackup = m != null,
                        LastComplete = m?.Complete ?? false,
                        LastBackupUtc = m?.CompletedUtc ?? m?.StartedUtc,
                        LastSavedFiles = saved,
                        LastSkippedFiles = skipped,
                        LastSavedSizeText = m != null ? PhoneBackupRules.FormatBytes(m.SavedBytes) : null,
                        BackupFolder = folder,
                        LatestSummaryPath = _backupLatestSummary,
                        VerifyMessage = _backupVerifyMessage,
                        VerifyOk = _backupVerifyOk,
                        SelectedCategories = categories,
                        LimitsExpanded = expanded,
                        FilesOnlyMode = mtpReady,
                        MtpPhoneName = mtpReady ? _mtpProbe.PhoneName : null,
                        CanStartBackup = (adbReady || mtpReady) && !_backupRunning && !_backupVerifying,
                        Limits = activeProvider.Limits
                            .Select(l => new PhoneBackupLimitView { Title = l.Title, Detail = l.Detail })
                            .ToList(),
                    };
                }
            }
        }

        public bool ConsumeOpenBackupView()
        {
            lock (_gate)
            {
                if (!_openBackupView) return false;
                _openBackupView = false;
                return true;
            }
        }

        private string ActiveBackupRoot() =>
            string.IsNullOrWhiteSpace(_settings.PhoneBackupFolder) ? RodaDrive.PhoneBackups : _settings.PhoneBackupFolder;

        private int SelectedBackupCategories() =>
            _settings.PhoneBackupCategories < 0 ? (int)PhoneBackupCategory.AllDefault : _settings.PhoneBackupCategories;

        private void RefreshBackupSummary(string phoneName)
        {
            if (string.IsNullOrWhiteSpace(phoneName)) return;
            string root = ActiveBackupRoot();
            string phoneFolder = Path.Combine(root, PhoneBackupRules.SafeSegment(phoneName, "Phone"));
            var (snapshotDir, manifest) = FindLatestManifest(phoneFolder);
            string summary = snapshotDir != null ? Path.Combine(snapshotDir, PhoneBackupRules.SummaryFileName) : null;
            if (summary != null && !File.Exists(summary)) summary = null;

            lock (_gate)
            {
                _backupPhoneFolder = phoneFolder;
                _backupLatestSnapshot = snapshotDir;
                _backupLatestManifest = manifest;
                _backupLatestSummary = summary;
            }
        }

        private static (string snapshotDir, PhoneBackupManifest manifest) FindLatestManifest(string phoneFolder)
        {
            if (!Directory.Exists(phoneFolder)) return (null, null);

            // FlatMirror manifest directly inside phoneFolder.
            var rootManifest = PhoneBackupEngine.LoadManifest(Path.Combine(phoneFolder, PhoneBackupRules.ManifestFileName));
            if (rootManifest != null) return (phoneFolder, rootManifest);

            // NTFS dated snapshot folders: newest first.
            foreach (string dir in Directory.GetDirectories(phoneFolder).OrderByDescending(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase))
            {
                string name = Path.GetFileName(dir);
                if (name.StartsWith("_", StringComparison.Ordinal)) continue;
                var m = PhoneBackupEngine.LoadManifest(Path.Combine(dir, PhoneBackupRules.ManifestFileName));
                if (m != null) return (dir, m);
            }
            return (null, null);
        }

        private async Task RefreshMtpFallbackAsync()
        {
            PhoneBackupProbe probe;
            try { probe = await _mtpProvider.ProbeAsync().ConfigureAwait(false); }
            catch (Exception ex)
            {
                ShellLogger.Warning("Phone backup: MTP check failed: " + ex.Message);
                probe = null;
            }
            bool changed;
            lock (_gate)
            {
                changed = (_mtpProbe?.Ready ?? false) != (probe?.Ready ?? false)
                       || !string.Equals(_mtpProbe?.PhoneId, probe?.PhoneId, StringComparison.Ordinal);
                _mtpProbe = probe;
            }
            if (probe?.Ready == true) RefreshBackupSummary(probe.PhoneName);
            if (changed) Raise();
        }

        public void StartBackup()
        {
            IPhoneBackupProvider provider;
            string phoneName;
            string phoneId;
            string root;
            int categories;
            CancellationToken token;

            lock (_gate)
            {
                if (_backupRunning || _backupVerifying) return;
                if (_stage == PhoneRoomStage.Ready && _phone != null)
                {
                    provider = _backupProvider;
                    phoneName = _phone.DisplayName;
                    phoneId = _phone.Serial;
                    categories = SelectedBackupCategories();
                }
                else if (_mtpProbe?.Ready == true)
                {
                    provider = _mtpProvider;
                    phoneName = _mtpProbe.PhoneName;
                    phoneId = _mtpProbe.PhoneId;
                    categories = SelectedBackupCategories() & (int)PhoneBackupCategory.StorageOnly;
                    if (categories == 0) categories = (int)PhoneBackupCategory.StorageOnly;
                }
                else
                {
                    return;
                }
                root = ActiveBackupRoot();
                _backupCancel?.Cancel();
                _backupCancel = new CancellationTokenSource();
                token = _backupCancel.Token;
                _backupRunning = true;
                _backupPhase = L("Scanning phone...");
                _backupCurrentFile = null;
                _backupCompletedFiles = 0;
                _backupTotalFiles = 0;
                _backupFraction = 0;
                _backupVerifyMessage = null;
                _backupVerifyOk = null;
            }

            Ui(() => ActionCentreHost.Instance?.Center.DismissKey(BackupOfferKey));
            Raise();

            DateTime lastUiPush = DateTime.MinValue;
            var progress = new Progress<PhoneBackupProgress>(p =>
            {
                bool push;
                lock (_gate)
                {
                    _backupPhase = p.Phase;
                    _backupCurrentFile = p.CurrentFile;
                    _backupCompletedFiles = p.CompletedFiles;
                    _backupTotalFiles = p.TotalFiles;
                    _backupFraction = p.Fraction;
                    DateTime now = DateTime.UtcNow;
                    push = (now - lastUiPush) >= TimeSpan.FromMilliseconds(250) || p.CompletedFiles == p.TotalFiles;
                    if (push) lastUiPush = now;
                }
                if (push) Raise();
            });

            Task.Run(async () =>
            {
                try
                {
                    var result = await _backupEngine.RunAsync(provider, new PhoneBackupOptions
                    {
                        BackupRoot = root,
                        PhoneName = phoneName,
                        PhoneId = phoneId,
                        Categories = (PhoneBackupCategory)categories,
                    }, progress, token).ConfigureAwait(false);

                    // 3876A: collapse the upfront limits box automatically after the first completed backup.
                    if (result.Manifest.Complete && !_settings.PhoneBackupLimitsFolded)
                        Ui(() => _settings.PhoneBackupLimitsFolded = true);

                    lock (_gate)
                    {
                        _backupPhoneFolder = result.PhoneFolder;
                        _backupLatestSnapshot = result.SnapshotFolder;
                        _backupLatestManifest = result.Manifest;
                        _backupLatestSummary = result.SummaryPath;
                    }
                    ShellLogger.Info($"Phone backup finished for {phoneName}: {result.Manifest.CopiedCount} copied, {result.Manifest.HardLinkedCount} linked, {result.Manifest.ResumedCount} resumed, {result.Manifest.SkippedCount} skipped");
                }
                catch (OperationCanceledException)
                {
                    RefreshBackupSummary(phoneName);
                    ShellLogger.Info("Phone backup paused by user");
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Phone backup failed: " + ex.Message);
                    lock (_gate)
                    {
                        _backupVerifyOk = false;
                        _backupVerifyMessage = L("Backup stopped: {0}", ex.Message);
                    }
                }
                finally
                {
                    lock (_gate)
                    {
                        _backupRunning = false;
                        _backupPhase = null;
                        _backupCurrentFile = null;
                    }
                    Raise();
                }
            });
        }

        public void CancelBackup()
        {
            lock (_gate) _backupCancel?.Cancel();
        }

        public void VerifyBackup()
        {
            string snapshot;
            lock (_gate)
            {
                if (_backupRunning || _backupVerifying || string.IsNullOrWhiteSpace(_backupLatestSnapshot)) return;
                snapshot = _backupLatestSnapshot;
                _backupVerifying = true;
                _backupVerifyMessage = L("Checking backup files...");
                _backupVerifyOk = null;
            }
            Raise();

            Task.Run(async () =>
            {
                try
                {
                    PhoneBackupVerifyResult r = await _backupEngine.VerifyAsync(snapshot).ConfigureAwait(false);
                    lock (_gate)
                    {
                        _backupVerifyOk = r.AllOk;
                        _backupVerifyMessage = r.AllOk
                            ? L("Checked OK ({0} files)", r.OkFiles)
                            : L("{0} missing, {1} changed", r.MissingFiles.Count, r.MismatchedFiles.Count);
                    }
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning("Phone backup verify failed: " + ex.Message);
                    lock (_gate)
                    {
                        _backupVerifyOk = false;
                        _backupVerifyMessage = L("Could not check backup: {0}", ex.Message);
                    }
                }
                finally
                {
                    lock (_gate) _backupVerifying = false;
                    Raise();
                }
            });
        }

        public void OpenBackupFolder()
        {
            string folder = Backup.BackupFolder;
            try
            {
                Directory.CreateDirectory(folder);
                string fm = _settings.FileManager;
                if (FileManagerChoice.IsDossier(fm))
                {
                    string exe = Environment.ExpandEnvironmentVariables(fm.Trim().Trim('"'));
                    if (File.Exists(exe))
                    {
                        Process.Start(new ProcessStartInfo(exe, FileManagerChoice.DossierArguments(folder)) { UseShellExecute = false });
                        return;
                    }
                }
                Process.Start(new ProcessStartInfo("explorer.exe", FileManagerChoice.Arguments("explorer.exe", folder)) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Phone backup: could not open folder: " + ex.Message);
            }
        }

        public void OpenBackupSummary()
        {
            string summary = Backup.LatestSummaryPath;
            if (string.IsNullOrWhiteSpace(summary) || !File.Exists(summary)) return;
            try
            {
                Process.Start(new ProcessStartInfo(summary) { UseShellExecute = true });
            }
            catch (Exception ex)
            {
                ShellLogger.Warning("Phone backup: could not open report: " + ex.Message);
            }
        }

        public void ChooseBackupFolder()
        {
            Ui(() =>
            {
                var dlg = new OpenFolderDialog
                {
                    Title = L("Choose folder for phone backups"),
                    InitialDirectory = Directory.Exists(ActiveBackupRoot()) ? ActiveBackupRoot() : RodaDrive.Root,
                };
                if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.FolderName))
                {
                    _settings.PhoneBackupFolder = dlg.FolderName;
                    RefreshBackupSummary(PhoneName);
                    Raise();
                }
            });
        }

        public void ToggleBackupCategory(int categoryFlag)
        {
            Ui(() =>
            {
                int current = SelectedBackupCategories();
                int next = current ^ categoryFlag;
                if (next == 0) return;   // keep at least one category ticked
                _settings.PhoneBackupCategories = next;
                Raise();
            });
        }

        public void ToggleBackupLimits()
        {
            Ui(() =>
            {
                _settings.PhoneBackupLimitsFolded = !_settings.PhoneBackupLimitsFolded;
                Raise();
            });
        }

        // ---- One-time USB plug-in offer (3871A) ----

        private void UpdateBackupPlugInOffer(IReadOnlyList<Phone> phones)
        {
            bool dismiss;
            lock (_gate)
            {
                _backupOffered.RemoveWhere(serial => !phones.Any(p => p.Serial == serial));
                dismiss = _backupOfferSerial != null && !phones.Any(p => p.Serial == _backupOfferSerial);
                if (dismiss) _backupOfferSerial = null;
            }
            if (dismiss) Ui(() => ActionCentreHost.Instance?.Center.DismissKey(BackupOfferKey));

            // Offer only for a ready, cable-connected phone that Roda already knows (not a stranger's phone).
            Phone cablePhone = phones.FirstOrDefault(p => p != null && p.State == PhoneState.Ready && !p.Wireless && IsRemembered(p));
            if (cablePhone == null) return;

            bool alreadyOffered, running;
            lock (_gate)
            {
                alreadyOffered = _backupOffered.Contains(cablePhone.Serial);
                running = _backupRunning;
            }
            if (alreadyOffered || running) return;

            string phoneFolder = Path.Combine(ActiveBackupRoot(), PhoneBackupRules.SafeSegment(cablePhone.DisplayName, "Phone"));
            var (_, manifest) = FindLatestManifest(phoneFolder);
            DateTime? lastCompleted = manifest != null && manifest.Complete ? (manifest.CompletedUtc ?? manifest.StartedUtc) : null;

            if (!PhoneRoomRules.ShouldOfferBackup(manifest != null && manifest.Complete, lastCompleted, DateTime.UtcNow, alreadyOffered))
                return;

            var center = Ui(() => ActionCentreHost.Instance?.Center);
            if (center == null) return;

            lock (_gate)
            {
                _backupOffered.Add(cablePhone.Serial);
                _backupOfferSerial = cablePhone.Serial;
            }

            string detail = lastCompleted == null
                ? L("Save your photos, contacts and messages to this PC. Only new files are copied next time.")
                : L("Last backup was {0} days ago. Only new and changed items will be copied.", Math.Max(1, (int)(DateTime.UtcNow - lastCompleted.Value).TotalDays));

            Ui(() => center.Post(new Alert
            {
                Key = BackupOfferKey,
                Source = L("Your phone"),
                Title = L("Back up {0} now?", cablePhone.DisplayName),
                Message = detail,
                Colour = AlertColour.Blue,
                ActionText = L("Back up"),
                Act = () =>
                {
                    lock (_gate) _openBackupView = true;
                    AppBarHost.Instance?.OpenRoom(PanelRooms.Phone);
                    StartBackup();
                },
                SecondText = L("Not now"),
                SecondAct = () => { },
            }));
        }
    }
}
#endif
