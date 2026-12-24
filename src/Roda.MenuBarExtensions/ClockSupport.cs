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
    // files (1909B) and the copy formats (1912A).
    internal static class ClockSupport
    {
        // 10 Dec 2026: signed in and "ago" are Roda.Clock.ClockCard's now (the status panel's hover card uses them too)
        public static DateTime SignedIn => ClockCard.SignedIn;

        public static string Ago(TimeSpan t) => ClockCard.Ago(t);

        #region .ics files (1909B)

        private static readonly Dictionary<string, (DateTime Written, List<IcsEvent> Events)> _ics =
            new Dictionary<string, (DateTime, List<IcsEvent>)>(StringComparer.OrdinalIgnoreCase);

        /// <summary>The events of the files, read again when a file changes on disk, and the signed-in Google accounts'.
        /// A file that cannot be read gives none.</summary>
        public static List<IcsEvent> Events(IEnumerable<string> files)
        {
            var all = new List<IcsEvent>();
            foreach (string f in files ?? Enumerable.Empty<string>())
            {
                try
                {
                    DateTime written = File.GetLastWriteTimeUtc(f);
                    if (!_ics.TryGetValue(f, out var cached) || cached.Written != written)
                    {
                        cached = (written, File.Exists(f) ? IcsReader.Parse(File.ReadAllText(f)) : new List<IcsEvent>());
                        _ics[f] = cached;
                    }
                    all.AddRange(cached.Events);
                }
                catch (Exception)
                {
                    // unreadable or gone: nothing from this file
                }
            }
#if !RODAPE
            all.AddRange(GoogleCalendar.Events);
#endif
            return all;
        }

        public static IReadOnlyList<string> EventsOn(List<IcsEvent> events, DateTime day)
            => events.Where(e => e.IsOn(day))
                     .Select(e => e.AllDay ? e.Summary : e.Start.ToString("HH:mm", CultureInfo.InvariantCulture) + " " + e.Summary)
                     .ToList();

        #endregion

        // 10 Dec 2026: the copy formats are Roda.Clock.ClockCard's now (the status panel's clock block uses them too)
        public static IReadOnlyList<(string Label, string Text)> CopyFormats(DateTime now) => ClockCard.CopyFormats(now);
    }
}
