// Roda addition (new file). Licensed under the Apache License 2.0.
using Roda.Clock;
using Roda.Common;
using Roda.MenuBarExtensions;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using System.Xml;
using Xunit;

namespace Roda.Network.Tests
{
    [Collection(nameof(RailTrayTests))]   // alone: the flyouts load compiled XAML, and the network menu takes styles from an Application
    public class NetworkLogicTests
    {
        [Theory]
        [InlineData(NetworkLogic.AuthOpen, NetworkLogic.CipherNone, false, WifiKind.Open)]
        [InlineData(NetworkLogic.AuthOpen, NetworkLogic.CipherWep, true, WifiKind.Old)]
        [InlineData(NetworkLogic.AuthRsnaPsk, NetworkLogic.CipherCcmp, true, WifiKind.Personal)]
        [InlineData(NetworkLogic.AuthRsnaPsk, NetworkLogic.CipherTkip, true, WifiKind.Old)]
        [InlineData(NetworkLogic.AuthWpaPsk, NetworkLogic.CipherTkip, true, WifiKind.Old)]
        [InlineData(NetworkLogic.AuthWpa3Sae, NetworkLogic.CipherCcmp, true, WifiKind.Wpa3Personal)]
        [InlineData(NetworkLogic.AuthOwe, NetworkLogic.CipherCcmp, true, WifiKind.EnhancedOpen)]
        [InlineData(NetworkLogic.AuthRsna, NetworkLogic.CipherCcmp, true, WifiKind.Enterprise)]
        [InlineData(NetworkLogic.AuthWpa3Ent, NetworkLogic.CipherCcmp, true, WifiKind.Enterprise)]
        public void Classify_sorts_networks(int auth, int cipher, bool security, WifiKind expected)
        {
            Assert.Equal(expected, NetworkLogic.Classify(auth, cipher, security));
        }

        [Fact]
        public void An_activity_led_stays_lit_three_seconds_after_the_last_traffic()
        {
            var led = new ActivityLed();
            var t = new System.DateTime(2026, 12, 13, 14, 0, 0);
            Assert.False(led.Read(1000, t));                  // the first reading is only the start
            Assert.False(led.Read(2400, t.AddSeconds(1)));    // a packet on a quiet line (2698A)
            Assert.True(led.Read(12_400, t.AddSeconds(2)));   // real traffic
            Assert.True(led.Read(12_400, t.AddSeconds(4.5))); // still lit: no flicker between packets
            Assert.False(led.Read(12_400, t.AddSeconds(5)));  // three quiet seconds: off
        }

        [Fact]
        public void Open_wpa2_and_wpa3_personal_can_be_joined()
        {
            Assert.True(NetworkLogic.CanJoin(WifiKind.Open));
            Assert.True(NetworkLogic.CanJoin(WifiKind.Personal));
            Assert.True(NetworkLogic.CanJoin(WifiKind.Wpa3Personal)); // 1202A
            Assert.False(NetworkLogic.CanJoin(WifiKind.EnhancedOpen));
            Assert.False(NetworkLogic.CanJoin(WifiKind.Enterprise));
            Assert.False(NetworkLogic.CanJoin(WifiKind.Old));
            Assert.Null(NetworkLogic.CannotJoinReason(WifiKind.Personal));
            Assert.Null(NetworkLogic.CannotJoinReason(WifiKind.Wpa3Personal));
            Assert.NotNull(NetworkLogic.CannotJoinReason(WifiKind.Enterprise));
            Assert.True(NetworkLogic.NeedsKey(WifiKind.Wpa3Personal));
            Assert.False(NetworkLogic.NeedsKey(WifiKind.Open));
        }

        [Fact]
        public void Wpa3_profile_uses_sae()
        {
            string xml = NetworkLogic.BuildProfileXml("X", new byte[] { 0x58 }, WifiKind.Wpa3Personal, "longenoughkey");
            Assert.Contains("<authentication>WPA3SAE</authentication>", xml);
            Assert.Contains("<encryption>AES</encryption>", xml);
        }

        [Fact]
        public void Remembered_and_hidden_profiles()
        {
            string xml = NetworkLogic.BuildProfileXml("Skjult", Encoding.UTF8.GetBytes("Skjult"), WifiKind.Personal, "longenoughkey", auto: true, hidden: true);
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(xml);
            Assert.Contains("<connectionMode>auto</connectionMode>", xml);
            Assert.Contains("<nonBroadcast>true</nonBroadcast>", xml);
            string plain = NetworkLogic.BuildProfileXml("X", new byte[] { 0x58 }, WifiKind.Open, null);
            Assert.DoesNotContain("nonBroadcast", plain);
        }

        [Theory]
        [InlineData(2412000L, WifiBand.Ghz24)]
        [InlineData(2484000L, WifiBand.Ghz24)]
        [InlineData(5180000L, WifiBand.Ghz5)]
        [InlineData(5825000L, WifiBand.Ghz5)]
        [InlineData(5955000L, WifiBand.Ghz6)]
        [InlineData(7115000L, WifiBand.Ghz6)]
        [InlineData(0L, WifiBand.None)]
        public void Band_of_frequency(long khz, WifiBand band)
        {
            Assert.Equal(band, NetworkLogic.BandOf(khz));
        }

        [Fact]
        public void Band_text()
        {
            Assert.Equal("", NetworkLogic.BandText(WifiBand.None));
            Assert.Equal("5 GHz", NetworkLogic.BandText(WifiBand.Ghz5));
            Assert.Equal("2.4 + 5 GHz", NetworkLogic.BandText(WifiBand.Ghz24 | WifiBand.Ghz5));
        }

        [Theory]
        [InlineData("Intel(R) Ethernet I219-LM", "192.168.1.20", "192.168.1.1", true)]
        [InlineData("Intel(R) Ethernet I219-LM", "169.254.3.4", null, true)]
        [InlineData("Intel(R) Ethernet I219-LM", null, null, true)]
        [InlineData("Hyper-V Virtual Ethernet Adapter", "172.20.0.1", null, false)]
        [InlineData("Hyper-V Virtual Ethernet Adapter", "169.254.3.4", null, false)]
        [InlineData("Tailscale Tunnel", "169.254.9.9", null, false)]
        [InlineData("Microsoft Hyper-V Network Adapter", "169.254.3.4", null, true)]
        [InlineData("Microsoft Hyper-V Network Adapter", "172.20.4.17", "172.20.0.1", true)]
        // 8 Dec 2026, a real PC: Windows' hidden filter layers and WAN Miniports showed as "Wired: no address"
        [InlineData("Intel(R) I211 Gigabit Network Connection-WFP Native MAC Layer LightWeight Filter-0000", null, null, false)]
        [InlineData("Intel(R) I211 Gigabit Network Connection-QoS Packet Scheduler-0000", null, null, false)]
        [InlineData("WAN Miniport (IP)", null, null, false)]
        [InlineData("WAN Miniport (Network Monitor)-QoS Packet Scheduler-0000", null, null, false)]
        [InlineData("Intel(R) Wi-Fi 7 BE201 320MHz-Native WiFi Filter Driver-0000", null, null, false)]
        public void Which_adapters_show_as_wired(string description, string address, string gateway, bool shown)
        {
            Assert.Equal(shown, NetworkLogic.ShowAsWired(description, address, gateway));
        }

        private static NetworkLogic.AdapterFlags Flags(bool hardware, bool filter, bool connector) =>
            new NetworkLogic.AdapterFlags { Hardware = hardware, Filter = filter, ConnectorPresent = connector };

        [Fact]
        public void Windows_flags_decide_when_read()
        {
            // a filter layer never shows, not even with an address and a gateway
            Assert.False(NetworkLogic.ShowAsWired("Some Filter", "192.168.1.96", "192.168.1.1", Flags(false, true, false)));
            // a working link shows whatever its flags (a tethered phone, a VM's NIC)
            Assert.True(NetworkLogic.ShowAsWired("Remote NDIS Compatible Device", "192.168.42.10", "192.168.42.129", Flags(false, false, false)));
            // a failed address: only a real adapter with a port shows
            Assert.True(NetworkLogic.ShowAsWired("Realtek USB GbE Family Controller", null, null, Flags(true, false, true)));
            Assert.True(NetworkLogic.ShowAsWired("Intel(R) I211 Gigabit Network Connection", "169.254.3.4", null, Flags(true, false, true)));
            Assert.False(NetworkLogic.ShowAsWired("Some Unknown Virtual Thing", null, null, Flags(false, false, false)));
            Assert.False(NetworkLogic.ShowAsWired("A Name With No Telling Words", null, null, Flags(false, false, false)));
            // the VM's own NIC still shows when its address failed
            Assert.True(NetworkLogic.ShowAsWired("Microsoft Hyper-V Network Adapter", "169.254.3.4", null, Flags(false, false, false)));
        }

