using Roda.Common;
using Roda.Common.Localization;
using Roda.Clock;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    // Roda addition (10 Dec 2026, 2630C-2638A): the menu bar clock is retired into the block. What it did lives here now:
    // - a left click on the time (the big digits, the folded line, the screen's corner) has two choices (14 Dec 2026):
    //   the clock's window (ClockWindow.cs) or Windows' date and time;
    // - a right click on the time, or anywhere on the block's top line, has the four copy lines (2632A);
    // - a middle click on the top line copies the first copy format, with a short "Copied ..." note (2632A);
    // - a hover card on the top line, folded or open, when the pointer rests on it (2634A): the full date, week and day
    //   of the year, UTC, signed in, the working day's words, today in the other calendar (2636A) and the world clocks'
    //   table (2635A). No pin;
    // - the working-day line under the top line (2638A), folded or open;
    // - the face chosen in Settings in the folded line instead of the time text (2633A).
    // The words are Roda.Clock.ClockCard's, which has tests.
    public partial class PanelWindow
    {
        private ToolTip _clockCard;
        private StackPanel _clockCardLines;
        private DateTime _cardShownSecond, _workShownSecond;
        private RoundFace _foldRound;
        private BinaryFace _foldBinary;
        private bool _foldBinarySeconds;
        private ContextMenu _clockMenu;

        private void BuildClockMenu()
        {
            BlockHead.Background = System.Windows.Media.Brushes.Transparent;   // the whole line takes the pointer
            BlockHead.PreviewMouseRightButtonUp += (s, e) =>
            {
                if (FromButton(e.OriginalSource as DependencyObject)) return;
                e.Handled = true;
                OpenOnBlock(CopyMenu(BlockHead));
            };
            BlockHead.MouseDown += (s, e) =>
            {
                if (e.ChangedButton != MouseButton.Middle) return;
                e.Handled = true;
                CopyFirstFormat();
            };
            // the folded line is the digital time: a click opens the choices (the owner: "click on the digital time to get
            // the options")
            MouseButtonEventHandler foldedClick = (s, e) =>
            {
                if (!_blockFolded) return;
                e.Handled = true;
                ShowClockChoices(BlockHead);
            };
            BlockDate.MouseLeftButtonUp += foldedClick;
            BlockFace.MouseLeftButtonUp += foldedClick;

            _clockCardLines = new StackPanel { Margin = new Thickness(14, 8, 14, 10) };
            _clockCardLines.SetResourceReference(System.Windows.Documents.TextElement.ForegroundProperty, "RodaBarText");   // the tooltip's own text colour does not follow the bar's ground
            var clockFrame = new FlyoutFrame { IconData = "M12 3a9 9 0 1 0 0 18a9 9 0 0 0 0-18z M12 7v5l3.5 2", Title = "Clock", Body = _clockCardLines };
            _clockCard = new ToolTip { Content = clockFrame, Padding = new Thickness(0), Placement = PlacementMode.Bottom, PlacementTarget = BlockHead };
            ToolTipService.SetInitialShowDelay(BlockHead, 450);
            ToolTipService.SetShowDuration(BlockHead, int.MaxValue);
            ToolTipService.SetBetweenShowDelay(BlockHead, 0);
            BlockHead.ToolTip = _clockCard;
            BlockHead.ToolTipOpening += (s, e) =>
            {
                if (_clockMenu != null && _clockMenu.IsOpen)
                {
                    e.Handled = true;   // not over the open menu
                    return;
                }
                FillClockCard(DateTime.Now);
            };
        }

        private static bool FromButton(DependencyObject d)
        {
            for (; d != null; d = d is System.Windows.Media.Visual ? System.Windows.Media.VisualTreeHelper.GetParent(d) : LogicalTreeHelper.GetParent(d))
                if (d is ButtonBase) return true;
            return false;
        }

        /// <summary>The right-click menu of the time (14 Dec 2026): the four copy lines (2632A) and nothing else, under
        /// the given place.</summary>
        internal static ContextMenu CopyMenu(FrameworkElement under)
        {
            var menu = new ContextMenu { PlacementTarget = under, Placement = PlacementMode.Bottom };
            foreach (var (label, text) in ClockCard.CopyFormats(DateTime.Now))
            {
                string captured = text;
                var copy = new MenuItem { Header = ClockCard.CopyLine(label, text) };
                copy.Click += (s, e) => CopyText(captured);
                menu.Items.Add(copy);
            }
            return menu;
        }

        private ContextMenu OpenOnBlock(ContextMenu menu)
        {
            _clockCard.IsOpen = false;
            _clockMenu = menu;   // the hover card stays away while it is open
            MenuKeyboard.Open(menu);
            return menu;
        }

        /// <summary>A left click on the time (14 Dec 2026): two choices, the clock's window or Windows' own date and
        /// time.</summary>
        internal ContextMenu ShowClockChoices(FrameworkElement under)
        {
            var menu = new ContextMenu { PlacementTarget = under, Placement = PlacementMode.Bottom };
            void Line(string header, Action click)
            {
                var item = new MenuItem { Header = header };
                item.Click += (s, e) => click();
                menu.Items.Add(item);
            }
            Line("Roda clock", () => ClockWindow.Open(Resources, _options));
            Line("Windows' date and time", () => _options.OpenDateTimeSettings());
            return OpenOnBlock(menu);
        }

        /// <summary>The middle click (2632A): the first copy format, with a short note so it does not copy unseen.
        /// Returns what was copied, or null when the clipboard was held by another program.</summary>
        internal string CopyFirstFormat()
        {
            string text = ClockCard.CopyFormats(DateTime.Now)[0].Text;
            if (!CopyText(text)) return null;
            _clockCard.IsOpen = false;
            var note = new ToolTip { Content = $"Copied {text}", PlacementTarget = BlockHead, Placement = PlacementMode.Bottom, IsOpen = true };
            var t = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1.6) };
            t.Tick += (s, a) => { t.Stop(); note.IsOpen = false; };
            t.Start();
            return text;
        }

        private static bool CopyText(string text) => Roda.Common.ClipboardWrite.TrySetText(text);

        /// <summary>The hover card's content, as the box beneath the menu bar clock had it (1908A): the full date in bold,
        /// then the lines, then the world clocks' table.</summary>
        private void FillClockCard(DateTime now)
        {
            _cardShownSecond = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);
            _clockCardLines.Children.Clear();
            bool seconds = (_options.ClockTimeFormat ?? "").Contains("s");
            WorkingWeek week = _options.WorkingWeek;
            string work = _options.ShowWorkingDayLine ? WorkingDay.Describe(now, _options.WorkingHours, week) : null;
            ClockFaceModes modes = ClockFaceModes.Parse(_options.ClockFaces);
            string other = modes[ClockFace.Calendar] != ClockPlace.Off
                ? ClockCard.OtherCalendarLine(ClockCalendars.Get(_options.ClockOtherCalendar) ?? ClockCalendars.Get("Julian"), now)
                : null;

            _clockCardLines.Children.Add(new TextBlock { Text = ClockCard.CardTitle(now), FontSize = RodaFonts.MediumSize, FontWeight = FontWeights.SemiBold, Margin = new Thickness(0, 1, 0, 1) });
            foreach (string line in ClockCard.CardLines(now, ClockCard.SignedIn, seconds, work, other))
                _clockCardLines.Children.Add(new TextBlock { Text = line, Margin = new Thickness(0, 1, 0, 1) });

            var clocks = (_options.WorldClocks ?? new string[0]).Select(WorldClock.Parse).Where(w => w != null).ToList();
            if (clocks.Count == 0) return;
            var table = new Grid { Margin = new Thickness(0, 6, 0, 0) };
            for (int c = 0; c < 3; c++) table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
            int row = 0;
            foreach (var (name, time, difference) in ClockCard.WorldRows(now, clocks))
            {
                table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                CardCell(table, row, 0, name, 1);
                CardCell(table, row, 1, time, 1);
                CardCell(table, row, 2, difference, 0.6);
                row++;
            }
            _clockCardLines.Children.Add(table);
        }

        private static void CardCell(Grid g, int row, int col, string text, double opacity)
        {
            var t = new TextBlock { Text = text, Opacity = opacity, Margin = new Thickness(0, 1, 14, 1) };
            if (col == 0) AutoTranslate.SetKeep(t, true);   // the clock's name
            Grid.SetRow(t, row);
            Grid.SetColumn(t, col);
            g.Children.Add(t);
        }

        /// <summary>Each tick: the open hover card follows the clock, once a second.</summary>
        private void UpdateClockCard(DateTime now)
        {
            if (_clockCard == null || !_clockCard.IsOpen) return;
            if (new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second) != _cardShownSecond) FillClockCard(now);
        }

        /// <summary>2638A: the working-day line under the top line (Settings' tick, off by default), its length how far
        /// the working day has come; none outside working hours or on a free day.</summary>
        private void UpdateWorkLine(DateTime now, bool force = false)
        {
            var second = new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second);
            if (!force && second == _workShownSecond) return;
            _workShownSecond = second;
            double? progress = _options.ShowWorkingDayLine ? WorkingDay.Progress(now, _options.WorkingHours, _options.WorkingWeek) : null;
            bool show = progress is double && BlockHead.ActualWidth > 0;
            BlockWorkTrack.Visibility = show ? Visibility.Visible : Visibility.Collapsed;
            BlockHead.Margin = new Thickness(0, 0, 0, _blockFolded ? 0 : show ? 4 : 8);
            BlockWorkTrack.Margin = new Thickness(0, 0, 0, _blockFolded ? 0 : 8);
            if (show) BlockWorkLine.Width = Math.Max(1, BlockHead.ActualWidth * progress.Value);
        }

        /// <summary>2633A: the folded line shows the face chosen in Settings (the one that was "on the bar"): a drawn
        /// face (round, binary) in place of the text, or the face's text (words, .beats, hexadecimal, French decimal),
        /// or with Text the clock's own format as before.</summary>
        private void UpdateFoldedLine(DateTime now)
        {
            ClockFace face = ClockFaceModes.Parse(_options.ClockFaces).BarFace;
            string format = _options.ClockTimeFormat;
            FrameworkElement drawn = null;
            switch (face)
            {
                case ClockFace.Round:
                    _foldRound ??= new RoundFace(18, false) { Cursor = Cursors.Hand };
                    _foldRound.Update(now);
                    drawn = _foldRound;
                    break;
                case ClockFace.Binary:
                    bool seconds = (format ?? "").Contains("s");
                    if (_foldBinary == null || _foldBinarySeconds != seconds)
                    {
                        _foldBinary = new BinaryFace(3, seconds) { Cursor = Cursors.Hand };
                        _foldBinarySeconds = seconds;
                    }
                    _foldBinary.Update(now);
                    drawn = _foldBinary;
                    break;
            }
            if (!ReferenceEquals(BlockFace.Content, drawn)) BlockFace.Content = drawn;
            BlockFace.Visibility = drawn != null ? Visibility.Visible : Visibility.Collapsed;
            BlockDate.Visibility = drawn != null ? Visibility.Collapsed : Visibility.Visible;
            if (drawn != null)
            {
                BlockFace.ToolTip = ClockFaceModes.NameOf(face) + ": " + StatusClock.FoldedLine(now, format, StatusClock.Culture);
                return;
            }
            string line = ClockCard.FaceText(face, now, format, StatusClock.Culture);
            if (line != _foldedShownMinute)
            {
                _foldedShownMinute = line;
                BlockDate.Text = line;
            }
        }

        /// <summary>Developer tools ("/ctl clock"): the hover card's lines as they would show now.</summary>
        internal IReadOnlyList<string> ClockCardText()
        {
            FillClockCard(DateTime.Now);
            var lines = new List<string>();
            foreach (UIElement e in _clockCardLines.Children)
            {
                if (e is TextBlock t) lines.Add(t.Text);
                else if (e is Grid g)
                    for (int r = 0; r < g.RowDefinitions.Count; r++)
                        lines.Add(string.Join("  ", g.Children.OfType<TextBlock>().Where(c => Grid.GetRow(c) == r).OrderBy(Grid.GetColumn).Select(c => c.Text)));
            }
            return lines;
        }

        internal FrameworkElement BlockHeadElement => BlockHead;

        /// <summary>Developer tools: closes the clock's menu and the hover card.</summary>
        internal void CloseClockPopups()
        {
            if (_clockMenu != null) _clockMenu.IsOpen = false;
            _clockCard.IsOpen = false;
        }

        /// <summary>Developer tools: opens the hover card as if the pointer rested on the top line.</summary>
        internal void OpenClockCard()
        {
            FillClockCard(DateTime.Now);
            _clockCard.IsOpen = true;
        }

        /// <summary>Developer tools: what the folded line shows (its text, or the drawn face's name), and whether the
        /// working-day line shows.</summary>
        internal (string Line, bool Drawn, bool WorkLine, bool IsFolded) FoldedState
        {
            get
            {
                bool drawn = BlockFace.Visibility == Visibility.Visible;
                return (drawn ? ClockFaceModes.NameOf(ClockFaceModes.Parse(_options.ClockFaces).BarFace) : BlockDate.Text, drawn,
                        BlockWorkTrack.Visibility == Visibility.Visible, _blockFolded);
            }
        }
    }
}
