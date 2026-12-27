using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;
using ManagedShell.Common.Logging;

namespace Roda.ActionCentre
{
    /// <summary>
    /// Reads disk space, CPU temperature and Windows Update state now and then, and posts alerts when the level changes
    /// (1769-1771). The readings are in small methods that never throw; a reading that is not available gives no alert.
    /// Start and Stop on the UI thread.
    /// </summary>
    public sealed class AlertSources
    {
        private readonly AlertCenter _center;
        private readonly Dispatcher _ui;
        private readonly LevelTracker _tracker = new LevelTracker();
#if !RODAPE
        private readonly StartupDiff _startup = new StartupDiff();
#endif
        private readonly DispatcherTimer _fast = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
        private readonly DispatcherTimer _updates = new DispatcherTimer { Interval = TimeSpan.FromMinutes(60) };
        private int _fastTick;
        private bool _updateCheckRunning;

        public AlertSources(AlertCenter center)
        {
            _center = center;
            _ui = Dispatcher.CurrentDispatcher;
        }

        private DispatcherTimer _firstUpdate;
        private volatile bool _fastCheckRunning;
        private volatile bool _stopped;

        public void Start()
        {
            _stopped = false;
            _fast.Tick += (s, e) => CheckFast();
            _updates.Tick += (s, e) => CheckUpdates();
            _fast.Start();
            _updates.Start();
            CheckFast();
            // the first Windows Update check waits a little: it asks the update service and can take a while
            _firstUpdate = new DispatcherTimer { Interval = TimeSpan.FromSeconds(45) };
            _firstUpdate.Tick += (s, e) => { _firstUpdate?.Stop(); CheckUpdates(); };
            _firstUpdate.Start();
        }

        public void Stop()
        {
            _stopped = true;
            _fast.Stop();
            _updates.Stop();
            _firstUpdate?.Stop();
        }

        private void CheckFast()
        {
            if (_fastCheckRunning || _stopped) return;
            _fastCheckRunning = true;
            bool checkDisks = _fastTick++ % 4 == 0;
            Task.Run(() =>
            {
                List<(string Key, Alert Alert)> diskResults = checkDisks ? ReadDiskResults() : null;
                Alert cpu = ReadCpu();
#if !RODAPE
                List<StartupEntry> newStartup = _startup.FindNew(StartupSnapshot.ReadLive());
                Dictionary<string, StartupJudgement> judged = null;
                if (newStartup.Count > 0)
                {
                    // 3225B: Spoke-Vigil judges what is new; if it cannot, the alert is the plain one (the entry is already seen)
                    try { judged = StartupList.Judge(newStartup); }
                    catch (Exception ex) { ShellLogger.Warning("Action centre: Vigil could not judge a new startup item: " + ex.Message); }
                }
#else
                List<StartupEntry> newStartup = null;
                Dictionary<string, StartupJudgement> judged = null;
#endif
                return (diskResults, cpu, newStartup, judged);
            }).ContinueWith(t =>
            {
                _ui.BeginInvoke(new Action(() =>
                {
                    _fastCheckRunning = false;
                    if (_stopped || t.Status != TaskStatus.RanToCompletion) return;
                    if (t.Result.diskResults != null)
                    {
                        foreach (var item in t.Result.diskResults)
                            Offer(item.Key, item.Alert);
                    }
                    Offer("cpu-temperature", t.Result.cpu);
                    if (t.Result.newStartup != null)
                    {
                        foreach (var entry in t.Result.newStartup)
                            PostStartupAlert(entry, t.Result.judged != null && t.Result.judged.TryGetValue(entry.Key, out var j) ? j : null);
                    }
                }));
            });
        }

        private void Offer(string key, Alert alert, string detail = null)
        {
            if (_tracker.ShouldPost(key, alert, detail))
                _center.Post(alert);
        }

        // --- disk -----------------------------------------------------------------------------------------------

        private List<(string Key, Alert Alert)> ReadDiskResults()
        {
            var result = new List<(string Key, Alert Alert)>();
            try
            {
                // Fixed drives and USB disks, not network drives (1784C). USB hard disks report as Fixed, sticks as Removable.
                foreach (DriveInfo d in DriveInfo.GetDrives().Where(x => (x.DriveType == DriveType.Fixed || x.DriveType == DriveType.Removable) && x.IsReady))
                {
                    Alert a = AlertRules.Disk(d.Name, d.AvailableFreeSpace, d.TotalSize);
                    if (a != null) AddDiskActions(a, d.Name);
                    string key = "disk:" + d.Name.TrimEnd('\\').ToUpperInvariant();
                    result.Add((key, a));
                }
            }
            catch (Exception ex) { ShellLogger.Warning("Action centre: disk check failed: " + ex.Message); }
            return result;
        }