        [Fact]
        public void Diagnosis_line()
        {
            Assert.Null(NetworkLogic.DiagnosisLine(true, true, NetworkLogic.WebResult.Ok));
            Assert.Equal("Router answers yes  ·  Names resolve no  ·  Web: no answer",
                NetworkLogic.DiagnosisLine(true, false, NetworkLogic.WebResult.NoAnswer));
            Assert.Contains("a sign-in page answered", NetworkLogic.DiagnosisLine(true, true, NetworkLogic.WebResult.SignInPage));
            Assert.Contains("Router answers ?", NetworkLogic.DiagnosisLine(null, true, NetworkLogic.WebResult.NoAnswer));
        }

        [Fact]
        public void Public_dns_is_recognised()
        {
            Assert.True(NetworkLogic.IsPublicDnsSet(new[] { "1.1.1.1", "8.8.8.8" }));
            Assert.False(NetworkLogic.IsPublicDnsSet(new[] { "192.168.1.1" }));
            Assert.False(NetworkLogic.IsPublicDnsSet(null));
        }

        [Theory]
        [InlineData(0u, true)]
        [InlineData(0x4801Au, true)]
        [InlineData(0x48000u, true)]
        [InlineData(0x30000u, false)]
        [InlineData(0x50000u, false)]
        public void Key_problem_reasons(uint reason, bool keyProblem)
        {
            Assert.Equal(keyProblem, NetworkLogic.IsKeyProblem(reason));
        }

        [Theory]
        [InlineData(1000000000L, "1 Gbit/s")]
        [InlineData(2500000000L, "2.5 Gbit/s")]
        [InlineData(100000000L, "100 Mbit/s")]
        [InlineData(866700000L, "866.7 Mbit/s")]
        [InlineData(54000000L, "54 Mbit/s")]
        [InlineData(0L, "")]
        public void Speed_text(long bps, string text)
        {
            Assert.Equal(text, NetworkLogic.SpeedText(bps));
        }

        [Fact]
        public void Mac_and_stick_file_names()
        {
            Assert.Equal("3C-52-82-0A-1B-2C", NetworkLogic.MacText(new byte[] { 0x3C, 0x52, 0x82, 0x0A, 0x1B, 0x2C }));
            Assert.Equal("", NetworkLogic.MacText(null));
            Assert.Equal("wifi-486A656D6D65.xml", NetworkLogic.StickFileName(Encoding.UTF8.GetBytes("Hjemme")));
        }

        [Fact]
        public void Inf_matching_wants_a_net_class_and_a_whole_id()
        {
            string inf = "[Version]\r\nSignature=\"$WINDOWS NT$\"\r\nClass=Net\r\n[Intel.NTamd64]\r\n%Dev% = Inst, PCI\\VEN_8086&DEV_2723&SUBSYS_00848086\r\n";
            Assert.True(NetworkLogic.InfServes(inf, new[] { @"PCI\VEN_8086&DEV_2723&SUBSYS_00848086" }));
            Assert.True(NetworkLogic.InfServes(inf, new[] { @"pci\ven_8086&dev_2723&subsys_00848086" }));
            Assert.False(NetworkLogic.InfServes(inf, new[] { @"PCI\VEN_8086&DEV_2723" })); // a shorter ID is not the same ID
            Assert.False(NetworkLogic.InfServes(inf, new[] { @"PCI\VEN_8086&DEV_27" }));
            string display = inf.Replace("Class=Net", "Class=Display");
            Assert.False(NetworkLogic.InfServes(display, new[] { @"PCI\VEN_8086&DEV_2723&SUBSYS_00848086" }));
            Assert.True(NetworkLogic.InfServes(inf.Replace("Class=Net", "Class = \"Net\" ; wireless"), new[] { @"PCI\VEN_8086&DEV_2723&SUBSYS_00848086" }));
        }

        [Theory]
        [InlineData(0, 0)]
        [InlineData(1, 1)]
        [InlineData(33, 1)]
        [InlineData(34, 2)]
        [InlineData(66, 2)]
        [InlineData(67, 3)]
        [InlineData(100, 3)]
        public void Bars_follow_signal(int signal, int bars)
        {
            Assert.Equal(bars, NetworkLogic.Bars(signal));
        }

        [Theory]
        [InlineData("1234567", false)]
        [InlineData("12345678", true)]
        [InlineData("0123456789012345678901234567890123456789012345678901234567890123", true)]
        [InlineData("012345678901234567890123456789012345678901234567890123456789012x", false)]
        [InlineData(null, false)]
        public void Personal_key_length(string key, bool ok)
        {
            Assert.Equal(ok, NetworkLogic.IsValidPersonalKey(key));
        }

        [Fact]
        public void Profile_escapes_name_and_key_and_parses()
        {
            string ssid = "Cafe <\"&'> 5G";
            byte[] bytes = Encoding.UTF8.GetBytes(ssid);
            string xml = NetworkLogic.BuildProfileXml(ssid, bytes, WifiKind.Personal, "pa&ss<word>");
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(xml); // must be well-formed
            XmlNamespaceManager ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("w", "http://www.microsoft.com/networking/WLAN/profile/v1");
            Assert.Equal(ssid, doc.SelectSingleNode("/w:WLANProfile/w:name", ns).InnerText);
            Assert.Equal(ssid, doc.SelectSingleNode("//w:SSID/w:name", ns).InnerText);
            Assert.Equal(System.Convert.ToHexString(bytes), doc.SelectSingleNode("//w:SSID/w:hex", ns).InnerText);
            Assert.Equal("WPA2PSK", doc.SelectSingleNode("//w:authentication", ns).InnerText);
            Assert.Equal("AES", doc.SelectSingleNode("//w:encryption", ns).InnerText);
            Assert.Equal("passPhrase", doc.SelectSingleNode("//w:keyType", ns).InnerText);
            Assert.Equal("pa&ss<word>", doc.SelectSingleNode("//w:keyMaterial", ns).InnerText);
            Assert.Equal("manual", doc.SelectSingleNode("//w:connectionMode", ns).InnerText);
        }

        [Fact]
        public void Profile_for_open_network_has_no_key()
        {
            string xml = NetworkLogic.BuildProfileXml("Kafe_Gjest", Encoding.UTF8.GetBytes("Kafe_Gjest"), WifiKind.Open, null);
            XmlDocument doc = new XmlDocument();
            doc.LoadXml(xml);
            Assert.Contains("<authentication>open</authentication>", xml);
            Assert.Contains("<encryption>none</encryption>", xml);
            Assert.DoesNotContain("sharedKey", xml);
        }

        [Fact]
        public void Profile_with_64_hex_key_is_a_network_key()
        {
            string key = new string('a', 64);
            string xml = NetworkLogic.BuildProfileXml("X", new byte[] { 0x58 }, WifiKind.Personal, key);
            Assert.Contains("<keyType>networkKey</keyType>", xml);
        }

        [Theory]
        [InlineData("Remote NDIS based Internet Sharing Device", "Phone (USB tether)")]
        [InlineData("Remote NDIS Compatible Device #2", "Phone (USB tether)")]
        [InlineData("Apple Mobile Device Ethernet", "Phone (USB tether)")]
        [InlineData("Intel(R) Ethernet Connection I219-LM", "Wired")]
        [InlineData("Microsoft Hyper-V Network Adapter", "Wired")]
        [InlineData(null, "Wired")]
        public void Wired_label_names_a_tethered_phone(string description, string label)
        {
            Assert.Equal(label, NetworkLogic.WiredLabel(description));
        }

        [Fact]
        public void Connect_test_answer()
        {
            Assert.True(NetworkLogic.IsConnectTestAnswer("Microsoft Connect Test"));
            Assert.False(NetworkLogic.IsConnectTestAnswer("<html>Hotel sign-in</html>"));
            Assert.False(NetworkLogic.IsConnectTestAnswer(null));
        }

        // ---- The Wi-Fi scanner (3032A-3037B). Sample networks and addresses are invented. ----

        private static string Same(string s) => s;

