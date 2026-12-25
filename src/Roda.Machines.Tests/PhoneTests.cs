// Roda addition (11 Dec 2026, Milestone A, steps A1 and A2): reading what adb and scrcpy print, QR pairing, and scrcpy's
// command line. Nothing here runs adb or scrcpy.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Roda.Machines;
using Xunit;

namespace Roda.Machines.Tests
{
    public class PhoneTests
    {
        [Fact]
        public void Devices_ReadsCableAndNetworkPhones()
        {
            const string output = "* daemon not running; starting now at tcp:5037\r\n* daemon started successfully\r\n" +
                "List of devices attached\r\n" +
                "R58M123ABC             device usb:1-1 product:beyond1lteeea model:SM_G973F device:beyond1 transport_id:1\r\n" +
                "adb-1A2B3C4D-XyZ12a._adb-tls-connect._tcp device product:husky model:Pixel_8_Pro device:husky transport_id:2\r\n" +
                "192.168.1.23:5555      unauthorized transport_id:3\r\n" +
                "0123456789ABCDEF       offline transport_id:4\r\n\r\n";
            var phones = PhoneParse.Devices(output);
            Assert.Equal(4, phones.Count);
            Assert.Equal("R58M123ABC", phones[0].Serial);
            Assert.Equal(PhoneState.Ready, phones[0].State);
            Assert.Equal("SM G973F", phones[0].Model);
            Assert.False(phones[0].Wireless);
            Assert.Equal("Pixel 8 Pro", phones[1].DisplayName);
            Assert.True(phones[1].Wireless);
            Assert.Equal(PhoneState.Unauthorized, phones[2].State);
            Assert.True(phones[2].Wireless);
            Assert.Equal("192.168.1.23:5555", phones[2].DisplayName);
            Assert.Equal(PhoneState.Offline, phones[3].State);
            Assert.False(phones[3].Wireless);
        }

        [Fact]
        public void Devices_NoneOrNothing()
        {
            Assert.Empty(PhoneParse.Devices("List of devices attached\n\n"));
            Assert.Empty(PhoneParse.Devices(null));
        }

        [Fact]
        public void TheOwnName_ComesBeforeTheModel()
        {
            var p = PhoneParse.Devices("List of devices attached\nR58 device model:Pixel_8\n").Single();
            Assert.Equal("Pixel 8", p.DisplayName);
            p.Name = "Erlends telefon";
            Assert.Equal("Erlends telefon", p.DisplayName);
        }

        [Fact]
        public void Services_ReadsPairingAndConnect_WithOrWithoutTheEndingDot()
        {
            const string output = "List of discovered mdns services\n" +
                "adb-1A2B3C4D-XyZ12a\t_adb-tls-connect._tcp\t192.168.1.23:37123\n" +
                "roda-abc234\t_adb-tls-pairing._tcp.\t192.168.1.23:41234\n" +
                "printer\t_ipp._tcp\t192.168.1.40:631\n";
            var s = PhoneParse.Services(output);
            Assert.Equal(2, s.Count);
            Assert.False(s[0].Pairing);
            Assert.Equal("192.168.1.23:37123", s[0].Address);
            Assert.True(s[1].Pairing);
            Assert.Equal("roda-abc234", s[1].Instance);
        }

        [Fact]
        public void Pairing_QrText_And_FindsItsOwnService()
        {
            var p = PhonePairing.New();
            Assert.Matches("^roda-[a-z2-9]{6}$", p.Name);
            Assert.Equal(10, p.Password.Length);
            Assert.Equal($"WIFI:T:ADB;S:{p.Name};P:{p.Password};;", p.QrText);
            Assert.NotEqual(p.Password, PhonePairing.New().Password);

            var services = new[]
            {
                new PhoneService { Instance = "roda-other1", Pairing = true, Address = "10.0.0.2:1" },
                new PhoneService { Instance = p.Name, Pairing = false, Address = "10.0.0.3:2" },
                new PhoneService { Instance = p.Name, Pairing = true, Address = "10.0.0.4:3" },
            };
            Assert.Equal("10.0.0.4:3", p.FindIn(services).Address);
            Assert.Null(p.FindIn(services.Take(2)));
        }

