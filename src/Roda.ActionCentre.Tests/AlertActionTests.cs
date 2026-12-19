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

        [Fact]
        public void Only_urgent_or_red_alerts_start_open_and_a_choice_by_hand_wins()   // 3140B, 3141A
        {
            var normal = new Alert { Title = "Backup finished", Colour = AlertColour.Green };
            var urgent = new Alert { Title = "Roda stopped", Urgency = AlertUrgency.Urgent };
            var red = new Alert { Title = "Disk full", Colour = AlertColour.Red };

            Assert.False(AlertItem.FromActive(normal, DateTime.Now).IsOpen);
            Assert.True(AlertItem.FromActive(urgent, DateTime.Now).IsOpen);
            Assert.True(AlertItem.FromActive(red, DateTime.Now).IsOpen);
            Assert.True(AlertItem.FromActive(normal, DateTime.Now, open: true).IsOpen);
            Assert.False(AlertItem.FromActive(urgent, DateTime.Now, open: false).IsOpen);
            Assert.Equal(System.Windows.TextWrapping.Wrap, AlertItem.FromActive(urgent, DateTime.Now).TitleWrapping);
            Assert.Equal(System.Windows.TextWrapping.NoWrap, AlertItem.FromActive(normal, DateTime.Now).TitleWrapping);
        }

        [Fact]
        public void An_offer_has_two_answers_and_each_runs_once()   // 2744A: "Use Pixel 8 in Roda?" Yes, Not now
        {
            var center = new AlertCenter();
            int yes = 0, notNow = 0;
            Alert alert = center.Post(new Alert { Title = "Use Pixel 8 in Roda?", ActionText = "Yes", Act = () => yes++,
                                                  SecondText = "Not now", SecondAct = () => notNow++ });
            AlertItem item = AlertItem.FromActive(alert, DateTime.Now);
            Assert.Equal("Not now", item.SecondText);
            Assert.Equal(System.Windows.Visibility.Visible, item.ButtonsVisibility);

            Assert.True(center.RunSecond(alert.Id));
            Assert.Equal(1, notNow);
            Assert.Equal(0, yes);
            Assert.Empty(center.Active);
            Assert.False(center.RunSecond(alert.Id));
            Assert.False(center.RunAction(alert.Id));   // gone: the other answer does not run either
            Assert.Equal(0, yes);
        }

        [Fact]
        public void An_alert_without_buttons_has_no_button_row()
        {
            var center = new AlertCenter();
            Alert alert = center.Post(new Alert { Title = "t", SecondText = "Not now" });
            Assert.False(center.RunSecond(alert.Id));
            AlertItem item = AlertItem.FromActive(alert, DateTime.Now);
            Assert.Null(item.SecondText);
            Assert.Equal(System.Windows.Visibility.Collapsed, item.ButtonsVisibility);
        }
    }
}