        private static AccessPoint Ap(int mhz, int rssi = -60, string ssid = "Sample", bool yours = false) => new AccessPoint
        {
            SsidBytes = Encoding.UTF8.GetBytes(ssid),
            Bssid = new byte[] { 0x02, 0x00, 0x5E, 0x10, 0x00, (byte)(mhz % 256) },
            Rssi = rssi,
            FrequencyKHz = mhz * 1000L,
            PhyType = NetworkLogic.PhyHt,
            Security = "WPA2",
            Yours = yours
        };

        [Theory]
        [InlineData(2412000, 1)]
        [InlineData(2472000, 13)]
        [InlineData(2484000, 14)]
        [InlineData(5180000, 36)]
        [InlineData(5825000, 165)]
        [InlineData(4920000, 184)]
        [InlineData(5935000, 2)]
        [InlineData(5955000, 1)]
        [InlineData(7115000, 233)]
        [InlineData(900000, 0)]
        public void Channel_of_a_frequency(long kHz, int channel)
        {
            Assert.Equal(channel, NetworkLogic.ChannelOf(kHz));
        }

        [Fact]
        public void Wifi_kind_from_the_phy_type()
        {
            Assert.Equal("Wi-Fi 4", NetworkLogic.WifiGeneration(NetworkLogic.PhyHt, WifiBand.Ghz24));
            Assert.Equal("Wi-Fi 5", NetworkLogic.WifiGeneration(NetworkLogic.PhyVht, WifiBand.Ghz5));
            Assert.Equal("Wi-Fi 6", NetworkLogic.WifiGeneration(NetworkLogic.PhyHe, WifiBand.Ghz5));
            Assert.Equal("Wi-Fi 6E", NetworkLogic.WifiGeneration(NetworkLogic.PhyHe, WifiBand.Ghz6));
            Assert.Equal("Wi-Fi 7", NetworkLogic.WifiGeneration(NetworkLogic.PhyEht, WifiBand.Ghz6));
            Assert.Equal("802.11g", NetworkLogic.WifiGeneration(NetworkLogic.PhyErp, WifiBand.Ghz24));
        }

        /// <summary>An RSN element (id 48) with one CCMP pairwise suite and the given AKM suite types.</summary>
        private static byte[] Rsn(params byte[] akms)
        {
            var body = new System.Collections.Generic.List<byte> { 1, 0, 0x00, 0x0F, 0xAC, 4, 1, 0, 0x00, 0x0F, 0xAC, 4, (byte)akms.Length, 0 };
            foreach (byte a in akms) body.AddRange(new byte[] { 0x00, 0x0F, 0xAC, a });
            body.AddRange(new byte[] { 0, 0 });   // RSN capabilities
            var ie = new System.Collections.Generic.List<byte> { 48, (byte)body.Count };
            ie.AddRange(body);
            return ie.ToArray();
        }

        private static readonly byte[] SsidElement = { 0, 6, (byte)'S', (byte)'a', (byte)'m', (byte)'p', (byte)'l', (byte)'e' };

        [Fact]
        public void Security_from_the_beacon()
        {
            byte[] With(byte[] rsn) => System.Linq.Enumerable.ToArray(System.Linq.Enumerable.Concat(SsidElement, rsn));
            Assert.Equal("WPA2", NetworkLogic.SecurityOf(With(Rsn(2)), 0x0011));
            Assert.Equal("WPA2/WPA3", NetworkLogic.SecurityOf(With(Rsn(2, 8)), 0x0011));
            Assert.Equal("WPA3", NetworkLogic.SecurityOf(With(Rsn(8)), 0x0011));
            Assert.Equal("enterprise", NetworkLogic.SecurityOf(With(Rsn(1)), 0x0011));
            Assert.Equal("enhanced open", NetworkLogic.SecurityOf(With(Rsn(18)), 0x0011));
            byte[] wpa = { 221, 8, 0x00, 0x50, 0xF2, 1, 1, 0, 0, 0 };
            Assert.Equal("WPA", NetworkLogic.SecurityOf(With(wpa), 0x0011));
            Assert.Equal("WEP", NetworkLogic.SecurityOf(SsidElement, 0x0011));
            Assert.Equal("open", NetworkLogic.SecurityOf(SsidElement, 0x0001));
        }

        [Fact]
        public void A_cut_off_element_is_not_read_past_its_end()
        {
            byte[] rsn = Rsn(2);
            byte[] cut = new byte[rsn.Length - 6];
            System.Array.Copy(rsn, cut, cut.Length);
            Assert.Equal("WEP", NetworkLogic.SecurityOf(cut, 0x0011));   // the element claims more than is there: skipped
            Assert.Equal("open", NetworkLogic.SecurityOf(new byte[0], 0));
        }

        [Fact]
        public void A_hidden_network_has_no_name_of_its_own()
        {
            Assert.Equal("(hidden network)", new AccessPoint { SsidBytes = new byte[8] }.Name);
            Assert.Equal("(hidden network)", new AccessPoint().Name);
        }

        [Fact]
        public void A_network_keeps_its_colour_across_readings_and_hidden_networks_share_the_muted_one()
        {
            var colours = new NetworkColours(3);
            var first = new[] { Ap(2412, ssid: "Oak"), Ap(2437, ssid: "Birch"), Ap(5180, ssid: "Oak"), Ap(2462, ssid: "") };
            colours.Add(first);
            int birch = colours.Of(first[1]), oak = colours.Of(first[0]);
            Assert.NotEqual(birch, oak);
            Assert.Equal(oak, colours.Of(first[2]));
            Assert.Equal(NetworkColours.Hidden, colours.Of(first[3]));
            Assert.Equal(NetworkColours.Hidden, colours.Of(new AccessPoint { SsidBytes = new byte[4] }));

            // the next reading comes in another order and brings two new names: the old ones keep theirs, past the end
            // of the palette the colours repeat
            var second = new[] { Ap(2412, ssid: "Pine"), Ap(2437, ssid: "Oak"), Ap(2437, ssid: "Elm"), Ap(2462, ssid: "Birch") };
            colours.Add(second);
            Assert.Equal(oak, colours.Of(second[1]));
            Assert.Equal(birch, colours.Of(second[3]));
            Assert.Equal(2, colours.Of(second[2]));   // Elm before Pine: names new in one reading go in name order
            Assert.Equal(0, colours.Of(second[0]));
        }

        [Fact]
        public void Names_on_one_channel_are_stacked_instead_of_drawn_over_each_other()
        {
            const double height = 13;
            var labels = new System.Collections.Generic.List<(double Left, double Right, double Bottom)>
            {
                (100, 160, 50),   // two networks on the same channel, shapes of nearly the same height
                (95, 170, 52),
                (400, 450, 50),   // far away: stays where it is
            };
            double[] tops = NetworkLogic.StackLabels(labels, height);
            Assert.Equal(52 - height, tops[1]);           // the lower one is placed first, just above its shape
            Assert.True(tops[0] + height <= tops[1]);     // the other goes above it, not over it
            Assert.Equal(50 - height, tops[2]);
        }

        [Fact]
        public void Two_units_of_one_network_on_one_channel_get_two_labels_that_do_not_overlap()
        {
            AccessPoint first = Ap(2412, rssi: -50, ssid: "Oak"), second = Ap(2412, rssi: -50, ssid: "Oak");
            first.Bssid = new byte[] { 0x02, 0x00, 0x5E, 0x10, 0x1A, 0x01 };
            second.Bssid = new byte[] { 0x02, 0x00, 0x5E, 0x10, 0x2B, 0x02 };
            Assert.Equal("Oak · 1A-01", NetworkLogic.GraphLabel(first, Same));
            Assert.Equal("Oak · 2B-02", NetworkLogic.GraphLabel(second, Same));
            Assert.Equal("(hidden network) · 00-85", NetworkLogic.GraphLabel(Ap(2437, ssid: ""), Same));

            // same channel and signal: the two labels start in the same place, and one moves above the other
            double[] tops = NetworkLogic.StackLabels(new[] { (100.0, 160.0, 40.0), (100.0, 160.0, 40.0) }, 13);
            Assert.True(System.Math.Abs(tops[0] - tops[1]) >= 13);
        }

