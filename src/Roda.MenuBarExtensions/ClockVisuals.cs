using Roda.Clock;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.MenuBarExtensions
{
    // Roda addition (6 Dec 2026, 1907C, 1917A): the drawn faces. No colours of their own: every stroke and fill follows
    // the inherited text colour (the menu bar's or the menu's), which the theme sets.
    internal static class ClockInk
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
    internal sealed class RoundFace : Canvas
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

    /// <summary>The binary clock (1917A): one column per digit of hh mm [ss], four dots each (8-4-2-1, top to bottom);
    /// a dot that is off is faint.</summary>
    internal sealed class BinaryFace : Canvas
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
    /// named on hover), arrows and Today. Shown at the top of the clock's menu.</summary>
    internal sealed class ClockMonthView : StackPanel
    {
        private readonly Func<DateTime, IReadOnlyList<string>> _eventsOn;
        private readonly Func<WorkingWeek> _week;
        private readonly TextBlock _title = new TextBlock { FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center, TextAlignment = TextAlignment.Center, MinWidth = 130 };
        private readonly Grid _days = new Grid { Margin = new Thickness(0, 4, 0, 0) };
        private DateTime _month;

        private static readonly string[] DayHeads = { "Mo", "Tu", "We", "Th", "Fr", "Sa", "Su" };

        public ClockMonthView(Func<DateTime, IReadOnlyList<string>> eventsOn, Func<WorkingWeek> week)
        {
            _eventsOn = eventsOn;
            _week = week;
            Margin = new Thickness(8, 6, 8, 6);
            var head = new DockPanel { LastChildFill = true };
            var prev = Link("‹", () => Show(_month.AddMonths(-1)), "The month before");
            var next = Link("›", () => Show(_month.AddMonths(1)), "The month after");
            var today = Link("Today", () => Show(DateTime.Today), "Back to this month");
            DockPanel.SetDock(prev, Dock.Left);
            DockPanel.SetDock(today, Dock.Right);
            DockPanel.SetDock(next, Dock.Right);
            head.Children.Add(prev);
            head.Children.Add(today);
            head.Children.Add(next);
            head.Children.Add(_title);
            Children.Add(head);

            for (int c = 0; c < 8; c++) _days.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(c == 0 ? 30 : 28) });
            for (int r = 0; r < 7; r++) _days.RowDefinitions.Add(new RowDefinition { Height = new GridLength(r == 0 ? 18 : 22) });
            Children.Add(_days);
            Show(DateTime.Today);
        }

        private static TextBlock Link(string text, Action click, string tip)
        {
            var t = new TextBlock { Text = text, Padding = new Thickness(7, 1, 7, 2), Cursor = System.Windows.Input.Cursors.Hand, ToolTip = tip, VerticalAlignment = VerticalAlignment.Center, FontSize = text.Length == 1 ? 15 : 12 };
            t.MouseLeftButtonUp += (s, e) => { click(); e.Handled = true; };
            t.MouseEnter += (s, e) => t.TextDecorations = TextDecorations.Underline;
            t.MouseLeave += (s, e) => t.TextDecorations = null;
            return t;
        }

        public void Show(DateTime anyDayOfMonth)
        {
            _month = new DateTime(anyDayOfMonth.Year, anyDayOfMonth.Month, 1);
            _title.Text = ClockCalendars.GregorianMonth(_month.Month) + " " + _month.Year;
            _days.Children.Clear();

            Add(new TextBlock { Text = "Wk", Opacity = 0.55, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center }, 0, 0);
            for (int i = 0; i < 7; i++)
                Add(new TextBlock { Text = DayHeads[i], Opacity = 0.7, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center }, 0, i + 1);

            int offset = ((int)_month.DayOfWeek + 6) % 7;   // Monday first
            DateTime first = _month.AddDays(-offset);
            DateTime today = DateTime.Today;
            WorkingWeek week = _week();
            for (int r = 0; r < 6; r++)
            {
                DateTime monday = first.AddDays(r * 7);
                Add(new TextBlock { Text = IsoWeek.Of(monday).ToString(), Opacity = 0.55, FontSize = 11, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center }, r + 1, 0);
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
            cell.Children.Add(number);
            if (d == today)
                cell.Children.Add(new Rectangle { RadiusX = 3, RadiusY = 3, StrokeThickness = 1, Margin = new Thickness(1) }.Ink());
            if (events.Count > 0)
                cell.Children.Add(new Ellipse { Width = 3, Height = 3, VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 0, 0, 1) }.Ink(stroke: false, fill: true));

            var tip = new List<string> { d.ToString("dddd d MMMM yyyy", System.Globalization.CultureInfo.InvariantCulture) };
            if (holiday != null) tip.Add(holiday);
            tip.AddRange(events);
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
