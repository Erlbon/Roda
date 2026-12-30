// Roda addition (23 Dec 2026, roadmap 3r: "stack bars for different services connecting"). Licensed under the Apache License
// 2.0, like the rest of this tree.
// Who is connected to this PC, one bar for each service in use, and what is open to others. Worked out from Windows' own
// table of TCP connections, which any account may read; nothing here opens, closes or probes anything.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Net;
using System.Net.NetworkInformation;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using static Roda.Machines.MachinesText;

namespace Roda.Machines
{
    /// <summary>A way in to this PC, in the order the bars have. Those before <see cref="Containers"/> control the PC or
    /// reach its files.</summary>
    public enum IncomingKind { RemoteDesktop, Quadrum, Ssh, Vnc, RemotePowerShell, TailRemote, SharedFolders, Ftp, Containers, Programs }

    /// <summary>One line of Windows' TCP table: a port that listens, or a connection that stands.</summary>
    public sealed record TcpEntry(bool Listening, IPAddress Local, int LocalPort, IPAddress Remote, int ProcessId);

    public sealed class IncomingDevice
    {
        public string Address { get; init; } = "";

        /// <summary>Its Tailscale name, or the name it gave Remote Desktop; null when neither is known.</summary>
        public string Name { get; init; }

        public string Shown => string.IsNullOrEmpty(Name) ? Address : Name;

        /// <summary>The address is a public one: it comes over the internet.</summary>
        public bool FromInternet { get; init; }

        /// <summary>For Remote Desktop only.</summary>
        public IncomingSession Session { get; init; }

        /// <summary>For Quadrum only; null when the Quadrum here is too old to tell.</summary>
        public QuadrumVisitor Visitor { get; init; }
    }

    /// <summary>The devices that use one service; for containers and programs, one of these for each container or program.</summary>
    public sealed record IncomingUse(IncomingKind Kind, string Part, List<IncomingDevice> Devices);

    /// <summary>Something that answers other computers: "Shared folders" and "Media, Photos".</summary>
    public sealed record OpenDoor(IncomingKind Kind, string Part, List<int> Ports);

    public sealed class IncomingReading
    {
        public List<IncomingUse> Uses { get; set; } = new List<IncomingUse>();
        public List<OpenDoor> Open { get; set; } = new List<OpenDoor>();

        /// <summary>Null when Quadrum does not share this PC.</summary>
        public QuadrumSharing Sharing { get; set; }

        public string Signature => $"{Sharing != null}/{Sharing?.Window}|" + string.Join("|", Uses.Select(u => $"{u.Kind}/{u.Part}/{string.Join(",", u.Devices.Select(d => d.Shown + d.Session?.SessionId + d.Visitor))}"));
    }

    public sealed record IncomingBar(IncomingKind Kind, string Title, string Text)
    {
        /// <summary>The service controls this PC or reaches its files: its icon is amber.</summary>
        public bool IsControl => Kind < IncomingKind.Containers;

        /// <summary>The one Remote Desktop session that Disconnect ends; 0 for none or several.</summary>
        public int SessionId { get; init; }

        /// <summary>The one person that Disconnect sends away from Quadrum; null for none or several.</summary>
        public QuadrumVisitor Visitor { get; init; }

        /// <summary>It has ended while the menu was open: it stays, dimmed, so nothing under the pointer moves.</summary>
        public bool Ended { get; init; }
    }

    public static class Incoming
    {
        public static string TitleOf(IncomingKind kind) => kind switch
        {
            IncomingKind.RemoteDesktop => L("Remote Desktop"),
            IncomingKind.Quadrum => "Quadrum",
            IncomingKind.Ssh => "SSH",
            IncomingKind.Vnc => "VNC",
            IncomingKind.RemotePowerShell => L("Remote PowerShell"),
            IncomingKind.TailRemote => "TailRemote",
            IncomingKind.SharedFolders => L("Shared folders"),
            IncomingKind.Ftp => "FTP",
            IncomingKind.Containers => L("Containers"),
            _ => L("Programs"),
        };

        private static readonly HashSet<string> FtpServers = new(StringComparer.OrdinalIgnoreCase) { "filezilla-server", "Serv-U", "xlightftpd", "vsftpd" };
        private static readonly HashSet<string> VncServers = new(StringComparer.OrdinalIgnoreCase) { "tvnserver", "winvnc", "winvnc4", "vncserver" };

