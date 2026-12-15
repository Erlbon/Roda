// Roda addition (13 Dec 2026, 2891B, 2892A). Licensed under the Apache License 2.0.
// The mouse and keyboard item (MouseMenu.xaml): the bar's mouse filled to its charge, and the pop-up's rows, made from
// what each device answers. Every change applies at once; nothing to save.

using ManagedShell.Common.Logging;
using OpenLogi.Hid;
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
    public partial class MouseMenu : UserControl
    {
        private readonly LogitechDevices _devices = LogitechDevices.Instance;
        // the speed is written once the slider has stood still for a moment, not on every step of a drag
        private readonly DispatcherTimer _speedWait;
        private Action _writeSpeed;

        public MouseMenu()
        {
            InitializeComponent();
            Roda.Common.PanelColumn.Follow(DevicesMenu);   // opens in the status panel's column, as the keyboard layout list does
            _speedWait = new DispatcherTimer(TimeSpan.FromMilliseconds(350), DispatcherPriority.Background, (s, e) =>
            {
                _speedWait.Stop();
                _writeSpeed?.Invoke();
            }, Dispatcher) { IsEnabled = false };
        }

        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            _devices.Changed += Devices_Changed;
            _devices.Start();
            ShowBar();
        }

        private void UserControl_Unloaded(object sender, RoutedEventArgs e) => _devices.Changed -= Devices_Changed;

        private void Devices_Changed() => Dispatcher.BeginInvoke(new Action(ShowBar));

        /// <summary>The bar: hidden with no device; else the mouse (or the first device) filled to its charge.</summary>
        private void ShowBar()
        {
            LogitechDevice icon = LogitechDeviceLogic.IconDevice(_devices.Devices);
            Visibility = icon == null ? Visibility.Collapsed : Visibility.Visible;
            if (icon == null) return;
            double level = (icon.BatteryPercent ?? 0) / 100.0;
            double top = 20.5 - 17 * level;   // the body runs from 3.5 to 20.5 on the 24 grid
            chargeFill.Clip = new RectangleGeometry(new Rect(0, top, 24, 24 - top));
            chargeFill.Opacity = icon.Online ? 0.42 : 0.2;
            DevicesMenu.ToolTip = icon.BatteryPercent is int pct
                ? $"{icon.Name}: {pct} %. Click for your mouse and keyboard."
                : $"{icon.Name}. Click for your mouse and keyboard.";
        }

        private async void DevicesMenu_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource == DevicesMenu) await ReadAllAsync();
        }

        private async Task ReadAllAsync()
        {
            ShowList(null);
            await _devices.RefreshAsync();
            ShowBar();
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
            meter.SetResourceReference(Border.BackgroundProperty, "SearchResultBackground0");
            var fill = new Border { HorizontalAlignment = HorizontalAlignment.Left, Opacity = d.Online ? 1 : 0.4 };
            fill.SetResourceReference(Border.BackgroundProperty, "SearchResultText");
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
                IsEnabled = canChange, Margin = new Thickness(0, 0, 10, 0),
            };
            System.Windows.Automation.AutomationProperties.SetName(slider, "Speed");
            slider.ValueChanged += (s, e) =>
            {
                ushort dpi = steps[(int)Math.Round(e.NewValue)];
                value.Text = $"{dpi} DPI";
                _writeSpeed = async () => await _devices.SetSpeedAsync(d, dpi);
                _speedWait.Stop();
                _speedWait.Start();
            };
            return Row("Speed", slider, value);
        }

        private UIElement WheelRow(LogitechDevice d, SmartShiftSnapshot wheel, bool canChange)
        {
            var sw = new CheckBox
            {
                Style = (Style)FindResource("WheelSwitch"), IsChecked = LogitechDeviceLogic.FreeSpinOn(wheel), IsEnabled = canChange,
                VerticalAlignment = VerticalAlignment.Center, ToolTip = "Free-spinning wheel",
            };
            sw.Click += async (s, e) => await _devices.SetFreeSpinAsync(d, sw.IsChecked == true, wheel);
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
                    Style = (Style)FindResource("ComputerButton"), Content = number.ToString(),
                    Tag = host.IsCurrent ? "current" : null, IsEnabled = canChange,
                    ToolTip = host.IsCurrent ? $"Computer {number}: this one" : $"Send it to computer {number}. It leaves this computer at once.",
                };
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
            t.SetResourceReference(TextBlock.ForegroundProperty, quiet ? "SearchResultSubtext" : "SearchResultText");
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
