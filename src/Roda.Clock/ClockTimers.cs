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

    /// <summary>One countdown timer (2175A: there can be several). Times are UTC, so summer time does not move them.</summary>
    public sealed class ClockCountdown
    {
        internal ClockCountdown() { }

        public Guid Id { get; } = Guid.NewGuid();
        public string Name { get; internal set; } = "";
        public TimeSpan Length { get; internal set; }
        /// <summary>A snoozed alarm (2184A) counting down to its return.</summary>
        public bool IsSnooze { get; internal set; }
        internal DateTime? EndUtc;
        internal TimeSpan LeftWhenPaused;

        public bool Running => EndUtc.HasValue;
        public bool Paused => !EndUtc.HasValue;

        /// <summary>"Tea", or "5 min timer" for one without a name.</summary>
        public string Title => !string.IsNullOrEmpty(Name) ? Name : ClockRequests.DurationText(Length) + " timer";
    }

    /// <summary>A stopwatch lap (2174A): its number, how long it took, and the total when it was taken.</summary>
    public sealed class ClockLap
    {
        public int Number { get; set; }
        public TimeSpan LapTime { get; set; }
        public TimeSpan Total { get; set; }
    }

    /// <summary>What ended at a poll: a countdown or an alarm.</summary>
    public sealed class ClockEnding
    {
        public bool IsAlarm { get; set; }
        public string Title { get; set; } = "";
        public string Message { get; set; } = "";
        /// <summary>For a once-alarm that switched itself off: save the alarms again.</summary>
        public bool AlarmsChanged { get; set; }
        /// <summary>The countdown's name and length, for "Again" (2183A); the alarm's name, for "Snooze" (2184A).</summary>
        public string Name { get; set; } = "";
        public TimeSpan Length { get; set; }
        /// <summary>A key of its own, so two timers' alerts do not replace each other.</summary>
        public string Key { get; set; } = "";
    }

    /// <summary>The countdown timers, the stopwatch and the alarms (1911B, 1921B, 1922A, 2170-2184), shown in the action
    /// centre. Pure: the time comes from <see cref="Now"/> (local, for alarms) and <see cref="UtcNow"/> (for timers and
    /// the stopwatch, so a change to or from summer time does not move them), so tests can drive it. Poll it from a UI
    /// timer.</summary>
    public sealed class ClockTimers
    {
        public static readonly TimeSpan SnoozeLength = TimeSpan.FromMinutes(10);

        /// <param name="now">Local time (alarms). Defaults to DateTime.Now.</param>
        /// <param name="utcNow">UTC time (timers, stopwatch). Defaults to DateTime.UtcNow, or to <paramref name="now"/>
        /// when only that is given (tests).</param>
        public ClockTimers(Func<DateTime> now = null, Func<DateTime> utcNow = null)
        {
            Now = now ?? (() => DateTime.Now);
            UtcNow = utcNow ?? (now ?? (() => DateTime.UtcNow));
            _lastPoll = Now();
            _loadedUtc = UtcNow();
        }

        public Func<DateTime> Now { get; }
        public Func<DateTime> UtcNow { get; }

        /// <summary>Raised when something starts, stops or changes (not every tick).</summary>
        public event EventHandler Changed;

        private void OnChanged() => Changed?.Invoke(this, EventArgs.Empty);

        // ---- countdowns (2175A) ----
        private readonly List<ClockCountdown> _countdowns = new List<ClockCountdown>();

        /// <summary>The timers, the soonest to end first.</summary>
        public IReadOnlyList<ClockCountdown> Countdowns => _countdowns.OrderBy(Left).ToList();

        public TimeSpan Left(ClockCountdown c)
        {
            if (c.EndUtc.HasValue)
            {
                TimeSpan left = c.EndUtc.Value - UtcNow();
                return left > TimeSpan.Zero ? left : TimeSpan.Zero;
            }
            return c.LeftWhenPaused;
        }

        /// <summary>How much of the timer is left, 1 at the start and 0 at the end (2173A's line).</summary>
        public double FractionLeft(ClockCountdown c)
            => c.Length > TimeSpan.Zero ? Math.Max(0, Math.Min(1, Left(c).TotalMilliseconds / c.Length.TotalMilliseconds)) : 0;

        /// <summary>The local time a running timer ends.</summary>
        public DateTime EndsAt(ClockCountdown c) => Now() + Left(c);

        public ClockCountdown StartCountdown(TimeSpan length, string name = "") => Start(length, name, false);

        /// <summary>2184A: the alarm's alert comes back after <see cref="SnoozeLength"/>.</summary>
        public ClockCountdown Snooze(string alarmName) => Start(SnoozeLength, alarmName, true);

        private ClockCountdown Start(TimeSpan length, string name, bool snooze)
        {
            if (length <= TimeSpan.Zero) return null;
            var c = new ClockCountdown { Name = (name ?? "").Trim(), Length = length, IsSnooze = snooze, EndUtc = UtcNow() + length };
            _countdowns.Add(c);
            OnChanged();
            return c;
        }

        public void Pause(ClockCountdown c)
        {
            if (c == null || !c.EndUtc.HasValue || !_countdowns.Contains(c)) return;
            c.LeftWhenPaused = Left(c);
            c.EndUtc = null;
            OnChanged();
        }

        public void Resume(ClockCountdown c)
        {
            if (c == null || c.EndUtc.HasValue || !_countdowns.Contains(c)) return;
            c.EndUtc = UtcNow() + c.LeftWhenPaused;
            c.LeftWhenPaused = TimeSpan.Zero;
            OnChanged();
        }

        public void Cancel(ClockCountdown c)
        {
            if (c != null && _countdowns.Remove(c)) OnChanged();
        }

        // ---- stopwatch (2176 Keep as is: one) ----
        private DateTime? _stopwatchStartedUtc;
        private TimeSpan _stopwatchBanked;
        private readonly List<TimeSpan> _lapTotals = new List<TimeSpan>();
        public bool StopwatchRunning => _stopwatchStartedUtc.HasValue;
        public bool StopwatchActive => StopwatchRunning || _stopwatchBanked > TimeSpan.Zero;
        public bool StopwatchPaused => !StopwatchRunning && _stopwatchBanked > TimeSpan.Zero;

        public TimeSpan StopwatchElapsed
        {
            get
            {
                TimeSpan t = _stopwatchBanked + (_stopwatchStartedUtc.HasValue ? UtcNow() - _stopwatchStartedUtc.Value : TimeSpan.Zero);
                return t > TimeSpan.Zero ? t : TimeSpan.Zero;
            }
        }

        /// <summary>The laps taken, first lap first.</summary>
        public IReadOnlyList<ClockLap> Laps
        {
            get
            {
                var laps = new List<ClockLap>();
                TimeSpan before = TimeSpan.Zero;
                for (int i = 0; i < _lapTotals.Count; i++)
                {
                    laps.Add(new ClockLap { Number = i + 1, LapTime = _lapTotals[i] - before, Total = _lapTotals[i] });
                    before = _lapTotals[i];
                }
                return laps;
            }
        }

        /// <summary>The lap running now (after the last one taken).</summary>
        public ClockLap CurrentLap
        {
            get
            {
                TimeSpan total = StopwatchElapsed;
                TimeSpan last = _lapTotals.Count > 0 ? _lapTotals[_lapTotals.Count - 1] : TimeSpan.Zero;
                return new ClockLap { Number = _lapTotals.Count + 1, LapTime = total - last, Total = total };
            }
        }

        /// <summary>The fastest and slowest lap's numbers, from three laps on (2174A); 0 when not marked.</summary>
        public (int fastest, int slowest) MarkedLaps()
        {
            IReadOnlyList<ClockLap> laps = Laps;
            if (laps.Count < 3) return (0, 0);
            ClockLap fast = laps.OrderBy(l => l.LapTime).First(), slow = laps.OrderByDescending(l => l.LapTime).First();
            return fast.LapTime == slow.LapTime ? (0, 0) : (fast.Number, slow.Number);
        }

        public void StartStopwatch()
        {
            if (_stopwatchStartedUtc.HasValue) return;
            _stopwatchStartedUtc = UtcNow();
            OnChanged();
        }

        public void PauseStopwatch()
        {
            if (!_stopwatchStartedUtc.HasValue) return;
            _stopwatchBanked = StopwatchElapsed;
            _stopwatchStartedUtc = null;
            OnChanged();
        }

        /// <summary>Takes a lap; only while the stopwatch runs (a paused one would repeat the last lap).</summary>
        public void Lap()
        {
            if (!StopwatchRunning) return;
            _lapTotals.Add(StopwatchElapsed);
            OnChanged();
        }

        public void ResetStopwatch()
        {
            _stopwatchStartedUtc = null;
            _stopwatchBanked = TimeSpan.Zero;
            _lapTotals.Clear();
            OnChanged();
        }

        /// <summary>2178A "Copy laps": a header and one line per lap, tab-separated (pastes into Excel as columns),
        /// with the lap running now as the last line.</summary>
        public string LapsText()
        {
            var lines = new List<string> { "Lap\tLap time\tTotal" };
            foreach (ClockLap l in Laps.Concat(new[] { CurrentLap }))
                lines.Add($"{l.Number}\t{Show(l.LapTime, tenths: true)}\t{Show(l.Total, tenths: true)}");
            return string.Join(Environment.NewLine, lines);
        }

        // ---- alarms ----
        public List<ClockAlarm> Alarms { get; } = new List<ClockAlarm>();

        public void LoadAlarms(IEnumerable<string> lines)
        {
            Alarms.Clear();
            if (lines != null) Alarms.AddRange(lines.Select(ClockAlarm.Parse).Where(a => a != null));
            OnChanged();
        }

        public string[] AlarmLines() => Alarms.Select(a => a.ToString()).ToArray();

        /// <summary>Tells the panel the alarm list changed (added, edited, removed, ticked).</summary>
        public void AlarmsEdited() => OnChanged();

        /// <summary>The bar's mark (1921B): a timer or the stopwatch is running.</summary>
        public bool AnyRunning => _countdowns.Any(c => c.Running) || StopwatchRunning;

        /// <summary>The bar's hollow mark (2179A): something is paused.</summary>
        public bool AnyPaused => _countdowns.Any(c => c.Paused) || StopwatchPaused;

        public bool AnyActive => _countdowns.Count > 0 || StopwatchActive;

        // ---- saved state (2177A) ----
        private DateTime _loadedUtc;

        /// <summary>The timers and the stopwatch as lines for the settings file:
        /// "timer|name|length ticks|end UTC ticks (empty while paused)|left ticks|snooze 0/1" and
        /// "stopwatch|started UTC ticks (empty while paused)|banked ticks|lap total ticks,..." .</summary>
        public string[] StateLines()
        {
            var lines = new List<string>();
            foreach (ClockCountdown c in _countdowns)
                lines.Add(string.Join("|", "timer", c.Name.Replace("|", "/"), c.Length.Ticks.ToString(CultureInfo.InvariantCulture),
                    c.EndUtc.HasValue ? c.EndUtc.Value.Ticks.ToString(CultureInfo.InvariantCulture) : "",
                    c.LeftWhenPaused.Ticks.ToString(CultureInfo.InvariantCulture), c.IsSnooze ? "1" : "0"));
            if (StopwatchActive)
                lines.Add(string.Join("|", "stopwatch",
                    _stopwatchStartedUtc.HasValue ? _stopwatchStartedUtc.Value.Ticks.ToString(CultureInfo.InvariantCulture) : "",
                    _stopwatchBanked.Ticks.ToString(CultureInfo.InvariantCulture),
                    string.Join(",", _lapTotals.Select(t => t.Ticks.ToString(CultureInfo.InvariantCulture)))));
            return lines.ToArray();
        }

        // a damaged tick count must be skipped like any bad line: new DateTime throws for one outside its range (card 3456)
        private static bool TryUtcTicks(string text, out DateTime time)
        {
            time = default;
            if (!long.TryParse(text, out long ticks) || ticks < 0 || ticks > DateTime.MaxValue.Ticks) return false;
            time = new DateTime(ticks, DateTimeKind.Utc);
            return true;
        }

        /// <summary>Reads <see cref="StateLines"/> back at start. A timer that ended while Roda was not running gives
        /// its alert at the next poll, saying so.</summary>
        public void LoadState(IEnumerable<string> lines)
        {
            _countdowns.Clear();
            _stopwatchStartedUtc = null;
            _stopwatchBanked = TimeSpan.Zero;
            _lapTotals.Clear();
            _loadedUtc = UtcNow();
            foreach (string line in lines ?? Enumerable.Empty<string>())
            {
                string[] p = (line ?? "").Split('|');
                if (p.Length >= 6 && p[0] == "timer" && long.TryParse(p[2], out long len) && len > 0)
                {
                    var c = new ClockCountdown { Name = p[1], Length = TimeSpan.FromTicks(len), IsSnooze = p[5] == "1" };
                    if (TryUtcTicks(p[3], out DateTime end)) c.EndUtc = end;
                    else if (long.TryParse(p[4], out long left) && left > 0) c.LeftWhenPaused = TimeSpan.FromTicks(left);
                    else continue;
                    _countdowns.Add(c);
                }
                else if (p.Length >= 4 && p[0] == "stopwatch")
                {
                    if (TryUtcTicks(p[1], out DateTime started)) _stopwatchStartedUtc = started;
                    if (long.TryParse(p[2], out long banked)) _stopwatchBanked = TimeSpan.FromTicks(banked);
                    foreach (string lap in p[3].Split(new[] { ',' }, StringSplitOptions.RemoveEmptyEntries))
                        if (long.TryParse(lap, out long t)) _lapTotals.Add(TimeSpan.FromTicks(t));
                }
            }
            OnChanged();
        }

        private DateTime _lastPoll;

        /// <summary>Returns what ended since the last poll: timers that reached zero, alarms that rang. A clock moved
        /// back (or forward more than a day) only resets the poll mark, so alarms never ring in a burst.</summary>
        public IReadOnlyList<ClockEnding> Poll()
        {
            DateTime now = Now(), utc = UtcNow();
            var ended = new List<ClockEnding>();

            foreach (ClockCountdown c in _countdowns.Where(c => c.EndUtc.HasValue && utc >= c.EndUtc.Value).ToList())
            {
                DateTime endLocal = now - (utc - c.EndUtc.Value);
                bool whileOff = c.EndUtc.Value < _loadedUtc;
                string off = whileOff ? ", while Roda was not running" : "";
                ended.Add(c.IsSnooze
                    ? new ClockEnding
                    {
                        IsAlarm = true, Name = c.Name, Key = "clock-alarm:" + c.Name,
                        Title = string.IsNullOrEmpty(c.Name) ? "Alarm" : c.Name,
                        Message = $"Snoozed alarm, back at {endLocal:HH:mm}{off}."
                    }
                    : new ClockEnding
                    {
                        Name = c.Name, Length = c.Length, Key = "clock-timer:" + c.Id,
                        Title = $"{c.Title} has ended",
                        Message = whileOff
                            ? $"The {ClockRequests.DurationText(c.Length)} timer ended at {endLocal:HH:mm}{off}."
                            : $"The {ClockRequests.DurationText(c.Length)} timer reached zero at {endLocal:HH:mm}."
                    });
                _countdowns.Remove(c);
            }
            if (ended.Count > 0) OnChanged();

            if (now > _lastPoll && now - _lastPoll < TimeSpan.FromDays(1))
            {
                bool alarmsChanged = false;
                foreach (ClockAlarm a in Alarms)
                {
                    if (!a.RingsBetween(_lastPoll, now)) continue;
                    string title = string.IsNullOrEmpty(a.Name) ? "Alarm" : a.Name;
                    var e = new ClockEnding
                    {
                        IsAlarm = true, Name = a.Name, Title = title, Key = "clock-alarm:" + title,
                        Message = "Alarm at " + a.Time.ToString(@"hh\:mm", CultureInfo.InvariantCulture)
                                  + (a.Once ? "" : $" ({a.DaysText})")
                    };
                    if (a.Once)
                    {
                        a.On = false;
                        e.AlarmsChanged = true;
                        alarmsChanged = true;
                    }
                    ended.Add(e);
                }
                if (alarmsChanged) OnChanged();
            }
            _lastPoll = now;
            return ended;
        }

        /// <summary>"12:04", "1:02:03", or with tenths for the stopwatch "12:04.5".</summary>
        public static string Show(TimeSpan t, bool tenths = false)
        {
            if (t < TimeSpan.Zero) t = TimeSpan.Zero;
            if (!tenths && t.Ticks % TimeSpan.TicksPerSecond != 0) t = TimeSpan.FromSeconds(Math.Ceiling(t.TotalSeconds)); // a timer shows 0:01 until it ends
            string s = t.TotalHours >= 1
                ? $"{(int)t.TotalHours}:{t.Minutes:00}:{t.Seconds:00}"
                : $"{t.Minutes}:{t.Seconds:00}";
            return tenths ? s + "." + (t.Milliseconds / 100) : s;
        }
    }
}

