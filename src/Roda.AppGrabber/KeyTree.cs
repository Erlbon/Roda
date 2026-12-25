// Roda addition (new file, 25 Dec 2026, card 4278A). Licensed under the Apache License 2.0. Desktop build only.
// A registry key with everything in it, read so that it can be put back as it was: each value's type and bytes as Windows
// keeps them (RegistryKey turns some types into others and drops the ones it does not know), and the rights a key was given
// of its own. A key that is a link to another key is refused, and never followed: deleting through one empties the other.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.AccessControl;
using System.Security.Principal;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;

namespace Roda.AppGrabber
{
    public sealed record KeyValue(string Name, int Type, byte[] Data);

    /// <param name="Access">The rights the key was given of its own, or null when it has only those of the key above it.</param>
    public sealed record KeyTree(List<KeyValue> Values, Dictionary<string, KeyTree> Keys, string Access)
    {
        private const int Read64 = 0x20019 | 0x100;   // KEY_READ | KEY_WOW64_64KEY
        private const int Delete64 = 0x10000;         // DELETE
        private const int TheLinkItself = 8;          // REG_OPTION_OPEN_LINK
        private const int LinkType = 6;               // REG_LINK

        /// <summary>The key at "HKCU\..." or "HKLM\...", or null when it is not there. UnauthorizedAccessException when this
        /// account may not read or delete all of it, IOException when it is a link or cannot be read whole.</summary>
        public static KeyTree Read(string path)
        {
            using RegistryKey key = Open(path, Read64 | Delete64);
            return key == null ? null : Read(key);
        }

        private static KeyTree Read(RegistryKey key)
        {
            var values = new List<KeyValue>();
            foreach (string name in key.GetValueNames())
            {
                int size = 0;
                Check(RegQueryValueExW(key.Handle, name, IntPtr.Zero, out int type, null, ref size));
                byte[] data = new byte[size];
                Check(RegQueryValueExW(key.Handle, name, IntPtr.Zero, out type, data, ref size));
                if (type == LinkType) throw new IOException("a link to another key");
                values.Add(new KeyValue(name, type, data));
            }
            var keys = new Dictionary<string, KeyTree>();
            foreach (string name in key.GetSubKeyNames())
            {
                using RegistryKey below = Open(key, name, Read64 | Delete64) ?? throw new IOException("a key that cannot be opened");
                keys.Add(name, Read(below));
            }
            RegistrySecurity security = key.GetAccessControl(AccessControlSections.Access);
            bool own = security.AreAccessRulesProtected || security.GetAccessRules(true, false, typeof(SecurityIdentifier)).Count > 0;
            return new KeyTree(values, keys, own ? security.GetSecurityDescriptorSddlForm(AccessControlSections.Access) : null);
        }

        /// <summary>True when all that is in this one is in <paramref name="other"/> too, the same.</summary>
        public bool FitsIn(KeyTree other) =>
            Values.All(v => other.Values.Any(o => o.Name == v.Name && o.Type == v.Type && o.Data.AsSpan().SequenceEqual(v.Data)))
            && Keys.All(k => other.Keys.TryGetValue(k.Key, out KeyTree o) && k.Value.FitsIn(o));

        public bool IsSameAs(KeyTree other) => FitsIn(other) && other.FitsIn(this);

        /// <summary>Puts the key at <paramref name="path"/>: what is missing there is made, and what is there is not touched.</summary>
        public void Write(string path)
        {
            using (Open(path, Read64)) { }   // refuses a link on the way
            var (root, below) = Split(path);
            using (root) Write(root, below);
        }

        private void Write(RegistryKey parent, string name)
        {
            using (RegistryKey key = parent.CreateSubKey(name, writable: true))
            {
                HashSet<string> there = key.GetValueNames().ToHashSet();
                foreach (KeyValue v in Values.Where(v => !there.Contains(v.Name)))
                {
                    // Windows takes two bytes more of a text that has no end, when those after it in memory are zero
                    byte[] data = v.Data.Append((byte)0xFF).Append((byte)0xFF).ToArray();
                    Check(RegSetValueExW(key.Handle, v.Name, 0, v.Type, data, v.Data.Length));
                }
                foreach (var (below, tree) in Keys) tree.Write(key, below);
            }
            if (Access == null) return;
            var security = new RegistrySecurity();
            security.SetSecurityDescriptorSddlForm(Access, AccessControlSections.Access);
            using RegistryKey own = parent.OpenSubKey(name, RegistryKeyPermissionCheck.ReadWriteSubTree, RegistryRights.ChangePermissions);
            own.SetAccessControl(security);
        }