        // Windows' own, on every PC: they answer on the network, but nobody chose them, and there is nothing to do about them here
        private static readonly HashSet<string> WindowsOwn = new(StringComparer.OrdinalIgnoreCase)
        {
            "", "System", "svchost", "lsass", "services", "wininit", "winlogon", "spoolsv", "smss", "csrss", "dasHost",
            "vmms", "vmcompute", "vmwp", "MsMpEng", "tailscaled",
        };

        /// <summary>Works out who uses what and what is open. Pure: everything it needs is given.</summary>
        public static IncomingReading Read(IReadOnlyList<TcpEntry> table, Func<int, string> processName, ISet<IPAddress> own,
            MachinesSnapshot snap, IReadOnlyList<string> shares, Func<QuadrumSharing> readSharing = null)
        {
            var reading = new IncomingReading();
            var names = new Dictionary<int, string>();
            string NameOf(int pid)
            {
                if (!names.TryGetValue(pid, out string name)) names[pid] = name = processName(pid) ?? "";
                return name;
            }
            var published = PublishedPorts(snap.Containers);
            var sessions = snap.IncomingSessions ?? new List<IncomingSession>();

            (IncomingKind kind, string part)? ServiceOf(TcpEntry e)
            {
                string program = NameOf(e.ProcessId);
                if (program.Equals("sshd", StringComparison.OrdinalIgnoreCase)) return (IncomingKind.Ssh, null);
                if (FtpServers.Contains(program)) return (IncomingKind.Ftp, null);
                if (VncServers.Contains(program)) return (IncomingKind.Vnc, null);
                if (program.Equals("Quadrum", StringComparison.OrdinalIgnoreCase)) return (IncomingKind.Quadrum, null);
                bool windows = WindowsOwn.Contains(program);
                if (windows)
                {
                    // these are Windows' own services; Remote Desktop is told by its sessions, which have the user too
                    if (e.ProcessId <= 4 && (e.LocalPort == 445 || e.LocalPort == 139)) return (IncomingKind.SharedFolders, null);
                    if (e.ProcessId <= 4 && (e.LocalPort == 5985 || e.LocalPort == 5986)) return (IncomingKind.RemotePowerShell, null);
                    if (e.LocalPort == 21) return (IncomingKind.Ftp, null);
                    return null;
                }
                if (published.TryGetValue(e.LocalPort, out string container)) return (IncomingKind.Containers, container);
                return e.LocalPort switch
                {
                    21 or 990 => (IncomingKind.Ftp, null),
                    22 => (IncomingKind.Ssh, null),
                    5900 => (IncomingKind.Vnc, null),
                    ClientPrograms.TailRemotePort => (IncomingKind.TailRemote, null),
                    _ => (IncomingKind.Programs, program),
                };
            }

            // ---- what is open ----
            var listening = table.Where(e => e.Listening && !IPAddress.IsLoopback(e.Local)).ToList();
            var ports = listening.Select(e => e.LocalPort).ToHashSet();
            if (snap.RemoteDesktopOn == true) reading.Open.Add(new OpenDoor(IncomingKind.RemoteDesktop, null, new List<int> { snap.RemoteDesktopPort }));
            foreach (var g in listening.Select(e => (e, s: ServiceOf(e))).Where(x => x.s != null).GroupBy(x => x.s.Value))
            {
                if (g.Key.kind == IncomingKind.SharedFolders)
                {
                    if (shares.Count > 0) reading.Open.Add(new OpenDoor(g.Key.kind, string.Join(", ", shares), new List<int>()));
                    continue;
                }
                reading.Open.Add(new OpenDoor(g.Key.kind, g.Key.part, g.Select(x => x.e.LocalPort).Distinct().OrderBy(p => p).ToList()));
            }
            reading.Open = reading.Open.OrderBy(d => d.Kind).ThenBy(d => d.Part, StringComparer.CurrentCultureIgnoreCase).ToList();

            if (reading.Open.Any(d => d.Kind == IncomingKind.Quadrum)) reading.Sharing = readSharing?.Invoke();

            // ---- who is connected ----
            if (sessions.Count > 0)
            {
                reading.Uses.Add(new IncomingUse(IncomingKind.RemoteDesktop, null, sessions.Select(s => new IncomingDevice
                {
                    Address = s.ClientAddress,
                    Name = NameIn(s) ?? (string.IsNullOrWhiteSpace(s.ClientAddress) ? L("another computer") : null),
                    FromInternet = IPAddress.TryParse(s.ClientAddress, out var a) && IsPublic(a),
                    Session = s,
                }).ToList()));
            }
            var uses = table.Where(e => !e.Listening && !IPAddress.IsLoopback(Plain(e.Remote)) && !own.Contains(Plain(e.Remote)))
                // only a port that listens takes a connection from outside; an FTP server's data connections have ports of their own
                .Where(e => ports.Contains(e.LocalPort) || FtpServers.Contains(NameOf(e.ProcessId)))
                .Select(e => (e, s: ServiceOf(e))).Where(x => x.s != null).GroupBy(x => x.s.Value);
            if (reading.Sharing?.Visitors.Count > 0)
            {
                reading.Uses.Add(new IncomingUse(IncomingKind.Quadrum, null, reading.Sharing.Visitors.Select(v =>
                {
                    var device = DeviceOf(Plain(IPAddress.Parse(v.Address)), sessions, snap.TailscalePeers);
                    return new IncomingDevice { Address = device.Address, Name = device.Name ?? v.Name, FromInternet = device.FromInternet, Visitor = v };
                }).ToList()));
            }
            foreach (var g in uses)
            {
                if (g.Key.kind == IncomingKind.Quadrum && reading.Sharing?.Answers == true) continue;   // Quadrum told it better: a connection may still wait to be let in
                var devices = g.Select(x => Plain(x.e.Remote)).Distinct().Select(a => DeviceOf(a, sessions, snap.TailscalePeers))
                    .GroupBy(d => d.Shown, StringComparer.OrdinalIgnoreCase).Select(d => d.First())
                    .OrderBy(d => d.Name == null).ThenBy(d => d.Shown, StringComparer.CurrentCultureIgnoreCase).ToList();
                reading.Uses.Add(new IncomingUse(g.Key.kind, g.Key.part, devices));
            }
            reading.Uses = reading.Uses.OrderBy(u => u.Kind).ThenBy(u => u.Part, StringComparer.CurrentCultureIgnoreCase).ToList();
            return reading;
        }