        [Fact]
        public void Apps_ReadsScrcpysList_LongNamesIncluded()
        {
            const string output = "scrcpy 5.0.1 <https://github.com/Genymobile/scrcpy>\n" +
                "[server] INFO: List of apps:\n" +
                " * Camera                         com.android.camera2\n" +
                " - Firefox                        org.mozilla.firefox\n" +
                " - A name that is longer than thirty characters\n" +
                "                                  com.example.longname\n" +
                " - Yr                             no.nrk.yr\n";
            var apps = PhoneParse.Apps(output);
            Assert.Equal(4, apps.Count);
            Assert.True(apps[0].System);
            Assert.Equal("Camera", apps[0].Name);
            Assert.Equal("com.android.camera2", apps[0].Package);
            Assert.Equal("org.mozilla.firefox", apps[1].Package);
            Assert.False(apps[1].System);
            Assert.Equal("A name that is longer than thirty characters", apps[2].Name);
            Assert.Equal("com.example.longname", apps[2].Package);
            Assert.Equal("no.nrk.yr", apps[3].Package);
        }

        [Fact]
        public void Scrcpy_TheWholePhone_SoundOnThePc()
        {
            var a = ScrcpyCommand.Arguments(new PhoneView { Serial = "R58M123ABC", Title = "Pixel 8" });
            Assert.Equal(new[] { "--serial=R58M123ABC", "--window-title=Pixel 8" }, a);
        }

        [Theory]
        [InlineData("192.168.1.23:37123")]
        [InlineData("adb-1A2B3C4D-XyZ12a._adb-tls-connect._tcp")]
        public void Scrcpy_OverWiFi_TheSoundGetsMoreBuffer(string serial)
        {
            Assert.Contains("--audio-buffer=200", ScrcpyCommand.Arguments(new PhoneView { Serial = serial }));
            // no sound on the PC, no buffer for it
            Assert.DoesNotContain("--audio-buffer=200", ScrcpyCommand.Arguments(new PhoneView { Serial = serial, SoundOnPc = false }));
        }

        [Fact]
        public void Scrcpy_AnAppOnItsOwn_SoundOnThePhone_Docked()
        {
            var a = ScrcpyCommand.Arguments(new PhoneView { Serial = "s", App = "no.nrk.yr", SoundOnPc = false, X = 10, Y = 40, Width = 440, Height = 900, Borderless = true });
            Assert.Equal(new[] { "--serial=s", "--new-display", "--start-app=no.nrk.yr", "--no-audio",
                "--window-x=10", "--window-y=40", "--window-width=440", "--window-height=900", "--window-borderless" }, a);
        }

        [Fact]
        public void Scrcpy_RefusesNoPhone_AndAnythingButAPackageName()
        {
            Assert.Throws<ArgumentException>(() => ScrcpyCommand.Arguments(new PhoneView()));
            Assert.Throws<ArgumentException>(() => ScrcpyCommand.Arguments(new PhoneView { Serial = "s", App = "+?firefox" }));
            Assert.Throws<ArgumentException>(() => ScrcpyCommand.Arguments(new PhoneView { Serial = "s", App = "firefox" }));
            Assert.True(ScrcpyCommand.IsPackage("org.mozilla.firefox"));
        }

        [Fact]
        public void Tools_ThePartFolderComesFirst()
        {
            var c = PhoneTools.Candidates("adb.exe", @"C:\Roda\scrcpy", @"C:\Tools; ;D:\Android").ToList();
            Assert.Equal(System.IO.Path.Combine(@"C:\Roda\scrcpy", "adb.exe"), c[0]);
            Assert.Equal(3, c.Count);
        }
    
        // ---- The Phone room (2740A-2746A) ----

        private static Phone P(string serial, PhoneState state, string name = null) => new Phone { Serial = serial, State = state, Name = name };

