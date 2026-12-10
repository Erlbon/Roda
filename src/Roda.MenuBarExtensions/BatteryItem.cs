using Roda.ActionCentre;
using System;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// Roda addition (5 Dec 2026, 1761): the battery item, for the action centre and, when moved there, the menu bar.
    /// An icon and the charge in per cent; the tooltip says charging or on battery. A PC with no battery shows a dimmed
    /// icon. (The Windows tray's own power icon is left alone.)
    /// </summary>
    public sealed class BatteryItem : UserControl
    {
        private readonly System.Windows.Shapes.Path _icon;
        private readonly TextBlock _text;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };

        public BatteryItem()
        {
            _icon = BarObjectUi.CreateIcon(BarObject.Battery, 22, "MenuItemForeground");
            _text = new TextBlock { Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            _text.SetResourceReference(TextBlock.ForegroundProperty, "MenuItemForeground");

            var row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            row.Children.Add(_icon);
            row.Children.Add(_text);
            Content = new Border { Background = Brushes.Transparent, Height = 30, Child = row };

            Loaded += (s, e) => { Refresh(); _timer.Start(); };
            Unloaded += (s, e) => _timer.Stop();
            _timer.Tick += (s, e) => Refresh();
        }

        /// <summary>False on a PC without a battery (Roda change, 7 Dec 2026: then the item is not shown at all).</summary>
        public static bool HasBattery()
        {
            try
            {
                return (System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0;
            }
            catch { return true; }
        }

        private void Refresh()
        {
            try
            {
                System.Windows.Forms.PowerStatus ps = System.Windows.Forms.SystemInformation.PowerStatus;
                if ((ps.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) != 0)
                {
                    _text.Text = "";
                    _icon.Opacity = 0.45;
                    ToolTip = "Battery: this PC has none";
                    return;
                }
                _icon.Opacity = 1;
                int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
                bool plugged = ps.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
                _text.Text = pct + " %";
                ToolTip = plugged ? $"Battery: {pct} %, plugged in" : $"Battery: {pct} %, on battery";
            }
            catch (Exception ex)
            {
                _icon.Opacity = 0.45;
                ToolTip = "Battery (could not be read)";
                System.Diagnostics.Debug.WriteLine("Battery item: " + ex.Message);
            }
        }
    }
}
