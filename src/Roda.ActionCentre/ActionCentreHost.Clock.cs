using Roda.Clock;
using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    // Roda addition (6 Dec 2026, 1911B, 1914A, 1921B, 1922A): the countdown timer, the stopwatch and the alarms live in
    // the action centre; what ends is an alert (do not disturb holds the toast, no sound, 1766). The time-sync check asks
    // Windows' time service ("w32tm /query /status /verbose", read only, no window) two minutes after start and then every
    // six hours, when its tick in the Clock group is on.
    public sealed partial class ActionCentreHost
    {
        private DispatcherTimer _syncTimer;

        /// <summary>The shared timers (also ClockHub.Timers).</summary>
        public static ClockTimers Timers => ClockHub.Timers;

        private void StartClock()
        {
            Timers.LoadAlarms(_options.Alarms);
            Timers.LoadState(_options.ClockTimerState);   // 2177A: running timers and the stopwatch carry on
            Timers.Changed += SaveTimerState;
            ClockHub.ShowTimers = () =>
            {
                Open();
                // the live cards show what runs; with nothing going, the block opens (2170A, 2172A)
                if (!Timers.AnyActive) _panel?.OpenTimersBlock();
            };

            StartTasks();

            // the timer always runs; CheckTimeSync reads the setting each time, so a change applies at once (3496)
            _syncTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
            _syncTimer.Tick += (s, e) =>
            {
                _syncTimer.Interval = TimeSpan.FromHours(6);
                CheckTimeSync();
            };
            _syncTimer.Start();
            // 8 Dec 2026: when the clock is set (Windows' time changed, or "Synchronise time" ran), look again
            // after a moment, so the alert goes away by itself once the clock is right
            Microsoft.Win32.SystemEvents.TimeChanged += OnTimeChanged;
            ClockHub.RecheckTimeSync = () => RecheckTimeSyncSoon();
        }

        private void OnTimeChanged(object sender, EventArgs e) => RecheckTimeSyncSoon();

        private DispatcherTimer _recheckTimer;

        /// <summary>One look at the time service 10 s from now (repeated calls move it, they do not stack).</summary>
        private void RecheckTimeSyncSoon()
        {
            Dispatcher d = System.Windows.Application.Current?.Dispatcher;
            if (d == null) return;
            d.BeginInvoke(new Action(() =>
            {
                if (_instance != this || _syncTimer == null) return;
                if (_recheckTimer == null)
                {
                    _recheckTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
                    _recheckTimer.Tick += (s, e) => { _recheckTimer.Stop(); CheckTimeSync(); };
                }
                _recheckTimer.Stop();
                _recheckTimer.Start();
            }));
        }

        /// <summary>Developer tools (1804A, "/ctl timers"): opens the panel and its timers block on a tab.</summary>
        public void ShowTimersTab(string tab, bool egg)
        {
            if (_panel == null) return;
            Open();
            _panel.ShowTimersTab(tab, egg);
        }

        /// <summary>Developer tools: whether the timers block is open, and on which tab.</summary>
        public (bool Open, string Tab) TimersBlockState => _panel == null ? (false, "") : (_panel.TimersBlockOpen, _panel.TimersTabName);

        // ---- the task list (2549B-2552B, 9 Dec 2026) ----

        /// <summary>The shared task list (also ClockHub.Tasks).</summary>
        public static TaskStore Tasks => ClockHub.Tasks;

        private void StartTasks()
        {
            Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
            Tasks.Post = read => dispatcher.BeginInvoke(read);
            // 2 Jan 2027: the tasks file can lie on a drive that does not answer, so it is read and written off this thread
            var drive = new Roda.Common.DriveRead();
            Tasks.OffThread = (work, then) => drive.InTurn(work, then, ex => ManagedShell.Common.Logging.ShellLogger.Error($"Tasks file: {ex}"));
            Tasks.Open(_options.TasksFile);
            _options.TasksFileChanged += OnTasksFileChanged;
            ClockHub.ShowTasks = () =>
            {
                Open();
                _panel?.SetBlockView(StatusBlockView.Tasks);
            };
            TasksDayAlert();
        }

        private void StopTasks()
        {
            ClockHub.ShowTasks = null;
            _options.TasksFileChanged -= OnTasksFileChanged;
            Tasks.Close();
        }

        // Settings, Clock pointed the list at another file
        private void OnTasksFileChanged(object sender, EventArgs e) => Tasks.Open(_options.TasksFile);

        /// <summary>2552B: one alert a day, the first time Roda runs that day (at start, or when midnight passes while
        /// it runs), saying what is due today and what is late. The day is remembered, so a restart does not repeat
        /// it; a day with nothing due gives no alert and is remembered too.</summary>
        private void TasksDayAlert()
        {
            DateTime today = DateTime.Today;
            string key = ClockTasks.DayKey(today);
            if (!Tasks.IsOpen || _options.TasksAlertDay == key) return;
            _options.TasksAlertDay = key;
            var alert = ClockTasks.DayAlert(Tasks.List.Tasks, today);
            if (alert == null) return;
            Center.Post(new Alert
            {
                Key = "tasks-day",
                Source = "Tasks",
                Title = alert.Value.Title,
                Message = alert.Value.Message,
                Colour = AlertColour.Blue
            });
        }

        private void StopClock()
        {
            StopTasks();
            ClockHub.ShowTimers = null;
            Timers.Changed -= SaveTimerState;
            SaveTimerState(null, EventArgs.Empty);
            _syncTimer?.Stop();
            _syncTimer = null;
            Microsoft.Win32.SystemEvents.TimeChanged -= OnTimeChanged;
            ClockHub.RecheckTimeSync = null;
            _recheckTimer?.Stop();
            _recheckTimer = null;
        }

        /// <summary>Saves the alarms (after a change in the panel or a once-alarm switching itself off).</summary>
        internal void SaveAlarms() => _options.Alarms = Timers.AlarmLines();

        /// <summary>Saves the timers and the stopwatch (2177A) whenever one starts, stops or changes.</summary>
        private void SaveTimerState(object sender, EventArgs e)
        {
            string[] lines = Timers.StateLines();
            if (!lines.SequenceEqual(_options.ClockTimerState ?? new string[0])) _options.ClockTimerState = lines;
        }

        private void PollClock()
        {
            TasksDayAlert();   // a string compare until the day changes
            foreach (ClockEnding ending in Timers.Poll())
            {
                ClockEnding e = ending;
                Center.Post(new Alert
                {
                    Key = e.Key,
                    Source = "Clock",
                    Title = e.Title,
                    Message = e.Message,
                    Colour = AlertColour.Blue,
                    // 2183A "Again" on a timer's alert, 2184A "Snooze 10 min" on an alarm's
                    ActionText = e.IsAlarm ? "Snooze 10 min" : "Again",
                    Act = e.IsAlarm ? (Action)(() => Timers.Snooze(e.Name)) : () => Timers.StartCountdown(e.Length, e.Name)
                });
                if (e.AlarmsChanged) SaveAlarms();
            }
        }

        // 12 Dec 2026, card 2833: an async void's error goes to nobody, so each of these three has its own guard
        private async void CheckTimeSync()
        {
            try { await CheckTimeSyncCore(); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Error($"Clock: the time-sync check failed: {ex}"); }
        }

        private async Task CheckTimeSyncCore()
        {
            if (!_options.TimeSyncCheck) return;
            string text = await Task.Run(ReadTimeStatus);
            TimeSyncStatus status = TimeSyncStatus.Parse(text);
            if (status == null || _instance != this) return;   // the time service did not answer: leave things as they are
            // 10 Dec 2026: "not synced" or "sync failed" is only a reason to measure; no answer from the server, no alert
            TimeSpan? measured = null;
            string server = null;
            if (status.Suspect) (measured, server) = await Task.Run(TimeCheck.Measure);
            if (_instance != this) return;
            string message = status.AlertMessage(measured, server);
            if (message == null)
            {
                Center.DismissKey("clock-timesync");   // 8 Dec 2026: the clock is right again, so its alert goes
                return;
            }
            Center.Post(new Alert
            {
                Key = "clock-timesync",
                Source = "Clock",
                Title = "The clock is wrong",
                Message = message,
                Colour = AlertColour.Yellow,
                ActionText = "Synchronise time",   // 10 Dec 2026: set it from the alert, not only from the clock's menu
                Act = SetTimeFromAlert
            });
        }

        /// <summary>The alert's "Synchronise time" button (the alert is gone by now). Done: the check runs again. Failed:
        /// an alert says why, with the button again.</summary>
        private async void SetTimeFromAlert()
        {
            try { await SetTimeFromAlertCore(); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Error($"Clock: setting the time from the alert failed: {ex}"); }
        }

        private async Task SetTimeFromAlertCore()
        {
            var result = await TimeCheck.SetTimeNowAsync();
            if (result == null || _instance != this) return;   // the administrator question was answered No
            if (result.Value.Ok)
            {
                RecheckTimeSyncSoon();
                return;
            }
            Center.Post(new Alert
            {
                Key = "clock-timesync",
                Source = "Clock",
                Title = "Could not set the clock",
                Message = result.Value.Message,
                Colour = AlertColour.Yellow,
                ActionText = "Synchronise time",
                Act = SetTimeFromAlert
            });
        }

        /// <summary>"Synchronise time" in the clock block's menu (1914A, 2631A; was the menu bar clock's): "w32tm /resync"
        /// with administrator rights (Windows asks). The answer is an alert; the time-sync check looks again.</summary>
        internal async void SetTimeNowFromMenu()
        {
            try { await SetTimeNowFromMenuCore(); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Error($"Clock: setting the time from the menu failed: {ex}"); }
        }

        private async Task SetTimeNowFromMenuCore()
        {
            var result = await TimeCheck.SetTimeNowAsync();
            if (result == null || _instance != this) return;   // the administrator question was answered No
            ClockHub.RecheckTimeSync?.Invoke();
            Center.Post(new Alert
            {
                Key = "clock-timesync",
                Source = "Clock",
                Title = result.Value.Ok ? "The clock is set" : "Could not set the clock",
                Message = result.Value.Message,
                Colour = result.Value.Ok ? AlertColour.Blue : AlertColour.Yellow,
                ActionText = result.Value.Ok ? null : "Synchronise time",
                Act = result.Value.Ok ? null : (Action)SetTimeFromAlert
            });
        }

        /// <summary>The calendar key (2640A, 10 Dec 2026): opens the panel with the block on the month view, unfolded;
        /// when it already shows just that, a second press closes the panel. True when the panel exists.</summary>
        public bool ToggleMonth()
        {
            if (_panel == null) return false;
            if (PanelShown && _panel.BlockViewName == nameof(StatusBlockView.Month) && !_panel.FoldedState.IsFolded)
            {
                ClosePanel();
                return true;
            }
            Open();
            _panel.SetBlockView(StatusBlockView.Month);
            return true;
        }

        // ---- the clock block's menu, card and folded line (10 Dec 2026, 2631A-2638A), for developer tools ----

        /// <summary>Developer tools ("/ctl clock"): menu (opens the clock's menu and lists it), card (opens the hover
        /// card and lists it), copy (the middle click), fold, unfold, month (the calendar key), or state.</summary>
        public object ClockBlockCommand(string action)
        {
            if (_panel == null) return null;
            string[] menu = null;
            System.Collections.Generic.IReadOnlyList<string> card = null;
            string copied = null;
            switch (action)
            {
                case "menu":
                    Open();
                    menu = _panel.ShowClockChoices(_panel.BlockHeadElement).Items.Cast<object>()
                        .Select(i => i is System.Windows.Controls.MenuItem m ? m.Header?.ToString() : "-").ToArray();
                    break;
                case "card":
                    Open();
                    _panel.OpenClockCard();
                    card = _panel.ClockCardText();
                    break;
                case "copy": copied = _panel.CopyFirstFormat(); break;
                case "month": ToggleMonth(); break;   // the calendar key
                case "close": _panel.CloseClockPopups(); break;   // the menu and the hover card a test opened
                case "fold": _panel.SetBlockFolded(true); break;
                case "unfold": _panel.SetBlockFolded(false); break;
                case "state": break;
                default: return null;
            }
            var folded = _panel.FoldedState;
            return new { panelShown = PanelShown, view = _panel.BlockViewName, folded = folded.IsFolded, line = folded.Line, drawnFace = folded.Drawn, workLine = folded.WorkLine, menu, card, copied };
        }

        private static string ReadTimeStatus()
        {
            try
            {
                var start = new ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "w32tm.exe"), "/query /status /verbose")
                {
                    UseShellExecute = false,
                    RedirectStandardOutput = true,
                    CreateNoWindow = true
                };
                using (Process p = Process.Start(start))
                {
                    if (p == null) return null;
                    Task<string> output = p.StandardOutput.ReadToEndAsync();
                    if (!p.WaitForExit(5000))
                    {
                        p.Kill(true);   // a hung w32tm kept its pipe open and the time check waited for it for good (card 3452)
                        return null;
                    }
                    return output.GetAwaiter().GetResult();
                }
            }
            catch (Exception ex)
            {
                ManagedShell.Common.Logging.ShellLogger.Warning("Action centre: time status failed: " + ex.Message);
                return null;
            }
        }
    }
}
