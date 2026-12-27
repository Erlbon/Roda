// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// The plain rules behind the menu-bar network item (NetworkMenu), kept apart from the Windows calls so they can be
// tested: which Wi-Fi networks can be joined, the profile Windows is given, signal bars, bands, how a wired link is
// named, and what a failed check means.
// Decided by the owner on 4 Dec 2026: 1177A, 1178B, 1179B, 1180A, 1181C; additions 1190A-1202A.
// The Wi-Fi scanner's rules (13 Dec 2026, 3032A-3037B): channels, Wi-Fi kinds, security from the beacon, the least
// crowded channel per band, and the text for Copy and Save. 3038B ("B, follow the region"): only channels Windows'
// region allows are suggested, radar channels marked. 3039A ("a"): a colour per network name, and names stacked in
// the graphs. 3041A ("a"): a label per access point, its name and the end of its address.

using System;
using System.Collections.Generic;
using System.Globalization;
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

    /// <summary>One activity LED under the wired icon (the owner, 13 Dec 2026): lit for 3 seconds after real traffic, so a line in use
    /// shows one slow pulse (NetworkMenu.Pulse) instead of a headache-inducing flicker. Read once a second.</summary>
    public sealed class ActivityLed
    {
        public static readonly TimeSpan Hold = TimeSpan.FromSeconds(3);

        /// <summary>Real traffic, from one second to the next (the owner, 26 Dec 2026: "Only real traffic"). A quiet line hears a packet of
        /// 100 to 1,400 bytes every few seconds, and the pulse for each kept an idle Roda drawing.</summary>
        public const long RealTraffic = 10_000;

        private long _bytes = -1;
        private DateTime _moved = DateTime.MinValue;

        /// <summary>Takes the counter's latest reading; true while the LED is lit. The first reading only sets the start.</summary>
        public bool Read(long bytes, DateTime now)
        {
            if (_bytes >= 0 && bytes - _bytes >= RealTraffic) _moved = now;
            _bytes = bytes;
            return now - _moved < Hold;
        }
    }

    /// <summary>One access point the adapter hears (3033B), as WLAN_BSS_ENTRY gives it.</summary>
    public sealed class AccessPoint
    {
        public byte[] SsidBytes { get; set; } = new byte[0];
        public byte[] Bssid { get; set; } = new byte[0];
        /// <summary>Signal in dBm.</summary>
        public int Rssi { get; set; }
        public long FrequencyKHz { get; set; }
        /// <summary>DOT11_PHY_TYPE.</summary>
        public int PhyType { get; set; }
        public string Security { get; set; } = "";
        /// <summary>Of the network this PC is connected to (the same name): not counted against a channel.</summary>
        public bool Yours { get; set; }
        /// <summary>3040A: the maker from IEEE's list (NetworkLogic.MakerOf); "" while the list is not fetched.</summary>
        public string Maker { get; set; } = "";

        public string Ssid => NetworkLogic.SsidText(SsidBytes);
        public string Name => Ssid.Length == 0 ? "(hidden network)" : Ssid;
        public string Address => NetworkLogic.MacText(Bssid);
        public string SignalText => Rssi.ToString(CultureInfo.InvariantCulture) + " dBm";
        public WifiBand Band => NetworkLogic.BandOf(FrequencyKHz);
        public string BandName => NetworkLogic.BandText(Band);
        public int Channel => NetworkLogic.ChannelOf(FrequencyKHz);
        public string Kind => NetworkLogic.WifiGeneration(PhyType, Band);
        public override string ToString() => $"{Name}, {SignalText}";   // what a screen reader calls its row
    }

    /// <summary>The least crowded channel of one band (3034A), beside the channels the connected network uses.</summary>
    public sealed class ChannelAdvice
    {
        public WifiBand Band { get; set; }
        /// <summary>A channel on 2.4 GHz; on 5 and 6 GHz the first channel of an 80 MHz block.</summary>
        public int Best { get; set; }
        /// <summary>How many access points of other networks count against it (the graph's numbers count every one).</summary>
        public int Crowding { get; set; }
        /// <summary>A radar (DFS) channel: the router must listen for radar first and may have to move (3038B).</summary>
        public bool Radar { get; set; }
        public List<int> Yours { get; set; } = new List<int>();

        /// <summary>One line, its words through <paramref name="tr"/> (the language shown), for example "2.4 GHz: channel
        /// 1 is the least crowded: no other networks there, and your network already uses it."</summary>
        public string Line(Func<string, string> tr)
        {
            bool single = Band == WifiBand.Ghz24;
            string where = single ? string.Format(tr("channel {0} is the least crowded"), Best)
                                  : string.Format(tr("channels {0}-{1} are the least crowded"), Best, Best + 12);
            string others = Crowding == 0 ? tr("no other networks there")
                          : Crowding == 1 ? tr("1 other access point there")
                          : string.Format(tr("{0} other access points there"), Crowding);
            string text = string.Format("{0}: {1}: {2}", NetworkLogic.BandText(Band), where, others);
            if (Yours.Count > 0)
            {
                bool onIt = Yours.Any(c => single ? c == Best : NetworkLogic.BlockStart(Band, c) == Best);
                text = !onIt ? string.Format(tr("{0}; your network uses {1}"), text, string.Join(", ", Yours))
                     : single ? string.Format(tr("{0}, and your network already uses it"), text)
                     : string.Format(tr("{0}, and your network already uses one of them"), text);
            }
            if (Radar) text = string.Format(tr("{0}; radar check: the router may move"), text);
            return string.Format("{0}.", text);
        }
    }

    /// <summary>
    /// 3039A: each network name keeps one colour of the palette while the scanner is open. Names get the next colours
    /// in the order they are first heard (names first heard in the same reading in name order); past the end of the
    /// palette the colours repeat. Hidden networks share <see cref="Hidden"/>, the muted colour.
    /// </summary>
    public sealed class NetworkColours
    {
        public const int Hidden = -1;
        private readonly int _paletteSize;
        private readonly Dictionary<string, int> _order = new Dictionary<string, int>(StringComparer.Ordinal);

        public NetworkColours(int paletteSize) { _paletteSize = paletteSize; }

        /// <summary>Gives the names not seen before their colours; call with each reading before <see cref="Of"/>.</summary>
        public void Add(IEnumerable<AccessPoint> points)
        {
            foreach (string name in points.Select(p => p.Ssid).Where(s => s.Length > 0 && !_order.ContainsKey(s))
                                          .Distinct().OrderBy(s => s, StringComparer.Ordinal).ToList())
                _order[name] = _order.Count;
        }

        /// <summary>The palette index of an access point's network, or <see cref="Hidden"/>.</summary>
        public int Of(AccessPoint p) => p.Ssid.Length == 0 ? Hidden : _order[p.Ssid] % _paletteSize;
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

        /// <summary>A centre frequency in kHz to its channel number; 0 outside the Wi-Fi bands.</summary>
        public static int ChannelOf(long kHz)
        {
            long mhz = kHz / 1000;
            switch (BandOf(kHz))
            {
                case WifiBand.Ghz24: return mhz == 2484 ? 14 : (int)((mhz - 2407) / 5);
                case WifiBand.Ghz5: return (int)((mhz - (mhz >= 5000 ? 5000 : 4000)) / 5);   // below 5000: Japan's 4.9 GHz channels
                case WifiBand.Ghz6: return mhz == 5935 ? 2 : (int)((mhz - 5950) / 5);
                default: return 0;
            }
        }

        // DOT11_PHY_TYPE (windot11.h)
        public const int PhyFhss = 1, PhyDsss = 2, PhyIrBaseband = 3, PhyOfdm = 4, PhyHrDsss = 5, PhyErp = 6, PhyHt = 7,
                         PhyVht = 8, PhyDmg = 9, PhyHe = 10, PhyEht = 11;

        /// <summary>The Wi-Fi kind from the PHY type: Wi-Fi 4 to 7 (6E: Wi-Fi 6 on 6 GHz), else the 802.11 letter.</summary>
        public static string WifiGeneration(int phyType, WifiBand band)
        {
            switch (phyType)
            {
                case PhyHt: return "Wi-Fi 4";
                case PhyVht: return "Wi-Fi 5";
                case PhyHe: return band == WifiBand.Ghz6 ? "Wi-Fi 6E" : "Wi-Fi 6";
                case PhyEht: return "Wi-Fi 7";
                case PhyOfdm: return "802.11a";
                case PhyHrDsss: return "802.11b";
                case PhyErp: return "802.11g";
                case PhyDmg: return "802.11ad";
                case PhyFhss:
                case PhyDsss:
                case PhyIrBaseband: return "802.11";
                default: return "";
            }
        }

        // AKM suite types after the RSN OUI 00-0F-AC (IEEE 802.11 table 9-188, as windot11.h lists them)
        private static readonly int[] AkmSae = { 8, 9, 24, 25 }, AkmPsk = { 2, 4, 6, 19, 20 },
                                      AkmEnterprise = { 1, 3, 5, 11, 12, 13, 14, 15, 16, 17, 22, 23 };
        private const int AkmOwe = 18;

        /// <summary>
        /// An access point's security from its beacon's information elements: the RSN element's key management (AKM)
        /// suites; else a WPA element (old WPA); else the capability's privacy bit (WEP); else open.
        /// </summary>
        public static string SecurityOf(byte[] ies, int capability)
        {
            HashSet<int> akms = null;
            bool wpa = false;
            int i = 0;
            while (i + 2 <= ies.Length)
            {
                int id = ies[i], len = ies[i + 1], body = i + 2;
                if (body + len > ies.Length) break;
                if (id == 48) akms = RsnAkms(ies, body, body + len);
                else if (id == 221 && len >= 4 && ies[body] == 0x00 && ies[body + 1] == 0x50 && ies[body + 2] == 0xF2 && ies[body + 3] == 1) wpa = true;
                i = body + len;
            }
            if (akms != null)
            {
                bool sae = AkmSae.Any(akms.Contains), psk = AkmPsk.Any(akms.Contains);
                if (sae && psk) return "WPA2/WPA3";
                if (sae) return "WPA3";
                if (psk) return "WPA2";
                if (AkmEnterprise.Any(akms.Contains)) return "enterprise";
                if (akms.Contains(AkmOwe)) return "enhanced open";
                return "unknown";
            }
            if (wpa) return "WPA";
            return (capability & 0x0010) != 0 ? "WEP" : "open";
        }

        /// <summary>The AKM suite types of an RSN element: version (2), group cipher (4), pairwise count (2) and
        /// suites (4 each), then the AKM count (2) and suites.</summary>
        private static HashSet<int> RsnAkms(byte[] b, int at, int end)
        {
            HashSet<int> set = new HashSet<int>();
            int p = at + 6;
            if (p + 2 > end) return set;
            p += 2 + 4 * (b[p] | b[p + 1] << 8);
            if (p + 2 > end) return set;
            int count = b[p] | b[p + 1] << 8;
            p += 2;
            for (int k = 0; k < count && p + 4 <= end; k++, p += 4)
                if (b[p] == 0x00 && b[p + 1] == 0x0F && b[p + 2] == 0xAC) set.Add(b[p + 3]);
            return set;
        }

        /// <summary>The channels a band's graph shows: the usual 20 MHz channels, and any other channel heard.</summary>
        public static List<int> GraphChannels(WifiBand band, IEnumerable<int> heard)
        {
            IEnumerable<int> usual;
            switch (band)
            {
                case WifiBand.Ghz24: usual = Enumerable.Range(1, 13); break;
                case WifiBand.Ghz5:
                    usual = Enumerable.Range(0, 8).Select(i => 36 + 4 * i)
                        .Concat(Enumerable.Range(0, 12).Select(i => 100 + 4 * i))
                        .Concat(Enumerable.Range(0, 8).Select(i => 149 + 4 * i));
                    break;
                case WifiBand.Ghz6: usual = Enumerable.Range(0, 59).Select(i => 1 + 4 * i); break;
                default: usual = Enumerable.Empty<int>(); break;
            }
            return usual.Concat(heard.Where(c => c > 0)).Distinct().OrderBy(c => c).ToList();
        }

        /// <summary>The first channel of the 80 MHz block a 5 or 6 GHz channel lies in (36-48, 52-64 ... 149-161;
        /// 1-13, 17-29 ...).</summary>
        public static int BlockStart(WifiBand band, int channel)
        {
            if (band == WifiBand.Ghz6) return 1 + (channel - 1) / 16 * 16;
            return channel >= 149 ? 149 + (channel - 149) / 16 * 16 : 36 + (channel - 36) / 16 * 16;
        }

        private static readonly int[] Candidates24 = { 1, 6, 11 };
        private static readonly int[] Blocks5 = { 36, 52, 100, 116, 132, 149 };
        private static readonly int[] Blocks6 = Enumerable.Range(0, 14).Select(i => 1 + 16 * i).ToArray();

        /// <summary>Whether an access point counts against a candidate: on 2.4 GHz when its centre is less than 25 MHz
        /// from the candidate's (a 20 MHz channel overlaps its neighbours); on 5 and 6 GHz when it is in the same 80 MHz
        /// block (the width each access point uses is not read; most routers use 80 MHz there).</summary>
        private static bool CountsAgainst(WifiBand band, AccessPoint ap, int candidate)
        {
            if (band == WifiBand.Ghz24)
                return Math.Abs(ap.FrequencyKHz / 1000 - (candidate == 14 ? 2484 : 2407 + 5 * candidate)) < 25;
            return BlockStart(band, ap.Channel) == candidate;
        }

        /// <summary>Which channel rules a region follows (3038B).</summary>
        public enum ChannelRules { Safe, EuEea, Us }

        // 3038B: the regions and channels below come from the Linux wireless-regdb, db.txt (ISC licence, see
        // THIRD-PARTY-NOTICES.md), as of its commit of 24 Nov 2026. Every EU/EEA country there, and Switzerland, has
        // the same 5 and 6 GHz rules as Germany; the United Kingdom does not, so it uses the safe set.
        private static readonly HashSet<string> EuEeaRegions = new HashSet<string>
        {
            "AT", "BE", "BG", "HR", "CY", "CZ", "DK", "EE", "FI", "FR", "DE", "GR", "HU", "IE", "IT", "LV", "LT", "LU",
            "MT", "NL", "PL", "PT", "RO", "SK", "SI", "ES", "SE", "NO", "IS", "LI", "CH"
        };

        private sealed class Range
        {
            public int Low, High;   // MHz
            public bool Radar;
            public Range(int low, int high, bool radar = false) { Low = low; High = high; Radar = radar; }
        }

        // The ranges a router's 20 MHz channel may lie in, per group. EU/EEA: 5725-5875 MHz (channels 149-173) is left
        // out: regdb allows it there only at 25 mW (short-range devices), too weak for a router. US: 5850-5895 MHz is left
        // out; no block Roda compares lies in it. The safe set is 3038B's: 5 GHz 36-48, 6 GHz 1-93.
        private static readonly Range[] RangesEuEea = { new Range(5150, 5250), new Range(5250, 5350, true), new Range(5470, 5725, true), new Range(5945, 6425) };
        private static readonly Range[] RangesUs = { new Range(5150, 5250), new Range(5250, 5350, true), new Range(5470, 5730, true), new Range(5730, 5850), new Range(5925, 7125) };
        private static readonly Range[] RangesSafe = { new Range(5150, 5250), new Range(5945, 6425) };

        /// <summary>The rules for Windows' region (a two-letter code); an unknown or unread region gets the safe set.</summary>
        public static ChannelRules RulesFor(string region)
        {
            string r = (region ?? "").ToUpperInvariant();
            if (EuEeaRegions.Contains(r)) return ChannelRules.EuEea;
            return r == "US" ? ChannelRules.Us : ChannelRules.Safe;
        }

        private static int CentreMHz(WifiBand band, int channel) =>
            band == WifiBand.Ghz6 ? 5950 + 5 * channel : 5000 + 5 * channel;

        /// <summary>Whether a 5 or 6 GHz 80 MHz block may be used under the rules, and whether it is a radar block: all
        /// four of its 20 MHz channels must lie inside the allowed ranges.</summary>
        private static bool BlockAllowed(ChannelRules rules, WifiBand band, int start, out bool radar)
        {
            Range[] ranges = rules == ChannelRules.EuEea ? RangesEuEea : rules == ChannelRules.Us ? RangesUs : RangesSafe;
            radar = false;
            for (int c = start; c <= start + 12; c += 4)
            {
                int centre = CentreMHz(band, c);
                Range r = ranges.FirstOrDefault(x => centre - 10 >= x.Low && centre + 10 <= x.High);
                if (r == null) return false;
                radar |= r.Radar;
            }
            return true;
        }

        /// <summary>
        /// 3034A, 3038B: for each band heard, the candidate with the fewest other access points counting against it (2.4
        /// GHz: channels 1, 6 and 11; 5 and 6 GHz: the 80 MHz blocks the region allows). A tie goes to a block without
        /// radar, then to the one whose loudest neighbour is weakest, then to the lower channel. The connected network's
        /// own access points are not counted.
        /// </summary>
        public static List<ChannelAdvice> Advise(IEnumerable<AccessPoint> points, string region)
        {
            ChannelRules rules = RulesFor(region);
            List<AccessPoint> all = points.ToList();
            List<ChannelAdvice> result = new List<ChannelAdvice>();
            foreach (WifiBand band in new[] { WifiBand.Ghz24, WifiBand.Ghz5, WifiBand.Ghz6 })
            {
                List<AccessPoint> inBand = all.Where(p => p.Band == band).ToList();
                if (inBand.Count == 0) continue;
                List<AccessPoint> others = inBand.Where(p => !p.Yours).ToList();
                var candidates = new List<(int Channel, bool Radar)>();
                if (band == WifiBand.Ghz24) candidates.AddRange(Candidates24.Select(c => (c, false)));
                else
                    foreach (int start in band == WifiBand.Ghz5 ? Blocks5 : Blocks6)
                        if (BlockAllowed(rules, band, start, out bool radar)) candidates.Add((start, radar));
                var best = candidates
                    .Select(c =>
                    {
                        List<AccessPoint> near = others.Where(p => CountsAgainst(band, p, c.Channel)).ToList();
                        return (c.Channel, c.Radar, Count: near.Count, Loudest: near.Count == 0 ? int.MinValue : near.Max(p => p.Rssi));
                    })
                    .OrderBy(x => x.Count).ThenBy(x => x.Radar).ThenBy(x => x.Loudest).ThenBy(x => x.Channel)
                    .First();
                result.Add(new ChannelAdvice
                {
                    Band = band,
                    Best = best.Channel,
                    Crowding = best.Count,
                    Radar = best.Radar,
                    Yours = inBand.Where(p => p.Yours).Select(p => p.Channel).Distinct().OrderBy(c => c).ToList()
                });
            }
            return result;
        }

        /// <summary>3041A: an access point's label in the channel graph: its network's name and the last two bytes of its
        /// address, so two units of one network can be told apart ("(hidden network)" through <paramref name="tr"/>).</summary>
        public static string GraphLabel(AccessPoint p, Func<string, string> tr) =>
            string.Format("{0} · {1}", p.Ssid.Length == 0 ? tr(p.Name) : p.Name, MacText(p.Bssid.Skip(p.Bssid.Length - 2).ToArray()));

        /// <summary>3040A: IEEE's MA-L register (oui.csv, "Registry,Assignment,Organization Name,Organization Address",
        /// quoted where a field holds a comma) read into the first three bytes of an address ("B06EBF") and the maker's
        /// name.</summary>
        public static Dictionary<string, string> ReadMakers(System.IO.TextReader csv)
        {
            Dictionary<string, string> makers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            List<string> record;
            bool header = true;
            while ((record = CsvRecord(csv)) != null)
            {
                if (header) { header = false; continue; }
                if (record.Count < 3 || record[1].Length != 6) continue;
                string name = record[2].Trim();
                if (name.Length > 0) makers[record[1]] = name;
            }
            return makers;
        }

        /// <summary>One CSV record (fields may be quoted, with "" for a quote and line breaks inside quotes), or null at
        /// the end.</summary>
        private static List<string> CsvRecord(System.IO.TextReader r)
        {
            if (r.Peek() < 0) return null;
            List<string> fields = new List<string>();
            StringBuilder field = new StringBuilder();
            bool quoted = false;
            int c;
            while ((c = r.Read()) >= 0)
            {
                if (quoted)
                {
                    if (c != '"') field.Append((char)c);
                    else if (r.Peek() == '"') { r.Read(); field.Append('"'); }
                    else quoted = false;
                }
                else if (c == '"') quoted = true;
                else if (c == ',') { fields.Add(field.ToString()); field.Clear(); }
                else if (c == '\n') break;
                else if (c != '\r') field.Append((char)c);
            }
            fields.Add(field.ToString());
            return fields;
        }

        /// <summary>3040A: the maker of an access point from <paramref name="makers"/> (<see cref="ReadMakers"/>); an
        /// address the device made up itself (the "locally administered" bit set, as phones' hotspots and many mesh units
        /// do) has no maker and says so; an address not in the list gives "".</summary>
        public static string MakerOf(byte[] bssid, IReadOnlyDictionary<string, string> makers, Func<string, string> tr)
        {
            if (bssid == null || bssid.Length < 3) return "";
            if ((bssid[0] & 0x02) != 0) return tr("(private address)");
            return makers.TryGetValue(string.Concat(bssid.Take(3).Select(b => b.ToString("X2"))), out string name) ? name : "";
        }

        /// <summary>
        /// 3039A, 3041A: where the labels go in a channel graph. Each label starts just above its shape (its
        /// <c>Bottom</c> is the shape's top, y growing downwards); one that would overlap a label already placed moves
        /// up above it, so names that share a channel stack instead of covering each other. Labels are placed from the
        /// lowest up. Returns each label's top.
        /// </summary>
        public static double[] StackLabels(IList<(double Left, double Right, double Bottom)> labels, double height)
        {
            double[] tops = new double[labels.Count];
            List<int> placed = new List<int>();
            foreach (int i in Enumerable.Range(0, labels.Count).OrderByDescending(i => labels[i].Bottom).ThenBy(i => labels[i].Left))
            {
                double top = labels[i].Bottom - height;
                bool moved = true;
                while (moved)
                {
                    moved = false;
                    foreach (int j in placed)
                    {
                        bool across = labels[i].Left < labels[j].Right && labels[j].Left < labels[i].Right;
                        if (across && top < tops[j] + height && tops[j] < top + height)
                        {
                            top = tops[j] - height;
                            moved = true;
                        }
                    }
                }
                tops[i] = top;
                placed.Add(i);
            }
            return tops;
        }

        /// <summary>Which rules the suggestions follow, for the window and the saved file (3038B).</summary>
        public static string RegionText(string region, Func<string, string> tr)
        {
            switch (RulesFor(region))
            {
                case ChannelRules.EuEea: return string.Format(tr("Channels allowed in {0} are suggested (EU/EEA rules)."), region.ToUpperInvariant());
                case ChannelRules.Us: return string.Format(tr("Channels allowed in {0} are suggested (US rules)."), region.ToUpperInvariant());
            }
            return string.IsNullOrEmpty(region)
                ? tr("Windows' region could not be read, so only channels allowed almost everywhere are suggested (5 GHz 36-48, 6 GHz 1-93).")
                : string.Format(tr("Roda has no channel rules for {0}, so only channels allowed almost everywhere are suggested (5 GHz 36-48, 6 GHz 1-93)."), region);
        }

        /// <summary>The rule behind the suggestions, in one line for the window and the saved file.</summary>
        public const string AdviceRule = "Roda only gives advice: you change the channel in the router's own settings. On 2.4 GHz, Roda compares channels 1, 6 and 11, and counts every access point less than 25 MHz away. On 5 and 6 GHz, it compares the 80 MHz blocks the region allows. It does not count your own network's access points.";

        // 3040A: the Maker column only once the makers are known (IEEE's list fetched), so the files hold no empty column
        private static string[] ListHeaders(bool makers, Func<string, string> tr) =>
            new[] { tr("Network"), tr("Access point") }.Concat(makers ? new[] { tr("Maker") } : new string[0])
                .Concat(new[] { tr("Signal"), tr("Band"), tr("Channel"), tr("Wi-Fi"), tr("Security") }).ToArray();

        private static string[] ListCells(AccessPoint p, bool makers) =>
            new[] { new string(p.Name.Select(c => char.IsControl(c) ? ' ' : c).ToArray()), p.Address }
                .Concat(makers ? new[] { p.Maker } : new string[0])
                .Concat(new[] { p.SignalText, p.BandName, p.Channel.ToString(CultureInfo.InvariantCulture), p.Kind, p.Security }).ToArray();

        /// <summary>3037B, Copy: the list as text, one access point a line, columns split by tabs (pastes into a sheet).</summary>
        public static string ListText(IEnumerable<AccessPoint> points, Func<string, string> tr)
        {
            List<AccessPoint> list = points.ToList();
            bool makers = list.Any(p => p.Maker.Length > 0);
            StringBuilder sb = new StringBuilder();
            sb.Append(string.Join("\t", ListHeaders(makers, tr))).Append("\r\n");
            foreach (AccessPoint p in list) sb.Append(string.Join("\t", ListCells(p, makers))).Append("\r\n");
            return sb.ToString();
        }

        /// <summary>3037B, Save: the list and the suggested channels as a Markdown file.</summary>
        public static string MarkdownReport(IEnumerable<AccessPoint> points, IEnumerable<ChannelAdvice> advice, string region, DateTime when, Func<string, string> tr)
        {
            List<AccessPoint> list = points.ToList();
            List<ChannelAdvice> lines = advice.ToList();
            StringBuilder sb = new StringBuilder();
            sb.Append("# ").Append(tr("Nearby Wi-Fi networks")).Append("\r\n\r\n");
            sb.Append(string.Format(tr("Scanned {0}."), when.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture))).Append("\r\n\r\n");
            if (list.Count == 0)
            {
                sb.Append(tr("No access points heard.")).Append("\r\n");
                return sb.ToString();
            }
            bool makers = list.Any(p => p.Maker.Length > 0);
            string[] headers = ListHeaders(makers, tr);
            sb.Append("| ").Append(string.Join(" | ", headers)).Append(" |\r\n");
            sb.Append('|').Append(string.Concat(headers.Select(h => "---|"))).Append("\r\n");
            foreach (AccessPoint p in list)
                sb.Append("| ").Append(string.Join(" | ", ListCells(p, makers).Select(c => c.Replace("|", "\\|")))).Append(" |\r\n");
            sb.Append("\r\n## ").Append(tr("Least crowded channels")).Append("\r\n\r\n");
            foreach (ChannelAdvice a in lines) sb.Append("- ").Append(a.Line(tr)).Append("\r\n");
            sb.Append("\r\n").Append(RegionText(region, tr)).Append(' ').Append(tr(AdviceRule)).Append("\r\n");
            return sb.ToString();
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
        /// Android as "Remote NDIS", an iPhone as "Apple Mobile Device Ethernet" (the owner, 4 Dec 2026).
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
