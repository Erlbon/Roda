// Roda addition (13 Dec 2026, 2891B, 2892A), split out on 15 Dec 2026 (3135B). Licensed under the Apache License 2.0.
// The pop-up of the mouse and keyboard item (MouseFlyout.xaml): the rows, made from what each device answers. Every change
// applies at once; nothing to save.

using ManagedShell.Common.Logging;
using OpenLogi.Hid;
using Roda.Common.Localization;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;

namespace Roda.MenuBarExtensions
{
    public partial class MouseFlyout : UserControl
    {
        private readonly LogitechDevices _devices = LogitechDevices.Instance;
        // the speed is written once the slider has stood still for a moment, not on every step of a drag
        private readonly DispatcherTimer _speedWait;
        private readonly Dictionary<LogitechDevice, Action> _writeSpeed = new Dictionary<LogitechDevice, Action>();

        public MouseFlyout()
        {
            InitializeComponent();
            _speedWait = new DispatcherTimer(TimeSpan.FromMilliseconds(350), DispatcherPriority.Background, (s, e) =>
            {
                _speedWait.Stop();
                var pending = _writeSpeed.Values.ToList();
                _writeSpeed.Clear();
                foreach (Action write in pending) write();
            }, Dispatcher) { IsEnabled = false };
        }

        /// <summary>Called when the pop-up opens: read every device, then show the controls.</summary>
        public async Task ReadAllAsync()
        {
            ShowList(null);
            await _devices.RefreshAsync();
            var details = new Dictionary<LogitechDevice, LogitechDetails>();
            foreach (LogitechDevice d in _devices.Devices.Where(x => x.Online))
                details[d] = await _devices.ReadDetailsAsync(d);
            ShowList(details);
        }

        /// <summary>One block per device; its controls once <paramref name="details"/> has been read (null: reading).</summary>
        private void ShowList(Dictionary<LogitechDevice, LogitechDetails> details)
        {
            string owner = _devices.OwnedBy;
            ownerNote.Visibility = owner == null ? Visibility.Collapsed : Visibility.Visible;
            ownerText.Text = $"{owner} is looking after these devices. Only one program can at a time.";

            deviceList.Children.Clear();
            if (details == null) deviceList.Children.Add(Line("Reading the devices...", true));
            foreach (LogitechDevice d in _devices.Devices)
            {
                LogitechDetails got = null;
                details?.TryGetValue(d, out got);
                deviceList.Children.Add(DeviceBlock(d, got, details != null, owner == null));
            }
        }

        private UIElement DeviceBlock(LogitechDevice d, LogitechDetails got, bool read, bool canChange)
        {
            var block = new StackPanel { Margin = new Thickness(15, 10, 15, 12) };

            int? pct = got?.Battery?.Percentage ?? d.BatteryPercent;
            bool charging = got?.Battery != null ? LogitechDeviceLogic.IsCharging(got.Battery) : d.Charging;
            string state = !d.Online ? "asleep"
                : pct is int p ? (charging ? $"{p} %, charging" : $"{p} %") : "";
            var head = new DockPanel();
            var stateText = Line(state, true);
            DockPanel.SetDock(stateText, Dock.Right);
            head.Children.Add(stateText);
            var name = Line(d.Name, false);
            name.FontWeight = FontWeights.SemiBold;
            head.Children.Add(name);
            block.Children.Add(head);

            var meter = new Border { Height = 6, Margin = new Thickness(0, 5, 0, 6), HorizontalAlignment = HorizontalAlignment.Stretch };
            meter.SetResourceReference(Border.BackgroundProperty, "RodaBarLine");
            var fill = new Border { HorizontalAlignment = HorizontalAlignment.Left, Opacity = d.Online ? 1 : 0.4 };
            fill.SetResourceReference(Border.BackgroundProperty, "RodaBarText");
            meter.Child = fill;
            meter.SizeChanged += (s, e) => fill.Width = e.NewSize.Width * (pct ?? 0) / 100.0;
            block.Children.Add(meter);

            if (d.Route == null)
            {
                block.Children.Add(Line("Bluetooth. Roda shows its battery only.", true));
                return block;
            }
            if (!d.Online)
            {
                block.Children.Add(Line("Asleep. Move it or press a key to wake it, then open this again.", true, wrap: true));
                return block;
            }
            if (read && got == null)
            {
                block.Children.Add(Line("It did not answer. Move it or press a key to wake it, then open this again.", true, wrap: true));
                return block;
            }
            if (got == null) return block;

            if (got.Speed is { Supported.Count: > 1 } speed)
                block.Children.Add(SpeedRow(d, speed, canChange));
            if (got.Wheel != null)
                block.Children.Add(WheelRow(d, got.Wheel, canChange));
            if (got.Computers is { HostCount: > 1 } computers)
                block.Children.Add(ComputerRow(d, computers, canChange));
            block.Children.Add(Line(d.Receiver ?? "Bluetooth or cable", true));
            return block;
        }

