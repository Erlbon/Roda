// Roda addition (13 Dec 2026, 2950; 25 Dec 2026, 4341A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using Roda.Clock;
using Roda.Common;

namespace Roda.ActionCentre
{
    /// <summary>
    /// The time as a plate with a line on its inner edge (3202): at the panel's corner (CornerClock), and at the same end of
    /// the menu bar on the screens without the panel (4341A), where the date is always with it. A click has two choices, the
    /// clock's window or Windows' date and time; a right-click has the four copy lines.
    /// </summary>
    public sealed class ClockPlate : Border
    {
        private readonly TextBlock _text = new TextBlock
        {
            FontSize = RodaFonts.MediumSize, FontWeight = FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center,
            HorizontalAlignment = StatusColumn.OnLeft ? HorizontalAlignment.Left : HorizontalAlignment.Right, Margin = new Thickness(8, 0, 8, 0)
        };
        private readonly IActionCentreOptions _options;
        private readonly bool _onOtherBar;

        internal ClockPlate(PanelWindow owner, IActionCentreOptions options, bool onOtherBar)
        {
            _options = options;
            _onOtherBar = onOtherBar;
            _text.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            _text.SetResourceReference(TextBlock.ForegroundProperty, "RodaBarText");
            // Jost's digits are proportional: without this the plate resized on every tick (0 to 1, 1 to 2)
            Typography.SetNumeralAlignment(_text, FontNumeralAlignment.Tabular);
            BorderThickness = StatusColumn.OnLeft ? new Thickness(0, 0, 1, 0) : new Thickness(1, 0, 0, 0);
            SetResourceReference(BorderBrushProperty, "RodaBarLine");
            if (onOtherBar) SetResourceReference(BackgroundProperty, "RodaClockBack");
            else Background = Brushes.Transparent;   // the window's ground shows; the whole plate takes clicks
            Child = _text;
            MouseLeftButtonUp += (s, e) =>
            {
                e.Handled = true;
                owner.ShowClockChoices(this);
            };
            MouseRightButtonUp += (s, e) =>
            {
                e.Handled = true;
                MenuKeyboard.Open(PanelWindow.CopyMenu(this));
            };
            Tick();
        }

        internal string Time => _text.Text;

        /// <summary>Once a second: the time as it is now.</summary>
        public void Tick()
        {
            DateTime now = DateTime.Now;
            string format = _onOtherBar ? ClockShows.WithDate(_options.ClockTimeFormat) : _options.ClockTimeFormat;
            string time = StatusClock.FoldedLine(now, format, StatusClock.Culture);
            if (time == Time) return;
            _text.Text = time;
            ToolTip = now.ToString("D", StatusClock.Culture);
        }

        /// <summary>The width of the time with its margins and the plate's line.</summary>
        internal double NaturalWidth()
        {
            _text.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            return Math.Ceiling(_text.DesiredSize.Width) + 1;
        }
    }
}
