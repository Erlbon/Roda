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
    }
}