        /// <summary>The bars of a reading, one for each service in use, those that control the PC or reach its files first.</summary>
        public static List<IncomingBar> Bars(IncomingReading reading) => reading.Uses.GroupBy(u => u.Kind).OrderBy(g => g.Key).Select(g =>
        {
            if (g.Key >= IncomingKind.Containers)
                return new IncomingBar(g.Key, TitleOf(g.Key), string.Join(", ", g.Select(u => u.Devices.Count == 1 ? L("{0}: 1 device", u.Part) : L("{0}: {1} devices", u.Part, u.Devices.Count))));
            var devices = g.SelectMany(u => u.Devices).ToList();
            string first = devices[0].Session is IncomingSession s ? L("{0} from {1}", s.DisplayUser, devices[0].Shown) : devices[0].Shown;
            return new IncomingBar(g.Key, TitleOf(g.Key), devices.Count == 1 ? first : L("{0} and {1} more", first, devices.Count - 1))
            {
                SessionId = devices.Count == 1 ? devices[0].Session?.SessionId ?? 0 : 0,
                Visitor = devices.Count == 1 ? devices[0].Visitor : null,
            };
        }).ToList();

        private static string NameIn(IncomingSession s) =>
            !string.IsNullOrWhiteSpace(s.TailscalePeerName) ? s.TailscalePeerName : !string.IsNullOrWhiteSpace(s.ClientName) ? s.ClientName : null;

        private static IncomingDevice DeviceOf(IPAddress address, List<IncomingSession> sessions, IReadOnlyList<TailscalePeer> peers)
        {
            string text = address.ToString();
            string name = peers?.FirstOrDefault(p => p.Addresses.Contains(text))?.HostName
                ?? sessions.Where(s => s.ClientAddress == text).Select(NameIn).FirstOrDefault(n => n != null);
            return new IncomingDevice { Address = text, Name = name, FromInternet = IsPublic(address) };
        }

