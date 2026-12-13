// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// The plain rules behind the menu-bar network item (NetworkMenu), kept apart from the Windows calls so they can be
// tested: which Wi-Fi networks can be joined, the profile Windows is given, signal bars, bands, how a wired link is
// named, and what a failed check means.
// Decided by Erlend on 4 Dec 2026: 1177A, 1178B, 1179B, 1180A, 1181C; additions 1190A-1202A.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;
using System.Text;
using System.Text.RegularExpressions;

namespace Roda.MenuBarExtensions
{
    /// <summary>
    /// What kind of Wi-Fi network it is, for joining. Open, Personal (WPA2) and Wpa3Personal (1202A) can be joined;
    /// EnhancedOpen (OWE), Enterprise and Old cannot.
    /// </summary>
    public enum WifiKind { Open, Personal, Wpa3Personal, EnhancedOpen, Enterprise, Old }

    /// <summary>The Wi-Fi band of a network (1200B).</summary>
    [Flags]
    public enum WifiBand { None = 0, Ghz24 = 1, Ghz5 = 2, Ghz6 = 4 }

    /// <summary>One activity LED under the wired icon (Erlend, 13 Dec 2026): lit while its byte count has moved within the
    /// last 3 seconds, so a line in use shows a steady light instead of a headache-inducing flicker.</summary>
    public sealed class ActivityLed
    {
        public static readonly TimeSpan Hold = TimeSpan.FromSeconds(3);
        private long _bytes = -1;
        private DateTime _moved = DateTime.MinValue;

        /// <summary>Takes the counter's latest reading; true while the LED is lit. The first reading only sets the start.</summary>
        public bool Read(long bytes, DateTime now)
        {
            if (_bytes >= 0 && bytes != _bytes) _moved = now;
            _bytes = bytes;
            return now - _moved < Hold;
        }
    }

    public static class NetworkLogic
    {
        // DOT11_AUTH_ALGORITHM (wlantypes.h)
        public const int AuthOpen = 1, AuthSharedKey = 2, AuthWpa = 3, AuthWpaPsk = 4, AuthWpaNone = 5, AuthRsna = 6,
                         AuthRsnaPsk = 7, AuthWpa3Ent192 = 8, AuthWpa3Sae = 9, AuthOwe = 10, AuthWpa3Ent = 11;
        // DOT11_CIPHER_ALGORITHM
        public const int CipherNone = 0, CipherWep40 = 1, CipherTkip = 2, CipherCcmp = 4, CipherWep104 = 5, CipherWep = 0x101;

        /// <summary>Sorts a network into a kind from the default auth and cipher Windows reports for it.</summary>
        public static WifiKind Classify(int auth, int cipher, bool securityEnabled)
        {
            if (auth == AuthOpen && (!securityEnabled || cipher == CipherNone)) return WifiKind.Open;
            switch (auth)
            {
                case AuthRsnaPsk:
                    return cipher == CipherTkip ? WifiKind.Old : WifiKind.Personal;
                case AuthWpa3Sae:
                    return WifiKind.Wpa3Personal;
                case AuthOwe:
                    return WifiKind.EnhancedOpen;
                case AuthRsna:
                case AuthWpa:
                case AuthWpa3Ent192:
                case AuthWpa3Ent:
                    return WifiKind.Enterprise;
                default:
                    return WifiKind.Old; // WPA1-Personal, WEP (open or shared key with a WEP cipher), WPA-None
            }
        }

        public static bool CanJoin(WifiKind kind) => kind == WifiKind.Open || kind == WifiKind.Personal || kind == WifiKind.Wpa3Personal;

        public static bool NeedsKey(WifiKind kind) => kind == WifiKind.Personal || kind == WifiKind.Wpa3Personal;

        /// <summary>The short text shown beside a network.</summary>
        public static string KindText(WifiKind kind)
        {
            switch (kind)
            {
                case WifiKind.Open: return "open";
                case WifiKind.Personal: return "WPA2";
                case WifiKind.Wpa3Personal: return "WPA3";
                case WifiKind.EnhancedOpen: return "enhanced open";
                case WifiKind.Enterprise: return "enterprise";
                default: return "old security";
            }
        }

