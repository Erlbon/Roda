using Roda.Clock;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    // Roda addition (6 Dec 2026, 1911B, 1921B, 1922A): the Timers row of the panel. A countdown timer (presets and a
    // minutes box), the stopwatch (start/pause, lap, reset) and the named alarms (once or on weekdays, a tick each).
    // Endings are alerts (ActionCentreHost.Clock.cs). Colours are the theme's brushes only.
    public partial class PanelWindow
    {
        private StackPanel _timersPanel;
        private TextBlock _countdownText, _stopwatchText;
        private StackPanel _countdownButtons, _stopwatchButtons, _alarmList;
        private TextBox _minutesBox, _alarmName, _alarmTime, _alarmDays;
        private readonly DispatcherTimer _timersTick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };

        private static ClockTimers T => ClockHub.Timers;

        private void BuildTimers()
        {
            _timersPanel = new StackPanel();
            TimersHost.Child = _timersPanel;

            _timersPanel.Children.Add(Label("Timer", 14, "RodaBarText"));
            var countRow = new DockPanel { Margin = new Thickness(0, 2, 0, 6) };
            _countdownText = Label("", 20, "RodaBarText");
            _countdownText.FontFamily = new FontFamily("Segoe UI");
            _countdownButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(_countdownButtons, Dock.Right);
            countRow.Children.Add(_countdownButtons);
            countRow.Children.Add(_countdownText);
            _timersPanel.Children.Add(countRow);

            _timersPanel.Children.Add(Label("Stopwatch", 14, "RodaBarText"));
            var watchRow = new DockPanel { Margin = new Thickness(0, 2, 0, 6) };
            _stopwatchText = Label("", 20, "RodaBarText");
            _stopwatchButtons = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            DockPanel.SetDock(_stopwatchButtons, Dock.Right);
            watchRow.Children.Add(_stopwatchButtons);
            watchRow.Children.Add(_stopwatchText);
            _timersPanel.Children.Add(watchRow);

            _timersPanel.Children.Add(Label("Alarms", 14, "RodaBarText"));
            _alarmList = new StackPanel();
            _timersPanel.Children.Add(_alarmList);
            var add = new WrapPanel { Margin = new Thickness(0, 4, 0, 0) };
            _alarmName = Box("Name", 90);
            _alarmTime = Box("07:00", 48);
            _alarmDays = Box("Mon,Tue (empty = once)", 120);
            add.Children.Add(_alarmName);
            add.Children.Add(_alarmTime);
            add.Children.Add(_alarmDays);
            add.Children.Add(Link("Add", AddAlarm));
            _timersPanel.Children.Add(add);

            T.Changed += (s, e) => Dispatcher.BeginInvoke(new Action(RefreshTimers));
            _timersTick.Tick += (s, e) => UpdateTimerTexts();
            _timersTick.Start();
            RefreshTimers();
        }

        /// <summary>Called when the bar's mark or the search box asks for the timers.</summary>
        internal void BringTimersIntoView() => TimersHost.BringIntoView();

        private void RefreshTimers()
        {
            _countdownButtons.Children.Clear();
            if (T.CountdownRunning)
            {
                _countdownButtons.Children.Add(Link("Pause", T.PauseCountdown));
                _countdownButtons.Children.Add(Link("Stop", T.CancelCountdown));
            }
            else if (T.CountdownPaused)
            {
                _countdownButtons.Children.Add(Link("Go on", T.ResumeCountdown));
                _countdownButtons.Children.Add(Link("Stop", T.CancelCountdown));
            }
            else
            {
                foreach (int m in new[] { 5, 10, 25 })
                    _countdownButtons.Children.Add(Link($"{m} min", () => T.StartCountdown(TimeSpan.FromMinutes(m))));
                _minutesBox = Box("min", 36);
                _countdownButtons.Children.Add(_minutesBox);
                _countdownButtons.Children.Add(Link("Start", StartTypedCountdown));
            }

            _stopwatchButtons.Children.Clear();
            _stopwatchButtons.Children.Add(T.StopwatchRunning ? Link("Pause", T.PauseStopwatch) : Link(T.StopwatchActive ? "Go on" : "Start", T.StartStopwatch));
            if (T.StopwatchActive)
            {
                _stopwatchButtons.Children.Add(Link("Lap", T.Lap));
                _stopwatchButtons.Children.Add(Link("Reset", T.ResetStopwatch));
            }

            _alarmList.Children.Clear();
            foreach (ClockAlarm a in T.Alarms.ToList())
            {
                var row = new DockPanel { Margin = new Thickness(0, 1, 0, 1) };
                var remove = Link("Remove", () => { T.Alarms.Remove(a); SaveAlarmsChanged(); });
                DockPanel.SetDock(remove, Dock.Right);
                row.Children.Add(remove);
                var tick = new CheckBox
                {
                    IsChecked = a.On, VerticalAlignment = VerticalAlignment.Center, Focusable = false,
                    Content = Label($"{a.Time.ToString(@"hh\:mm", CultureInfo.InvariantCulture)}  {a.Name}  ({a.DaysText})", 12, "RodaBarText")
                };
                tick.Click += (s, e) => { a.On = tick.IsChecked == true; SaveAlarmsChanged(); };
                row.Children.Add(tick);
                _alarmList.Children.Add(row);
            }
            if (T.Alarms.Count == 0) _alarmList.Children.Add(Label("No alarms.", 12, "RodaBarMuted"));
            UpdateTimerTexts();
        }

        private void UpdateTimerTexts()
        {
            if (_countdownText == null) return;
            _countdownText.Text = T.CountdownActive ? ClockTimers.Show(T.CountdownLeft) : "-";
            string laps = T.Laps.Count > 0 ? "   lap " + ClockTimers.Show(T.Laps.Last(), tenths: true) : "";
            _stopwatchText.Text = T.StopwatchActive ? ClockTimers.Show(T.StopwatchElapsed, tenths: true) + laps : "-";
        }

        private void StartTypedCountdown()
        {
            string text = (_minutesBox?.Text ?? "").Trim();
            ClockRequest r = ClockRequests.Parse("timer " + text, DateTime.Now);
            if (r != null && r.Kind == ClockRequestKind.Timer) T.StartCountdown(r.Duration);
        }

        private void AddAlarm()
        {
            ClockAlarm a = ClockAlarm.Parse($"{_alarmName.Text}|{_alarmTime.Text}|{_alarmDays.Text}|on");
            if (a == null)
            {
                _alarmTime.Text = "07:00";
                return;
            }
            T.Alarms.Add(a);
            _alarmName.Text = "";
            _alarmDays.Text = "";
            SaveAlarmsChanged();
        }

        private void SaveAlarmsChanged()
        {
            ActionCentreHost.Instance?.SaveAlarms();
            RefreshTimers();
        }

        private TextBlock Label(string text, double size, string brush)
        {
            var t = new TextBlock { Text = text, FontSize = size, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        private Button Link(string text, Action click)
        {
            var b = new Button { Content = text, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            b.SetResourceReference(StyleProperty, "LinkButton");
            b.Click += (s, e) => click();
            return b;
        }

        private static TextBox Box(string hint, double width)
        {
            var box = new TextBox { Width = width, Margin = new Thickness(0, 0, 4, 0), ToolTip = hint, VerticalContentAlignment = VerticalAlignment.Center };
            // the panel's own brushes, not Windows' white box (live check, 6 Dec 2026)
            box.SetResourceReference(Control.BackgroundProperty, "RodaSurfaceBack");
            box.SetResourceReference(Control.ForegroundProperty, "RodaBarText");
            box.SetResourceReference(Control.BorderBrushProperty, "RodaBarLine");
            box.SetResourceReference(TextBoxBase.CaretBrushProperty, "RodaBarText");
            return box;
        }
    }
}