        // port to the name its line has in the Containers box: the project's when it has several containers
        private static Dictionary<int, string> PublishedPorts(IEnumerable<Machine> containers)
        {
            var map = new Dictionary<int, string>();
            foreach (var g in containers.Where(m => m.Container != null).GroupBy(m => m.Container.Project is string p ? m.Engine + "\n" + p : m.Id))
            {
                var members = g.ToList();
                foreach (var m in members.Where(m => m.State == MachineState.Running))
                    foreach (var port in m.Container.Ports.Where(p => !(IPAddress.TryParse(p.Address, out var a) && IPAddress.IsLoopback(a))))
                        map[port.Public] = members.Count > 1 ? m.Container.Project : m.DisplayName;
            }
            return map;
        }

        /// <summary>An IPv4 address that Windows writes as IPv6 (::ffff:192.0.2.1), as IPv4; no scope on a link-local one.</summary>
        public static IPAddress Plain(IPAddress a) => a.IsIPv4MappedToIPv6 ? a.MapToIPv4()
            : a.AddressFamily == AddressFamily.InterNetworkV6 && a.ScopeId != 0 ? new IPAddress(a.GetAddressBytes()) : a;

        /// <summary>Not an address of a home or office network, of Tailscale (100.64.0.0/10) or of this PC.</summary>
        public static bool IsPublic(IPAddress address)
        {
            var a = Plain(address);
            if (IPAddress.IsLoopback(a)) return false;
            var b = a.GetAddressBytes();
            if (b.Length == 4)
                return !(b[0] == 10 || b[0] == 0 || (b[0] == 172 && b[1] >= 16 && b[1] < 32) || (b[0] == 192 && b[1] == 168)
                    || (b[0] == 169 && b[1] == 254) || (b[0] == 100 && b[1] >= 64 && b[1] < 128));
            return !(a.IsIPv6LinkLocal || (b[0] & 0xFE) == 0xFC);
        }

        // ---- reading from Windows ----

        /// <summary>One reading of the TCP table. Never throws; an empty reading when Windows gives none.</summary>
        public static IncomingReading ReadNow(MachinesSnapshot snap, IReadOnlyList<string> shares)
        {
            try { var names = ProcessNames(); return Read(TcpTable(), pid => names.GetValueOrDefault(pid), OwnAddresses(), snap, shares, QuadrumSharing.Read); }
            catch { return new IncomingReading(); }
        }

