// Roda addition (13 Dec 2026, roadmap 3aq, slice 3: the Tailscale box and 2926A). Licensed under the Apache License 2.0, like the rest of this tree.
// The other computers on the user's tailnet, read from "tailscale status --json" (reading only; nothing is changed).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Roda.Machines
{
    /// <summary>One computer on the tailnet, as Tailscale lists it.</summary>
    public sealed class TailscalePeer
    {
        public string HostName { get; set; }

        /// <summary>The MagicDNS name without the trailing dot, or null.</summary>
        public string DnsName { get; set; }

        public string Os { get; set; }
        public bool Online { get; set; }
        public List<string> Addresses { get; set; } = new List<string>();

        /// <summary>For a computer that is not saved by hand: the open Remote Desktop or SSH window to it, or null.</summary>
        public Machine OpenConnection { get; set; }

        /// <summary>What to connect to: the MagicDNS name, else the first address.</summary>
        public string Address => !string.IsNullOrEmpty(DnsName) ? DnsName : Addresses.FirstOrDefault() ?? HostName;

        /// <summary>A saved computer's address ("name", "name:3390", an address) is this peer's (2926A): the host name, the
        /// MagicDNS name or its first label, or one of its addresses, case ignored.</summary>
        public bool Matches(string savedAddress)
        {
            if (string.IsNullOrWhiteSpace(savedAddress)) return false;
            string host = savedAddress.Trim();
            int colon = host.LastIndexOf(':');
            if (colon > 0 && host.IndexOf(':') == colon) host = host.Substring(0, colon);   // not an IPv6 address
            host = host.TrimEnd('.');
            bool Is(string other) => !string.IsNullOrEmpty(other) && string.Equals(host, other, StringComparison.OrdinalIgnoreCase);
            return Is(HostName) || Is(DnsName) || Is(DnsName?.Split('.')[0]) || Addresses.Any(Is);
        }
    }

    public static class Tailscale
    {
        /// <summary>The peers in the output of "tailscale status --json"; null when Tailscale is not running and signed in
        /// (a machine of one's own is not a peer).</summary>
        public static List<TailscalePeer> ParsePeers(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;   // the program did not answer
            try
            {
                if (JsonNode.Parse(json) is not JsonObject root) return null;
                if ((string)root["BackendState"] != "Running") return null;
                var peers = new List<TailscalePeer>();
                if (root["Peer"] is JsonObject map)
                {
                    foreach (var pair in map)
                    {
                        if (pair.Value is not JsonObject p) continue;
                        string host = (string)p["HostName"];
                        if (string.IsNullOrWhiteSpace(host)) continue;
                        peers.Add(new TailscalePeer
                        {
                            HostName = host,
                            DnsName = ((string)p["DNSName"])?.TrimEnd('.'),
                            Os = (string)p["OS"],
                            Online = p["Online"] is JsonValue v && v.TryGetValue<bool>(out bool on) && on,
                            Addresses = (p["TailscaleIPs"] as JsonArray)?.Select(a => (string)a).Where(a => !string.IsNullOrEmpty(a)).ToList() ?? new List<string>(),
                        });
                    }
                }
                return peers.OrderByDescending(p => p.Online).ThenBy(p => p.HostName, StringComparer.CurrentCultureIgnoreCase).ToList();
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>Tailscale's command line program, or null when it is not installed.</summary>
        public static string ExePath()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string path = Path.Combine(pf, "Tailscale", "tailscale.exe");
            return File.Exists(path) ? path : null;
        }

        /// <summary>Reads the peers now (a short process run); null when Tailscale is missing, stopped or signed out.</summary>
        public static List<TailscalePeer> Read()
        {
            string exe = ExePath();
            if (exe == null) return null;
            return ParsePeers(Terminal.Capture(exe, "status --json", Encoding.UTF8));
        }
    }
}
