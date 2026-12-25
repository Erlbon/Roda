using Roda.Clock;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.ActionCentre
{
    public static class BigFaceGlide
    {
        /// <summary>Sets the face pace times a second while it is on screen, so that its hands glide (the owner, 9 Dec 2026:
        /// "why do the hands move like on a $10 timex"). Not at every frame the screen draws: that cost a quarter of a
        /// processor core (measured 9 Dec 2026). The tip of a second hand moves under a tenth of the face's width a
        /// second, so it glides as smoothly this way; the angles come from the clock, so an uneven tick does not show.
        /// The timer runs only while the face is visible (14 Dec 2026, W10): it ran from Loaded to Unloaded, so a face in
        /// the closed panel, the month view or a folded block still woke Roda 20 times a second.</summary>
        public static void GlideAt<T>(this T face, double pace) where T : FrameworkElement, IBigFace
        {
            var timer = new System.Windows.Threading.DispatcherTimer(System.Windows.Threading.DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(1000.0 / pace) };
            timer.Tick += (s, e) => face.Update(DateTime.Now);
            face.IsVisibleChanged += (s, e) =>
            {
                if (face.IsVisible) timer.Start(); else timer.Stop();
            };
        }
    }

    // Roda addition (6 Dec 2026, 1907C, 1917A): the drawn faces. No colours of their own: every stroke and fill follows
    // the inherited text colour (the menu bar's or the menu's), which the theme sets.
    // Roda change (9 Dec 2026, 2546A): moved here from Roda.MenuBarExtensions, so the clock's menu and the status
    // panel's block share the same drawings (Roda.MenuBarExtensions references this project, not the other way).
    public static class ClockInk
    {
        /// <summary>Binds a shape's stroke and fill to the text colour it inherits.</summary>
        public static T Ink<T>(this T shape, bool stroke = true, bool fill = false) where T : Shape
        {
            var b = new Binding { Path = new PropertyPath(TextElement.ForegroundProperty), RelativeSource = RelativeSource.Self };
            if (stroke) shape.SetBinding(Shape.StrokeProperty, b);
            if (fill) shape.SetBinding(Shape.FillProperty, b);
            return shape;
        }
    }

    /// <summary>A small round face with hour, minute and (when large enough) second hands.</summary>
    public sealed class RoundFace : Canvas
    {
        private readonly Line _hour, _minute, _second;
        private readonly double _size;

        public RoundFace(double size, bool seconds)
        {
            _size = size;
            Width = Height = size;
            double thick = size < 24 ? 1.3 : 1.6;
            Children.Add(new Ellipse { Width = size - 1, Height = size - 1, StrokeThickness = thick }.Ink());
            Canvas.SetLeft(Children[0], 0.5);
            Canvas.SetTop(Children[0], 0.5);
            if (size >= 32)
            {
                // the twelve marks, inside the rim
                for (int i = 0; i < 12; i++)
                {
                    double a = i * Math.PI / 6, r1 = size / 2 - 2.5, r2 = size / 2 - (i % 3 == 0 ? 6 : 4.5);
                    Children.Add(new Line
                    {
                        X1 = size / 2 + r1 * Math.Sin(a), Y1 = size / 2 - r1 * Math.Cos(a),
                        X2 = size / 2 + r2 * Math.Sin(a), Y2 = size / 2 - r2 * Math.Cos(a), StrokeThickness = 1
                    }.Ink());
                }
            }
            _hour = Hand(size * 0.25, thick + 0.4);
            _minute = Hand(size * 0.38, thick);
            if (seconds && size >= 32)
            {
                _second = Hand(size * 0.42, 0.8);
                _second.Opacity = 0.6;
            }
            SnapsToDevicePixels = false;
        }

        private Line Hand(double length, double thickness)
        {
            var l = new Line { X1 = _size / 2, Y1 = _size / 2, StrokeThickness = thickness, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, Tag = length }.Ink();
            Children.Add(l);
            return l;
        }

        public void Update(DateTime t)
        {
            double minutes = t.TimeOfDay.TotalMinutes;
            Point(_hour, (minutes / 60.0 % 12) / 12.0);
            Point(_minute, minutes % 60 / 60.0);
            if (_second != null) Point(_second, t.Second / 60.0);
        }

        private void Point(Line hand, double turn)
        {
            double a = turn * 2 * Math.PI, len = (double)hand.Tag;
            hand.X2 = _size / 2 + len * Math.Sin(a);
            hand.Y2 = _size / 2 - len * Math.Cos(a);
        }
    }

    /// <summary>The status panel's big round face, "Plain" (2548C, 9 Dec 2026): a rim, twelve marks (the four main
    /// ones longer and stronger), hour and minute hands with a short tail, and a second hand and hub in the theme's
    /// highlight. It follows the theme (2557A): the ink is the inherited text colour, the lesser marks RodaBarMuted,
    /// the second hand RodaBarAmber. Drawn on a 140 grid, as the mockup's, and scaled to the size asked for.</summary>
    public sealed class PlainFace : Canvas, IBigFace
    {
        private const double Box = 140, Mid = 70;
        private readonly bool _h24;
        private readonly RotateTransform _hour = new RotateTransform(0, Mid, Mid), _minute = new RotateTransform(0, Mid, Mid), _second = new RotateTransform(0, Mid, Mid);

        public PlainFace(double size, bool h24 = false, bool dark = false)
        {
            Width = Height = Box;
            LayoutTransform = new ScaleTransform(size / Box, size / Box);
            UseLayoutRounding = false;   // rounding to whole pixels bent the round rim (the owner, 9 Dec 2026: "is this wobbly?")
            SnapsToDevicePixels = false;
            {
                // "Dark" (the owner, 9 Dec 2026): a dark dial with light ink in every theme; "Light": a light grey dial
                // with dark ink in every theme. The Plain face no longer follows the theme (the owner, 9 Dec 2026: "follow
                // the theme is not important here"). The colours the drawing asks the theme for are answered here
                // instead, and the ink is the text colour this face hands down.
                Resources["RodaBarMuted"] = new SolidColorBrush(dark ? Color.FromRgb(0x8A, 0x93, 0xA5) : Color.FromRgb(0x6A, 0x72, 0x82));
                Resources["RodaBarAmber"] = new SolidColorBrush(dark ? Color.FromRgb(0xE8, 0xA3, 0x3D) : Color.FromRgb(0xC2, 0x6F, 0x0E));
                TextElement.SetForeground(this, new SolidColorBrush(dark ? Color.FromRgb(0xE6, 0xE9, 0xEE) : Color.FromRgb(0x1F, 0x24, 0x30)));
                var back = new Ellipse { Width = 134, Height = 134, Fill = new SolidColorBrush(dark ? Color.FromRgb(0x1B, 0x20, 0x2B) : Color.FromRgb(0xE2, 0xE4, 0xE9)) };
                SetLeft(back, 3);
                SetTop(back, 3);
                Children.Add(back);
            }

            var rim = new Ellipse { Width = 132, Height = 132, StrokeThickness = 1.5 }.Ink();
            rim.Stroke = new SolidColorBrush(dark ? Color.FromRgb(0x0E, 0x11, 0x17) : Color.FromRgb(0x9A, 0xA0, 0xAC));   // a darker edge, not a light ring
            SetLeft(rim, 4);
            SetTop(rim, 4);
            Children.Add(rim);
            _h24 = h24;
            int ticks = h24 ? 24 : 12;
            for (int i = 0; i < ticks; i++)
            {
                bool main = i % (ticks / 4) == 0;
                double a = i * 2 * Math.PI / ticks, r1 = 62, r2 = main ? 52 : 56;
                var mark = new Line
                {
                    X1 = Mid + r1 * Math.Sin(a), Y1 = Mid - r1 * Math.Cos(a),
                    X2 = Mid + r2 * Math.Sin(a), Y2 = Mid - r2 * Math.Cos(a), StrokeThickness = main ? 2 : 1.2
                };
                if (main) mark.Ink();
                else mark.SetResourceReference(Shape.StrokeProperty, "RodaBarMuted");
                Children.Add(mark);
            }
            if (h24)
            {
                // 2554A, 2555A: 24 at the top, then 6, 12 and 18 round the dial
                string[] hours = { "24", "6", "12", "18" };
                for (int k = 0; k < 4; k++)
                {
                    double a = k * Math.PI / 2;
                    var label = new TextBlock { Text = hours[k], FontSize = Roda.Common.RodaFonts.SmallSize, FontFamily = Roda.Common.RodaFonts.Small, Width = 30, Height = 18, TextAlignment = TextAlignment.Center };
                    label.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarMuted");
                    SetLeft(label, Mid + 42 * Math.Sin(a) - 15);
                    SetTop(label, Mid - 42 * Math.Cos(a) - 9);
                    Children.Add(label);
                }
            }
            Children.Add(Hand(34, 6, 3.5, _hour).Ink());
            Children.Add(Hand(52, 8, 2.2, _minute).Ink());
            Line second = Hand(56, 14, 1.2, _second);
            second.SetResourceReference(Shape.StrokeProperty, "RodaBarAmber");
            Children.Add(second);
            var hub = new Ellipse { Width = 6, Height = 6 };
            hub.SetResourceReference(Shape.FillProperty, "RodaBarAmber");
            SetLeft(hub, Mid - 3);
            SetTop(hub, Mid - 3);
            Children.Add(hub);
        }

        private static Line Hand(double length, double tail, double thickness, RotateTransform turn) => new Line
        {
            X1 = Mid, Y1 = Mid + tail, X2 = Mid, Y2 = Mid - length, StrokeThickness = thickness,
            StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, RenderTransform = turn
        };

        public void Update(DateTime t)
        {
            var (hour, minute, second) = StatusClock.HandAngles(t, _h24);
            _hour.Angle = hour;
            _minute.Angle = minute;
            _second.Angle = second;
        }
    }

    /// <summary>The status panel's "Minimal" big face (13 Dec 2026, the mockup the owner liked): a thin ring, an hour and a
    /// minute hand and a centre point; no marks or numerals. The seconds are a short red line that goes round on the
    /// inside of the ring (the owner, 13 Dec 2026), gliding as the watch faces' hands do. It follows the theme: the dial
    /// is RodaBarDial, the ring RodaBarMuted, the hands the inherited text colour. Drawn on the mockup's 120 grid.</summary>
    public sealed class MinimalFace : Canvas, IBigFace
    {
        private const double Box = 120, Mid = 60;
        private readonly RotateTransform _hour = new RotateTransform(0, Mid, Mid), _minute = new RotateTransform(0, Mid, Mid), _second = new RotateTransform(0, Mid, Mid);

        public MinimalFace(double size)
        {
            Width = Height = Box;
            LayoutTransform = new ScaleTransform(size / Box, size / Box);
            UseLayoutRounding = false;   // rounding to whole pixels bends the round rim, as on PlainFace
            var rim = new Ellipse { Width = Box, Height = Box, StrokeThickness = 2 };
            rim.SetResourceReference(Shape.FillProperty, "RodaBarDial");
            rim.SetResourceReference(Shape.StrokeProperty, "RodaBarMuted");
            Children.Add(rim);
            // from the ring's inner edge inwards, short of the minute hand's reach
            Children.Add(new Line
            {
                X1 = Mid, Y1 = Mid - 59, X2 = Mid, Y2 = Mid - 49, StrokeThickness = 2.5, StrokeEndLineCap = PenLineCap.Round,
                Stroke = new SolidColorBrush(Color.FromRgb(0xCF, 0x2A, 0x2A)), RenderTransform = _second
            });
            Children.Add(Hand(34, _hour));
            Children.Add(Hand(41, _minute));
            var centre = new Ellipse { Width = 5, Height = 5 }.Ink(stroke: false, fill: true);
            SetLeft(centre, Mid - 2.5);
            SetTop(centre, Mid - 2.5);
            Children.Add(centre);
            this.GlideAt(WatchFace.HandPace);
        }

        private static Line Hand(double length, RotateTransform turn) => new Line
        {
            X1 = Mid, Y1 = Mid, X2 = Mid, Y2 = Mid - length, StrokeThickness = 2,
            StrokeEndLineCap = PenLineCap.Round, RenderTransform = turn
        }.Ink();

        public void Update(DateTime t)
        {
            var (hour, minute, second) = StatusClock.HandAngles(t, sweep: true);
            _hour.Angle = hour;
            _minute.Angle = minute;
            _second.Angle = second;
        }
    }

    /// <summary>The binary clock (1917A): one column per digit of hh mm [ss], four dots each (8-4-2-1, top to bottom);
    /// a dot that is off is faint.</summary>
    public sealed class BinaryFace : Canvas
    {
        private readonly List<Ellipse> _dots = new List<Ellipse>();
        private readonly bool _seconds;

        public BinaryFace(double dot, bool seconds)
        {
            _seconds = seconds;
            int cols = seconds ? 6 : 4;
            double gap = Math.Max(1, dot / 3), pairGap = dot;
            for (int c = 0; c < cols; c++)
            {
                double x = c * (dot + gap) + c / 2 * pairGap;
                for (int r = 0; r < 4; r++)
                {
                    var e = new Ellipse { Width = dot, Height = dot, StrokeThickness = 0.8 }.Ink(stroke: true, fill: true);
                    Canvas.SetLeft(e, x);
                    Canvas.SetTop(e, r * (dot + gap));
                    Children.Add(e);
                    _dots.Add(e);
                }
            }
            Width = cols * (dot + gap) - gap + (cols - 1) / 2 * pairGap;
            Height = 4 * (dot + gap) - gap;
        }

        public void Update(DateTime t)
        {
            IReadOnlyList<bool[]> cols = ClockFaces.BinaryColumns(t, _seconds);
            for (int c = 0; c < cols.Count; c++)
            {
                for (int r = 0; r < 4; r++)
                {
                    _dots[c * 4 + r].Opacity = cols[c][r] ? 1 : 0.22;
                }
            }
        }
    }

    /// <summary>Roda's month view (1909B): week numbers, Norway's public holidays (bold), days of the .ics files (a dot,
    /// named on hover), arrows and Today. Shown at the top of the clock's menu, and (9 Dec 2026, 2546A, 2547A) in the
    /// status panel's block: there it fills the block's width, today is a filled square in the theme's highlight, and
    /// a click on a day names what is on it in a line under the month.</summary>
    public sealed class ClockMonthView : StackPanel
    {
        private readonly Func<DateTime, IReadOnlyList<string>> _eventsOn;
        private readonly Func<WorkingWeek> _week;
        private readonly Func<DateTime, IReadOnlyList<string>> _tasksOn;
        private readonly bool _inPanel;
        private readonly TextBlock _title = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center, MinWidth = 130 };
        private readonly Grid _days = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        private DateTime _month;

        private static readonly string[] DayHeads = { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" };

        /// <param name="inPanel">The status panel's look (see the class); false is the clock's menu, as before.</param>
        /// <param name="tasksOn">2552B (9 Dec 2026): the open tasks due on a day; such a day gets a short line in the
        /// highlight colour under its number, and the tasks are named on hover and on a click. Null = no tasks.</param>
        public ClockMonthView(Func<DateTime, IReadOnlyList<string>> eventsOn, Func<WorkingWeek> week, bool inPanel = false,
            Func<DateTime, IReadOnlyList<string>> tasksOn = null)
        {
            _tasksOn = tasksOn ?? (day => new string[0]);
            _eventsOn = eventsOn;
            _week = week;
            _inPanel = inPanel;
            Margin = inPanel ? new Thickness(0) : new Thickness(8, 6, 8, 6);
            var head = new DockPanel { LastChildFill = true };
            var prev = Link("‹", () => Show(_month.AddMonths(-1)), "The month before");
            var next = Link("›", () => Show(_month.AddMonths(1)), "The month after");
            var today = Link("Today", () => Show(DateTime.Today), "Back to this month");
            if (inPanel) today.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarAmber");
            DockPanel.SetDock(prev, Dock.Left);
            DockPanel.SetDock(today, Dock.Right);
            DockPanel.SetDock(next, inPanel ? Dock.Left : Dock.Right);
            head.Children.Add(prev);
            if (inPanel)
            {
                // the mockup's order: ‹ December 2026 ›, then Today at the far right
                _title.HorizontalAlignment = HorizontalAlignment.Left;
                DockPanel.SetDock(_title, Dock.Left);
                head.LastChildFill = false;
                head.Children.Add(_title);
                head.Children.Add(next);
                head.Children.Add(today);
            }
            else
            {
                head.Children.Add(today);
                head.Children.Add(next);
                head.Children.Add(_title);
            }
            Children.Add(head);

            for (int c = 0; c < 8; c++)
                _days.ColumnDefinitions.Add(new ColumnDefinition { Width = inPanel ? (c == 0 ? new GridLength(34) : new GridLength(1, GridUnitType.Star)) : new GridLength(c == 0 ? 30 : 28) });
            for (int r = 0; r < 7; r++) _days.RowDefinitions.Add(new RowDefinition { Height = new GridLength(r == 0 ? 18 : 22) });
            Children.Add(_days);
            Show(DateTime.Today);
        }

        private static TextBlock Link(string text, Action click, string tip)
        {
            var t = new TextBlock { Text = text, Padding = new Thickness(7, 1, 7, 2), Cursor = System.Windows.Input.Cursors.Hand, ToolTip = tip, VerticalAlignment = VerticalAlignment.Center, FontSize = text.Length == 1 ? Roda.Common.RodaFonts.LargeSize : Roda.Common.RodaFonts.NoteSize };
            t.MouseLeftButtonUp += (s, e) => { click(); e.Handled = true; };
            t.MouseEnter += (s, e) => t.TextDecorations = TextDecorations.Underline;
            t.MouseLeave += (s, e) => t.TextDecorations = null;
            Roda.Common.IconFrame.MakeKeyboardButton(t, click, tip ?? text, focused => t.TextDecorations = focused ? TextDecorations.Underline : null);
            return t;
        }

        /// <summary>Draws the month shown again (the tasks changed).</summary>
        public void Refresh() => Show(_month);

        /// <summary>The month's height: the height every page of the status block takes, so the
        /// block does not change size when the page does.</summary>
        public double RowsHeight(double width)
        {
            var self = Visibility;
            Visibility = Visibility.Visible;
            Measure(new Size(width, double.PositiveInfinity));
            double height = DesiredSize.Height;
            Visibility = self;
            InvalidateMeasure();
            return height;
        }

        public void Show(DateTime anyDayOfMonth)
        {
            _month = new DateTime(anyDayOfMonth.Year, anyDayOfMonth.Month, 1);
            _title.Text = _month.ToString("MMMM yyyy", StatusClock.Culture);
            _days.Children.Clear();

            Add(new TextBlock { Text = "Wk", Opacity = 0.55, FontSize = Roda.Common.RodaFonts.SmallSize, FontFamily = Roda.Common.RodaFonts.Small, HorizontalAlignment = HorizontalAlignment.Center }, 0, 0);
            for (int i = 0; i < 7; i++)
            {
                var dayHead = new TextBlock { Text = AutoTranslate.Text(DayHeads[i]), Opacity = 0.7, FontSize = Roda.Common.RodaFonts.SmallSize, FontFamily = Roda.Common.RodaFonts.Small, HorizontalAlignment = HorizontalAlignment.Center };
                AutoTranslate.SetKeep(dayHead, true);   // Norwegian for We and Th is On and To: AutoTranslate takes those for English
                Add(dayHead, 0, i + 1);
            }

            int offset = ((int)_month.DayOfWeek + 6) % 7;   // Monday first
            DateTime first = _month.AddDays(-offset);
            DateTime today = DateTime.Today;
            WorkingWeek week = _week();
            for (int r = 0; r < 6; r++)
            {
                DateTime monday = first.AddDays(r * 7);
                Add(new TextBlock { Text = IsoWeek.Of(monday).ToString(), Opacity = 0.55, FontSize = Roda.Common.RodaFonts.SmallSize, FontFamily = Roda.Common.RodaFonts.Small, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, r + 1, 0);
                for (int c = 0; c < 7; c++)
                {
                    DateTime d = monday.AddDays(c);
                    Add(DayCell(d, today, week), r + 1, c + 1);
                }
            }
        }

        private FrameworkElement DayCell(DateTime d, DateTime today, WorkingWeek week)
        {
            string holiday = NorwayHolidays.NameOf(d);
            IReadOnlyList<string> events = _eventsOn(d);
            var cell = new Grid();
            var number = new TextBlock
            {
                Text = d.Day.ToString(), HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
                FontWeight = holiday != null ? FontWeights.Bold : FontWeights.Normal
            };
            if (d.Month != _month.Month) cell.Opacity = 0.35;
            else if (holiday == null && week != null && week.FreeDays.Contains(d.DayOfWeek)) number.Opacity = 0.75;   // a holiday stays full and bold
            if (d == today && _inPanel)
            {
                // the status panel: a filled square in the highlight, the number in the panel's back colour
                var square = new Roda.Common.DecoBorder { CornerRadius = new CornerRadius(5), Width = 24, Height = 22 };
                square.SetResourceReference(Border.BackgroundProperty, "RodaBarAmber");
                cell.Children.Add(square);
                number.FontWeight = FontWeights.SemiBold;
                number.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarBack");
            }
            cell.Children.Add(number);
            if (d == today && !_inPanel)
            {
                var outline = new Roda.Common.DecoBorder { CornerRadius = new CornerRadius(3), BorderThickness = new Thickness(1), Margin = new Thickness(1) };
                outline.SetBinding(Border.BorderBrushProperty, new Binding { Path = new PropertyPath(TextElement.ForegroundProperty), RelativeSource = RelativeSource.Self });
                cell.Children.Add(outline);
            }
            IReadOnlyList<string> tasks = _tasksOn(d);
            if (tasks.Count > 0)
            {
                // 2552B: a task is due that day: a short line in the highlight under the number (on today's filled
                // square, in the number's colour). It takes the place of the events' dot; the hover names both.
                var due = new Rectangle { Width = 9, Height = 2, RadiusX = 1, RadiusY = 1, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 1) };
                due.SetResourceReference(Shape.FillProperty, d == today && _inPanel ? "RodaBarBack" : "RodaBarAmber");
                cell.Children.Add(due);
            }
            else if (events.Count > 0)
                cell.Children.Add(new Ellipse { Width = 3, Height = 3, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 1) }.Ink(stroke: false, fill: true));

            var named = new List<string>(events);
            named.AddRange(tasks);
            var tip = new List<string> { d.ToString("dddd d MMMM yyyy", StatusClock.Culture) };
            if (holiday != null) tip.Add(holiday);
            tip.AddRange(named);
            cell.ToolTip = string.Join("\n", tip);
            cell.Background = System.Windows.Media.Brushes.Transparent;   // hit-testable for the tooltip
            return cell;
        }

        private void Add(UIElement e, int row, int col)
        {
            Grid.SetRow(e, row);
            Grid.SetColumn(e, col);
            _days.Children.Add(e);
        }
    }
}
