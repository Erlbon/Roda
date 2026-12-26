// Roda addition (26 Dec 2026, 4346A-4348B). Licensed under the Apache License 2.0. The drawn parts of the Media room's
// deck: a metal knob, a blue meter with a needle and the long dial. Roda's own drawing, in the colours of a silver-faced
// receiver (the owner's picture), whatever the theme.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Input;
using System.Windows.Media;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda.FeatureDesktops.Deck
{
    internal static class DeckPaint
    {
        public static SolidColorBrush Solid(string colour)
        {
            var brush = new SolidColorBrush((Color)ColorConverter.ConvertFromString(colour));
            brush.Freeze();
            return brush;
        }

        private static LinearGradientBrush Gradient(double angle, params (string Colour, double At)[] stops)
        {
            var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = angle == 0 ? new Point(1, 0) : new Point(0, 1) };
            foreach (var (colour, at) in stops) brush.GradientStops.Add(new GradientStop((Color)ColorConverter.ConvertFromString(colour), at));
            brush.Freeze();
            return brush;
        }

        public static readonly Brush Silver = Gradient(90, ("#E9E7E1", 0), ("#D2D0C9", 0.5), ("#BDBBB4", 1));
        public static readonly Brush Wood = Gradient(0, ("#4A2A14", 0), ("#7A4A24", 0.5), ("#53301A", 1));
        public static readonly Brush Glass = Solid("#0D1012");
        public static readonly Brush Blue = Solid("#7FE0FF");
        public static readonly Brush MeterFace = Solid("#63D2F5");
        public static readonly Brush Pointer = Solid("#FF9C3C");
        public static readonly Brush Ink = Solid("#222222");
        public static readonly Brush Slot = Solid("#141414");
        public static readonly Brush Paper = Solid("#E8DFC4");
        public static readonly Brush PaperInk = Solid("#1F3B8A");

        public static readonly Typeface Face = new Typeface(RodaFonts.Small, FontStyles.Normal, FontWeights.Normal, FontStretches.Normal);

        public static void Text(DrawingContext dc, Visual on, string text, double size, Brush brush, Point at, double maxWidth, TextAlignment align = TextAlignment.Left)
        {
            if (string.IsNullOrEmpty(text) || maxWidth <= 0) return;
            var t = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight, Face, size, brush, VisualTreeHelper.GetDpi(on).PixelsPerDip)
            {
                MaxTextWidth = maxWidth,
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis,
                TextAlignment = align,
            };
            dc.DrawText(t, align == TextAlignment.Center ? new Point(at.X - maxWidth / 2, at.Y) : align == TextAlignment.Right ? new Point(at.X - maxWidth, at.Y) : at);
        }
    }

    /// <summary>A round metal knob, 0 to 1: drag up and down, the wheel, the arrow keys; a double click puts it in the
    /// middle. Dimmed when it cannot work just now (4348B).</summary>
    internal sealed class Knob : FrameworkElement
    {
        private double _value = 0.5, _from, _grabbed;

        /// <summary>The person turned it.</summary>
        public event Action<double> Turned;

        /// <summary>Set for a knob that turns round and round (tuning): each step is -1 or 1, and it has no value.</summary>
        public Action<int> Step { get; set; }

        public Knob(string name, double size)
        {
            Width = Height = size;
            Focusable = true;
            Cursor = Cursors.Hand;
            AutomationProperties.SetName(this, name);
            ToolTip = name;
            IsEnabledChanged += (s, e) => Opacity = IsEnabled ? 1 : 0.35;
            System.Windows.Controls.ToolTipService.SetShowOnDisabled(this, true);
        }

        public double Value
        {
            get => _value;
            set
            {
                value = Math.Clamp(value, 0, 1);
                if (value == _value) return;
                _value = value;
                InvalidateVisual();
            }
        }

        private void Turn(double by)
        {
            if (Step != null)
            {
                Step(by > 0 ? 1 : -1);
                _value = (_value + (by > 0 ? 0.04 : -0.04) + 1) % 1;   // the mark goes round with it
                InvalidateVisual();
                return;
            }
            Value = _value + by;
            Turned?.Invoke(_value);
        }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            Turn(e.Delta > 0 ? 0.04 : -0.04);
            e.Handled = true;
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            if (e.Key == Key.Up || e.Key == Key.Right) Turn(0.04);
            else if (e.Key == Key.Down || e.Key == Key.Left) Turn(-0.04);
            else return;
            e.Handled = true;
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (e.ClickCount == 2 && Step == null)
            {
                Turn(0.5 - _value);
                return;
            }
            _from = e.GetPosition(this).Y;
            _grabbed = _value;
            CaptureMouse();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!IsMouseCaptured) return;
            double moved = (_from - e.GetPosition(this).Y) / 120;
            if (Step == null) Turn(_grabbed + moved - _value);
            else if (Math.Abs(moved) >= 0.1)
            {
                Turn(moved);
                _from = e.GetPosition(this).Y;
            }
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

        protected override AutomationPeer OnCreateAutomationPeer() => new FrameworkElementAutomationPeer(this);

        protected override void OnRender(DrawingContext dc)
        {
            double r = Width / 2;
            var centre = new Point(r, r);
            var metal = new RadialGradientBrush { GradientOrigin = new Point(0.35, 0.3), Center = new Point(0.35, 0.3), RadiusX = 0.9, RadiusY = 0.9 };
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(0xFB, 0xFA, 0xF7), 0));
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(0xB8, 0xB6, 0xAE), 0.6));
            metal.GradientStops.Add(new GradientStop(Color.FromRgb(0x77, 0x75, 0x6E), 1));
            dc.DrawEllipse(metal, new Pen(DeckPaint.Solid("#55534D"), 1), centre, r - 1, r - 1);
            dc.DrawEllipse(null, new Pen(DeckPaint.Solid("#99978F"), 1), centre, r * 0.65, r * 0.65);
            double angle = (-135 + 270 * _value) * Math.PI / 180;
            var way = new Vector(Math.Sin(angle), -Math.Cos(angle));
            dc.DrawLine(new Pen(DeckPaint.Ink, 2), centre + way * r * 0.4, centre + way * (r - 2));
        }
    }

    /// <summary>A blue meter with a needle, fed a level 0 to 1 many times a second. The needle jumps up and falls back
    /// slowly, as the real ones do.</summary>
    internal sealed class Meter : FrameworkElement
    {
        private double _needle;
        private readonly string _side;

        public Meter(string side)
        {
            _side = side;
            Width = 104;
            Height = 58;
            AutomationProperties.SetName(this, $"Sound level, {side}");
        }

        public void Feed(double level)
        {
            // the ear hears ratios: a quiet passage still moves the needle
            double target = level <= 0.001 ? 0 : Math.Clamp(1 + Math.Log10(level) / 2, 0, 1);
            double next = target > _needle ? _needle + (target - _needle) * 0.6 : _needle + (target - _needle) * 0.15;
            if (Math.Abs(next - _needle) < 0.002) return;
            _needle = next;
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            double w = Width, h = Height;
            dc.DrawRoundedRectangle(DeckPaint.MeterFace, null, new Rect(0, 0, w, h), 2, 2);
            dc.PushClip(new RectangleGeometry(new Rect(0, 0, w, h)));
            var pivot = new Point(w / 2, h + 14);
            var ink = new Pen(DeckPaint.Solid("#0A3346"), 1);
            for (int i = 0; i <= 10; i++)
            {
                double a = (-42 + 8.4 * i) * Math.PI / 180;
                var d = new Vector(Math.Sin(a), -Math.Cos(a));
                dc.DrawLine(ink, pivot + d * (h - 4), pivot + d * (h + (i % 5 == 0 ? 6 : 2)));
            }
            double angle = (-42 + 84 * _needle) * Math.PI / 180;
            var way = new Vector(Math.Sin(angle), -Math.Cos(angle));
            dc.DrawLine(new Pen(DeckPaint.Solid("#101010"), 1.6), pivot, pivot + way * (h + 4));
            DeckPaint.Text(dc, this, _side, RodaFonts.SmallSize,DeckPaint.Solid("#0A3346"), new Point(w / 2, h - 15), w, TextAlignment.Center);
            dc.Pop();
        }
    }

    /// <summary>The long scale with the pointer: the song's position, or stations and channels by name (4345C).</summary>
    internal sealed class Dial : FrameworkElement
    {
        private const double Inset = 14;
        private IReadOnlyList<string> _names = Array.Empty<string>();
        private int _current = -1, _first;
        private double _position, _length;
        private bool _byName, _dragging;
        private string _empty;

        /// <summary>A point of the scale was chosen on a position dial: the seconds there.</summary>
        public event Action<double> Wound;

        /// <summary>A name was clicked: its index in the list.</summary>
        public event Action<int> Tuned;

        public Dial()
        {
            Height = 44;
            Cursor = Cursors.Hand;
            AutomationProperties.SetName(this, "Dial");
        }

        public void ShowPosition(double position, double length, bool canWind, string empty)
        {
            _byName = false;
            _position = position;
            _length = length;
            _empty = empty;
            Cursor = canWind && length > 0 ? Cursors.Hand : Cursors.Arrow;
            IsHitTestVisible = canWind && length > 0;
            InvalidateVisual();
        }

        public void ShowNames(IReadOnlyList<string> names, int current, string empty)
        {
            _byName = true;
            _names = names;
            _current = current;
            _empty = empty;
            Cursor = Cursors.Hand;
            IsHitTestVisible = names.Count > 0;
            InvalidateVisual();
        }

        private double Along(MouseEventArgs e) => Math.Clamp((e.GetPosition(this).X - Inset) / Math.Max(1, ActualWidth - 2 * Inset), 0, 1);

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_byName)
            {
                var (first, shown) = DeckRules.DialWindow(_names.Count, _current);
                int at = DeckRules.Station(Along(e), shown);
                if (at >= 0) Tuned?.Invoke(first + at);
                return;
            }
            _dragging = CaptureMouse();
            _position = Along(e) * _length;
            InvalidateVisual();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!_dragging) return;
            _position = Along(e) * _length;
            InvalidateVisual();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            if (!_dragging) return;
            _dragging = false;
            ReleaseMouseCapture();
            Wound?.Invoke(_position);
        }

        /// <summary>True while the pointer is held: the song's own position does not move it then.</summary>
        public bool Held => _dragging;

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, scale = Math.Max(1, w - 2 * Inset);
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, Height));
            var line = new Pen(DeckPaint.Solid("#4FC8F0"), 1);
            dc.DrawLine(line, new Point(Inset, 20), new Point(w - Inset, 20));
            double? pointer = null;
            if (_byName)
            {
                var (first, shown) = DeckRules.DialWindow(_names.Count, _current);
                for (int i = 0; i < shown; i++)
                {
                    double x = Inset + DeckRules.StationAt(i, shown) * scale;
                    dc.DrawLine(line, new Point(x, 15), new Point(x, 25));
                    DeckPaint.Text(dc, this, _names[first + i], RodaFonts.NoteSize,DeckPaint.Blue, new Point(x, 27), scale / shown - 6, TextAlignment.Center);
                    if (first + i == _current) pointer = x;
                }
            }
            else
            {
                for (int i = 0; i <= 8; i++)
                {
                    double x = Inset + scale * i / 8;
                    dc.DrawLine(line, new Point(x, 15), new Point(x, 25));
                }
                if (_length > 0)
                {
                    DeckPaint.Text(dc, this, DeckRules.Clock(_position), RodaFonts.NoteSize, DeckPaint.Blue, new Point(Inset, 27), 90);
                    DeckPaint.Text(dc, this, DeckRules.Clock(_length), RodaFonts.NoteSize,DeckPaint.Blue, new Point(w - Inset, 27), 90, TextAlignment.Right);
                    pointer = Inset + scale * Math.Clamp(_position / _length, 0, 1);
                }
            }
            if (_byName ? _names.Count == 0 : _length <= 0)
                DeckPaint.Text(dc, this, DisplayString.Translate(_empty), RodaFonts.NoteSize,DeckPaint.Blue, new Point(w / 2, 27), scale, TextAlignment.Center);
            if (pointer is double p) dc.DrawLine(new Pen(DeckPaint.Pointer, 2), new Point(p, 2), new Point(p, 26));
        }
    }
}
#endif
