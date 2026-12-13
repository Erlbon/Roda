using System;
using System.Linq;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    // Roda addition (7 Dec 2026): the Web page kind's rules (1966D, 2275B-2285B).
    public class WebPageTests
    {
        [Theory]
        [InlineData("https://yr.no", "https://yr.no/")]
        [InlineData("yr.no/nb", "https://yr.no/nb")]
        [InlineData("grafana.home/d/house", "https://grafana.home/d/house")]
        [InlineData("localhost:3000", "http://localhost:3000/")]
        [InlineData("192.168.1.5:8123", "http://192.168.1.5:8123/")]
        [InlineData("nas:5000", "http://nas:5000/")]
        [InlineData("  http://ha.home:8123  ", "http://ha.home:8123/")]
        public void An_address_is_made_whole(string typed, string whole)
        {
            Assert.Equal(whole, WebRules.Normalise(typed));
        }

        // 8 Dec 2026: "vg" became http://vg/; a bare name is looked up before it is saved
        [Theory]
        [InlineData("http://vg/", "vg")]
        [InlineData("http://nas:5000/", "nas")]
        [InlineData("https://vg.no/", null)]
        [InlineData("http://localhost:3000/", null)]
        [InlineData("http://192.168.1.5:8123/", null)]
        public void A_bare_name_is_checked(string whole, string bare)
        {
            Assert.Equal(bare, WebRules.BareHostToCheck(whole));
        }

        [Fact]
        public void Full_name_guesses_country_first_then_com()
        {
            Assert.Equal(new[] { "vg.no", "vg.com" }, WebRules.FullNameGuesses("vg", "NO"));
            Assert.Equal(new[] { "bbc.uk", "bbc.com" }, WebRules.FullNameGuesses("bbc", "GB"));
            Assert.Equal(new[] { "vg.com" }, WebRules.FullNameGuesses("vg", ""));
            Assert.Equal("https://vg.no/nyheter", WebRules.WithHost("http://vg/nyheter", "vg.no"));
        }

        [Theory]
        [InlineData("")]
        [InlineData("not an address")]
        [InlineData("ftp://files.example.org")]
        [InlineData("file:///C:/x.html")]
        public void Not_a_web_address(string typed)
        {
            Assert.Null(WebRules.Normalise(typed));
        }

        [Theory]
        [InlineData("news.bbc.co.uk", "bbc.co.uk")]
        [InlineData("www.yr.no", "yr.no")]
        [InlineData("grafana.home", "grafana.home")]
        [InlineData("192.168.1.5", "192.168.1.5")]
        [InlineData("nas", "nas")]
        [InlineData("a.b.example.com", "example.com")]
        public void The_site_of_a_host(string host, string site)
        {
            Assert.Equal(site, WebRules.SiteOf(host));
        }

        [Fact]
        public void A_clicked_link_to_another_site_goes_to_the_browser() // 2280B
        {
            const string home = "https://grafana.home/d/house";
            Assert.Equal(LinkVerdict.ToBrowser, WebRules.Decide(home, "https://www.nrk.no/nyheter", userClicked: true, redirect: false));
            Assert.Equal(LinkVerdict.Stay, WebRules.Decide(home, "https://grafana.home/d/garage", userClicked: true, redirect: false));
            Assert.Equal(LinkVerdict.Stay, WebRules.Decide("https://www.yr.no/nb", "https://yr.no/en", userClicked: true, redirect: false));
        }

        [Fact]
        public void Moves_the_site_makes_itself_stay() // 2280B: a sign-in
        {
            const string home = "https://portal.example.com";
            Assert.Equal(LinkVerdict.Stay, WebRules.Decide(home, "https://login.microsoftonline.com/common/oauth2", userClicked: false, redirect: true));
            Assert.Equal(LinkVerdict.Stay, WebRules.Decide(home, "https://elsewhere.org/", userClicked: false, redirect: false));
            // a "Sign in with ..." button links straight to the sign-in site: it stays too
            Assert.Equal(LinkVerdict.Stay, WebRules.Decide(home, "https://accounts.google.com/o/oauth2/auth", userClicked: true, redirect: false));
        }

        [Fact]
        public void A_word_like_lesson_is_not_a_sign_in()
        {
            Assert.False(WebRules.LooksLikeSignIn("https://school.example.org/lesson/5"));
            Assert.True(WebRules.LooksLikeSignIn("https://example.org/sso/start"));
            Assert.True(WebRules.LooksLikeSignIn("https://example.org/login"));
        }

        [Fact]
        public void Other_kinds_of_link_go_to_Windows()
        {
            Assert.Equal(LinkVerdict.ToBrowser, WebRules.Decide("https://a.org", "mailto:x@a.org", userClicked: true, redirect: false));
            Assert.Equal(LinkVerdict.Stay, WebRules.Decide("https://a.org", "mailto:x@a.org", userClicked: false, redirect: false));
            Assert.Equal(LinkVerdict.Stay, WebRules.Decide("https://a.org", "file:///C:/Windows/win.ini", userClicked: true, redirect: false));
            Assert.Equal(LinkVerdict.Stay, WebRules.Decide("https://a.org", "ms-msdt:id", userClicked: false, redirect: false));
            Assert.True(WebRules.IsSafeExternalScheme("https://example.org/page"));
            Assert.True(WebRules.IsSafeExternalScheme("http://example.org/page"));
            Assert.True(WebRules.IsSafeExternalScheme("mailto:user@example.org"));
            Assert.False(WebRules.IsSafeExternalScheme("file:///C:/Windows/notepad.exe"));
            Assert.False(WebRules.IsSafeExternalScheme("search-ms:query=test"));
            Assert.Equal(LinkVerdict.Stay, WebRules.Decide("https://a.org", "about:blank", userClicked: false, redirect: false));
        }

        [Fact]
        public void A_new_window_goes_to_the_browser_unless_it_is_a_sign_in() // 2280B
        {
            Assert.Equal(LinkVerdict.ToBrowser, WebRules.DecideNewWindow("https://www.nrk.no/"));
            Assert.Equal(LinkVerdict.Stay, WebRules.DecideNewWindow("https://login.live.com/oauth20_authorize.srf"));
        }

        [Fact]
        public void A_reload_is_due_only_when_set_and_not_while_typing() // 2282B
        {
            var t0 = new DateTime(2026, 12, 7, 12, 0, 0);
            Assert.False(WebRules.ReloadDue(0, t0, t0.AddHours(5), typing: false));
            Assert.False(WebRules.ReloadDue(5, t0, t0.AddMinutes(4), typing: false));
            Assert.True(WebRules.ReloadDue(5, t0, t0.AddMinutes(5), typing: false));
            Assert.False(WebRules.ReloadDue(5, t0, t0.AddMinutes(30), typing: true));
            Assert.Equal(new[] { 0, 1, 5, 15, 60 }, WebRules.ReloadChoices.ToArray());
            Assert.Equal("Never", WebRules.ReloadText(0));
            Assert.Equal("Every 15 minutes", WebRules.ReloadText(15));
        }

        [Fact]
        public void My_browser_is_Chrome_only_when_it_is_the_default() // 2156A, 2276A
        {
            Assert.Equal(WebBrowser.Chrome, WebRules.BrowserFor("ChromeHTML", chromeFound: true));
            Assert.Equal(WebBrowser.Edge, WebRules.BrowserFor("ChromeHTML", chromeFound: false));
            Assert.Equal(WebBrowser.Edge, WebRules.BrowserFor("MSEdgeHTM", chromeFound: true));
            Assert.Equal(WebBrowser.Edge, WebRules.BrowserFor("FirefoxURL-308046B0AF4A39CB", chromeFound: true));
            Assert.Equal(WebBrowser.Edge, WebRules.BrowserFor(null, chromeFound: true));
        }

        [Fact]
        public void The_browser_opens_an_app_window_not_kiosk_mode() // 2277B
        {
            string args = WebRules.AppWindowArguments("https://ha.home:8123/lovelace");
            Assert.Equal("--app=\"https://ha.home:8123/lovelace\"", args);
            Assert.DoesNotContain("kiosk", args);
        }

        [Fact]
        public void Pages_are_saved_with_the_desktop_and_start_empty() // 2275B, 2283B
        {
            var set = new FeatureDesktopSet();
            FeatureDesktop d = set.Make("MON-B", "Dell", FeatureKinds.Web, new[] { "MON-A", "MON-B" }, "MON-A");
            Assert.Empty(d.Pages);
            Assert.Equal(FeatureLayout.Front, d.Layout); // 1987A
            d.Pages.Add(new WebPage { Name = "House", Address = "https://grafana.home/d/house", ReloadMinutes = 5, Zoom = 1.25 });
            d.Pages.Add(new WebPage { Address = "http://ha.home:8123/", InBrowser = true });

            FeatureDesktopSet back = FeatureDesktopSet.FromText(set.ToText());
            FeatureDesktop b = back.ForMonitor("MON-B");
            Assert.Equal(2, b.Pages.Count);
            Assert.Equal("House", b.Pages[0].Shown);
            Assert.Equal(5, b.Pages[0].ReloadMinutes);
            Assert.Equal(1.25, b.Pages[0].Zoom);
            Assert.True(b.Pages[1].InBrowser);
            Assert.Equal("ha.home", b.Pages[1].Shown); // no name: the host
        }

        [Fact]
        public void An_older_setting_without_pages_still_reads()
        {
            FeatureDesktopSet set = FeatureDesktopSet.FromText("[{\"monitor\":\"MON-B\",\"kind\":\"media\",\"layout\":\"largeWithStrip\"}]");
            Assert.Empty(set.ForMonitor("MON-B").Pages);
        }

        [Fact]
        public void Web_page_is_built() // 1966D
        {
            Assert.True(FeatureDesktopHost.IsBuilt(FeatureKinds.Web));
            Assert.True(FeatureDesktopHost.IsBuilt(FeatureKinds.Ai));        // 2295A: the AI desktop folded in as a kind
            Assert.False(FeatureDesktopHost.IsBuilt(FeatureKinds.Machine));
        }
    }
}
