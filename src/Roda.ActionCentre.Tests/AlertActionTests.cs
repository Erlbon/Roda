using System;
using System.Linq;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    // 1877B (6 Dec 2026): an alert may carry its own button ("Restart Roda to finish the light theme" + Restart).
    public class AlertActionTests
    {
        [Fact]
        public void The_button_dismisses_the_alert_then_runs_its_action()
        {
            var center = new AlertCenter();
            int runs = 0;
            bool activeWhileRunning = true;
            Alert alert = center.Post(new Alert { Title = "Restart Roda to finish the light theme", ActionText = "Restart Roda" });
            alert.Act = () => { runs++; activeWhileRunning = center.Active.Any(a => a.Id == alert.Id); };

            Assert.True(center.RunAction(alert.Id));
            Assert.Equal(1, runs);
            Assert.False(activeWhileRunning);
            Assert.Empty(center.Active);
            Assert.Single(center.History);
            Assert.False(center.RunAction(alert.Id));   // gone: nothing runs twice
            Assert.Equal(1, runs);
        }

        [Fact]
        public void An_alert_without_an_action_has_no_button()
        {
            var center = new AlertCenter();
            Alert alert = center.Post(new Alert { Title = "t", ActionText = "Restart Roda" });
            Assert.False(center.RunAction(alert.Id));
            Assert.Single(center.Active);
            Assert.Null(AlertItem.FromActive(alert, DateTime.Now).ActionText);

            alert.Act = () => { };
            Assert.Equal("Restart Roda", AlertItem.FromActive(alert, DateTime.Now).ActionText);
        }
    }
}
