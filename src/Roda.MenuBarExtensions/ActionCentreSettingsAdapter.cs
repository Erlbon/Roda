using Roda.Common;
using Roda.ActionCentre;
using System;

namespace Roda.MenuBarExtensions
{
    /// <summary>Roda change (5 Dec 2026, 1760A, 1763, 1765): keeps the action centre's pin, do-not-disturb switch and object places in Roda's settings file.</summary>
    internal sealed class ActionCentreSettingsAdapter : IActionCentreOptions, IDisposable
    {
        private readonly Settings _settings;
        private readonly Roda.Application.Interfaces.ICommandService _commandService;

        public ActionCentreSettingsAdapter(Settings settings, Roda.Application.Interfaces.ICommandService commandService = null)
        {
            _settings = settings;
            _commandService = commandService;
            _settings.PropertyChanged += OnSettingsPropertyChanged;
            Roda.Clock.StatusClock.Culture = System.Globalization.CultureInfo.GetCultureInfo(Roda.Common.Localization.AutoTranslate.LanguageShown.Replace('_', '-'));
#if !RODAPE
            GoogleCalendar.Changed += OnGoogleEventsChanged;
#endif
        }

        private void OnGoogleEventsChanged() => CalendarEventsChanged?.Invoke(this, EventArgs.Empty);

        private void OnSettingsPropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e.PropertyName == nameof(Settings.ActionCentrePlacements))
                PlacementsChanged?.Invoke(this, EventArgs.Empty);
            if (e.PropertyName == nameof(Settings.TasksFile))
                TasksFileChanged?.Invoke(this, EventArgs.Empty);
            if (e.PropertyName == nameof(Settings.ClockCounts))
                ClockCountsChanged?.Invoke(this, EventArgs.Empty);
        }

        public void Dispose()
        {
            _settings.PropertyChanged -= OnSettingsPropertyChanged;
#if !RODAPE
            GoogleCalendar.Changed -= OnGoogleEventsChanged;
#endif
        }

        public bool Pinned
        {
            get => _settings.ActionCentrePinned;
            set => _settings.ActionCentrePinned = value;
        }

        public bool PinnedClosed
        {
            get => _settings.ActionCentrePinnedClosed;
            set => _settings.ActionCentrePinnedClosed = value;
        }

        public bool DoNotDisturb
        {
            get => _settings.ActionCentreDoNotDisturb;
            set => _settings.ActionCentreDoNotDisturb = value;
        }

        public bool FullAlert
        {
            get => _settings.ActionCentreFullAlert;
            set => _settings.ActionCentreFullAlert = value;
        }

        // 3270A-3277B (16 Dec 2026)
        public bool MirrorWindowsToasts => _settings.MirrorWindowsToasts;
        public string ToastLeaveOut => _settings.ToastLeaveOut;
        public string ToastUrgentApps => _settings.ToastUrgentApps;
        public bool ToastHideBanners => _settings.ToastHideBanners;

        public bool ToastRefusedTold
        {
            get => _settings.ToastRefusedTold;
            set => _settings.ToastRefusedTold = value;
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

        public string ClockTimeFormat
        {
            get => _settings.TimeFormat;
            set => _settings.TimeFormat = value;
        }

        public string BlockClockFormat
        {
            get => _settings.StatusPanelClockFormat;
            set => _settings.StatusPanelClockFormat = value;
        }

        // 10 Dec 2026 (2631A-2638A): the menu bar clock's settings and menu lines, for the block that replaces it
        public string ClockFaces => _settings.ClockFaces;
        public string ClockOtherCalendar => _settings.ClockOtherCalendar;
        public string[] WorldClocks => _settings.WorldClocks;
        public bool ShowWorkingDayLine => _settings.ShowWorkingDayLine;
        public string WorkingHours => _settings.WorkingHours;

        public void OpenConverter() => ClockConverterWindow.Open(_settings.ClockOtherCalendar);

        public void OpenClockSettings() => _commandService?.InvokeCommand("OpenRodaSettings", ("TabIdentifier", "statuspanel"));

        public void OpenDateTimeSettings() => _commandService?.InvokeCommand("OpenDateTimeControlPanel");

        // 2637B (10 Dec 2026): the counts on the timer block's Counts tab, edited in the same window as Settings' list
        public string[] ClockCounts
        {
            get => _settings.ClockCounts;
            set => _settings.ClockCounts = value;
        }

        public event EventHandler ClockCountsChanged;

        public Roda.Clock.ClockCount AskCount(Roda.Clock.ClockCount old, bool countUp) => ClockCountDialog.Ask(old, countUp);

        public string BigClockLook
        {
            get => _settings.StatusPanelBigClock;
            set => _settings.StatusPanelBigClock = value;
        }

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

        public string ClassicDial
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

        public event EventHandler CalendarEventsChanged;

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
