// Roda addition (25 Dec 2026, 4319C). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Diagnostics.Eventing.Reader;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using ManagedShell.Common.Logging;
using Microsoft.Win32.SafeHandles;
using Roda.InfoStamp;

namespace Roda.Common
{
    /// <summary>Windows' answer to Take out. <see cref="Programs"/> names what holds the drive, when Windows says so.</summary>
    internal sealed record TakeOutAnswer(bool Done, bool NoRights, int Error, IReadOnlyList<string> Programs);

    /// <summary>The device behind a drive letter: a stick, a USB hard disk, or none that can be taken out.</summary>
    internal static class DriveDevice
    {
        private const uint CheckVerify = 0x2D0800, QueryProperty = 0x2D1400, GetDeviceNumber = 0x2D1080;
        private const int NotReady = 21, NoMedia = 1112;
        private const int Bus1394 = 4, BusUsb = 7, BusSd = 12, BusMmc = 13;
        private const int CrRemoveVetoed = 0x17, CrAccessDenied = 0x33, CrNoSuchDevice = 0x0D;
        private const int VetoWindowsApp = 3, VetoWindowsService = 4, VetoInsufficientRights = 12, VetoAlreadyRemoved = 13;
        private const uint CapabilitiesProperty = 0x10, Removable = 4;
        private const int MaxId = 260;

        private static readonly Guid DiskInterface = new Guid("53F56307-B6BF-11D0-94F2-00A0C91EFB8B");
        private static PropertyKey InstanceId = new PropertyKey { Group = new Guid("78C34FC8-104A-4ACA-9EA4-524D52996E57"), Id = 256 };

