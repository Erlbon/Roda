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
    /// A ring for the charge (BatteryRing) with four pieces in the battery; the tooltip says charging or on battery. A PC with no battery shows a dimmed
    /// icon. (The Windows tray's own power icon is left alone.)
    /// </summary>
    public sealed class BatteryItem : UserControl
    {
        private readonly BatteryRing _icon;
        private readonly TextBlock _text;
        private readonly StackPanel _row;
        private readonly Roda.Common.DecoBorder _frame;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };

        public BatteryItem()
        {
            // 3132A, 3134B (15 Dec 2026): the ring, with the battery drawn small inside it
            _icon = new BatteryRing(26) { Pieces = true, Glyph = Geometry.Parse("M4 7h13a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V9a2 2 0 0 1 2-2z M22 11v2"), GlyphBody = Geometry.Parse("M4 7h13a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V9a2 2 0 0 1 2-2z"), VerticalAlignment = VerticalAlignment.Center };
            _text = new TextBlock { Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = Roda.Common.RodaFonts.NoteSize };
            _text.SetResourceReference(TextBlock.ForegroundProperty, "MenuItemForeground");

            _row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            _row.Children.Add(_icon);
            _row.Children.Add(_text);
            _frame = new Roda.Common.DecoBorder { Background = Brushes.Transparent, Height = 30, Child = _row, Cursor = System.Windows.Input.Cursors.Hand };
            Content = _frame;
            Roda.Common.IconFrame.Attach(_frame, _frame);
            Roda.Common.IconFrame.MakeFocusable(_frame, OpenPowerSettings);

            Loaded += (s, e) => { OnRail(); Refresh(); _timer.Start(); };
            Unloaded += (s, e) => _timer.Stop();
            _timer.Tick += (s, e) => Refresh();
            // 14 Dec 2026: a click did nothing; it opens Windows' power and battery settings
            MouseLeftButtonUp += (s, e) => OpenPowerSettings();
        }

        /// <summary>3133C (15 Dec 2026, replacing the 14 Dec "status above or beneath"): on the status panel's rail there is no
        /// number; the percent shows in the tooltip. In the menu bar the number stays beside the ring.</summary>
        private void OnRail()
        {
            if (!ReferenceEquals(Window.GetWindow(this), Roda.Common.PanelColumn.Rail)) return;
            _text.Visibility = Visibility.Collapsed;
            _icon.LayoutTransform = new ScaleTransform(1.45, 1.45);   // the rail's plate is 44 wide: a big battery on it (the owner, 16 Dec 2026: "way too small")
            _row.Margin = new Thickness(0);
            _frame.Height = double.NaN;
        }

        private static void OpenPowerSettings()
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:powersleep") { UseShellExecute = true }); }
            catch (Exception ex) { ManagedShell.Common.Logging.ShellLogger.Warning("Battery item: could not open the power settings: " + ex.Message); }
        }

        /// <summary>False on a PC without a battery (Roda change, 7 Dec 2026: then the item is not shown at all).</summary>
        public static bool HasBattery()
        {
            try
            {
                return (System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0;
            }
            catch { return false; }   // unknown counts as none, so Windows' own power icon stays visible
        }

        private void Tip(string text)
        {
            ToolTip = text;
            _frame.ToolTip = text;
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
                    Tip("Battery: this PC has none");
                    return;
                }
                _icon.Opacity = 1;
                int pct = (int)Math.Round(ps.BatteryLifePercent * 100);
                bool charging = (ps.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.Charging) != 0;
                bool plugged = ps.PowerLineStatus == System.Windows.Forms.PowerLineStatus.Online;
                _icon.Percent = pct;
                _icon.Charging = charging;
                _text.Text = pct + " %";
                Tip(charging ? $"Battery: {pct} %, charging" : plugged ? $"Battery: {pct} %, plugged in" : $"Battery: {pct} %, on battery");
            }
            catch (Exception ex)
            {
                _icon.Opacity = 0.45;
                Tip("Battery (could not be read)");
                ManagedShell.Common.Logging.ShellLogger.Warning("Battery item: " + ex.Message);
            }
        }
    }
}