        /// <summary>Why a network cannot be joined from here, or null when it can.</summary>
        public static string CannotJoinReason(WifiKind kind)
        {
            switch (kind)
            {
                case WifiKind.EnhancedOpen: return "Enhanced Open (OWE) networks cannot be joined from here yet.";
                case WifiKind.Enterprise: return "Enterprise (company login) networks cannot be joined from here yet.";
                case WifiKind.Old: return "This network uses old security (WEP, WPA1 or TKIP only), which is not supported.";
                default: return null;
            }
        }

        /// <summary>Signal quality 0-100 to 0-3 lit bars.</summary>
        public static int Bars(int signalQuality)
        {
            if (signalQuality >= 67) return 3;
            if (signalQuality >= 34) return 2;
            if (signalQuality > 0) return 1;
            return 0;
        }

        /// <summary>A centre frequency in kHz (as WLAN_BSS_ENTRY gives it) to its band.</summary>
        public static WifiBand BandOf(long kHz)
        {
            if (kHz >= 2400000 && kHz < 2500000) return WifiBand.Ghz24;
            if (kHz >= 5925000 && kHz <= 7125000) return WifiBand.Ghz6; // checked before 5 GHz: 5.925 GHz is 6 GHz
            if (kHz >= 4900000 && kHz < 5925000) return WifiBand.Ghz5;
            return WifiBand.None;
        }

        /// <summary>"2.4 GHz", "5 GHz", "2.4 + 5 GHz"; empty when not known.</summary>
        public static string BandText(WifiBand bands)
        {
            List<string> parts = new List<string>();
            if (bands.HasFlag(WifiBand.Ghz24)) parts.Add("2.4");
            if (bands.HasFlag(WifiBand.Ghz5)) parts.Add("5");
            if (bands.HasFlag(WifiBand.Ghz6)) parts.Add("6");
            return parts.Count == 0 ? "" : string.Join(" + ", parts) + " GHz";
        }

        /// <summary>A WPA2/WPA3 key: 8 to 63 characters, or exactly 64 hex digits.</summary>
        public static bool IsValidPersonalKey(string key)
        {
            if (key == null) return false;
            if (key.Length >= 8 && key.Length <= 63) return true;
            if (key.Length != 64) return false;
            foreach (char c in key) if (!Uri.IsHexDigit(c)) return false;
            return true;
        }

        /// <summary>
        /// The Wi-Fi profile Windows is given: open, WPA2PSK/AES or WPA3SAE/AES (1202A). <paramref name="auto"/> makes Windows
        /// join it by itself when in range (networks remembered on the stick, 1196A); <paramref name="hidden"/> lets it join a
        /// network that does not broadcast its name (1195A).
        /// </summary>
        public static string BuildProfileXml(string ssid, byte[] ssidBytes, WifiKind kind, string key, bool auto = false, bool hidden = false)
        {
            string name = SecurityElement.Escape(ssid ?? "");
            StringBuilder hex = new StringBuilder();
            if (ssidBytes != null) foreach (byte b in ssidBytes) hex.Append(b.ToString("X2"));

            StringBuilder x = new StringBuilder();
            x.Append("<?xml version=\"1.0\"?>\r\n");
            x.Append("<WLANProfile xmlns=\"http://www.microsoft.com/networking/WLAN/profile/v1\">\r\n");
            x.Append("  <name>").Append(name).Append("</name>\r\n");
            x.Append("  <SSIDConfig><SSID>");
            if (hex.Length > 0) x.Append("<hex>").Append(hex).Append("</hex>");
            x.Append("<name>").Append(name).Append("</name></SSID>");
            if (hidden) x.Append("<nonBroadcast>true</nonBroadcast>");
            x.Append("</SSIDConfig>\r\n");
            x.Append("  <connectionType>ESS</connectionType>\r\n");
            x.Append("  <connectionMode>").Append(auto ? "auto" : "manual").Append("</connectionMode>\r\n");
            x.Append("  <MSM><security>\r\n");
            if (kind == WifiKind.Open)
            {
                x.Append("    <authEncryption><authentication>open</authentication><encryption>none</encryption><useOneX>false</useOneX></authEncryption>\r\n");
            }
            else
            {
                bool rawHex = key != null && key.Length == 64;
                string auth = kind == WifiKind.Wpa3Personal ? "WPA3SAE" : "WPA2PSK";
                x.Append("    <authEncryption><authentication>").Append(auth)
                 .Append("</authentication><encryption>AES</encryption><useOneX>false</useOneX></authEncryption>\r\n");
                x.Append("    <sharedKey><keyType>").Append(rawHex ? "networkKey" : "passPhrase")
                 .Append("</keyType><protected>false</protected><keyMaterial>")
                 .Append(SecurityElement.Escape(key ?? "")).Append("</keyMaterial></sharedKey>\r\n");
            }
            x.Append("  </security></MSM>\r\n");
            x.Append("</WLANProfile>\r\n");
            return x.ToString();
        }

