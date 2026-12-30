// Roda addition (7 Dec 2026, 1934B, 1847C, 1949A, 1951B). Licensed under the Apache License 2.0.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Roda.Machines
{
    /// <summary>What Roda keeps about machines, in machines.json beside settings.json: the remote computers, his own
    /// tags, Roda names, and whether hidden distributions show. No passwords, ever.</summary>
    public sealed class MachinesData
    {
        public List<RemoteComputer> Computers { get; set; } = new List<RemoteComputer>();

        /// <summary>Machine id to his tags (2932A).</summary>
        public Dictionary<string, List<string>> Tags { get; set; } = new Dictionary<string, List<string>>();

        /// <summary>Only read from files written before tags: <see cref="MachinesStore.Load"/> turns them into tags.</summary>
        public List<string> Folders { get; set; } = new List<string>();

        /// <summary>Only read from files written before tags (machine id to folder name).</summary>
        public Dictionary<string, string> FolderOf { get; set; } = new Dictionary<string, string>();

        /// <summary>Machine id to Roda name.</summary>
        public Dictionary<string, string> RodaNames { get; set; } = new Dictionary<string, string>();

        /// <summary>Machine id to the virtual desktop Connect made for it (4392A).</summary>
        public Dictionary<string, MachineDesktop> Desktops { get; set; } = new Dictionary<string, MachineDesktop>();

        /// <summary>Machine id to the screen its desktop always opens on (2354C), by what Roda remembers that screen by.</summary>
        public Dictionary<string, string> Screens { get; set; } = new Dictionary<string, string>();

        /// <summary>Container id to the address of its web page, where he set one.</summary>
        public Dictionary<string, string> WebAddresses { get; set; } = new Dictionary<string, string>();

        public bool ShowHidden { get; set; }

        /// <summary>1955C: stopped containers show too ("Show stopped ones").</summary>
        public bool ShowStoppedContainers { get; set; }

        /// <summary>The computers that Tailscale says are offline show too ("Show offline ones").</summary>
        public bool ShowOffline { get; set; }

        /// <summary>The devices that have reached this PC's files before, by name or address: no alert for them again
        /// (<see cref="NewDeviceRule"/>).</summary>
        public List<string> KnownDevices { get; set; } = new List<string>();

        /// <summary>1957A: the one alert about Docker Desktop's own updates has been given.</summary>
        public bool DockerDesktopNoted { get; set; }

        /// <summary>QEMU machine folders added from elsewhere (2631A; the menu line that added them went with 2916); those in
        /// C:\Roda\Machines are found by themselves.</summary>
        public List<string> QemuFolders { get; set; } = new List<string>();

        /// <summary>A QEMU on the PC picked in Settings (2630A), or null for Roda's own in C:\Roda\QEMU.</summary>
        public string QemuPath { get; set; }

        /// <summary>Protocol ("rdp", "ssh") to the <see cref="ClientProgram.Id"/> its computers open with (2933A).</summary>
        public Dictionary<string, string> DefaultPrograms { get; set; } = new Dictionary<string, string>();

        /// <summary>2934B: the outgoing Remote Desktop defaults.</summary>
        public RdpDefaults RdpDefaults { get; set; } = new RdpDefaults();

        /// <summary>The boxes the user folded to their heading (<see cref="PanelBoxKind"/> names).</summary>
        public List<string> FoldedBoxes { get; set; } = new List<string>();

        /// <summary>2567A: saved gateways (RD Gateways and SSH jump hosts), picked per remote computer.</summary>
        public List<RemoteGateway> Gateways { get; set; } = new List<RemoteGateway>();

        /// <summary>The ids of the pinned machines (2972B): they are the first in their box, whether they run or not.</summary>
        public List<string> Pinned { get; set; } = new List<string>();

        /// <summary>Box name (a <see cref="PanelBoxKind"/> name, or a Programs menu category's name) to its colour's
        /// <see cref="BoxColourSet"/> id (2979B, 2980A); a box not listed has its own default.</summary>
        public Dictionary<string, string> BoxColours { get; set; } = new Dictionary<string, string>();
    }

    public sealed class MachinesStore
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };
        private readonly string _file;
        private readonly object _lock = new object();

        // True when the file exists but could not be read (a lock, not a bad file): nothing is saved over it until a read works (card 3423)
        private bool _unreadable;

        public MachinesStore(string file)
        {
            _file = file;
            Data = Load(file, out _unreadable);
        }

        public MachinesData Data { get; private set; }

        public event EventHandler Changed;

        public static MachinesData Load(string file) => Load(file, out _);

        private static MachinesData Load(string file, out bool unreadable)
        {
            unreadable = false;
            for (int attempt = 0; ; attempt++)
            {
                try
                {
                    return Read(file) ?? new MachinesData();
                }
                catch (IOException) when (attempt == 0)
                {
                    System.Threading.Thread.Sleep(300);   // antivirus or a sync tool may hold the file for a moment
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    unreadable = true;
                    return new MachinesData();
                }
                catch (Exception)
                {
                    try { File.Copy(file, file + ".bad", true); } catch (IOException) { }   // kept, so the next save does not destroy it
                    return new MachinesData();
                }
            }
        }

        private static MachinesData Read(string file)
        {
            if (file == null || !File.Exists(file)) return null;
            var data = JsonSerializer.Deserialize<MachinesData>(File.ReadAllText(file), Options);
            if (data == null) return null;
            data.Computers ??= new List<RemoteComputer>();
            data.Tags ??= new Dictionary<string, List<string>>();
            data.RodaNames ??= new Dictionary<string, string>();
            data.WebAddresses ??= new Dictionary<string, string>();
            data.QemuFolders ??= new List<string>();
            data.Gateways ??= new List<RemoteGateway>();
            data.DefaultPrograms ??= new Dictionary<string, string>();
            data.RdpDefaults ??= new RdpDefaults();
            data.FoldedBoxes ??= new List<string>();
            data.Pinned ??= new List<string>();
            data.KnownDevices ??= new List<string>();
            data.BoxColours ??= new Dictionary<string, string>();
            MigrateFolders(data);
            return data;
        }

        /// <summary>2932A: each machine's folder becomes a tag of the same name, and the folders go. A folder nothing
        /// sat in disappears with them.</summary>
        private static void MigrateFolders(MachinesData data)
        {
            foreach (var pair in data.FolderOf ?? new Dictionary<string, string>())
            {
                if (string.IsNullOrWhiteSpace(pair.Value)) continue;
                data.Tags.TryGetValue(pair.Key, out var tags);
                data.Tags[pair.Key] = PanelTags.Add(tags, pair.Value);
            }
            data.Folders = new List<string>();
            data.FolderOf = new Dictionary<string, string>();
        }

        /// <summary>Changes the data and saves it (written to a side file, then moved over the old one). With
        /// <paramref name="notify"/> false the machines are not read again (a change only the drawing depends on).</summary>
        public void Update(Action<MachinesData> change, bool notify = true)
        {
            lock (_lock)
            {
                if (_unreadable)
                {
                    var again = Load(_file, out _unreadable);
                    if (!_unreadable) Data = again;
                }
                change(Data);
                foreach (var id in Data.Tags.Where(p => p.Value == null || p.Value.Count == 0).Select(p => p.Key).ToList())
                {
                    Data.Tags.Remove(id);
                }
                if (_file != null && !_unreadable)
                {
                    Roda.Common.Helpers.AtomicFile.WriteAllText(_file, JsonSerializer.Serialize(Data, Options));
                }
            }
            if (notify) Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Puts the Roda name and tags on each machine.</summary>
        public void Apply(IEnumerable<Machine> machines)
        {
            lock (_lock)
            {
                foreach (var m in machines)
                {
                    // a remote computer's Roda name is its name in Roda's list (1847C); its address shows on hover
                    m.RodaName = m.Remote != null ? m.Remote.Name : Data.RodaNames.TryGetValue(m.Id, out var name) ? name : null;
                    m.Tags = Data.Tags.TryGetValue(m.Id, out var tags) ? new List<string>(tags) : new List<string>();
                    if (m.Kind == MachineKind.Container) m.WebAddress = Data.WebAddresses.TryGetValue(m.Id, out var web) ? web : null;
                }
            }
        }

        public RemoteGateway FindGateway(string id)
        {
            if (string.IsNullOrWhiteSpace(id)) return null;
            lock (_lock) return Data.Gateways.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));
        }

        public List<Machine> RemoteMachines()
        {
            lock (_lock)
                return Data.Computers.Select(c => new Machine
                {
                    Id = "remote:" + c.Id,
                    Kind = c.Kind,
                    InternalName = string.IsNullOrWhiteSpace(c.User) ? c.Address : c.User + "@" + c.Address,
                    Remote = c,
                }).ToList();
        }

        public List<string> QemuFolders()
        {
            lock (_lock) return Data.QemuFolders.ToList();
        }
    }
}