        [Fact]
        public void Choice_PrefersTheRememberedPhone()
        {
            var phones = new[] { P("A1", PhoneState.Ready, "Work phone"), P("B2", PhoneState.Ready, "Pixel 8") };
            Assert.Equal("B2", PhoneChoice.Pick(phones, "B2", "Pixel 8").Serial);
        }

        [Fact]
        public void Choice_FindsAPhoneOnWiFiByItsNameAfterItsAddressChanged()
        {
            var phones = new[] { P("A1", PhoneState.Ready, "Work phone"), P("192.168.1.40:41233", PhoneState.Ready, "Pixel 8") };
            Assert.Equal("192.168.1.40:41233", PhoneChoice.Pick(phones, "192.168.1.40:37011", "Pixel 8").Serial);
        }

        [Fact]
        public void Choice_TakesAReadyPhoneBeforeOneWaitingToBeAllowed()
        {
            var phones = new[] { P("A1", PhoneState.Unauthorized), P("B2", PhoneState.Ready, "Pixel 8") };
            Assert.Equal("B2", PhoneChoice.Pick(phones, null, null).Serial);
            Assert.Equal("A1", PhoneChoice.Pick(new[] { P("A1", PhoneState.Unauthorized) }, null, null).Serial);
        }

        [Fact]
        public void Choice_NeverOffersAPhoneThatCannotBeUsed()
        {
            Assert.Null(PhoneChoice.Pick(new[] { P("A1", PhoneState.Offline), P("B2", PhoneState.Other) }, "A1", null));
            Assert.Null(PhoneChoice.Pick(null, null, null));
        }

        // ---- Finding a sleeping phone on the fixed port (14 Dec 2026) ----

        [Fact]
        public void Choice_NeverPicksTheFixedPort_WhichOnlyFindsThePhone()
        {
            var both = new[] { P("192.168.1.177:5555", PhoneState.Ready, "CMF Phone"), P("192.168.1.177:37283", PhoneState.Ready, "CMF Phone") };
            Assert.Equal("192.168.1.177:37283", PhoneChoice.Pick(both, "192.168.1.177:38707", "CMF Phone").Serial);
            Assert.Null(PhoneChoice.Pick(new[] { P("192.168.1.177:5555", PhoneState.Ready, "CMF Phone") }, null, "CMF Phone"));
        }

        [Fact]
        public void WifiAddress_IsTheWlanRoutesSource_NotMobileData()
        {
            // the CMF Phone 2 Pro's "ip route" on 14 Dec 2026: mobile data (ccmni2) first, then Wi-Fi
            const string route =
                "10.0.0.0/8 dev ccmni2 proto kernel scope link src 10.109.43.183 \n" +
                "192.168.1.0/24 dev wlan0 proto kernel scope link src 192.168.1.177 \n";
            Assert.Equal("192.168.1.177", PhoneParse.WifiAddress(route));
            Assert.Null(PhoneParse.WifiAddress("10.0.0.0/8 dev ccmni2 proto kernel scope link src 10.109.43.183\n"));
            Assert.Null(PhoneParse.WifiAddress(null));
        }

        [Fact]
        public void OpenPorts_TakesThePortsOpenToTheNetwork_NotTheFixedOneOrThePhonesOwn()
        {
            // the CMF Phone 2 Pro's "ss -ltn", read over the fixed port on 14 Dec 2026
            const string ss =
                "State       Recv-Q Send-Q Local Address:Port               Peer Address:Port\n" +
                "LISTEN      0      0      127.0.0.1:1110               0.0.0.0:*\n" +
                "LISTEN      0      0      127.0.0.1:39345              0.0.0.0:*\n" +
                "LISTEN      0      0            *:37283                    *:*\n" +
                "LISTEN      0      0            *:5555                     *:*\n" +
                "LISTEN      0      0        [::1]:1110                     *:*\n" +
                "LISTEN      0      0       [::ffff:127.0.0.1]:43789                    *:*\n";
            Assert.Equal(new[] { 37283 }, PhoneParse.OpenPorts(ss));
            Assert.Equal(new[] { 41234 }, PhoneParse.OpenPorts("tcp        0      0 0.0.0.0:41234           0.0.0.0:*               LISTEN\n"));
            Assert.Empty(PhoneParse.OpenPorts(null));
        }

