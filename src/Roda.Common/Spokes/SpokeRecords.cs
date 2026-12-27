// Roda addition (11 Dec 2026, Spoke Manager second slice: 2625B 2673A 2674A). Licensed under the Apache License 2.0, like
// the rest of this tree. Where a Spoke is on this PC, and what Roda's uninstaller may take away.
//
// 2625B, 2673A: one copy of each Spoke per PC, in its own folder, with a record
// in the registry: HKCU\Software\Spokes\<Name>, values Folder, Version and PutBy ("Roda" when the Spoke Manager put it
// there; a Spoke's own setup writes its own value). The records sit under the family's name, not under Roda's own key,
// which is deleted with Roda. Roda finds a Spoke by its record first, then by its folder, so a Spoke installed by its own
// setup counts as installed; Roda offers no update for it and does not remove it (its own setup does).
// 2771B (12 Dec 2026): the folder is the Roda folder's Spokes\<Name>. Roda still looks in the old place,
// %LOCALAPPDATA%\Programs\Spoke-<Name>, after the new one; a Spoke Roda put there moves at its next update.
//
// 2674A: Roda's uninstaller asks once about everything the manager added outside Roda's folder. NSIS reads JSON badly,
// so the manager keeps a plain list beside parts-installed.json, %LOCALAPPDATA%\Roda\parts-outside.txt (UTF-16LE, no
// BOM, CRLF), written each time a part is added, updated or removed:
//   name=Roda's QEMU            starts an item: the name the uninstaller's question shows
//   folder=C:\Roda\QEMU         the program folder taken away on a yes
//   record=Vigil                only for a Spoke the manager put there: HKCU\Software\Spokes\Vigil is deleted too
// A Spoke put there by its own setup is never listed, and nothing in Roda's own folder is (it goes with Roda).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using Microsoft.Win32;

namespace Roda.Common.Spokes
{
    /// <summary>One Spoke's registry record (2673A).</summary>
    public sealed class SpokeRecord
    {
        public string Folder { get; init; }
        public string Version { get; init; }
        /// <summary>"Roda" when the Spoke Manager put it there; anything else (its own setup) otherwise.</summary>
        public string PutBy { get; init; }