        private UIElement SpeedRow(LogitechDevice d, DpiSnapshot speed, bool canChange)
        {
            List<ushort> steps = speed.Supported.OrderBy(x => x).ToList();
            int at = Math.Max(0, steps.FindIndex(x => x >= speed.Current));
            var value = Line($"{steps[at]} DPI", true);
            var slider = new Slider
            {
                Style = (Style)FindResource("SpeedSlider"), Minimum = 0, Maximum = steps.Count - 1, Value = at,
                IsEnabled = canChange, Margin = new Thickness(0, 0, 10, 0), Tag = new[] { AutoTranslate.Text("Slower"), AutoTranslate.Text("Faster") },
            };
            System.Windows.Automation.AutomationProperties.SetName(slider, "Speed");
            slider.ValueChanged += (s, e) =>
            {
                ushort dpi = steps[(int)Math.Round(e.NewValue)];
                value.Text = $"{dpi} DPI";
                _writeSpeed[d] = async () => await _devices.SetSpeedAsync(d, dpi);
                _speedWait.Stop();
                _speedWait.Start();
            };
            return Row("Speed", slider, value);
        }

        private UIElement WheelRow(LogitechDevice d, SmartShiftSnapshot wheel, bool canChange)
        {
            var sw = new CheckBox
            {
                Style = (Style)FindResource("RodaSwitch"), IsChecked = LogitechDeviceLogic.FreeSpinOn(wheel), IsEnabled = canChange,
                HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center, ToolTip = "Free-spinning wheel",
            };
            System.Windows.Automation.AutomationProperties.SetName(sw, "Free-spinning wheel");
            async void Switched(object s, RoutedEventArgs e) => await _devices.SetFreeSpinAsync(d, sw.IsChecked == true, wheel);
            sw.Checked += Switched;
            sw.Unchecked += Switched;
            sw.SetResourceReference(FocusVisualStyleProperty, "RodaSwitchFocus");
            var row = new DockPanel();
            row.Children.Add(sw);
            return Row("Free-spinning wheel", row, Line("when you flick it", true));
        }

        private UIElement ComputerRow(LogitechDevice d, HostSnapshot computers, bool canChange)
        {
            var keys = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var host in computers.Hosts)
            {
                int number = host.Index + 1;
                var key = new Button
                {
                    Style = (Style)FindResource("FlyoutButton"), Content = number.ToString(), MinWidth = 34, Padding = new Thickness(0, 3, 0, 3),
                    Margin = new Thickness(0, 0, 6, 0), IsEnabled = canChange,
                    ToolTip = host.IsCurrent ? $"Computer {number}: this one" : $"Send it to computer {number}. It leaves this computer at once.",
                };
                if (host.IsCurrent)   // the one this is: bold, amber line, nothing to press
                {
                    key.FontWeight = FontWeights.Bold;
                    key.Cursor = System.Windows.Input.Cursors.Arrow;
                    key.SetResourceReference(Control.BorderBrushProperty, "RodaBarAmber");
                }
                if (!host.IsCurrent)
                    key.Click += async (s, e) => { await _devices.SwitchComputerAsync(d, (byte)host.Index); await _devices.RefreshAsync(); };
                keys.Children.Add(key);
            }
            return Row("Computer", keys, null);
        }

        private UIElement Row(string label, UIElement control, UIElement right)
        {
            var row = new DockPanel { Margin = new Thickness(0, 4, 0, 4), LastChildFill = true };
            var name = Line(label, false);
            name.Width = 130;
            name.VerticalAlignment = VerticalAlignment.Center;
            DockPanel.SetDock(name, Dock.Left);
            row.Children.Add(name);
            if (right != null)
            {
                DockPanel.SetDock(right, Dock.Right);
                row.Children.Add(right);
            }
            row.Children.Add(control);
            return row;
        }

        private static TextBlock Line(string text, bool quiet, bool wrap = false)
        {
            var t = new TextBlock { Text = text, VerticalAlignment = VerticalAlignment.Center, TextWrapping = wrap ? TextWrapping.Wrap : TextWrapping.NoWrap };
            t.SetResourceReference(TextBlock.ForegroundProperty, quiet ? "RodaBarMuted" : "RodaBarText");
            t.SetResourceReference(TextBlock.FontFamilyProperty, "GlobalFontFamily");
            return t;
        }

        /// <summary>The one button that hands the devices to Roda: Logitech's own program is closed, on the user's click.</summary>
        private async void TakeOver_Click(object sender, RoutedEventArgs e)
        {
            foreach (string process in LogitechDeviceLogic.OwnerProcesses)
                foreach (Process p in Process.GetProcessesByName(process))
                    using (p)
                    {
                        try { p.Kill(); }
                        catch (Exception ex) { ShellLogger.Warning($"Mouse and keyboard: could not close {process}: {ex.Message}"); }
                    }
            await Task.Delay(1000);
            await ReadAllAsync();
        }
    }
}