        // ---- The offer on a cable (2744A) ----

        private static Phone Usb(string serial, string name, PhoneState state = PhoneState.Ready) => new Phone { Serial = serial, State = state, Name = name };

        [Fact]
        public void Offer_IsForAReadyPhoneOnACable()
        {
            var phones = new[] { Usb("R58M1", "Pixel 8") };
            Assert.Equal("R58M1", PhoneOffer.Pick(phones, null, null, null, null).Serial);
            Assert.Null(PhoneOffer.Pick(new[] { Usb("R58M1", null, PhoneState.Unauthorized) }, null, null, null, null));
            Assert.Null(PhoneOffer.Pick(new[] { new Phone { Serial = "192.168.1.40:41233", State = PhoneState.Ready, Name = "Pixel 8", Wireless = true } }, null, null, null, null));
        }

        [Fact]
        public void Offer_NeverForThePhoneRodaAlreadyUses_EvenWhenItCameOverWiFiBefore()
        {
            var phones = new[] { Usb("R58M1", "Pixel 8") };
            Assert.Null(PhoneOffer.Pick(phones, "R58M1", "Pixel 8", null, null));
            Assert.Null(PhoneOffer.Pick(phones, "adb-R58M1-XyZ._adb-tls-connect._tcp", "Pixel 8", null, null));
            Assert.NotNull(PhoneOffer.Pick(phones, "adb-OTHER._adb-tls-connect._tcp", "Work phone", null, null));
        }

        [Fact]
        public void Offer_NotNowAndOncePerPlugIn()
        {
            var phones = new[] { Usb("R58M1", "Pixel 8"), Usb("X9", "Tablet") };
            Assert.Equal("X9", PhoneOffer.Pick(phones, null, null, new[] { "R58M1" }, null).Serial);
            Assert.Equal("X9", PhoneOffer.Pick(phones, null, null, null, new[] { "R58M1" }).Serial);
            Assert.Null(PhoneOffer.Pick(phones, null, null, new[] { "R58M1" }, new[] { "X9" }));
        }

        [Fact]
        public void NotNow_IsKeptWithoutRepeatsAndOnlyTheNewest()
        {
            string text = PhoneOffer.Decline("", "A");
            text = PhoneOffer.Decline(text, "B");
            text = PhoneOffer.Decline(text, "A");
            Assert.Equal(new[] { "B", "A" }, PhoneOffer.Declined(text));
            Assert.Equal(new[] { "A" }, PhoneOffer.Declined(PhoneOffer.Undecline(text, "B")));
            for (int i = 0; i < 30; i++) text = PhoneOffer.Decline(text, "P" + i);
            var kept = PhoneOffer.Declined(text);
            Assert.Equal(PhoneOffer.DeclinedKept, kept.Count);
            Assert.Equal("P29", kept[kept.Count - 1]);
            Assert.Empty(PhoneOffer.Declined(null));
        }

        [Fact]
        public void ScreenSize_ReadsWmSize_AndTheOwnersOverrideWins()
        {
            Assert.Equal((1080, 2400), PhoneParse.ScreenSize("Physical size: 1080x2400\r\n").Value);
            Assert.Equal((720, 1600), PhoneParse.ScreenSize("Physical size: 1080x2400\nOverride size: 720x1600\n").Value);
            Assert.Null(PhoneParse.ScreenSize("error: closed"));
            Assert.Null(PhoneParse.ScreenSize(null));
        }

        [Fact]
        public void Docked_ScreenIsBorderlessAndOnTop()
        {
            var a = ScrcpyCommand.Arguments(new PhoneView { Serial = "R58M1", Borderless = true, AlwaysOnTop = true, X = 10, Y = 20, Width = 300, Height = 640 });
            Assert.Contains("--window-borderless", a);
            Assert.Contains("--always-on-top", a);
            Assert.Contains("--window-width=300", a);
            Assert.DoesNotContain("--always-on-top", ScrcpyCommand.Arguments(new PhoneView { Serial = "R58M1" }));
        }

