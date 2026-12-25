// Roda addition (new file, 7 Dec 2026, 1966D, 2275B-2285B). Licensed under the Apache License 2.0.
// The pages of a Web page desktop and the plain rules about them: the address as typed, which links stay in Roda's
// window (2280B), when a page is reloaded (2282B), which browser opens a page that needs your own sign-ins (2276A,
// 2156A) and how (2277B: the browser's app window, not kiosk mode). Pure, so it is tested without windows; the window
// itself (WebPageWindow) and the host's part (FeatureDesktopHost.Web) are not in RodaPE.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json.Serialization;

namespace Roda.FeatureDesktops
{
    /// <summary>One page on a Web page desktop (2275B: each in its own window).</summary>
    public sealed class WebPage
    {
        [JsonPropertyName("name")] public string Name { get; set; }

        [JsonPropertyName("address")] public string Address { get; set; }

        /// <summary>2276A: "My browser (my sign-ins and extensions)"; off: Roda's own window.</summary>
        [JsonPropertyName("inBrowser")] public bool InBrowser { get; set; }

        /// <summary>2282B: reload every so many minutes; 0 is never.</summary>
        [JsonPropertyName("reloadMinutes")] public int ReloadMinutes { get; set; }

        /// <summary>Ctrl and the mouse wheel, remembered per page (Roda's window only).</summary>
        [JsonPropertyName("zoom")] public double Zoom { get; set; } = 1.0;

        /// <summary>The name on the bar: the name given, or the site's host.</summary>
        [JsonIgnore]
        public string Shown => !string.IsNullOrWhiteSpace(Name) ? Name.Trim() : WebRules.HostOf(Address) ?? Address ?? "Page";
    }

    /// <summary>What a link click does in Roda's window (2280B).</summary>
    public enum LinkVerdict
    {
        /// <summary>Goes on in the same window.</summary>
        Stay,
        /// <summary>Opens in the browser; the window stays where it is.</summary>
        ToBrowser,
    }

    /// <summary>The browser that opens a page ticked "My browser" (2156A: the default browser if it is Edge or
    /// Chrome, otherwise Edge).</summary>
    public enum WebBrowser
    {
        Edge,
        Chrome,
    }

    public static class WebRules
    {
        /// <summary>2282B: the choices for "Reload every".</summary>
        public static readonly IReadOnlyList<int> ReloadChoices = new[] { 0, 1, 5, 15, 60 };

        /// <summary>An address as typed, made whole: "grafana.home/d/x" gets https://, "localhost:3000" and plain
        /// addresses on the home network get http:// (they rarely have certificates). Null when it is not a web
        /// address.</summary>
        public static string Normalise(string typed)
        {
            if (string.IsNullOrWhiteSpace(typed)) return null;
            string t = typed.Trim();
            if (Uri.TryCreate(t, UriKind.Absolute, out Uri u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps))
                return u.AbsoluteUri;
            if (t.Contains("://") || t.Contains(' ')) return null;
            string host = t.Split('/', '?', '#')[0].Split(':')[0];
            bool local = host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || IsPrivateAddress(host) || !host.Contains('.');
            string whole = (local ? "http://" : "https://") + t;
            return Uri.TryCreate(whole, UriKind.Absolute, out u) && !string.IsNullOrEmpty(u.Host) ? u.AbsoluteUri : null;
        }

        /// <summary>
        /// 8 Dec 2026 (the owner: "vg" became http://vg/, "needs to be a checker here"): the host of a whole address when it
        /// is a bare name with no dot (a machine on the home network, or a site typed without its ending), which must be
        /// looked up before the page is saved; null for localhost, an IP address or a name with a dot.
        /// </summary>
        public static string BareHostToCheck(string wholeAddress)
        {
            string host = HostOf(wholeAddress);
            if (string.IsNullOrEmpty(host) || host.Contains('.') || host.Equals("localhost", StringComparison.OrdinalIgnoreCase)) return null;
            if (System.Net.IPAddress.TryParse(host, out _)) return null;
            return host;
        }

