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
    /// wider than the rail; the menu bar's right side leaves room for it (StatusColumn.CornerWidth). A click has two
    /// choices, the clock's window or Windows' date and time; a right-click has the four copy lines.
    /// </summary>
    internal sealed class CornerClock : Window
    {
        private readonly TextBlock _text = new TextBlock
        {
            FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(8, 0, 8, 0)
        };
        // On the left edge (swapped sides) the clock is in the top-left corner and the "content edge" is the right one
        private readonly bool _onLeft = StatusColumn.OnLeft;
        private int _textWidthPx, _heightPx, _contentLeftPx = StatusColumn.OnLeft ? int.MinValue : int.MaxValue;
        private readonly IActionCentreOptions _options;
        private readonly IntPtr _hwnd;
        private System.Drawing.Rectangle _screen;
        private double _heightDip = 28, _scale = 1;
        private string _shown;

        public CornerClock(PanelWindow owner, IActionCentreOptions options)
        {
            _options = options;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            // the rail's own ground, so the rail's edge line does not run through the time (14 Dec 2026: it crossed it,
            // more so with the date on); see-through at the theme's step, as the rail is
            AllowsTransparency = true;
            SetResourceReference(BackgroundProperty, "RodaSurfaceBack");
            Title = "Roda clock";
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            _text.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            // Jost's digits are proportional: without this the plate resized on every tick (0 to 1, 1 to 2)
            System.Windows.Documents.Typography.SetNumeralAlignment(_text, FontNumeralAlignment.Tabular);
            // 3202 (16 Dec 2026, the owner): the time is a plate of its own on the rail's ground, with a line on its left
            // edge; the menu bar's line runs under it. Wider than the rail, it grows to the left and the rail stays as it is.
            if (_onLeft) _text.HorizontalAlignment = HorizontalAlignment.Left;
            var plate = new Border { BorderThickness = _onLeft ? new Thickness(0, 0, 1, 0) : new Thickness(1, 0, 0, 0), Child = _text };
            plate.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");
            Content = plate;
            // owned by the panel's window, so always above it; the native owner, since the panel may not be shown yet
            new System.Windows.Interop.WindowInteropHelper(this).Owner = new System.Windows.Interop.WindowInteropHelper(owner).Handle;
            _hwnd = Native.MakeNoActivate(this);
            // 3120B: the strip is wider than the time while the panel is open; only the time takes clicks
            System.Windows.Interop.HwndSource.FromHwnd(_hwnd)?.AddHook(OnlyTheTimeHits);
            DpiChanged += (s, e) => Dispatcher.BeginInvoke(new Action(Reposition));   // WPF gives the window a size of its own then
            MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                Native.TakeFocus(_hwnd);   // or a click outside would not close the menu
                owner.ShowClockChoices(this);
            };
            MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                Native.TakeFocus(_hwnd);   // or a click outside would not close the menu
                PanelWindow.CopyMenu(this).IsOpen = true;
            };
        }

        /// <summary>Puts the clock at the top-right corner of <paramref name="screen"/> (device pixels), as tall as the
        /// menu bar.</summary>
        public void PlaceOn(System.Drawing.Rectangle screen, double heightDip, double scale)
        {
            _screen = screen;
            _heightDip = heightDip;
            _scale = scale > 0 ? scale : 1;
            if (!IsVisible) Show();
            Tick(force: true);
        }

        /// <summary>Once a second: the time, written again only when it reads differently; then its size and place.</summary>
        public void Tick(bool force = false)
        {
            DateTime now = DateTime.Now;
            string time = StatusClock.FoldedLine(now, _options.ClockTimeFormat, StatusClock.Culture);
            if (time == _shown && !force) return;
            _shown = time;
            _text.Text = time;
            ToolTip = now.ToString("D", StatusClock.Culture);
            if (_screen.IsEmpty) return;
            _text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double widthDip = Math.Max(StatusColumn.RailWidth, Math.Ceiling(_text.DesiredSize.Width + _text.Margin.Left + _text.Margin.Right) + 1);   // 1: the plate's left line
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
