// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// The plain rules behind the menu-bar network item (NetworkMenu), kept apart from the Windows calls so they can be
// tested: which Wi-Fi networks can be joined, the profile Windows is given, signal bars, and how a wired link is named.
// Decided by Erlend on 4 Dec 2026: 1177A, 1178B, 1179B, 1180A, 1181C.

using System;
using System.Security;
using System.Text;

namespace CairoDesktop.MenuBarExtensions
{
    /// <summary>What kind of Wi-Fi network it is, for joining. Open and Personal can be joined (as in Ianitor's Wi-Fi window).</summary>
    public enum WifiKind { Open, Personal, Wpa3, Enterprise, Old }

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
                case AuthOwe:
                    return WifiKind.Wpa3;
                case AuthRsna:
                case AuthWpa:
                case AuthWpa3Ent192:
                case AuthWpa3Ent:
                    return WifiKind.Enterprise;
                default:
                    return WifiKind.Old; // WPA1-Personal, WEP (open or shared key with a WEP cipher), WPA-None
            }
        }

        public static bool CanJoin(WifiKind kind) => kind == WifiKind.Open || kind == WifiKind.Personal;

        /// <summary>The short text shown beside a network.</summary>
        public static string KindText(WifiKind kind)
        {
            switch (kind)
            {
                case WifiKind.Open: return "open";
                case WifiKind.Personal: return "WPA2";
                case WifiKind.Wpa3: return "WPA3";
                case WifiKind.Enterprise: return "enterprise";
                default: return "old security";
            }
        }

        /// <summary>Why a network cannot be joined from here, or null when it can.</summary>
        public static string CannotJoinReason(WifiKind kind)
        {
            switch (kind)
            {
                case WifiKind.Wpa3: return "WPA3 networks cannot be joined from here yet.";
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

        /// <summary>A WPA2 key: 8 to 63 characters, or exactly 64 hex digits.</summary>
        public static bool IsValidPersonalKey(string key)
        {
            if (key == null) return false;
            if (key.Length >= 8 && key.Length <= 63) return true;
            if (key.Length != 64) return false;
            foreach (char c in key) if (!Uri.IsHexDigit(c)) return false;
            return true;
        }

        /// <summary>The Wi-Fi profile Windows is given (same settings as Ianitor's Wi-Fi window: manual, WPA2PSK/AES or open).</summary>
        public static string BuildProfileXml(string ssid, byte[] ssidBytes, WifiKind kind, string key)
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
            x.Append("<name>").Append(name).Append("</name></SSID></SSIDConfig>\r\n");
            x.Append("  <connectionType>ESS</connectionType>\r\n");
            x.Append("  <connectionMode>manual</connectionMode>\r\n");
            x.Append("  <MSM><security>\r\n");
            if (kind == WifiKind.Open)
            {
                x.Append("    <authEncryption><authentication>open</authentication><encryption>none</encryption><useOneX>false</useOneX></authEncryption>\r\n");
            }
            else
            {
                bool rawHex = key != null && key.Length == 64;
                x.Append("    <authEncryption><authentication>WPA2PSK</authentication><encryption>AES</encryption><useOneX>false</useOneX></authEncryption>\r\n");
                x.Append("    <sharedKey><keyType>").Append(rawHex ? "networkKey" : "passPhrase")
                 .Append("</keyType><protected>false</protected><keyMaterial>")
                 .Append(SecurityElement.Escape(key ?? "")).Append("</keyMaterial></sharedKey>\r\n");
            }
            x.Append("  </security></MSM>\r\n");
            x.Append("</WLANProfile>\r\n");
            return x.ToString();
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

        /// <summary>Microsoft's connection test (1181C): the same small file Windows itself fetches.</summary>
        public const string ConnectTestUrl = "http://www.msftconnecttest.com/connecttest.txt";

        public static bool IsConnectTestAnswer(string body) =>
            body != null && body.StartsWith("Microsoft Connect Test", StringComparison.Ordinal);

        /// <summary>An SSID's bytes as text (UTF-8, as Windows shows them); a hidden network has no name.</summary>
        public static string SsidText(byte[] bytes)
        {
            if (bytes == null || bytes.Length == 0) return "";
            return Encoding.UTF8.GetString(bytes).TrimEnd('\0');
        }
    }
}
