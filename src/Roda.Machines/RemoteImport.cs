// Roda addition (7 Dec 2026, 1934B). Licensed under the Apache License 2.0, like the rest of this tree.
// What "Add a remote computer..." offers to tick: the computers Remote Desktop Connection remembers, .rdp files in
// Documents and hosts in .ssh\config. Names, addresses and user names only; never a password or a key.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;

namespace Roda.Machines
{
    public sealed class FoundComputer
    {
        public RemoteComputer Computer { get; set; }

        /// <summary>Where it was found, as shown beside it.</summary>
        public string Source { get; set; }
    }

    public static class RemoteImport
    {
        public static List<FoundComputer> FindAll()
        {
            var found = new List<FoundComputer>();
            found.AddRange(FromRemoteDesktopConnection().Select(c => new FoundComputer { Computer = c, Source = "Remote Desktop Connection" }));
            found.AddRange(FromRdpFiles().Select(c => new FoundComputer { Computer = c, Source = Path.GetFileName(c.RdpFile) }));
            found.AddRange(FromSshConfig().Select(c => new FoundComputer { Computer = c, Source = @".ssh\config" }));
            var distinct = RemoteParse.Distinct(found.Select(f => f.Computer));
            return found.Where(f => distinct.Contains(f.Computer)).ToList();
        }

        /// <summary>HKCU\Software\Microsoft\Terminal Server Client: the MRU list and the Servers keys (with the
        /// UsernameHint Windows keeps beside them).</summary>
        public static List<RemoteComputer> FromRemoteDesktopConnection()
        {
            var list = new List<RemoteComputer>();
            try
            {
                using var root = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Terminal Server Client");
                if (root == null) return list;
                var hints = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                using (var servers = root.OpenSubKey("Servers"))
                {
                    if (servers != null)
                    {
                        foreach (var host in servers.GetSubKeyNames())
                        {
                            using var key = servers.OpenSubKey(host);
                            hints[host] = key?.GetValue("UsernameHint") as string;
                        }
                    }
                }
                using (var mru = root.OpenSubKey("Default"))
                {
                    if (mru != null)
                    {
                        foreach (var valueName in mru.GetValueNames().Where(n => n.StartsWith("MRU", StringComparison.OrdinalIgnoreCase)).OrderBy(n => n))
                        {
                            if (mru.GetValue(valueName) is string host && !string.IsNullOrWhiteSpace(host))
                            {
                                hints.TryGetValue(host, out var user);
                                list.Add(new RemoteComputer { Protocol = "rdp", Name = host, Address = host, User = string.IsNullOrWhiteSpace(user) ? null : WithoutOwnDomain(user) });
                            }
                        }
                    }
                }
                foreach (var pair in hints.Where(h => !list.Any(c => string.Equals(c.Address, h.Key, StringComparison.OrdinalIgnoreCase))))
                {
                    list.Add(new RemoteComputer { Protocol = "rdp", Name = pair.Key, Address = pair.Key, User = string.IsNullOrWhiteSpace(pair.Value) ? null : WithoutOwnDomain(pair.Value) });
                }
            }
            catch
            {
            }
            return list;
        }

        /// <summary>Windows' Remote Desktop Connection remembers the user as "DOMAIN\name" with this PC's own domain or name in
        /// front (16 Dec 2026, the owner: "KNOWIT is the domain"), which made a second entry for the same login. That prefix goes;
        /// another domain's prefix is part of the login and stays.</summary>
        public static string WithoutOwnDomain(string user)
        {
            int slash = user.IndexOf('\\');
            if (slash <= 0) return user;
            string prefix = user.Substring(0, slash);
            return prefix.Equals(Environment.UserDomainName, StringComparison.OrdinalIgnoreCase) || prefix.Equals(Environment.MachineName, StringComparison.OrdinalIgnoreCase)
                ? user.Substring(slash + 1)
                : user;
        }

        /// <summary>.rdp files directly in Documents (not its subfolders: a large Documents tree is not walked).</summary>
        public static List<RemoteComputer> FromRdpFiles()
        {
            var list = new List<RemoteComputer>();
            try
            {
                string documents = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                if (!Directory.Exists(documents)) return list;
                foreach (var file in Directory.EnumerateFiles(documents, "*.rdp", SearchOption.TopDirectoryOnly))
                {
                    var pc = RemoteParse.RdpFile(File.ReadAllText(file), Path.GetFileNameWithoutExtension(file));
                    if (pc == null) continue;
                    pc.RdpFile = file;
                    list.Add(pc);
                }
            }
            catch
            {
            }
            return list;
        }

        public static List<RemoteComputer> FromSshConfig()
        {
            try
            {
                string file = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".ssh", "config");
                return File.Exists(file) ? RemoteParse.SshConfig(File.ReadAllText(file)) : new List<RemoteComputer>();
            }
            catch
            {
                return new List<RemoteComputer>();
            }
        }
    }
}