        [Fact]
        public void On_2_4_GHz_the_least_crowded_of_1_6_and_11_wins_and_your_own_network_is_not_counted()
        {
            var aps = new[] { Ap(2412), Ap(2412), Ap(2437, yours: true, ssid: "Home"), Ap(2462) };
            ChannelAdvice a = Assert.Single(NetworkLogic.Advise(aps, "DE"));
            Assert.Equal(WifiBand.Ghz24, a.Band);
            Assert.Equal(6, a.Best);
            Assert.Equal(0, a.Crowding);
            Assert.Equal(new[] { 6 }, a.Yours);
            Assert.Equal("2.4 GHz: channel 6 is the least crowded: no other networks there, and your network already uses it.", a.Line(Same));
        }

        [Fact]
        public void On_2_4_GHz_an_access_point_between_channels_counts_against_both_and_a_tie_goes_to_the_quieter()
        {
            // channel 3 is 10 MHz from 1 and 15 MHz from 6: it overlaps both. 11 has one weaker neighbour.
            var aps = new[] { Ap(2422, rssi: -50), Ap(2462, rssi: -80) };
            ChannelAdvice a = Assert.Single(NetworkLogic.Advise(aps, "DE"));
            Assert.Equal(11, a.Best);
            Assert.Equal(1, a.Crowding);
            Assert.Equal("2.4 GHz: channel 11 is the least crowded: 1 other access point there.", a.Line(Same));
        }

        [Fact]
        public void Channel_14_overlaps_11_but_not_6()
        {
            var aps = new[] { Ap(2484), Ap(2412) };
            Assert.Equal(6, Assert.Single(NetworkLogic.Advise(aps, "DE")).Best);
        }

        [Fact]
        public void On_5_and_6_GHz_80_MHz_blocks_are_compared()
        {
            var aps = new[] { Ap(5180), Ap(5200), Ap(5220, yours: true, ssid: "Home"), Ap(5500), Ap(5975) };
            var advice = NetworkLogic.Advise(aps, "DE");
            Assert.Equal(new[] { WifiBand.Ghz5, WifiBand.Ghz6 }, System.Linq.Enumerable.Select(advice, x => x.Band));
            Assert.Equal(52, advice[0].Best);   // 36-48 has two others, 100-112 one, 52-64 none
            Assert.Equal("5 GHz: channels 52-64 are the least crowded: no other networks there; your network uses 44; radar check: the router may move.", advice[0].Line(Same));
            Assert.Equal(17, advice[1].Best);   // 6 GHz channel 5 lies in the 1-13 block
        }

        [Fact]
        public void An_EU_region_never_suggests_149_161_and_marks_a_radar_channel()
        {
            // 36-48 is busiest; 52, 100 and 116 have one each (all radar); 149-161 is empty but not allowed in the EU/EEA.
            var aps = new[] { Ap(5180), Ap(5200), Ap(5260), Ap(5500), Ap(5580) };
            foreach (string region in new[] { "DE", "no", "IS", "LI", "CH" })
            {
                ChannelAdvice eu = Assert.Single(NetworkLogic.Advise(aps, region));
                Assert.Equal(52, eu.Best);
                Assert.True(eu.Radar);
            }
            Assert.Equal("5 GHz: channels 52-64 are the least crowded: 1 other access point there; radar check: the router may move.",
                         Assert.Single(NetworkLogic.Advise(aps, "DE")).Line(Same));
            ChannelAdvice us = Assert.Single(NetworkLogic.Advise(aps, "US"));
            Assert.Equal(149, us.Best);
            Assert.False(us.Radar);
        }

        [Fact]
        public void A_tie_goes_to_the_channel_without_radar_even_with_a_louder_neighbour()
        {
            var aps = new[] { Ap(5180, rssi: -40), Ap(5260, rssi: -90), Ap(5500, rssi: -90), Ap(5580, rssi: -90) };
            ChannelAdvice a = Assert.Single(NetworkLogic.Advise(aps, "FR"));
            Assert.Equal(36, a.Best);
            Assert.False(a.Radar);
            Assert.Equal("5 GHz: channels 36-48 are the least crowded: 1 other access point there.", a.Line(Same));
        }

        [Fact]
        public void An_unknown_or_unread_region_gets_only_the_channels_allowed_almost_everywhere()
        {
            // 5 GHz: 52-64 is empty but only 36-48 is safe. 6 GHz: blocks 1 to 81 have one each, 97 is empty but not safe.
            var aps = new[] { Ap(5180), Ap(5955), Ap(6035), Ap(6115), Ap(6195), Ap(6275), Ap(6355) };
            foreach (string region in new[] { null, "", "JP", "GB" })
            {
                var advice = NetworkLogic.Advise(aps, region);
                Assert.Equal(36, advice[0].Best);
                Assert.Equal(1, advice[0].Crowding);
                Assert.Equal(1, advice[1].Best);
                Assert.False(advice[0].Radar || advice[1].Radar);
            }
            Assert.Equal(97, NetworkLogic.Advise(aps, "US")[1].Best);
            Assert.StartsWith("Windows' region could not be read", NetworkLogic.RegionText(null, Same));
            Assert.StartsWith("Roda has no channel rules for JP", NetworkLogic.RegionText("JP", Same));
        }

        [Fact]
        public void An_empty_list_gives_no_advice_and_says_so_in_the_file()
        {
            Assert.Empty(NetworkLogic.Advise(new AccessPoint[0], "DE"));
            Assert.Equal("Network\tAccess point\tSignal\tBand\tChannel\tWi-Fi\tSecurity\r\n", NetworkLogic.ListText(new AccessPoint[0], Same));
            string md = NetworkLogic.MarkdownReport(new AccessPoint[0], new ChannelAdvice[0], "DE", new System.DateTime(2026, 12, 13, 20, 0, 0), Same);
            Assert.Contains("No access points heard.", md);
            Assert.DoesNotContain("|", md);
        }

        [Fact]
        public void Copy_and_save_hold_every_access_point_and_the_suggestions()
        {
            var aps = new[] { Ap(2437, rssi: -48, ssid: "Cafe|Guest"), Ap(5180, rssi: -71, ssid: "") };
            string copy = NetworkLogic.ListText(aps, Same);
            Assert.Contains("Cafe|Guest\t02-00-5E-10-00-85\t-48 dBm\t2.4 GHz\t6\tWi-Fi 4\tWPA2", copy);
            Assert.Contains("(hidden network)\t", copy);

            string md = NetworkLogic.MarkdownReport(aps, NetworkLogic.Advise(aps, "DE"), "DE", new System.DateTime(2026, 12, 13, 20, 0, 0), Same);
            Assert.Contains("Scanned 2026-12-13 20:00.", md);
            Assert.Contains("| Cafe\\|Guest | 02-00-5E-10-00-85 | -48 dBm |", md);   // a | in a name does not split the table
            Assert.Contains("- 2.4 GHz: channel 1 is the least crowded: no other networks there.", md);   // 6 is taken; 1 and 11 tie, the lower wins
            Assert.Contains("- 5 GHz: channels 52-64 are the least crowded: no other networks there; radar check: the router may move.", md);
            Assert.Contains("Channels allowed in DE are suggested (EU/EEA rules).", md);
            Assert.Contains(NetworkLogic.AdviceRule, md);
        }

        [Fact]
        public void Makers_come_from_IEEEs_list_and_show_in_copy_and_save()
        {
            // the shape of IEEE's oui.csv; the makers are invented
            string csv = "Registry,Assignment,Organization Name,Organization Address\r\n"
                       + "MA-L,0C005E,\"Oak Radios, Ltd.\",\"1 Oak Road\r\nOakham  GB \"\r\n"
                       + "MA-L,A4B1C2,\"Birch \"\"Wi-Fi\"\" AS\",Birch Street NO \r\n";
            var makers = NetworkLogic.ReadMakers(new System.IO.StringReader(csv));
            Assert.Equal(2, makers.Count);
            Assert.Equal("Oak Radios, Ltd.", makers["0C005E"]);
            Assert.Equal("Birch \"Wi-Fi\" AS", makers["A4B1C2"]);

            AccessPoint known = Ap(2437), unknown = Ap(5180), made_up = Ap(2412);
            known.Bssid = new byte[] { 0x0C, 0x00, 0x5E, 0x10, 0x00, 0x01 };
            unknown.Bssid = new byte[] { 0x0C, 0x11, 0x22, 0x10, 0x00, 0x02 };
            Assert.Equal("Oak Radios, Ltd.", NetworkLogic.MakerOf(known.Bssid, makers, Same));
            Assert.Equal("", NetworkLogic.MakerOf(unknown.Bssid, makers, Same));
            Assert.Equal("(private address)", NetworkLogic.MakerOf(made_up.Bssid, makers, Same));   // 02-...: made up by the device

            known.Maker = "Oak Radios, Ltd.";
            string copy = NetworkLogic.ListText(new[] { known, unknown }, Same);
            Assert.StartsWith("Network\tAccess point\tMaker\tSignal\t", copy);
            Assert.Contains("\t0C-00-5E-10-00-01\tOak Radios, Ltd.\t-60 dBm\t", copy);
            Assert.Contains("| Sample | 0C-00-5E-10-00-01 | Oak Radios, Ltd. | -60 dBm |",
                NetworkLogic.MarkdownReport(new[] { known }, new ChannelAdvice[0], "DE", new System.DateTime(2026, 12, 13, 20, 0, 0), Same));
        }

