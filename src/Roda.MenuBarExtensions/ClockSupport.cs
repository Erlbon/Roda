using Roda.Clock;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;

namespace Roda.MenuBarExtensions
{
    // Roda addition (6 Dec 2026): what the clock reads besides the time: when this session signed in (1908A), the .ics
    // files and (24 Dec 2026) iCal addresses (1909B), and the copy formats (1912A).
    internal static class ClockSupport
    {
        // 10 Dec 2026: signed in and "ago" are Roda.Clock.ClockCard's now (the status panel's hover card uses them too)
        public static DateTime SignedIn => ClockCard.SignedIn;

        public static string Ago(TimeSpan t) => ClockCard.Ago(t);

        #region Calendar files and iCal addresses (1909B)

        private static readonly Dictionary<string, (DateTime Written, IcsCalendar Calendar)> _ics =
            new Dictionary<string, (DateTime, IcsCalendar)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>What is on a day, from the calendar files (read again when a file changes on disk), the iCal addresses
        /// (as last read) and the signed-in Google accounts. A file that cannot be read gives nothing.</summary>
        public static Func<DateTime, IReadOnlyList<string>> EventsOn(IEnumerable<string> sources)
        {
            var calendars = new List<IcsCalendar>();
            foreach (string f in sources ?? Enumerable.Empty<string>())
            {
                if (IcsCalendar.AddressUri(f) != null || Roda.Common.Ego.CalendarAddressStore.IsEntry(f))
                {
#if !RODAPE
                    calendars.Add(OnlineCalendars.Address(f));
#endif
                    continue;
                }
                try
                {
                    DateTime written = File.GetLastWriteTimeUtc(f);
                    if (!_ics.TryGetValue(f, out var cached) || cached.Written != written)
                    {
                        cached = (written, File.Exists(f) ? IcsCalendar.Parse(File.ReadAllText(f)) : IcsCalendar.Empty);
                        _ics[f] = cached;
                    }
                    calendars.Add(cached.Calendar);
                }
                catch (Exception)
                {
                    // unreadable or gone: nothing from this file
                }
            }
#if !RODAPE
            List<IcsEvent> google = OnlineCalendars.GoogleEvents;
#else
            var google = new List<IcsEvent>();
#endif
            return day => calendars.SelectMany(c => c.EventsIn(day.Year)).Concat(google)
                .Where(e => e.IsOn(day))
                .Select(e => e.AllDay ? e.Summary : e.Start.ToString("HH:mm", CultureInfo.InvariantCulture) + " " + e.Summary)
                .ToList();
        }

        #endregion

        // 10 Dec 2026: the copy formats are Roda.Clock.ClockCard's now (the status panel's clock block uses them too)
        public static IReadOnlyList<(string Label, string Text)> CopyFormats(DateTime now) => ClockCard.CopyFormats(now);
    }
}
