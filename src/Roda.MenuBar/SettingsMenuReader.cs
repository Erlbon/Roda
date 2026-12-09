// Roda addition (7 Dec 2026, 2044A, 2045A, 2046A). Licensed under the Apache License 2.0, like the rest of this tree.
// Desktop build only. What the Settings menu reads from this PC: its hardware (pages it lacks are hidden), Control
// Panel's applets (as "All Control Panel items" lists them, in Windows' own language) and the administrative tools.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.NetworkInformation;
using System.Runtime.InteropServices;
using ManagedShell.Common.Logging;
using Roda.Common.WindowsSettings;

namespace Roda.MenuBar
{
    internal static class SettingsMenuReader
    {
        #region Hardware (2044A)

        /// <summary>What Roda can tell about the PC's parts; a part whose reading fails stays unknown (its pages show).</summary>
        public static PcParts ReadParts()
        {
            PcPart known = PcPart.None, has = PcPart.None;

            void Note(PcPart part, Func<bool> read)
            {
                try
                {
                    bool present = read();
                    known |= part;
                    if (present) has |= part;
                }
                catch (Exception ex)
                {
                    ShellLogger.Debug($"Settings menu: cannot tell {part}: {ex.Message}");
                }
            }

            Note(PcPart.Battery, () =>
                (System.Windows.Forms.SystemInformation.PowerStatus.BatteryChargeStatus & System.Windows.Forms.BatteryChargeStatus.NoSystemBattery) == 0);

            int digitizer = GetSystemMetrics(SM_DIGITIZER);
            known |= PcPart.Touch | PcPart.Pen;
            if ((digitizer & (NID_INTEGRATED_TOUCH | NID_EXTERNAL_TOUCH)) != 0) has |= PcPart.Touch;
            if ((digitizer & (NID_INTEGRATED_PEN | NID_EXTERNAL_PEN)) != 0) has |= PcPart.Pen;

            Note(PcPart.Touchpad, HasTouchpad);

            NetworkInterface[] nics = null;
            try { nics = NetworkInterface.GetAllNetworkInterfaces(); }
            catch (Exception ex) { ShellLogger.Debug($"Settings menu: cannot list network adapters: {ex.Message}"); }
            if (nics != null)
            {
                Note(PcPart.WiFi, () => nics.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wireless80211));
                Note(PcPart.Cellular, () => nics.Any(n => n.NetworkInterfaceType == NetworkInterfaceType.Wwanpp
                                                       || n.NetworkInterfaceType == NetworkInterfaceType.Wwanpp2));
            }

            Note(PcPart.Bluetooth, HasBluetoothRadio);

            return new PcParts(known, has);
        }

        // a precision touchpad is a HID device on the digitizer page (0x0D) with usage 0x05
        private static bool HasTouchpad()
        {
            uint count = 0;
            uint size = (uint)Marshal.SizeOf<RAWINPUTDEVICELIST>();
            if (GetRawInputDeviceList(null, ref count, size) != 0) throw new InvalidOperationException("GetRawInputDeviceList failed");
            var devices = new RAWINPUTDEVICELIST[count];
            if (count == 0) return false;
            if (GetRawInputDeviceList(devices, ref count, size) == unchecked((uint)-1)) throw new InvalidOperationException("GetRawInputDeviceList failed");
            foreach (RAWINPUTDEVICELIST d in devices)
            {
                if (d.dwType != RIM_TYPEHID) continue;
                var info = new RID_DEVICE_INFO { cbSize = (uint)Marshal.SizeOf<RID_DEVICE_INFO>() };
                uint infoSize = info.cbSize;
                if (GetRawInputDeviceInfo(d.hDevice, RIDI_DEVICEINFO, ref info, ref infoSize) == unchecked((uint)-1)) continue;
                if (info.hid.usUsagePage == 0x0D && info.hid.usUsage == 0x05) return true;
            }
            return false;
        }

        private static bool HasBluetoothRadio()
        {
            var p = new BLUETOOTH_FIND_RADIO_PARAMS { dwSize = (uint)Marshal.SizeOf<BLUETOOTH_FIND_RADIO_PARAMS>() };
            IntPtr find = BluetoothFindFirstRadio(ref p, out IntPtr radio);
            if (find == IntPtr.Zero) return false;
            CloseHandle(radio);
            BluetoothFindRadioClose(find);
            return true;
        }

