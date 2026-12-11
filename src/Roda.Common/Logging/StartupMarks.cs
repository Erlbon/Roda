// Roda addition (8 Dec 2026, open item 1 fix 2: Roda's own start time)
// The fine laps behind the "Roda started in" line. Program.Main starts the clock (through StartupTimer); each start-up
// step calls Mark("name") when it ends, from any assembly. RodaApplication writes them as one "Roda start-up detail"
// line, and a last "ready" line when the UI thread first goes idle (the queued start-up work has run by then).
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;

namespace Roda.Common.Logging
{
    public static class StartupMarks
    {
        private static readonly Stopwatch _watch = new Stopwatch();
        private static readonly object _lock = new object();
        private static readonly List<KeyValuePair<string, long>> _marks = new List<KeyValuePair<string, long>>();
        private static long _lastMark;
        private static bool _closed;
        private static volatile string _last;

        /// <summary>The step that ended last, or null (the start screen's wheel reads it, on its own thread).</summary>
        public static string Last => _last;

        /// <summary>Milliseconds since Main started.</summary>
        public static long ElapsedMs => _watch.ElapsedMilliseconds;

        public static void Start()
        {
            lock (_lock)
            {
                _marks.Clear();
                _lastMark = 0;
                _last = null;
                _closed = false;
                _watch.Restart();
            }
        }

        /// <summary>Ends the step called <paramref name="name"/>: records the milliseconds since the previous mark.
        /// Does nothing once the detail line has been written.</summary>
        public static void Mark(string name)
        {
            lock (_lock)
            {
                if (_closed || !_watch.IsRunning) return;
                long now = _watch.ElapsedMilliseconds;
                _marks.Add(new KeyValuePair<string, long>(name, now - _lastMark));
                _lastMark = now;
                _last = name;
            }
        }

        /// <summary>"name N, name N, ..." for the marks so far; closes the list, so later marks are not kept.</summary>
        public static string TakeDetail()
        {
            lock (_lock)
            {
                _closed = true;
                var text = new StringBuilder();
                foreach (var mark in _marks)
                {
                    if (text.Length > 0) text.Append(", ");
                    text.Append(mark.Key).Append(' ').Append(mark.Value);
                }
                return text.ToString();
            }
        }
    }
}
