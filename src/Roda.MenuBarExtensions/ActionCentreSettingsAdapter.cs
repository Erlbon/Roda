using Roda.Common;
using Roda.ActionCentre;
using System;

namespace Roda.MenuBarExtensions
{
    /// <summary>Roda change (5 Dec 2026, 1760A, 1763, 1765): keeps the action centre's pin, do-not-disturb switch and object places in Roda's settings file.</summary>
    internal sealed class ActionCentreSettingsAdapter : IActionCentreOptions
    {
        private readonly Settings _settings;

        public ActionCentreSettingsAdapter(Settings settings)
        {
            _settings = settings;
            _settings.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(Settings.ActionCentrePlacements))
                    PlacementsChanged?.Invoke(this, EventArgs.Empty);
                if (e.PropertyName == nameof(Settings.TasksFile))
                    TasksFileChanged?.Invoke(this, EventArgs.Empty);
            };
        }

        public bool Pinned
        {
            get => _settings.ActionCentrePinned;
            set => _settings.ActionCentrePinned = value;
        }

        public bool DoNotDisturb
        {
            get => _settings.ActionCentreDoNotDisturb;
            set => _settings.ActionCentreDoNotDisturb = value;
        }

        public string Placements
        {
            get => _settings.ActionCentrePlacements;
            set => _settings.ActionCentrePlacements = value;
        }

        public event EventHandler PlacementsChanged;

        // 1922A, 1914A (6 Dec 2026)
        public string[] Alarms
        {
            get => _settings.Alarms;
            set => _settings.Alarms = value;
        }

        // 2177A, 2182B (7 Dec 2026)
        public string[] ClockTimerState
        {
            get => _settings.ClockTimerState;
            set => _settings.ClockTimerState = value;
        }

        public string[] TimerPresets => _settings.TimerPresets;
        public string[] EggTimes => _settings.EggTimes;

        public bool TimeSyncCheck => _settings.EnableTimeSyncCheck;

        // 2547A, 2548C (9 Dec 2026): the status panel's block with the big clock and the month view
        public string StatusBlockView
        {
            get => _settings.StatusPanelBlockView;
            set => _settings.StatusPanelBlockView = value;
        }

        public bool StatusBlockFolded
        {
            get => _settings.StatusPanelBlockFolded;
            set => _settings.StatusPanelBlockFolded = value;
        }

        public string StatusBlockFoldedFormat => _settings.StatusPanelFoldedFormat;

        public string BigClockLook => _settings.StatusPanelBigClock;

        public string ClockFace
        {
            get => _settings.StatusPanelFace;
            set => _settings.StatusPanelFace = value;
        }

        public bool ClockDial24
        {
            get => _settings.StatusPanelDial24;
            set => _settings.StatusPanelDial24 = value;
        }

        public string DressDial
        {
            get => _settings.StatusPanelDressDial;
            set => _settings.StatusPanelDressDial = value;
        }

        public string PlainDial
        {
            get => _settings.StatusPanelPlainDial;
            set => _settings.StatusPanelPlainDial = value;
        }

        public string SkeletonDial
        {
            get => _settings.StatusPanelSkeletonDial;
            set => _settings.StatusPanelSkeletonDial = value;
        }

        public string CommanderDial
        {
            get => _settings.StatusPanelCommanderDial;
            set => _settings.StatusPanelCommanderDial = value;
        }

        public Roda.Clock.WorkingWeek WorkingWeek => Roda.Clock.WorkingWeek.Parse(_settings.WorkingFreeDays);

        public Func<DateTime, System.Collections.Generic.IReadOnlyList<string>> CalendarEvents()
        {
            var events = ClockSupport.Events(_settings.ClockIcsFiles);
            return day => ClockSupport.EventsOn(events, day);
        }

        // 2550A, 2552B (9 Dec 2026): the task list's file and the day of its last alert
        public string TasksFile => Settings.TasksFileInUse(_settings.TasksFile);

        public event EventHandler TasksFileChanged;

        public string TasksAlertDay
        {
            get => _settings.TasksAlertDay;
            set => _settings.TasksAlertDay = value;
        }
    }
}