        #endregion

        #region Control Panel (2045A)

        private const string AllControlPanelItems = "shell:::{21EC2020-3AEA-1069-A2DD-08002B30309D}";

        /// <summary>Every applet "All Control Panel items" shows on this Windows. Runs COM: call on an STA thread.</summary>
        public static List<SettingsPage> ReadControlPanel()
        {
            var list = new List<SettingsPage>();
            try
            {
                Type shellType = Type.GetTypeFromProgID("Shell.Application");
                if (shellType == null) return list;
                dynamic shell = Activator.CreateInstance(shellType);
                dynamic folder = shell.NameSpace(AllControlPanelItems);
                if (folder == null) return list;
                foreach (dynamic item in folder.Items())
                {
                    string name = item.Name;
                    string path = item.Path;
                    if (string.IsNullOrWhiteSpace(name) || string.IsNullOrWhiteSpace(path)) continue;
                    string last = path.Split('\\').Last();
                    list.Add(new SettingsPage
                    {
                        Id = "cp:" + last.TrimStart(':'),
                        Name = name,
                        Target = "shell:" + path,
                        Kind = SettingsPageKind.ControlPanelApplet,
                    });
                }
                Marshal.FinalReleaseComObject(shell);
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Settings menu: cannot read Control Panel's applets: {ex.Message}");
            }
            return list;
        }

        #endregion

        #region Windows tools (2046A)

        private sealed class Tool
        {
            public string Name;
            public string File;      // under System32 unless rooted after expansion
            public string Shortcut;  // the .lnk's name in the Administrative Tools folder, lower case, no extension
        }

        // The administrative tools by their English names; each is listed when this Windows has it. Shortcuts in the
        // Administrative Tools folder that are not here are listed by their own names.
        private static readonly Tool[] KnownTools =
        {
            new Tool { Name = "Component Services", File = "comexp.msc", Shortcut = "component services" },
            new Tool { Name = "Computer Management", File = "compmgmt.msc", Shortcut = "computer management" },
            new Tool { Name = "Defragment and Optimise Drives", File = "dfrgui.exe", Shortcut = "dfrgui" },
            new Tool { Name = "Device Manager", File = "devmgmt.msc" },
            new Tool { Name = "Disk Cleanup", File = "cleanmgr.exe", Shortcut = "disk cleanup" },
            new Tool { Name = "Disk Management", File = "diskmgmt.msc" },
            new Tool { Name = "Event Viewer", File = "eventvwr.msc", Shortcut = "event viewer" },
            new Tool { Name = "Hyper-V Manager", File = "virtmgmt.msc", Shortcut = "hyper-v manager" },
            new Tool { Name = "Hyper-V Quick Create", File = @"%ProgramFiles%\Hyper-V\VMCreate.exe", Shortcut = "vmcreate" },
            new Tool { Name = "iSCSI Initiator", File = "iscsicpl.exe", Shortcut = "iscsi initiator" },
            new Tool { Name = "Local Group Policy Editor", File = "gpedit.msc" },
            new Tool { Name = "Local Security Policy", File = "secpol.msc", Shortcut = "local security policy" },
            new Tool { Name = "Local Users and Groups", File = "lusrmgr.msc" },
            new Tool { Name = "ODBC Data Sources (32-bit)", File = @"%windir%\SysWOW64\odbcad32.exe", Shortcut = "odbc data sources (32-bit)" },
            new Tool { Name = "ODBC Data Sources (64-bit)", File = "odbcad32.exe", Shortcut = "odbc data sources (64-bit)" },
            new Tool { Name = "Performance Monitor", File = "perfmon.msc", Shortcut = "performance monitor" },
            new Tool { Name = "Print Management", File = "printmanagement.msc", Shortcut = "print management" },
            new Tool { Name = "Recovery Drive", File = "RecoveryDrive.exe", Shortcut = "recoverydrive" },
            new Tool { Name = "Registry Editor", File = @"%windir%\regedit.exe", Shortcut = "registry editor" },
            new Tool { Name = "Resource Monitor", File = "resmon.exe", Shortcut = "resource monitor" },
            new Tool { Name = "Security Configuration Management", File = null, Shortcut = "security configuration management" },
            new Tool { Name = "Services", File = "services.msc", Shortcut = "services" },
            new Tool { Name = "System Configuration", File = "msconfig.exe", Shortcut = "system configuration" },
            new Tool { Name = "System Information", File = "msinfo32.exe", Shortcut = "system information" },
            new Tool { Name = "Task Scheduler", File = "taskschd.msc", Shortcut = "task scheduler" },
            new Tool { Name = "Windows Defender Firewall with Advanced Security", File = "wf.msc", Shortcut = "windows defender firewall with advanced security" },
            new Tool { Name = "Windows Memory Diagnostic", File = "MdSched.exe", Shortcut = "memory diagnostics tool" },
        };

