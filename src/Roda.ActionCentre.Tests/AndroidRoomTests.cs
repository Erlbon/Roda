// Tests for the program panel's rooms and the Android drawer's rules (10 Dec 2026, 2662A-2668A). Pure: no window.
using System.Collections.Generic;
using System.Linq;
using Roda.ActionCentre;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class PanelRoomsTests
    {
        [Fact]
        public void OnlyProgramsMeansNoTabRow() => Assert.Empty(PanelRooms.Tabs(androidRoom: false));

        [Fact]
        public void TheAndroidRoomAddsATab() =>
            Assert.Equal(new[] { PanelRooms.Programs, PanelRooms.Android }, PanelRooms.Tabs(androidRoom: true));

        [Fact]
        public void TheRememberedRoomOpensWhenItIsThere()
        {
            Assert.Equal(PanelRooms.Android, PanelRooms.Pick("Android", androidRoom: true));
            Assert.Equal(PanelRooms.Programs, PanelRooms.Pick("Android", androidRoom: false));
            Assert.Equal(PanelRooms.Programs, PanelRooms.Pick("Programs", androidRoom: true));
            Assert.Equal(PanelRooms.Programs, PanelRooms.Pick(null, androidRoom: true));
            Assert.Equal(PanelRooms.Programs, PanelRooms.Pick("Something later", androidRoom: true));
        }
    }

    public class AndroidDrawerTests
    {
        private static List<AndroidTile> Apps() => new List<AndroidTile>
        {
            new AndroidTile { Package = "org.z.notes", Name = "Notes" },
            new AndroidTile { Package = "org.example.calc", Name = "OpenCalc" },
            new AndroidTile { Package = "net.a.clock", Name = "alarm Clock" },
            new AndroidTile { Package = "org.other.notes", Name = "Notes" },
        };

        [Fact]
        public void AppsAreAToZByNameAsInAndroidsDrawer()
        {
            List<AndroidTile> list = AndroidDrawer.Filter(Apps(), null);
            Assert.Equal(new[] { "alarm Clock", "Notes", "Notes", "OpenCalc" }, list.Select(a => a.Name));
            Assert.Equal("org.other.notes", list[1].Package);   // same name: by package
        }

        [Fact]
        public void TheSearchMatchesNameOrPackage()
        {
            Assert.Equal(new[] { "OpenCalc" }, AndroidDrawer.Filter(Apps(), "calc").Select(a => a.Name));
            Assert.Equal(new[] { "alarm Clock" }, AndroidDrawer.Filter(Apps(), "net.a").Select(a => a.Name));
            Assert.Equal(2, AndroidDrawer.Filter(Apps(), "  NOTES ").Count);
            Assert.Empty(AndroidDrawer.Filter(Apps(), "zzz"));
            Assert.Empty(AndroidDrawer.Filter(null, "a"));
        }

        [Fact]
        public void FourColumnsFitTheProgramPanel()
        {
            Assert.Equal(4, AndroidDrawer.Columns(260 - 24));   // 1819A, less the margins
            Assert.Equal(7, AndroidDrawer.Columns(440 - 24));   // a docked width later (2665A)
            Assert.Equal(1, AndroidDrawer.Columns(10));
        }

        [Fact]
        public void AnAppWithoutIconGetsItsFirstLetter()
        {
            Assert.Equal("O", AndroidDrawer.Letter(new AndroidTile { Name = "openCalc" }));
            Assert.Equal("O", AndroidDrawer.Letter(new AndroidTile { Package = "org.x" }));
            Assert.Equal("?", AndroidDrawer.Letter(new AndroidTile()));
        }

        [Fact]
        public void SizesReadAsAndroidSaysThem()
        {
            Assert.Equal("unknown", AndroidDrawer.Bytes(-1));
            Assert.Equal("512 bytes", AndroidDrawer.Bytes(512));
            Assert.EndsWith(" kB", AndroidDrawer.Bytes(4096));
            Assert.EndsWith(" MB", AndroidDrawer.Bytes(12L * 1024 * 1024));
            Assert.Equal("Large phone", AndroidDrawer.SizeName(AndroidTileSize.LargePhone));
        }

        [Fact]
        public void OnlyApksGoToTheAndroidRoom() =>
            Assert.Equal(new[] { @"C:\d\a.APK", @"C:\d\c.xapk", @"C:\d\d.apks", @"C:\d\e.apkm" },
                AndroidDrawer.Apks(new[] { @"C:\d\a.APK", @"C:\d\b.exe", @"C:\d\c.xapk", @"C:\d\d.apks", @"C:\d\e.apkm", @"C:\d\f.apk.txt", null }));
    }
}
