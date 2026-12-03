// Roda addition (new file). Licensed under the Apache License 2.0.
using CairoDesktop.MenuBarExtensions;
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
        [InlineData(NetworkLogic.AuthWpa3Sae, NetworkLogic.CipherCcmp, true, WifiKind.Wpa3)]
        [InlineData(NetworkLogic.AuthRsna, NetworkLogic.CipherCcmp, true, WifiKind.Enterprise)]
        [InlineData(NetworkLogic.AuthWpa3Ent, NetworkLogic.CipherCcmp, true, WifiKind.Enterprise)]
        public void Classify_sorts_networks(int auth, int cipher, bool security, WifiKind expected)
        {
            Assert.Equal(expected, NetworkLogic.Classify(auth, cipher, security));
        }

        [Fact]
        public void Only_open_and_wpa2_personal_can_be_joined()
        {
            Assert.True(NetworkLogic.CanJoin(WifiKind.Open));
            Assert.True(NetworkLogic.CanJoin(WifiKind.Personal));
            Assert.False(NetworkLogic.CanJoin(WifiKind.Wpa3));
            Assert.False(NetworkLogic.CanJoin(WifiKind.Enterprise));
            Assert.False(NetworkLogic.CanJoin(WifiKind.Old));
            Assert.Null(NetworkLogic.CannotJoinReason(WifiKind.Personal));
            Assert.NotNull(NetworkLogic.CannotJoinReason(WifiKind.Wpa3));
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