        /// <summary>The whole names to try for a bare name that is not on the network: this country's ending first
        /// ("vg" in Norway: vg.no), then .com. Region is a two-letter country code such as "NO".</summary>
        public static IReadOnlyList<string> FullNameGuesses(string bareHost, string region)
        {
            var list = new List<string>();
            if (string.IsNullOrEmpty(bareHost)) return list;
            string r = (region ?? "").Trim().ToLowerInvariant();
            if (r == "gb") r = "uk";
            if (r.Length == 2 && r.All(char.IsLetter)) list.Add(bareHost + "." + r);
            if (!list.Contains(bareHost + ".com")) list.Add(bareHost + ".com");
            return list;
        }

        /// <summary>The whole address with its host swapped for another (path and query kept); https for a public name.</summary>
        public static string WithHost(string wholeAddress, string newHost)
        {
            if (!Uri.TryCreate(wholeAddress ?? "", UriKind.Absolute, out Uri u)) return null;
            var b = new UriBuilder(u) { Host = newHost, Scheme = Uri.UriSchemeHttps, Port = -1 };
            return b.Uri.AbsoluteUri;
        }

        private static bool IsPrivateAddress(string host)
        {
            if (!System.Net.IPAddress.TryParse(host, out System.Net.IPAddress ip)) return false;
            byte[] b = ip.GetAddressBytes();
            if (b.Length != 4) return System.Net.IPAddress.IsLoopback(ip);
            return b[0] == 10 || b[0] == 127 || (b[0] == 192 && b[1] == 168) || (b[0] == 172 && b[1] >= 16 && b[1] <= 31) || (b[0] == 100 && b[1] >= 64 && b[1] <= 127);
        }

        public static string HostOf(string address) =>
            Uri.TryCreate(address ?? "", UriKind.Absolute, out Uri u) && !string.IsNullOrEmpty(u.Host) ? u.Host : null;

        // second-level labels under which a country's sites are named (bbc.co.uk, abc.net.au): the site is then the
        // last three labels, not two
        private static readonly HashSet<string> SecondLevels = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "co", "com", "net", "org", "gov", "ac", "edu", "ne", "or", "go", "gv", "priv",
        };

        /// <summary>The site a host belongs to: "news.bbc.co.uk" gives "bbc.co.uk", "www.yr.no" gives "yr.no";
        /// an address on the home network ("grafana.home", "192.168.1.5", "nas") is its own site.</summary>
        public static string SiteOf(string host)
        {
            if (string.IsNullOrEmpty(host)) return null;
            host = host.TrimEnd('.').ToLowerInvariant();
            if (System.Net.IPAddress.TryParse(host.Trim('[', ']'), out _)) return host;
            string[] labels = host.Split('.');
            if (labels.Length <= 2) return host;
            int take = labels[labels.Length - 1].Length == 2 && SecondLevels.Contains(labels[labels.Length - 2]) ? 3 : 2;
            return string.Join(".", labels.Skip(labels.Length - take));
        }

        public static bool SameSite(string a, string b)
        {
            string sa = SiteOf(HostOf(a)), sb = SiteOf(HostOf(b));
            return sa != null && string.Equals(sa, sb, StringComparison.OrdinalIgnoreCase);
        }

        // words in a host or path that mark a sign-in page: those stay in the window even when clicked (a "Sign in
        // with Microsoft" button links straight to login.microsoftonline.com), or sign-ins would break
        private static readonly string[] SignInWords = { "login", "logon", "signin", "sign-in", "sign_in", "oauth", "openid", "authorize", "/auth", "auth.", "/sso", "sso.", "saml", "accounts.google.", "appleid.apple." };

        public static bool LooksLikeSignIn(string address)
        {
            if (!Uri.TryCreate(address ?? "", UriKind.Absolute, out Uri u)) return false;
            string s = (u.Host + u.AbsolutePath).ToLowerInvariant();
            return SignInWords.Any(w => s.Contains(w));
        }