        [Fact]
        public void The_scanner_window_fills_without_being_shown()
        {
            // Built and laid out off screen, never shown: no Wi-Fi is read (the window reads only once it is loaded).
            System.Exception failed = null;
            int graphParts = -1, adviceLines = -1;
            bool messageShown = true;
            var thread = new System.Threading.Thread(() =>
            {
                try
                {
                    Roda.Common.Localization.AutoTranslate.LanguageShown = "en_US";
                    var window = new WifiScannerWindow();
                    var state = new WifiState { Availability = WifiAvailability.Ok, Connected = true, Ssid = "Home" };
                    var aps = new System.Collections.Generic.List<AccessPoint> { Ap(2412), Ap(2437, ssid: "Home"), Ap(5180), Ap(6055) };
                    window.Fill(state, aps, false, "NO");
                    var root = (System.Windows.FrameworkElement)window.Content;
                    root.Measure(new System.Windows.Size(800, 760));
                    root.Arrange(new System.Windows.Rect(0, 0, 800, 760));
                    root.UpdateLayout();
                    var bitmap = new System.Windows.Media.Imaging.RenderTargetBitmap(800, 760, 96, 96, System.Windows.Media.PixelFormats.Pbgra32);
                    bitmap.Render(root);   // draws the channel graphs
                    graphParts = ((System.Windows.Controls.Panel)window.FindName("graphs")).Children.Count;
                    adviceLines = ((System.Windows.Controls.Panel)window.FindName("advicePanel")).Children.Count;
                    messageShown = ((System.Windows.UIElement)window.FindName("messagePanel")).Visibility == System.Windows.Visibility.Visible;
                    window.Close();
                }
                catch (System.Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(System.TimeSpan.FromSeconds(60)), "the window test hung");
            Assert.Null(failed);
            Assert.Equal(6, graphParts);    // a title and a graph for each of the three bands
            Assert.Equal(3, adviceLines);
            Assert.False(messageShown);
        }

        [Fact]
        public void The_brightness_flyout_finds_its_styles()
        {
            System.Exception failed = null;
            var thread = new System.Threading.Thread(() =>
            {
                try { new BrightnessFlyout(); }
                catch (System.Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(System.Threading.ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(System.TimeSpan.FromSeconds(60)), "the flyout test hung");
            Assert.Null(failed);
        }

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern bool PostMessage(System.IntPtr window, uint message, System.IntPtr wParam, System.IntPtr lParam);

        [System.Runtime.InteropServices.DllImport("user32.dll")]
        private static extern System.IntPtr SetFocus(System.IntPtr window);

        private const int Tab = 0x09, Enter = 0x0D, Escape = 0x1B, Space = 0x20, Up = 0x26, Down = 0x28;

        private static void Pump() => Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ApplicationIdle);

        /// <summary>The menu (or any control) in a window of its own, with the keyboard. The flyout is the menu item's header here: its popup would show on the
        /// screen. The window is message-only and WS_EX_NOACTIVATE: it neither takes the keyboard from the program in front nor loses it to one.</summary>
        private static HwndSource HiddenWindow(UIElement menu)
        {
            Roda.Common.IconFrame.InstallKeys();
            var window = new HwndSource(new HwndSourceParameters("keys", 420, 400) { ParentWindow = (System.IntPtr)(-3), WindowStyle = 0, ExtendedWindowStyle = 0x08000000 })
            {
                RootVisual = new ContentControl { Focusable = true, Content = menu },   // as in Roda's window: something else is on top, and can take the keyboard
            };
            Pump();
            SetFocus(window.Handle);
            return window;
        }

        private static void Press(HwndSource window, int key, int times = 1)
        {
            for (int i = 0; i < times; i++) PostMessage(window.Handle, 0x0100, (System.IntPtr)key, (System.IntPtr)1);
            PostMessage(window.Handle, 0x0101, (System.IntPtr)key, (System.IntPtr)unchecked((int)0xC0000001));
            Pump();
        }

        /// <summary>The real Keep awake row in a real menu, worked with real key messages.</summary>
        [Fact]
        public void Space_and_Enter_switch_Keep_awake_every_time_and_the_menu_keeps_the_keyboard() => RailTrayTests.OnSta(() =>
        {
            Roda.Common.Localization.AutoTranslate.LanguageShown = "en_US";
            var flyout = new PowerPlanFlyout();
            void Draw()
            {
                Task filled = Dispatcher.CurrentDispatcher.Invoke(flyout.ShowAsync);
                while (!filled.IsCompleted) Pump();
                filled.GetAwaiter().GetResult();
            }
            Draw();

            var menu = new Menu { Items = { new MenuItem { Header = flyout } } };
            using HwndSource window = HiddenWindow(menu);
            try
            {
                var toggle = RailTrayTests.Find<CheckBox>(flyout);
                Assert.Equal("Keep awake", UIElementAutomationPeer.CreatePeerForElement(toggle).GetName());
                string After(int key, int times = 1)
                {
                    Press(window, key, times);
                    string switched = toggle.IsChecked == Roda.Common.KeepAwake.On ? (Roda.Common.KeepAwake.On ? "on" : "off") : "the switch lies";
                    return Mouse.Captured == menu && toggle.IsKeyboardFocused ? switched : switched + ", the keyboard is gone";
                }
                toggle.Focus();
                Assert.Equal(new[] { "on", "off", "on", "off", "on" }, new[] { After(Space), After(Space), After(Space), After(Enter), After(Enter) });
                Assert.Equal("off", After(Space, times: 4));   // held down: one switch, not one for each repeat

                Draw();   // as after a plan is picked
                var drawn = RailTrayTests.Find<CheckBox>(flyout);
                Assert.True(drawn != toggle && drawn.IsKeyboardFocused, "the switch drawn in its place has the keyboard");
            }
            finally { Roda.Common.KeepAwake.Set(false); }
        });

        /// <summary>WPF's own buttons let the keyboard go in a menu, after Space and after a click, and then Esc does nothing.</summary>
        [Fact]
        public void A_flyouts_button_tick_and_choice_leave_the_keyboard_in_the_menu() => RailTrayTests.OnSta(() =>
        {
            int pressed = 0;
            var rows = new StackPanel { Children = { new Button(), new CheckBox(), new RadioButton() } };
            rows.AddHandler(ButtonBase.ClickEvent, new RoutedEventHandler((s, e) => pressed++));
            var menu = new Menu { Items = { new MenuItem { Header = new Roda.Common.FlyoutFrame { Body = rows } } } };
            using HwndSource window = HiddenWindow(menu);
            foreach (ButtonBase button in rows.Children)
            {
                pressed = 0;
                button.Focus();
                Press(window, Space);
                Press(window, Space);
                Press(window, Enter);
                Assert.Equal((button, 3, true, true), (button, pressed, button.IsKeyboardFocused, Mouse.Captured == menu));
                // what a click does: the button takes the mouse, and the menu takes it back
                Mouse.Capture(button);
                Mouse.Capture(menu, CaptureMode.SubTree);
                Assert.Equal((button, true), (button, menu.IsKeyboardFocusWithin));
            }

            // from the menu's line, where the keyboard is when the flyout opens, an arrow key goes to its first or last row
            System.Runtime.CompilerServices.RuntimeHelpers.RunClassConstructor(typeof(Roda.Common.MenuKeyboard).TypeHandle);
            foreach ((int key, int row) in new[] { (Down, 0), (Up, 2) })
            {
                ((MenuItem)menu.Items[0]).Focus();
                Press(window, key);
                Assert.True(rows.Children[row].IsKeyboardFocused, "row " + row);
            }
            Press(window, Escape);
            Assert.False(menu.IsKeyboardFocusWithin, "Esc did not close the menu");
        });

        /// <summary>A page that a tick builds anew, as the feature desktops' page and Some's groups do, leaves the keyboard on the tick with the old
        /// controls. It must go to the new tick, so Space works again, and a redraw must take it from nowhere else.</summary>
        [Fact]
        public void A_page_built_anew_by_a_tick_keeps_the_keyboard_in_its_place_and_takes_it_from_nothing_else() => RailTrayTests.OnSta(() =>
        {
            bool on = false;
            var page = new StackPanel();
            var elsewhere = new Button();
            void Draw()
            {
                page.Children.Clear();
                var tick = new CheckBox { IsChecked = on };
                RoutedEventHandler changed = (s, e) => { on = tick.IsChecked == true; Roda.Common.IconFrame.KeepKeyboard(page, Draw); };
                tick.Checked += changed;
                tick.Unchecked += changed;
                page.Children.Add(new TextBlock());
                page.Children.Add(new StackPanel { Orientation = Orientation.Horizontal, Children = { tick } });
                page.Children.Add(new Button());
            }
            Draw();
            using HwndSource window = HiddenWindow(new StackPanel { Children = { page, elsewhere } });
            var first = RailTrayTests.Find<CheckBox>(page);
            first.Focus();
            foreach (bool expected in new[] { true, false, true })
            {
                Press(window, Space);
                var now = RailTrayTests.Find<CheckBox>(page);
                Assert.Equal((expected, true), (now.IsChecked == true, now.IsKeyboardFocused));
            }
            Assert.NotSame(first, RailTrayTests.Find<CheckBox>(page));

            elsewhere.Focus();
            Roda.Common.IconFrame.KeepKeyboard(page, Draw);
            Assert.True(elsewhere.IsKeyboardFocused, "a redraw took the keyboard from a control outside the page");

            page.Children[2].Focus();
            Roda.Common.IconFrame.KeepKeyboard(page, () => { page.Children.Clear(); page.Children.Add(new TextBlock()); });   // the place is gone: no crash
            Assert.Single(page.Children);
        });

        /// <summary>The arrow keys start where a menu first takes the keyboard. That was the title line's cross, and they stopped there.</summary>
        [Fact]
        public void A_menu_first_takes_the_keyboard_under_its_title_line() => RailTrayTests.OnSta(() =>
        {
            var sleep = new MenuItem { Header = "Sleep" };
            var menu = new Menu { Items = { Roda.Common.FlyoutTitleStrip.AsMenuItem("M0,0 L8,8", "Power"), sleep } };
            using HwndSource window = HiddenWindow(menu);
            menu.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));
            Assert.True(sleep.IsKeyboardFocused, $"the keyboard went to {Keyboard.FocusedElement}");
        });

        /// <summary>The styles the network menu takes from the theme as it is made.</summary>
        private static void MakeMenuStyles()
        {
            ResourceDictionary theme = (System.Windows.Application.Current ?? new System.Windows.Application()).Resources;
            theme["RodaMenuBarMainContainerStyle"] = new Style(typeof(Menu));
            theme["RodaMenuItemContainerStyle"] = new Style(typeof(MenuItem));
            theme["RodaCheckBox"] = new Style(typeof(CheckBox));
            theme["RodaPasswordBox"] = new Style(typeof(PasswordBox));
            theme["RodaTextBox"] = new Style(typeof(TextBox));
        }

        /// <summary>A flyout shows the radio's state each time it opens, and that must never work the radio. A person's flip does, also with a
        /// screen reader, whose toggle raises no Click.</summary>
        [Fact]
        public void Showing_a_radios_state_never_works_it_and_a_screen_readers_toggle_does() => RailTrayTests.OnSta(() =>
        {
            MakeMenuStyles();
            var worked = new List<string>();   // counted here: this PC's radios are left alone
            var bluetooth = new BluetoothFlyout { SetRadio = on => { worked.Add("Bluetooth " + on); return new TaskCompletionSource<bool>().Task; } };
            var network = new NetworkMenu { SetAirplane = on => { worked.Add("airplane mode " + on); return true; } };
            foreach (bool on in new[] { true, false, true, false })
            {
                bluetooth.ShowState(on);
                network.ShowAirplane(on);
            }
            Assert.Empty(worked);

            static void Toggle(CheckBox sw) => ((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(sw).GetPattern(PatternInterface.Toggle)).Toggle();
            Toggle(bluetooth.radioSwitch);
            Toggle(network.airplaneSwitch);
            Toggle(network.airplaneSwitch);
            Assert.Equal(new[] { "Bluetooth True", "airplane mode True", "airplane mode False" }, worked);
        });

        /// <summary>4380A: showing the hotspot's state never switches it. A flip does, and when Windows refuses, the switch goes back and the menu says why.</summary>
        [Fact]
        public void Only_a_flip_works_the_hotspot_and_a_refusal_puts_the_switch_back() => RailTrayTests.OnSta(() =>
        {
            System.Threading.SynchronizationContext.SetSynchronizationContext(new DispatcherSynchronizationContext());   // the menu's awaits come back to this thread
            Roda.Common.Localization.AutoTranslate.LanguageShown = "en_US";
            MakeMenuStyles();
            const string refusal = "Wi-Fi is off, and Windows would not turn it on.";
            var asked = new List<bool>();   // counted here: this PC's hotspot is left alone
            var off = new Roda.ActionCentre.HotspotState(false, "Nile", "papyrus1", 0, 8, null);
            var network = new NetworkMenu { ReadHotspot = () => off, SetHotspot = on => { asked.Add(on); return Task.FromResult(refusal); } };

            network.ShowHotspot(off with { On = true, Connected = 2 });
            Assert.Equal("Name: Nile\nPassword: papyrus1\n2 of 8 devices connected", network.hotspotText.Text);
            network.ShowHotspot(off);
            Assert.Equal("", network.hotspotText.Text);
            Assert.Empty(asked);

            ((IToggleProvider)UIElementAutomationPeer.CreatePeerForElement(network.hotspotSwitch).GetPattern(PatternInterface.Toggle)).Toggle();
            for (int i = 0; i < 500 && network.statusText.Visibility != Visibility.Visible; i++)
            {
                System.Threading.Thread.Sleep(10);
                Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.Background);
            }
            Assert.Equal(new[] { true }, asked);
            Assert.Equal(refusal, network.statusText.Text);
            Assert.False(network.hotspotSwitch.IsChecked);

            network.ShowHotspot(null);   // a PC that cannot be a hotspot
            Assert.Equal(Visibility.Collapsed, network.hotspotSection.Visibility);
        });

        /// <summary>The Settings menu's search line and pins, in a menu of the test's own: its popup would show on the screen. No pin is pressed.</summary>
        [Fact]
        public void Tab_reaches_the_Settings_menus_pins_and_its_choices_say_which_one_is_on() => RailTrayTests.OnSta(() =>
        {
            Roda.Common.Localization.AutoTranslate.LanguageShown = "en_US";
            var settings = new Roda.Common.Settings { SettingsMenuPins = new[] { "display", "fonts" }, SettingsMenuColumns = 2, SettingsMenuExpertView = true };
            var made = new Roda.MenuBar.SettingsMenu(settings);
            typeof(Roda.MenuBar.SettingsMenu).GetMethod("Build", BindingFlags.Instance | BindingFlags.NonPublic).Invoke(made, new object[] { false, false });   // as when it opens
            var menu = new Menu();
            foreach (MenuItem line in made.Root.Items.OfType<MenuItem>().Take(2).ToList())
            {
                made.Root.Items.Remove(line);
                menu.Items.Add(line);
            }
            using HwndSource window = HiddenWindow(menu);

            RailTrayTests.Find<TextBox>(menu).Focus();
            string Next()
            {
                Press(window, Tab);
                var at = (UIElement)Keyboard.FocusedElement;
                return UIElementAutomationPeer.CreatePeerForElement(at)?.GetAutomationControlType() + " " + AutomationProperties.GetName(at);
            }
            Assert.Equal(new[] { "Button Display", "Button Fonts" }, new[] { Next(), Next() });

            static IEnumerable<DependencyObject> Under(DependencyObject at) =>
                Enumerable.Range(0, VisualTreeHelper.GetChildrenCount(at)).Select(i => VisualTreeHelper.GetChild(at, i)).SelectMany(c => Under(c).Prepend(c));
            Assert.Equal(new[] { "Columns: 2", "Expert view" }, Under(menu).Where(e => AutomationProperties.GetItemStatus(e) == "Selected").Select(AutomationProperties.GetName));
        });

        private static string Said(AutomationPeer part) => (part.GetName() + " " + part.GetItemStatus()).Trim();

        /// <summary>Only a dot, a colour or a sign in the text told which speaker, step or network is the one in use.</summary>
        [Fact]
        public void The_speaker_the_power_step_and_the_network_in_use_say_so_and_keep_their_own_names() => RailTrayTests.OnSta(() =>
        {
            Roda.Common.Localization.AutoTranslate.LanguageShown = "nb_NO";
            Roda.Common.Localization.AutoTranslate.Install();
            try
            {
                static void LayOut(UIElement part)
                {
                    part.Measure(new Size(400, 400));
                    part.Arrange(new Rect(0, 0, 400, 400));
                    part.UpdateLayout();
                    Pump();
                }

                // "Speakers" is a word of Roda's too
                var speakers = new StackPanel { Children = { VolumeFlyout.SpeakerRow("Speakers", true, false, () => { }), VolumeFlyout.SpeakerRow("Headset", false, true, () => { }) } };
                LayOut(speakers);
                Assert.Equal("Speakers", RailTrayTests.Find<Grid>(speakers.Children[0]).Children.OfType<TextBlock>().Last().Text);
                Assert.Equal(new[] { "Speakers Valgt", "Headset" }, speakers.Children.Cast<UIElement>().Select(row => Said(UIElementAutomationPeer.CreatePeerForElement(row))));

                // 4360A and 4361A: a program's own speaker under its name, and the way back while that one is unplugged
                int opened = 0, stayed = 0;
                Border line = VolumeFlyout.SpeakerLine("Film player", "Speakers", true, false, () => opened++);
                Border notice = VolumeFlyout.Notice("TV is not connected.", "The sound goes to Speakers until it is back.", "Stay on Speakers", () => stayed++);
                LayOut(new StackPanel { Children = { line, notice } });
                Assert.Equal("Film player, Speakers", Said(UIElementAutomationPeer.CreatePeerForElement(line)));
                line.RaiseEvent(new MouseButtonEventArgs(Mouse.PrimaryDevice, 0, MouseButton.Left) { RoutedEvent = UIElement.MouseLeftButtonUpEvent });
                Button stay = RailTrayTests.Find<Button>(notice);
                Assert.Equal("Stay on Speakers", Said(UIElementAutomationPeer.CreatePeerForElement(stay)));
                stay.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent));
                Assert.Equal((1, 1), (opened, stayed));

                // the first two are lit, the second is the one in use
                Grid steps = StepBars.Build(new[] { "5 min", "10 min", "20 min" }, new[] { "", "", "" }, 2, 1, 10, 4, i => { });
                LayOut(steps);
                Assert.Equal(new[] { "5 min", "10 min Valgt", "20 min" }, steps.Children.Cast<Grid>().Select(column => Said(UIElementAutomationPeer.CreatePeerForElement(column.Children[0]))));

                MakeMenuStyles();
                ListView networks = new NetworkMenu().lstNetworks;
                ((Panel)networks.Parent).Children.Remove(networks);   // its menu's popup would show on the screen
                networks.ItemsSource = new[] { new WifiNetwork { Ssid = "Home", Kind = WifiKind.Open, Signal = 80, Connected = true }, new WifiNetwork { Ssid = "Office", Kind = WifiKind.Open, Signal = 40 } };
                using var window = new HwndSource(new HwndSourceParameters("networks", 400, 400) { ParentWindow = (System.IntPtr)(-3), WindowStyle = 0 }) { RootVisual = networks };
                Pump();
                List<AutomationPeer> rows = UIElementAutomationPeer.CreatePeerForElement(networks).GetChildren();
                Assert.Equal(new[] { ("Home", "Valgt"), ("Office", "") }, rows.Select(row => (row.GetName().Split(',')[0], row.GetItemStatus())));
            }
            finally { Roda.Common.Localization.AutoTranslate.LanguageShown = "en_US"; }
        });

