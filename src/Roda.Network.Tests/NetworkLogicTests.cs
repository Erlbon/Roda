// Roda addition (new file). Licensed under the Apache License 2.0.
using Roda.MenuBarExtensions;
using System.Text;
using System.Xml;
using Xunit;

namespace Roda.Network.Tests
{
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
            Assert.False(led.Read(1000, t.AddSeconds(1)));    // nothing moved
            Assert.True(led.Read(1500, t.AddSeconds(2)));     // traffic
            Assert.True(led.Read(1500, t.AddSeconds(4.5)));   // still lit: no flicker between packets
            Assert.False(led.Read(1500, t.AddSeconds(5)));    // three quiet seconds: off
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

        [Fact]
        public void Ssid_text()
        {
            Assert.Equal("", NetworkLogic.SsidText(new byte[0]));
            Assert.Equal("Hjemme", NetworkLogic.SsidText(Encoding.UTF8.GetBytes("Hjemme")));
            Assert.Equal("Blåbær", NetworkLogic.SsidText(Encoding.UTF8.GetBytes("Blåbær")));
        }
    }
}
