// Tests for the program panel's rooms, the Android drawer's rules (10 Dec 2026, 2662A-2668A) and "Get apps" (2669A). Pure: no window.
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

    /// <summary>"Get apps from F-Droid" (2669A, 4230A-4235A).</summary>
    public class StoreRulesTests
    {
        private static StoreStage Stage(bool engine = true, bool canGet = true, bool picked = false, bool folder = true, string code = null) =>
            StoreRules.Stage(engine, canGet, picked, folder, code);

        [Fact]
        public void ThePageSaysWhatIsMissingFirst()
        {
            Assert.Equal(StoreStage.NoEngine, Stage(engine: false, canGet: false, folder: false));
            Assert.Equal(StoreStage.TooOld, Stage(canGet: false, folder: false));
            Assert.Equal(StoreStage.PickedTooOld, Stage(canGet: false, picked: true));
            Assert.Equal(StoreStage.NoList, Stage(folder: false));
            Assert.Equal(StoreStage.NoList, Stage(code: "no_index"));
            Assert.Equal(StoreStage.Ready, Stage());
            Assert.Equal(StoreStage.Ready, Stage(code: "server"));   // the search failed: the page stays and says so
        }

        private static readonly StoreApp App = new StoreApp { Package = "p", Name = "P", Version = "1.1" };
        private static readonly StoreApp Here = App with { Installed = true, InstalledVersion = "1.0" };

        [Fact]
        public void AnAppHasTheOneButtonThatFits()
        {
            Assert.Equal(StoreButton.Get, StoreRules.Button(App, null));
            Assert.Equal(StoreButton.None, StoreRules.Button(App with { Runs = false }, null));
            Assert.Equal(StoreButton.Open, StoreRules.Button(Here, null));
            Assert.Equal(StoreButton.Update, StoreRules.Button(Here with { Newer = true }, null));
            Assert.Equal(StoreButton.Open, StoreRules.Button(Here with { Newer = true, Runs = false }, null));   // the new version does not run here
            Assert.Equal(StoreButton.Open, StoreRules.Button(Here with { Newer = true, InstalledVersion = "1.1" }, null));   // updated since the search
        }

        [Fact]
        public void RodaLooksOnceADayButNeverBeforeTheFirstPress()
        {
            var now = new System.DateTime(2026, 12, 23, 12, 0, 0);
            StoreLook Look(System.DateTime? fetched, bool asked = false, bool byItself = true, bool looked = true) => StoreRules.Look(asked, byItself, fetched, looked, now);

            Assert.Equal(StoreLook.None, Look(null, asked: true, looked: false));   // the first fetch is asked for on its own page
            Assert.Equal(StoreLook.Fetch, Look(now.AddDays(-1)));
            Assert.Equal(StoreLook.None, Look(now.AddHours(-23)));
            Assert.Equal(StoreLook.OnThisPC, Look(now.AddHours(-23), looked: false));

            Assert.Equal(StoreLook.None, Look(now.AddDays(-9), byItself: false));
            Assert.Equal(StoreLook.OnThisPC, Look(now.AddDays(-9), byItself: false, looked: false));
            Assert.Equal(StoreLook.Fetch, Look(now, asked: true, byItself: false));
        }

        [Fact]
        public void AFetchCanBeStoppedUntilItInstalls()
        {
            foreach (StoreStep step in System.Enum.GetValues<StoreStep>())
                Assert.Equal(step == StoreStep.Install ? StoreButton.None : StoreButton.Stop, StoreRules.Button(App, new StoreJob { Package = "p", Step = step }));
        }

        [Fact]
        public void EveryStepSaysWhatItDoesAndForHowLong()
        {
            var start = new System.DateTime(2026, 12, 23, 12, 0, 0, System.DateTimeKind.Utc);
            foreach (StoreStep step in System.Enum.GetValues<StoreStep>())
                foreach (long total in new[] { 0L, 4_000_000L })
                {
                    var job = new StoreJob { Step = step, Done = 1_000_000, Total = total, Started = start, Heard = start.AddSeconds(125) };
                    string text = StoreRules.JobText(job, start.AddSeconds(125));
                    Assert.EndsWith("2:05", text);
                    Assert.Matches("^[A-Z][a-z]+ ?.* 2:05$", text);
                }
            var download = new StoreJob { Step = StoreStep.Download, Done = 1_000_000, Total = 4_000_000, Started = start, Heard = start };
            Assert.StartsWith("Getting 25 % of ", StoreRules.JobText(download, start.AddSeconds(5)));
            Assert.StartsWith("Still waiting", StoreRules.JobText(download, start.AddSeconds(25)));   // nothing has come for a while
        }

        [Fact]
        public void EveryWarningIsSaidInWords()
        {
            var ads = new StoreWarning(StoreRules.Warning("Ads", "Ads"), "A banner");
            Assert.Equal(new[] { "This app may not work in Roda", "May need Google's services, which Roda does not have", "Shows advertising" },
                StoreRules.Warnings(runs: true, mayNotWork: true, google: true, new[] { ads }).Select(w => w.Text));
            Assert.Equal("Needs another Android than Roda's", Assert.Single(StoreRules.Warnings(runs: false, mayNotWork: true, google: false, new StoreWarning[0])).Text);
            // one F-Droid has come up with since is not left out
            Assert.Equal("Sells your socks", StoreRules.Warning("SockSelling", "Sells your socks"));
            Assert.Equal("F-Droid warns about this app", StoreRules.Warning("SockSelling", null));
        }
    }

    public class AndroidDockingTests
    {
        [Theory]
        [InlineData(AndroidTileSize.Phone, AndroidPlace.Auto, true)]
        [InlineData(AndroidTileSize.LargePhone, AndroidPlace.Auto, true)]
        [InlineData(AndroidTileSize.Tablet, AndroidPlace.Auto, false)]
        [InlineData(AndroidTileSize.Tablet, AndroidPlace.Docked, true)]
        [InlineData(AndroidTileSize.Phone, AndroidPlace.OwnWindow, false)]
        [InlineData(AndroidTileSize.LargePhone, AndroidPlace.OwnWindow, false)]
        public void ATabletOpensInItsOwnWindowUnlessDockedAndWhatTheMenuChoseStays(AndroidTileSize size, AndroidPlace place, bool docks) =>
            Assert.Equal(docks, AndroidDocking.Docks(size, place));

        [Fact]
        public void AnAppThatRunsInAWindowOfItsOwnIsBroughtForwardNeverStartedAgainInThePanel()
        {
            Assert.Equal(AndroidOpen.Dock, AndroidDocking.Open(running: false, runningDocked: false, docks: true));
            Assert.Equal(AndroidOpen.OwnWindow, AndroidDocking.Open(running: false, runningDocked: false, docks: false));
            Assert.Equal(AndroidOpen.ShowDocked, AndroidDocking.Open(running: true, runningDocked: true, docks: true));
            Assert.Equal(AndroidOpen.ShowDocked, AndroidDocking.Open(running: true, runningDocked: true, docks: false));
            Assert.Equal(AndroidOpen.BringForward, AndroidDocking.Open(running: true, runningDocked: false, docks: true));
            Assert.Equal(AndroidOpen.BringForward, AndroidDocking.Open(running: true, runningDocked: false, docks: false));
        }

        [Fact]
        public void TheAppTakesTheRoomOnlyWhileTheAndroidRoomShowsItAndTheListIsNotWanted()
        {
            Assert.True(AndroidDocking.Shows(PanelRooms.Android, docked: true, listWanted: false));
            Assert.False(AndroidDocking.Shows(PanelRooms.Android, docked: true, listWanted: true));
            Assert.False(AndroidDocking.Shows(PanelRooms.Android, docked: false, listWanted: false));
            Assert.False(AndroidDocking.Shows(PanelRooms.Programs, docked: true, listWanted: false));
            Assert.False(AndroidDocking.Shows(PanelRooms.Phone, docked: true, listWanted: false));
        }

        [Fact]
        public void ThePanelFollowsTheRoomsHeightForTheAppAndNarrowsWithoutIt()
        {
            const double narrow = 260;
            // a tall room: the phone-sized app (420 by 760 and its 40 DIP Back bar) is as tall as the spot, the panel just wide enough
            double phone = DockRules.Width(754, AndroidDocking.Aspect(AndroidTileSize.Phone), narrow, 800);
            Assert.Equal(423, phone);
            // a short room stays at the narrow width, and a tablet is a wider shape than a phone, so a wider panel
            Assert.Equal(narrow, DockRules.Width(400, AndroidDocking.Aspect(AndroidTileSize.Phone), narrow, 800));
            Assert.True(DockRules.Width(754, AndroidDocking.Aspect(AndroidTileSize.Tablet), narrow, 800) > phone);
            Assert.Equal(phone, AndroidDocking.PanelWidth(shows: true, narrow, phone));
            Assert.Equal(narrow, AndroidDocking.PanelWidth(shows: false, narrow, phone));
        }

        [Fact]
        public void TheAppWindowIsPlacedAtItsOwnShapeInsideTheSpot()
        {
            // a wide spot: the height decides, the 420 by 800 window (display and Back bar) is centred
            Assert.Equal((90, 0, 420, 800), DockRules.Fit(0, 0, 600, 800, AndroidDocking.Aspect(AndroidTileSize.Phone)));
        }
    }
}
