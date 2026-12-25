// Roda addition. Licensed under the Apache License 2.0, like the rest of this tree.
using Roda.Clock;
using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.ActionCentre
{
    /// <summary>The status panel's big clock (2548C, 9 Dec 2026): the face, the time and the lines under it, as the look,
    /// the face and the ticks say. The block and the clock's window both show this, so the window's preview is the real
    /// thing.</summary>
    internal sealed class BigClockView : Decorator
    {
        private readonly IActionCentreOptions _options;
        private readonly Action<FrameworkElement> _timeClicked, _timeRightClicked;
        private IBigFace _face;
        private string _built = "";
        private (DateTime Second, string Bar, string Block) _written;
        private Run _digits, _tail;
        private TextBlock _date, _week, _utc;

        public BigClockView(IActionCentreOptions options, Action<FrameworkElement> timeClicked = null, Action<FrameworkElement> timeRightClicked = null)
        {
            _options = options;
            _timeClicked = timeClicked;
            _timeRightClicked = timeRightClicked;
        }

        public BigClockLook Look => StatusClock.ParseLook(_options.BigClockLook);

        /// <summary>Builds again when the look or the face changed, and writes when the second or the ticks did.</summary>
        public void Update(DateTime now)
        {
            Build();
            var write = (new DateTime(now.Year, now.Month, now.Day, now.Hour, now.Minute, now.Second), _options.ClockTimeFormat, _options.BlockClockFormat);
            if (write == _written) return;
            _written = write;
            _face?.Update(now);
            if (_digits == null) return;
            ClockFormatOptions shows = ClockShows.Block(_options.ClockTimeFormat, _options.BlockClockFormat);
            _digits.Text = StatusClock.Digits(now, shows.Hours24);
            string tail = string.Join(" ", new[] { shows.Seconds ? StatusClock.Seconds(now) : null, shows.Hours24 ? null : StatusClock.HalfDay(now) }.Where(p => p != null));
            _tail.Text = tail.Length == 0 ? "" : " " + tail;
            // beside the face the column is too narrow for both on one line
            Line(_date, StatusClock.DateLine(now, shows, Look == BigClockLook.FaceAndDigits ? "\n" : " "));
            Line(_week, shows.WeekNumber ? AutoTranslate.Text(StatusClock.YearLine(now)) : "");   // written every second without a new size, so AutoTranslate misses it
            Line(_utc, StatusClock.UtcLine(now, shows.Hours24));
        }

        private static void Line(TextBlock line, string text)
        {
            line.Text = text;
            line.Visibility = text.Length == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        private void Build()
        {
            BigClockLook look = Look;
            BigClockFace face = StatusClock.ParseFace(_options.ClockFace);
            bool dial24 = _options.ClockDial24;
            string dial = StatusClock.ParseDial(_options.CommanderDial);
            bool classicDark = StatusClock.ParseOf(StatusClock.ClassicDials, _options.ClassicDial) == "Dark";
            bool plainDark = StatusClock.ParseOf(StatusClock.PlainDials, _options.PlainDial) == "Dark";
            string skeleton = StatusClock.ParseOf(StatusClock.SkeletonDials, _options.SkeletonDial);
            string key = look + "|" + face + "|" + dial24 + "|" + dial + "|" + classicDark + "|" + plainDark + "|" + skeleton;
            if (key == _built) return;
            _built = key;
            _written = default;
            _face = null;
            _digits = _tail = null;
            _date = _week = _utc = null;
            FrameworkElement MakeFace(double size)
            {
                FrameworkElement made = face switch
                {
                    BigClockFace.Classic => new WatchFace(size, classicDark ? WatchKind.ClassicDark : WatchKind.Classic, dial24, dial),
                    BigClockFace.Commander => new WatchFace(size, WatchKind.Commander, dial24, dial),
                    BigClockFace.Skeleton => new WatchFace(size, WatchKind.Skeleton, dial24, skeleton),
                    BigClockFace.Minimal => new MinimalFace(size),
                    _ => new PlainFace(size, dial24, plainDark)
                };
                MakeFaceClickable(made);
                _face = (IBigFace)made;
                return made;
            }

            switch (look)
            {
                case BigClockLook.FaceOnly:
                    FrameworkElement only = MakeFace(190);
                    only.HorizontalAlignment = HorizontalAlignment.Center;
                    only.VerticalAlignment = VerticalAlignment.Center;
                    Child = only;
                    break;
                case BigClockLook.DigitsOnly:
                    Child = TimeColumn(64, 24, 12, TextAlignment.Center);
                    break;
                default:
                {
                    // The face on the left, the time on its right with the date, week and UTC under it (the owner, 14 Dec 2026:
                    // "Clock face should not be centered, but display the digital time on the right side and info box
                    // beneath, like it was"; the 13 Dec split put the face over the time). The face is 128 (was 180) and
                    // the time 34, so both fit the 320 DIP content beside the rail (2789C). The Minimal face too.
                    var row = new DockPanel { VerticalAlignment = VerticalAlignment.Center, LastChildFill = true };
                    FrameworkElement round = MakeFace(128);
                    round.Margin = new Thickness(0, 0, 12, 0);
                    round.VerticalAlignment = VerticalAlignment.Center;
                    DockPanel.SetDock(round, Dock.Left);
                    row.Children.Add(round);
                    row.Children.Add(TimeColumn(34, 15, 6, TextAlignment.Left));
                    Child = row;
                    break;
                }
            }
        }

        /// <summary>The big digits with the small, muted seconds after them on one baseline, and the lines under them.</summary>
        private StackPanel TimeColumn(double size, double tailSize, double gap, TextAlignment align)
        {
            var column = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
            // two runs of one line of text share its baseline, so the seconds stand on the digits' line
            var row = new TextBlock { TextAlignment = align, Background = Brushes.Transparent };
            _digits = new Run { FontSize = size, FontWeight = FontWeights.Light };
            _tail = new Run { FontSize = tailSize };
            _tail.SetResourceReference(TextElement.ForegroundProperty, "RodaBarMuted");
            row.Inlines.Add(_digits);
            row.Inlines.Add(_tail);
            if (_timeClicked != null)
            {
                row.Cursor = Cursors.Hand;
                row.HorizontalAlignment = align == TextAlignment.Center ? HorizontalAlignment.Center : HorizontalAlignment.Left;
                row.MouseLeftButtonUp += (s, e) => { e.Handled = true; _timeClicked(row); };
                row.MouseRightButtonUp += (s, e) => { e.Handled = true; _timeRightClicked(row); };
            }
            column.Children.Add(row);
            column.Children.Add(_date = Under(13, false, new Thickness(0, gap, 0, 0), align));
            column.Children.Add(_week = Under(11, true, new Thickness(0, 1, 0, 0), align));
            column.Children.Add(_utc = Under(11, true, new Thickness(0, 1, 0, 0), align));
            return column;
        }

        private static TextBlock Under(double size, bool muted, Thickness margin, TextAlignment align)
        {
            var t = new TextBlock { FontSize = size, Margin = margin, TextAlignment = align, TextWrapping = TextWrapping.Wrap };
            if (muted) t.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
            return t;
        }

        /// <summary>A click on the round face opens its menu (the owner, 9 Dec 2026: "clicking on the clock face would be a
        /// better place to configure it"): the face, the 24-hour dial and, for the Commander, the dial's colour. The same
        /// choices as Settings, Status panel; a choice shows at once. A right click opens it too (the owner, 13 Dec 2026:
        /// "both, left and right click. for now").</summary>
        private void MakeFaceClickable(FrameworkElement face)
        {
            if (face is Canvas canvas) canvas.Background = Brushes.Transparent;   // a click anywhere on the face
            face.Cursor = Cursors.Hand;
            MouseButtonEventHandler open = (s, e) =>
            {
                ShowFaceMenu(face);
                e.Handled = true;
            };
            face.MouseLeftButtonUp += open;
            face.MouseRightButtonUp += open;
        }

        private void ShowFaceMenu(FrameworkElement face)
        {
            // The owner, 9 Dec 2026: every face is treated alike: its dials are in a side menu, and choosing a dial also
            // chooses that face. The tick is on the face in use and, in its side menu, on its dial.
            var menu = new ContextMenu { PlacementTarget = face, Placement = System.Windows.Controls.Primitives.PlacementMode.Bottom };
            BigClockFace current = StatusClock.ParseFace(_options.ClockFace);

            MenuItem Face(BigClockFace f, string[] dials, string inUse, Action<string> setDial)
            {
                var item = new FaceLine { Header = f.ToString(), IsChecked = f == current };
                foreach (string name in dials)
                {
                    string pick = name;
                    var sub = new MenuItem { Header = pick, IsChecked = f == current && pick == inUse };
                    sub.Click += (s, e) =>
                    {
                        setDial(pick);
                        _options.ClockFace = f.ToString();
                        Update(DateTime.Now);   // built and set to the time at once
                    };
                    item.Items.Add(sub);
                }
                return item;
            }

            menu.Items.Add(Face(BigClockFace.Plain, StatusClock.PlainDials, StatusClock.ParseOf(StatusClock.PlainDials, _options.PlainDial), v => _options.PlainDial = v));
            menu.Items.Add(Face(BigClockFace.Classic, StatusClock.ClassicDials, StatusClock.ParseOf(StatusClock.ClassicDials, _options.ClassicDial), v => _options.ClassicDial = v));
            menu.Items.Add(Face(BigClockFace.Commander, StatusClock.CommanderDials, StatusClock.ParseDial(_options.CommanderDial), v => _options.CommanderDial = v));
            menu.Items.Add(Face(BigClockFace.Skeleton, StatusClock.SkeletonDials, StatusClock.ParseOf(StatusClock.SkeletonDials, _options.SkeletonDial), v => _options.SkeletonDial = v));
            var minimal = new FaceLine { Header = BigClockFace.Minimal.ToString(), IsChecked = current == BigClockFace.Minimal };   // it has no dials
            minimal.Click += (s, e) => { _options.ClockFace = BigClockFace.Minimal.ToString(); Update(DateTime.Now); };
            menu.Items.Add(minimal);
            menu.Items.Add(new Separator());
            var dial24 = new FaceLine { Header = "24-hour dial", IsCheckable = true, IsChecked = _options.ClockDial24 };
            dial24.OnTick(() => { _options.ClockDial24 = dial24.IsChecked; Update(DateTime.Now); });
            menu.Items.Add(dial24);
            MenuKeyboard.Take(this);
            menu.IsOpen = true;
        }

        /// <summary>A line of the face menu. While another line's dials are open it waits until the pointer rests on it, as
        /// the menu bar's buttons do: the way to a dial crosses the lines below, and with Windows' menu delay at 0 each of
        /// them closed the dials at once (22 Dec 2026).</summary>
        internal sealed class FaceLine : MenuItem
        {
            private readonly DispatcherTimer _rest = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };

            public FaceLine()
            {
                SetResourceReference(StyleProperty, typeof(MenuItem));   // the theme's style is found by the exact type only
                _rest.Tick += (s, e) =>
                {
                    _rest.Stop();
                    base.OnMouseEnter(new MouseEventArgs(Mouse.PrimaryDevice, Environment.TickCount) { RoutedEvent = Mouse.MouseEnterEvent });
                };
            }

            protected override void OnMouseEnter(MouseEventArgs e)
            {
                if (((ItemsControl)Parent).Items.OfType<FaceLine>().Any(l => l != this && l.IsSubmenuOpen)) _rest.Start();
                else base.OnMouseEnter(e);
            }

            protected override void OnMouseLeave(MouseEventArgs e)
            {
                _rest.Stop();
                if (!IsSubmenuOpen) base.OnMouseLeave(e);   // open dials stay until another line is rested on
            }
        }
    }
}
