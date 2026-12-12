using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>A click on Sleep when Windows offers no sleep state (12 Dec 2026, MSJW): say why, offer the fix.</summary>
    public class SleepPlanTests
    {
        [Theory]
        [InlineData(true, true, SystemPower.SleepPlan.Sleep)]
        [InlineData(true, false, SystemPower.SleepPlan.Sleep)]
        [InlineData(false, true, SystemPower.SleepPlan.OfferHibernate)]
        [InlineData(false, false, SystemPower.SleepPlan.OfferTurnOnHibernation)]
        public void Sleep_falls_back_to_hibernation(bool canSleep, bool canHibernate, SystemPower.SleepPlan expected) =>
            Assert.Equal(expected, SystemPower.PlanSleep(canSleep, canHibernate));
    }
}