        [Fact]
        public void Keys_AreAndroidsOwnKeyCodes()
        {
            Assert.Equal(4, (int)PhoneKey.Back);
            Assert.Equal(3, (int)PhoneKey.Home);
            Assert.Equal(187, (int)PhoneKey.Recent);
        }

        [Fact]
        public void Pairing_QrCodeIsSquareWithItsFinderPatternsAndBorder()
        {
            bool[,] m = PhonePairing.New().QrModules();
            int n = m.GetLength(0);
            Assert.Equal(n, m.GetLength(1));
            Assert.True(n >= 21 + 8);
            // the four-module light border
            for (int i = 0; i < n; i++) { Assert.False(m[0, i]); Assert.False(m[i, 0]); Assert.False(m[n - 1, i]); Assert.False(m[i, n - 1]); }
            // the finder patterns' dark rings start just inside the border, at three corners
            Assert.True(m[4, 4]); Assert.True(m[4, n - 5]); Assert.True(m[n - 5, 4]);
        }

        // 4258A: "adb push" deletes a file that has the name already, so nothing is pushed before the phone has called a name free
        [Theory]
        [InlineData(@"D:\Papers\Letter.pdf", 0, "Letter.pdf", "'/sdcard/Download/Letter.pdf'")]
        [InlineData(@"D:\Papers\Letter.pdf", 2, "Letter (3).pdf", "'/sdcard/Download/Letter (3).pdf'")]
        [InlineData(@"D:\Papers\-Kari's blåbær; $(x) & y.txt", 0, "-Kari's blåbær; $(x) & y.txt", @"'/sdcard/Download/-Kari'\''s blåbær; $(x) & y.txt'")]
        public async Task SendToDownloads_NeverWritesOverAFileThere(string path, int taken, string name, string quoted)
        {
            var runs = new List<string[]>();
            var adb = new Adb("adb.exe", (args, timeout, cancel) =>
            {
                runs.Add(args.ToArray());
                return Task.FromResult((true, args.Contains("push") ? path + ": 1 file pushed, 0 skipped.\n" : taken-- > 0 ? "taken\r\n" : "free\r\n"));
            });
            Assert.Equal((name, null), await adb.SendToDownloadsAsync("PHONE1", path));
            Assert.Equal(new[] { "-s", "PHONE1", "shell", "[ -e " + quoted + " ] && echo taken || echo free" }, runs[^2]);
            Assert.Equal(new[] { "-s", "PHONE1", "push", path, "/sdcard/Download/" + name }, runs[^1]);
        }

        [Fact]
        public async Task SendToDownloads_SaysWhyAndSendsNothingToAPhoneThatDoesNotAnswer()
        {
            int runs = 0;
            var gone = new Adb("adb.exe", (args, timeout, cancel) => { runs++; return Task.FromResult((false, "adb.exe: device 'PHONE1' not found\r\n")); });
            Assert.Equal((null, "adb.exe: device 'PHONE1' not found"), await gone.SendToDownloadsAsync("PHONE1", @"D:\Papers\Letter.pdf"));
            Assert.Equal(1, runs);

            var full = new Adb("adb.exe", (args, timeout, cancel) => Task.FromResult(args.Contains("push") ? (false, "adb: error: No space left on device\n") : (true, "free\n")));
            Assert.Equal((null, "adb: error: No space left on device"), await full.SendToDownloadsAsync("PHONE1", @"D:\Papers\Letter.pdf"));

            var emptyFolder = new Adb("adb.exe", (args, timeout, cancel) => Task.FromResult((true, args.Contains("push") ? @"D:\Papers\: 0 files pushed, 0 skipped." : "free")));
            Assert.Null((await emptyFolder.SendToDownloadsAsync("PHONE1", @"D:\Papers")).name);
        }
    }
}
