// Roda addition (16 Dec 2026, cards 3231B and 3237A): the alert for Garrio's history, driven by state with no engine.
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
            var alerts = new GarrioHistoryAlerts(center, null, () => pressed = "make", () => pressed = "enter", () => pressed = "forget", () => pressed = "show", () => false);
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
            var alerts = new GarrioHistoryAlerts(center, null, () => pressed = "make", () => pressed = "enter", () => pressed = "forget", () => pressed = "show", () => false);
            alerts.Apply(GarrioHistoryState.WrongKey);
            var alert = Assert.Single(center.Active);
            Assert.Equal(AlertColour.Red, alert.Colour);
            Assert.True(center.RunAction(alert.Id));
            Assert.Equal("enter", pressed);
            Assert.Same(alert, Assert.Single(center.Active));   // the window it opened may have been cancelled
            Assert.True(center.RunSecond(alert.Id));
            Assert.Equal("forget", pressed);
            Assert.Same(alert, Assert.Single(center.Active));

            alerts.Apply(GarrioHistoryState.OpenEncrypted);
            Assert.Empty(center.Active);
        }

        [Fact]
        public void AKeyThatRodaMadeAsksForACopyUntilThereIsOne()
        {
            var center = new AlertCenter();
            bool notCopied = true, shown = false;
            var alerts = new GarrioHistoryAlerts(center, null, () => { }, () => { }, () => { }, () => shown = true, () => notCopied);
            alerts.Apply(GarrioHistoryState.OpenEncrypted);
            var alert = Assert.Single(center.Active);
            Assert.True(center.RunAction(alert.Id));
            Assert.True(shown);
            Assert.Same(alert, Assert.Single(center.Active));

            notCopied = false;
            alerts.Apply(GarrioHistoryState.OpenEncrypted);
            Assert.Empty(center.Active);
        }

        [Fact]
        public void AFileThatCannotBeReadRaisesARedAlertThatOffersNoKeyButtons()
        {
            var center = new AlertCenter();
            new GarrioHistoryAlerts(center, null, () => { }, () => { }, () => { }, () => { }, () => false).Apply(GarrioHistoryState.Unreadable);
            var alert = Assert.Single(center.Active);
            Assert.Equal(AlertColour.Red, alert.Colour);
            Assert.Null(alert.Act);
            Assert.Null(alert.SecondAct);
        }

        [Fact]
        public void ANewStateReplacesTheOldAlertAndNeverStacksThem()
        {
            var center = new AlertCenter();
            var alerts = new GarrioHistoryAlerts(center, null, () => { }, () => { }, () => { }, () => { }, () => false);
            alerts.Apply(GarrioHistoryState.KeyNeeded);
            alerts.Apply(GarrioHistoryState.WrongKey);
            Assert.Equal("Chat history is closed: wrong key", Assert.Single(center.Active).Title);
        }
    }
}