        /// <summary>The file name a remembered network gets on the stick: its SSID bytes in hex (safe for any name).</summary>
        public static string StickFileName(byte[] ssidBytes)
        {
            StringBuilder hex = new StringBuilder();
            if (ssidBytes != null) foreach (byte b in ssidBytes) hex.Append(b.ToString("X2"));
            return "wifi-" + (hex.Length == 0 ? "empty" : hex.ToString()) + ".xml";
        }

        /// <summary>
        /// The name shown for a wired link. A phone shared over USB (tethering) shows up as a wired adapter:
        /// Android as "Remote NDIS", an iPhone as "Apple Mobile Device Ethernet" (Erlend, 4 Dec 2026).
        /// </summary>
        public static string WiredLabel(string adapterDescription)
        {
            string d = adapterDescription ?? "";
            if (d.IndexOf("Remote NDIS", StringComparison.OrdinalIgnoreCase) >= 0 ||
                d.IndexOf("RNDIS", StringComparison.OrdinalIgnoreCase) >= 0 ||
                d.IndexOf("Apple Mobile Device Ethernet", StringComparison.OrdinalIgnoreCase) >= 0)
                return "Phone (USB tether)";
            return "Wired";
        }

        /// <summary>An address Windows gives itself when no DHCP server answered (169.254.x.x).</summary>
        public static bool IsSelfAssigned(string ipv4) => ipv4 != null && ipv4.StartsWith("169.254.", StringComparison.Ordinal);

        /// <summary>
        /// What Windows itself says about an adapter (MIB_IF_ROW2.InterfaceAndOperStatusFlags, read by GetIfTable2):
        /// a real device, one of Windows' hidden filter layers, and whether it has a port (8 Dec 2026).
        /// </summary>
        public sealed class AdapterFlags
        {
            public bool Hardware { get; set; }
            public bool Filter { get; set; }
            public bool ConnectorPresent { get; set; }
        }

        /// <summary>
        /// Whether an adapter that is up is shown as a wired link. With a gateway it is a working link. Without one it is
        /// shown only when its address failed (none, or 169.254: the router did not answer, 1190A), and it is a real
        /// adapter: not one of Windows' hidden filter layers (WFP, QoS Packet Scheduler, "...-0000") or WAN Miniports,
        /// and not one of the virtual adapters that never have a gateway (a Hyper-V switch, a VPN or Tailscale tunnel,
        /// Bluetooth). 8 Dec 2026: on a real PC every filter layer showed as "Wired: no address" and pushed the Wi-Fi
        /// section out of sight; Windows' own flags now decide, and the words are the fallback when they cannot be read.
        /// </summary>
        public static bool ShowAsWired(string description, string address, string gateway, AdapterFlags flags = null)
        {
            if (flags != null && flags.Filter) return false;
            if (gateway != null && address != null && !IsSelfAssigned(address)) return true;
            if (address != null && !IsSelfAssigned(address)) return false; // a fixed address and no gateway: a virtual switch
            string d = description ?? "";
            if (d.IndexOf("Hyper-V Network Adapter", StringComparison.OrdinalIgnoreCase) >= 0) return true; // the VM's own NIC
            if (flags != null) return flags.Hardware && flags.ConnectorPresent;
            string[] virtualWords = { "Virtual", "Hyper-V", "VPN", "Tailscale", "Wintun", "WireGuard", "TAP-", "Bluetooth", "Loopback", "VMware", "VirtualBox",
                                      "WAN Miniport", "Packet Scheduler", "LightWeight Filter", "Filter Driver", "Filter-0", "Kernel Debug", "Teredo", "6to4", "IP-HTTPS", "ISATAP" };
            return !virtualWords.Any(w => d.IndexOf(w, StringComparison.OrdinalIgnoreCase) >= 0);
        }

