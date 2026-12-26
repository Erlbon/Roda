// Roda addition (26 Dec 2026, card 2698A). Licensed under the Apache License 2.0.
using System;
using System.Windows.Threading;

namespace Roda.Common
{
    /// <summary>One timer for what Roda does once a second on its window thread. Each part had a timer of its own, and every one of
    /// them woke an idle Roda by itself.</summary>
    public static class EverySecond
    {
        [ThreadStatic] private static DispatcherTimer _timer;
        [ThreadStatic] private static EventHandler _jobs;

        public static void Start(EventHandler job)
        {
            if (_timer == null)
            {
                _timer = new DispatcherTimer(DispatcherPriority.Background) { Interval = TimeSpan.FromSeconds(1) };
                _timer.Tick += (s, e) => _jobs(s, e);
            }
            _jobs += job;
            _timer.Start();
        }

        /// <summary>On the thread that started it.</summary>
        public static void Stop(EventHandler job)
        {
            _jobs -= job;
            if (_jobs == null) _timer?.Stop();
        }
    }
}
