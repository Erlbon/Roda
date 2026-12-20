// Roda addition (21 Dec 2026, 3910C, 3911A). Licensed under the Apache License 2.0, like the rest of this tree.
// A web app in the Programs menu is a real shortcut in the user's own Start menu, folder "Web apps", the way an Android
// app is (AndroidShortcuts, 2651A): the menu, its categories, pins, search and Windows' own search find it. It starts
// "Roda.exe /web-app <address>", which opens the address in a window of its own on Roda's one web engine and needs no
// running Roda. The address is read back from the shortcut's arguments, so nothing else is kept.
using System;
using System.IO;
using System.Linq;
using System.Net.Http;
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

        /// <summary>/web-app "address" "name" [browser] [reload=minutes]: "browser" opens the app in the browser's app window
        /// (3681C's "Open in: my browser"), "reload" is 2282B's reload timer, for Roda's own window only.</summary>
        public static string ArgumentsFor(string address, string name, bool inBrowser, int reloadMinutes) =>
            StartArgument + " \"" + address + "\" \"" + name.Replace("\"", "") + "\""
            + (inBrowser ? " browser" : reloadMinutes > 0 ? " reload=" + reloadMinutes : "");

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
        public static string Write(string name, string address, bool inBrowser, int reloadMinutes, string program, string iconPath, string folder = null)
        {
            folder ??= Folder;
            Directory.CreateDirectory(folder);
            string host = new Uri(address).Host;
            string path = Find(address, folder) ?? Path.Combine(folder, AndroidShortcuts.FileNameFor(name, host));
            if (File.Exists(path) && AddressOf(path) != address) path = Path.Combine(folder, AndroidShortcuts.FileNameFor(name + " (" + host + ")", host));
            ShellLink.Save(path, program, ArgumentsFor(address, name, inBrowser, reloadMinutes), Path.GetDirectoryName(program), iconPath, name, AppId(address));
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

        /// <summary>The site's own icon, as a .ico in <paramref name="folder"/>: the address's /favicon.ico when it is an icon
        /// or a PNG. Null when the site has none, or the address is not https.</summary>
        public static async Task<string> SaveIconAsync(string address, string folder)
        {
            if (!Uri.TryCreate(address, UriKind.Absolute, out Uri u) || u.Scheme != Uri.UriSchemeHttps) return null;
            byte[] bytes;
            try
            {
                using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(8) };
                bytes = await http.GetByteArrayAsync(new Uri(u, "/favicon.ico"));
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException) { return null; }
            byte[] ico = IconFrom(bytes);
            if (ico == null) return null;
            Directory.CreateDirectory(folder);
            string path = Path.Combine(folder, u.Host + ".ico");
            File.WriteAllBytes(path, ico);
            return path;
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