        // --- CPU temperature --------------------------------------------------------------------------------------

        private static Alert ReadCpu()
        {
            double? c = null;
#if !RODAPE
            // the helper reads the processor itself; Windows' thermal zone is some place in the PC
            if (Roda.Common.SincereClient.HelperOn && Roda.Common.SincereClient.AskAsync(processorOnly: true).GetAwaiter().GetResult() is { } answer)
                c = Roda.Common.SincereClient.ProcessorTemperature(answer.Readings);
#endif
            c ??= CpuTemperature.TryRead();
            return c.HasValue ? AlertRules.CpuTemperature(c.Value) : null;
        }

        // --- Windows Update ---------------------------------------------------------------------------------------

        private void CheckUpdates()
        {
            if (_updateCheckRunning) return;
            _updateCheckRunning = true;
            Task.Run(() => WindowsUpdateReader.TryRead()).ContinueWith(t =>
            {
                _ui.BeginInvoke(new Action(() =>
                {
                    _updateCheckRunning = false;
                    if (t.Status != TaskStatus.RanToCompletion || t.Result == null) return;
                    Alert a = AlertRules.WindowsUpdate(t.Result.Value);
                    string failed = t.Result.Value.FailedTitle;   // a different update failing posts again
                    if (a != null) AddOpenWindowsUpdate(a);
                    Offer("windows-update", a, failed);
                }));
            });
        }

        /// <summary>
        /// 8 Dec 2026: the update alert gets a button to Windows Update (clicking it did nothing). While Roda is the logon
        /// shell, Windows Settings cannot open (2049A), so the alert says so instead of offering a button that cannot work.
        /// </summary>
        private static void AddOpenWindowsUpdate(Alert a)
        {
            if (!Roda.Common.WindowsAppsHost.SettingsCanOpen)
            {
                const string note = "Windows Update is in Windows Settings, which cannot open while Roda is the shell.";
                a.Message = string.IsNullOrEmpty(a.Message) ? note : a.Message + ". " + note;
                return;
            }
            a.ActionText = "Open Windows Update";
            a.Act = () =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:windowsupdate") { UseShellExecute = true }); }
                catch (Exception ex) { ShellLogger.Warning("Action centre: Windows Update did not open: " + ex.Message); }
            };
        }

        // --- 1769 low-disk handoff & 2503C startup watcher ------------------------------------------------------

        /// <summary>
        /// The low-disk alert's buttons: (drive, true for "See what's using space"). The desktop build sets it at start to
        /// open "Free up space" (3070B 3071B, Roda.MenuBar's FreeSpaceWindow, which this project cannot see); RodaPE keeps
        /// the hand-off below.
        /// </summary>
        public static Action<string, bool> OpenFreeSpace { get; set; }

        private void AddDiskActions(Alert a, string driveRoot)
        {
            a.ActionText = "Clean up space";
            a.Act = () => (OpenFreeSpace ?? HandOffFreeSpace)(driveRoot, false);
            a.SecondText = "See what's using space";
            a.SecondAct = () => (OpenFreeSpace ?? HandOffFreeSpace)(driveRoot, true);
        }

        /// <summary>3812A: the PEroxide preview starts in the background with no window, so the panel says it is looking,
        /// or why it could not start.</summary>
        private void HandOffFreeSpace(string driveRoot, bool folders)
        {
            if (folders) { VigilRunnerBridge.LaunchDiskMap(driveRoot); return; }
            (bool looking, string error) = VigilRunnerBridge.LaunchCleanup(driveRoot);
            if (looking)
                _center.Post(new Alert
                {
                    Key = "freespace:preview",
                    Source = "Disk",
                    Title = "Looking for things to clean...",
                    Message = $"PEroxide is reading what can be cleaned on {driveRoot}. Nothing is deleted.",
                    Colour = AlertColour.Blue,
                });
            else if (error != null)
                _center.Post(new Alert
                {
                    Key = "freespace:preview",
                    Source = "Disk",
                    Title = "Could not start the clean-up",
                    Message = error,
                    Colour = AlertColour.Yellow,
                });
        }

