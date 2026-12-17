// Roda addition (13 Dec 2026, Spoke-Quadrum Slice 4: card 2569A Wake-on-LAN).
// Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Threading.Tasks;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;

namespace Roda.Machines
{
    /// <summary>
    /// Wake-on-LAN support (card 2569A): parses/formats MAC addresses, builds 102-byte magic packets,
    /// learns a LAN computer's MAC via Win32 <c>SendARP</c>, broadcasts locally over UDP, or asks a
    /// saved SSH relay host (for example over Tailscale) to send the magic packet on that LAN.
    /// </summary>
    public static class WakeOnLan
    {
        [DllImport("iphlpapi.dll", ExactSpelling = true)]
        private static extern int SendARP(uint destIp, uint srcIp, byte[] macAddr, ref uint phyAddrLen);

        /// <summary>Parses a MAC address in AA:BB:CC:DD:EE:FF, AA-BB-CC-DD-EE-FF, or AABBCCDDEEFF form.</summary>
        public static bool TryParseMac(string raw, out byte[] mac)
        {
            mac = null;
            if (string.IsNullOrWhiteSpace(raw)) return false;
            var hex = new StringBuilder(12);
            foreach (char c in raw.Trim())
            {
                if (c == ':' || c == '-' || c == '.' || char.IsWhiteSpace(c)) continue;
                if (!Uri.IsHexDigit(c)) return false;
                hex.Append(c);
            }
            if (hex.Length != 12) return false;
            byte[] bytes = new byte[6];
            for (int i = 0; i < 6; i++)
            {
                if (!byte.TryParse(hex.ToString(i * 2, 2), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out bytes[i]))
                    return false;
            }
            // Reject all-zeros or all-FF broadcast address
            if (bytes.All(b => b == 0) || bytes.All(b => b == 0xFF)) return false;
            mac = bytes;
            return true;
        }

        public static string FormatMac(byte[] mac)
        {
            if (mac == null || mac.Length != 6) return "";
            return string.Join(":", mac.Select(b => b.ToString("X2", CultureInfo.InvariantCulture)));
        }

        /// <summary>Builds the standard 102-byte Wake-on-LAN magic packet (6× 0xFF + 16× MAC).</summary>
        public static byte[] BuildMagicPacket(byte[] mac)
        {
            if (mac == null || mac.Length != 6)
                throw new ArgumentException("MAC address must be 6 bytes.", nameof(mac));
            byte[] packet = new byte[102];
            for (int i = 0; i < 6; i++) packet[i] = 0xFF;
            for (int rep = 0; rep < 16; rep++)
                Buffer.BlockCopy(mac, 0, packet, 6 + rep * 6, 6);
            return packet;
        }

        /// <summary>Best-effort LAN MAC lookup via Win32 <c>SendARP</c> when the host resolves to a local IPv4 address.
        /// Never throws and returns null for off-subnet or unreachable hosts.</summary>
        public static string LearnMacFromArp(string host)
        {
            if (string.IsNullOrWhiteSpace(host)) return null;
            try
            {
                var (bareHost, _) = QuadrumLauncher.ParseHostPort(host, 0, 0);
                if (string.IsNullOrWhiteSpace(bareHost)) return null;

                IPAddress ipv4 = null;
                if (IPAddress.TryParse(bareHost, out var parsed) && parsed.AddressFamily == AddressFamily.InterNetwork)
                {
                    ipv4 = parsed;
                }
                else
                {
                    ipv4 = Dns.GetHostAddresses(bareHost).FirstOrDefault(a => a.AddressFamily == AddressFamily.InterNetwork);
                }
                if (ipv4 == null || IPAddress.IsLoopback(ipv4)) return null;

                uint dest = BitConverter.ToUInt32(ipv4.GetAddressBytes(), 0);
                byte[] buf = new byte[6];
                uint len = 6;
                if (SendARP(dest, 0, buf, ref len) == 0 && len == 6 && !buf.All(b => b == 0))
                    return FormatMac(buf);
            }
            catch
            {
            }
            return null;
        }

