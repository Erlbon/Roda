// Roda addition (25 Dec 2026, 4319C). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Roda.Common.Localization;
using Roda.Common.Updates;

namespace Roda.Common
{
    /// <summary>Asked: it has not answered yet. Unreadable: a locked or unformatted drive, or a network drive that is away.
    /// Empty: a card reader or a disc drive with nothing in it.</summary>
    public enum DriveAnswer { Asked, Ready, Unreadable, Empty }

    /// <summary>One drive or partition with a letter.</summary>
    public sealed record DriveLine(string Root)
    {
        public DriveType Type { get; init; }
        public DriveAnswer State { get; init; }
        public string Label { get; init; }
        public long Free { get; init; }
        public long Size { get; init; }
        /// <summary>What Take out takes out: Windows' id of the stick, or of the USB hard disk. Null for a drive that stays in.</summary>
        public string Device { get; init; }

        public string Letter => Root.TrimEnd('\\');

        public bool IsStick => Device != null && State != DriveAnswer.Empty;

        /// <summary>Its own name, or what kind of drive it is.</summary>
        public string Name => !string.IsNullOrWhiteSpace(Label) ? Label : AutoTranslate.Text(Type switch
        {
            DriveType.Network => "Network drive",
            DriveType.CDRom => "Disc drive",
            DriveType.Removable => Device != null ? "USB stick" : "Removable drive",
            _ => Device != null ? "USB disk" : "Disk",
        });

        public string Says => State switch
        {
            DriveAnswer.Asked => AutoTranslate.Text("Not answering yet"),
            DriveAnswer.Empty => AutoTranslate.Text("Empty"),
            DriveAnswer.Unreadable => AutoTranslate.Text(Type == DriveType.Network ? "Not connected" : "Locked (BitLocker) or not readable"),
            _ => string.Format(AutoTranslate.Text("{0} free"), SizeText(Free)),
        };

        private static string SizeText(long bytes)
        {
            const double Tb = 1024.0 * 1024 * 1024 * 1024;
            return bytes >= Tb ? $"{bytes / Tb:0.0} TB" : UpdateRules.SizeText(bytes);
        }
    }

    /// <summary>The PC's drives, for the Files menu and the stick button. Each drive is asked on a thread of its own, so one that is
    /// asleep or away holds up neither Roda nor the other drives. Everything here belongs to the UI thread.</summary>
    public sealed class DriveList
    {
        private const int DeviceArrived = 0x8000, DeviceGone = 0x8004, Volume = 2;

        public static DriveList Shared { get; } = new DriveList(Directory.GetLogicalDrives, Look);

        private readonly Func<string[]> _roots;
        private readonly Func<string, DriveLine> _look;
        private readonly Dictionary<string, object> _asking = new Dictionary<string, object>();   // the question each drive has yet to answer

        public DriveList(Func<string[]> roots, Func<string, DriveLine> look)
        {
            _roots = roots;
            _look = look;
        }

        public IReadOnlyList<DriveLine> Drives { get; private set; } = Array.Empty<DriveLine>();

        public event Action Changed;

        /// <summary>Asks all drives again. What is known of a drive stays until its new answer is in.</summary>
        public void Read() => Read(0);

        /// <summary>WM_DEVICECHANGE, which Windows sends to every top-level window: a drive has come or gone. Its letters are at byte 12,
        /// one bit for each. Nothing known of them holds any more, for another stick may have the letter now.</summary>
        public void OnDeviceChange(IntPtr what, IntPtr about)
        {
            if ((what == DeviceArrived || what == DeviceGone) && about != IntPtr.Zero && Marshal.ReadInt32(about, 4) == Volume) Read(Marshal.ReadInt32(about, 12));
        }

        private void Read(int changed)
        {
            bool Same(string root) => (changed & 1 << root[0] - 'A') == 0;
            string[] roots = _roots();
            foreach (string root in _asking.Keys.Where(r => !Same(r)).ToArray()) _asking.Remove(root);
            Set(roots.Select(root => Drives.FirstOrDefault(d => d.Root == root && Same(root)) ?? new DriveLine(root)));
            foreach (string root in roots) Ask(root);
        }

        private async void Ask(string root)
        {
            var question = new object();
            if (!_asking.TryAdd(root, question)) return;
            DriveLine answer = await Task.Factory.StartNew(() => _look(root), CancellationToken.None, TaskCreationOptions.LongRunning, TaskScheduler.Default);
            if (_asking.GetValueOrDefault(root) != question) return;   // the drive has come or gone since: this is about the one before
            _asking.Remove(root);
            Set(Drives.Select(d => d.Root == root ? answer : d));
        }

        private void Set(IEnumerable<DriveLine> drives)
        {
            DriveLine[] now = drives.ToArray();
            if (now.SequenceEqual(Drives)) return;
            Drives = now;
            Changed?.Invoke();
        }

        private static DriveLine Look(string root)
        {
            var info = new DriveInfo(root);
            var drive = new DriveLine(root) { Type = info.DriveType };
            if (drive.Type == DriveType.Network) drive = drive with { Label = ShareName(drive.Letter), State = DriveAnswer.Unreadable };
            else
            {
                bool empty = drive.Type is DriveType.Removable or DriveType.CDRom && DriveDevice.IsEmpty(drive.Letter);
                drive = drive with { Device = DriveDevice.Of(drive.Letter), State = empty ? DriveAnswer.Empty : DriveAnswer.Unreadable };
                if (empty) return drive;
            }
            try
            {
                if (!info.IsReady) return drive;
                return drive with { State = DriveAnswer.Ready, Label = drive.Label ?? info.VolumeLabel, Free = info.AvailableFreeSpace, Size = info.TotalSize };
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return drive;
            }
        }

        /// <summary>"Films" for a drive that stands for \\server\Films; Windows answers from its own list, not from the server.</summary>
        private static string ShareName(string letter)
        {
            var path = new StringBuilder(1024);
            int length = path.Capacity;
            return WNetGetConnection(letter, path, ref length) == 0 ? PathNames.LastPart(path.ToString()) : null;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetGetConnection(string local, StringBuilder remote, ref int length);
    }
}
