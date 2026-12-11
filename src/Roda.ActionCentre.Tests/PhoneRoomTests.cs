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
    }
}
