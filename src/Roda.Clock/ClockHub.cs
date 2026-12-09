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

        /// <summary>The task list (2549B-2552B, 9 Dec 2026), shared by the status panel's block (where it is shown)
        /// and the search box ("task order printer ink fri"). The status panel opens the file while it runs.</summary>
        public static TaskStore Tasks { get; } = new TaskStore();

        /// <summary>Opens the status panel with its block on the task list; null while the panel is off.</summary>
        public static Action ShowTasks { get; set; }

        public static bool TasksAvailable => Tasks.IsOpen && ShowTasks != null;
    }
}
