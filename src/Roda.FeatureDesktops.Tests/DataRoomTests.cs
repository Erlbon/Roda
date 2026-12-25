using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common.Localization;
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

        // 3683A: DEFAULT and prod share a host, as in a real .databrickscfg; the named profile wins, a host with none gets no guess
        private const string DatabricksConfig = "[DEFAULT]\nhost = https://adb-1.12.azuredatabricks.net\n[__settings__]\n[dev]\nhost = https://adb-2.5.azuredatabricks.net\n[prod]\nhost = https://adb-1.12.azuredatabricks.net\n[twin-a]\nhost = https://adb-3.1.azuredatabricks.net/\n[twin-b]\nhost = https://adb-3.1.azuredatabricks.net\n";

        [Theory]
        [InlineData("https://adb-2.5.azuredatabricks.net/browse", "dev")]
        [InlineData("https://ADB-1.12.azuredatabricks.net", "prod")]
        [InlineData("https://adb-3.1.azuredatabricks.net", null)]
        [InlineData("https://adb-9.9.azuredatabricks.net", null)]
        public void An_environment_matches_the_one_databricks_profile_with_its_host(string address, string profile)
        {
            Assert.Equal(profile, DataTools.DatabricksProfile(DatabricksConfig, address));
        }

        [Fact]
        public void A_snowflake_environment_matches_the_connection_with_its_account()
        {
            const string toml = "[test]\naccount = \"acme_test\"\nuser = 'me'\n[prod]\naccount = \"acme-prod\"\n";
            Assert.Equal("test", DataTools.SnowflakeConnection(toml, "https://acme-test.snowflakecomputing.com/console"));
            Assert.Equal("prod", DataTools.SnowflakeConnection(toml, "https://ACME-PROD.snowflakecomputing.com"));
            Assert.Null(DataTools.SnowflakeConnection(toml, "https://other.snowflakecomputing.com"));
            Assert.Null(DataTools.SnowflakeConnection(toml, "https://app.snowflake.com/org/acct"));
        }

        [Fact]
        public void The_terminal_gets_the_matched_profile_the_host_when_none_matches_and_never_a_name_with_a_quote()
        {
            Assert.Equal("$env:DATABRICKS_CONFIG_PROFILE = 'dev'", DataTools.TerminalCommand(DataKinds.Databricks, "https://adb-2.5.azuredatabricks.net", DatabricksConfig, null));
            Assert.Equal("$env:DATABRICKS_HOST = 'https://adb-9.9.azuredatabricks.net'", DataTools.TerminalCommand(DataKinds.Databricks, "https://adb-9.9.azuredatabricks.net/x", DatabricksConfig, null));
            Assert.Equal("$env:SNOWFLAKE_DEFAULT_CONNECTION_NAME = 'prod'", DataTools.TerminalCommand(DataKinds.Snowflake, "https://acme-prod.snowflakecomputing.com", null, "[prod]\naccount = 'acme-prod'\n"));
            Assert.Equal("", DataTools.TerminalCommand(DataKinds.Snowflake, "https://acme-prod.snowflakecomputing.com", null, "[\"p'rod\"]\naccount = 'acme-prod'\n"));
            Assert.Equal("", DataTools.TerminalCommand(DataKinds.Snowflake, "https://x.snowflakecomputing.com", null, null));
        }

        // 25 Dec 2026: the tabs were only drawn, so a screen reader found no buttons there and the keyboard went past them
        [Fact]
        public void The_tabs_and_pencils_are_buttons_that_keep_the_persons_own_names_and_say_which_one_is_chosen()
        {
            Exception failed = null;
            var thread = new Thread(() =>
            {
                try
                {
                    ResourceDictionary theme = new Application().Resources;
                    foreach (string style in new[] { "RodaButton", "RodaTextBox", "RodaPasswordBox", "RodaComboBox", "RodaCheckBox", "RodaRadioButton", "SettingsListBox", "SettingsListView", "SettingsListHeader" })
                        theme[style] = new Style();
                    AutoTranslate.LanguageShown = "nb_NO";
                    AutoTranslate.Install();

                    // two names that are words of Roda's too, and a tab without a name
                    var work = new DataTab { Name = "Programs", Environments = { new DataEnvironment { Name = "Settings" } } };
                    var window = new DataRoomWindow(new FeatureDesktop { DataTabs = { work, new DataTab { Kind = DataKinds.Other } } }, () => { });
                    var content = (DockPanel)window.Content;   // laid out here, never shown
                    string Said(int row)
                    {
                        content.Measure(new Size(800, 600));
                        content.Arrange(new Rect(0, 0, 800, 600));
                        content.UpdateLayout();
                        return string.Join(" | ", Buttons(content.Children[row]).Select(b => (b.GetName() + " " + b.GetItemStatus()).Trim()));
                    }

                    Assert.Equal("Programs Valgt | Annet | Legg til en fane", Said(0));
                    Assert.Equal("Settings Valgt | Endre Settings | Legg til et miljø", Said(1));

                    ((IInvokeProvider)Buttons(content.Children[0]).ElementAt(1).GetPattern(PatternInterface.Invoke)).Invoke();
                    Dispatcher.CurrentDispatcher.Invoke(() => { }, DispatcherPriority.ContextIdle);
                    Assert.Equal("Programs | Annet Valgt | Legg til en fane", Said(0));
                    Assert.Equal("Legg til et miljø", Said(1));
                }
                catch (Exception ex) { failed = ex; }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            Assert.True(thread.Join(TimeSpan.FromSeconds(60)), "the test hung");
            Assert.Null(failed);
        }

        /// <summary>What a screen reader finds as a button and the keyboard stops at.</summary>
        private static IEnumerable<AutomationPeer> Buttons(DependencyObject under)
        {
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(under); i++)
            {
                DependencyObject child = VisualTreeHelper.GetChild(under, i);
                if (child is UIElement { Focusable: true } e && UIElementAutomationPeer.CreatePeerForElement(e) is AutomationPeer peer
                    && peer.GetAutomationControlType() == AutomationControlType.Button) yield return peer;
                foreach (AutomationPeer inside in Buttons(child)) yield return inside;
            }
        }
    }
}
