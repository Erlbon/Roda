using System;

namespace Roda.Clock
{
    /// <summary>The one countdown timer, stopwatch and alarm list shared by the action centre (where they are shown and
    /// polled, 1921B, 1922A), the clock on the bar (the small mark while one runs) and the search box ("timer 25").
    /// The action centre sets <see cref="ShowTimers"/> while it runs; without it there is nowhere to show them.</summary>
    public static class ClockHub
    {
        public static ClockTimers Timers { get; } = new ClockTimers();

        /// <summary>Opens the action centre at its Timers row; null while the action centre is off.</summary>
        public static Action ShowTimers { get; set; }

        public static bool TimersAvailable => ShowTimers != null;

        /// <summary>8 Dec 2026: asks the action centre to look at the time service again soon (after "Set the time now"),
        /// so "The clock may be wrong" goes away by itself; null while the action centre or its time check is off.</summary>
        public static Action RecheckTimeSync { get; set; }
    }
}