        /// <summary>Broadcasts a Wake-on-LAN magic packet on the local network (UDP ports 9 and 7).</summary>
        public static void SendLocal(byte[] mac)
        {
            byte[] packet = BuildMagicPacket(mac);
            using var udp = new UdpClient { EnableBroadcast = true };
            udp.Send(packet, packet.Length, new IPEndPoint(IPAddress.Broadcast, 9));
            try { udp.Send(packet, packet.Length, new IPEndPoint(IPAddress.Broadcast, 7)); } catch { }
        }

        /// <summary>Builds a portable remote shell command for sending a Wake-on-LAN magic packet from an SSH relay host.</summary>
        public static string BuildRemoteSshWakeCommand(byte[] mac)
        {
            string formatted = FormatMac(mac);
            string compact = formatted.Replace(":", "");
            return $"command -v wakeonlan >/dev/null 2>&1 && wakeonlan {formatted} || python3 -c \"import socket; s=socket.socket(socket.AF_INET,socket.SOCK_DGRAM); s.setsockopt(socket.SOL_SOCKET,socket.SO_BROADCAST,1); s.sendto(b'\\xff'*6+bytes.fromhex('{compact}')*16,('255.255.255.255',9))\"";
        }

        /// <summary>Sends a Wake-on-LAN packet either locally or through <paramref name="relay"/> (an SSH jump host on the target LAN).</summary>
        public static bool Wake(RemoteComputer pc, RemoteGateway relay, out string error)
        {
            error = null;
            if (pc == null || !TryParseMac(pc.MacAddress, out byte[] mac))
            {
                error = MachinesText.L("No network card address (MAC) is set for this computer. Add it in Edit.");
                return false;
            }

            if (relay != null && relay.IsSshJump && !string.IsNullOrWhiteSpace(relay.Host))
            {
                return SendViaSshRelay(mac, relay, out error);
            }

            try
            {
                SendLocal(mac);
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }

        private static bool SendViaSshRelay(byte[] mac, RemoteGateway relay, out string error)
        {
            error = null;
            string host = (relay.Host ?? "").Trim();
            int port = relay.Port;
            int colon = host.LastIndexOf(':');
            if (colon > 0 && host.IndexOf(':') == colon && int.TryParse(host.Substring(colon + 1), out int parsed))
            {
                host = host.Substring(0, colon);
                if (port <= 0) port = parsed;
            }
            if (!Remote.IsSafeSshToken(host))
            {
                error = MachinesText.L("The SSH wake relay address is not valid.");
                return false;
            }

            string dest = host;
            if (!string.IsNullOrWhiteSpace(relay.User))
            {
                string user = relay.User.Trim();
                if (!Remote.IsSafeSshToken(user))
                {
                    error = MachinesText.L("The SSH wake relay user name is not valid.");
                    return false;
                }
                dest = user + "@" + host;
            }

            var args = new List<string> { "-o", "BatchMode=yes", "-o", "ConnectTimeout=8" };
            if (port > 0 && port != 22 && port <= 65535)
            {
                args.Add("-p");
                args.Add(port.ToString(CultureInfo.InvariantCulture));
            }
            args.Add("--");
            args.Add(dest);
            args.Add(BuildRemoteSshWakeCommand(mac));

            try
            {
                var psi = new ProcessStartInfo("ssh.exe")
                {
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardError = true,
                };
                foreach (string a in args) psi.ArgumentList.Add(a);
                using var p = Process.Start(psi);
                if (p == null)
                {
                    error = MachinesText.L("Could not start ssh.exe for Wake-on-LAN.");
                    return false;
                }
                // read in the background so the timeout starts now: a relay that connects and hangs kept ReadToEnd waiting for good (card 3455)
                Task<string> stderrRead = p.StandardError.ReadToEndAsync();
                if (!p.WaitForExit(12000))
                {
                    try { p.Kill(true); } catch { }
                    error = MachinesText.L("Timed out sending Wake-on-LAN through the SSH relay.");
                    return false;
                }
                string stderr = stderrRead.GetAwaiter().GetResult();
                if (p.ExitCode != 0)
                {
                    error = string.IsNullOrWhiteSpace(stderr)
                        ? MachinesText.L("The SSH wake relay returned code {0}.", p.ExitCode)
                        : stderr.Trim();
                    return false;
                }
                return true;
            }
            catch (Exception ex)
            {
                error = ex.Message;
                return false;
            }
        }
    }
}
