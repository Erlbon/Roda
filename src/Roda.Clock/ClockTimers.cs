using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Roda.Clock
{
    /// <summary>A named alarm (1911B, 1922A). Setting line "name|HH:mm|Mon,Tue|on"; no days = once (it switches itself
    /// off after ringing); the last field is "on" or "off".</summary>
    public sealed class ClockAlarm
    {
        public string Name { get; set; } = "";
        public TimeSpan Time { get; set; }
        public ISet<DayOfWeek> Days { get; } = new HashSet<DayOfWeek>();
        public bool On { get; set; } = true;
        public bool Once => Days.Count == 0;

        public static ClockAlarm Parse(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return null;
            string[] p = line.Split('|');
            if (p.Length < 2) return null;
            if (!TimeSpan.TryParseExact(p[1].Trim(), new[] { @"hh\:mm", @"h\:mm" }, CultureInfo.InvariantCulture, out TimeSpan t))
                return null;
            var a = new ClockAlarm { Name = p[0].Trim(), Time = t };
            if (p.Length > 2)
            {
                foreach (string part in p[2].Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries))
                    foreach (DayOfWeek day in Enum.GetValues(typeof(DayOfWeek)))
                        if (part.Trim().Length >= 2 && day.ToString().StartsWith(part.Trim(), StringComparison.OrdinalIgnoreCase))
                            a.Days.Add(day);
            }
            if (p.Length > 3) a.On = !p[3].Trim().Equals("off", StringComparison.OrdinalIgnoreCase);
            return a;
        }

        private static readonly DayOfWeek[] WeekOrder =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
            DayOfWeek.Saturday, DayOfWeek.Sunday
        };

        public string DaysText => Once ? "once" : string.Join(",", WeekOrder.Where(Days.Contains).Select(d => d.ToString().Substring(0, 3)));

        public override string ToString()
            => string.Join("|", Name.Replace("|", "/"), Time.ToString(@"hh\:mm", CultureInfo.InvariantCulture),
                Once ? "" : DaysText, On ? "on" : "off");

        /// <summary>True when the alarm rings at a moment in (after, upTo].</summary>
        public bool RingsBetween(DateTime after, DateTime upTo)
        {
            if (!On || upTo <= after) return false;
            for (DateTime day = after.Date; day <= upTo.Date; day = day.AddDays(1))
            {
                DateTime ring = day + Time;
                if (ring > after && ring <= upTo && (Once || Days.Contains(day.DayOfWeek))) return true;
            }
            return false;
        }
    }

    /// <summary>What ended at a poll: a countdown or an alarm.</summary>
    public sealed class ClockEnding
    {
        public bool IsAlarm { get; set; }
        public string Title { get; set; } = "";
        public string Message { get; set; } = "";
        /// <summary>For a once-alarm that switched itself off: save the alarms again.</summary>
        public bool AlarmsChanged { get; set; }
    }

    /// <summary>The countdown timer, the stopwatch and the alarms (1911B, 1921B, 1922A), shown in the action centre.
    /// Pure: the time comes from <see cref="Now"/>, so tests can drive it. Poll it from a UI timer.</summary>
    public sealed class ClockTimers
    {
        public ClockTimers(Func<DateTime> now = null)
        {
            Now = now ?? (() => DateTime.Now);
            _lastPoll = Now();
        }

        public Func<DateTime> Now { get; }

        // ---- countdown ----
        private DateTime? _countdownEnd;
        private TimeSpan _countdownLeftWhenPaused;
        public TimeSpan CountdownLength { get; private set; }
        public string CountdownName { get; private set; } = "";
        public bool CountdownRunning => _countdownEnd.HasValue;
        public bool CountdownPaused => !_countdownEnd.HasValue && _countdownLeftWhenPaused > TimeSpan.Zero;
        public bool CountdownActive => CountdownRunning || CountdownPaused;

        public TimeSpan CountdownLeft
        {
            get
            {
                if (_countdownEnd.HasValue)
                {
                    TimeSpan left = _countdownEnd.Value - Now();
                    return left > TimeSpan.Zero ? left : TimeSpan.Zero;
                }
                return _countdownLeftWhenPaused;
            }
        }

        public void StartCountdown(TimeSpan length, string name = "")
        {
            if (length <= TimeSpan.Zero) return;
            CountdownLength = length;
            CountdownName = name ?? "";
            _countdownEnd = Now() + length;
            _countdownLeftWhenPaused = TimeSpan.Zero;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void PauseCountdown()
        {
            if (!_countdownEnd.HasValue) return;
            _countdownLeftWhenPaused = CountdownLeft;
            _countdownEnd = null;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void ResumeCountdown()
        {
            if (!CountdownPaused) return;
            _countdownEnd = Now() + _countdownLeftWhenPaused;
            _countdownLeftWhenPaused = TimeSpan.Zero;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void CancelCountdown()
        {
            _countdownEnd = null;
            _countdownLeftWhenPaused = TimeSpan.Zero;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        // ---- stopwatch ----
        private DateTime? _stopwatchStarted;
        private TimeSpan _stopwatchBanked;
        private readonly List<TimeSpan> _laps = new List<TimeSpan>();
        public bool StopwatchRunning => _stopwatchStarted.HasValue;
        public bool StopwatchActive => StopwatchRunning || _stopwatchBanked > TimeSpan.Zero;
        public IReadOnlyList<TimeSpan> Laps => _laps;

        public TimeSpan StopwatchElapsed
            => _stopwatchBanked + (_stopwatchStarted.HasValue ? Now() - _stopwatchStarted.Value : TimeSpan.Zero);

        public void StartStopwatch()
        {
            if (_stopwatchStarted.HasValue) return;
            _stopwatchStarted = Now();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void PauseStopwatch()
        {
            if (!_stopwatchStarted.HasValue) return;
            _stopwatchBanked = StopwatchElapsed;
            _stopwatchStarted = null;
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Lap()
        {
            if (StopwatchActive) _laps.Add(StopwatchElapsed);
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void ResetStopwatch()
        {
            _stopwatchStarted = null;
            _stopwatchBanked = TimeSpan.Zero;
            _laps.Clear();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        // ---- alarms ----
        public List<ClockAlarm> Alarms { get; } = new List<ClockAlarm>();

        public void LoadAlarms(IEnumerable<string> lines)
        {
            Alarms.Clear();
            if (lines != null) Alarms.AddRange(lines.Select(ClockAlarm.Parse).Where(a => a != null));
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public string[] AlarmLines() => Alarms.Select(a => a.ToString()).ToArray();

        /// <summary>The bar's mark (1921B): a countdown or the stopwatch is running.</summary>
        public bool AnyRunning => CountdownRunning || StopwatchRunning;

        /// <summary>Raised when something starts, stops or changes (not every tick).</summary>
        public event EventHandler Changed;

        private DateTime _lastPoll;

        /// <summary>Returns what ended since the last poll: a countdown that reached zero, alarms that rang. A clock moved
        /// back (or forward more than a day) only resets the poll mark, so alarms never ring in a burst.</summary>
        public IReadOnlyList<ClockEnding> Poll()
        {
            DateTime now = Now();
            var ended = new List<ClockEnding>();

            if (_countdownEnd.HasValue && now >= _countdownEnd.Value)
            {
                string name = string.IsNullOrEmpty(CountdownName) ? "Timer" : CountdownName;
                ended.Add(new ClockEnding
                {
                    Title = $"{name} has ended",
                    Message = $"The {ClockRequests.DurationText(CountdownLength)} timer reached zero at {_countdownEnd.Value:HH:mm}."
                });
                _countdownEnd = null;
                _countdownLeftWhenPaused = TimeSpan.Zero;
                Changed?.Invoke(this, EventArgs.Empty);
            }

            if (now > _lastPoll && now - _lastPoll < TimeSpan.FromDays(1))
            {
                foreach (ClockAlarm a in Alarms)
                {
                    if (!a.RingsBetween(_lastPoll, now)) continue;
                    var e = new ClockEnding
                    {
                        IsAlarm = true,
                        Title = string.IsNullOrEmpty(a.Name) ? "Alarm" : a.Name,
                        Message = "Alarm at " + a.Time.ToString(@"hh\:mm", CultureInfo.InvariantCulture)
                                  + (a.Once ? "" : $" ({a.DaysText})")
                    };
                    if (a.Once)
                    {
                        a.On = false;
                        e.AlarmsChanged = true;
                    }
                    ended.Add(e);
                }
                if (ended.Any(x => x.AlarmsChanged)) Changed?.Invoke(this, EventArgs.Empty);
            }
            _lastPoll = now;
            return ended;
        }

        /// <summary>"12:04", "1:02:03", or with tenths for the stopwatch "12:04.5".</summary>
        public static string Show(TimeSpan t, bool tenths = false)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            string s = t.TotalHours >= 1
                ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
                : $"{t.Minutes}:{t.Seconds:00}";
            return tenths ? s + "." + (t.Milliseconds / 100) : s;
        }
    }
}
