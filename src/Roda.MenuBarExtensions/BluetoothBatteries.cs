// Roda addition (15 Dec 2026, 3130). Licensed under the Apache License 2.0.
// The battery of Bluetooth mice and keyboards that are not Logitech's HID++ kind: the level Windows itself records for a
// connected Bluetooth device (the one Settings > Bluetooth & devices shows). The approach, the two device properties and
// the keyboard/mouse detection from the device's other parts follow WattsLeft (MIT, see THIRD-PARTY-NOTICES.md).
// Read only. Desktop build only. Call it off the UI thread.

using OpenLogi.Core.DeviceInfo;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;

namespace Roda.MenuBarExtensions
{
    /// <summary>One device node as Windows lists it: its container groups the nodes of one physical device.</summary>
    public sealed record PnpNode(string InstanceId, Guid Container, string Class, string Name, int? Battery, bool? Connected);

    public static class BluetoothBatteryLogic
    {
        /// <summary>Connected Bluetooth mice and keyboards with a battery level, each once. Windows keeps the last level of a
        /// device that is switched off, so a device that is not connected is left out; so is anything that is not a mouse
        /// or keyboard (a headset, a controller).</summary>
        public static List<LogitechDevice> Devices(IEnumerable<PnpNode> nodes)
        {
            List<PnpNode> all = nodes.ToList();
            var list = new List<LogitechDevice>();
            var seen = new HashSet<Guid>();
            foreach (PnpNode n in all)
            {
                bool bluetooth = n.InstanceId.StartsWith(@"BTHLE\DEV_", StringComparison.OrdinalIgnoreCase)
                              || n.InstanceId.StartsWith(@"BTHENUM\DEV_", StringComparison.OrdinalIgnoreCase);
                if (!bluetooth || n.Connected != true || n.Battery is not (>= 0 and <= 100) || n.Container == Guid.Empty) continue;
                var parts = all.Where(x => x.Container == n.Container).Select(x => x.Class).ToList();
                DeviceKind kind = parts.Contains("Keyboard", StringComparer.OrdinalIgnoreCase) ? DeviceKind.Keyboard
                                : parts.Contains("Mouse", StringComparer.OrdinalIgnoreCase) ? DeviceKind.Mouse
                                : DeviceKind.Unknown;
                if (kind == DeviceKind.Unknown || !seen.Add(n.Container)) continue;
                list.Add(new LogitechDevice { Name = n.Name, Kind = kind, Online = true, BatteryPercent = n.Battery });
            }
            return list;
        }

        /// <summary>Every connected Bluetooth device with a name, each once, with its battery when Windows records one (for the
        /// Bluetooth flyout, 3136A).</summary>
        public static List<(string Name, int? Battery)> Connected(IEnumerable<PnpNode> nodes)
        {
            var list = new List<(string, int?)>();
            var seen = new HashSet<Guid>();
            foreach (PnpNode n in nodes)
            {
                bool bluetooth = n.InstanceId.StartsWith(@"BTHLE\DEV_", StringComparison.OrdinalIgnoreCase)
                              || n.InstanceId.StartsWith(@"BTHENUM\DEV_", StringComparison.OrdinalIgnoreCase);
                if (!bluetooth || n.Connected != true || n.Name.Length == 0 || !seen.Add(n.Container)) continue;
                list.Add((n.Name, n.Battery is (>= 0 and <= 100) ? n.Battery : null));
            }
            return list;
        }

        /// <summary>The Windows Bluetooth devices not already in <paramref name="logitech"/> (a Logitech mouse over Bluetooth is
        /// both; it stays the Logitech entry, which has the controls).</summary>
        public static List<LogitechDevice> Merge(List<LogitechDevice> logitech, IEnumerable<LogitechDevice> windows)
        {
            var merged = new List<LogitechDevice>(logitech);
            foreach (LogitechDevice w in windows)
                if (!logitech.Any(l => string.Equals(l.Name, w.Name, StringComparison.OrdinalIgnoreCase))) merged.Add(w);
            return merged;
        }
    }

    public static class BluetoothBatteries
    {
        public static List<LogitechDevice> Read() => BluetoothBatteryLogic.Devices(ReadNodes());

        public static List<(string Name, int? Battery)> ReadConnected() => BluetoothBatteryLogic.Connected(ReadNodes());

        private const uint DIGCF_PRESENT = 0x02, DIGCF_ALLCLASSES = 0x04;
        private const uint DEVPROP_TYPE_BYTE = 0x03, DEVPROP_TYPE_BOOLEAN = 0x11, DEVPROP_TYPE_GUID = 0x0D, DEVPROP_TYPE_STRING = 0x12;

