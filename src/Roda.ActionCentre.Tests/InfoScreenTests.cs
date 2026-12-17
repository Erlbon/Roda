// Roda addition (17 Dec 2026, ROADMAP 3ba). Licensed under the Apache License 2.0. The info screen: PhoneBox's settings
// as Roda writes them, and what Roda pushes to its agent.
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Nodes;
using System.Threading.Tasks;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class InfoScreenSettingsTests
    {
        private const string Adb = "C:\\Roda\\scrcpy\\adb.exe";

        [Fact]
        public void The_first_settings_hold_only_scrcpys_adb_and_later_ones_keep_the_agents_own_keys()
        {
            Assert.Equal(Adb, (string)JsonNode.Parse(InfoScreenSettings.Prepare(null, Adb))["adbPath"]);

            string written = InfoScreenSettings.Prepare("{\"port\": 8765, \"adbPath\": \"C:\\\\old\\\\adb.exe\", // a comment\n}", Adb);
            JsonNode config = JsonNode.Parse(written);
            Assert.Equal(Adb, (string)config["adbPath"]);
            Assert.Equal(8765, (int)config["port"]);

            Assert.Null(InfoScreenSettings.Prepare(written, Adb));
        }

        [Fact]
        public void Rodas_page_goes_first_once_the_agent_has_written_its_own_pages()
        {
            Assert.Null(InfoScreenSettings.WithRodaPage("{\"adbPath\": \"x\"}"));    // added before the agent's defaults, it would keep them out

            string withPage = InfoScreenSettings.WithRodaPage("{\"pages\": [{\"id\": \"home\", \"widgets\": []}, {\"id\": \"ai\"}]}");
            var pages = JsonNode.Parse(withPage)["pages"].AsArray();
            Assert.Equal(new[] { "roda", "home", "ai" }, pages.Select(p => (string)p["id"]).ToArray());
            var keys = pages[0]["widgets"].AsArray().Select(w => (string)w["options"]["key"]).Where(k => k != null).ToArray();
            Assert.Equal(new[] { InfoScreenFeed.AlertsKey, InfoScreenFeed.DndKey, InfoScreenFeed.UpdatesKey }, keys);

            Assert.Null(InfoScreenSettings.WithRodaPage(withPage));
        }

        [Theory]
        [InlineData("C:\\Roda\\PhoneBox\\PhoneBoxAgent.exe", true)]
        [InlineData("c:\\roda\\phonebox\\phoneboxagent.exe", true)]
        [InlineData("C:\\Roda\\PhoneBox settings\\PhoneBoxAgent.exe", false)]                     // the folder beside it
        [InlineData("C:\\Users\\me\\AppData\\Local\\PhoneBox\\app\\PhoneBoxAgent.exe", false)]  // the person's own copy
        [InlineData(null, false)]
        public void An_update_ends_only_the_agent_that_runs_from_the_parts_folder(string exe, bool ends)
        {
            Assert.Equal(ends, InfoScreenAgent.RunsFrom(exe, "C:\\Roda\\PhoneBox"));
            Assert.Equal(ends, InfoScreenAgent.RunsFrom(exe, "C:\\Roda\\PhoneBox\\"));
        }
    }

    public class InfoScreenPhoneTests
    {
        [Theory]
        [InlineData(null, AppInstall.NoAgent)]
        [InlineData("{\"devices\":[],\"unauthorized\":[],\"appMissing\":[]}", AppInstall.NoPhone)]
        [InlineData("{\"devices\":[\"R58M\"],\"unauthorized\":[],\"appMissing\":[\"R58M\"]}", AppInstall.Install)]
        [InlineData("{\"devices\":[\"R58M\"],\"unauthorized\":[],\"appMissing\":[]}", AppInstall.AlreadyThere)]
        [InlineData("{\"devices\":[],\"unauthorized\":[\"R58M\"],\"appMissing\":[]}", AppInstall.NeedsAllow)]
        public void The_button_acts_on_what_the_agent_sees(string info, AppInstall expected)
        {
            Assert.Equal(expected, InfoScreenPhone.Plan(info));
        }

        [Fact]
        public void Only_a_phone_that_lacks_the_app_is_installed_on_and_every_other_state_says_what_to_do()
        {
            Assert.Null(InfoScreenPhone.Say(AppInstall.Install));
            foreach (AppInstall plan in new[] { AppInstall.NoAgent, AppInstall.NoPhone, AppInstall.NeedsAllow, AppInstall.AlreadyThere })
                Assert.False(string.IsNullOrWhiteSpace(InfoScreenPhone.Say(plan)));
            Assert.Contains("USB debugging", InfoScreenPhone.Say(AppInstall.NoPhone));
            Assert.Contains("Allow", InfoScreenPhone.Say(AppInstall.NeedsAllow));
        }
    }

    public class InfoScreenFeedTests
    {
        private sealed class FakeAgent
        {
            public readonly List<(string Path, string Body)> Taken = new List<(string, string)>();
            public bool Up = true;

            public Task<bool> Post(string path, string body)
            {
                if (Up) Taken.Add((path, body));
                return Task.FromResult(Up);
            }

            public JsonArray Items() => JsonNode.Parse(Taken.Last(t => t.Path == "/api/push/" + InfoScreenFeed.AlertsKey).Body)["items"].AsArray();
            public int Pops => Taken.Count(t => t.Path == "/api/notify");
        }

        private static (AlertCenter, FakeAgent, InfoScreenFeed) Setup()
        {
            var center = new AlertCenter(null, 50);
            var agent = new FakeAgent();
            return (center, agent, new InfoScreenFeed(center, agent.Post));
        }

        [Fact]
        public async Task The_phone_lists_the_panels_alerts_with_their_colours_and_drops_a_dismissed_one()
        {
            var (center, agent, feed) = Setup();
            var disk = center.Post(new Alert { Title = "Disk C: is almost full", Message = "4 GB left", Colour = AlertColour.Red });
            center.Post(new Alert { Title = "Backup finished", Colour = AlertColour.Green });
            await feed.SyncAsync();
            Assert.Equal(new[] { "error", "ok" }, agent.Items().Select(i => (string)i["level"]).OrderBy(l => l).ToArray());

            center.Dismiss(disk.Id);
            await feed.SyncAsync();
            Assert.Equal("Backup finished", (string)Assert.Single(agent.Items())["label"]);
        }

        [Fact]
        public async Task An_urgent_alert_pops_up_once_and_alerts_held_by_do_not_disturb_wait()
        {
            var (center, agent, feed) = Setup();
            center.SetManualDnd(true);
            center.Post(new Alert { Title = "Printer out of paper" });                 // normal: held while do not disturb is on
            center.Post(new Alert { Title = "Roda started again after an error.", Urgency = AlertUrgency.Urgent });
            await feed.SyncAsync();
            await feed.SyncAsync();

            Assert.Equal("Roda started again after an error.", (string)Assert.Single(agent.Items())["label"]);
            Assert.Equal(1, agent.Pops);
            Assert.Contains(agent.Taken, t => t.Path == "/api/push/" + InfoScreenFeed.DndKey && t.Body.Contains("On"));
        }

        [Fact]
        public async Task What_the_agent_did_not_take_is_sent_again_when_it_is_back()
        {
            var (center, agent, feed) = Setup();
            agent.Up = false;
            center.Post(new Alert { Title = "Disk C: is almost full", Urgency = AlertUrgency.Urgent });
            feed.SetUpdatesWaiting(3);
            await feed.SyncAsync();
            Assert.Empty(agent.Taken);

            agent.Up = true;
            await feed.SyncAsync();
            Assert.Single(agent.Items());
            Assert.Equal(1, agent.Pops);
            Assert.Equal(3, (int)JsonNode.Parse(agent.Taken.Single(t => t.Path == "/api/push/" + InfoScreenFeed.UpdatesKey).Body)["value"]);

            int before = agent.Taken.Count;
            await feed.SyncAsync();
            Assert.Equal(before, agent.Taken.Count);                                 // nothing changed, nothing sent
        }

        [Fact]
        public async Task An_agent_started_again_after_an_update_gets_every_value_but_no_second_pop_up()
        {
            var (center, agent, feed) = Setup();
            center.Post(new Alert { Title = "Disk C: is almost full", Urgency = AlertUrgency.Urgent });
            await feed.SyncAsync();
            agent.Taken.Clear();

            await feed.ResendAsync();
            Assert.Equal(new[] { InfoScreenFeed.AlertsKey, InfoScreenFeed.DndKey, InfoScreenFeed.UpdatesKey },
                agent.Taken.Select(t => t.Path.Substring("/api/push/".Length)).ToArray());
            Assert.Equal(0, agent.Pops);
        }
    }
}
