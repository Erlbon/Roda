// Roda addition (11 Dec 2026, Milestone A, 2740A-2746A): the Phone room's tab and drawing rules.
using System;
using Roda.ActionCentre;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class PhoneRoomTests
    {
        [Fact]
        public void PhoneTabComesAfterProgramsAndAndroid()
        {
            Assert.Equal(new[] { PanelRooms.Programs, PanelRooms.Android, PanelRooms.Phone }, PanelRooms.Tabs(androidRoom: true, phoneRoom: true));
            Assert.Equal(new[] { PanelRooms.Programs, PanelRooms.Phone }, PanelRooms.Tabs(androidRoom: false, phoneRoom: true));
            Assert.Empty(PanelRooms.Tabs(androidRoom: false, phoneRoom: false));
        }

        [Fact]
        public void RememberedPhoneRoomOpensOnlyWhileThereIsOne()
        {
            Assert.Equal(PanelRooms.Phone, PanelRooms.Pick("Phone", androidRoom: false, phoneRoom: true));
            Assert.Equal(PanelRooms.Programs, PanelRooms.Pick("Phone", androidRoom: true, phoneRoom: false));
            Assert.Equal(PanelRooms.Android, PanelRooms.Pick("Android", androidRoom: true, phoneRoom: true));
        }

        [Theory]
        [InlineData(PhoneRoomStage.Ready, true)]
        [InlineData(PhoneRoomStage.Away, true)]
        [InlineData(PhoneRoomStage.NoPhone, false)]
        [InlineData(PhoneRoomStage.Pairing, false)]
        [InlineData(PhoneRoomStage.NoTools, false)]
        [InlineData(PhoneRoomStage.Unauthorized, false)]
        public void SwitchShowsWhileThereIsAPhoneToShow(PhoneRoomStage stage, bool shown) =>
            Assert.Equal(shown, PhoneRoomRules.HasSwitch(stage));

        [Fact]
        public void AwayPhoneIsDimmedAndItsButtonsRest()
        {
            Assert.True(PhoneRoomRules.PictureOpacity(PhoneRoomStage.Away) < 1);
            Assert.Equal(1.0, PhoneRoomRules.PictureOpacity(PhoneRoomStage.Ready));
            Assert.False(PhoneRoomRules.ButtonsWork(PhoneRoomStage.Away));
            Assert.True(PhoneRoomRules.ButtonsWork(PhoneRoomStage.Ready));
        }

        [Fact]
        public void AppsViewIsKeptOnlyWhileThereIsAPhone()
        {
            Assert.Equal(PhoneRoomRules.AppsView, PhoneRoomRules.View("Apps", PhoneRoomStage.Ready));
            Assert.Equal(PhoneRoomRules.AppsView, PhoneRoomRules.View("Apps", PhoneRoomStage.Away));
            Assert.Equal(PhoneRoomRules.Screen, PhoneRoomRules.View("Apps", PhoneRoomStage.NoPhone));
            Assert.Equal(PhoneRoomRules.Screen, PhoneRoomRules.View(null, PhoneRoomStage.Ready));
        }

        [Fact]
        public void ScreenDocksOnlyOnTheScreenViewWithThePhoneHere()
        {
            Assert.True(PhoneRoomRules.Docks(PanelRooms.Phone, PhoneRoomStage.Ready, PhoneRoomRules.Screen, ownWindow: false));
            Assert.False(PhoneRoomRules.Docks(PanelRooms.Phone, PhoneRoomStage.Ready, PhoneRoomRules.Screen, ownWindow: true));
            Assert.False(PhoneRoomRules.Docks(PanelRooms.Phone, PhoneRoomStage.Ready, PhoneRoomRules.AppsView, ownWindow: false));
            Assert.False(PhoneRoomRules.Docks(PanelRooms.Phone, PhoneRoomStage.Away, PhoneRoomRules.Screen, ownWindow: false));
            Assert.False(PhoneRoomRules.Docks(PanelRooms.Programs, PhoneRoomStage.Ready, PhoneRoomRules.Screen, ownWindow: false));
        }

        private const double AppBarPanelWidth = 260;

        [Fact]
        public void ThePanelIsWideForApps_FitsTheDockedScreen_AndIsNarrowOtherwise()
        {
            const double docked = 367;
            double Width(string room, PhoneRoomStage stage, string view, bool own = false) => PhoneRoomRules.PanelWidth(room, stage, view, own, AppBarPanelWidth, docked);
            const double wide = PhoneRoomRules.WideDip;
            Assert.Equal(AppBarPanelWidth, Width(PanelRooms.Android, PhoneRoomStage.NoPhone, PhoneRoomRules.Screen));
            Assert.Equal(docked, Width(PanelRooms.Phone, PhoneRoomStage.Ready, PhoneRoomRules.Screen));
            Assert.Equal(wide, Width(PanelRooms.Phone, PhoneRoomStage.Ready, PhoneRoomRules.AppsView));
            Assert.Equal(wide, Width(PanelRooms.Phone, PhoneRoomStage.Away, PhoneRoomRules.AppsView));
            Assert.Equal(wide, Width(PanelRooms.Phone, PhoneRoomStage.Ready, PhoneRoomRules.AppsView, own: true));
            // the phone's picture (its own window, or away) and the cards keep the narrow panel, as Programs does
            Assert.Equal(AppBarPanelWidth, Width(PanelRooms.Phone, PhoneRoomStage.Ready, PhoneRoomRules.Screen, own: true));
            Assert.Equal(AppBarPanelWidth, Width(PanelRooms.Phone, PhoneRoomStage.Away, PhoneRoomRules.Screen));
            Assert.Equal(AppBarPanelWidth, Width(PanelRooms.Phone, PhoneRoomStage.NoPhone, PhoneRoomRules.AppsView));
            Assert.Equal(AppBarPanelWidth, Width(PanelRooms.Phone, PhoneRoomStage.Pairing, PhoneRoomRules.Screen));
            Assert.Equal(AppBarPanelWidth, Width(PanelRooms.Programs, PhoneRoomStage.Ready, PhoneRoomRules.AppsView));
            Assert.Equal(7, AndroidDrawer.Columns(wide - 24));
        }

        [Fact]
        public void DockedScreenKeepsThePhonesShapeAndIsCentred()
        {
            // a tall spot: the width decides
            Assert.Equal((10, 45, 400, 889), PhoneRoomRules.Fit(10, 0, 400, 980, 2400.0 / 1080.0));
            // a low spot: the height decides
            Assert.Equal((155, 20, 270, 600), PhoneRoomRules.Fit(0, 20, 580, 600, 2400.0 / 1080.0));
            // no shape known yet: a usual phone's
            Assert.Equal(PhoneRoomRules.Fit(0, 0, 300, 2000, 20.0 / 9.0), PhoneRoomRules.Fit(0, 0, 300, 2000, 0));
            Assert.Equal((5, 5, 0, 0), PhoneRoomRules.Fit(5, 5, 0, 100, 2));
        }

        [Fact]
        public void DockedPanelIsAsWideAsTheScreenAtTheRoomsHeight()
        {
            const double phone = 2400.0 / 1080.0, scale = 1.75;
            double width = PhoneRoomRules.DockedWidth(754, phone, AppBarPanelWidth, 800);
            Assert.Equal(367, width);
            // the screen then fills the spot's height, and the spot's width to a pixel: no black bars at the sides
            int spotW = (int)Math.Round((width - PhoneRoomRules.DockChromeDip) * scale), spotH = (int)Math.Round(750 * scale);
            var fit = PhoneRoomRules.Fit(0, 0, spotW, spotH, phone);
            Assert.Equal(spotH, fit.Height);
            Assert.InRange(spotW - fit.Width, 0, 2);
            // a low room keeps the narrow panel; a tablet's wide screen stops at the limit; an unknown shape is a usual phone's
            Assert.Equal(AppBarPanelWidth, PhoneRoomRules.DockedWidth(400, phone, AppBarPanelWidth, 800));
            Assert.Equal(800, PhoneRoomRules.DockedWidth(754, 1600.0 / 2560.0, AppBarPanelWidth, 800));
            Assert.Equal(PhoneRoomRules.DockedWidth(754, 20.0 / 9.0, AppBarPanelWidth, 800), PhoneRoomRules.DockedWidth(754, 0, AppBarPanelWidth, 800));
        }

        [Fact]
        public void LooksOftenWhileShownNowAndThenWhileInUseNeverOtherwise()
        {
            Assert.Equal(TimeSpan.FromSeconds(5), PhoneRoomRules.LookEvery(PhoneRoomStage.NoPhone, shown: true));
            Assert.Equal(TimeSpan.FromSeconds(5), PhoneRoomRules.LookEvery(PhoneRoomStage.Away, shown: true));
            Assert.Equal(TimeSpan.FromSeconds(30), PhoneRoomRules.LookEvery(PhoneRoomStage.Away, shown: false));
            Assert.Equal(TimeSpan.FromSeconds(30), PhoneRoomRules.LookEvery(PhoneRoomStage.Ready, shown: false));
            Assert.Null(PhoneRoomRules.LookEvery(PhoneRoomStage.NoPhone, shown: false));
            Assert.Null(PhoneRoomRules.LookEvery(PhoneRoomStage.NoTools, shown: false));
            // the pairing has its own wait; the room does not look on top of it
            Assert.Null(PhoneRoomRules.LookEvery(PhoneRoomStage.Pairing, shown: true));
        }

        [Fact]
        public void BackupViewWidensPanelAndDoesNotDockScreen()
        {
            Assert.Equal(PhoneRoomRules.BackupView, PhoneRoomRules.View(PhoneRoomRules.BackupView, PhoneRoomStage.Ready));
            Assert.Equal(PhoneRoomRules.BackupView, PhoneRoomRules.View(PhoneRoomRules.BackupView, PhoneRoomStage.Away));
            Assert.Equal(PhoneRoomRules.Screen, PhoneRoomRules.View(PhoneRoomRules.BackupView, PhoneRoomStage.NoPhone));
            Assert.False(PhoneRoomRules.Docks(PanelRooms.Phone, PhoneRoomStage.Ready, PhoneRoomRules.BackupView, ownWindow: false));
            Assert.Equal(PhoneRoomRules.WideDip, PhoneRoomRules.PanelWidth(PanelRooms.Phone, PhoneRoomStage.Ready, PhoneRoomRules.BackupView, ownWindow: false, AppBarPanelWidth, 367));
            Assert.Equal(PhoneRoomRules.WideDip, PhoneRoomRules.PanelWidth(PanelRooms.Phone, PhoneRoomStage.Away, PhoneRoomRules.BackupView, ownWindow: false, AppBarPanelWidth, 367));
        }

        [Fact]
        public void BackupOfferShowsOncePerPlugInWhenMissingOrOlderThanSevenDays()
        {
            var now = new DateTime(2026, 12, 20, 12, 0, 0, DateTimeKind.Utc);
            Assert.True(PhoneRoomRules.ShouldOfferBackup(hasCompletedBackup: false, lastCompletedUtc: null, now, alreadyOfferedThisPlugIn: false));
            Assert.False(PhoneRoomRules.ShouldOfferBackup(hasCompletedBackup: false, lastCompletedUtc: null, now, alreadyOfferedThisPlugIn: true));
            Assert.False(PhoneRoomRules.ShouldOfferBackup(hasCompletedBackup: true, lastCompletedUtc: now.AddDays(-6), now, alreadyOfferedThisPlugIn: false));
            Assert.True(PhoneRoomRules.ShouldOfferBackup(hasCompletedBackup: true, lastCompletedUtc: now.AddDays(-8), now, alreadyOfferedThisPlugIn: false));
            Assert.False(PhoneRoomRules.ShouldOfferBackup(hasCompletedBackup: true, lastCompletedUtc: now.AddDays(-14), now, alreadyOfferedThisPlugIn: true));
        }
    }
}
