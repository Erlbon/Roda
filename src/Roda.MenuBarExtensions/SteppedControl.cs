// Roda addition (11 Dec 2026, cards 887 and 888, answers 2700A, 2707A and 2708A). Licensed under the Apache License 2.0,
// like the rest of this tree.
// The volume control the popup uses: the stepped edge with a needle (the master, 12 steps) and the stepped line (each
// program, 8 segments, its needle shown only when pointed at). Both show the volume meter: the lit part is the sound
// now, bounded by the setting ("sound cannot be louder than its setting"). Drawn here, in the bar's text colour.

using Roda.Common;
using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace Roda.MenuBarExtensions
{
    internal enum SteppedKind { Edge, Line }

    internal sealed class SteppedControl : RangeBase
    {
        private const double Gap = 2;
        private const double EdgeCut = 5;       // the first step's height
        private const double EdgeSteps = 24;    // the tallest step
        private const double EdgePad = 4;       // room for the needle above and below the steps
        private const double LineHeight = 6;
        private readonly SteppedKind _kind;
        private readonly WheelSteps _wheel = new WheelSteps();
        private double _peak;
        private bool _dragging;

        /// <summary>The user set a level (drag, click, wheel or key), in whole percent. Not raised when the code sets Value.</summary>
        public event Action<int> PercentChanged;

        public SteppedControl(SteppedKind kind)
        {
            _kind = kind;
            Minimum = 0;
            Maximum = 100;
            Focusable = true;
            Cursor = Cursors.Hand;
            SnapsToDevicePixels = true;
            Height = kind == SteppedKind.Edge ? EdgeSteps + 2 * EdgePad : 16;
            MinWidth = 96;
            FocusVisualStyle = null;
        }

        /// <summary>The sound now (0 to 1) for the volume meter; 0 when nothing plays or the popup is closed.</summary>
        public void SetPeak(double peak)
        {
            peak = Math.Max(0, Math.Min(1, peak));
            if (Math.Abs(peak - _peak) < 0.004) return;
            _peak = peak;
            InvalidateVisual();
        }

        public int Percent => (int)Math.Round(Value);

        public void SetPercent(int percent)
        {
            double v = VolumeLogic.Clamp(percent);
            if (Math.Abs(Value - v) > 0.01) { Value = v; InvalidateVisual(); }
        }

        private int Steps => _kind == SteppedKind.Edge ? VolumeLogic.Bars : 8;

        private void Raise(int percent)
        {
            percent = VolumeLogic.Clamp(percent);
            if (percent == Percent) return;
            Value = percent;
            InvalidateVisual();
            PercentChanged?.Invoke(percent);
        }

        // ---------- the mouse and the keys ----------

        private void FromMouse(MouseEventArgs e)
        {
            double w = ActualWidth;
            if (w <= 0) return;
            Raise(VolumeLogic.PercentAt(e.GetPosition(this).X / w));
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            Focus();
            _dragging = true;
            CaptureMouse();
            FromMouse(e);
            InvalidateVisual();
            e.Handled = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) FromMouse(e);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            if (!_dragging) return;
            _dragging = false;
            ReleaseMouseCapture();
            InvalidateVisual();
            e.Handled = true;
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            base.OnLostMouseCapture(e);
            _dragging = false;
            InvalidateVisual();
        }

        protected override void OnMouseEnter(MouseEventArgs e) { base.OnMouseEnter(e); InvalidateVisual(); }
        protected override void OnMouseLeave(MouseEventArgs e) { base.OnMouseLeave(e); InvalidateVisual(); }
        protected override void OnGotKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnGotKeyboardFocus(e); InvalidateVisual(); }
        protected override void OnLostKeyboardFocus(KeyboardFocusChangedEventArgs e) { base.OnLostKeyboardFocus(e); InvalidateVisual(); }

        protected override void OnMouseWheel(MouseWheelEventArgs e)
        {
            base.OnMouseWheel(e);
            int notches = _wheel.Add(e.Delta);
            if (notches != 0)
            {
                bool shift = (Keyboard.Modifiers & ModifierKeys.Shift) != 0;
                Raise(VolumeLogic.Percent(VolumeLogic.Wheel(Percent / 100f, notches, shift)));
            }
            e.Handled = true;
        }

        protected override void OnKeyDown(System.Windows.Input.KeyEventArgs e)
        {
            base.OnKeyDown(e);
            string key = e.Key.ToString();
            int p = VolumeLogic.Key(Percent, key);
            if (key == "Up" || key == "Down" || key == "Left" || key == "Right" || key == "PageUp" || key == "PageDown" || key == "Home" || key == "End")
            {
                Raise(p);
                e.Handled = true;
            }
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new SteppedPeer(this);

        private sealed class SteppedPeer : RangeBaseAutomationPeer
        {
            public SteppedPeer(SteppedControl owner) : base(owner) { }
            protected override string GetClassNameCore() => "VolumeLevel";
            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
        }

        // ---------- drawing ----------

        protected override void OnRender(DrawingContext dc)
        {
            double w = ActualWidth, h = ActualHeight;
            if (w < 20 || h < 4) return;
            Brush fg = (TryFindResource("MenuItemForeground") as Brush) ?? SystemColors.ControlTextBrush;
            int n = Steps;
            double bw = (w - Gap * (n - 1)) / n;
            double v = Value;
            double sound = _peak * v / 100.0;                                  // the meter never passes the setting
            int soundN = (int)Math.Ceiling(sound * n - 1e-6);
            int settingN = (int)Math.Round(v / 100.0 * n);
            bool edge = _kind == SteppedKind.Edge;
            double baseY = edge ? h - EdgePad : (h + LineHeight) / 2;           // the bottom of the steps

            // an invisible fill so the whole control, not only the steps, takes the mouse
            dc.DrawRectangle(Brushes.Transparent, null, new Rect(0, 0, w, h));

            for (int i = 0; i < n; i++)
            {
                double bh = edge ? VolumeLogic.BarHeight(i, EdgeCut, EdgeSteps) : LineHeight;
                double opacity = i < soundN ? 1.0 : i < settingN ? 0.45 : 0.18;
                dc.PushOpacity(opacity);
                dc.DrawRoundedRectangle(fg, null, new Rect(i * (bw + Gap), baseY - bh, bw, bh), 1.5, 1.5);
                dc.Pop();
            }

            bool showNeedle = edge || IsMouseOver || _dragging || IsKeyboardFocused;
            if (showNeedle)
            {
                double x = Math.Max(1.5, Math.Min(w - 1.5, v / 100.0 * w));
                int idx = Math.Max(0, Math.Min(n - 1, (int)Math.Floor(v / 100.0 * n)));
                double bh = edge ? VolumeLogic.BarHeight(idx, EdgeCut, EdgeSteps) : LineHeight;
                double top = baseY - bh - 4, bottom = baseY + 4;
                var halo = (TryFindResource("RodaBarPanel") as Brush) ?? Brushes.Transparent;
                dc.DrawRoundedRectangle(halo, null, new Rect(x - 3, top - 1.5, 6, bottom - top + 3), 3, 3);
                dc.DrawRoundedRectangle(fg, null, new Rect(x - 1.5, top, 3, bottom - top), 1.5, 1.5);
            }

            if (IsKeyboardFocused)
            {
                var pen = new Pen(fg, 1) { DashStyle = DashStyles.Dot };
                dc.DrawRoundedRectangle(null, pen, new Rect(0.5, 0.5, w - 1, h - 1), 3, 3);
            }
        }
    }
}
