using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;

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
                return (diskResults, cpu);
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
                }));
            });
        }

        private void Offer(string key, Alert alert)
        {
            if (_tracker.ShouldPost(key, alert))
                _center.Post(alert);
        }

        // --- disk -----------------------------------------------------------------------------------------------

        private static List<(string Key, Alert Alert)> ReadDiskResults()
        {
            var result = new List<(string Key, Alert Alert)>();
            try
            {
                // Fixed drives and USB disks, not network drives (1784C). USB hard disks report as Fixed, sticks as Removable.
                foreach (DriveInfo d in DriveInfo.GetDrives().Where(x => (x.DriveType == DriveType.Fixed || x.DriveType == DriveType.Removable) && x.IsReady))
                {
                    Alert a = AlertRules.Disk(d.Name, d.AvailableFreeSpace, d.TotalSize);
                    string key = "disk:" + d.Name.TrimEnd('\\').ToUpperInvariant();
                    result.Add((key, a));
                }
            }
            catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: disk check failed: " + ex.Message); }
            return result;
        }

        // --- CPU temperature --------------------------------------------------------------------------------------

        private static Alert ReadCpu()
        {
            double? c = CpuTemperature.TryRead();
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
                    if (a != null) AddOpenWindowsUpdate(a);
                    Offer("windows-update", a);
                }));
            });
        }

        /// <summary>
        /// 8 Dec 2026: the update alert gets a button to Windows Update (clicking it did nothing). While Roda is the logon
        /// shell, Windows Settings cannot open (2049A), so the alert says so instead of offering a button that cannot work.
        /// </summary>
        private static void AddOpenWindowsUpdate(Alert a)
        {
            if (ManagedShell.Common.Helpers.EnvironmentHelper.IsAppRunningAsShell)
            {
                const string note = "Windows Update is in Windows Settings, which cannot open while Roda is the shell.";
                a.Message = string.IsNullOrEmpty(a.Message) ? note : a.Message + ". " + note;
                return;
            }
            a.ActionText = "Open Windows Update";
            a.Act = () =>
            {
                try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:windowsupdate") { UseShellExecute = true }); }
                catch (Exception ex) { System.Diagnostics.Debug.WriteLine("Action centre: Windows Update did not open: " + ex.Message); }
            };
        }
    }
}
