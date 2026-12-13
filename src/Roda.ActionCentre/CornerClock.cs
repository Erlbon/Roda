// Roda addition (13 Dec 2026, 2950). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using Roda.Clock;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>
    /// 2950 (13 Dec 2026, Erlend: "show on the top bar, and keep its space unchanged while the status panel unfolds"):
    /// the time at the screen's top-right corner, on the menu bar's line, in the menu bar clock's own format (Settings'
    /// TimeFormat). A window of its own, owned by the panel, so it stays put while the panel slides under it and can be
    /// wider than the rail; the menu bar's right side leaves room for it (StatusColumn.CornerWidth). A click opens or
    /// closes the panel.
    /// </summary>
    internal sealed class CornerClock : Window
    {
        private readonly TextBlock _text = new TextBlock
        {
            FontSize = 13, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(8, 0, 8, 0)
        };
        private readonly IActionCentreOptions _options;
        private readonly IntPtr _hwnd;
        private System.Drawing.Rectangle _screen;
        private double _heightDip = 28, _scale = 1;
        private string _shown;

        public CornerClock(Window owner, IActionCentreOptions options)
        {
            _options = options;
            WindowStyle = WindowStyle.None;
            ResizeMode = ResizeMode.NoResize;
            ShowInTaskbar = false;
            ShowActivated = false;
            Topmost = true;
            // see-through, with a ground that still takes the click; the bar or the panel shows under the time
            AllowsTransparency = true;
            Background = new SolidColorBrush(Color.FromArgb(1, 0, 0, 0));
            Title = "Roda clock";
            SetResourceReference(FontFamilyProperty, "GlobalFontFamily");
            _text.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            Content = _text;
            // owned by the panel's window, so always above it; the native owner, since the panel may not be shown yet
            new System.Windows.Interop.WindowInteropHelper(this).Owner = new System.Windows.Interop.WindowInteropHelper(owner).Handle;
            _hwnd = Native.MakeNoActivate(this);
            MouseLeftButtonUp += (s, e) => ActionCentreHost.Instance?.Toggle();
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
            string time = StatusClock.FoldedLine(now, _options.ClockTimeFormat, CultureInfo.CurrentCulture);
            if (time == _shown && !force) return;
            _shown = time;
            _text.Text = time;
            ToolTip = now.ToString("D", CultureInfo.CurrentCulture);
            if (_screen.IsEmpty) return;
            _text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            double widthDip = Math.Max(StatusColumn.RailWidth, Math.Ceiling(_text.DesiredSize.Width + _text.Margin.Left + _text.Margin.Right));
            int w = (int)Math.Round(widthDip * _scale), h = (int)Math.Round(_heightDip * _scale);
            Native.PlaceTopmost(_hwnd, _screen.Right - w, _screen.Top, w, h);
            StatusColumn.SetCornerWidth(widthDip);
        }
    }
}
