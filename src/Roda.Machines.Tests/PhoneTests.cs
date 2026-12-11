// Roda addition (11 Dec 2026, Milestone A, steps A1 and A2): reading what adb and scrcpy print, QR pairing, and scrcpy's
// command line. Nothing here runs adb or scrcpy.
using System;
using System.Linq;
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
    }
}
