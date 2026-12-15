// Roda addition (12 Dec 2026, 2890-2892). Licensed under the Apache License 2.0.
using OpenLogi.Core.DeviceInfo;
using OpenLogi.Hid;
using Roda.MenuBarExtensions;
using System;
using System.Collections.Generic;
using Xunit;

namespace Roda.Network.Tests
{
    public class LogitechDeviceLogicTests
    {
        [Fact]
        public void Options_plus_running_means_Roda_changes_nothing()
        {
            Assert.Equal("Logi Options+", LogitechDeviceLogic.OwningProgram(new[] { "explorer", "LogiOptionsPlus_Agent" }));
            Assert.Null(LogitechDeviceLogic.OwningProgram(new[] { "explorer", "Roda" }));
        }

        [Fact]
        public void Lists_mice_and_keyboards_once_preferring_the_link_that_answers()
        {
            var devices = LogitechDeviceLogic.ToDevices(new[]
            {
                Inventory("Bolt Receiver", Paired(1, "MX Master 3S", DeviceKind.Mouse, online: false, battery: 40),
                                           Paired(2, "MX Keys", DeviceKind.Keyboard, online: true, battery: 55),
                                           Paired(3, "Zone Vibe", DeviceKind.Headset, online: true, battery: 90)),
                Inventory("MX Master 3S", Paired(0xFF, "MX Master 3S", DeviceKind.Mouse, online: true, battery: 80)),
            });

            Assert.Equal(new[] { "MX Master 3S", "MX Keys" }, devices.ConvertAll(d => d.Name));
            Assert.True(devices[0].Online);
            Assert.Equal(80, devices[0].BatteryPercent);
            Assert.Null(devices[0].Receiver);
            Assert.Equal("Bolt Receiver", devices[1].Receiver);
        }

        [Fact]
        public void The_icon_stands_for_the_mouse()
        {
            var keys = new LogitechDevice { Name = "MX Keys", Kind = DeviceKind.Keyboard, Online = true };
            var mouse = new LogitechDevice { Name = "MX Master 3S", Kind = DeviceKind.Mouse, Online = false };
            Assert.Same(mouse, LogitechDeviceLogic.IconDevice(new[] { keys, mouse }));
            Assert.Null(LogitechDeviceLogic.IconDevice(new List<LogitechDevice>()));
        }

        [Fact]
        public void Bluetooth_batteries_list_connected_mice_and_keyboards_once_and_leave_the_rest()
        {
            Guid mouse = Guid.NewGuid(), keys = Guid.NewGuid(), pad = Guid.NewGuid(), off = Guid.NewGuid();
            var devices = BluetoothBatteryLogic.Devices(new[]
            {
                new PnpNode(@"BTHLE\DEV_A1\x", mouse, "Bluetooth", "Pebble M350", 62, true),
                new PnpNode(@"HID\x", mouse, "Mouse", "HID mouse", null, null),
                new PnpNode(@"BTHLE\DEV_A1\y", mouse, "Bluetooth", "Pebble M350", 62, true),     // a second node of the same device
                new PnpNode(@"BTHENUM\DEV_B2\x", keys, "Bluetooth", "K380", 90, true),
                new PnpNode(@"HID\y", keys, "Keyboard", "HID keyboard", null, null),
                new PnpNode(@"BTHLE\DEV_C3\x", pad, "Bluetooth", "Controller", 44, true),         // no keyboard or mouse part
                new PnpNode(@"BTHLE\DEV_D4\x", off, "Bluetooth", "Old mouse", 20, false),         // last level of a device that is off
                new PnpNode(@"HID\z", off, "Mouse", "HID mouse", null, null),
            });

            Assert.Equal(new[] { "Pebble M350", "K380" }, devices.ConvertAll(d => d.Name));
            Assert.Equal(new[] { DeviceKind.Mouse, DeviceKind.Keyboard }, devices.ConvertAll(d => d.Kind));
            Assert.Equal(62, devices[0].BatteryPercent);
            Assert.Null(devices[0].Route);
        }

        [Fact]
        public void A_Logitech_mouse_over_Bluetooth_stays_the_Logitech_entry()
        {
            var logitech = new List<LogitechDevice> { new LogitechDevice { Name = "MX Anywhere 2S", Kind = DeviceKind.Mouse, Online = true } };
            var windows = new[]
            {
                new LogitechDevice { Name = "mx anywhere 2s", Kind = DeviceKind.Mouse, Online = true, BatteryPercent = 20 },
                new LogitechDevice { Name = "K380", Kind = DeviceKind.Keyboard, Online = true, BatteryPercent = 90 },
            };

            Assert.Equal(new[] { "MX Anywhere 2S", "K380" }, BluetoothBatteryLogic.Merge(logitech, windows).ConvertAll(d => d.Name));
        }

