using System.Linq;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    // Roda addition (17 Dec 2026): the Data room's saved things and rules (3680B-3689A).
    public class DataRoomTests
    {
        [Theory]
        [InlineData("https://acme-prod.snowflakecomputing.com/console", "acme-prod.snowflakecomputing.com", "https://acme-prod.snowflakecomputing.com/console")]
        [InlineData("  https://adb-123.azuredatabricks.net  ", "adb-123.azuredatabricks.net", "https://adb-123.azuredatabricks.net/")]
        public void A_copied_web_address_makes_an_environment_named_after_its_host(string clipboard, string name, string address)
        {
            Assert.Equal((name, address), DataRules.FromClipboard(clipboard).Value);
        }

        // a stray paste of ordinary text must not add a tab
        [Theory]
        [InlineData("")]
        [InlineData("select * from sales")]
        [InlineData("hello")]
        [InlineData("see https://a.example.com and more")]
        [InlineData("ftp://files.example.com")]
        [InlineData("https://a.example.com\nhttps://b.example.com")]
        public void Other_clipboard_text_adds_nothing(string clipboard)
        {
            Assert.Null(DataRules.FromClipboard(clipboard));
        }

        [Fact]
        public void Two_environments_on_a_tab_never_share_a_name_and_each_has_its_own_store_id()
        {
            var tab = new DataTab { Kind = DataKinds.Snowflake };
            DataEnvironment a = DataRules.Add(tab, "Prod", "https://p.example.com");
            DataEnvironment b = DataRules.Add(tab, "prod", "https://q.example.com");
            DataEnvironment c = DataRules.Add(tab, null, "https://r.example.com");

            Assert.Equal(new[] { "Prod", "prod 2", "r.example.com" }, tab.Environments.Select(e => e.Name));
            Assert.Equal(3, tab.Environments.Select(e => e.Id).Distinct().Count());
            Assert.True(a.InBrowser && b.InBrowser && c.InBrowser);   // 3681C: the browser first
        }

        [Fact]
        public void The_tabs_are_saved_and_read_back_and_what_is_broken_is_made_whole()
        {
            var set = new FeatureDesktopSet();
            FeatureDesktop d = set.Make("MON-B", "Dell", FeatureKinds.Data, new[] { "MON-A", "MON-B" }, "MON-A");
            var tab = new DataTab { Name = "Work", Kind = DataKinds.Databricks };
            DataEnvironment env = DataRules.Add(tab, "Test", "https://t.example.com", inBrowser: false);
            env.Places.Add(new DataPlace { Name = "Monthly load", Address = "https://t.example.com/n/1" });
            d.DataTabs.Add(tab);

            FeatureDesktop back = FeatureDesktopSet.FromText(set.ToText()).ForMonitor("MON-B");
            DataEnvironment again = back.DataTabs.Single().Environments.Single();
            Assert.Equal(env.Id, again.Id);
            Assert.False(again.InBrowser);
            Assert.Equal("Monthly load", again.Places.Single().Name);

            FeatureDesktop odd = FeatureDesktopSet.FromText(
                "[{\"monitor\":\"M\",\"kind\":\"data\",\"dataTabs\":[{\"kind\":\"nonsense\",\"environments\":[{\"name\":\"x\"},{\"address\":\"https://a.example.com\",\"places\":[{\"name\":\"p\"}]}]}]}]").ForMonitor("M");
            DataTab fixedTab = odd.DataTabs.Single();
            Assert.Equal(DataKinds.Other, fixedTab.Kind);
            Assert.Equal("a.example.com", fixedTab.Environments.Single().Shown);
            Assert.NotEmpty(fixedTab.Environments.Single().Id);
            Assert.Empty(fixedTab.Environments.Single().Places);
        }
    }
}
