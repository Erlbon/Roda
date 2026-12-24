using System;
using System.Collections.Generic;
using System.Linq;
using Ical.Net;
using Ical.Net.CalendarComponents;
using Ical.Net.DataTypes;

namespace Roda.Clock
{
    /// <summary>One event, or one occurrence of a repeating event: all-day (dates only) or dated (local times).</summary>
    public sealed class IcsEvent
    {
        public string Summary { get; set; } = "";
        public DateTime Start { get; set; }
        /// <summary>Exclusive end, as in the file; for an all-day event the day after the last day.</summary>
        public DateTime End { get; set; }
        public bool AllDay { get; set; }

        /// <summary>True when the event touches the given day.</summary>
        public bool IsOn(DateTime day)
        {
            DateTime d = day.Date, next = d.AddDays(1);
            if (AllDay) return d >= Start.Date && d < (End > Start ? End.Date : Start.Date.AddDays(1));
            DateTime end = End > Start ? End : Start;
            return Start < next && (end > d || Start >= d);
        }
    }

    /// <summary>One calendar in .ics text (1909B): a file's, or what an iCal address answered. Read only; nothing is ever
    /// written. Ical.Net reads it, so repeating events (RRULE, RDATE, EXDATE, a moved occurrence) and time zones follow
    /// RFC 5545. A year's events are worked out the first time a day of that year is asked for, then kept.</summary>
    public sealed class IcsCalendar
    {
        public static readonly IcsCalendar Empty = new IcsCalendar(null);

        /// <summary>A broken or hostile calendar (an event every second, for ever) must not give millions of entries.</summary>
        public const int MaxEventsPerYear = 20000;

        private readonly Calendar _calendar;
        private readonly Dictionary<int, List<IcsEvent>> _years = new Dictionary<int, List<IcsEvent>>();

        private IcsCalendar(Calendar calendar)
        {
            _calendar = calendar;
            // As before Ical.Net: an event without a start is left out, not the whole calendar.
            foreach (CalendarEvent undated in calendar?.Events.Where(e => e.DtStart == null).ToList() ?? new List<CalendarEvent>())
                calendar.Events.Remove(undated);
        }

        /// <summary>Text without a VCALENDAR gives an empty calendar; text Ical.Net cannot read throws.</summary>
        public static IcsCalendar Parse(string text) =>
            string.IsNullOrWhiteSpace(text) ? Empty : new IcsCalendar(Calendar.Load(text));

        /// <summary>An iCal address (https:// or webcal://, which is fetched as https://) as the address to fetch; null for
        /// anything else, such as a file. Plain http:// is refused: an iCal address is often a secret one.</summary>
        public static Uri AddressUri(string source)
        {
            if (!Uri.TryCreate(source?.Trim(), UriKind.Absolute, out Uri uri) || string.IsNullOrEmpty(uri.Host)) return null;
            if (uri.Scheme == Uri.UriSchemeHttps) return uri;
            if (uri.Scheme != "webcal") return null;
            return new UriBuilder(uri) { Scheme = Uri.UriSchemeHttps, Port = uri.IsDefaultPort ? -1 : uri.Port }.Uri;
        }

        /// <summary>Every event and occurrence that touches the year (and a day or two either side), local times.</summary>
        public List<IcsEvent> EventsIn(int year)
        {
            if (_calendar == null) return new List<IcsEvent>();
            // One at a time: the clock and the status panel may ask from two threads, and Ical.Net is not built for that.
            lock (_years)
            {
                if (!_years.TryGetValue(year, out List<IcsEvent> events))
                    _years[year] = events = Occurrences(year);
                return events;
            }
        }

        private List<IcsEvent> Occurrences(int year)
        {
            // Two days to spare at each end: Ical.Net weighs a zoned time against this floating one as if both were UTC.
            DateTime from = new DateTime(year, 1, 1).AddDays(-2), to = new DateTime(year + 1, 1, 1).AddDays(2);
            try
            {
                return _calendar.GetOccurrences<CalendarEvent>(new CalDateTime(from, null, true))
                    .TakeWhile(o => o.Period.StartTime.Value < to)
                    .Take(MaxEventsPerYear)
                    .Select(Entry)
                    .ToList();
            }
            catch (Exception)
            {
                // a rule or a zone Ical.Net cannot work out: one at a time, so only that event is left out, and never the month view
                return OneByOne(from, to);
            }
        }

        private List<IcsEvent> OneByOne(DateTime from, DateTime to)
        {
            var events = new List<IcsEvent>();
            foreach (CalendarEvent calendarEvent in _calendar.Events)
            {
                try
                {
                    events.AddRange(calendarEvent.GetOccurrences(new CalDateTime(from, null, true))
                        .TakeWhile(o => o.Period.StartTime.Value < to)
                        .Take(MaxEventsPerYear)
                        .Select(Entry)
                        .ToList());
                }
                catch (Exception)
                {
                }
            }
            return events.OrderBy(e => e.Start).Take(MaxEventsPerYear).ToList();
        }

        private static IcsEvent Entry(Occurrence o) => new IcsEvent
        {
            Summary = (((CalendarEvent)o.Source).Summary ?? "").Replace('\r', ' ').Replace('\n', ' ').Trim(),
            Start = Local(o.Period.StartTime),
            End = Local(o.Period.EffectiveEndTime ?? o.Period.StartTime),
            AllDay = !o.Period.StartTime.HasTime
        };

        // A date, or a time with no zone ("floating"), is the same everywhere; a zoned or UTC time is turned into local time.
        private static DateTime Local(CalDateTime t) =>
            !t.HasTime || t.IsFloating ? t.Value : DateTime.SpecifyKind(t.AsUtc.ToLocalTime(), DateTimeKind.Unspecified);
    }
}
