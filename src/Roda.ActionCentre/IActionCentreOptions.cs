using System;

namespace Roda.ActionCentre
{
    /// <summary>What the action centre remembers between runs (Roda's settings file, through an adapter).</summary>
    public interface IActionCentreOptions
    {
        /// <summary>The pin: the panel stays open.</summary>
        bool Pinned { get; set; }

        /// <summary>The pin, put in while the panel was closed: the pointer at the edge does not open it. Never on together
        /// with <see cref="Pinned"/>.</summary>
        bool PinnedClosed { get; set; }

        /// <summary>The manual do-not-disturb switch.</summary>
        bool DoNotDisturb { get; set; }

        /// <summary>Full Alert (16 Dec 2026): a new alert toasts. Off = Quiet Alert, which is how Roda behaved before.</summary>
        bool FullAlert { get => false; set { } }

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

        // ---- Windows' notifications in the panel (16 Dec 2026, 3270A-3277B) ----

        /// <summary>The panel shows Windows' own notifications too (1764). The setting is on by default; this default, for a host with no settings, is off.</summary>
        bool MirrorWindowsToasts => false;

        /// <summary>3273A: apps (names or ids, separated by commas or line breaks) left out of the panel.</summary>
        string ToastLeaveOut => "";

        /// <summary>3272B: apps whose toasts count as urgent.</summary>
        string ToastUrgentApps => "";

        /// <summary>3271C (experimental): Roda switches Windows' own banner off for the apps it mirrors.</summary>
        bool ToastHideBanners => false;

        /// <summary>3277B: the "Windows has not allowed it" alert has been given once.</summary>
        bool ToastRefusedTold { get => true; set { } }

        /// <summary>The time-sync check (1914A): ask Windows' time service now and then, alert when it failed.</summary>
        bool TimeSyncCheck => false;

        /// <summary>What the block with the big clock and the month view shows (2547A): "Month" or "Clock", as
        /// Roda.Clock.StatusBlockView; saved whenever the corner signs flip it.</summary>
        string StatusBlockView { get => ""; set { } }

        /// <summary>The block folded to one line, the menu bar clock's text (10 Dec 2026); saved whenever its fold
        /// sign flips it.</summary>
        bool StatusBlockFolded { get => false; set { } }

        /// <summary>The menu bar clock's format (Settings' TimeFormat), which the folded block shows too.</summary>
        string ClockTimeFormat { get => "HH:mm"; set { } }

        /// <summary>What the block shows beyond the bar (Roda.Clock.ClockShows).</summary>
        string BlockClockFormat { get => Roda.Clock.ClockShows.BlockStart; set { } }

        // ---- the menu bar clock retired into the block (10 Dec 2026, 2630C-2641A) ----

        /// <summary>The small faces' places (Roda.Clock.ClockFaceModes as saved): the face "on the bar" shows in the
        /// folded line (2633A); the other calendar, when not off, is a line in the hover card (2636A).</summary>
        string ClockFaces => "";

        /// <summary>The other calendar's id (1918C), as Roda.Clock.ClockCalendars.</summary>
        string ClockOtherCalendar => "";

        /// <summary>The world clocks (1910B), "name|zone" lines: the hover card's table (2635A).</summary>
        string[] WorldClocks => new string[0];

        /// <summary>The working-day line (1913A, 2638A) under the block's top line, its hours ("08:00-16:00").</summary>
        bool ShowWorkingDayLine => false;

        string WorkingHours => "";

        /// <summary>The clock window's "Convert dates..." and "All clock settings" (Settings, Status panel), and the
        /// time's "Windows' date and time" (timedate.cpl).</summary>
        void OpenConverter() { }

        void OpenClockSettings() { }

        void OpenDateTimeSettings() { }

        /// <summary>The count-downs and count-ups (1919B), "name|date|yearly|mode|place" lines as Roda.Clock.ClockCount:
        /// the timer block's Counts tab (2637B). Setting it saves a new array.</summary>
        string[] ClockCounts { get => new string[0]; set { } }

        /// <summary>Raised when the counts changed from somewhere else (Settings' list).</summary>
        event EventHandler ClockCountsChanged { add { } remove { } }

        /// <summary>The window for one count (Roda's ClockCountDialog): <paramref name="old"/> is null for a new one;
        /// <paramref name="countUp"/> picks the title and a new count's date. Null when cancelled.</summary>
        Roda.Clock.ClockCount AskCount(Roda.Clock.ClockCount old, bool countUp) => null;

        /// <summary>The big clock's look (2548C), as Roda.Clock.BigClockLook; set in the clock's window.</summary>
        string BigClockLook { get => ""; set { } }

        /// <summary>The big clock's face (2554A-2557A): "Minimal", "Plain", "Classic", "Commander" or "Skeleton".</summary>
        string ClockFace { get => ""; set { } }

        /// <summary>The 24-hour dial tick: every face, 24 at the top.</summary>
        bool ClockDial24 { get => false; set { } }

        /// <summary>The Commander's dial colour (2556C): "Black", "Green", "Blue" or "Cream".</summary>
        string CommanderDial { get => ""; set { } }

        /// <summary>The Classic face's dial ("Silver", "Dark") and the Plain face's ("Light", "Dark").</summary>
        string ClassicDial { get => ""; set { } }

        string PlainDial { get => ""; set { } }

        /// <summary>The Skeleton face's dial: "Steel" or "Gold".</summary>
        string SkeletonDial { get => ""; set { } }

        /// <summary>The free weekdays, for the month view (the same as the clock's menu uses).</summary>
        Roda.Clock.WorkingWeek WorkingWeek => new Roda.Clock.WorkingWeek();

        /// <summary>The .ics files' events as they are now: a function from a day to what is on it (1909B).</summary>
        Func<DateTime, System.Collections.Generic.IReadOnlyList<string>> CalendarEvents() => day => new string[0];

        /// <summary>Raised when the Google calendars' events changed (read again, signed in or out).</summary>
        event EventHandler CalendarEventsChanged { add { } remove { } }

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
