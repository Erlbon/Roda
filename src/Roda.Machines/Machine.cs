// Roda addition (7 Dec 2026, 1930A-1951B). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Machines
{
    /// <summary>What runs a line in the Machines menu. KiriMachine is a Linux machine made in Kiri: a container underneath,
    /// used like a WSL distribution (4470A).</summary>
    public enum MachineKind { HyperV, Wsl, Sandbox, Rdp, Ssh, Qemu, QemuOutside, Vnc, Quadrum, Database, FileServer, Ica, TailRemote, Container, KiriMachine }

    /// <summary>A machine's state as the menu shows it. Remote computers are <see cref="Unknown"/>, or
    /// <see cref="Running"/> while a Remote Desktop or SSH window to them is open on this PC (10 Dec 2026): Roda reads
    /// only its own PC's programs and never probes the remote computer.</summary>
    public enum MachineState { Unknown, Off, Starting, Running, Stopping, Saving, Saved, Paused }

    /// <summary>One line of the menu: a virtual machine, a WSL distribution, Windows Sandbox or a remote computer.</summary>
    public sealed class Machine
    {
        /// <summary>Stable id: "hyperv:&lt;guid&gt;", "wsl:&lt;name&gt;", "sandbox", "remote:&lt;id&gt;". Roda names and
        /// tags are kept against it.</summary>
        public string Id { get; set; }

        public MachineKind Kind { get; set; }

        /// <summary>The name the engine or the user gave it (Hyper-V's name, the distribution, the address). Roda
        /// never changes it; it shows on hover when a Roda name is set (1847C, 1849A).</summary>
        public string InternalName { get; set; }

        /// <summary>The name set in Roda, or null.</summary>
        public string RodaName { get; set; }

        public string DisplayName => string.IsNullOrWhiteSpace(RodaName) ? InternalName : RodaName;

        public MachineState State { get; set; } = MachineState.Unknown;

        /// <summary>His own labels on the line (2932A: tags replaced the folders of 1951B).</summary>
        public List<string> Tags { get; set; } = new List<string>();

        /// <summary>Engine tag ("Hyper-V").</summary>
        public string Engine { get; set; }

        /// <summary>Hidden by the known-names list (1949A, Docker's distributions); shown with "Show hidden ones".</summary>
        public bool Hidden { get; set; }

        /// <summary>For remote computers: the saved entry.</summary>
        public RemoteComputer Remote { get; set; }

        /// <summary>For remote computers: the Remote Desktop Connection (mstsc) or ssh process that is connected to
        /// it now, or 0.</summary>
        public int ConnectionProcessId { get; set; }

        /// <summary>When the window of <see cref="ConnectionProcessId"/> was opened, or null.</summary>
        public DateTime? ConnectedSince { get; set; }

        /// <summary>A remote computer with an open Remote Desktop or SSH window on this PC.</summary>
        public bool IsConnected => IsRemote && ConnectionProcessId != 0;

        /// <summary>For a container (1953B) or a Kiri machine: its id, image, compose project and the program that runs it.</summary>
        public ContainerInfo Container { get; set; }

        /// <summary>For a container: the address of its web page, set in Edit mode; null when Roda finds it from the ports.</summary>
        public string WebAddress { get; set; }

        /// <summary>For QEMU machines (10 Dec 2026): the machine's folder (2631A).</summary>
        public string QemuFolder { get; set; }

        /// <summary>For QEMU machines: its machine.json.</summary>
        public QemuMachineConfig Qemu { get; set; }

        /// <summary>For QEMU machines: its snapshots, newest first (2636A); null when not read.</summary>
        public System.Collections.Generic.List<QemuSnapshot> Snapshots { get; set; }

        /// <summary>For a running QEMU machine: why QEMU will not save it now (QMP's blocked-reasons), or null.</summary>
        public string SaveBlocked { get; set; }

        /// <summary>For a running QEMU machine: its SPICE port on 127.0.0.1, or 0.</summary>
        public int SpicePort { get; set; }

        /// <summary>For a running QEMU machine: its VNC port on 127.0.0.1 (for Spoke-Quadrum, 2633A), or 0.</summary>
        public int VncPort { get; set; }

        /// <summary>For a running QEMU machine: QEMU's process id, or 0.</summary>
        public int ProcessId { get; set; }

        /// <summary>For a WSL distribution: 1 or 2 (2928A: WSL 1 is not a virtual machine), or 0 when not read.</summary>
        public int WslVersion { get; set; }

        /// <summary>For a running machine: when it started, where the engine says (Hyper-V, QEMU); null otherwise (2924C).</summary>
        public DateTime? Started { get; set; }

        /// <summary>For a running machine: the memory it uses now, in bytes, where it is read (QEMU); 0 otherwise (2924C).</summary>
        public long MemoryBytes { get; set; }

        /// <summary>A machine folder added from elsewhere (2631A; the menu line that added them went with 2916), not in C:\Roda\Machines.</summary>
        public bool AddedFolder { get; set; }

        public bool IsVirtual => Kind == MachineKind.HyperV || Kind == MachineKind.Sandbox || Kind == MachineKind.Qemu || Kind == MachineKind.QemuOutside;
        public bool IsRemote => Kind == MachineKind.Rdp || Kind == MachineKind.Ssh || Kind == MachineKind.Vnc || Kind == MachineKind.Quadrum
            || Kind == MachineKind.TailRemote || Kind == MachineKind.Database || Kind == MachineKind.FileServer || Kind == MachineKind.Ica;

        /// <summary>A computer you open a screen or a shell on (not a database, a file server or a Citrix entry).</summary>
        public bool IsRemoteComputer => IsRemote && Kind != MachineKind.Database && Kind != MachineKind.FileServer && Kind != MachineKind.Ica;

        public override string ToString() => $"{Id} {DisplayName} {State}";
    }

    /// <summary>2562A: per-computer device redirection choices. Clipboard and audio playback default on;
    /// microphone, camera, printers, smart cards, USB devices, and drives default off.</summary>
    public sealed class RemoteDeviceOptions
    {
        public bool Clipboard { get; set; } = true;
        /// <summary>4441B: the same for VNC, on its own and off, because VNC is not encrypted.</summary>
        public bool VncClipboard { get; set; }
        public bool AudioPlayback { get; set; } = true;
        public bool Microphone { get; set; }
        public bool Camera { get; set; }
        public bool Printers { get; set; }
        public bool SmartCards { get; set; }
        public bool Usb { get; set; }
        public System.Collections.Generic.List<string> Drives { get; set; } = new System.Collections.Generic.List<string>();
    }

    /// <summary>2563A: per-computer screen selection ("this", "all", or "selected" with 0-based monitor indices).</summary>
    public sealed class RemoteScreenOptions
    {
        public string Mode { get; set; } = "this";
        public System.Collections.Generic.List<int> MonitorIndices { get; set; } = new System.Collections.Generic.List<int>();

        public string SelectedMonitorsCsv()
        {
            if (MonitorIndices == null || MonitorIndices.Count == 0) return "";
            var sorted = new System.Collections.Generic.SortedSet<int>();
            foreach (int i in MonitorIndices) if (i >= 0) sorted.Add(i);
            return string.Join(",", sorted);
        }
    }

    /// <summary>2567A: a saved gateway (RD Gateway or SSH jump host), picked per remote computer. Never holds passwords.</summary>
    public sealed class RemoteGateway
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>"rdg" (RD Gateway) or "ssh-jump" (SSH jump host).</summary>
        public string Kind { get; set; } = "rdg";

        public string Name { get; set; }

        /// <summary>Host name or address (optionally host:port).</summary>
        public string Host { get; set; }

        /// <summary>Optional user name (never a password).</summary>
        public string User { get; set; }

        /// <summary>Optional explicit port (0 = default: 443 for RD Gateway, 22 for SSH).</summary>
        public int Port { get; set; }

        public bool IsRdGateway => string.Equals(Kind, "rdg", StringComparison.OrdinalIgnoreCase);
        public bool IsSshJump => string.Equals(Kind, "ssh-jump", StringComparison.OrdinalIgnoreCase);
        public string DisplayName => string.IsNullOrWhiteSpace(Name) ? Host : Name;
    }

    /// <summary>A remote computer in Roda's own list (1934B). Never holds a password: those stay in Windows' Credential
    /// Manager (1810C).</summary>
    public sealed class RemoteComputer
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>"rdp", "ssh", "vnc", "quadrum" or "tailremote"; a database: "sqlserver" or "postgresql" (2976A); a file server: "ftp",
        /// "ftps", "sftp", "webdav" or "smb" (2981A).</summary>
        public string Protocol { get; set; } = "rdp";

        /// <summary>A database's name (2977A), or a file server's folder or share (2981A); null for the rest.</summary>
        public string Path { get; set; }

        public string Name { get; set; }

        /// <summary>Host name or address, with ":port" for RDP/VNC/Quadrum when not default.</summary>
        public string Address { get; set; }

        public string User { get; set; }

        /// <summary>SSH, VNC or Quadrum port when not default; 0 = default.</summary>
        public int Port { get; set; }

        /// <summary>An SSH host from .ssh\config is opened by its alias, so the config's own settings apply.</summary>
        public string SshAlias { get; set; }

        /// <summary>An .rdp file it came from, opened as it is.</summary>
        public string RdpFile { get; set; }

        /// <summary>The program it opens with (<see cref="ClientProgram.Id"/>), or null for the default of its protocol (2933A).</summary>
        public string OpenWith { get; set; }

        /// <summary>2562A: per-computer device sharing choices (null = default safe values).</summary>
        public RemoteDeviceOptions Devices { get; set; }

        /// <summary>2563A: per-computer screen selection (null = this screen).</summary>
        public RemoteScreenOptions Screens { get; set; }

        /// <summary>2567A: id of a saved gateway in MachinesData.Gateways, or null.</summary>
        public string GatewayId { get; set; }

        /// <summary>2569A: network card MAC address (AA:BB:CC:DD:EE:FF) for Wake-on-LAN, learned on LAN or typed in.</summary>
        public string MacAddress { get; set; }

        /// <summary>2569A: send Wake-on-LAN before connecting.</summary>
        public bool WakeBeforeConnect { get; set; }

        /// <summary>2569A: optional saved SSH jump host id used to relay Wake-on-LAN when away from the target LAN.</summary>
        public string WakeRelayGatewayId { get; set; }

        public MachineKind Kind =>
            string.Equals(Protocol, "ssh", StringComparison.OrdinalIgnoreCase) ? MachineKind.Ssh
            : string.Equals(Protocol, "vnc", StringComparison.OrdinalIgnoreCase) ? MachineKind.Vnc
            : string.Equals(Protocol, "quadrum", StringComparison.OrdinalIgnoreCase) ? MachineKind.Quadrum
            : string.Equals(Protocol, "tailremote", StringComparison.OrdinalIgnoreCase) ? MachineKind.TailRemote
            : string.Equals(Protocol, "ica", StringComparison.OrdinalIgnoreCase) ? MachineKind.Ica
            : ServerProtocols.Databases.Contains(Protocol?.ToLowerInvariant()) ? MachineKind.Database
            : ServerProtocols.Files.Contains(Protocol?.ToLowerInvariant()) ? MachineKind.FileServer
            : MachineKind.Rdp;
    }

    /// <summary>The kinds of database (2976A, 2977A) and file server (2981A) a saved entry can be, and the mark each carries.</summary>
    public static class ServerProtocols
    {
        public static readonly string[] Databases = { "sqlserver", "postgresql" };
        public static readonly string[] Files = { "ftp", "ftps", "sftp", "webdav", "smb" };

        /// <summary>The mark on a line: "SQL Server", "PostgreSQL", "FTP", "SFTP"...; null for any other protocol.</summary>
        public static string Mark(string protocol) => protocol?.ToLowerInvariant() switch
        {
            "sqlserver" => "SQL Server",
            "postgresql" => "PostgreSQL",
            "ftp" => "FTP",
            "ftps" => "FTPS",
            "sftp" => "SFTP",
            "webdav" => "WebDAV",
            "smb" => "SMB",
            "ica" => "ICA",
            _ => null,
        };
    }
}