        private const BindingFlags Inside = BindingFlags.Instance | BindingFlags.NonPublic;

        /// <summary>"In use" stands beside a plan's name and was not read; which plan and which filter is chosen was only a colour, and the
        /// keyboard went past the filters. The plans are made up, and none is pressed.</summary>
        [Fact]
        public void The_power_plans_say_which_is_in_use_and_which_is_chosen_and_the_filters_take_the_keyboard() => RailTrayTests.OnSta(() =>
        {
            Roda.Common.Localization.AutoTranslate.LanguageShown = "en_US";
            var office = new Roda.Common.PowerPlan { Id = System.Guid.NewGuid(), Name = "Office" };
            var night = new Roda.Common.PowerPlan { Id = System.Guid.NewGuid(), Name = "Night" };
            var plans = new List<Roda.Common.PowerPlan> { office, night };
            static string[] Buttons(Panel panel) => panel.Children.OfType<Roda.Common.DecoBorder>().Select(b => Said(UIElementAutomationPeer.CreatePeerForElement(b))).ToArray();

            var flyout = new PowerPlanFlyout();
            typeof(PowerPlanFlyout).GetMethod("Fill", Inside).Invoke(flyout, new object[] { new Roda.Common.PowerChoice(plans, night.Id, null) });
            Assert.Equal(new[] { "Office", "Night In use" }, Buttons((Panel)typeof(PowerPlanFlyout).GetField("_body", Inside).GetValue(flyout)));

            var editor = (Window)System.Activator.CreateInstance(typeof(PowerPlanEditor), true);   // never shown, so it reads no plans
            T Part<T>(string name) => (T)typeof(PowerPlanEditor).GetField(name, Inside).GetValue(editor);
            void Give(string name, object value) => typeof(PowerPlanEditor).GetField(name, Inside).SetValue(editor, value);
            void ShowPlans() => typeof(PowerPlanEditor).GetMethod("ShowPlans", Inside).Invoke(editor, null);
            Give("_plans", plans);
            Give("_active", night.Id);
            Give("_selected", office.Id);
            ShowPlans();
            Assert.Equal(new[] { "Office Selected", "Night In use" }, Buttons(Part<Panel>("_plansList")));
            Give("_selected", night.Id);
            ShowPlans();
            Assert.Equal(new[] { "Office", "Night Selected, In use" }, Buttons(Part<Panel>("_plansList")));

            var shown = new Roda.Common.PowerSetting { Name = "Shown", GroupName = "One", Units = "Seconds", Ac = 1 };
            var hidden = new Roda.Common.PowerSetting { Name = "Not shown", GroupName = "One", Ac = 1, Hidden = true };
            Give("_settings", new List<Roda.Common.PowerSetting> { shown, hidden });
            Part<CheckBox>("_all").IsChecked = true;
            var view = (Panel)Part<ContentControl>("_view").Content;
            var bar = (Panel)view.Children[0];
            var filters = (Panel)bar.Children[1];
            Part<ContentControl>("_view").Content = null;
            using HwndSource window = HiddenWindow(new Menu());   // for its keyboard
            ((ContentControl)window.RootVisual).Content = view;
            Pump();
            Assert.Equal(new[] { "Visible Selected", "All", "Hidden", "Modified" }, Buttons(filters));
            bar.Children[0].Focus();
            for (int i = 0; i < 3; i++) Press(window, Tab);
            Press(window, Enter);
            Assert.Equal(new[] { "Visible", "All", "Hidden Selected", "Modified" }, Buttons(filters));
            Assert.True(filters.Children[2].IsKeyboardFocused, $"the keyboard went to {Keyboard.FocusedElement}");
            Assert.Contains(Part<Panel>("_table").Children.OfType<Grid>(), row => row.Children.OfType<TextBlock>().Any(t => t.Text == "Not shown"));

            var table = Part<Panel>("_table");
            filters.Children[0].Focus();
            Press(window, Enter);
            for (int i = 0; i < 4; i++) Press(window, Tab);
            Assert.Equal(new[] { "One (1) Folded" }, Buttons(table));
            Press(window, Enter);
            Assert.Equal(new[] { "One (1) Unfolded" }, Buttons(table));
            Assert.True(table.Children[0].IsKeyboardFocused, $"the keyboard went to {Keyboard.FocusedElement}");
            Press(window, Tab);
            Assert.Equal("Shown, Plugged in, Seconds", AutomationProperties.GetName((DependencyObject)Keyboard.FocusedElement));
            editor.Close();
        });

