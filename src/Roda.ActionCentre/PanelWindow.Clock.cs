using Roda.Clock;
using System;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    // Roda addition (9 Dec 2026, 2546A, 2547A, 2548C): the block with the big clock or the month view, always shown
    // under the top rows and above the alerts. The date and the week stay in its top line; the two signs in its corner
    // flip it and the last state is remembered (IActionCentreOptions.StatusBlockView). The big clock's look (round
    // face and digits, round face only, digits only) is a choice in Settings, Clock. The face is "Minimal" unless another
    // is chosen; the other
    // faces come in a later slice. The task list is the block's third state (2549B, PanelWindow.Tasks.cs). The words and the hands' angles
    // are Roda.Clock.StatusClock's, which has tests. The tick runs only while the panel shows. 10 Dec 2026: the fold
    // sign after the corner signs folds the block to its top line, which then shows the menu bar clock's own text
    // (StatusClock.FoldedLine with Settings' TimeFormat) and nothing beside it; a corner sign or the fold sign opens it
    // again. Remembered.
    public partial class PanelWindow
    {
        private StatusBlockView _blockView;
        private bool _blockFolded;         // 10 Dec 2026: one line, the menu bar clock's text
        private string _foldedShownMinute = "";
        private ClockMonthView _blockMonth;
        private Func<DateTime, IReadOnlyList<string>> _blockEvents = day => new string[0];
        private BigClockView _big;
        private DateTime _blockShownDay;
        private (string Look, string Bar, string Block) _headShown;
        private readonly DispatcherTimer _blockTick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };

        private void BuildClockBlock()
        {
            _blockView = StatusClock.ParseView(_options.StatusBlockView);
            _blockFolded = _options.StatusBlockFolded;
            _blockMonth = new ClockMonthView(day => _blockEvents(day), () => _options.WorkingWeek, inPanel: true,
                tasksOn: day => ClockTasks.DueOn(ClockHub.Tasks.List.Tasks, day));   // 2552B: a due day is marked
            BlockBody.Children.Add(_blockMonth);
            _big = new BigClockView(_options, row => ShowClockChoices(row), row => OpenOnBlock(CopyMenu(row)));
            BlockBody.Children.Add(_big);
            BuildTasksView();   // 2549B, PanelWindow.Tasks.cs
            BuildClockMenu();   // 10 Dec 2026, 2631A-2638A: the retired menu bar clock's menu, card and lines (PanelWindow.ClockMenu.cs)
            _blockTick.Tick += (s, e) => UpdateClockBlock(DateTime.Now);
            BlockHead.SizeChanged += (s, e) => { if (!_blockFolded) FitHeadDate(DateTime.Now); };
            ShowBlockView();
        }

        private void BlockClock_Click(object sender, RoutedEventArgs e) => SetBlockView(StatusBlockView.Clock);

        private void BlockMonth_Click(object sender, RoutedEventArgs e) => SetBlockView(StatusBlockView.Month);

        private void BlockTasks_Click(object sender, RoutedEventArgs e) => SetBlockView(StatusBlockView.Tasks);

        private void BlockTimers_Click(object sender, RoutedEventArgs e) => SetBlockView(StatusBlockView.Timers);

        /// <summary>The card's head line within the room the four tabs (2952A) leave (seen cut to "Sunday 13 Decen" in the
        /// Roda-Test VM, 13 Dec 2026): the week goes first, it is also under the clock; then the weekday is shortened, then
        /// left out. Again when the line changes width. In the clock view the date stands beside the face, so the top line
        /// has it only when the face is alone.</summary>
        private void FitHeadDate(DateTime now)
        {
            bool date = true, week = true, weekday = true;
            if (_blockView == StatusBlockView.Clock)
            {
                ClockFormatOptions shows = ClockShows.Block(_options.ClockTimeFormat, _options.BlockClockFormat);
                bool alone = _big.Look == BigClockLook.FaceOnly;
                date = alone && shows.Date;
                weekday = shows.Weekday;
                week = alone && shows.WeekNumber;
            }
            BlockWeek.Text = week ? StatusClock.HeadWeek(now) : "";
            BlockWeek.Visibility = Visibility.Visible;   // a collapsed text measures 0
            var any = new Size(double.PositiveInfinity, double.PositiveInfinity);
            BlockWeek.Measure(any);
            double room = HeadRoom(BlockHead, BlockDate, BlockWeek);
            BlockDate.Text = "";
            if (date) FitDate(BlockDate, room, now, weekday);
            BlockDate.Measure(any);
            string full = !date ? "" : weekday ? StatusClock.HeadDate(now) : StatusClock.HeadDayMonth(now);
            _headWeekFits = week && (room <= 0 || BlockDate.Text == full && BlockDate.DesiredSize.Width + BlockWeek.DesiredSize.Width <= room);
            ShowHeadWeek();
        }

        /// <summary>The width a card's head line has for its texts, beside the signs.</summary>
        internal static double HeadRoom(Panel head, params UIElement[] texts)
        {
            double room = head.ActualWidth - 8;   // a little air before the tabs
            foreach (UIElement child in head.Children)
                if (!texts.Contains(child) && child.Visibility == Visibility.Visible && child is FrameworkElement fe)
                    room -= fe.ActualWidth + fe.Margin.Left + fe.Margin.Right;
            return room;
        }

        /// <summary>The longest of the head line's dates that fits; the full one before the line is laid out.</summary>
        internal static void FitDate(TextBlock date, double room, DateTime now, bool weekday)
        {
            foreach (string text in weekday ? new[] { StatusClock.HeadDate(now), StatusClock.HeadDate(now, shortDay: true), StatusClock.HeadDayMonth(now) }
                : new[] { StatusClock.HeadDayMonth(now) })
            {
                date.Text = text;
                date.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                if (room <= 0 || date.DesiredSize.Width <= room) return;
            }
        }

        private bool _headWeekFits = true;

        private void ShowHeadWeek() =>
            BlockWeek.Visibility = !_blockFolded && _headWeekFits ? Visibility.Visible : Visibility.Collapsed;

        private void BlockFold_Click(object sender, RoutedEventArgs e) => SetBlockFolded(!_blockFolded);

        /// <summary>The corner signs, or the control channel: flips the block and remembers it. A folded block opens
        /// in the state chosen.</summary>
        internal void SetBlockView(StatusBlockView view)
        {
            if (_blockView == view && !_blockFolded) return;
            _blockView = view;
            _options.StatusBlockView = view.ToString();
            if (_blockFolded)
            {
                _blockFolded = false;
                _options.StatusBlockFolded = false;
            }
            ShowBlockView();
        }

        /// <summary>The fold sign (10 Dec 2026): the block becomes one line, the time and date as the taskbar shows
        /// them, and opens again in the state it had. Remembered.</summary>
        internal void SetBlockFolded(bool folded)
        {
            if (_blockFolded == folded) return;
            _blockFolded = folded;
            _options.StatusBlockFolded = folded;
            ShowBlockView();
        }

        private void ShowBlockView()
        {
            BlockClockButton.Tag = !_blockFolded && _blockView == StatusBlockView.Clock ? "sel" : null;
            BlockMonthButton.Tag = !_blockFolded && _blockView == StatusBlockView.Month ? "sel" : null;
            BlockTasksButton.Tag = !_blockFolded && _blockView == StatusBlockView.Tasks ? "sel" : null;
            BlockTimersButton.Tag = _blockOpen ? "sel" : null;
            BlockFoldIcon.Data = (System.Windows.Media.Geometry)FindResource(_blockFolded ? "IconFoldDown" : "IconFoldUp");
            BlockFoldButton.ToolTip = _blockFolded ? "Open the block" : "Fold to one line";
            BlockBody.Visibility = _blockFolded ? Visibility.Collapsed : Visibility.Visible;
            BlockHead.Margin = new Thickness(0, 0, 0, _blockFolded ? 0 : 8);
            BlockDate.Cursor = _blockFolded ? System.Windows.Input.Cursors.Hand : null;   // the folded line opens the clock's menu
            if (!_blockFolded)
            {
                BlockFace.Visibility = Visibility.Collapsed;   // 2633A: the small face is the folded line's only
                BlockDate.Visibility = Visibility.Visible;
            }
            UpdateWorkLine(DateTime.Now, force: true);
            ShowTasksView(!_blockFolded && _blockView == StatusBlockView.Tasks);
            _blockMonth.Visibility = _blockView == StatusBlockView.Month ? Visibility.Visible : Visibility.Collapsed;
            RefreshTimers();   // 2952A: the timers' state shows or hides, and is drawn
            ShowBigClock();
            _blockShownDay = DateTime.MinValue;   // the top line is written again: date, or taskbar time and date
            _foldedShownMinute = "";
            UpdateClockBlock(DateTime.Now);
        }

        /// <summary>The panel opened or closed: the month view is read again (today, the .ics files, the free days) and
        /// the tick runs only while the panel shows.</summary>
        private void ClockBlockShownChanged()
        {
            if (IsShown)
            {
                _blockEvents = _options.CalendarEvents() ?? (day => new string[0]);
                _blockMonth.Show(DateTime.Today);
                RefreshTasks();
                _blockShownDay = DateTime.MinValue;
                UpdateClockBlock(DateTime.Now);
                _blockTick.Start();
                ShowBigClock();
            }
            else
            {
                _blockTick.Stop();
                ClockHub.Tasks.ForgetUndo();   // 10 Dec 2026: Undo is offered only while the panel stays open
                EndTyping(giveBack: true);   // the panel is going: the keyboard goes back to the program that had it
            }
        }

        private void UpdateClockBlock(DateTime now)
        {
            var head = (_options.BigClockLook, _options.ClockTimeFormat, _options.BlockClockFormat);
            if (now.Date != _blockShownDay || head != _headShown)
            {
                bool newDay = _blockShownDay != DateTime.MinValue && now.Date != _blockShownDay;
                _blockShownDay = now.Date;
                _headShown = head;
                BlockWeek.Text = StatusClock.HeadWeek(now);
                if (!_blockFolded) FitHeadDate(now);
                if (newDay)
                {
                    // midnight passed while the panel was open (pinned)
                    _blockEvents = _options.CalendarEvents() ?? (day => new string[0]);
                    _blockMonth.Show(now);
                    RefreshTasks();   // what was due tomorrow is due today
                }
            }
            ShowHeadWeek();
            UpdateWorkLine(now);    // 2638A
            UpdateClockCard(now);   // 2634A: an open hover card follows the clock
            if (_blockFolded)
            {
                // one line: the menu bar clock's own text and nothing beside it (Erlend, 10 Dec 2026), written again
                // when it reads differently; or the small face chosen in Settings (2633A)
                UpdateFoldedLine(now);
                return;
            }
            if (_blockView != StatusBlockView.Clock) return;

            _big.Update(now);
        }

        /// <summary>The big clock shows in the clock view while the panel is open or sliding. Closed, only the rail is on
        /// the screen, but the window stays shown, so the face counted as visible and its hands glided off the screen, 20
        /// times a second, each redraw also waking the title-bar pins (14 Dec 2026, W10). Hidden keeps its place.</summary>
        public static Visibility BigClockVisibility(bool clockView, bool onScreen) =>
            !clockView ? Visibility.Collapsed : onScreen ? Visibility.Visible : Visibility.Hidden;

        private void ShowBigClock()
        {
            _big.Visibility = BigClockVisibility(_blockView == StatusBlockView.Clock, IsShown || _sliding);
        }

        /// <summary>Developer tools: what the block shows now.</summary>
        internal string BlockViewName => _blockView.ToString();
    }
}
