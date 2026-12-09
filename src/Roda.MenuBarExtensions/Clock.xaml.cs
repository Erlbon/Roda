using Roda.ActionCentre;
using Roda.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Threading;
using Roda.Application.Interfaces;
using Roda.Clock;

namespace Roda.MenuBarExtensions
{
    // Roda change (6 Dec 2026, 1907C-1921B): the clock on the bar. This file: the face on the bar and what sits beside
    // and under it. Clock.Box.cs: the box and hover card beneath (1916A, 1908A). Clock.Menu.cs: the clock's menu
    // (1909B-1915B) and the copy clicks (1912A).
    public partial class Clock : UserControl
    {
        internal IMenuBar Host;

        private readonly ICommandService _commandService;
        private readonly Settings _settings;
        private readonly Func<IReadOnlyList<System.Drawing.Rectangle>> _fullscreen;

        private DispatcherTimer _clock;

        // the settings as read, again after any change (ReadSettings)
        private ClockFaceModes _modes;
        private List<ClockCount> _counts = new List<ClockCount>();
        private List<WorldClock> _worldClocks = new List<WorldClock>();
        private WorkingWeek _week = new WorkingWeek();
        private ClockCalendar _otherCalendar;
        private List<IcsEvent> _events = new List<IcsEvent>();
        private bool _seconds;

        // the drawn faces on the bar, made when first needed
        private RoundFace _barRound;
        private BinaryFace _barBinary;
        private bool _barBinarySeconds;

        public Clock(IMenuBar host, ICommandService commandService, Settings settings, Func<IReadOnlyList<System.Drawing.Rectangle>> fullscreen = null)
        {
            InitializeComponent();
            Roda.Common.PanelColumn.Follow(ClockMenuItem);   // 2360A (7 Dec 2026): opens in the action centre's column

            Host = host;

            _commandService = commandService;
            _settings = settings;
            _fullscreen = fullscreen;

            ReadSettings();
            BuildMenu();
            BuildBox();
            PreviewMouseDown += Clock_MouseDown;
            PreviewMouseRightButtonDown += Clock_PreviewMouseRightButtonDown;
            PreviewMouseRightButtonUp += Clock_PreviewMouseRightButtonUp;
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            _settings.PropertyChanged -= Settings_PropertyChanged;
            _settings.PropertyChanged += Settings_PropertyChanged;
            InitializeClock();
        }

        private void InitializeClock()
        {
            UpdateTextAndToolTip();

            // RodaPE change (2 Dec 2026, card 427): the old timer is stopped first (every Loaded made a new one and the
            // old ones kept ticking)
            _clock?.Stop();

            // Create our timer for clock
            _clock = new DispatcherTimer(new TimeSpan(0, 0, 0, 0, 500), DispatcherPriority.Background, Clock_Tick, Dispatcher);
        }

        private void Clock_Tick(object sender, EventArgs args)
        {
            UpdateTextAndToolTip();
        }

        private void UpdateTextAndToolTip()
        {
            DateTime now = DateTime.Now;
            UpdateBar(now);
            UpdateBox(now);
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            switch (e.PropertyName)
            {
                case nameof(Settings.TimeFormat):
                case nameof(Settings.ClockFaces):
                case nameof(Settings.ClockOtherCalendar):
                case nameof(Settings.ClockCounts):
                case nameof(Settings.WorldClocks):
                case nameof(Settings.ShowWorkingDayLine):
                case nameof(Settings.WorkingHours):
                case nameof(Settings.WorkingFreeDays):
                case nameof(Settings.ClockIcsFiles):
                case nameof(Settings.ClockBoxPinned):
                    Dispatcher.BeginInvoke(new Action(() =>
                    {
                        ReadSettings();
                        UpdateTextAndToolTip();
                    }));
                    break;
            }
        }

        private void ReadSettings()
        {
            _modes = ClockFaceModes.Parse(_settings.ClockFaces);
            _counts = (_settings.ClockCounts ?? new string[0]).Select(ClockCount.Parse).Where(c => c != null).ToList();
            _worldClocks = (_settings.WorldClocks ?? new string[0]).Select(WorldClock.Parse).Where(w => w != null).ToList();
            _week = WorkingWeek.Parse(_settings.WorkingFreeDays);
            _otherCalendar = ClockCalendars.Get(_settings.ClockOtherCalendar) ?? ClockCalendars.Get("Julian");
            _events = ClockSupport.Events(_settings.ClockIcsFiles);
            _seconds = (_settings.TimeFormat ?? "").Contains("s");
        }

        #region The bar (1915B, 1918C, 1919B, 1910B, 1921B, 1913A)

