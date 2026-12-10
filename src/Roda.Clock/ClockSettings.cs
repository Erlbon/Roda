using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace Roda.Clock
{
    /// <summary>The faces and lines that have the Off / On the bar / In the box switch (1915B, 1918C). Calendar is the
    /// other calendar's date (1918C): on the bar it shows beside the clock, never instead of it.</summary>
    public enum ClockFace { Text, Round, Words, Beats, Binary, Hex, French, Calendar }

    /// <summary>The setting ClockFaces, "Text=Bar;Round=Off;Words=Box;...". One face at a time on the bar (Calendar is
    /// not a face and may join it); several in the box. Text is on the bar unless another face is.</summary>
    public sealed class ClockFaceModes
    {
        private readonly Dictionary<ClockFace, ClockPlace> _modes = new Dictionary<ClockFace, ClockPlace>();

        public static readonly ClockFace[] Faces =
            { ClockFace.Text, ClockFace.Round, ClockFace.Words, ClockFace.Beats, ClockFace.Binary, ClockFace.Hex, ClockFace.French };

        public static string NameOf(ClockFace f) => f switch
        {
            ClockFace.Text => "Time as text",
            ClockFace.Round => "Round face",
            ClockFace.Words => "Time in words",
            ClockFace.Beats => "Internet Time (.beats)",
            ClockFace.Binary => "Binary clock",
            ClockFace.Hex => "Hexadecimal time",
            ClockFace.French => "French decimal time",
            ClockFace.Calendar => "Other calendar's date",
            _ => f.ToString()
        };

        public static ClockFaceModes Parse(string text)
        {
            var m = new ClockFaceModes();
            if (!string.IsNullOrWhiteSpace(text))
            {
                foreach (string part in text.Split(';'))
                {
                    string[] kv = part.Split('=');
                    if (kv.Length == 2 && Enum.TryParse(kv[0].Trim(), true, out ClockFace f)
                        && Enum.TryParse(kv[1].Trim(), true, out ClockPlace p))
                        m.Set(f, p);
                }
            }
            return m;
        }

        /// <summary>The switch of a face; unset faces are Off, except Text, which is on the bar.</summary>
        public ClockPlace this[ClockFace f]
            => _modes.TryGetValue(f, out ClockPlace p) ? p : f == ClockFace.Text ? ClockPlace.Bar : ClockPlace.Off;

        /// <summary>Sets a switch. Putting a face on the bar takes the face that was there off the bar (to Off); taking a
        /// face off the bar gives the bar back to the text, if the text was off.</summary>
        public void Set(ClockFace f, ClockPlace place)
        {
            if (f == ClockFace.Calendar)
            {
                _modes[f] = place;
                return;
            }
            bool wasOnBar = this[f] == ClockPlace.Bar;
            if (place == ClockPlace.Bar)
                foreach (ClockFace other in Faces)
                    if (other != f && this[other] == ClockPlace.Bar) _modes[other] = ClockPlace.Off;
            _modes[f] = place;
            if (wasOnBar && place != ClockPlace.Bar && f != ClockFace.Text && this[ClockFace.Text] == ClockPlace.Off)
                _modes[ClockFace.Text] = ClockPlace.Bar;
        }

        /// <summary>The face on the bar: the one switched to Bar; the text when none is, so the bar is never blank.</summary>
        public ClockFace BarFace
        {
            get
            {
                foreach (ClockFace f in Faces)
                    if (this[f] == ClockPlace.Bar) return f;
                return ClockFace.Text;
            }
        }

        public IEnumerable<ClockFace> BoxFaces => Faces.Concat(new[] { ClockFace.Calendar }).Where(f => this[f] == ClockPlace.Box);

        public override string ToString()
            => string.Join(";", Faces.Concat(new[] { ClockFace.Calendar }).Select(f => $"{f}={this[f]}"));
    }

    /// <summary>A world clock (1910B): "name|Windows time zone id|bar".</summary>
    public sealed class WorldClock
    {
        public string Name { get; set; } = "";
        public string ZoneId { get; set; } = "";
        public bool OnBar { get; set; }

        public static WorldClock Parse(string line)
        {
            if (string.IsNullOrWhiteSpace(line)) return null;
            string[] p = line.Split('|');
            if (p.Length < 2 || string.IsNullOrWhiteSpace(p[1])) return null;
            return new WorldClock
            {
                Name = p[0].Trim(), ZoneId = p[1].Trim(),
                OnBar = p.Length > 2 && (p[2].Trim() == "1" || p[2].Trim().Equals("bar", StringComparison.OrdinalIgnoreCase))
            };
        }

        public override string ToString() => string.Join("|", Name.Replace("|", "/"), ZoneId, OnBar ? "1" : "0");

        /// <summary>The time there, or null when Windows does not know the zone.</summary>
        public DateTime? TimeAt(DateTime utc)
        {
            try
            {
                return TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), TimeZoneInfo.FindSystemTimeZoneById(ZoneId));
            }
            catch (Exception)
            {
                return null;
            }
        }

        /// <summary>"+1 h", "-6 h", "+5:30 h", "same time" against the local time.</summary>
        public static string Difference(DateTime there, DateTime local)
        {
            TimeSpan d = there - local;
            d = TimeSpan.FromMinutes(Math.Round(d.TotalMinutes));
            if (d == TimeSpan.Zero) return "same time";
            string sign = d < TimeSpan.Zero ? "-" : "+";
            d = d.Duration();
            return d.Minutes == 0 ? $"{sign}{(int)d.TotalHours} h" : $"{sign}{(int)d.TotalHours}:{d.Minutes:00} h";
        }
    }

    /// <summary>The working-day line (1913A): how far the working day has come, on working days only.</summary>
    public static class WorkingDay
    {
        /// <summary>Reads "08:00-16:00"; false when it is not a range with the end after the start.</summary>
        public static bool TryParseHours(string text, out TimeSpan start, out TimeSpan end)
        {
            start = end = default;
            if (string.IsNullOrWhiteSpace(text)) return false;
            string[] p = text.Split('-');
            return p.Length == 2
                   && TimeSpan.TryParseExact(p[0].Trim(), new[] { @"hh\:mm", @"h\:mm" }, CultureInfo.InvariantCulture, out start)
                   && TimeSpan.TryParseExact(p[1].Trim(), new[] { @"hh\:mm", @"h\:mm" }, CultureInfo.InvariantCulture, out end)
                   && end > start;
        }

        /// <summary>0..1 of today's working hours gone, or null on a free day or a public holiday (no line then).</summary>
        public static double? Progress(DateTime now, string hours, WorkingWeek week)
        {
            if (!TryParseHours(hours, out TimeSpan start, out TimeSpan end)) return null;
            if (week != null && !week.IsWorkingDay(now)) return null;
            double f = (now.TimeOfDay - start).TotalSeconds / (end - start).TotalSeconds;
            return Math.Max(0, Math.Min(1, f));
        }

        /// <summary>The line's tooltip: "2 h 10 min left of the working day", "Working day starts at 08:00", "done".</summary>
        public static string Describe(DateTime now, string hours, WorkingWeek week)
        {
            if (!TryParseHours(hours, out TimeSpan start, out TimeSpan end)) return "";
            if (week != null && !week.IsWorkingDay(now))
                return NorwayHolidays.NameOf(now) is string h ? $"{h}: no working day" : "Free day";
            if (now.TimeOfDay < start) return "The working day starts at " + start.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            if (now.TimeOfDay >= end) return "The working day is done";
            TimeSpan left = end - now.TimeOfDay;
            return (left.Hours > 0 ? $"{left.Hours} h {left.Minutes} min" : $"{left.Minutes} min") + " left of the working day";
        }
    }

    /// <summary>The time-sync check (1914A): reads "w32tm /query /status /verbose" text (English Windows) and decides
    /// whether to post an alert: the clock is more than a minute off. Windows never having synced, or a last sync that
    /// failed with the last good one more than a day old, only makes it measure (10 Dec 2026).</summary>
    public sealed class TimeSyncStatus
    {
        public string Source { get; set; }
        public int? LastSyncError { get; set; }
        public string LastSyncErrorText { get; set; }
        public TimeSpan? PhaseOffset { get; set; }
        public TimeSpan? SinceLastGoodSync { get; set; }

        public static TimeSyncStatus Parse(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            var s = new TimeSyncStatus();
            bool any = false;
            foreach (string raw in text.Replace("\r", "").Split('\n'))
            {
                int colon = raw.IndexOf(':');
                if (colon <= 0) continue;
                string key = raw.Substring(0, colon).Trim(), value = raw.Substring(colon + 1).Trim();
                switch (key)
                {
                    case "Source":
                        s.Source = value.TrimEnd(',');
                        any = true;
                        break;
                    case "Last Sync Error":
                    {
                        int sp = value.IndexOf(' ');
                        if (int.TryParse(sp > 0 ? value.Substring(0, sp) : value, NumberStyles.Integer, CultureInfo.InvariantCulture, out int code))
                            s.LastSyncError = code;
                        s.LastSyncErrorText = sp > 0 ? value.Substring(sp + 1).Trim('(', ')', ' ') : "";
                        any = true;
                        break;
                    }
                    case "Phase Offset":
                        if (Seconds(value) is double off) { s.PhaseOffset = TimeSpan.FromSeconds(off); any = true; }
                        break;
                    case "Time since Last Good Sync Time":
                        if (Seconds(value) is double since) { s.SinceLastGoodSync = TimeSpan.FromSeconds(since); any = true; }
                        break;
                }
            }
            return any ? s : null;
        }

        private static double? Seconds(string v)
        {
            v = v.Trim().TrimEnd('s');
            return double.TryParse(v, NumberStyles.Float, CultureInfo.InvariantCulture, out double d) ? d : (double?)null;
        }

        public bool NeverSynced
            => Source != null && (Source.StartsWith("Local CMOS Clock", StringComparison.OrdinalIgnoreCase)
                                  || Source.StartsWith("Free-running System Clock", StringComparison.OrdinalIgnoreCase));

        /// <summary>10 Dec 2026: Windows has not synced (since its time service last started) or its syncs have failed
        /// for more than a day. That alone does not mean the clock is wrong, only that it should be measured
        /// (<see cref="TimeCheck.Measure"/>).</summary>
        public bool Suspect
            => NeverSynced
               || (LastSyncError is int err && err != 0 && (SinceLastGoodSync == null || SinceLastGoodSync > TimeSpan.FromDays(1)));

        public static readonly TimeSpan Limit = TimeSpan.FromMinutes(1);

        /// <summary>The alert's message, or null when all is well. 10 Dec 2026: an alert only for an offset somebody
        /// measured: Windows' own phase offset, or <paramref name="measured"/> against <paramref name="server"/> when the
        /// status was <see cref="Suspect"/>. "Not synced" alone gave an alert on a clock that was 2 seconds off.</summary>
        public string AlertMessage(TimeSpan? measured = null, string server = null)
        {
            TimeSpan off;
            if (PhaseOffset is TimeSpan phase && phase.Duration() > Limit)
            {
                off = phase;
                server = TimeCheck.FirstServer(Source);   // Windows' phase offset is against its own source
            }
            else if (Suspect && measured is TimeSpan m && m.Duration() > Limit)
                off = m;
            else
                return null;

            // 10 Dec 2026 (A): hours and minutes, not 3720 seconds; and why Windows did not keep it right, each on a
            // line of its own (lines are translated one by one; a {0} hole is not, so each unit has its own sentence)
            string message = OffsetSentence(off, server ?? TimeCheck.DefaultServer);
            if (LastSyncError is int err && err != 0 && Suspect)
            {
                message += "\n" + "Windows' last time sync failed:";
                if (!string.IsNullOrWhiteSpace(LastSyncErrorText)) message += "\n" + LastSyncErrorText;
            }
            else if (NeverSynced)
                message += "\n" + "Windows' time service has not synced since it last started.";
            return message;
        }

        /// <summary>"The clock is 1 h 2 min off from the time server x.": min and s under an hour, h and min under a
        /// day, d and h from a day up.</summary>
        public static string OffsetSentence(TimeSpan off, string server)
        {
            // whole sentences, so each is a text of its own in texts.json
            TimeSpan d = off.Duration();
            if (d < TimeSpan.FromHours(1)) return $"The clock is {(int)d.TotalMinutes} min {d.Seconds} s off from the time server {server}.";
            if (d < TimeSpan.FromDays(1)) return $"The clock is {(int)d.TotalHours} h {d.Minutes} min off from the time server {server}.";
            return $"The clock is {(int)d.TotalDays} d {d.Hours} h off from the time server {server}.";
        }
    }
}
