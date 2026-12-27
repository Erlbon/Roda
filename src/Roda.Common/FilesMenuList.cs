// Roda addition (new file, 18 Dec 2026, 3840A-3845A). Licensed under the Apache License 2.0, like the rest of this tree.
// The boxes of the Files menu, in order: a list of keys, saved in the settings. "recent" is the Recent box and "searches"
// the kept searches (4256A); the Windows
// folders have a key each (they follow the folder if Windows moves it); any other folder is its path. The menu bar draws
// the boxes (FilesMenu.cs); this only keeps the list. "drives" is the Drives box (4319C, 25 Dec 2026).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.Common
{
    public static class FilesMenuList
    {
        public const string Recent = "recent";
        public const string Searches = "searches";
        public const string Drives = "drives";
        /// <summary>The boxes that came later, each right after Recent. One that was taken off before 26 Dec 2026 is saved as "-" and its
        /// key: a list from before the box says nothing about it, and gets it.</summary>
        private static readonly string[] Later = { Drives, Searches };
        public static readonly string[] Standard = { Recent, Searches, Drives, "documents", "downloads", "desktop" };
        /// <summary>The Windows folders the menu offers as a click.</summary>
        public static readonly string[] Offered = { "music", "pictures", "videos", "home" };

        public static bool IsKey(string key) => Standard.Concat(Offered).Contains(key, StringComparer.OrdinalIgnoreCase);

        /// <summary>A box that lists a folder, not one with a list of its own.</summary>
        public static bool IsFolder(string key) => !new[] { Recent, Searches, Drives }.Contains(key, StringComparer.OrdinalIgnoreCase);

        /// <summary>The saved list; nothing saved is the standard boxes. A key twice, or blank, is dropped.</summary>
        public static List<string> Read(string[] saved)
        {
            if (saved == null) return Standard.ToList();
            var list = new List<string>();
            foreach (string raw in saved)
            {
                string key = (raw ?? "").Trim();
                if (key.Length == 0 || list.Contains(key, StringComparer.OrdinalIgnoreCase)) continue;
                list.Add(IsKey(key) ? key.ToLowerInvariant() : key);
            }
            foreach (string key in Later)
                if (!list.Remove("-" + key) && !list.Contains(key)) list.Insert(list.IndexOf(Recent) + 1, key);
            return list;
        }

        /// <summary>What to save: nothing when the list is the standard one, so a new Roda's changes to them reach the user.</summary>
        public static string[] ToSave(IEnumerable<string> list)
        {
            string[] keys = list.ToArray();
            if (keys.SequenceEqual(Standard, StringComparer.OrdinalIgnoreCase)) return null;
            return keys.Concat(Later.Except(keys, StringComparer.OrdinalIgnoreCase).Select(k => "-" + k)).ToArray();
        }

        public static List<string> Add(IEnumerable<string> list, string key)
        {
            var result = list.ToList();
            if (!result.Contains(key, StringComparer.OrdinalIgnoreCase)) result.Add(key);
            return result;
        }

        /// <summary>The folders the menu can add with one click.</summary>
        public static List<string> Chips(IEnumerable<string> list) => Offered.Where(k => !list.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList();

        /// <summary>The standard boxes the list lacks: taken off before 26 Dec 2026, when a box taken off left the list.</summary>
        public static List<string> Missing(IEnumerable<string> list) => Standard.Where(k => !list.Contains(k, StringComparer.OrdinalIgnoreCase)).ToList();

        /// <summary>Why a folder cannot be a box, or null. A whole drive or the Windows folder would never be walked in
        /// the time the sizes get, and holds nothing of the person's own.</summary>
        public static string Refuse(string path, string windowsFolder)
        {
            if (string.IsNullOrWhiteSpace(path) || !Path.IsPathRooted(path)) return "That is not a folder.";
            string full = Path.GetFullPath(path).TrimEnd('\\', '/');
            if (full.Length <= 2) return "A whole drive is too big for a box.";
            string windows = (windowsFolder ?? "").TrimEnd('\\', '/');
            if (windows.Length > 0 && (full.Equals(windows, StringComparison.OrdinalIgnoreCase) ||
                full.StartsWith(windows + "\\", StringComparison.OrdinalIgnoreCase)))
                return "The Windows folder holds none of your own files.";
            return null;
        }
    }
}
