// Roda addition (16 Dec 2026, cards 3231B and 3237A): the alert for Garrio's history, driven by state with no engine.
using System;
using System.Linq;
using Roda.Common.Garrio;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class GarrioHistoryAlertsTests
    {
        [Fact]
        public void AKeyNeededRaisesOneYellowAlertWhoseButtonMakesTheKey()
        {
            var center = new AlertCenter();
            string pressed = null;
            var alerts = new GarrioHistoryAlerts(center, null, _ => pressed = "make", _ => pressed = "enter", _ => pressed = "forget");
            alerts.Apply(GarrioHistoryState.KeyNeeded);
            alerts.Apply(GarrioHistoryState.KeyNeeded);
            var alert = Assert.Single(center.Active);
            Assert.Equal(AlertColour.Yellow, alert.Colour);
            alert.Act();
            Assert.Equal("make", pressed);
            Assert.Equal("Later", alert.SecondText);
            Assert.Null(alert.SecondAct);
        }

        [Fact]
        public void AWrongKeyRaisesARedAlertWithEnterAndForgetButtons_andAnOpenStateTakesItAway()
        {
            var center = new AlertCenter();
            string pressed = null;
            var alerts = new GarrioHistoryAlerts(center, null, _ => pressed = "make", _ => pressed = "enter", _ => pressed = "forget");
            alerts.Apply(GarrioHistoryState.WrongKey);
            var alert = Assert.Single(center.Active);
            Assert.Equal(AlertColour.Red, alert.Colour);
            alert.Act();
            Assert.Equal("enter", pressed);
            alert.SecondAct();
            Assert.Equal("forget", pressed);

            alerts.Apply(GarrioHistoryState.OpenEncrypted);
            Assert.Empty(center.Active);
        }

        [Fact]
        public void AnAlertComesBackWhenItsButtonsWindowClosesWithNothingChosen()
        {
            var center = new AlertCenter();
            Action nothingChosen = null;
            var alerts = new GarrioHistoryAlerts(center, null, back => nothingChosen = back, _ => { }, _ => { });
            alerts.Apply(GarrioHistoryState.KeyNeeded);
            center.RunAction(Assert.Single(center.Active).Id);
            Assert.Empty(center.Active);
            nothingChosen();
            Assert.Single(center.Active);

            center.RunAction(center.Active[0].Id);
            alerts.Apply(GarrioHistoryState.OpenEncrypted);   // made elsewhere while the window was open
            nothingChosen();
            Assert.Empty(center.Active);
        }

        [Fact]
        public void ANewStateReplacesTheOldAlertAndNeverStacksThem()
        {
            var center = new AlertCenter();
            var alerts = new GarrioHistoryAlerts(center, null, _ => { }, _ => { }, _ => { });
            alerts.Apply(GarrioHistoryState.KeyNeeded);
            alerts.Apply(GarrioHistoryState.WrongKey);
            Assert.Equal("Chat history is closed: wrong key", Assert.Single(center.Active).Title);
        }
    }
}