        /// <summary>The folders this PC shares, by name, from the registry. Windows' own hidden ones (C$) are not kept there.</summary>
        public static List<string> Shares()
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(@"SYSTEM\CurrentControlSet\Services\LanmanServer\Shares");
                return key?.GetValueNames().Where(n => n.Length > 0 && !n.EndsWith("$")).OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList() ?? new List<string>();
            }
            catch
            {
                return new List<string>();
            }
        }

        // all at once: asking for one name makes Windows list every process each time
        private static Dictionary<int, string> ProcessNames()
        {
            var names = new Dictionary<int, string>();
            foreach (var p in Process.GetProcesses())
            {
                using (p)
                {
                    try { names[p.Id] = p.ProcessName; } catch { }   // it has ended since
                }
            }
            return names;
        }

        private static HashSet<IPAddress> OwnAddresses() =>
            NetworkInterface.GetAllNetworkInterfaces().SelectMany(n => n.GetIPProperties().UnicastAddresses).Select(a => Plain(a.Address)).ToHashSet();

        private const int OwnerPidAll = 5;   // TCP_TABLE_OWNER_PID_ALL
        private const int StateListen = 2, StateEstablished = 5;

        [DllImport("iphlpapi.dll")]
        private static extern uint GetExtendedTcpTable(IntPtr table, ref int size, bool sort, int family, int tableClass, uint reserved);

        private static List<TcpEntry> TcpTable()
        {
            var list = new List<TcpEntry>();
            foreach (bool six in new[] { false, true })
            {
                int family = six ? 23 : 2, size = 0;
                GetExtendedTcpTable(IntPtr.Zero, ref size, false, family, OwnerPidAll, 0);
                for (int attempt = 0; attempt < 4; attempt++)
                {
                    size += 4096;   // connections come and go between the two calls
                    IntPtr memory = Marshal.AllocHGlobal(size);
                    try
                    {
                        if (GetExtendedTcpTable(memory, ref size, false, family, OwnerPidAll, 0) != 0) continue;
                        int count = Marshal.ReadInt32(memory), row = six ? 56 : 24;
                        for (int i = 0; i < count; i++)
                        {
                            var bytes = new byte[row];
                            Marshal.Copy(IntPtr.Add(memory, 4 + i * row), bytes, 0, row);
                            if (Entry(bytes, six) is TcpEntry entry) list.Add(entry);
                        }
                        break;
                    }
                    finally
                    {
                        Marshal.FreeHGlobal(memory);
                    }
                }
            }
            return list;
        }

        /// <summary>One row of the table (MIB_TCPROW_OWNER_PID, or MIB_TCP6ROW_OWNER_PID); null for a state that is neither
        /// listening nor connected.</summary>
        public static TcpEntry Entry(byte[] row, bool six)
        {
            int state = BitConverter.ToInt32(row, six ? 48 : 0);
            if (state != StateListen && state != StateEstablished) return null;
            int Port(int at) => (row[at] << 8) | row[at + 1];   // network order
            return six
                ? new TcpEntry(state == StateListen, new IPAddress(row[..16]), Port(20), new IPAddress(row[24..40]), BitConverter.ToInt32(row, 52))
                : new TcpEntry(state == StateListen, new IPAddress(row[4..8]), Port(8), new IPAddress(row[12..16]), BitConverter.ToInt32(row, 20));
        }
    }

    /// <summary>The bars while the menu is open: they keep their order, a new one comes last and one that ends stays, dimmed,
    /// until the menu is opened again.</summary>
    public sealed class IncomingBarList
    {
        /// <summary>More services than this are told as a number under the bars.</summary>
        public const int Most = 5;

        private List<IncomingBar> _bars;

        public void Clear() => _bars = null;

        public IReadOnlyList<IncomingBar> Update(List<IncomingBar> now)
        {
            if (_bars == null) return _bars = now.ToList();
            var next = _bars.Select(b => now.FirstOrDefault(n => n.Kind == b.Kind) ?? b with { Ended = true, SessionId = 0 }).ToList();
            next.AddRange(now.Where(n => next.All(b => b.Kind != n.Kind)));
            return _bars = next;
        }
    }

    /// <summary>One alert the first time a device reaches this PC's files (shared folders or FTP), and none after that for the
    /// same device. Devices on the internet have a new address each time, so they give one alert a day for each service.</summary>
    public sealed class NewDeviceRule
    {
        private readonly HashSet<(IncomingKind, DateTime)> _internet = new HashSet<(IncomingKind, DateTime)>();

        /// <summary>The devices to tell about, and in <paramref name="learned"/> the names to keep.</summary>
        public List<(IncomingKind kind, IncomingDevice device)> Check(IncomingReading reading, ICollection<string> known, DateTime now, out List<string> learned)
        {
            var tell = new List<(IncomingKind, IncomingDevice)>();
            var add = new List<string>();
            bool Known(string name) => known.Contains(name, StringComparer.OrdinalIgnoreCase) || add.Contains(name, StringComparer.OrdinalIgnoreCase);
            // a device in over Remote Desktop has given that alert already
            foreach (var d in reading.Uses.Where(u => u.Kind == IncomingKind.RemoteDesktop).SelectMany(u => u.Devices))
                if (d.Name != null && !d.FromInternet && !Known(d.Shown)) add.Add(d.Shown);
            foreach (var use in reading.Uses.Where(u => u.Kind == IncomingKind.SharedFolders || u.Kind == IncomingKind.Ftp))
                foreach (var d in use.Devices)
                {
                    if (d.FromInternet)
                    {
                        if (_internet.Add((use.Kind, now.Date))) tell.Add((use.Kind, d));
                    }
                    else if (!Known(d.Shown))
                    {
                        add.Add(d.Shown);
                        tell.Add((use.Kind, d));
                    }
                }
            learned = add;
            return tell;
        }
    }
}
