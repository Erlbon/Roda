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

        public BluetoothFlyout()
        {
            InitializeComponent();
            IconFrame.MakeKeyboardSwitch(radioSwitch);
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

        private async Task ReadStateAsync()
        {
            bool? on = await Radios.IsOnAsync(PcRadio.Bluetooth);
            radioSwitch.IsChecked = on == true;
            radioSwitch.IsEnabled = on != null;
            if (on != null) StateRead?.Invoke(on == true);
        }

        private async void RadioSwitch_Click(object sender, RoutedEventArgs e)
        {
            bool wanted = radioSwitch.IsChecked == true;
            if (!await Radios.SetAsync(PcRadio.Bluetooth, wanted)) OpenWindowsPage();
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
