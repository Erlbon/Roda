using Roda.Clock;
using System;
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
        private BigClockLook _bigLook;
        private ClockMonthView _blockMonth;
        private Func<DateTime, IReadOnlyList<string>> _blockEvents = day => new string[0];
        private FrameworkElement _bigClock;
        private IBigFace _bigFace;
        private string _bigKey = "";
        private Run _bigDigits, _bigSeconds;
        private TextBlock _bigDate, _bigYear, _bigUtc;
        private DateTime _blockShownDay, _bigShownSecond;
        private readonly DispatcherTimer _blockTick = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(200) };

        private void BuildClockBlock()
        {
            _blockView = StatusClock.ParseView(_options.StatusBlockView);
            _blockFolded = _options.StatusBlockFolded;
            _blockMonth = new ClockMonthView(day => _blockEvents(day), () => _options.WorkingWeek, inPanel: true,
                tasksOn: day => ClockTasks.DueOn(ClockHub.Tasks.List.Tasks, day));   // 2552B: a due day is marked
            BlockBody.Children.Add(_blockMonth);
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
        /// left out. Again when the line changes width.</summary>
        private void FitHeadDate(DateTime now)
        {
            double room = BlockHead.ActualWidth - 8;   // a little air before the tabs
            foreach (UIElement child in BlockHead.Children)
                if (child != BlockDate && child != BlockWeek && child.Visibility == Visibility.Visible && child is FrameworkElement fe)
                    room -= fe.ActualWidth + fe.Margin.Left + fe.Margin.Right;
            var any = new Size(double.PositiveInfinity, double.PositiveInfinity);
            BlockWeek.Text = StatusClock.HeadWeek(now);
            BlockWeek.Visibility = Visibility.Visible;   // a collapsed text measures 0
            BlockWeek.Measure(any);
            double week = BlockWeek.DesiredSize.Width;
            BlockDate.Text = StatusClock.HeadDate(now);
            BlockDate.Measure(any);
            _headWeekFits = room <= 0 || BlockDate.DesiredSize.Width + week <= room;
            ShowHeadWeek();
            if (_headWeekFits) return;
            foreach (string text in new[] { StatusClock.HeadDate(now), StatusClock.HeadDate(now, shortDay: true), StatusClock.HeadDayMonth(now) })
            {
                BlockDate.Text = text;
                BlockDate.Measure(any);
                if (BlockDate.DesiredSize.Width <= room) return;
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
            if (_blockView == StatusBlockView.Clock) BuildBigClock(force: false);
            if (_bigClock != null) _bigClock.Visibility = _blockView == StatusBlockView.Clock ? Visibility.Visible : Visibility.Collapsed;
            _bigShownSecond = DateTime.MinValue;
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
                _bigShownSecond = DateTime.MinValue;
                UpdateClockBlock(DateTime.Now);
                _blockTick.Start();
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

            BuildBigClock(force: false);   // the look may have been changed in Settings
            var second = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);
            if (second == _bigShownSecond) return;
            _bigShownSecond = second;
            _bigFace?.Update(now);
            if (_bigDigits != null)
            {
                _bigDigits.Text = StatusClock.Digits(now);
            }
            if (_bigSeconds != null)
            {
                _bigSeconds.Text = StatusClock.Seconds(now);
                _bigDate.Text = StatusClock.DateLine(now, weekday: _bigLook == BigClockLook.DigitsOnly);
                _bigYear.Text = _bigLook == BigClockLook.DigitsOnly ? StatusClock.YearLine(now) + "  ·  " + StatusClock.UtcLine(now) : StatusClock.YearLine(now);
                if (_bigUtc != null) _bigUtc.Text = StatusClock.UtcLine(now);
            }
        }

        /// <summary>Builds the big clock for the look set in Settings (2548C); again only when the look changed.</summary>
        private void BuildBigClock(bool force)
        {
            BigClockLook look = StatusClock.ParseLook(_options.BigClockLook);
            BigClockFace face = StatusClock.ParseFace(_options.ClockFace);
            bool dial24 = _options.ClockDial24;
            string dial = StatusClock.ParseDial(_options.CommanderDial);
            bool classicDark = StatusClock.ParseOf(StatusClock.ClassicDials, _options.ClassicDial) == "Dark";
            bool plainDark = StatusClock.ParseOf(StatusClock.PlainDials, _options.PlainDial) == "Dark";
            string skeleton = StatusClock.ParseOf(StatusClock.SkeletonDials, _options.SkeletonDial);
            string key = look + "|" + face + "|" + dial24 + "|" + dial + "|" + classicDark + "|" + plainDark + "|" + skeleton;
            if (_bigClock != null && key == _bigKey && !force) return;
            _bigKey = key;
            _bigLook = look;
            FrameworkElement MakeFace(double size) => face switch
            {
                BigClockFace.Classic => new WatchFace(size, classicDark ? WatchKind.ClassicDark : WatchKind.Classic, dial24, dial),
                BigClockFace.Commander => new WatchFace(size, WatchKind.Commander, dial24, dial),
                BigClockFace.Skeleton => new WatchFace(size, WatchKind.Skeleton, dial24, skeleton),
                BigClockFace.Minimal => new MinimalFace(size),
                _ => new PlainFace(size, dial24, plainDark)
            };
            if (_bigClock != null) BlockBody.Children.Remove(_bigClock);
            _bigFace = null;
            _bigDigits = _bigSeconds = null;
            _bigDate = _bigYear = _bigUtc = null;
            _bigShownSecond = DateTime.MinValue;

            switch (look)
            {
                case BigClockLook.FaceOnly:
                    FrameworkElement only = MakeFace(190);
                    only.HorizontalAlignment = HorizontalAlignment.Center;
                    only.VerticalAlignment = VerticalAlignment.Center;
                    MakeFaceClickable(only);
                    _bigFace = (IBigFace)only;
                    _bigClock = only;
                    break;
                case BigClockLook.DigitsOnly:
                {
                    var column = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    column.Children.Add(DigitsRow(64, 24, HorizontalAlignment.Center));
                    column.Children.Add(_bigDate = BigLine(13, false, new Thickness(0, 12, 0, 0), TextAlignment.Center));
                    column.Children.Add(_bigYear = BigLine(11, true, new Thickness(0, 2, 0, 0), TextAlignment.Center));
                    _bigClock = column;
                    break;
                }
                case BigClockLook.FaceAndDigits when face == BigClockFace.Minimal:
                {
                    // the mockup's card: the face over one large time, no seconds and no date column
                    var column = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    FrameworkElement ring = MakeFace(132);
                    ring.HorizontalAlignment = HorizontalAlignment.Center;
                    ring.Margin = new Thickness(0, 0, 0, 6);
                    MakeFaceClickable(ring);
                    _bigFace = (IBigFace)ring;
                    column.Children.Add(ring);
                    column.Children.Add(DigitsRow(24, 0, HorizontalAlignment.Center));
                    _bigDigits.FontWeight = FontWeights.SemiBold;
                    _bigClock = column;
                    break;
                }
                default:
                {
                    // 13 Dec 2026: in two, the face over the time, since the panel's content is 320 DIP since the rail
                    // (2789C); side by side they needed about 330 and the time was cut off (Erlend: "How did you miss
                    // cutting the clock field in two?"). Both fit the block's height, which the month view sets.
                    var stack = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
                    FrameworkElement round = MakeFace(148);
                    round.HorizontalAlignment = HorizontalAlignment.Center;
                    round.Margin = new Thickness(0, 0, 0, 8);
                    MakeFaceClickable(round);
                    _bigFace = (IBigFace)round;
                    DockPanel.SetDock(round, Dock.Top);
                    stack.Children.Add(round);
                    FrameworkElement digits = DigitsRow(34, 15, HorizontalAlignment.Left);
                    digits.Margin = new Thickness(0, 0, 12, 0);
                    digits.VerticalAlignment = VerticalAlignment.Center;
                    DockPanel.SetDock(digits, Dock.Left);
                    stack.Children.Add(digits);
                    var column = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
                    column.Children.Add(_bigDate = BigLine(13, false, new Thickness(0), TextAlignment.Left));
                    column.Children.Add(_bigYear = BigLine(11, true, new Thickness(0, 1, 0, 0), TextAlignment.Left));
                    column.Children.Add(_bigUtc = BigLine(11, true, new Thickness(0, 1, 0, 0), TextAlignment.Left));
                    stack.Children.Add(column);
                    _bigClock = stack;
                    break;
                }
            }
            BlockBody.Children.Add(_bigClock);
        }

        /// <summary>A click on the round face opens its menu (Erlend, 9 Dec 2026: "clicking on the clock face would be a
        /// better place to configure it"): the face, the 24-hour dial and, for the Commander, the dial's colour. The same
        /// choices as Settings, Status panel; a choice shows at once.</summary>
        private void MakeFaceClickable(FrameworkElement face)
        {
            if (face is Canvas canvas) canvas.Background = System.Windows.Media.Brushes.Transparent;   // a click anywhere on the face
            face.Cursor = System.Windows.Input.Cursors.Hand;
            face.MouseLeftButtonUp += (s, e) =>
            {
                ShowFaceMenu(face);
                e.Handled = true;
            };
        }

        private void ShowFaceMenu(FrameworkElement face)
        {
            // Erlend, 9 Dec 2026: every face is treated alike: its dials are in a side menu, and choosing a dial also
            // chooses that face. The tick is on the face in use and, in its side menu, on its dial.
            var menu = new ContextMenu { PlacementTarget = face, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            BigClockFace current = StatusClock.ParseFace(_options.ClockFace);

            MenuItem Face(BigClockFace f, string[] dials, string inUse, Action<string> setDial)
            {
                var item = new MenuItem { Header = f.ToString(), IsChecked = f == current };
                foreach (string name in dials)
                {
                    string pick = name;
                    var sub = new MenuItem { Header = pick,IsChecked = f == current && pick == inUse };
                    sub.Click += (s, e) =>
                    {
                        setDial(pick);
                        _options.ClockFace = f.ToString();
                        UpdateClockBlock(DateTime.Now);   // built and set to the time at once
                    };
                    item.Items.Add(sub);
                }
                return item;
            }

            menu.Items.Add(Face(BigClockFace.Plain, StatusClock.PlainDials, StatusClock.ParseOf(StatusClock.PlainDials, _options.PlainDial), v => _options.PlainDial = v));
            menu.Items.Add(Face(BigClockFace.Classic, StatusClock.ClassicDials, StatusClock.ParseOf(StatusClock.ClassicDials, _options.ClassicDial), v => _options.ClassicDial = v));
            menu.Items.Add(Face(BigClockFace.Commander, StatusClock.CommanderDials, StatusClock.ParseDial(_options.CommanderDial), v => _options.CommanderDial = v));
            menu.Items.Add(Face(BigClockFace.Skeleton, StatusClock.SkeletonDials, StatusClock.ParseOf(StatusClock.SkeletonDials, _options.SkeletonDial), v => _options.SkeletonDial = v));
            var minimal = new MenuItem { Header = BigClockFace.Minimal.ToString(), IsChecked = current == BigClockFace.Minimal };   // it has no dials
            minimal.Click += (s, e) => { _options.ClockFace = BigClockFace.Minimal.ToString(); UpdateClockBlock(DateTime.Now); };
            menu.Items.Add(minimal);
            menu.Items.Add(new Separator());
            var dial24 = new MenuItem { Header = "24-hour dial", IsCheckable = true, IsChecked = _options.ClockDial24 };
            dial24.Click += (s, e) => { _options.ClockDial24 = dial24.IsChecked; UpdateClockBlock(DateTime.Now); };
            menu.Items.Add(dial24);
            menu.IsOpen = true;
        }

        /// <summary>The big digits with the small, muted seconds after them, on one baseline; no seconds at size 0.</summary>
        private FrameworkElement DigitsRow(double size, double secondsSize, HorizontalAlignment align)
        {
            // two runs of one line of text share its baseline, so the seconds stand on the digits' line
            var row = new TextBlock { HorizontalAlignment = align, Background = System.Windows.Media.Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand };
            // 10 Dec 2026 (2631A, Erlend: "click on the digital time to get the options"): the clock's menu
            row.MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                ShowClockMenu(row);
            };
            _bigDigits = new Run { FontSize = size, FontWeight = FontWeights.Light };
            row.Inlines.Add(_bigDigits);
            if (secondsSize > 0)
            {
                _bigSeconds = new Run { FontSize = secondsSize };
                _bigSeconds.SetResourceReference(TextElement.ForegroundProperty, "RodaBarMuted");
                row.Inlines.Add(new Run(" ") { FontSize = secondsSize });
                row.Inlines.Add(_bigSeconds);
            }
            return row;
        }

        private static TextBlock BigLine(double size, bool muted, Thickness margin, TextAlignment align)
        {
            var t = new TextBlock { FontSize = size, Margin = margin, TextAlignment = align, TextTrimming = TextTrimming.CharacterEllipsis };
            if (muted) t.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            return t;
        }

        /// <summary>Developer tools: what the block shows now.</summary>
        internal string BlockViewName => _blockView.ToString();
    }
}
