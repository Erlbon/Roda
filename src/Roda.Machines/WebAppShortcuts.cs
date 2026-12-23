// Roda addition (21 Dec 2026, 3910C, 3911A). Licensed under the Apache License 2.0, like the rest of this tree.
// A web app in the Programs menu is a real shortcut in the user's own Start menu, folder "Web apps", the way an Android
// app is (AndroidShortcuts, 2651A): the menu, its categories, pins, search and Windows' own search find it. It starts
// "Roda.exe /web-app <address>", which opens the address in a window of its own on Roda's one web engine and needs no
// running Roda. The address is read back from the shortcut's arguments, so nothing else is kept.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    public static class WebAppShortcuts
    {
        public const string FolderName = "Web apps";
        public const string StartArgument = "/web-app";

        public static string Folder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), FolderName);

        /// <summary>The Windows app ID of the app's window and shortcut, so a pin and its running window are one button.</summary>
        public static string AppId(string address) => "Roda.Web." + (Uri.TryCreate(address, UriKind.Absolute, out Uri u) ? u.Host : "app");

        /// <summary>/web-app "address" "name"; SetInBrowser adds " browser".</summary>
        public static string ArgumentsFor(string address, string name) =>
            StartArgument + " \"" + address + "\" \"" + name.Replace("\"", "") + "\"";

        private const string BrowserWord = " browser";

        /// <summary>3681C: the app opens in the browser's app window instead of Roda's own.</summary>
        public static bool IsInBrowser(string lnk) => ShellLink.ReadArguments(lnk).EndsWith(BrowserWord, StringComparison.Ordinal);

        public static void SetInBrowser(string lnk, bool inBrowser)
        {
            string plain = ShellLink.ReadArguments(lnk);
            if (plain.EndsWith(BrowserWord, StringComparison.Ordinal)) plain = plain.Substring(0, plain.Length - BrowserWord.Length);
            ShellLink.WriteArguments(lnk, inBrowser ? plain + BrowserWord : plain);
        }

        /// <summary>The address a shortcut of ours opens, from its arguments; null when it is not one of ours.</summary>
        public static string AddressFromArguments(string arguments)
        {
            if (arguments == null) return null;
            string[] parts = arguments.Split('"');   // /web-app "address" "name"
            if (parts.Length < 2 || !parts[0].Trim().Equals(StartArgument, StringComparison.OrdinalIgnoreCase)) return null;
            return Uri.TryCreate(parts[1], UriKind.Absolute, out Uri u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps) ? parts[1] : null;
        }

        /// <summary>Makes or replaces the app's shortcut. Returns its path.</summary>
        /// <param name="program">Roda.exe, which the shortcut starts.</param>
        /// <param name="folder">The Start menu folder; null = the user's own (tests give a folder of their own).</param>
        public static string Write(string name, string address, string program, string iconPath, string folder = null)
        {
            folder ??= Folder;
            Directory.CreateDirectory(folder);
            string host = new Uri(address).Host;
            string path = Path.Combine(folder, AndroidShortcuts.FileNameFor(name, host));
            if (File.Exists(path) && AddressOf(path) != address) path = Path.Combine(folder, AndroidShortcuts.FileNameFor(name + " (" + host + ")", host));
            string before = Find(address, folder);   // one entry per address: the name typed now replaces the old one
            if (before != null && !before.Equals(path, StringComparison.OrdinalIgnoreCase)) File.Delete(before);
            ShellLink.Save(path, program, ArgumentsFor(address, name), Path.GetDirectoryName(program), iconPath, name, AppId(address));
            return path;
        }

        public static string Find(string address, string folder = null)
        {
            folder ??= Folder;
            return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.lnk").FirstOrDefault(f => AddressOf(f) == address) : null;
        }

        private static string AddressOf(string lnk)
        {
            try { return AddressFromArguments(ShellLink.ReadArguments(lnk)); }
            catch (Exception e) when (e is IOException || e is System.Runtime.InteropServices.COMException) { return null; }
        }

        /// <summary>The Roda folder moved: every web app's shortcut points into the new place (2772A). Returns how many changed.</summary>
        public static int Rebase(string from, string to, string folder = null)
        {
            folder ??= Folder;
            return Directory.Exists(folder) ? Directory.GetFiles(folder, "*.lnk").Count(f => ShellLink.Rebase(f, from, to)) : 0;
        }

        /// <summary>A web app made from an address: the site's icon, then the shortcut. Returns the shortcut.</summary>
        /// <param name="name">Null: the site's own name.</param>
        public static async Task<string> AddAsync(string name, string address)
        {
            (string siteName, string icon) = await ReadSiteAsync(address, Roda.Places.RodaFolder.InLocalData("web-app-icons"));
            return Write(name ?? siteName, address, Environment.ProcessPath, icon);
        }

        /// <summary>The site's name, and its own icon as a .ico in <paramref name="folder"/>: the PNG or icon its page names
        /// (an apple-touch-icon first), else its /favicon.ico. The icon is null when the site has none. An address that is
        /// not https is not read: its name is its host. All within 8 seconds.</summary>
        private static async Task<(string Name, string Icon)> ReadSiteAsync(string address, string folder)
        {
            var u = new Uri(address);
            if (u.Scheme != Uri.UriSchemeHttps) return (NameFrom(null, u), null);
            using var http = new HttpClient { Timeout = Timeout.InfiniteTimeSpan };
            using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(8));
            string html = null;
            try { html = await http.GetStringAsync(u, limit.Token); }
            catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException) { }
            string name = NameFrom(html, u);
            foreach (Uri link in IconLinks(html, u))
            {
                byte[] ico;
                try { ico = IconFrom(await http.GetByteArrayAsync(link, limit.Token)); }
                catch (Exception e) when (e is HttpRequestException || e is OperationCanceledException) { continue; }
                if (ico == null) continue;
                Directory.CreateDirectory(folder);
                string path = Path.Combine(folder, u.Host + ".ico");
                File.WriteAllBytes(path, ico);
                return (name, path);
            }
            return (name, null);
        }

        /// <summary>What a site calls itself: the name it gives for an app, else the first part of its page's title, else its
        /// host. Pure.</summary>
        public static string NameFrom(string html, Uri page)
        {
            string Clean(string s) => string.Join(" ", System.Net.WebUtility.HtmlDecode(s).Split((char[])null, StringSplitOptions.RemoveEmptyEntries));
            foreach (string key in new[] { "application-name", "apple-mobile-web-app-title", "og:site_name" })
                foreach (Match tag in Regex.Matches(html ?? "", @"<meta\b[^>]*>", RegexOptions.IgnoreCase))
                {
                    if (!Regex.IsMatch(tag.Value, @"\b(name|property)\s*=\s*[""']" + key + @"[""']", RegexOptions.IgnoreCase)) continue;
                    string given = Clean(Regex.Match(tag.Value, @"\bcontent\s*=\s*([""'])(.*?)\1", RegexOptions.IgnoreCase | RegexOptions.Singleline).Groups[2].Value);
                    if (given.Length > 0) return given;
                }
            string title = Clean(Regex.Match(html ?? "", @"<title\b[^>]*>(.*?)</title>", RegexOptions.IgnoreCase | RegexOptions.Singleline).Groups[1].Value);
            string first = Regex.Split(title, @" [|\-–—·] ")[0].Trim();
            if (first.Length > 0) return first;
            return page.Host.StartsWith("www.", StringComparison.OrdinalIgnoreCase) ? page.Host.Substring(4) : page.Host;
        }

        /// <summary>The icons to try, best first: the page's apple-touch-icon, its other PNG or icon links (an SVG cannot
        /// be an .ico), then /favicon.ico. Only https. Pure.</summary>
        public static List<Uri> IconLinks(string html, Uri page)
        {
            var touch = new List<Uri>();
            var plain = new List<Uri>();
            foreach (Match tag in Regex.Matches(html ?? "", @"<link\b[^>]*>", RegexOptions.IgnoreCase))
            {
                Match rel = Regex.Match(tag.Value, @"\brel\s*=\s*[""']([^""']*)[""']", RegexOptions.IgnoreCase);
                Match href = Regex.Match(tag.Value, @"\bhref\s*=\s*[""']([^""']*)[""']", RegexOptions.IgnoreCase);
                if (!rel.Success || !href.Success || !Uri.TryCreate(page, href.Groups[1].Value, out Uri link) || link.Scheme != Uri.UriSchemeHttps) continue;
                string kind = rel.Groups[1].Value.ToLowerInvariant();
                if (kind.Contains("apple-touch-icon")) touch.Add(link);
                else if (kind.Contains("icon") && !link.AbsolutePath.EndsWith(".svg", StringComparison.OrdinalIgnoreCase)) plain.Add(link);
            }
            var all = touch.Concat(plain).ToList();
            var fallback = new Uri(page, "/favicon.ico");
            if (!all.Contains(fallback)) all.Add(fallback);
            return all;
        }

        /// <summary>An .ico from what a site served: an icon as it is, a PNG wrapped in one; anything else, or more than
        /// 256 KB, gives null. Pure.</summary>
        public static byte[] IconFrom(byte[] bytes)
        {
            if (bytes == null || bytes.Length < 24 || bytes.Length > 256 * 1024) return null;
            if (bytes[0] == 0 && bytes[1] == 0 && bytes[2] == 1 && bytes[3] == 0) return bytes;
            if (bytes[0] == 0x89 && bytes[1] == 0x50 && bytes[2] == 0x4E && bytes[3] == 0x47) return AndroidShortcuts.IcoFromPng(bytes);
            return null;
        }
    }
}