        [Fact]
        public void The_Tasks_window_says_which_group_it_shows() => RailTrayTests.OnSta(() =>
        {
            Roda.Common.Localization.AutoTranslate.LanguageShown = "en_US";
            var window = (Window)System.Activator.CreateInstance(typeof(Roda.MenuBar.TaskWindow), true);   // never shown, so it reads no tasks
            var tiles = (Panel)typeof(Roda.MenuBar.TaskWindow).GetField("_tiles", Inside).GetValue(window);
            var row = (Panel)((ScrollViewer)tiles.Children[1]).Content;
            Button[] groups = row.Children.OfType<Button>().Prepend((Button)tiles.Children[0]).Take(4).ToArray();
            string Chosen() => string.Join(", ", groups.Select(g => Said(UIElementAutomationPeer.CreatePeerForElement(g))));

            typeof(Roda.MenuBar.TaskWindow).GetMethod("Redraw", Inside).Invoke(window, null);
            Assert.Equal("Everything Selected, Your programs, Roda, Windows", Chosen());
            groups[2].RaiseEvent(new RoutedEventArgs(ButtonBase.ClickEvent));
            Assert.Equal("Everything, Your programs, Roda Selected, Windows", Chosen());
            window.Close();
        });

        [Fact]
        public void The_clock_menus_face_lines_are_in_the_chosen_language()
        {
            Roda.Common.Localization.AutoTranslate.LanguageShown = "nb_NO";
            try
            {
                ClockCalendar hebrew = ClockCalendars.Get("Hebrew");
                Assert.Equal("Rund urskive: av", MenuBarExtensions.Clock.FaceLine(ClockFace.Round, ClockPlace.Off, hebrew));
                Assert.Equal("Dato i en annen kalender: i boksen (Hebraisk)", MenuBarExtensions.Clock.FaceLine(ClockFace.Calendar, ClockPlace.Box, hebrew));
            }
            finally { Roda.Common.Localization.AutoTranslate.LanguageShown = "en_US"; }
        }

