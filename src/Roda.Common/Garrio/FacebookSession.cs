// Roda addition (new file, 22 Dec 2026). Licensed under the Apache License 2.0.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Roda.Common.Garrio
{
    /// <summary>When Facebook's own sign-in page has signed the person in, and what of it is kept: the session's cookies,
    /// which the engine takes as the Messenger account's password.</summary>
    public static class FacebookSession
    {
        public const string SignInPage = "https://www.facebook.com/";

        /// <summary>The session as the engine reads it, or null while Facebook still asks something. Only its home page
        /// counts: a code or "was this you" page can carry the cookies before the person has answered. Only what signs in
        /// again is kept, as Windows Credential Manager holds little.</summary>
        public static string From(string address, IEnumerable<(string Name, string Value)> cookies)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out var page) || page.Scheme != Uri.UriSchemeHttps
                || page.Host != "www.facebook.com" || (page.AbsolutePath != "/" && page.AbsolutePath != "/home.php"))
                return null;
            var kept = cookies.Where(c => c.Name is "datr" or "sb" or "c_user" or "xs" or "fr" && c.Value.Length > 0)
                .ToDictionary(c => c.Name, c => c.Value);
            return kept.ContainsKey("c_user") && kept.ContainsKey("xs") && kept.ContainsKey("datr")
                ? JsonSerializer.Serialize(kept) : null;
        }
    }
}