        public bool ByRoda => string.Equals(PutBy, SpokeRecords.PutByRoda, StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>The registry records of the Spokes, behind an interface so the rules are tested without the registry.</summary>
    public interface ISpokeRegistry
    {
        /// <summary>The record of HKCU\Software\Spokes\&lt;name&gt;; null when there is none.</summary>
        SpokeRecord Read(string name);
        void Write(string name, SpokeRecord record);
        void Delete(string name);
    }

    /// <summary>The real records: HKCU\Software\Spokes\&lt;Name&gt;.</summary>
    public sealed class WindowsSpokeRegistry : ISpokeRegistry
    {
        public SpokeRecord Read(string name)
        {
            if (!SpokeRecords.NameOk(name)) return null;
            try
            {
                using var key = Registry.CurrentUser.OpenSubKey(SpokeRecords.KeyPath + "\\" + name);
                if (key == null) return null;
                return new SpokeRecord
                {
                    Folder = key.GetValue("Folder") as string,
                    Version = key.GetValue("Version") as string,
                    PutBy = key.GetValue("PutBy") as string,
                };
            }
            catch (Exception e) when (e is System.Security.SecurityException || e is UnauthorizedAccessException || e is IOException)
            {
                return null;
            }
        }

        public void Write(string name, SpokeRecord record)
        {
            if (!SpokeRecords.NameOk(name) || record == null) return;
            using var key = Registry.CurrentUser.CreateSubKey(SpokeRecords.KeyPath + "\\" + name);
            key.SetValue("Folder", record.Folder ?? "");
            key.SetValue("Version", record.Version ?? "");
            key.SetValue("PutBy", record.PutBy ?? "");
        }

        public void Delete(string name)
        {
            if (!SpokeRecords.NameOk(name)) return;
            Registry.CurrentUser.DeleteSubKeyTree(SpokeRecords.KeyPath + "\\" + name, throwOnMissingSubKey: false);
        }
    }

    /// <summary>Where a part is on this PC, as Roda found it.</summary>
    public sealed class PartPlace
    {
        /// <summary>The folder it is in (or would go in); null when its folder token is not one Roda can use.</summary>
        public string Folder { get; init; }
        /// <summary>Its check file is in <see cref="Folder"/>.</summary>
        public bool There { get; init; }
        /// <summary>A Spoke installed by its own setup (2625B): no update, no Remove, never on the uninstaller's list.</summary>
        public bool OwnSetup { get; init; }
        /// <summary>The version its own setup recorded; null otherwise.</summary>
        public string OwnVersion { get; init; }
        /// <summary>For a Spoke that runs from the starting copy beside Roda.exe, that copy's version; null otherwise.
        /// <see cref="Folder"/> is then Roda's own, so nothing may replace or remove it.</summary>
        public Version Carried { get; init; }
    }

    public static class SpokeRecords
    {
        public const string KeyPath = @"Software\Spokes";
        public const string PutByRoda = "Roda";

        /// <summary>The uninstaller's list (2674A), beside parts-installed.json.</summary>
        public const string OutsideFileName = "parts-outside.txt";

        internal static bool NameOk(string name) =>
            !string.IsNullOrWhiteSpace(name) && name.IndexOfAny(new[] { '\\', '/', ':', '*', '?', '"', '<', '>', '|' }) < 0 && name != "." && name != "..";

        /// <summary>The record name of a Spoke: the &lt;Name&gt; of its programs:Spoke-&lt;Name&gt; folder. Null for any other
        /// part (QEMU, the wallpapers), which has no record.</summary>
        public static string NameOf(PartEntry e)
        {
            if (e == null || e.Kind != PartKind.Spoke || e.Folder == null) return null;
            const string prefix = "programs:Spoke-";
            if (!e.Folder.StartsWith(prefix, StringComparison.Ordinal)) return null;
            string name = e.Folder.Substring(prefix.Length);
            return NameOk(name) ? name : null;
        }

        /// <summary>
        /// 2625B: finds a part. A Spoke is looked for in the folder its record names first, then in its own folder; its
        /// record says whether Roda or its own setup put it there. A part that Roda installs with its own setup (Dossier) can also
        /// be where the person ran that setup themself (<paramref name="setupFolder"/>). Other parts are in their folder or not at all.
        /// </summary>
        public static PartPlace Locate(PartEntry e, string ownFolder, ISpokeRegistry registry, string oldFolder = null,
            string setupFolder = null)
        {
            if (e == null) return new PartPlace();
            string name = NameOf(e);
            SpokeRecord record = name != null ? registry?.Read(name) : null;
            bool ownSetup = record != null && !record.ByRoda;
            if (record != null && !string.IsNullOrWhiteSpace(record.Folder) && Path.IsPathFullyQualified(record.Folder)
                && PartFiles.IsThere(record.Folder, e.Check))
                return new PartPlace { Folder = record.Folder, There = true, OwnSetup = ownSetup, OwnVersion = ownSetup ? record.Version : null };
            bool there = PartFiles.IsThere(ownFolder, e.Check);
            if (!there && !string.IsNullOrEmpty(oldFolder) && PartFiles.IsThere(oldFolder, e.Check))
                return new PartPlace { Folder = oldFolder, There = true, OwnSetup = ownSetup, OwnVersion = ownSetup ? record.Version : null };
            if (!there && setupFolder != null) return new PartPlace { Folder = setupFolder, There = true, OwnSetup = true };
            return new PartPlace { Folder = ownFolder, There = there, OwnSetup = there && ownSetup, OwnVersion = there && ownSetup ? record.Version : null };
        }

        /// <summary>
        /// Roda's setup carries a starting copy of some Spokes beside Roda.exe (22 Dec 2026: none is built in). That copy
        /// is used until a newer one is in the Spoke's own folder, and again when an update of Roda carries a newer one.
        /// </summary>
        public static PartPlace OrCarried(PartEntry e, PartPlace own, string rodaFolder, Func<string, Version> versionOf)
        {
            if (NameOf(e) == null || own.OwnSetup || !PartFiles.IsThere(rodaFolder, e.Check)) return own;
            Version carried = versionOf(Path.Combine(rodaFolder, e.Check));
            if (own.There && !(carried > versionOf(Path.Combine(own.Folder, e.Check)))) return own;
            return new PartPlace { Folder = rodaFolder, There = true, Carried = carried };
        }

        /// <summary>Whether a Spoke's small file, which runs on the shared .NET, is the one to fetch. A Spoke that Roda carries a
        /// starting copy of never brings .NET along by itself: for its updates alone that is more than its full file.</summary>
        public static bool MayShare(PartEntry e, bool dotNetIsThere, string rodaFolder) => dotNetIsThere || !PartFiles.IsThere(rodaFolder, e.Check);

        /// <summary>What the manager records after Add or Update of a Spoke (2673A).</summary>
        public static SpokeRecord ByManager(string folder, string version) => new SpokeRecord { Folder = folder, Version = version ?? "", PutBy = PutByRoda };

        /// <summary>One item of the uninstaller's question (2674A).</summary>
        public sealed class OutsideItem
        {
            public string Name { get; init; }
            public string Folder { get; init; }
            /// <summary>The Spoke's record name, deleted with it; null for a part with no record.</summary>
            public string Record { get; init; }
        }

        /// <summary>
        /// 2674A: what the manager added outside Roda's folder: every part in its record whose folder is not inside Roda's
        /// own, except a Spoke whose registry record says its own setup put it there.
        /// </summary>
        public static List<OutsideItem> Outside(IReadOnlyDictionary<string, InstalledPart> records, IEnumerable<PartEntry> parts,
            Func<PartEntry, string> folderOf, string rodaFolder, ISpokeRegistry registry)
        {
            var list = new List<OutsideItem>();
            if (records == null) return list;
            var byId = (parts ?? Enumerable.Empty<PartEntry>()).Where(p => p != null).GroupBy(p => p.Id).ToDictionary(g => g.Key, g => g.First());
            foreach (var pair in records.OrderBy(p => p.Key, StringComparer.Ordinal))
            {
                byId.TryGetValue(pair.Key, out var entry);
                string folder = !string.IsNullOrWhiteSpace(pair.Value?.Folder) ? pair.Value.Folder : (entry != null ? folderOf?.Invoke(entry) : null);
                if (string.IsNullOrWhiteSpace(folder) || !Path.IsPathFullyQualified(folder)) continue;
                if (IsInside(folder, rodaFolder)) continue;
                string record = null;
                string name = entry != null ? NameOf(entry) : null;
                if (name != null)
                {
                    var r = registry?.Read(name);
                    if (r != null && !r.ByRoda) continue;   // its own setup took it over: never listed
                    record = name;
                }
                string shown = pair.Value?.Name ?? entry?.Name ?? pair.Key;
                list.Add(new OutsideItem { Name = OneLine(shown), Folder = OneLine(folder), Record = record });
            }
            return list;
        }

        /// <summary>The uninstaller's list file's text (2674A); empty when nothing is listed.</summary>
        public static string Format(IEnumerable<OutsideItem> items)
        {
            var sb = new StringBuilder();
            foreach (var i in items ?? Enumerable.Empty<OutsideItem>())
            {
                sb.Append("name=").Append(i.Name).Append("\r\n");
                sb.Append("folder=").Append(i.Folder).Append("\r\n");
                if (i.Record != null) sb.Append("record=").Append(i.Record).Append("\r\n");
            }
            return sb.ToString();
        }

        private static bool IsInside(string folder, string root)
        {
            if (string.IsNullOrWhiteSpace(root)) return false;
            string f = Path.GetFullPath(folder).TrimEnd('\\') + "\\";
            string r = Path.GetFullPath(root).TrimEnd('\\') + "\\";
            return f.StartsWith(r, StringComparison.OrdinalIgnoreCase);
        }

        private static string OneLine(string s) => (s ?? "").Replace("\r", " ").Replace("\n", " ").Trim();
    }
}
