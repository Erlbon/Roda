using System;

namespace Roda.ActionCentre
{
    /// <summary>What the action centre remembers between runs (Roda's settings file, through an adapter).</summary>
    public interface IActionCentreOptions
    {
        /// <summary>The pin: the panel stays open.</summary>
        bool Pinned { get; set; }

        /// <summary>The manual do-not-disturb switch.</summary>
        bool DoNotDisturb { get; set; }

        /// <summary>Where the five movable objects sit, as saved text (see <see cref="Roda.ActionCentre.Placements"/>). Empty = all in the panel.</summary>
        string Placements { get; set; }

        /// <summary>Raised when <see cref="Placements"/> changed from somewhere else (the settings page).</summary>
        event EventHandler PlacementsChanged;

        /// <summary>The named alarms (1922A), "name|HH:mm|Mon,Tue|on" lines (see Roda.Clock.ClockAlarm).</summary>
        string[] Alarms { get => new string[0]; set { } }

        /// <summary>Running and paused timers and the stopwatch (2177A), see Roda.Clock.ClockTimers.StateLines.</summary>
        string[] ClockTimerState { get => new string[0]; set { } }

        /// <summary>The three timer presets (2182B), "25" or "4 Tea".</summary>
        string[] TimerPresets => new[] { "5", "10", "25" };
        string[] EggTimes => new[] { "6", "8", "10" };

        /// <summary>The time-sync check (1914A): ask Windows' time service now and then, alert when it failed.</summary>
        bool TimeSyncCheck => false;

        /// <summary>What the block with the big clock and the month view shows (2547A): "Month" or "Clock", as
        /// Roda.Clock.StatusBlockView; saved whenever the corner signs flip it.</summary>
        string StatusBlockView { get => ""; set { } }

        /// <summary>The block folded to one line, like a taskbar's clock (10 Dec 2026); saved whenever its fold sign
        /// flips it.</summary>
        bool StatusBlockFolded { get => false; set { } }

        /// <summary>The folded line's format, set with the menu bar clock's ticks; empty = StatusClock.FoldedDefault.</summary>
        string StatusBlockFoldedFormat => "";

        /// <summary>The big clock's look (2548C), as Roda.Clock.BigClockLook; set in Settings, Clock.</summary>
        string BigClockLook => "";

        /// <summary>The big clock's face (2554A-2557A): "Plain", "Dress" or "Commander".</summary>
        string ClockFace { get => ""; set { } }

        /// <summary>The 24-hour dial tick: every face, 24 at the top.</summary>
        bool ClockDial24 { get => false; set { } }

        /// <summary>The Commander's dial colour (2556C): "Black", "Green", "Blue" or "Cream".</summary>
        string CommanderDial { get => ""; set { } }

        /// <summary>The Dress face's dial ("Silver", "Dark") and the Plain face's ("Light", "Dark").</summary>
        string DressDial { get => ""; set { } }

        string PlainDial { get => ""; set { } }

        /// <summary>The Skeleton face's dial: "Steel" or "Gold".</summary>
        string SkeletonDial { get => ""; set { } }

        /// <summary>The free weekdays, for the month view (the same as the clock's menu uses).</summary>
        Roda.Clock.WorkingWeek WorkingWeek => new Roda.Clock.WorkingWeek();

        /// <summary>The .ics files' events as they are now: a function from a day to what is on it (1909B).</summary>
        Func<DateTime, System.Collections.Generic.IReadOnlyList<string>> CalendarEvents() => day => new string[0];

        /// <summary>The tasks file in use (2550A): the one set in Settings, Clock, else tasks.md in Roda's settings
        /// folder. Empty = no task list.</summary>
        string TasksFile => "";

        /// <summary>Raised when Settings, Clock points the task list at another file.</summary>
        event EventHandler TasksFileChanged { add { } remove { } }

        /// <summary>The day ("2026-12-09") the tasks' one alert of the day was last given (2552B), so a restart the
        /// same day does not repeat it.</summary>
        string TasksAlertDay { get => ""; set { } }
    }
}
