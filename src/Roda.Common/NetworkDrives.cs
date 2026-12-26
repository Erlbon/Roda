// Roda addition (26 Dec 2026, 4319C). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;

namespace Roda.Common
{
    /// <summary>The network drives Windows remembers for this user. One it could not connect at sign-in has no drive letter until it is
    /// connected again. Windows' own list is read; Roda keeps none.</summary>
    internal static class NetworkDrives
    {
        private const string Remembered = "Network";   // in HKEY_CURRENT_USER, a key for each letter
        private const int Disk = 1, UpdateProfile = 1, Interactive = 8;

        public static string[] Letters()
        {
            using RegistryKey list = Registry.CurrentUser.OpenSubKey(Remembered);
            return list?.GetSubKeyNames() ?? Array.Empty<string>();
        }

        /// <summary>The mounted drives and the remembered ones, each letter once.</summary>
        public static string[] WithRemembered(IEnumerable<string> mounted, IEnumerable<string> letters) =>
            mounted.Concat(letters.Where(l => l.Length == 1 && char.IsAsciiLetter(l[0])).Select(l => l.ToUpperInvariant() + @":\"))
                .Distinct().OrderBy(root => root, StringComparer.Ordinal).ToArray();

        /// <summary>\\server\Films for "M:"; Windows answers from its own lists, not from the server. Null when it knows of none.</summary>
        public static string Share(string letter)
        {
            var path = new StringBuilder(1024);
            int length = path.Capacity;
            if (WNetGetConnection(letter, path, ref length) == 0) return path.ToString();
            using RegistryKey drive = Open(letter);
            return drive?.GetValue("RemotePath") as string;
        }

        /// <summary>Connects a remembered drive again, as Microsoft's own script for this does: to the same place, still remembered. Can take
        /// many seconds. Returns Windows' error, 0 when it is connected. <paramref name="ask"/>: Windows may ask for a name and password.</summary>
        public static int Connect(string letter, bool ask)
        {
            using RegistryKey drive = Open(letter);
            var place = new NetResource { Type = Disk, Local = letter, Remote = drive?.GetValue("RemotePath") as string, Provider = drive?.GetValue("ProviderName") as string };
            return WNetAddConnection2(ref place, null, drive?.GetValue("UserName") as string, UpdateProfile | (ask ? Interactive : 0));
        }

        private static RegistryKey Open(string letter) => Registry.CurrentUser.OpenSubKey(Remembered + @"\" + letter[0]);

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct NetResource
        {
            public int Scope, Type, DisplayType, Usage;
            public string Local, Remote, Comment, Provider;
        }

        [DllImport("mpr.dll", CharSet = CharSet.Unicode)]
        private static extern int WNetGetConnection(string local, StringBuilder remote, ref int length);
        [DllImport("mpr.dll", CharSet = CharSet.Unicode, EntryPoint = "WNetAddConnection2W")]
        private static extern int WNetAddConnection2(ref NetResource place, string password, string user, int flags);
    }
}
