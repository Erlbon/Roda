// Roda addition (new file, 26 Dec 2026, 1962A, 1975B). Licensed under the Apache License 2.0.
// A site installed as an app from Edge or Chrome, or made a web app in Roda, told from its address. Chromium makes the
// app's id from the site's manifest id (else its start address): SHA-256 twice, the first 16 bytes, each hex digit
// moved to a..p (chrome/browser/web_applications/app_id_helpers.cc, GenerateAppIdFromManifestId, and
// components/crx_file/id_util.cc, GenerateId). The window's app id holds "_crx_<id>" (web_app_helpers.cc,
// GenerateApplicationNameFromAppId), cut to fit Windows' 64 letters by ShortenAppModelIdComponent in
// chrome/installer/util/shell_util.cc when it is joined with the browser's and the profile's names. Edge on Windows 11
// installs a site as a Windows package instead, named after the site ("www.youtube.com-54E21B02", seen with Edge 159).

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;

namespace Roda.Common
{
    public static class SiteApps
    {
        /// <summary>The id Chrome and Edge give an app whose manifest id (or start address, or the address of the page it was
        /// installed from) is this one.</summary>
        public static string AppId(string manifestId)
        {
            byte[] twice = SHA256.HashData(SHA256.HashData(Encoding.UTF8.GetBytes(manifestId)));
            var id = new StringBuilder(32);
            foreach (byte b in twice.Take(16)) id.Append((char)('a' + (b >> 4))).Append((char)('a' + (b & 15)));
            return id.ToString();
        }

        /// <summary>True when the window's app id is that of a browser site app made from one of these addresses, or of Roda's
        /// own web app (Roda.Web.host) of the same site. A site given as a bare host ("claude.ai") is taken as the page
        /// "https://claude.ai/".</summary>
        public static bool Matches(string windowAppId, IEnumerable<string> addresses)
        {
            if (string.IsNullOrEmpty(windowAppId)) return false;
            foreach (string address in addresses)
            {
                string full = address.Contains("://") ? address : "https://" + address + "/";
                if (BrowserApp(windowAppId, AppId(full))) return true;
                if (RodaWebApp(windowAppId, full)) return true;
                if (IsPackageOf(windowAppId, full)) return true;
            }
            return false;
        }

        /// <summary>True when the package, by its family name or an app id in it, is the one Edge made of the site at this
        /// address: the site's host, a hyphen and eight hex digits.</summary>
        public static bool IsPackageOf(string package, string address)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri u)) return false;
            string name = package.Split('_')[0], start = u.Host + "-";
            return name.Length == start.Length + 8 && name.StartsWith(start, StringComparison.OrdinalIgnoreCase) && name.Skip(start.Length).All(Uri.IsHexDigit);
        }

        private static bool BrowserApp(string windowAppId, string id)
        {
            string whole = "_crx_" + id;
            foreach (string part in windowAppId.Split('.'))
            {
                if (part == whole) return true;
                for (int desired = 2; desired < whole.Length; desired++)
                    if (part == whole.Substring(0, desired / 2) + whole.Substring(whole.Length - (desired + 1) / 2)) return true;
            }
            return false;
        }

        // WebAppShortcuts.AppId: "Roda.Web." + the host of the address the app was made from
        private static bool RodaWebApp(string windowAppId, string address)
        {
            const string prefix = "Roda.Web.";
            if (!windowAppId.StartsWith(prefix, StringComparison.OrdinalIgnoreCase) || !Uri.TryCreate(address, UriKind.Absolute, out Uri u)) return false;
            string site = windowAppId.Substring(prefix.Length).ToLowerInvariant(), host = u.Host.ToLowerInvariant();
            if (host.StartsWith("www.")) host = host.Substring(4);
            return site == host || site == "www." + host || site.EndsWith("." + host);
        }
    }
}