        private void UpdateBar(DateTime now)
        {
            ClockFace face = _modes.BarFace;
            switch (face)
            {
                case ClockFace.Round:
                    _barRound ??= new RoundFace(16, false);
                    _barRound.Update(now);
                    ShowFace(_barRound);
                    break;
                case ClockFace.Binary:
                    if (_barBinary == null || _barBinarySeconds != _seconds)
                    {
                        _barBinary = new BinaryFace(3, _seconds);
                        _barBinarySeconds = _seconds;
                    }
                    _barBinary.Update(now);
                    ShowFace(_barBinary);
                    break;
                default:
                    ShowFace(null);
                    dateText.Text = FaceText(face, now);
                    break;
            }

            var extras = new List<string>();
            if (_modes[ClockFace.Calendar] == ClockPlace.Bar && ClockCalendars.Format(_otherCalendar, now, true) is string other)
                extras.Add(other);
            foreach (ClockCount c in _counts.Where(c => c.Place == ClockPlace.Bar))
                extras.Add(c.Describe(now, _week));
            DateTime utc = now.ToUniversalTime();
            foreach (WorldClock w in _worldClocks.Where(w => w.OnBar))
                if (w.TimeAt(utc) is DateTime there)
                    extras.Add(w.Name + " " + there.ToString("HH:mm"));
            string joined = string.Join("   ", extras);
            if (extrasText.Text != joined) extrasText.Text = joined;
            extrasText.Visibility = extras.Count > 0 ? Visibility.Visible : Visibility.Collapsed;

            // 1921B filled while a timer or the stopwatch runs; 2179A hollow while something is paused and nothing runs
            bool running = ClockHub.TimersAvailable && ClockHub.Timers.AnyRunning;
            bool paused = ClockHub.TimersAvailable && !running && ClockHub.Timers.AnyPaused;
            timerMark.Visibility = running || paused ? Visibility.Visible : Visibility.Collapsed;
            // 9 Dec 2026 (Erlend: the filled one "looks like a bomb"): never filled. Running: the ring with a hand, drawn
            // heavier; paused: the ring with two pause bars.
            timerMarkPath.Data = System.Windows.Media.Geometry.Parse(running ? StopwatchRunning : StopwatchPaused);
            timerMarkPath.StrokeThickness = running ? 1.6 : 1.2;
            string tip = running ? "A timer or the stopwatch is running. Click to see it in the action centre."
                                 : "A timer or the stopwatch is paused. Click to see it in the action centre.";
            if (!Equals(timerMark.ToolTip, tip)) timerMark.ToolTip = tip;

            double? progress = _settings.ShowWorkingDayLine ? WorkingDay.Progress(now, _settings.WorkingHours, _week) : null;
            if (progress is double p && workLine.Parent is FrameworkElement row && row.ActualWidth > 0)
            {
                workLine.Width = Math.Max(1, row.ActualWidth * p);
                workLine.Visibility = Visibility.Visible;
            }
            else
            {
                workLine.Visibility = Visibility.Collapsed;
            }
        }

        private void ShowFace(FrameworkElement drawn)
        {
            if (!ReferenceEquals(faceHost.Content, drawn)) faceHost.Content = drawn;
            faceHost.Visibility = drawn != null ? Visibility.Visible : Visibility.Collapsed;
            dateText.Visibility = drawn != null ? Visibility.Collapsed : Visibility.Visible;
        }

        /// <summary>The faces that are text, as on the bar.</summary>
        private string FaceText(ClockFace face, DateTime now) => face switch
        {
            ClockFace.Words => ClockFaces.Words(now),
            ClockFace.Beats => ClockFaces.Beats(now.ToUniversalTime()),
            ClockFace.Hex => ClockFaces.Hexadecimal(now),
            ClockFace.French => ClockFaces.FrenchDecimal(now, _seconds),
            _ => IsoWeek.Format(now, _settings.TimeFormat)
        };

        private const string StopwatchRing = "M6,3.5 A4.5,4.5 0 1 1 5.99,3.5 z M6,3.5 V1.5 M4.5,1 H7.5";
        private const string StopwatchRunning = StopwatchRing + " M6,8 V5.5";
        private const string StopwatchPaused = StopwatchRing + " M4.8,6.2 V9.8 M7.2,6.2 V9.8";

        private void TimerMark_Click(object sender, MouseButtonEventArgs e)
        {
            e.Handled = true;   // not the clock's menu
            ClockHub.ShowTimers?.Invoke();
        }

        #endregion

        private void OpenTimeDateCPL(object sender, RoutedEventArgs e)
        {
            _commandService.InvokeCommand("OpenDateTimeControlPanel");
        }

        public void ToggleClockDisplay()
        {
            ClockMenuItem.IsSubmenuOpen = !ClockMenuItem.IsSubmenuOpen;
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e)
        {
            _clock?.Stop(); // RodaPE change (2 Dec 2026, card 427): null-safe
            _clock = null;
            _settings.PropertyChanged -= Settings_PropertyChanged;
            CloseBox();
        }
    }
}
