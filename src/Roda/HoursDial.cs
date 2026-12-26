// Roda addition (new file, 23 Dec 2026). Licensed under the Apache License 2.0. Desktop build only.
// A Garrio group's active hours as a round 24-hour clock, 0 at the top: the arc is when it is active. Large in the Groups
// window, where each end is dragged or moved with the arrow keys; as a thin ring around the group's icon on the strip.

using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Roda.Common;
using Roda.Common.Garrio;
using Roda.Common.Localization;

namespace Roda
{
    internal sealed class HoursDial : Canvas
    {
        private const double Across = 172, Radius = 74;
        private const int Day = 24 * 60, Step = 15;

        private readonly SomeRoomModel.Area _area;
        private readonly Path _arc;
        private readonly Thumb _from, _to;

        /// <summary>An end moved: the hours are set, not yet kept.</summary>
        public event Action Moved;
        /// <summary>The end is let go.</summary>
        public event Action Settled;

        public HoursDial(SomeRoomModel.Area area)
        {
            _area = area;
            Width = Height = Across;
            Centred(Round(2 * Radius + 20, "SettingsTextBoxBackground", "RodaBarLine", 1), Across / 2, Across / 2);
            var track = Round(2 * Radius, null, "RodaBarLine", 7);
            track.Opacity = 0.35;
            Centred(track, Across / 2, Across / 2);
            Children.Add(_arc = Arc(7, "RodaBarAmber"));
            for (int hour = 0; hour < 24; hour++)
            {
                Point outer = At(hour * 60, Radius - 10, Across / 2), inner = At(hour * 60, Radius - (hour % 6 == 0 ? 17 : 13), Across / 2);
                var mark = new Line { X1 = outer.X, Y1 = outer.Y, X2 = inner.X, Y2 = inner.Y, StrokeThickness = 1 };
                mark.SetResourceReference(Shape.StrokeProperty, "RodaBarLine");
                Children.Add(mark);
                if (hour % 6 != 0) continue;
                var number = new TextBlock { Text = hour.ToString(), FontSize = RodaFonts.NoteSize };
                number.SetResourceReference(TextBlock.ForegroundProperty, "RodaMuted");
                Point at = At(hour * 60, Radius - 27, Across / 2);
                Centred(number, at.X, at.Y);
            }
            Centred(IconSets.Icon(area.Icon), Across / 2, Across / 2);
            _from = Handle(false);
            _to = Handle(true);
            Place();
        }

        /// <summary>The group's icon in its ring, dimmed while it rests.</summary>
        public static FrameworkElement Ring(SomeRoomModel.Area area, bool active)
        {
            const double size = 36, radius = 17;
            var ring = new Grid { Width = size, Height = size };
            var track = Round(2 * radius, null, "RodaBarLine", 1);
            track.Opacity = 0.6;
            ring.Children.Add(track);
            var arc = Arc(2.2, active ? "RodaBarAmber" : "RodaBarLine");
            arc.Data = Hours(area, radius, size / 2);
            ring.Children.Add(arc);
            var icon = IconSets.Icon(area.Icon);
            if (!active) icon.Opacity = 0.45;
            ring.Children.Add(icon);
            return ring;
        }

        public static string Clock(int minute) => $"{minute / 60:00}:{minute % 60:00}";

        private Thumb Handle(bool end)
        {
            var round = new FrameworkElementFactory(typeof(Ellipse));
            round.SetResourceReference(Shape.FillProperty, "SettingsTextBoxBackground");
            round.SetResourceReference(Shape.StrokeProperty, "RodaBarAmber");
            round.SetBinding(Shape.StrokeThicknessProperty, new System.Windows.Data.Binding(nameof(Thumb.BorderThickness) + ".Left")
                { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
            var handle = new Thumb
            {
                Width = 17, Height = 17, Focusable = true, IsTabStop = true, FocusVisualStyle = null, Cursor = Cursors.Hand,
                BorderThickness = new Thickness(1.5), Template = new ControlTemplate(typeof(Thumb)) { VisualTree = round },
            };
            handle.GotKeyboardFocus += (s, e) => handle.BorderThickness = new Thickness(3);
            handle.LostKeyboardFocus += (s, e) => handle.BorderThickness = new Thickness(1.5);
            handle.DragStarted += (s, e) => handle.Focus();
            handle.DragDelta += (s, e) =>
            {
                Point p = Mouse.GetPosition(this);
                double turn = Math.Atan2(p.X - Across / 2, Across / 2 - p.Y) / (2 * Math.PI);
                Set(end, (int)Math.Round(turn * Day / Step) * Step);
            };
            handle.DragCompleted += (s, e) => Settled?.Invoke();
            handle.KeyDown += (s, e) =>
            {
                int by = e.Key is Key.Right or Key.Up ? Step : e.Key is Key.Left or Key.Down ? -Step : 0;
                if (by == 0) return;
                e.Handled = true;
                Set(end, (end ? _area.To : _area.From) + by);
                Settled?.Invoke();
            };
            Children.Add(handle);
            return handle;
        }

        private void Set(bool end, int minute)
        {
            minute = (minute % Day + Day) % Day;
            if (minute == (end ? _area.From : _area.To)) return;   // no hours at all
            if (end) _area.To = minute;
            else _area.From = minute;
            Place();
            Moved?.Invoke();
        }

        private void Place()
        {
            _arc.Data = Hours(_area, Radius, Across / 2);
            foreach (var (handle, minute, word) in new[] { (_from, _area.From, "Active from"), (_to, _area.To, "Active until") })
            {
                Point at = At(minute, Radius, Across / 2);
                SetLeft(handle, at.X - handle.Width / 2);
                SetTop(handle, at.Y - handle.Height / 2);
                System.Windows.Automation.AutomationProperties.SetName(handle, AutoTranslate.Text(word) + " " + Clock(minute));
            }
        }

        private void Centred(FrameworkElement what, double x, double y)
        {
            // Its size is known only once it is laid out
            what.SizeChanged += (s, e) => { SetLeft(what, x - what.ActualWidth / 2); SetTop(what, y - what.ActualHeight / 2); };
            Children.Add(what);
        }

        private static Ellipse Round(double across, string fill, string line, double thick)
        {
            var round = new Ellipse { Width = across + thick, Height = across + thick, StrokeThickness = thick };
            if (fill != null) round.SetResourceReference(Shape.FillProperty, fill);
            round.SetResourceReference(Shape.StrokeProperty, line);
            return round;
        }

        private static Path Arc(double thick, string line)
        {
            var arc = new Path { StrokeThickness = thick };
            arc.SetResourceReference(Shape.StrokeProperty, line);
            return arc;
        }

        private static Geometry Hours(SomeRoomModel.Area area, double radius, double centre)
        {
            var arc = new ArcSegment(At(area.To, radius, centre), new Size(radius, radius), 0,
                (area.To - area.From + Day) % Day > Day / 2, SweepDirection.Clockwise, true);
            return new PathGeometry(new[] { new PathFigure(At(area.From, radius, centre), new[] { arc }, false) });
        }

        private static Point At(int minute, double radius, double centre)
        {
            double turn = minute * 2 * Math.PI / Day;
            return new Point(centre + radius * Math.Sin(turn), centre - radius * Math.Cos(turn));
        }
    }
}
