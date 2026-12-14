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
        private readonly FrameworkElement _icon;
        private readonly System.Windows.Shapes.Path _level;
        private readonly TextBlock _text;
        private readonly StackPanel _row;
        private readonly Border _frame;
        private readonly DispatcherTimer _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };

        public BatteryItem()
        {
            (_icon, _level) = Icon();
            _text = new TextBlock { Margin = new Thickness(5, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center, FontSize = 12 };
            _text.SetResourceReference(TextBlock.ForegroundProperty, "MenuItemForeground");

            _row = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(6, 0, 6, 0) };
            _row.Children.Add(_icon);
            _row.Children.Add(_text);
            _frame = new Border { Background = Brushes.Transparent, Height = 30, Child = _row, Cursor = System.Windows.Input.Cursors.Hand };
            Content = _frame;

            Loaded += (s, e) => { OnRailUnderIcon(); Refresh(); _timer.Start(); };
            Unloaded += (s, e) => _timer.Stop();
            _timer.Tick += (s, e) => Refresh();
            // 14 Dec 2026: a click did nothing; it opens Windows' power and battery settings
            MouseLeftButtonUp += (s, e) => OpenPowerSettings();
        }

        /// <summary>The outline on the 24 grid and the charge drawn inside it (14 Dec 2026: two fixed bars made a full
        /// battery look almost empty).</summary>
        private static (FrameworkElement, System.Windows.Shapes.Path) Icon()
        {
            var outline = new System.Windows.Shapes.Path
            {
                Data = Geometry.Parse("M4 7h13a2 2 0 0 1 2 2v6a2 2 0 0 1-2 2H4a2 2 0 0 1-2-2V9a2 2 0 0 1 2-2z M22 11v2"),
                StrokeThickness = Roda.Common.IconLine.For(1.7),
                StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round, StrokeLineJoin = PenLineJoin.Round
            };
            outline.SetResourceReference(System.Windows.Shapes.Shape.StrokeProperty, "MenuItemForeground");
            var level = new System.Windows.Shapes.Path();
            level.SetResourceReference(System.Windows.Shapes.Shape.FillProperty, "MenuItemForeground");
            var grid = new Grid { Width = 24, Height = 24 };
            grid.Children.Add(outline);
            grid.Children.Add(level);
            return (new Viewbox { Width = 22, Height = 22, Child = grid, VerticalAlignment = VerticalAlignment.Center }, level);
        }

        /// <summary>On the status panel's rail the charge is written under the icon (Erlend, 14 Dec 2026: "the battery icon
        /// should have the status either above or beneath it"); the rail is too narrow for it beside.</summary>
        private void OnRailUnderIcon()
        {
            if (!ReferenceEquals(Window.GetWindow(this), Roda.Common.PanelColumn.Rail)) return;
            _row.Orientation = Orientation.Vertical;
            _row.Margin = new Thickness(0);
            _frame.Height = double.NaN;
            _text.Margin = new Thickness(0, 1, 0, 0);
            _text.FontSize = 11;
            _text.HorizontalAlignment = HorizontalAlignment.Center;
            _text.SetResourceReference(TextBlock.FontFamilyProperty, "SmallFontFamily");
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
                double inside = 12 * Math.Max(0, Math.Min(100, pct)) / 100.0;   // the body's inside, x 4.5 to 16.5 on the 24 grid
                _level.Data = inside > 0 ? new RectangleGeometry(new Rect(4.5, 9.5, inside, 5)) : null;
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