        /// <summary>2280B: a link to another site opens in the browser; moves the site makes by itself (redirects,
        /// script) and sign-in pages stay in the window. A mailto: link goes to Windows; any other address that is not a web
        /// address (a program's own link) stays in the window.</summary>
        /// <param name="pageAddress">The address the page was given (its home).</param>
        /// <param name="target">Where the window is about to go.</param>
        /// <param name="userClicked">The person clicked or typed it, not the site.</param>
        /// <param name="redirect">The server sent the window on.</param>
        public static LinkVerdict Decide(string pageAddress, string target, bool userClicked, bool redirect)
        {
            if (!Uri.TryCreate(target ?? "", UriKind.Absolute, out Uri u)) return LinkVerdict.Stay;
            if (u.Scheme == "about" || u.Scheme == "data" || u.Scheme == "blob") return LinkVerdict.Stay;
            if (redirect || !userClicked) return LinkVerdict.Stay;
            if (u.Scheme != Uri.UriSchemeHttp && u.Scheme != Uri.UriSchemeHttps)
                return u.Scheme.Equals(Uri.UriSchemeMailto, StringComparison.OrdinalIgnoreCase) ? LinkVerdict.ToBrowser : LinkVerdict.Stay;
            if (SameSite(pageAddress, target) || LooksLikeSignIn(target)) return LinkVerdict.Stay;
            return LinkVerdict.ToBrowser;
        }

        /// <summary>True only for schemes safe to hand off to Windows' default handler (http, https, mailto).</summary>
        public static bool IsSafeExternalScheme(string address)
        {
            if (!Uri.TryCreate(address ?? "", UriKind.Absolute, out Uri u)) return false;
            return u.Scheme == Uri.UriSchemeHttp
                || u.Scheme == Uri.UriSchemeHttps
                || u.Scheme.Equals(Uri.UriSchemeMailto, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>2280B: a link that asks for a new window opens in the browser, unless it is a sign-in (those
        /// talk back to the page that opened them, so they stay with it).</summary>
        public static LinkVerdict DecideNewWindow(string target) =>
            LooksLikeSignIn(target) ? LinkVerdict.Stay : LinkVerdict.ToBrowser;

        /// <summary>2282B: the page is due for a reload; never while the person is typing in it.</summary>
        public static bool ReloadDue(int minutes, DateTime lastLoaded, DateTime now, bool typing) =>
            minutes > 0 && !typing && now - lastLoaded >= TimeSpan.FromMinutes(minutes);

        public static string ReloadText(int minutes) => minutes switch
        {
            0 => "Never",
            1 => "Every minute",
            60 => "Every hour",
            _ => $"Every {minutes} minutes",
        };

        /// <summary>The hover box's line for a page that reloads itself (a whole text, for the translation).</summary>
        public static string ReloadsLine(int minutes) => minutes switch
        {
            1 => "Reloads every minute",
            60 => "Reloads every hour",
            _ => $"Reloads every {minutes} minutes",
        };

        /// <summary>2281A: how long to wait before trying an unreachable page again.</summary>
        public static readonly TimeSpan RetryAfter = TimeSpan.FromSeconds(30);

        /// <summary>2156A, 2276A: Chrome when it is the default browser, otherwise Edge (also when the default is a
        /// third browser, or Chrome is not found).</summary>
        public static WebBrowser BrowserFor(string defaultProgId, bool chromeFound)
        {
            if (chromeFound && !string.IsNullOrEmpty(defaultProgId) && defaultProgId.StartsWith("ChromeHTML", StringComparison.OrdinalIgnoreCase))
                return WebBrowser.Chrome;
            return WebBrowser.Edge;
        }

        public static string BrowserFile(WebBrowser b) => b == WebBrowser.Chrome ? "chrome.exe" : "msedge.exe";

        /// <summary>2277B: the browser's app window, in the everyday profile: the page alone, no address bar or tabs.
        /// Not kiosk mode, which in Edge opens a private window and in Chrome is ignored while Chrome is open.</summary>
        public static string AppWindowArguments(string address) => "--app=\"" + (address ?? "").Replace("\"", "%22") + "\"";
    }
}