        [StructLayout(LayoutKind.Sequential)]
        private struct SP_DEVINFO_DATA { public uint cbSize; public Guid ClassGuid; public uint DevInst; public IntPtr Reserved; }

        [StructLayout(LayoutKind.Sequential)]
        private struct DEVPROPKEY { public Guid fmtid; public uint pid; }

        // The battery and connected properties are not documented; they are the ones Windows' Settings page reads.
        private static readonly DEVPROPKEY BatteryKey = new() { fmtid = new Guid("104EA319-6EE2-4701-BD47-8DDBF425BBE5"), pid = 2 };
        private static readonly DEVPROPKEY ConnectedKey = new() { fmtid = new Guid("83DA6326-97A6-4088-9453-A1923F573B29"), pid = 15 };
        private static readonly DEVPROPKEY FriendlyNameKey = new() { fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), pid = 14 };
        private static readonly DEVPROPKEY ClassKey = new() { fmtid = new Guid("A45C254E-DF1C-4EFD-8020-67D146A850E0"), pid = 9 };
        private static readonly DEVPROPKEY ContainerKey = new() { fmtid = new Guid("8C7ED206-3F8A-4827-B3AB-AE9E1FAEFC6C"), pid = 2 };

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern IntPtr SetupDiGetClassDevsW(IntPtr classGuid, IntPtr enumerator, IntPtr hwndParent, uint flags);

        [DllImport("setupapi.dll", SetLastError = true)]
        private static extern bool SetupDiEnumDeviceInfo(IntPtr set, uint index, ref SP_DEVINFO_DATA data);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SetupDiGetDevicePropertyW(IntPtr set, ref SP_DEVINFO_DATA data, ref DEVPROPKEY key, out uint type,
            byte[] buffer, uint size, out uint required, uint flags);

        [DllImport("setupapi.dll", SetLastError = true, CharSet = CharSet.Unicode)]
        private static extern bool SetupDiGetDeviceInstanceIdW(IntPtr set, ref SP_DEVINFO_DATA data, StringBuilder id, uint size, out uint required);

        [DllImport("setupapi.dll")]
        private static extern bool SetupDiDestroyDeviceInfoList(IntPtr set);

        private static List<PnpNode> ReadNodes()
        {
            var nodes = new List<PnpNode>();
            IntPtr set = SetupDiGetClassDevsW(IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, DIGCF_PRESENT | DIGCF_ALLCLASSES);
            if (set == new IntPtr(-1)) return nodes;
            try
            {
                var data = new SP_DEVINFO_DATA { cbSize = (uint)Marshal.SizeOf<SP_DEVINFO_DATA>() };
                for (uint i = 0; SetupDiEnumDeviceInfo(set, i, ref data); i++)
                {
                    var id = new StringBuilder(512);
                    SetupDiGetDeviceInstanceIdW(set, ref data, id, (uint)id.Capacity, out _);
                    byte[] container = Property(set, ref data, ContainerKey, DEVPROP_TYPE_GUID);
                    nodes.Add(new PnpNode(
                        id.ToString(),
                        container is { Length: 16 } ? new Guid(container) : Guid.Empty,
                        Text(set, ref data, ClassKey) ?? "",
                        Text(set, ref data, FriendlyNameKey) ?? "",
                        Property(set, ref data, BatteryKey, DEVPROP_TYPE_BYTE) is { Length: >= 1 } b ? b[0] : null,
                        Property(set, ref data, ConnectedKey, DEVPROP_TYPE_BOOLEAN) is { Length: >= 1 } c ? c[0] != 0 : null));
                }
            }
            finally { SetupDiDestroyDeviceInfoList(set); }
            return nodes;
        }

        private static byte[] Property(IntPtr set, ref SP_DEVINFO_DATA data, DEVPROPKEY key, uint wantedType)
        {
            var buffer = new byte[16];
            if (!SetupDiGetDevicePropertyW(set, ref data, ref key, out uint type, buffer, (uint)buffer.Length, out uint size, 0) || type != wantedType) return null;
            return buffer.Take((int)Math.Min(size, (uint)buffer.Length)).ToArray();
        }

        private static string Text(IntPtr set, ref SP_DEVINFO_DATA data, DEVPROPKEY key)
        {
            var buffer = new byte[512];
            if (!SetupDiGetDevicePropertyW(set, ref data, ref key, out uint type, buffer, (uint)buffer.Length, out uint size, 0)
                || type != DEVPROP_TYPE_STRING || size < 2 || size > buffer.Length) return null;
            return Encoding.Unicode.GetString(buffer, 0, (int)size).TrimEnd('\0', ' ');
        }
    }
}
