using Roda.Clock;
using Roda.Common.Localization;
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
            EventHandler onCalendarEventsChanged = (s, e) => Dispatcher.BeginInvoke(new Action(() =>
            {
                _blockEvents = _options.CalendarEvents() ?? (day => new string[0]);
                _blockMonth.Refresh();
            }));
            _options.CalendarEventsChanged += onCalendarEventsChanged;
            Closed += (s, e) => _options.CalendarEventsChanged -= onCalendarEventsChanged;
            ShowBlockView();
        }

        private void BlockClock_Click(object sender, RoutedEventArgs e) => SetBlockView(StatusBlockView.Clock);

        private void BlockMonth_Click(object sender, RoutedEventArgs e) => SetBlockView(StatusBlockView.Month);

        private void BlockTasks_Click(object sender, RoutedEventArgs e) => SetBlockView(StatusBlockView.Tasks);

        private void BlockTimers_Click(object sender, RoutedEventArgs e) => SetBlockView(StatusBlockView.Timers);

        /// <summary>The card's head line: the name of the page the four tabs are on (15 Dec 2026, the owner: the date is already
        /// on the page). Written again when the page changes (ShowBlockView resets the shown day).</summary>
        // translated here: the text fills the rest of its row, so a new page does not change its size, which is what AutoTranslate goes by
        private void ShowHeadPage() => BlockDate.Text = AutoTranslate.Text(StatusClock.HeadPage(_blockView));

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
            BlockFoldButton.ToolTip = AutoTranslate.Text(_blockFolded ? "Open the block" : "Fold to one line");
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
            // 15-16 Dec 2026: every page is as tall as the month's rows (no spare strip), so the block keeps its size
            BlockBody.Height = _blockMonth.RowsHeight(BlockBody.ActualWidth > 0 ? BlockBody.ActualWidth : 340);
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
            if (now.Date != _blockShownDay)
            {
                bool newDay = _blockShownDay != DateTime.MinValue;
                _blockShownDay = now.Date;
                if (!_blockFolded) ShowHeadPage();
                if (newDay)
                {
                    // midnight passed while the panel was open (pinned)
                    _blockEvents = _options.CalendarEvents() ?? (day => new string[0]);
                    _blockMonth.Show(now);
                    RefreshTasks();   // what was due tomorrow is due today
                }
            }
            UpdateWorkLine(now);    // 2638A
            UpdateClockCard(now);   // 2634A: an open hover card follows the clock
            if (_blockFolded)
            {
                // one line: the menu bar clock's own text and nothing beside it (the owner, 10 Dec 2026), written again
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
