using Roda.Clock;
using System;
using System.Diagnostics;
using System.IO;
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
            ClockHub.ShowTimers = () =>
            {
                Open(manual: true);
                _panel?.BringTimersIntoView();
            };

            if (_options.TimeSyncCheck)
            {
                _syncTimer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(2) };
                _syncTimer.Tick += (s, e) =>
                {
                    _syncTimer.Interval = TimeSpan.FromHours(6);
                    CheckTimeSync();
                };
                _syncTimer.Start();
            }
        }

        private void StopClock()
        {
            ClockHub.ShowTimers = null;
            _syncTimer?.Stop();
            _syncTimer = null;
        }

        /// <summary>Saves the alarms (after a change in the panel or a once-alarm switching itself off).</summary>
        internal void SaveAlarms() => _options.Alarms = Timers.AlarmLines();

        private void PollClock()
        {
            foreach (ClockEnding ending in Timers.Poll())
            {
                Center.Post(new Alert
                {
                    Key = ending.IsAlarm ? "clock-alarm:" + ending.Title : "clock-timer",
                    Source = "Clock",
                    Title = ending.Title,
                    Message = ending.Message,
                    Colour = AlertColour.Blue
                });
                if (ending.AlarmsChanged) SaveAlarms();
            }
        }

        private async void CheckTimeSync()
        {
            string text = await Task.Run(ReadTimeStatus);
            string message = TimeSyncStatus.Parse(text)?.AlertMessage();
            if (message == null || _instance != this) return;
            Center.Post(new Alert
            {
                Key = "clock-timesync",
                Source = "Clock",
                Title = "The clock may be wrong",
                Message = message,
                Colour = AlertColour.Yellow
            });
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
                    string output = p.StandardOutput.ReadToEnd();
                    p.WaitForExit(5000);
                    return output;
                }
            }
            catch (Exception ex)
            {
                Debug.WriteLine("Action centre: time status failed: " + ex.Message);
                return null;
            }
        }
    }
}