        /// <summary>Deletes the key and all in it. Only after <see cref="Read(string)"/> has found no link in it.</summary>
        public static void Delete(string path)
        {
            int at = path.LastIndexOf('\\');
            using RegistryKey parent = Open(path.Substring(0, at), Read64) ?? throw new IOException("the key above it is gone");
            parent.DeleteSubKeyTree(path.Substring(at + 1));
        }

        /// <summary>The names of the keys in a key; none when it is a link or this account may not read it.</summary>
        internal static IReadOnlyList<string> Below(string path)
        {
            try
            {
                using RegistryKey key = Open(path, Read64);
                return key?.GetSubKeyNames() ?? Array.Empty<string>();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return Array.Empty<string>();
            }
        }

        /// <summary>The texts in those of the named values the key has ("" is the key's default value).</summary>
        internal static IEnumerable<string> Texts(string path, IEnumerable<string> names)
        {
            try
            {
                using RegistryKey key = Open(path, Read64);
                return key == null ? Array.Empty<string>() : names.Select(n => key.GetValue(n) as string).Where(t => !string.IsNullOrWhiteSpace(t)).ToList();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return Array.Empty<string>();
            }
        }

        private static (RegistryKey Root, string Below) Split(string path)
        {
            RegistryHive hive = path.StartsWith(@"HKCU\", StringComparison.Ordinal) ? RegistryHive.CurrentUser
                : path.StartsWith(@"HKLM\", StringComparison.Ordinal) ? RegistryHive.LocalMachine
                : throw new ArgumentException(path);
            return (RegistryKey.OpenBaseKey(hive, RegistryView.Registry64), path.Substring(5));
        }

        // one name at a time: Windows follows a link in the middle of a path whatever it is asked for. The first is Software,
        // which is none; RegistryKey asks for the right to write when it gives the handle of a hive itself, HKLM's too.
        private static RegistryKey Open(string path, int rights)
        {
            var (hive, below) = Split(path);
            string[] names = below.Split('\\');
            RegistryKey key;
            // the handle may only read, which is enough to delete a key in it; a RegistryKey that was opened for reading refuses that itself
            using (hive) key = hive.OpenSubKey(names[0]) is RegistryKey first ? RegistryKey.FromHandle(first.Handle, RegistryView.Registry64) : null;
            for (int i = 1; key != null && i < names.Length; i++)
            {
                RegistryKey next;
                using (key) next = Open(key, names[i], i == names.Length - 1 ? rights : Read64);
                if (next == null) return null;
                key = next;
            }
            return key;
        }

        private static RegistryKey Open(RegistryKey parent, string name, int rights)
        {
            int error = RegOpenKeyExW(parent.Handle, name, TheLinkItself, rights, out SafeRegistryHandle handle);
            if (error == 2) return null;   // ERROR_FILE_NOT_FOUND
            Check(error);
            int size = 0;
            if (RegQueryValueExW(handle, "SymbolicLinkValue", IntPtr.Zero, out int type, null, ref size) == 0 && type == LinkType)
            {
                handle.Dispose();
                throw new IOException("a link to another key");
            }
            return RegistryKey.FromHandle(handle, RegistryView.Registry64);
        }

        private static void Check(int error)
        {
            if (error == 5) throw new UnauthorizedAccessException();   // ERROR_ACCESS_DENIED
            if (error != 0) throw new IOException(new Win32Exception(error).Message);
        }

        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] private static extern int RegOpenKeyExW(SafeRegistryHandle key, string name, int options, int rights, out SafeRegistryHandle opened);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] private static extern int RegQueryValueExW(SafeRegistryHandle key, string name, IntPtr reserved, out int type, byte[] data, ref int size);
        [DllImport("advapi32.dll", CharSet = CharSet.Unicode)] private static extern int RegSetValueExW(SafeRegistryHandle key, string name, int reserved, int type, byte[] data, int size);
    }
}
#endif