        /// <summary>Microsoft's connection test (1181C): the same small file Windows itself fetches.</summary>
        public const string ConnectTestUrl = "http://www.msftconnecttest.com/connecttest.txt";
        public const string ConnectTestHost = "www.msftconnecttest.com";
        /// <summary>Microsoft's address that a sign-in page catches and shows (1192A).</summary>
        public const string SignInUrl = "http://www.msftconnecttest.com/redirect";

        public static bool IsConnectTestAnswer(string body) =>
            body != null && body.StartsWith("Microsoft Connect Test", StringComparison.Ordinal);

        /// <summary>Public DNS servers (1201A): Cloudflare and Google.</summary>
        public static readonly string[] PublicDns = { "1.1.1.1", "8.8.8.8" };

        /// <summary>True when an adapter's DNS servers are exactly the public pair Roda sets (so "back" is offered).</summary>
        public static bool IsPublicDnsSet(IEnumerable<string> servers)
        {
            List<string> s = (servers ?? Enumerable.Empty<string>()).ToList();
            return s.Count == PublicDns.Length && s.SequenceEqual(PublicDns);
        }

        /// <summary>The result of the internet check, step by step (1192A).</summary>
        public enum WebResult { Unknown, Ok, SignInPage, NoAnswer }

        /// <summary>The line under the top when the internet check says no; null when the web answered.</summary>
        public static string DiagnosisLine(bool? routerAnswers, bool? namesResolve, WebResult web)
        {
            if (web == WebResult.Ok || web == WebResult.Unknown) return null;
            string Yn(bool? b) => b == null ? "?" : b.Value ? "yes" : "no";
            string w = web == WebResult.SignInPage ? "a sign-in page answered" : "no answer";
            return "Router answers " + Yn(routerAnswers) + "  ·  Names resolve " + Yn(namesResolve) + "  ·  Web: " + w;
        }

        /// <summary>
        /// 1199A: a failure reason that means the key (or the security setup) is the problem, so the key is asked for
        /// again. WLAN reason codes from 0x48000 up to 0x4FFFF are the security module's (WLAN_REASON_CODE_MSMSEC_BASE);
        /// with no reason at all, the key is the likely cause too.
        /// </summary>
        public static bool IsKeyProblem(uint reasonCode) => reasonCode == 0 || (reasonCode >= 0x48000 && reasonCode <= 0x4FFFF);

        /// <summary>A link speed in bits per second as "1 Gbit/s", "100 Mbit/s", "866.7 Mbit/s" (1193A); empty when unknown.</summary>
        public static string SpeedText(long bitsPerSecond)
        {
            if (bitsPerSecond <= 0) return "";
            if (bitsPerSecond >= 1000000000L && bitsPerSecond % 100000000L == 0)
                return (bitsPerSecond / 1000000000.0).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " Gbit/s";
            double mbit = bitsPerSecond / 1000000.0;
            return mbit.ToString(mbit >= 100 ? "0.#" : "0.##", System.Globalization.CultureInfo.InvariantCulture) + " Mbit/s";
        }

        /// <summary>A MAC address as "3C-52-82-0A-1B-2C" (1193A); empty when there is none.</summary>
        public static string MacText(byte[] mac)
        {
            if (mac == null || mac.Length == 0) return "";
            return string.Join("-", mac.Select(b => b.ToString("X2")));
        }

        /// <summary>An SSID's bytes as text (UTF-8, as Windows shows them); a hidden network has no name.</summary>
        public static string SsidText(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return "";
            return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
        }

        /// <summary>
        /// 1198A: the INF files (text) that serve one of a driverless device's hardware IDs and are network drivers
        /// (Class=Net). IDs are matched as whole tokens, case-insensitive.
        /// </summary>
        public static bool InfServes(string infText, IEnumerable<string> hardwareIds)
        {
            if (string.IsNullOrEmpty(infText)) return false;
            if (!Regex.IsMatch(infText, @"^\s*Class\s*=\s*""?Net""?\s*(;.*)?$", RegexOptions.IgnoreCase | RegexOptions.Multiline)) return false;
            foreach (string id in hardwareIds ?? Enumerable.Empty<string>())
            {
                if (string.IsNullOrWhiteSpace(id)) continue;
                string pattern = @"(?<![\w&\\])" + Regex.Escape(id) + @"(?![\w&])";
                if (Regex.IsMatch(infText, pattern, RegexOptions.IgnoreCase)) return true;
            }
            return false;
        }
    }
}
