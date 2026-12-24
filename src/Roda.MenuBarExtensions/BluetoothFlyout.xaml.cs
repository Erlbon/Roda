// Roda addition (15 Dec 2026, 3136A). Licensed under the Apache License 2.0.
// The Bluetooth pop-up (BluetoothFlyout.xaml). The radio is switched through Windows' own radio switches (Radios); when Windows
// will not (a hardware switch, airplane mode), Windows' own Bluetooth page opens instead.

using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Common;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;

namespace Roda.MenuBarExtensions
{
    public partial class BluetoothFlyout : UserControl
    {
        /// <summary>Raised on the UI thread after the radio's state was read or changed (true on, false off).</summary>
        public event Action<bool> StateRead;

        private bool _filling;

        public BluetoothFlyout()
        {
            InitializeComponent();
        }

        /// <summary>Called when the pop-up opens: the switch's state and the connected devices.</summary>
        public async Task ReadAsync()
        {
            await ReadStateAsync();
            List<(string Name, int? Battery)> devices = await Task.Run(BluetoothBatteries.ReadConnected);
            deviceList.Children.Clear();
            if (devices.Count == 0) deviceList.Children.Add(FlyoutRow.Create("No device connected", quiet: true));
            foreach ((string name, int? battery) in devices)
                deviceList.Children.Add(FlyoutRow.Create(name, battery is int pct ? pct + " %" : null));
        }

        private async Task ReadStateAsync() => ShowState(await Radios.IsOnAsync(PcRadio.Bluetooth));

        /// <summary>Puts the switch where the radio is; the radio is left alone.</summary>
        internal void ShowState(bool? on)
        {
            _filling = true;
            radioSwitch.IsChecked = on == true;
            _filling = false;
            radioSwitch.IsEnabled = on != null;
            if (on != null) StateRead?.Invoke(on == true);
        }

        /// <summary>Works the radio; a test counts the calls instead.</summary>
        internal Func<bool, Task<bool>> SetRadio = on => Radios.SetAsync(PcRadio.Bluetooth, on);

        /// <summary>The switch was flipped: by a click, by a key or by a screen reader.</summary>
        private async void RadioSwitch_Changed(object sender, RoutedEventArgs e)
        {
            if (_filling) return;
            if (!await SetRadio(radioSwitch.IsChecked == true)) OpenWindowsPage();
            await ReadStateAsync();
        }

        private void Settings_Click(object sender, RoutedEventArgs e) => OpenWindowsPage();

        private static void OpenWindowsPage()
        {
            try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("ms-settings:bluetooth") { UseShellExecute = true }); }
            catch (Exception ex) { ShellLogger.Warning("Bluetooth: could not open Windows' Bluetooth settings: " + ex.Message); }
        }
    }
}