        [Fact]
        public void Ssid_text()
        {
            Assert.Equal("", NetworkLogic.SsidText(new byte[0]));
            Assert.Equal("Hjemme", NetworkLogic.SsidText(Encoding.UTF8.GetBytes("Hjemme")));
            Assert.Equal("Blåbær", NetworkLogic.SsidText(Encoding.UTF8.GetBytes("Blåbær")));
        }

        [Fact]
        public void A_connection_name_cannot_end_the_elevated_PowerShell_string_early()
        {
            Assert.Equal("'Home'", AdministratorScript.PsLiteral("Home"));
            Assert.Equal("'Owner''s'", AdministratorScript.PsLiteral("Owner's"));
            Assert.Equal("'Owner’’s LAN'", AdministratorScript.PsLiteral("Owner’s LAN"));
            Assert.Equal("'‘‘x‚‚‛‛'", AdministratorScript.PsLiteral("‘x‚‛"));
        }

        /// <summary>The bar under a sound (RodaSeekBar) is a slider, so a click, the arrow keys and a screen reader move it. It is drawn as the
        /// progress bar was: filled from the left in proportion to the place, inside its frame.</summary>
        [Fact]
        public void The_seek_bar_is_filled_in_proportion_to_its_place() => RailTrayTests.OnSta(() =>
        {
            _ = System.Windows.Application.Current ?? new System.Windows.Application();   // for the pack address below
            var bar = new Slider { Width = 200, Height = 8, Maximum = 1 };
            bar.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new System.Uri("pack://application:,,,/Roda.Common;component/RodaButtons.xaml") });
            foreach (string brush in new[] { "RodaBarRise", "RodaBarLine", "RodaAccent", "RodaBarAmber" }) bar.Resources[brush] = System.Windows.Media.Brushes.Gray;
            bar.Style = (Style)bar.FindResource("RodaSeekBar");
            foreach (double place in new[] { 0, 0.25, 1 })
            {
                bar.Value = place;
                bar.Measure(new Size(200, 8));
                bar.Arrange(new Rect(0, 0, 200, 8));
                bar.UpdateLayout();
                var fill = ((Track)bar.Template.FindName("PART_Track", bar)).DecreaseRepeatButton;
                Assert.Equal(198 * place, fill.ActualWidth, 1);   // the 200 wide bar less its 1 px frame on each side
            }
        });

        /// <summary>WPF only moves the knob on a press beside it; the pointer must be able to drag on from there, in both of Roda's slider looks.</summary>
        [Theory]
        [InlineData("Roda.MenuBarExtensions;component/RodaControls.xaml", "SpeedSlider")]
        [InlineData("Roda.Common;component/RodaButtons.xaml", "RodaSeekBar")]
        public void A_press_beside_a_sliders_knob_takes_hold_of_it(string file, string style) => RailTrayTests.OnSta(() =>
        {
            _ = System.Windows.Application.Current ?? new System.Windows.Application();   // for the pack address below
            var slider = new Slider { Width = 200, Height = 20, Maximum = 100 };
            slider.Resources.MergedDictionaries.Add(new ResourceDictionary { Source = new System.Uri("pack://application:,,,/" + file) });
            slider.Style = (Style)slider.FindResource(style);
            using HwndSource window = HiddenWindow(slider);
            var thumb = ((Track)slider.Template.FindName("PART_Track", slider)).Thumb;

            slider.RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left)
                { RoutedEvent = UIElement.PreviewMouseLeftButtonDownEvent });

            Assert.True(thumb.IsDragging);
            thumb.CancelDrag();
            thumb.ReleaseMouseCapture();
        });

        /// <summary>A flyout sits in a menu, and a menu closes on a click that nothing in it takes: beside a slider, on its name.</summary>
        [Fact]
        public void A_click_in_a_flyout_does_not_reach_the_menu_around_it() => RailTrayTests.OnSta(() =>
        {
            var flyout = new BrightnessFlyout();   // its clicks are taken by FlyoutFrame, as every flyout's
            var around = new System.Windows.Controls.Border { Child = flyout };
            bool reached = false;
            around.MouseLeftButtonUp += (s, e) => reached = true;
            around.Measure(new System.Windows.Size(380, 800));
            around.Arrange(new System.Windows.Rect(0, 0, 380, 800));
            RailTrayTests.Find<System.Windows.Controls.Slider>(flyout).RaiseEvent(new System.Windows.Input.MouseButtonEventArgs(
                System.Windows.Input.Mouse.PrimaryDevice, 0, System.Windows.Input.MouseButton.Left) { RoutedEvent = System.Windows.Input.Mouse.MouseUpEvent });
            Assert.False(reached);
        });

        /// <summary>The parts left and right of a slider's block are buttons to a screen reader, and "Slower" and "Faster" are right for the mouse only.</summary>
        [Fact]
        public void The_brightness_sliders_say_what_each_side_does() => RailTrayTests.OnSta(() =>
        {
            Roda.Common.Localization.AutoTranslate.LanguageShown = "en_US";
            var flyout = new BrightnessFlyout();
            object Part(string name) => typeof(BrightnessFlyout).GetField(name, Inside).GetValue(flyout);
            var screen = (UIElement)typeof(BrightnessFlyout).GetMethod("Row", Inside).Invoke(flyout, new object[] { "Screen 1", 70, new List<string> { "none" } });
            ((Panel)Part("_rows")).Children.Add(screen);
            flyout.Measure(new Size(380, 900));
            flyout.Arrange(new Rect(0, 0, 380, 900));

            static string Sides(Slider slider)
            {
                slider.ApplyTemplate();   // the night light's own are folded away while it is off
                Pump();
                return string.Join(" / ", UIElementAutomationPeer.CreatePeerForElement(slider).GetChildren()
                    .Where(part => part.GetAutomationControlType() == AutomationControlType.Button).Select(part => part.GetName()));
            }
            Assert.Equal("Darker / Brighter", Sides(RailTrayTests.Find<Slider>(screen)));
            Assert.Equal("Cooler / Warmer", Sides((Slider)Part("_warmth")));
            Assert.Equal("Brighter / Darker", Sides((Slider)Part("_dim")));
            Assert.Equal("Earlier / Later", Sides((Slider)Part("_from")));
            Assert.Equal("Earlier / Later", Sides((Slider)Part("_to")));
        });
    }
}