        private void PostStartupAlert(StartupEntry entry, StartupJudgement judged)
        {
            _center.Post(StartupAlert(entry, judged, () => TurnOffStartupEntry(entry), () => StartupQuarantine.ShowInFolder(entry)));
        }

        /// <summary>3225B: the plain alert, or one with Vigil's mark and reasons: red for Suspicious, yellow for Look at this, a short green notice for Looks fine.</summary>
        public static Alert StartupAlert(StartupEntry entry, StartupJudgement judged, Action turnOff, Action showInFolder)
        {
            string place = $"{entry.Location}: {entry.Command}";
            var alert = new Alert
            {
                Key = "startup:" + entry.Key,
                Source = "Startup",
                Title = $"New startup item: {entry.Name}",
                Message = judged == null ? place : $"{judged.Reason} ({place})",
                Colour = AlertColour.Yellow,
                Urgency = AlertUrgency.Normal,
                ActionText = "Turn off",
                Act = turnOff,
                SecondText = "Show in folder",
                SecondAct = showInFolder,
            };
            if (judged?.Mark == "Suspicious")
            {
                alert.Colour = AlertColour.Red;
                alert.Urgency = AlertUrgency.Urgent;
            }
            else if (judged?.Mark == "LooksFine" || judged?.Mark == "Known")
            {
                alert.Colour = AlertColour.Green;
                alert.ExpiresAt = DateTime.Now.AddMinutes(2);
            }
            return alert;
        }

#if !RODAPE
        /// <summary>For an entry that needs administrator rights the alert opens the Startup list, whose Turn off asks for them.</summary>
        public static Alert CouldNotTurnOffAlert(StartupEntry entry, string error)
        {
            var alert = new Alert
            {
                Key = "startup:off:" + entry.Key,
                Source = "Startup",
                Title = $"Could not turn off {entry.Name}",
                Message = error,
                Colour = AlertColour.Yellow,
            };
            if (error == StartupTurnOff.NeedsAdmin)
            {
                alert.ActionText = "Open the list";
                alert.Act = () => StartupList.Open?.Invoke();
            }
            return alert;
        }
#endif

        /// <summary>The alert's Turn off goes through the same code as the Startup list window, so the value's kind is kept,
        /// the turn-off is logged for Undo after a restart and a machine-wide entry says it needs administrator rights (card 3429).</summary>
        private void TurnOffStartupEntry(StartupEntry entry)
        {
#if !RODAPE
            Task.Run(() =>
            {
                var item = StartupList.Match(entry, StartupList.Read(null, newIsNotAPoint: true).Items);
                var log = StartupTurnOffLog.Default();
                string error = item == null ? "That startup entry is no longer there." : StartupTurnOff.TurnOff(item, log, StartupQuarantine.QuarantineFolder);
                return (error, turned: error == null ? log.Items[log.Items.Count - 1] : null, log);
            }).ContinueWith(t => _ui.BeginInvoke(new Action(() =>
            {
                if (_stopped) return;
                if (t.Status != TaskStatus.RanToCompletion || t.Result.error != null)
                {
                    _center.Post(CouldNotTurnOffAlert(entry, t.Status == TaskStatus.RanToCompletion ? t.Result.error : t.Exception.GetBaseException().Message));
                    return;
                }
                var (_, turned, log) = t.Result;
                _center.Post(new Alert
                {
                    Key = "startup:off:" + entry.Key,
                    Source = "Startup",
                    Title = $"Turned off: {entry.Name}",
                    Message = "Moved out of startup. You can put it back with Undo.",
                    Colour = AlertColour.Neutral,
                    ActionText = "Undo",
                    Act = () =>
                    {
                        string undoErr = StartupTurnOff.Undo(turned, log);
                        string key = "startup:undo:" + entry.Key;
                        _center.Post(undoErr == null
                            ? new Alert
                            {
                                Key = key,
                                Source = "Startup",
                                Title = $"Restored: {entry.Name}",
                                Message = "Put back in startup.",
                                Colour = AlertColour.Green,
                            }
                            : new Alert
                            {
                                Key = key,
                                Source = "Startup",
                                Title = $"Could not restore {entry.Name}",
                                Message = undoErr,
                                Colour = AlertColour.Yellow,
                            });
                    },
                });
            })));
#endif
        }
    }
}