        /// <summary>The administrative tools this Windows has (the Administrative Tools folder's shortcuts and the
        /// known tools whose file exists), one line each.</summary>
        public static List<SettingsPage> ReadTools()
        {
            var byName = new Dictionary<string, SettingsPage>(StringComparer.OrdinalIgnoreCase);
            string system32 = Environment.GetFolderPath(Environment.SpecialFolder.System);

            try
            {
                string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms), "Administrative Tools");
                if (Directory.Exists(folder))
                {
                    foreach (string lnk in Directory.GetFiles(folder, "*.lnk"))
                    {
                        string stem = Path.GetFileNameWithoutExtension(lnk);
                        Tool known = KnownTools.FirstOrDefault(t => string.Equals(t.Shortcut, stem, StringComparison.OrdinalIgnoreCase));
                        string name = known?.Name ?? stem;
                        byName[name] = ToolLine(name, lnk);
                    }
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"Settings menu: cannot read the Administrative Tools folder: {ex.Message}");
            }

            foreach (Tool t in KnownTools)
            {
                if (t.File == null || byName.ContainsKey(t.Name)) continue;
                string file = Environment.ExpandEnvironmentVariables(t.File);
                if (!Path.IsPathRooted(file)) file = Path.Combine(system32, file);
                if (File.Exists(file)) byName[t.Name] = ToolLine(t.Name, file);
            }
            return byName.Values.ToList();
        }

        private static SettingsPage ToolLine(string name, string target) => new SettingsPage
        {
            Id = "tool:" + name.ToLowerInvariant(),
            Name = name,
            Target = target,
            Kind = SettingsPageKind.WindowsTool,
        };

        #endregion

        #region Native

        private const int SM_DIGITIZER = 94;
        private const int NID_INTEGRATED_TOUCH = 0x01, NID_EXTERNAL_TOUCH = 0x02, NID_INTEGRATED_PEN = 0x04, NID_EXTERNAL_PEN = 0x08;
        private const uint RIM_TYPEHID = 2;
        private const uint RIDI_DEVICEINFO = 0x2000000b;

        [DllImport("user32.dll")]
        private static extern int GetSystemMetrics(int index);

        [StructLayout(LayoutKind.Sequential)]
        private struct RAWINPUTDEVICELIST
        {
            public IntPtr hDevice;
            public uint dwType;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RID_DEVICE_INFO_HID
        {
            public uint dwVendorId;
            public uint dwProductId;
            public uint dwVersionNumber;
            public ushort usUsagePage;
            public ushort usUsage;
        }

        // the union's largest member is the keyboard's six DWORDs; the HID member is read at the union's start
        [StructLayout(LayoutKind.Explicit, Size = 32)]
        private struct RID_DEVICE_INFO
        {
            [FieldOffset(0)] public uint cbSize;
            [FieldOffset(4)] public uint dwType;
            [FieldOffset(8)] public RID_DEVICE_INFO_HID hid;
        }

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputDeviceList([In, Out] RAWINPUTDEVICELIST[] list, ref uint count, uint size);

        [DllImport("user32.dll", SetLastError = true)]
        private static extern uint GetRawInputDeviceInfo(IntPtr device, uint command, ref RID_DEVICE_INFO data, ref uint size);

        [StructLayout(LayoutKind.Sequential)]
        private struct BLUETOOTH_FIND_RADIO_PARAMS
        {
            public uint dwSize;
        }

        [DllImport("BluetoothApis.dll", SetLastError = true)]
        private static extern IntPtr BluetoothFindFirstRadio(ref BLUETOOTH_FIND_RADIO_PARAMS p, out IntPtr radio);

        [DllImport("BluetoothApis.dll", SetLastError = true)]
        private static extern bool BluetoothFindRadioClose(IntPtr find);

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool CloseHandle(IntPtr handle);

        #endregion
    }
}
#endif
