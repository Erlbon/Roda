// Roda addition (13 Dec 2026, 2950). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Clock;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>
    /// 2950 (13 Dec 2026, the owner: "show on the top bar, and keep its space unchanged while the status panel unfolds"):
    /// the time at the screen's top-right corner, on the menu bar's line, in the menu bar clock's own format (Settings'
    /// TimeFormat). A window of its own, owned by the panel, so it stays put while the panel slides under it and can be
    /// wider than the rail; the menu bar's right side leaves room for it (StatusColumn.CornerWidth).
    /// The time itself and its menus are the ClockPlate's.
    /// </summary>
    internal sealed class CornerClock : Window
    {
        private readonly ClockPlate _plate;
        // On the left edge (swapped sides) the clock is in the top-left corner and the "content edge" is the right one
        private readonly bool _onLeft = StatusColumn.OnLeft;
        private int _textWidthPx, _heightPx, _contentLeftPx = StatusColumn.OnLeft ? int.MinValue : int.MaxValue;
        private readonly IntPtr _hwnd;
        private System.Drawing.Rectangle _screen;
        private double _heightDip = 28, _scale = 1;

        public CornerClock(PanelWindow owner, IActionCentreOptions options)
        {
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            AllowsTransparency = true;   // see-through at the theme's step, as the rail is
            Title = "Roda clock";
            // 3202 (16 Dec 2026, the owner): the time is a plate of its own on the rail's ground, with a line on its left
            // edge; the menu bar's line runs under it. Wider than the rail, it grows to the left and the rail stays as it is.
            _plate = new ClockPlate(owner, options, onOtherBar: false);
            Content = _plate;
            // owned by the panel's window, so always above it; the native owner, since the panel may not be shown yet
            new System.Windows.Interop.WindowInteropHelper(this).Owner = new System.Windows.Interop.WindowInteropHelper(owner).Handle;
            _hwnd = Native.MakeNoActivate(this);
            MenuKeyboard.Follow(this, always: true);
            // 3120B: the strip is wider than the time while the panel is open; only the time takes clicks
            System.Windows.Interop.HwndSource.FromHwnd(_hwnd)?.AddHook(OnlyTheTimeHits);
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(Reposition));   // WPF gives the window a size of its own then
        }

        /// <summary>Puts the clock at the top-right corner of <paramref name="screen"/> (device pixels), as tall as the
        /// menu bar: on the bar's own line, or over the rail where no bar lies there.</summary>
        public void PlaceOn(System.Drawing.Rectangle screen, double heightDip, double scale, bool onBar)
        {
            // over the rail, the rail's own ground, so its edge line does not run through the time (14 Dec 2026: it crossed
            // it, more so with the date on)
            SetResourceReference(BackgroundProperty, onBar ? "RodaClockBack" : "RodaSurfaceBack");
            _screen = screen;
            _heightDip = heightDip;
            _scale = scale > 0 ? scale : 1;
            if (!IsVisible) Show();
            Tick(force: true);
        }

        /// <summary>Once a second: the time, written again only when it reads differently; then its size and place.</summary>
        public void Tick(bool force = false)
        {
            string before = _plate.Time;
            _plate.Tick();
            if (_plate.Time == before && !force) return;
            if (_screen.IsEmpty) return;
            double widthDip = Math.Max(StatusColumn.RailWidth, _plate.NaturalWidth());
            // one pixel short of the line, so the menu bar's and the panel's bottom line still shows under the time
            _textWidthPx = (int)Math.Round(widthDip * _scale);
            _heightPx = (int)Math.Round(_heightDip * _scale) - 1;
            Reposition();
            StatusColumn.SetCornerWidth(widthDip);
        }

        /// <summary>While the panel is open the plate's ground reaches from <paramref name="contentLeftPx"/>, the panel's or
        /// its content column's inner edge (3120B; PanelWindow.FollowClock), to the screen's edge, and the time stays in
        /// the corner. The plate is never narrower than the time.</summary>
        public void FollowPanel(int contentLeftPx)
        {
            if (_contentLeftPx == contentLeftPx) return;
            _contentLeftPx = contentLeftPx;
            Reposition();
        }

        private IntPtr OnlyTheTimeHits(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
        {
            const int WM_NCHITTEST = 0x0084;
            const int HTTRANSPARENT = -1;
            if (msg != WM_NCHITTEST || _screen.IsEmpty) return IntPtr.Zero;
            int x = (short)(lParam.ToInt64() & 0xFFFF);
            if (_onLeft ? x < _screen.Left + _textWidthPx : x >= _screen.Right - _textWidthPx) return IntPtr.Zero;
            handled = true;
            return (IntPtr)HTTRANSPARENT;
        }

        private void Reposition()
        {
            if (_screen.IsEmpty || _textWidthPx == 0) return;
            if (_onLeft)
            {
                int right = Math.Max(_screen.Left + _textWidthPx, _contentLeftPx);
                Native.PlaceTopmost(_hwnd, _screen.Left, _screen.Top, right - _screen.Left, _heightPx);
                return;
            }
            int left = Math.Min(_screen.Right - _textWidthPx, _contentLeftPx);
            Native.PlaceTopmost(_hwnd, left, _screen.Top, _screen.Right - left, _heightPx);
        }
    }
}
