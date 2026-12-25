using Roda.Clock;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    // Roda addition (6 Dec 2026, 1911B, 1921B, 1922A; redone 7 Dec 2026 after "A plus B" and 2170-2184): the timers.
    // A clock icon in the second strip opens the block (folded away until used, 2171A in place above the alerts) with
    // three tabs (2170A): Timer (three presets from Settings, 2182B, and "Other...", 2180A), Stopwatch (laps, 2174A)
    // and Alarms (2181A). While something is going, a live card for it sits above the alerts (2173A). Endings are
    // alerts (ActionCentreHost.Clock.cs). Colours are the theme's brushes only. 10 Dec 2026 (2637B): a fourth tab,
    // Counts, for the retired menu bar clock's count-downs and count-ups (PanelWindow.Counts.cs).
    public partial class PanelWindow
    {
        private enum TimersTab { Timer, Stopwatch, Alarms, Counts }

        private StackPanel _block, _tabContent;
        private readonly Dictionary<TimersTab, Button> _tabButtons = new Dictionary<TimersTab, Button>();
        private TimersTab _tab = TimersTab.Timer;
        private bool _otherOpen, _eggOpen;
        private bool _refused;   // the length or the time typed cannot be used: the line under the boxes says so
        private ScrollViewer _timersView;

        /// <summary>2952A (13 Dec 2026): the timers are the clock card's fourth state.</summary>
        private bool _blockOpen => !_blockFolded && _blockView == StatusBlockView.Timers;
        private ClockAlarm _editing;          // the alarm in the editor; a new one while adding
        private bool _editingIsNew;
        private TextBox _lengthBox, _nameBox, _alarmTime, _alarmName;
        private readonly ToggleButton[] _dayButtons = new ToggleButton[7];
        private readonly List<Action> _tickers = new List<Action>();
        private readonly DispatcherTimer _timersTick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(100) };

        private static readonly DayOfWeek[] Week =
        {
            DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday,
            DayOfWeek.Saturday, DayOfWeek.Sunday
        };

        private static ClockTimers T => ClockHub.Timers;

        private void BuildTimers()
        {
            _block = new StackPanel();
            // in the card's body, as tall as its other states; a long list scrolls
            _timersView = new ScrollViewer { Content = _block, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Visibility = Visibility.Collapsed };
            BlockBody.Children.Add(_timersView);

            // the tabs (2170A)
            var tabs = new Border { CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1), Padding = new Thickness(2), Margin = new Thickness(0, 0, 0, 10) };
            tabs.SetResourceReference(Border.BackgroundProperty, "RodaBarBack");
            tabs.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            var tabGrid = new Grid();   // each as wide as its word: four equal parts cut "Stopwatch" and "Stoppeklokke"
            foreach (TimersTab t in new[] { TimersTab.Timer, TimersTab.Stopwatch, TimersTab.Alarms, TimersTab.Counts })
            {
                if (tabGrid.Children.Count > 0) tabGrid.ColumnDefinitions.Add(new ColumnDefinition());
                tabGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var b = new Button { Content = t.ToString(), Padding = new Thickness(4, 3, 4, 3) };
                Grid.SetColumn(b, tabGrid.ColumnDefinitions.Count - 1);
                b.SetResourceReference(StyleProperty, "RodaSegment");
                TimersTab captured = t;
                b.Click += (s, e) => { _tab = captured; ResetTimersRows(); };
                _tabButtons[t] = b;
                tabGrid.Children.Add(b);
            }
            tabs.Child = tabGrid;
            _block.Children.Add(tabs);
            _tabContent = new StackPanel();
            _block.Children.Add(_tabContent);

            // the boxes are made once, so a refresh keeps what is typed
            _lengthBox = Box("Length", "Length: 25 (min), 1:30, 90s, 2h", 70);
            _nameBox = Box("Name (optional)", "Name (optional)", double.NaN);
            _alarmTime = Box("Time", "Time, 07:00", 60);
            _alarmName = Box("Name (optional)", "Name (optional)", double.NaN);
            foreach (TextBox box in TypingBoxes) WireTyping(box);
            foreach (TextBox box in new[] { _lengthBox, _nameBox })
                box.KeyDown += (s, e) =>
                {
                    if (e.Key == Key.Enter) { StartTypedCountdown(); e.Handled = true; }
                    else if (e.Key == Key.Escape) { ResetTimersRows(); e.Handled = true; }
                };
            foreach (TextBox box in new[] { _alarmTime, _alarmName })
                box.KeyDown += (s, e) =>
                {
                    if (e.Key == Key.Enter) { SaveEditedAlarm(); e.Handled = true; }
                    else if (e.Key == Key.Escape) { ResetTimersRows(); e.Handled = true; }
                };
            for (int i = 0; i < 7; i++)
            {
                string day = AutoTranslate.Text(Week[i].ToString());
                _dayButtons[i] = new ToggleButton { Content = day.Substring(0, 1).ToUpper(), ToolTip = day };
                AutomationProperties.SetName(_dayButtons[i], day);
                _dayButtons[i].SetResourceReference(StyleProperty, "DayToggle");
            }

            EventHandler onTimersChanged = (s, e) => Dispatcher.BeginInvoke(new Action(RefreshTimers));
            EventHandler onClockCountsChanged = (s, e) => Dispatcher.BeginInvoke(new Action(() =>
            {
                if (_blockOpen && _tab == TimersTab.Counts) RefreshTimers();
            }));
            T.Changed += onTimersChanged;
            _options.ClockCountsChanged += onClockCountsChanged;
            _timersTick.Tick += (s, e) => UpdateTimerTexts();
            Closed += (s, e) =>
            {
                _timersTick.Stop();
                T.Changed -= onTimersChanged;
                _options.ClockCountsChanged -= onClockCountsChanged;
            };
            RefreshTimers();
        }

        // ---- folding (2171A, 2172A) ----

        /// <summary>2953B: the rail's stopwatch, there only while something is going, opens the panel on the timers.</summary>
        private void TimersButton_Click(object sender, RoutedEventArgs e)
        {
            ActionCentreHost.Instance?.OpenPanel();
            OpenTimersBlock();
        }

        /// <summary>Shows the timers in the clock card, on the tab used last (the clock's menu, the bar's mark).</summary>
        internal void OpenTimersBlock()
        {
            SetBlockView(StatusBlockView.Timers);
            RefreshTimers();   // already on the tab: the egg row or another tab may have been asked for
            ClockBlock.BringIntoView();
        }

        /// <summary>Developer tools ("/ctl timers open tab=... egg=true"): opens the block on a tab, the egg row if asked.</summary>
        internal void ShowTimersTab(string tab, bool egg)
        {
            if (Enum.TryParse(tab ?? "", true, out TimersTab t)) _tab = t;
            _otherOpen = false;
            _eggOpen = egg && _tab == TimersTab.Timer;
            _editing = null;
            _refused = false;
            OpenTimersBlock();
        }

        internal bool TimersBlockOpen => _blockOpen;
        internal string TimersTabName => _tab.ToString();

        /// <summary>The typing rows and the editor shut and emptied, the timers still on their tab, and the keyboard back to the program that had it.</summary>
        private void ResetTimersRows()
        {
            _otherOpen = false;
            _eggOpen = false;
            _editing = null;
            _refused = false;
            foreach (TextBox box in TypingBoxes) box.Clear();
            EndTyping(giveBack: true);
            RefreshTimers();
        }

        private TextBox[] TypingBoxes => new[] { _lengthBox, _nameBox, _alarmTime, _alarmName };

        /// <summary>The panel opened or closed: the tick runs only while it shows.</summary>
        private void TimersShownChanged()
        {
            if (IsShown)
            {
                UpdateTimerTexts();
                _timersTick.Start();
            }
            else
            {
                _timersTick.Stop();
                ResetTimersRows();
            }
        }

        // ---- drawing ----

        private void RefreshTimers()
        {
            if (_block == null) return;
            _tickers.Clear();

            // the rail's stopwatch (2953B): there only while something is going, amber with a dot, hollow while it is only paused
            TimersButton.SetResourceReference(ForegroundProperty, "RodaBarAmber");
            BarButtonItem.ShowTimersMark(T, TimersButton, TimersDot);
            TimersButton.Visibility = T.AnyActive ? Visibility.Visible : Visibility.Collapsed;
            Roda.Common.IconFrame.SetSelected(TimersButton, T.AnyActive);

            _timersView.Visibility = _blockOpen ? Visibility.Visible : Visibility.Collapsed;
            if (_blockOpen)
            {
                foreach (var pair in _tabButtons) pair.Value.Tag = pair.Key == _tab ? "sel" : null;
                TextBox typingIn = TypingBoxes.FirstOrDefault(b => b.IsKeyboardFocused);
                _tabContent.Children.Clear();
                switch (_tab)
                {
                    case TimersTab.Timer: BuildTimerTab(); break;
                    case TimersTab.Stopwatch: BuildStopwatchTab(); break;
                    case TimersTab.Counts: BuildCountsTab(); break;
                    default: BuildAlarmsTab(); break;
                }
                if (typingIn != null) Keyboard.Focus(typingIn);   // a timer that ends draws the tab again under the typing
            }

            BuildLiveCards();
            UpdateTimerTexts();
        }

        private void UpdateTimerTexts()
        {
            foreach (Action a in _tickers) a();
        }

        private void BuildTimerTab()
        {
            if (_eggOpen)
            {
                // the egg timer (7 Dec 2026): Soft, Medium, Hard; the lengths are set in Settings, Clock
                var eggRow = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 2) };
                foreach (var egg in ClockRequests.Eggs(_options.EggTimes))
                {
                    string name = egg.Kind + " egg";
                    TimeSpan length = egg.Length;
                    eggRow.Children.Add(Chip(ClockRequests.PresetText(length, egg.Kind), "Chip", () =>
                    {
                        T.StartCountdown(length, name);
                        ResetTimersRows();
                    }));
                }
                eggRow.Children.Add(Chip("Back", "Chip", () => { _eggOpen = false; RefreshTimers(); }));
                _tabContent.Children.Add(eggRow);
                _tabContent.Children.Add(Label("Start when the water boils · the lengths are in Settings, Clock", Roda.Common.RodaFonts.SmallSize, "RodaBarMuted", new Thickness(0, 5, 0, 0)));
                return;
            }

            if (!_otherOpen)
            {
                var row = new WrapPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 2, 0, 2) };
                foreach (string preset in (_options.TimerPresets ?? new string[0]).Take(3))
                {
                    if (!ClockRequests.TryPreset(preset, out TimeSpan length, out string name)) continue;
                    row.Children.Add(Chip(ClockRequests.PresetText(length, name), "Chip", () =>
                    {
                        T.StartCountdown(length, name);
                        ResetTimersRows();
                    }));
                }
                row.Children.Add(Chip("Egg...", "Chip", () => { _eggOpen = true; RefreshTimers(); }));
                row.Children.Add(Chip("Other...", "Chip", () => { _otherOpen = true; RefreshTimers(); BeginTyping(_lengthBox); }));
                _tabContent.Children.Add(row);
                return;
            }

            // 2180A: the length in the search box's words, an optional name
            var line = new DockPanel { LastChildFill = true };
            var go = Chip("Start", "ChipGo", StartTypedCountdown);
            DockPanel.SetDock(go, Dock.Right);
            DockPanel.SetDock(_lengthBox, Dock.Left);
            Detach(_lengthBox, _nameBox);
            line.Children.Add(go);
            line.Children.Add(_lengthBox);
            line.Children.Add(_nameBox);
            _tabContent.Children.Add(line);
            _tabContent.Children.Add(TypingHint("25 = 25 min · 1:30 = 1 h 30 min · 90s · 2h · Esc goes back",
                "Cannot use that length. Type it like 25, 1:30, 90s or 2h, up to 24h.", new Thickness(0, 5, 0, 0)));
        }

        /// <summary>The line under the boxes: how to type, or, in amber, that what was typed cannot be used.</summary>
        private TextBlock TypingHint(string hint, string refusal, Thickness margin)
        {
            TextBlock t = Label(_refused ? refusal : hint, Roda.Common.RodaFonts.SmallSize, _refused ? "RodaBarAmber" : "RodaBarMuted", margin);
            t.TextWrapping = TextWrapping.Wrap;
            return t;
        }

        private void Refuse(TextBox box)
        {
            _refused = true;
            RefreshTimers();
            BeginTyping(box);
        }

        private void StartTypedCountdown()
        {
            if (!ClockRequests.TryLength(_lengthBox.Text, out TimeSpan length))
            {
                Refuse(_lengthBox);
                return;
            }
            T.StartCountdown(length, _nameBox.Text);
            ResetTimersRows();
        }

        private void BuildStopwatchTab()
        {
            var big = new TextBlock
            {
                FontSize = 40, FontWeight = FontWeights.Light, HorizontalAlignment = HorizontalAlignment.Center,
                Background = Brushes.Transparent, ToolTip = "Right-click to copy"
            };
            big.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            big.ContextMenu = CopyMenu();
            _tickers.Add(() => big.Text = ClockTimers.Show(T.StopwatchElapsed, tenths: true));
            _tabContent.Children.Add(big);

            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 6, 0, 4) };
            if (T.StopwatchActive)
            {
                Button lap = Chip("Lap", "Chip", T.Lap);
                lap.IsEnabled = T.StopwatchRunning;
                buttons.Children.Add(lap);
            }
            buttons.Children.Add(T.StopwatchRunning
                ? Chip("Pause", "ChipGo", T.PauseStopwatch)
                : Chip(T.StopwatchActive ? "Go on" : "Start", "ChipGo", T.StartStopwatch));
            if (T.StopwatchActive) buttons.Children.Add(Chip("Reset", "Chip", T.ResetStopwatch));
            _tabContent.Children.Add(buttons);

            if (T.Laps.Count > 0) _tabContent.Children.Add(LapList());
        }

        /// <summary>2174A: lap, lap time, total; the lap running now on top, then the laps taken, newest first; the
        /// fastest in green and the slowest in amber once there are three.</summary>
        private FrameworkElement LapList()
        {
            var grid = new Grid { Margin = new Thickness(0, 6, 0, 0), Background = Brushes.Transparent };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1.4, GridUnitType.Star) });
            grid.ContextMenu = CopyMenu();
            int row = 0;
            void Cell(string text, int col, string brush, Brush fixedBrush = null, Action<TextBlock> tick = null)
            {
                var t = Label(text, col == 0 && row == 0 ? Roda.Common.RodaFonts.SmallSize : Roda.Common.RodaFonts.MediumSize, brush, new Thickness(2, 3, 2, 3));
                if (row == 0) { t.FontSize = Roda.Common.RodaFonts.SmallSize; t.FontFamily = Roda.Common.RodaFonts.Small; }
                if (fixedBrush != null) t.Foreground = fixedBrush;
                t.HorizontalAlignment = col == 0 ? HorizontalAlignment.Left : HorizontalAlignment.Right;
                Grid.SetRow(t, row);
                Grid.SetColumn(t, col);
                grid.Children.Add(t);
                if (tick != null) _tickers.Add(() => tick(t));
            }
            void Line()
            {
                grid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            }

            Line();
            Cell("Lap", 0, "RodaBarMuted");
            Cell("Lap time", 1, "RodaBarMuted");
            Cell("Total", 2, "RodaBarMuted");
            row++;

            Line();
            Cell(T.CurrentLap.Number.ToString(CultureInfo.InvariantCulture), 0, "RodaBarMuted");
            Cell("", 1, "RodaBarMuted", null, t => t.Text = ClockTimers.Show(T.CurrentLap.LapTime, tenths: true));
            Cell("", 2, "RodaBarMuted", null, t => t.Text = ClockTimers.Show(T.StopwatchElapsed, tenths: true));
            row++;

            (int fastest, int slowest) = T.MarkedLaps();
            foreach (ClockLap lap in T.Laps.Reverse())
            {
                Line();
                Brush mark = lap.Number == fastest ? AlertItem.ColourBrush(AlertColour.Green) : null;
                string brush = lap.Number == slowest ? "RodaBarAmber" : "RodaBarText";
                Cell(lap.Number.ToString(CultureInfo.InvariantCulture), 0, "RodaBarText");
                Cell(ClockTimers.Show(lap.LapTime, tenths: true), 1, brush, mark);
                Cell(ClockTimers.Show(lap.Total, tenths: true), 2, "RodaBarText");
                row++;
            }
            return new ScrollViewer { Content = grid, MaxHeight = 220, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Focusable = false };
        }

        /// <summary>2178A: Copy time, Copy laps.</summary>
        private ContextMenu CopyMenu()
        {
            var menu = new ContextMenu();
            var time = new MenuItem { Header = "Copy time" };
            time.Click += (s, e) => Copy(ClockTimers.Show(T.StopwatchElapsed, tenths: true));
            var laps = new MenuItem { Header = "Copy laps" };
            laps.Click += (s, e) => Copy(T.LapsText());
            menu.Opened += (s, e) => laps.IsEnabled = T.Laps.Count > 0;
            menu.Items.Add(time);
            menu.Items.Add(laps);
            return menu;
        }

        private static void Copy(string text) => Roda.Common.ClipboardWrite.TrySetText(text);

        private void BuildAlarmsTab()
        {
            if (_editing != null)
            {
                BuildAlarmEditor();
                return;
            }
            if (T.Alarms.Count == 0) _tabContent.Children.Add(Label("No alarms.", Roda.Common.RodaFonts.MediumSize, "RodaBarMuted", new Thickness(0, 2, 0, 4)));
            bool first = true;
            foreach (ClockAlarm a in T.Alarms.ToList())
            {
                var row = new Border { Padding = new Thickness(0, 5, 0, 5), Background = Brushes.Transparent, Cursor = Cursors.Hand, ToolTip = "Click to change, right-click to remove" };
                if (!first)
                {
                    row.BorderThickness = new Thickness(0, 1, 0, 0);
                    row.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
                }
                first = false;
                var grid = new Grid();
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                var text = new StackPanel();
                var top = new TextBlock();
                top.Inlines.Add(new System.Windows.Documents.Run(a.Time.ToString(@"hh\:mm", CultureInfo.InvariantCulture)) { FontSize = Roda.Common.RodaFonts.MediumTitleSize });
                if (!string.IsNullOrEmpty(a.Name)) top.Inlines.Add(new System.Windows.Documents.Run("   " + a.Name) { FontSize = Roda.Common.RodaFonts.MediumSize });
                AutoTranslate.SetKeep(top, true);
                top.SetResourceReference(TextBlock.ForegroundProperty, a.On ? "RodaBarText" : "RodaBarMuted");
                text.Children.Add(top);
                text.Children.Add(Label(a.Once ? "once" : string.Join(", ", Week.Where(a.Days.Contains).Select(d => CultureInfo.CurrentCulture.DateTimeFormat.GetAbbreviatedDayName(d))), Roda.Common.RodaFonts.SmallSize, "RodaBarMuted", new Thickness(0)));
                grid.Children.Add(text);
                var tick = new CheckBox { IsChecked = a.On, VerticalAlignment = VerticalAlignment.Center };
                string alarmLabel = string.IsNullOrEmpty(a.Name) ? a.Time.ToString(@"hh\:mm", CultureInfo.InvariantCulture) : a.Name;
                System.Windows.Automation.AutomationProperties.SetName(tick, $"Alarm {alarmLabel}");
                tick.SetResourceReference(StyleProperty, "SlideSwitch");
                void Switched(object s, RoutedEventArgs e) { a.On = tick.IsChecked == true; SaveAlarmsChanged(); }
                tick.Checked += Switched;   // not Click: a screen reader's toggle raises none
                tick.Unchecked += Switched;
#if !RODAPE
                tick.SetResourceReference(FocusVisualStyleProperty, "RodaSwitchFocus");
                tick.Margin = new Thickness(0, 0, 7, 0);   // room for that frame: the list's scroll area cuts off what sticks out
                // the list is made again on every change, and until WPF looks again the switch taken out still has the keyboard: the same alarm's new one takes it over
                tick.Tag = a;
                bool hasKeyboard = Keyboard.FocusedElement is CheckBox { Tag: ClockAlarm was } && was == a;
#endif
                Grid.SetColumn(tick, 1);
                grid.Children.Add(tick);
                row.Child = grid;
                ClockAlarm captured = a;
                text.MouseLeftButtonUp += (s, e) => EditAlarm(captured, isNew: false);
                var menu = new ContextMenu();
                var edit = new MenuItem { Header = "Change..." };
                edit.Click += (s, e) => EditAlarm(captured, isNew: false);
                var remove = new MenuItem { Header = "Remove" };
                remove.Click += (s, e) => { T.Alarms.Remove(captured); SaveAlarmsChanged(); };
                menu.Items.Add(edit);
                menu.Items.Add(remove);
                row.ContextMenu = menu;
                _tabContent.Children.Add(row);
#if !RODAPE
                if (hasKeyboard) tick.Focus();
#endif
            }
            var add = new Button { Content = "+ Add alarm...", HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 0) };
            add.SetResourceReference(StyleProperty, "RodaLinkButton");
            add.Click += (s, e) => EditAlarm(new ClockAlarm { Time = new TimeSpan(7, 0, 0) }, isNew: true);
            _tabContent.Children.Add(add);
        }

        private void EditAlarm(ClockAlarm alarm, bool isNew)
        {
            _editing = alarm;
            _editingIsNew = isNew;
            _alarmTime.Text = alarm.Time.ToString(@"hh\:mm", CultureInfo.InvariantCulture);
            _alarmName.Text = alarm.Name;
            for (int i = 0; i < 7; i++) _dayButtons[i].IsChecked = alarm.Days.Contains(Week[i]);
            RefreshTimers();
            Dispatcher.BeginInvoke(new Action(() =>   // after the right-click menu that asked for it has closed
            {
                if (!ReferenceEquals(alarm, _editing)) return;
                BeginTyping(_alarmTime);
                _alarmTime.SelectAll();
            }), DispatcherPriority.Loaded);
        }

        /// <summary>2181A: time, optional name, seven day buttons (none = once).</summary>
        private void BuildAlarmEditor()
        {
            var line = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(_alarmTime, Dock.Left);
            Detach(_alarmTime, _alarmName);
            line.Children.Add(_alarmTime);
            line.Children.Add(_alarmName);
            _tabContent.Children.Add(line);

            var days = new DockPanel { Margin = new Thickness(0, 8, 0, 6) };
            var go = Chip(_editingIsNew ? "Add" : "Save", "ChipGo", SaveEditedAlarm);
            DockPanel.SetDock(go, Dock.Right);
            days.Children.Add(go);
            var dayRow = new UniformGrid { Rows = 1 };   // the room the button leaves, whatever its word is
            foreach (ToggleButton b in _dayButtons)
            {
                (b.Parent as Panel)?.Children.Remove(b);
                dayRow.Children.Add(b);
            }
            days.Children.Add(dayRow);
            _tabContent.Children.Add(days);
            _tabContent.Children.Add(TypingHint("No day ticked = once. Esc goes back.", "Cannot use that time. Type it like 07:30 or 0730.", new Thickness(0)));
        }

        private void SaveEditedAlarm()
        {
            if (_editing == null) return;
            string days = string.Join(",", Week.Where((d, i) => _dayButtons[i].IsChecked == true).Select(d => d.ToString().Substring(0, 3)));
            ClockAlarm parsed = ClockAlarm.Parse($"{_alarmName.Text.Replace("|", "/")}|{_alarmTime.Text}|{days}|on");
            if (parsed == null)
            {
                Refuse(_alarmTime);
                return;
            }
            bool wasNew = _editingIsNew;
            if (wasNew) T.Alarms.Add(parsed);
            else
            {
                int i = T.Alarms.IndexOf(_editing);
                if (i >= 0) T.Alarms[i] = parsed;
                else T.Alarms.Add(parsed);
            }
            ResetTimersRows();
            SaveAlarmsChanged();
        }

        private void SaveAlarmsChanged()
        {
            ActionCentreHost.Instance?.SaveAlarms();
            T.AlarmsEdited();
        }

        // ---- the live cards (2173A, 2175A) ----

        private void BuildLiveCards()
        {
            LiveCards.Children.Clear();
            foreach (ClockCountdown c in T.Countdowns)
            {
                ClockCountdown cd = c;
                var time = new TextBlock { FontSize = Roda.Common.RodaFonts.MediumTitleSize };
                var line = ProgressLine(out Action<double> setLine);
                _tickers.Add(() =>
                {
                    time.Text = ClockTimers.Show(T.Left(cd));
                    setLine(T.FractionLeft(cd));
                });
                string what = cd.IsSnooze ? "Snoozed alarm" : (string.IsNullOrEmpty(cd.Name) ? "Timer" : $"{cd.Name} · {ClockRequests.DurationText(cd.Length)} timer");
                if (cd.Paused) what += " · paused";
                LiveCards.Children.Add(LiveCard(cd.IsSnooze ? "IconBell" : "IconHourglass", what, time, line,
                    cd.Running ? RoundButton("IconPause", "Pause", () => T.Pause(cd)) : RoundButton("IconPlay", "Go on", () => T.Resume(cd)),
                    RoundButton("IconStop", "Stop", () => T.Cancel(cd))));
            }

            // the stopwatch's card; not while the block shows the stopwatch itself
            if (T.StopwatchActive && !(_blockOpen && _tab == TimersTab.Stopwatch))
            {
                var time = new TextBlock { FontSize = Roda.Common.RodaFonts.MediumTitleSize, Background = Brushes.Transparent };
                time.ContextMenu = CopyMenu();
                _tickers.Add(() => time.Text = ClockTimers.Show(T.StopwatchElapsed, tenths: true));
                string what = T.Laps.Count > 0
                    ? (T.StopwatchPaused ? $"Stopwatch · lap {T.CurrentLap.Number} · paused" : $"Stopwatch · lap {T.CurrentLap.Number}")
                    : (T.StopwatchPaused ? "Stopwatch · paused" : "Stopwatch");
                var buttons = new List<Button>();
                if (T.StopwatchRunning) buttons.Add(RoundButton("IconLap", "Lap", T.Lap));
                buttons.Add(T.StopwatchRunning ? RoundButton("IconPause", "Pause", T.PauseStopwatch) : RoundButton("IconPlay", "Go on", T.StartStopwatch));
                buttons.Add(RoundButton("IconStop", "Stop and reset", T.ResetStopwatch));
                LiveCards.Children.Add(LiveCard("IconStopwatch", what, time, null, buttons.ToArray()));
            }
        }

        private Border LiveCard(string icon, string what, TextBlock time, FrameworkElement line, params Button[] buttons)
        {
            time.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            var grid = new Grid();
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            var mark = Icon(icon, 16, "RodaBarAmber");
            mark.Margin = new Thickness(0, 0, 10, 0);
            mark.VerticalAlignment = VerticalAlignment.Center;
            grid.Children.Add(mark);
            var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            text.Children.Add(Label(what, Roda.Common.RodaFonts.SmallSize, "RodaBarMuted", new Thickness(0)));
            text.Children.Add(time);
            Grid.SetColumn(text, 1);
            grid.Children.Add(text);
            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            foreach (Button b in buttons) row.Children.Add(b);
            Grid.SetColumn(row, 2);
            grid.Children.Add(row);

            var body = new StackPanel();
            body.Children.Add(grid);
            if (line != null) body.Children.Add(line);
            var card = new Border
            {
                Child = body, CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
                Padding = new Thickness(12, 8, 12, 8), Margin = new Thickness(0, 0, 0, 8)
            };
            card.SetResourceReference(Border.BackgroundProperty, "RodaBarRise");
            card.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            return card;
        }

        /// <summary>2173A: a thin amber line that shrinks as the timer runs.</summary>
        private static FrameworkElement ProgressLine(out Action<double> set)
        {
            var grid = new Grid { Height = 3, Margin = new Thickness(0, 6, 0, 0), ClipToBounds = true };
            var left = new ColumnDefinition();
            var gone = new ColumnDefinition();
            grid.ColumnDefinitions.Add(left);
            grid.ColumnDefinitions.Add(gone);
            var track = new Border { CornerRadius = new CornerRadius(1.5) };
            track.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            Grid.SetColumnSpan(track, 2);
            grid.Children.Add(track);
            var fill = new Border { CornerRadius = new CornerRadius(1.5) };
            fill.SetResourceReference(Border.BackgroundProperty, "RodaBarAmber");
            grid.Children.Add(fill);
            set = f =>
            {
                left.Width = new GridLength(Math.Max(0.0001, f), GridUnitType.Star);
                gone.Width = new GridLength(Math.Max(0.0001, 1 - f), GridUnitType.Star);
            };
            return grid;
        }

        // ---- small parts ----

        private Button RoundButton(string icon, string tip, Action click)
        {
            var b = new Button { Content = Icon(icon, 14, "RodaIconInk"), ToolTip = tip, Width = 30, Height = 30, Margin = new Thickness(6, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
            b.SetResourceReference(StyleProperty, "RodaIconButton");
            b.Click += (s, e) => click();
            return b;
        }

        private Button Chip(string text, string style, Action click)
        {
            var b = new Button { Content = text, Margin = new Thickness(3, 2, 3, 2) };
            b.SetResourceReference(StyleProperty, style);
            b.Click += (s, e) => click();
            return b;
        }

        /// <summary>An outline icon on the 24 grid, kept in proportion.</summary>
        private FrameworkElement Icon(string geometryKey, double size, string brush)
        {
            var path = new Path
            {
                Data = (Geometry)FindResource(geometryKey), StrokeThickness = Roda.Common.IconLine.For(1.7), StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
            };
            path.SetResourceReference(Shape.StrokeProperty, brush);
            var canvas = new Canvas { Width = 24, Height = 24 };
            canvas.Children.Add(path);
            return new Viewbox { Width = size, Height = size, Child = canvas };
        }

        private static void Detach(params FrameworkElement[] elements)
        {
            foreach (FrameworkElement e in elements) (e.Parent as Panel)?.Children.Remove(e);
        }

        private TextBlock Label(string text, double size, string brush, Thickness margin)
        {
            var t = new TextBlock { Text = text, FontSize = size, Margin = margin, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis };
            t.SetResourceReference(TextBlock.ForegroundProperty, brush);
            return t;
        }

        private static TextBox Box(string name, string hint, double width)
        {
            var box = new TextBox
            {
                Width = width, Height = 28, Margin = new Thickness(0, 0, 6, 0), ToolTip = hint, FontSize = Roda.Common.RodaFonts.MediumSize,
                VerticalContentAlignment = VerticalAlignment.Center, Padding = new Thickness(4, 0, 4, 0)
            };
            box.SetResourceReference(FrameworkElement.StyleProperty, "RodaTextBox");
            AutomationProperties.SetName(box, name);
            return box;
        }
    }
}
