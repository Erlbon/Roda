// Roda addition (7 Dec 2026, 1934B, 1847C, 1949A, 1951B). Licensed under the Apache License 2.0.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace Roda.Machines
{
    /// <summary>What Roda keeps about machines, in machines.json beside settings.json: the remote computers, his own
    /// folders and what sits in them, Roda names, and whether hidden distributions show. No passwords, ever.</summary>
    public sealed class MachinesData
    {
        public List<RemoteComputer> Computers { get; set; } = new List<RemoteComputer>();

        /// <summary>Folders in his order ("Work", "Home lab").</summary>
        public List<string> Folders { get; set; } = new List<string>();

        /// <summary>Machine id to folder name.</summary>
        public Dictionary<string, string> FolderOf { get; set; } = new Dictionary<string, string>();

        /// <summary>Machine id to Roda name.</summary>
        public Dictionary<string, string> RodaNames { get; set; } = new Dictionary<string, string>();

        public bool ShowHidden { get; set; }

        /// <summary>QEMU machine folders added from elsewhere (2631A "Add a machine folder..."); those in
        /// C:\Roda\Machines are found by themselves.</summary>
        public List<string> QemuFolders { get; set; } = new List<string>();

        /// <summary>A QEMU on the PC picked in Settings (2630A), or null for Roda's own in C:\Roda\QEMU.</summary>
        public string QemuPath { get; set; }

        /// <summary>2567A: saved gateways (RD Gateways and SSH jump hosts), picked per remote computer.</summary>
        public List<RemoteGateway> Gateways { get; set; } = new List<RemoteGateway>();
    }

    public sealed class MachinesStore
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions { WriteIndented = true };
        private readonly string _file;
        private readonly object _lock = new object();

        public MachinesStore(string file)
        {
            _file = file;
            Data = Load(file);
        }

        public MachinesData Data { get; private set; }

        public event EventHandler Changed;

        public static MachinesData Load(string file)
        {
            try
            {
                if (file != null && File.Exists(file))
                {
                    var data = JsonSerializer.Deserialize<MachinesData>(File.ReadAllText(file), Options);
                    if (data != null)
                    {
                        data.Computers ??= new List<RemoteComputer>();
                        data.Folders ??= new List<string>();
                        data.FolderOf ??= new Dictionary<string, string>();
                        data.RodaNames ??= new Dictionary<string, string>();
                        data.QemuFolders ??= new List<string>();
                        data.Gateways ??= new List<RemoteGateway>();
                        return data;
                    }
                }
            }
            catch
            {
                // a broken file is kept as it is and Roda starts with an empty list; the next save replaces it
            }
            return new MachinesData();
        }

        /// <summary>Changes the data and saves it (written to a side file, then moved over the old one).</summary>
        public void Update(Action<MachinesData> change)
        {
            lock (_lock)
            {
                change(Data);
                Data.Folders = Data.Folders.Where(f => !string.IsNullOrWhiteSpace(f)).Distinct(StringComparer.OrdinalIgnoreCase).ToList();
                foreach (var id in Data.FolderOf.Where(p => !Data.Folders.Contains(p.Value, StringComparer.OrdinalIgnoreCase)).Select(p => p.Key).ToList())
                {
                    Data.FolderOf.Remove(id);
                }
                if (_file != null)
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(_file));
                    string temp = _file + ".new";
                    File.WriteAllText(temp, JsonSerializer.Serialize(Data, Options));
                    File.Move(temp, _file, true);
                }
            }
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Puts the Roda name and folder on each machine.</summary>
        public void Apply(IEnumerable<Machine> machines)
        {
            foreach (var m in machines)
            {
                // a remote computer's Roda name is its name in Roda's list (1847C); its address shows on hover
                m.RodaName = m.Remote != null ? m.Remote.Name : Data.RodaNames.TryGetValue(m.Id, out var name) ? name : null;
                m.Folder = Data.FolderOf.TryGetValue(m.Id, out var folder) ? folder : null;
            }
        }

        public RemoteGateway FindGateway(string id) =>
            string.IsNullOrWhiteSpace(id)
                ? null
                : Data.Gateways.FirstOrDefault(g => string.Equals(g.Id, id, StringComparison.OrdinalIgnoreCase));

        public List<Machine> RemoteMachines() => Data.Computers.Select(c => new Machine
        {
            Id = "remote:" + c.Id,
            Kind = c.Kind,
            InternalName = string.IsNullOrWhiteSpace(c.User) ? c.Address : c.User + "@" + c.Address,
            Remote = c,
        }).ToList();
    }
}
