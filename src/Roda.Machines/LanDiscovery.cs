// Roda addition (13 Dec 2026, Spoke-Quadrum Slice 4: card 2570A "Look on this network").
// Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    /// <summary>A computer announcing itself on the local network via mDNS or NetBIOS (card 2570A). Never port-scans.</summary>
    public sealed class DiscoveredLanComputer
    {
        public string Name { get; set; } = "";
        public string Address { get; set; } = "";
        public string Protocol { get; set; } = "rdp";
        public int Port { get; set; }
        public string Source { get; set; } = "mDNS";
    }

    /// <summary>
    /// On-demand local network discovery (card 2570A): runs ONLY when the user clicks "Look on this network".
    /// Listens for mDNS announcements (<c>_rdp._tcp.local</c>, <c>_rfb._tcp.local</c>, <c>_ssh._tcp.local</c>,
    /// <c>_smb._tcp.local</c>, <c>_workstation._tcp.local</c>) and reads Windows' local NetBIOS server list
    /// via <c>NetServerEnum</c>. Zero port scanning and zero external packages.
    /// </summary>
    public static class LanDiscovery
    {
        private static readonly IPAddress MdnsGroup = IPAddress.Parse("224.0.0.251");
        private const int MdnsPort = 5353;

        private static readonly (string Service, string Protocol)[] MdnsServices =
        {
            ("_rdp._tcp.local", "rdp"),
            ("_rfb._tcp.local", "vnc"),
            ("_ssh._tcp.local", "ssh"),
            ("_smb._tcp.local", "rdp"),
            ("_workstation._tcp.local", "rdp"),
        };

        /// <summary>Runs mDNS + NetBIOS discovery once and returns distinct computers (excluding this PC).</summary>
        public static async Task<List<DiscoveredLanComputer>> DiscoverAsync(TimeSpan? listenWindow = null, CancellationToken ct = default)
        {
            var window = listenWindow ?? TimeSpan.FromMilliseconds(2200);
            var mdnsTask = Task.Run(() => QueryMdns(window, ct), ct);
            var netbiosTask = Task.Run(QueryNetBios, ct);
            await Task.WhenAll(mdnsTask, netbiosTask).ConfigureAwait(false);

            string self = Environment.MachineName;
            var merged = new Dictionary<string, DiscoveredLanComputer>(StringComparer.OrdinalIgnoreCase);

            foreach (var item in mdnsTask.Result.Concat(netbiosTask.Result))
            {
                if (string.IsNullOrWhiteSpace(item.Name) || string.IsNullOrWhiteSpace(item.Address)) continue;
                if (string.Equals(item.Name, self, StringComparison.OrdinalIgnoreCase)) continue;
                string key = item.Protocol.ToLowerInvariant() + "|" + item.Address.ToLowerInvariant();
                if (!merged.ContainsKey(key))
                    merged[key] = item;
            }

            return merged.Values
                .OrderBy(c => c.Name, StringComparer.CurrentCultureIgnoreCase)
                .ThenBy(c => c.Protocol, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        /// <summary>Builds an RFC 6762 mDNS PTR query packet for <paramref name="serviceName"/>.</summary>
        public static byte[] BuildMdnsPtrQuery(string serviceName)
        {
            using var ms = new MemoryStream();
            // Header: ID=0, Flags=0, QDCOUNT=1, AN=0, NS=0, AR=0
            ms.Write(new byte[] { 0, 0, 0, 0, 0, 1, 0, 0, 0, 0, 0, 0 }, 0, 12);
            foreach (string label in serviceName.Trim('.').Split('.'))
            {
                byte[] b = Encoding.UTF8.GetBytes(label);
                ms.WriteByte((byte)Math.Min(63, b.Length));
                ms.Write(b, 0, Math.Min(63, b.Length));
            }
            ms.WriteByte(0);
            // QTYPE = PTR (12), QCLASS = IN (1) with QU=0
            ms.Write(new byte[] { 0, 12, 0, 1 }, 0, 4);
            return ms.ToArray();
        }

        /// <summary>Decodes PTR, SRV, and A records from an mDNS response packet into discovered computers.</summary>
        public static List<DiscoveredLanComputer> ParseMdnsResponse(byte[] packet, IPAddress sender = null)
        {
            var results = new List<DiscoveredLanComputer>();
            if (packet == null || packet.Length < 12) return results;

            int qd = (packet[4] << 8) | packet[5];
            int an = (packet[6] << 8) | packet[7];
            int ns = (packet[8] << 8) | packet[9];
            int ar = (packet[10] << 8) | packet[11];

            int pos = 12;
            for (int i = 0; i < qd; i++)
            {
                if (!ReadName(packet, ref pos, out _)) return results;
                pos += 4;
                if (pos > packet.Length) return results;
            }

            var hostIps = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            var services = new List<(string Instance, string Service, string Target, int Port)>();

            int totalRr = an + ns + ar;
            for (int i = 0; i < totalRr && pos < packet.Length; i++)
            {
                if (!ReadName(packet, ref pos, out string rrName)) break;
                if (pos + 10 > packet.Length) break;

                int type = (packet[pos] << 8) | packet[pos + 1];
                int rdLen = (packet[pos + 8] << 8) | packet[pos + 9];
                pos += 10;
                int rdEnd = pos + rdLen;
                if (rdEnd > packet.Length) break;

                if (type == 1 && rdLen == 4) // A record
                {
                    string ip = new IPAddress(new[] { packet[pos], packet[pos + 1], packet[pos + 2], packet[pos + 3] }).ToString();
                    hostIps[rrName.TrimEnd('.')] = ip;
                }
                else if (type == 33 && rdLen >= 6) // SRV record
                {
                    int srvPort = (packet[pos + 4] << 8) | packet[pos + 5];
                    int targetPos = pos + 6;
                    if (ReadName(packet, ref targetPos, out string target))
                    {
                        string inst = rrName.TrimEnd('.');
                        int dot = inst.IndexOf('.');
                        string svc = dot > 0 ? inst.Substring(dot + 1) : "";
                        services.Add((inst, svc, target.TrimEnd('.'), srvPort));
                    }
                }
                else if (type == 12) // PTR record
                {
                    int ptrPos = pos;
                    if (ReadName(packet, ref ptrPos, out string instance))
                    {
                        services.Add((instance.TrimEnd('.'), rrName.TrimEnd('.'), "", 0));
                    }
                }

                pos = rdEnd;
            }

            foreach (var grp in services.GroupBy(s => s.Instance, StringComparer.OrdinalIgnoreCase))
            {
                var best = grp.FirstOrDefault(s => !string.IsNullOrEmpty(s.Target));
                string svc = !string.IsNullOrEmpty(best.Service) ? best.Service : grp.First().Service;
                string proto = ProtocolForMdnsService(svc);
                if (proto == null) continue;

                string target = best.Target;
                string address = null;
                if (!string.IsNullOrEmpty(target) && hostIps.TryGetValue(target, out string ip))
                    address = ip;
                else if (hostIps.Count == 1)
                    address = hostIps.Values.First();
                else if (!string.IsNullOrEmpty(target))
                    address = target;
                else if (sender != null && sender.AddressFamily == AddressFamily.InterNetwork)
                    address = sender.ToString();

                if (string.IsNullOrWhiteSpace(address)) continue;

                string friendly = grp.Key;
                int svcIdx = friendly.IndexOf("._", StringComparison.Ordinal);
                if (svcIdx > 0) friendly = friendly.Substring(0, svcIdx);
                // Strip MAC suffix common in Avahi _workstation announcements ("hostname [aa:bb:...]")
                int bracket = friendly.IndexOf(" [", StringComparison.Ordinal);
                if (bracket > 0) friendly = friendly.Substring(0, bracket);

                results.Add(new DiscoveredLanComputer
                {
                    Name = friendly.Trim(),
                    Address = address,
                    Protocol = proto,
                    Port = best.Port,
                    Source = "mDNS",
                });
            }

            return results;
        }

        private static string ProtocolForMdnsService(string service)
        {
            if (string.IsNullOrWhiteSpace(service)) return null;
            string s = service.TrimEnd('.').ToLowerInvariant();
            foreach (var entry in MdnsServices)
            {
                if (s.EndsWith(entry.Service, StringComparison.OrdinalIgnoreCase))
                    return entry.Protocol;
            }
            return null;
        }

        private static bool ReadName(byte[] packet, ref int pos, out string name)
        {
            var labels = new List<string>();
            int cursor = pos;
            bool jumped = false;
            int guard = 0;

            while (cursor < packet.Length && guard++ < 64)
            {
                byte len = packet[cursor];
                if (len == 0)
                {
                    if (!jumped) pos = cursor + 1;
                    name = string.Join(".", labels);
                    return true;
                }
                if ((len & 0xC0) == 0xC0)
                {
                    if (cursor + 1 >= packet.Length) { name = ""; return false; }
                    int ptr = ((len & 0x3F) << 8) | packet[cursor + 1];
                    if (!jumped) { pos = cursor + 2; jumped = true; }
                    cursor = ptr;
                    continue;
                }
                cursor++;
                if (cursor + len > packet.Length) { name = ""; return false; }
                labels.Add(Encoding.UTF8.GetString(packet, cursor, len));
                cursor += len;
            }

            name = "";
            return false;
        }

        private static List<DiscoveredLanComputer> QueryMdns(TimeSpan window, CancellationToken ct)
        {
            var found = new List<DiscoveredLanComputer>();
            try
            {
                using var udp = new UdpClient();
                udp.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
                udp.Client.Bind(new IPEndPoint(IPAddress.Any, 0));
                udp.Client.ReceiveTimeout = 250;

                var dest = new IPEndPoint(MdnsGroup, MdnsPort);
                foreach (var (service, _) in MdnsServices)
                {
                    byte[] q = BuildMdnsPtrQuery(service);
                    try { udp.Send(q, q.Length, dest); } catch { }
                }

                var deadline = DateTime.UtcNow + window;
                while (DateTime.UtcNow < deadline && !ct.IsCancellationRequested)
                {
                    try
                    {
                        IPEndPoint remote = null;
                        byte[] resp = udp.Receive(ref remote);
                        found.AddRange(ParseMdnsResponse(resp, remote?.Address));
                    }
                    catch (SocketException)
                    {
                    }
                }
            }
            catch
            {
            }
            return found;
        }

        // ---- Passive Windows NetBIOS server enumeration (no port scan) ----

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct SERVER_INFO_100
        {
            public uint sv100_platform_id;
            public string sv100_name;
        }

        [DllImport("netapi32.dll", CharSet = CharSet.Unicode)]
        private static extern int NetServerEnum(
            string serverName,
            int level,
            out IntPtr bufPtr,
            int prefMaxLen,
            out int entriesRead,
            out int totalEntries,
            uint serverType,
            string domain,
            IntPtr resumeHandle);

        [DllImport("netapi32.dll")]
        private static extern int NetApiBufferFree(IntPtr buffer);

        private static List<DiscoveredLanComputer> QueryNetBios()
        {
            var found = new List<DiscoveredLanComputer>();
            const uint SV_TYPE_WORKSTATION = 0x00000001;
            const uint SV_TYPE_SERVER = 0x00000002;
            IntPtr buf = IntPtr.Zero;
            try
            {
                int rc = NetServerEnum(null, 100, out buf, -1, out int read, out _, SV_TYPE_WORKSTATION | SV_TYPE_SERVER, null, IntPtr.Zero);
                if ((rc == 0 || rc == 234) && buf != IntPtr.Zero && read > 0)
                {
                    int size = Marshal.SizeOf<SERVER_INFO_100>();
                    for (int i = 0; i < read; i++)
                    {
                        var info = Marshal.PtrToStructure<SERVER_INFO_100>(IntPtr.Add(buf, i * size));
                        if (!string.IsNullOrWhiteSpace(info.sv100_name))
                        {
                            found.Add(new DiscoveredLanComputer
                            {
                                Name = info.sv100_name.Trim(),
                                Address = info.sv100_name.Trim(),
                                Protocol = "rdp",
                                Source = "NetBIOS",
                            });
                        }
                    }
                }
            }
            catch
            {
            }
            finally
            {
                if (buf != IntPtr.Zero) NetApiBufferFree(buf);
            }
            return found;
        }
    }
}
