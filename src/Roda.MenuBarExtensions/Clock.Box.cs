using Roda.ActionCentre;
using Roda.Clock;
using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Shapes;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    // Roda addition (6 Dec 2026, 1916A over 1908A): ONE popup beneath the clock. It opens when the pointer rests on the
    // clock; the box's lines (faces and counts switched "In the box", today's other-calendar date) are at the top, the
    // hover card (full date, week, day of the year, UTC, signed in, world clocks) under them. The pin in its corner
    // keeps it open. It keeps clear of the right-most 150 px of the screen (a maximised window's buttons) and never
    // shows over a full-screen program. Colours: the menu's own brushes (the theme's).
    public partial class Clock
    {
        private const double ClearOfRight = 150;

        private Popup _box;
        private Border _boxBorder;
        private StackPanel _boxLines;
        private Path _pinGlyph;
        private static readonly Geometry PinOut = Geometry.Parse("F1 M7.91,1.49 L7.27,2.65 L7.23,4.1 L7.78,5.65 L8.88,7.12 L10.35,8.22 L11.9,8.77 L13.35,8.73 L14.51,8.09 L15.17,6.92 L15.2,5.47 L14.65,3.92 L13.55,2.45 L12.08,1.35 L10.53,0.8 L9.08,0.83 L7.91,1.49 Z M14.51,8.09 L13.35,8.73 L11.9,8.77 L10.35,8.22 L8.88,7.12 L7.78,5.65 L7.23,4.1 L7.27,2.65 L7.91,1.49 L6.79,2.61 L6.15,3.77 L6.11,5.22 L6.66,6.77 L7.76,8.24 L9.23,9.34 L10.78,9.89 L12.23,9.85 L13.39,9.21 L14.51,8.09 Z M9.28,9.36 L9.23,9.34 L7.76,8.24 L6.66,6.77 L6.64,6.72 L5.97,7.39 L5.7,8.43 L6.36,9.64 L7.57,10.3 L8.61,10.03 L9.28,9.36 Z M9.74,9.52 L9.28,9.36 L8.61,10.03 L7.57,10.3 L6.36,9.64 L5.7,8.43 L5.97,7.39 L6.64,6.72 L6.48,6.26 L5.85,6.04 L4.58,6.07 L3.55,6.64 L2.98,7.67 L2.95,8.95 L3.43,10.31 L4.4,11.6 L5.69,12.57 L7.05,13.05 L8.33,13.02 L9.36,12.45 L9.93,11.42 L9.96,10.15 L9.74,9.52 Z M4.2,11.34 L0.8,15.09 L0.81,15.19 L0.91,15.2 L4.66,11.8 L4.4,11.6 L4.2,11.34 Z");
        private static Geometry PinIn;
        private Roda.Common.DecoBorder _pin;
        private DispatcherTimer _hoverOpen, _hoverClose;
        private RoundFace _boxRound;
        private BinaryFace _boxBinary;
        private bool _boxBinarySeconds;

        private void BuildBox()
        {
            _boxLines = new StackPanel { Margin = new Thickness(0, 0, 22, 0) };

            // 10 Dec 2026: the pushpin stuck in the cork, tipped toward the viewer (head, waist, collar), the same drawing
            // as IconPin in RodaBar.xaml on its 16 grid (approved as PIN-CANDIDATE-9AD8C562), fitted into 14 px
            _pinGlyph = new Path
            {
                Data = Geometry.Parse("F1 M6.64,1.61 L5.87,2.97 L5.83,4.68 L6.48,6.5 L7.77,8.23 L9.5,9.52 L11.32,10.17 L13.03,10.13 L14.39,9.36 L15.16,7.99 L15.2,6.29 L14.55,4.47 L13.26,2.74 L11.53,1.45 L9.71,0.8 L8.01,0.84 L6.64,1.61 Z M14.39,9.36 L13.03,10.13 L11.32,10.17 L9.5,9.52 L7.77,8.23 L6.48,6.5 L5.83,4.68 L5.87,2.97 L6.64,1.61 L5.32,2.92 L4.56,4.29 L4.52,5.99 L5.16,7.82 L6.46,9.54 L8.18,10.84 L10.01,11.48 L11.71,11.44 L13.08,10.68 L14.39,9.36 Z M8.25,10.86 L8.18,10.84 L6.46,9.54 L5.16,7.82 L5.14,7.75 L4.36,8.54 L4.03,9.77 L4.81,11.19 L6.23,11.97 L7.46,11.64 L8.25,10.86 Z M8.78,11.05 L8.25,10.86 L7.46,11.64 L6.23,11.97 L4.81,11.19 L4.03,9.77 L4.36,8.54 L5.14,7.75 L4.95,7.22 L4.21,6.96 L2.71,6.99 L1.51,7.67 L0.83,8.87 L0.8,10.37 L1.37,11.97 L2.51,13.49 L4.03,14.63 L5.63,15.2 L7.13,15.17 L8.33,14.49 L9.01,13.29 L9.04,11.79 L8.78,11.05 Z"),
                StrokeThickness = 1.0, StrokeLineJoin = PenLineJoin.Round, Width = 14, Height = 14, Stretch = Stretch.Uniform
            }.Ink();
            PinIn ??= _pinGlyph.Data;
            _pin = new Roda.Common.DecoBorder
            {
                Child = _pinGlyph, Background = Brushes.Transparent, Cursor = System.Windows.Input.Cursors.Hand,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Top, Padding = new Thickness(2)
            };
            void togglePin() => _settings.ClockBoxPinned = !_settings.ClockBoxPinned;
            _pin.MouseLeftButtonUp += (s, e) => { togglePin(); e.Handled = true; };
            Roda.Common.IconFrame.Attach(_pin, _pin);
            Roda.Common.IconFrame.MakeFocusable(_pin, togglePin);

            var grid = new Grid();
            grid.Children.Add(_boxLines);
            grid.Children.Add(_pin);

            _boxBorder = new Border
            {
                Child = grid, Padding = new Thickness(12, 8, 8, 10), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(4),
                MinWidth = 230, Margin = new Thickness(0, 2, 0, 0)
            };
            _boxBorder.SetResourceReference(Border.BackgroundProperty, "MenuBackgroundGradient");
            _boxBorder.SetResourceReference(Border.BorderBrushProperty, "MenuBorderBrush");
            _boxBorder.SetResourceReference(TextElement.ForegroundProperty, "MenuItemForeground");
            _boxBorder.MouseEnter += (s, e) => _hoverClose.Stop();
            _boxBorder.MouseLeave += (s, e) => _hoverClose.Start();
            _boxBorder.SizeChanged += (s, e) => PlaceBox();

            _box = new Popup
            {
                Child = _boxBorder, PlacementTarget = this, Placement = PlacementMode.Bottom, StaysOpen = true,
                AllowsTransparency = true, Focusable = false, PopupAnimation = PopupAnimation.None
            };
            _box.Opened += (s, e) => PlaceBox();
            Roda.Common.PanelColumn.Fit(_box, this);   // 2360A (7 Dec 2026): the box opens in the action centre's column

            _hoverOpen = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(450) };
            _hoverOpen.Tick += (s, e) =>
            {
                _hoverOpen.Stop();
                if (IsMouseOver && BoxMayShow()) OpenBox();
            };
            _hoverClose = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(350) };
            _hoverClose.Tick += (s, e) =>
            {
                _hoverClose.Stop();
                if (!_settings.ClockBoxPinned && !IsMouseOver && !_boxBorder.IsMouseOver) CloseBox();
            };

            MouseEnter += (s, e) => { _hoverClose.Stop(); _hoverOpen.Start(); };
            MouseLeave += (s, e) => { _hoverOpen.Stop(); _hoverClose.Start(); };
        }

        /// <summary>Not while the clock's menu is open, not over a full-screen program, not when the bar is hidden.</summary>
        private bool BoxMayShow() => IsVisible && Host != null && !ClockMenuItem.IsSubmenuOpen && !FullscreenHere();

        private bool FullscreenHere()
        {
            try
            {
                var rects = _fullscreen?.Invoke() ?? Roda.ActionCentre.ActionCentreHost.Instance?.FullscreenWindows;
                if (rects == null || rects.Count == 0 || PresentationSource.FromVisual(this) == null) return false;
                Point p = PointToScreen(new Point(ActualWidth / 2, ActualHeight / 2));
                System.Drawing.Rectangle screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)p.X, (int)p.Y)).Bounds;
                return rects.Any(r => r.IntersectsWith(screen));
            }
            catch (Exception)
            {
                return false;
            }
        }

        private void OpenBox()
        {
            if (_box.IsOpen) return;
            FillBox(DateTime.Now);
            _box.IsOpen = true;
        }

        private void CloseBox()
        {
            _hoverOpen?.Stop();
            _hoverClose?.Stop();
            if (_box != null) _box.IsOpen = false;
        }

        /// <summary>Each tick: keeps a pinned box open (or shut where it may not show) and refreshes an open one.</summary>
        private void UpdateBox(DateTime now)
        {
            if (_box == null) return;
            bool pinned = _settings.ClockBoxPinned;
            _pinGlyph.Opacity = pinned ? 1 : 0.4;
            // 10 Dec 2026: unpinned, the pin is out of the cork (IconPinOff in RodaBar.xaml, 16 grid)
            _pinGlyph.Data = pinned ? PinIn : PinOut;
            Roda.Common.IconFrame.SetSelected(_pin, pinned);
            _pin.ToolTip = pinned ? "Unpin: the box closes when the pointer leaves" : "Pin: keep the box open";
            if (!BoxMayShow())
            {
                if (_box.IsOpen) _box.IsOpen = false;
                return;
            }
            if (pinned && !_box.IsOpen) OpenBox();
            if (_box.IsOpen) FillBox(now);
        }

        private void FillBox(DateTime now)
        {
            _boxLines.Children.Clear();
            int boxLines = 0;
            foreach (ClockFace f in _modes.BoxFaces)
            {
                switch (f)
                {
                    case ClockFace.Round:
                        _boxRound ??= new RoundFace(56, true) { Margin = new Thickness(0, 2, 0, 4), HorizontalAlignment = HorizontalAlignment.Left };
                        _boxRound.Update(now);
                        _boxLines.Children.Add(_boxRound);
                        break;
                    case ClockFace.Binary:
                        if (_boxBinary == null || _boxBinarySeconds != _seconds)
                        {
                            _boxBinary = new BinaryFace(7, _seconds) { Margin = new Thickness(0, 3, 0, 4), HorizontalAlignment = HorizontalAlignment.Left, ToolTip = "Binary clock: one column per digit, 8-4-2-1 from the top" };
                            _boxBinarySeconds = _seconds;
                        }
                        _boxBinary.Update(now);
                        _boxLines.Children.Add(_boxBinary);
                        break;
                    case ClockFace.Calendar:
                        if (ClockCalendars.Format(_otherCalendar, now) is string other)
                            Line(other + "  " + _otherCalendar.Name);
                        break;
                    default:
                        Line(FaceText(f, now), ClockFaceModes.NameOf(f), 15);
                        break;
                }
                boxLines++;
            }
            foreach (ClockCount c in _counts.Where(c => c.Place == ClockPlace.Box))
            {
                Line(c.Describe(now, _week));
                boxLines++;
            }
            if (boxLines > 0)
                _boxLines.Children.Add(new Rectangle { Height = 1, Opacity = 0.3, Margin = new Thickness(0, 6, -22, 6) }.Ink(stroke: false, fill: true));

            // the hover card (1908A)
            CultureInfo en = CultureInfo.InvariantCulture;
            Line(now.ToString("dddd d MMMM yyyy", en), null, 13, bold: true);
            int daysInYear = DateTime.IsLeapYear(now.Year) ? 366 : 365;
            Line($"Week {IsoWeek.Of(now)}, day {now.DayOfYear} of {daysInYear}");
            Line("UTC " + now.ToUniversalTime().ToString(_seconds ? "HH:mm:ss" : "HH:mm", en));
            DateTime signedIn = ClockSupport.SignedIn;
            Line($"Signed in {signedIn.ToString(signedIn.Date == now.Date ? "HH:mm" : "d MMM HH:mm", en)} ({ClockSupport.Ago(now - signedIn)})");
            if (_settings.ShowWorkingDayLine && WorkingDay.Describe(now, _settings.WorkingHours, _week) is string work && work.Length > 0)
                Line(work);

            if (_worldClocks.Count > 0)
            {
                var table = new Grid { Margin = new Thickness(0, 6, 0, 0) };
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                table.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                DateTime utc = now.ToUniversalTime();
                int row = 0;
                foreach (WorldClock w in _worldClocks)
                {
                    table.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
                    DateTime? there = w.TimeAt(utc);
                    string day = there is DateTime t && t.Date != now.Date ? " " + t.ToString("ddd", en) : "";
                    Cell(table, row, 0, w.Name, 1);
                    Cell(table, row, 1, there is DateTime t2 ? t2.ToString("HH:mm", en) + day : "unknown zone", 1);
                    Cell(table, row, 2, there is DateTime t3 ? WorldClock.Difference(t3, now) : "", 0.6);
                    row++;
                }
                _boxLines.Children.Add(table);
            }
        }

        private static void Cell(Grid g, int row, int col, string text, double opacity)
        {
            var t = new TextBlock { Text = text, Opacity = opacity, Margin = new Thickness(0, 1, 14, 1) };
            Grid.SetRow(t, row);
            Grid.SetColumn(t, col);
            g.Children.Add(t);
        }

        private void Line(string text, string dimNote = null, double size = 0, bool bold = false)
        {
            var t = new TextBlock { Margin = new Thickness(0, 1, 0, 1) };
            var main = new Run(text);
            if (size > 0) main.FontSize = size;
            if (bold) main.FontWeight = FontWeights.SemiBold;
            t.Inlines.Add(main);
            if (dimNote != null)
            {
                // a Run has no opacity: the face's name is a fainter text block beside it
                var faint = new TextBlock { Text = "   " + dimNote, Opacity = 0.6, VerticalAlignment = VerticalAlignment.Bottom, Margin = new Thickness(0, 0, 0, 1) };
                var line = new StackPanel { Orientation = Orientation.Horizontal, Margin = t.Margin };
                t.Margin = new Thickness(0);
                line.Children.Add(t);
                line.Children.Add(faint);
                _boxLines.Children.Add(line);
                return;
            }
            _boxLines.Children.Add(t);
        }

        /// <summary>Beneath the clock, moved left when it would reach into the right-most 150 px of its screen.</summary>
        private void PlaceBox()
        {
            try
            {
                var source = PresentationSource.FromVisual(this);
                if (source?.CompositionTarget == null || !_box.IsOpen) return;
                if (_box.Placement == PlacementMode.Custom) return;   // 2360A: in the action centre's column instead
                Matrix toDevice = source.CompositionTarget.TransformToDevice;
                Point topLeft = PointToScreen(new Point(0, 0));
                System.Drawing.Rectangle screen = System.Windows.Forms.Screen.FromPoint(new System.Drawing.Point((int)topLeft.X, (int)topLeft.Y)).Bounds;
                double width = (_boxBorder.ActualWidth + 2) * toDevice.M11;
                double overflow = topLeft.X + width - (screen.Right - ClearOfRight * toDevice.M11);
                double offset = overflow > 0 ? -overflow / toDevice.M11 : 0;
                if (Math.Abs(_box.HorizontalOffset - offset) > 0.5) _box.HorizontalOffset = offset;
            }
            catch (Exception)
            {
                // not on screen yet
            }
        }
    }
}
