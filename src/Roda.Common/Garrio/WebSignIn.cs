// Roda addition (new file, 22 Dec 2026). Licensed under the Apache License 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Roda.Common.Garrio
{
    /// <summary>A service signed in to on its website: when its own page has signed the person in, and what of it is kept,
    /// which the engine takes as the account's password: the session's cookies, or the address Microsoft's page ends at.</summary>
    public sealed class WebSignIn
    {
        public string Site { get; private init; }
        public string Page { get; private init; }
        private string[] Home { get; init; }
        private string[] Needed { get; init; }
        private string[] Useful { get; init; }

        /// <summary>Asks the page for the part of the session that is in no cookie; null for a site that has none.</summary>
        public string Script { get; private init; }

        private static readonly WebSignIn Facebook = new WebSignIn
        {
            Site = "Facebook", Page = "https://www.facebook.com/", Home = new[] { "/", "/home.php" },
            Needed = new[] { "c_user", "xs", "datr" }, Useful = new[] { "sb", "fr" },
        };

        private static readonly WebSignIn Instagram = new WebSignIn
        {
            // "onetap" offers to remember the sign-in, which is done by then
            Site = "Instagram", Page = "https://www.instagram.com/accounts/login/", Home = new[] { "/", "/direct/inbox/", "/accounts/onetap/" },
            Needed = new[] { "sessionid", "csrftoken", "ds_user_id" }, Useful = new[] { "mid", "ig_did", "datr", "rur" },
        };

        // The workspace the person opened, at app.slack.com/client/<workspace>/, names its token in the page's own storage
        // (Spoke-Garrio's docs/INTERFACE.md, 6f).
        private static readonly WebSignIn SlackSite = new WebSignIn
        {
            Site = "Slack", Page = "https://slack.com/signin", Needed = new[] { "d" }, Useful = Array.Empty<string>(),
            Script = "(() => { if (location.host !== 'app.slack.com') return null;"
                + " const teams = JSON.parse(localStorage.getItem('localConfig_v2') || '{}').teams || {};"
                + " return (teams[location.pathname.split('/')[2]] || Object.values(teams)[0] || {}).token || null; })()",
        };

        // Teams' own program as Microsoft's sign-in knows it. The page ends at Home, with a code that works once; the
        // engine trades it for a sign-in that lasts (Spoke-Garrio's docs/INTERFACE.md, 6g). Both ask the same organization,
        // given by its name, domain or id; none set: the one the person belongs to.
        private static WebSignIn Microsoft(string organization) => new WebSignIn
        {
            Site = "Microsoft", Home = new[] { "/common/oauth2/nativeclient" },
            Page = "https://login.microsoftonline.com/"
                + (organization.Length == 0 ? "organizations"
                    : organization.Contains('.') || Guid.TryParse(organization, out _) ? Uri.EscapeDataString(organization)
                    : Uri.EscapeDataString(organization) + ".onmicrosoft.com")
                + "/oauth2/authorize?client_id=1fec8e78-bce4-4aaf-ab1b-5451cc387264"
                + "&response_type=code&display=popup&prompt=select_account&amr_values=mfa"
                + "&redirect_uri=https%3A%2F%2Flogin.microsoftonline.com%2Fcommon%2Foauth2%2Fnativeclient",
        };

        /// <summary>How a service is signed in to; null for one that has another way.</summary>
        public static WebSignIn For(string protocol, string organization = "") => protocol switch
        {
            SomeRoomModel.Messenger => Facebook,
            SomeRoomModel.Instagram => Instagram,
            SomeRoomModel.Slack => SlackSite,
            SomeRoomModel.Teams => Microsoft(organization.Trim()),
            _ => null
        };

        /// <summary>The session as the engine reads it, or null while the site still asks something. Only its home page
        /// counts: a code or "was this you" page can carry the cookies before the person has answered. Only what signs in
        /// again is kept, as Windows Credential Manager holds little. token is what Script gave.</summary>
        public string Session(string address, IEnumerable<(string Name, string Value)> cookies, string token = null)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var page) || page.Scheme != Uri.UriSchemeHttps
                || !(this == SlackSite ? page.Host == "app.slack.com" && page.AbsolutePath.StartsWith("/client/") && !string.IsNullOrEmpty(token)
                    : page.Host == new Uri(Page).Host && Home.Contains(page.AbsolutePath)))
                return null;
            if (Needed == null) return page.Query.Length > 0 ? address : null;
            var kept = cookies.Where(c => (Needed.Contains(c.Name) || Useful.Contains(c.Name)) && c.Value.Length > 0)
                .ToDictionary(c => c.Name, c => c.Value);
            if (token != null) kept["token"] = token;
            return Needed.All(kept.ContainsKey) ? JsonSerializer.Serialize(kept) : null;
        }
    }
}