        [Fact]
        public void The_Bluetooth_flyout_lists_each_connected_Bluetooth_device_once_with_its_battery_when_known()
        {
            Guid phone = Guid.NewGuid(), pad = Guid.NewGuid(), off = Guid.NewGuid(), usb = Guid.NewGuid();
            var nodes = new[]
            {
                new PnpNode(@"BTHENUM\DEV_1\a", phone, "Bluetooth", "Phone", null, true),
                new PnpNode(@"BTHENUM\DEV_1\b", phone, "Bluetooth", "Phone", null, true),          // the same device again
                new PnpNode(@"BTHLE\DEV_2\a", pad, "Bluetooth", "Game pad", 44, true),
                new PnpNode(@"BTHLE\DEV_3\a", off, "Bluetooth", "Old mouse", 20, false),           // Windows keeps a stale level
                new PnpNode(@"HID\USB", usb, "Mouse", "Wired mouse", null, true),
            };
            Assert.Equal(new[] { ("Phone", (int?)null), ("Game pad", (int?)44) }, BluetoothBatteryLogic.Connected(nodes).ToArray());
        }

        [Fact]
        public void Keyboards_and_numpads_get_the_keyboard_ring_and_a_new_battery_level_keeps_the_rings()
        {
            Assert.True(MouseMenu.IsKeyboard(DeviceKind.Keyboard));
            Assert.True(MouseMenu.IsKeyboard(DeviceKind.Numpad));
            Assert.False(MouseMenu.IsKeyboard(DeviceKind.Mouse));

            var mouse = new LogitechDevice { Name = "MX Master 3S", Kind = DeviceKind.Mouse, BatteryPercent = 80 };
            var later = new LogitechDevice { Name = "MX Master 3S", Kind = DeviceKind.Mouse, BatteryPercent = 79 };
            var keys = new LogitechDevice { Name = "MX Keys", Kind = DeviceKind.Keyboard };
            Assert.Equal(MouseMenu.Signature(new[] { mouse }), MouseMenu.Signature(new[] { later }));    // same ring, an open pop-up stays
            Assert.NotEqual(MouseMenu.Signature(new[] { mouse }), MouseMenu.Signature(new[] { mouse, keys }));
        }

        [Theory]
        [InlineData(100, RingLevel.Full)]   // blue at 100 %
        [InlineData(99, RingLevel.Good)]   // green above 20 %
        [InlineData(21, RingLevel.Good)]
        [InlineData(20, RingLevel.Warn)]    // 3134B: amber at 20 % or less
        [InlineData(11, RingLevel.Warn)]
        [InlineData(10, RingLevel.Low)]     // red at 10 % or less
        [InlineData(0, RingLevel.Low)]
        public void The_ring_turns_amber_at_20_and_red_at_10(int percent, RingLevel level)
        {
            Assert.Equal(level, BatteryRingLogic.Level(percent));
        }

        [Fact]
        public void A_choice_for_one_device_keeps_the_others()
        {
            string saved = LogitechDeviceLogic.WithChoice("", "MX Master 3S", speed: 1600);
            saved = LogitechDeviceLogic.WithChoice(saved, "MX Anywhere 3", wheel: 16);
            saved = LogitechDeviceLogic.WithChoice(saved, "MX Master 3S", wheel: LogitechDeviceLogic.NeverFree);

            var all = LogitechDeviceLogic.ParseChoices(saved);
            Assert.Equal(((ushort?)1600, (byte?)255), all["MX Master 3S"]);
            Assert.Equal(((ushort?)null, (byte?)16), all["MX Anywhere 3"]);
        }

        [Theory]
        [InlineData(true, 0xFF, false)]   // a ratchet that never lets go
        [InlineData(true, 30, true)]      // frees itself when flicked
        [InlineData(false, 0, true)]      // spins freely always
        public void The_wheel_switch_reads_the_device(bool ratchet, byte autoDisengage, bool on)
        {
            Assert.Equal(on, LogitechDeviceLogic.FreeSpinOn(new SmartShiftSnapshot(ratchet, autoDisengage, 0, false)));
        }

        [Fact]
        public void Turning_the_wheel_switch_on_keeps_the_devices_own_threshold()
        {
            Assert.Equal(30, LogitechDeviceLogic.Threshold(true, new SmartShiftSnapshot(true, 30, 0, false)));
            Assert.Equal(LogitechDeviceLogic.DefaultThreshold, LogitechDeviceLogic.Threshold(true, new SmartShiftSnapshot(true, 0xFF, 0, false)));
            Assert.Equal(LogitechDeviceLogic.NeverFree, LogitechDeviceLogic.Threshold(false, new SmartShiftSnapshot(true, 30, 0, false)));
        }

        private static DeviceInventory Inventory(string receiver, params PairedDevice[] paired) => new DeviceInventory
        {
            Receiver = new ReceiverInfo { Name = receiver, VendorId = 0x046d, ProductId = 0xc548 },
            Paired = paired,
        };

        private static PairedDevice Paired(byte slot, string name, DeviceKind kind, bool online, byte battery) => new PairedDevice
        {
            Slot = slot,
            Codename = name,
            Kind = kind,
            Online = online,
            Battery = new BatteryInfo { Percentage = battery, Level = BatteryLevel.Good, Status = BatteryStatus.Discharging },
        };
    }
}