        public static bool IsEmpty(string letter)
        {
            using SafeFileHandle drive = Open(@"\\.\" + letter);
            return !drive.IsInvalid && !DeviceIoControl(drive, CheckVerify, null, 0, null, 0, out _, IntPtr.Zero)
                && Marshal.GetLastWin32Error() is NotReady or NoMedia;
        }

        /// <summary>Windows' id of the device to take out, or null when the drive stays in the PC.</summary>
        public static string Of(string letter) => Of(letter, Find);

        /// <summary>What Windows or Roda itself runs from stays in, with every other drive in the same device.</summary>
        internal static string Of(string letter, Func<string, string> find)
        {
            string device = find(letter);
            string[] own = { Environment.SystemDirectory, AppContext.BaseDirectory };
            return device != null && own.Any(folder => find(Path.GetPathRoot(folder).TrimEnd('\\')) == device) ? null : device;
        }

        private static string Find(string letter)
        {
            using SafeFileHandle drive = Open(@"\\.\" + letter);
            if (drive.IsInvalid) return null;
            // STORAGE_PROPERTY_QUERY, all zero: the device's own description; its bus is the number at byte 28
            byte[] about = Ask(drive, QueryProperty, new byte[12], 1024);
            if (about == null || BitConverter.ToInt32(about, 28) is not (BusUsb or Bus1394 or BusSd or BusMmc)) return null;
            byte[] number = Ask(drive, GetDeviceNumber, null, 12);
            return number == null ? null : ToTakeOut(DiskWith(number));
        }

        /// <summary>The disk itself or the device it is in, whichever Windows says can be removed. It goes no further up: a hub or a dock
        /// can be removed too, with everything on it.</summary>
        private static string ToTakeOut(string disk)
        {
            if (disk == null || CM_Locate_DevNode(out uint node, disk, 0) != 0) return null;
            for (int step = 0; step < 3; step++)
            {
                int length = sizeof(uint);
                if (CM_Get_DevNode_Registry_Property(node, CapabilitiesProperty, IntPtr.Zero, out uint can, ref length, 0) == 0 && (can & Removable) != 0) return IdOf(node);
                // one more only from a part (MI_) of a device with several, as a stick that is a keyboard too
                if (step == 1 && !IdOf(node).Contains("&MI_", StringComparison.OrdinalIgnoreCase)) return null;
                if (CM_Get_Parent(out node, node, 0) != 0) return null;
            }
            return null;
        }

        private static string IdOf(uint node)
        {
            var id = new StringBuilder(MaxId);
            CM_Get_Device_ID(node, id, id.Capacity, 0);
            return id.ToString();
        }

        /// <summary>The id of the disk with this STORAGE_DEVICE_NUMBER (kind and number; the partition is left out).</summary>
        private static string DiskWith(byte[] number)
        {
            Guid kind = DiskInterface;
            if (CM_Get_Device_Interface_List_Size(out int length, ref kind, null, 0) != 0) return null;
            var list = new char[length];
            if (CM_Get_Device_Interface_List(ref kind, null, list, length, 0) != 0) return null;
            foreach (string path in new string(list).Split('\0', StringSplitOptions.RemoveEmptyEntries))
            {
                using SafeFileHandle disk = Open(path);
                if (disk.IsInvalid || Ask(disk, GetDeviceNumber, null, 12) is not byte[] own || !own.AsSpan(0, 8).SequenceEqual(number.AsSpan(0, 8))) continue;
                var id = new StringBuilder(MaxId);
                int size = id.Capacity * sizeof(char);
                return CM_Get_Device_Interface_Property(path, ref InstanceId, out _, id, ref size, 0) == 0 ? id.ToString() : null;
            }
            return null;
        }

        /// <summary>Asks Windows to let go of the device, as its own Safely Remove Hardware does. Windows says no while anything is open on
        /// it, and then nothing has changed. Can take many seconds.</summary>
        public static TakeOutAnswer TakeOut(string device)
        {
            DateTime start = DateTime.UtcNow;
            int veto = 0;
            var by = new StringBuilder(MaxId);
            int result = CM_Locate_DevNode(out uint node, device, 0);
            if (result == 0) result = CM_Request_Device_Eject(node, out veto, by, by.Capacity, 0);   // with a buffer for the name, Windows shows no message of its own
            ShellLogger.Info($"Drives: take out {device}: result {result}, veto {veto} {by}");
            if (result is 0 or CrNoSuchDevice || veto == VetoAlreadyRemoved) return new TakeOutAnswer(true, false, 0, Array.Empty<string>());
            if (result == CrAccessDenied || veto == VetoInsufficientRights) return new TakeOutAnswer(false, true, result, Array.Empty<string>());
            if (result != CrRemoveVetoed) return new TakeOutAnswer(false, false, result, Array.Empty<string>());
            List<string> programs = HoldersSince(start);
            if (programs.Count == 0 && veto is VetoWindowsApp or VetoWindowsService && by.Length > 0) programs.Add(Path.GetFileName(by.ToString()));
            return new TakeOutAnswer(false, false, 0, programs);
        }

        /// <summary>The programs that stopped a removal, from the line Windows writes in its System log for each (Kernel-PnP, 225). The line
        /// can come a moment after the answer. None when anything goes wrong: the refusal is told all the same.</summary>
        private static List<string> HoldersSince(DateTime start)
        {
            var query = new EventLogQuery("System", PathType.LogName,
                $"*[System[Provider[@Name='Microsoft-Windows-Kernel-PnP'] and EventID=225 and TimeCreated[@SystemTime>='{start:yyyy-MM-ddTHH:mm:ss.fffZ}']]]");
            var pids = new HashSet<int>();
            try
            {
                for (int tries = 0; tries < 5 && pids.Count == 0; tries++)
                {
                    Thread.Sleep(200);
                    using var reader = new EventLogReader(query);
                    while (reader.ReadEvent() is EventRecord line)
                        using (line) pids.Add(Convert.ToInt32(line.Properties[0].Value));
                }
                return TaskList.Take().Where(t => pids.Contains(t.Pid)).Select(t => (TaskFiles.Of(t.Pid) is string file ? ProgramNames.OfTask(t.Pid, file) : null) ?? t.Name).Distinct().ToList();
            }
            catch (Exception e)
            {
                ShellLogger.Warning($"Drives: could not find out what holds the drive: {e.Message}");
                return new List<string>();
            }
        }

        private static SafeFileHandle Open(string path) => CreateFile(path, 0, 3 /* others may read and write */, IntPtr.Zero, 3 /* what is there */, 0, IntPtr.Zero);

        private static byte[] Ask(SafeFileHandle device, uint what, byte[] question, int room)
        {
            var answer = new byte[room];
            return DeviceIoControl(device, what, question, question?.Length ?? 0, answer, room, out _, IntPtr.Zero) ? answer : null;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct PropertyKey
        {
            public Guid Group;
            public uint Id;
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFile(string path, uint access, uint share, IntPtr security, uint disposition, uint flags, IntPtr template);
        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool DeviceIoControl(SafeFileHandle device, uint code, byte[] input, int inputSize, byte[] output, int outputSize, out int returned, IntPtr overlapped);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_Interface_List_SizeW")]
        private static extern int CM_Get_Device_Interface_List_Size(out int length, ref Guid kind, string device, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_Interface_ListW")]
        private static extern int CM_Get_Device_Interface_List(ref Guid kind, string device, [Out] char[] list, int length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_Interface_PropertyW")]
        private static extern int CM_Get_Device_Interface_Property(string path, ref PropertyKey key, out uint type, StringBuilder value, ref int size, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Locate_DevNodeW")]
        private static extern int CM_Locate_DevNode(out uint node, string id, uint flags);
        [DllImport("cfgmgr32.dll", EntryPoint = "CM_Get_DevNode_Registry_PropertyW")]
        private static extern int CM_Get_DevNode_Registry_Property(uint node, uint property, IntPtr type, out uint value, ref int length, uint flags);
        [DllImport("cfgmgr32.dll")]
        private static extern int CM_Get_Parent(out uint parent, uint node, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Get_Device_IDW")]
        private static extern int CM_Get_Device_ID(uint node, StringBuilder id, int length, uint flags);
        [DllImport("cfgmgr32.dll", CharSet = CharSet.Unicode, EntryPoint = "CM_Request_Device_EjectW")]
        private static extern int CM_Request_Device_Eject(uint node, out int veto, StringBuilder by, int length, uint flags);
    }
}
