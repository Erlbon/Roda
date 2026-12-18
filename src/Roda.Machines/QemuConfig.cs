// Roda addition (10 Dec 2026, 2631A, 2634C, 2638C, 2639A, 2640A). Licensed under the Apache License 2.0.
// machine.json: Roda's description of a QEMU machine, in the machine's own folder beside its disk. A machine is the
// folder: copy it to another PC and it runs there too.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Roda.Machines
{
    /// <summary>One port passed from this PC to the machine (2640A): host port to guest port.</summary>
    public sealed class QemuPort
    {
        /// <summary>"tcp" or "udp".</summary>
        public string Protocol { get; set; } = "tcp";
        public int HostPort { get; set; }
        public int GuestPort { get; set; }

        public override string ToString() => $"{Protocol}:{HostPort}->{GuestPort}";
    }

    public sealed class QemuMachineConfig
    {
        public const string FileName = "machine.json";
        public const string DiskName = "disk.qcow2";
        public const string UefiVarsName = "uefi-vars.qcow2";
        public const string SavedStateName = "saved.state";
        public const string SavedConfigName = "saved.json";
        public const string LogName = "qemu.log";
        public const string QmpName = "qmp.sock";
        public const string MigrationName = "mig.sock";
        public const string PidName = "qemu.pid";
        public const string RunName = "running.json";

        /// <summary>Stable id; the menu's id is "qemu:" + this.</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        public string Name { get; set; }

        /// <summary>2634C: "modern" (q35, UEFI) or "older" (pc, BIOS).</summary>
        public string Firmware { get; set; } = "modern";

        /// <summary>2639A: "linux", "windows" or "other"; picks devices the guest knows (Windows: AHCI disk, Intel
        /// network card; others: virtio).</summary>
        public string Guest { get; set; } = "linux";

        public int MemoryMb { get; set; } = 4096;
        public int Processors { get; set; } = 2;

        /// <summary>The disk, relative to the folder (disk.qcow2), or a full path.</summary>
        public string Disk { get; set; } = DiskName;

        /// <summary>2638C: the original disk the overlay reads from, left as it is; null when the disk is whole.</summary>
        public string BaseDisk { get; set; }

        /// <summary>A disc in the CD drive (.iso), or null.</summary>
        public string Cd { get; set; }

        /// <summary>2639A: a driver disc in a second CD drive, or null.</summary>
        public string DriverCd { get; set; }

        /// <summary>2640A: "user" (QEMU's built-in network, no driver, no administrator rights) or "none".</summary>
        public string Network { get; set; } = "user";

        public List<QemuPort> Ports { get; set; } = new List<QemuPort>();

        /// <summary>Snapshot tag to the name shown in Roda (2636A Rename: qcow2 snapshots cannot be renamed).</summary>
        public Dictionary<string, string> SnapshotNames { get; set; } = new Dictionary<string, string>();

        public DateTime Created { get; set; } = DateTime.Now;

        [JsonIgnore] public bool IsModern => !string.Equals(Firmware, "older", StringComparison.OrdinalIgnoreCase);
        [JsonIgnore] public bool IsWindows => string.Equals(Guest, "windows", StringComparison.OrdinalIgnoreCase);
        [JsonIgnore] public bool HasNetwork => !string.Equals(Network, "none", StringComparison.OrdinalIgnoreCase);

        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        };

        public string ToJson() => JsonSerializer.Serialize(this, Options);

        /// <summary>Reads machine.json text; null when it is not one.</summary>
        public static QemuMachineConfig FromJson(string json)
        {
            try
            {
                var c = JsonSerializer.Deserialize<QemuMachineConfig>(json, Options);
                if (c == null) return null;
                c.Ports ??= new List<QemuPort>();
                c.SnapshotNames ??= new Dictionary<string, string>();
                if (string.IsNullOrWhiteSpace(c.Id)) return null;
                c.MemoryMb = Math.Clamp(c.MemoryMb, 128, 1024 * 1024);
                c.Processors = Math.Clamp(c.Processors, 1, 256);
                if (string.IsNullOrWhiteSpace(c.Disk)) c.Disk = DiskName;
                return c;
            }
            catch (JsonException)
            {
                return null;
            }
        }

        public static QemuMachineConfig Load(string folder)
        {
            string file = Path.Combine(folder, FileName);
            if (!File.Exists(file)) return null;
            var c = FromJson(File.ReadAllText(file));
            if (c != null && string.IsNullOrWhiteSpace(c.Name)) c.Name = Path.GetFileName(folder.TrimEnd('\\', '/'));
            return c;
        }

        /// <summary>Writes machine.json (to a side file, then moved over the old one).</summary>
        public void Save(string folder)
        {
            string file = Path.Combine(folder, FileName);
            File.WriteAllText(file + ".new", ToJson());
            File.Move(file + ".new", file, true);
        }

        public QemuMachineConfig Clone() => FromJson(ToJson());

        /// <summary>The disk as a full path.</summary>
        public string DiskPath(string folder) => Path.IsPathRooted(Disk) ? Disk : Path.Combine(folder, Disk);

        /// <summary>The ports as one line ("tcp 2222 to 22, tcp 8080 to 80") for the Settings window; and back.</summary>
        public static string PortsText(IEnumerable<QemuPort> ports) =>
            string.Join(", ", (ports ?? Enumerable.Empty<QemuPort>()).Select(p => $"{p.Protocol} {p.HostPort} to {p.GuestPort}"));

        /// <summary>Reads "2222 to 22, udp 5353 to 53" (also "2222:22" and "2222->22"); null with a reason when a
        /// part cannot be read.</summary>
        public static List<QemuPort> ParsePorts(string text, out string problem)
        {
            problem = null;
            var list = new List<QemuPort>();
            foreach (var raw in (text ?? "").Split(new[] { ',', ';', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string part = raw.Trim();
                if (part.Length == 0) continue;
                string protocol = "tcp";
                var lower = part.ToLowerInvariant();
                if (lower.StartsWith("tcp")) { part = part.Substring(3).Trim(); }
                else if (lower.StartsWith("udp")) { protocol = "udp"; part = part.Substring(3).Trim(); }
                string[] sides = part.Split(new[] { " to ", "->", ":", " " }, StringSplitOptions.RemoveEmptyEntries).Select(s => s.Trim()).Where(s => s.Length > 0).ToArray();
                if (sides.Length != 2 || !int.TryParse(sides[0], out int host) || !int.TryParse(sides[1], out int guest) ||
                    host < 1 || host > 65535 || guest < 1 || guest > 65535)
                {
                    problem = MachinesText.L("Could not read \"{0}\": write ports as 2222 to 22.", raw.Trim());
                    return null;
                }
                if (list.Any(p => p.Protocol == protocol && p.HostPort == host))
                {
                    problem = MachinesText.L("Port {0} is passed twice.", host);
                    return null;
                }
                list.Add(new QemuPort { Protocol = protocol, HostPort = host, GuestPort = guest });
            }
            return list;
        }
    }
}
