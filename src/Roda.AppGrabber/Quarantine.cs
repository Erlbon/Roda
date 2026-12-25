// Roda addition (new file, 25 Dec 2026, card 4278A). Licensed under the Apache License 2.0. Desktop build only.
// The quarantine: what was ticked in the list of leftovers is put aside here, and can be put back. One folder per thing:
//   <item>\record.json   what it was, where it was, when it was taken; for a registry key all that was in it
//   <item>\Folder        for a folder: the folder itself
// A folder is renamed, in one step, never copied or deleted on the way, so it is always whole in the one place or the other, with
// its dates and rights; what is in use cannot be renamed and stays. That is why it must be on the quarantine's own drive. A key
// is deleted only after its record is on the disk and reads the same as the key. Nothing in here is deleted by itself.
//
// Delete for good (card 4318A) first renames Folder to Deleting, in one step. Windows refuses that while a file in it is open, but not
// while a program in it runs, so each file is asked for too, and the name goes back when one cannot go. So Folder is always
// whole, and Deleting is what a deletion that stopped has left. The record goes last.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using ManagedShell.Common.Logging;
using Roda.Common.Helpers;
using Roda.Places;

namespace Roda.AppGrabber
{
    /// <summary>What was put aside. Key: all that was in a registry key, null for a folder.</summary>
    public sealed record QuarantineRecord(string Program, DateTime TakenUtc, string From, KeyTree Key);

    /// <param name="Record">Null when it is damaged; what was put aside may still be in the folder.</param>
    /// <param name="StillThere">The key is at its old place too: Roda was stopped before it was deleted, or it has come back.</param>
    /// <param name="PartGone">Its deletion was begun and did not finish, so it cannot be put back.</param>
    public sealed record QuarantineItem(string Folder, QuarantineRecord Record, bool StillThere = false, bool PartGone = false);

    public sealed class Quarantine
    {
        private const string NotHere = "It is not in the quarantine any more.", BehindLink = "It lies behind a link to another folder, so nothing was done.";

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { MaxDepth = 2000 };   // a key can be 512 deep

        private readonly string _folder;

        public Quarantine(string folder) => _folder = folder;

        /// <summary>In the user's own AppData and not in the Roda folder, which can be on another drive than what is put aside.</summary>
        public static string DefaultFolder => Path.Combine(RodaFolder.OldLocalData, "Quarantine");

        private static string RecordOf(string item) => Path.Combine(item, "record.json");
        private static string ContentOf(string item) => Path.Combine(item, "Folder");
        private static string DeletingOf(string item) => Path.Combine(item, "Deleting");

        /// <summary>Puts it aside. Null when that was done, else why it was left, for the translation table.</summary>
        public string Take(Leftover leftover)
        {
            string item = Path.Combine(_folder, $"{DateTime.Now:yyyyMMdd-HHmmss}-{Guid.NewGuid():N}");
            KeyTree key = null;
            try
            {
                if (IsLinked(item)) throw new IOException("the quarantine is a link to another folder");
                if (leftover.IsKey)
                {
                    key = KeyTree.Read(leftover.Path);
                    if (key == null) return "It is not there any more.";
                }
                AtomicFile.WriteAllText(RecordOf(item), JsonSerializer.Serialize(new QuarantineRecord(leftover.Program, DateTime.UtcNow, leftover.Path, key), Json));
                if (leftover.IsKey && KeyTree.Read(leftover.Path)?.IsSameAs(ReadRecord(item).Key) != true)
                {
                    Drop(item);
                    return "It changed while it was read, so it was left.";
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException)
            {
                ShellLogger.Warning($"Quarantine: {leftover.Path} was left: {ex.Message}");
                Drop(item);
                return "It could not be written down in the quarantine, so it was left.";
            }

            if (!leftover.IsKey)
            {
                try
                {
                    if (LeftoverPlaces.IsBehindLink(leftover.Path))
                    {
                        Drop(item);
                        return "It has changed since it was found, so it was left.";
                    }
                    Directory.Move(leftover.Path, ContentOf(item));
                    return null;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ShellLogger.Warning($"Quarantine: {leftover.Path} was left: {ex.Message}");
                    Drop(item);
                    return "Something in it is in use, or you may not move it, so it was left.";
                }
            }

            try
            {
                KeyTree.Delete(leftover.Path);
                return null;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                ShellLogger.Warning($"Quarantine: {leftover.Path} could not be deleted: {ex.Message}");
                return MakeWhole(item, leftover.Path, key);
            }
        }

        /// <summary>After a deletion that stopped: part of the key may be gone. Its record goes only when all of the key is there again.</summary>
        internal static string MakeWhole(string item, string path, KeyTree key)
        {
            try
            {
                key.Write(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Quarantine: {path} could not be written again: {ex.Message}");
            }
            if (!IsAt(path, key)) return "Only part of it could be taken. All of it is in the quarantine: put it back from there.";
            Drop(item);
            return "Windows did not let it go, so it was left.";
        }

        /// <summary>True when the quarantine, or the item's folder in it, is a link: what is behind it is not what Roda put aside.</summary>
        private bool IsLinked(string item) =>
            new[] { _folder, item }.Any(f => Directory.Exists(f) && (File.GetAttributes(f) & FileAttributes.ReparsePoint) != 0);

        /// <summary>True when the key is there and all of it reads the same.</summary>
        private static bool IsAt(string path, KeyTree key)
        {
            try
            {
                return KeyTree.Read(path)?.IsSameAs(key) == true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>All that is in the quarantine, the newest first and what cannot be read last.</summary>
        public List<QuarantineItem> List()
        {
            var items = new List<QuarantineItem>();
            if (!Directory.Exists(_folder)) return items;
            foreach (string item in Directory.GetDirectories(_folder))
            {
                bool partGone = Directory.Exists(DeletingOf(item));
                if (!File.Exists(RecordOf(item)) && !Directory.Exists(ContentOf(item)) && !partGone) continue;   // Roda ended while it was made or cleared away
                try
                {
                    QuarantineRecord record = ReadRecord(item);
                    if (record.Key != null) items.Add(new QuarantineItem(item, record, IsAt(record.From, record.Key)));
                    else if (partGone || Directory.Exists(ContentOf(item))) items.Add(new QuarantineItem(item, record, PartGone: partGone));   // else Roda ended before the folder was moved
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is JsonException || ex is ArgumentException)
                {
                    ShellLogger.Warning($"Quarantine: {item} cannot be read: {ex.Message}");
                    items.Add(new QuarantineItem(item, null, PartGone: partGone));
                }
            }
            return items.OrderByDescending(i => i.Record?.TakenUtc).ToList();
        }

        /// <summary>Puts it back where it was. Null when that was done, else why it stays, for the translation table.</summary>
        public string PutBack(QuarantineItem item)
        {
            const string somethingThere = "There is something new at the old place, so it stays in the quarantine.";
            string from = item.Record.From;
            if (IsLinked(item.Folder)) return BehindLink;
            if (item.Record.Key == null && !Directory.Exists(ContentOf(item.Folder))) return NotHere;
            try
            {
                if (item.Record.Key == null)
                {
                    if (Path.Exists(from)) return somethingThere;
                    if (LeftoverPlaces.IsBehindLink(from)) throw new IOException("the old place is behind a link now");
                    Directory.CreateDirectory(Path.GetDirectoryName(from));
                    Directory.Move(ContentOf(item.Folder), from);
                }
                else
                {
                    // a part of the same key may be there: from a deletion or a putting back that stopped halfway
                    if (KeyTree.Read(from)?.FitsIn(item.Record.Key) == false) return somethingThere;
                    item.Record.Key.Write(from);
                    if (!IsAt(from, item.Record.Key)) throw new IOException("the key does not read as its record");
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Quarantine: {from} could not be put back: {ex.Message}");
                return "It could not be put back, and stays in the quarantine.";
            }
            Drop(item.Folder);
            return null;
        }

        /// <summary>Deletes it for good, with its record. Where it came from is not touched. Null when that was done, else what is left,
        /// for the translation table.</summary>
        public string DeleteForGood(QuarantineItem item)
        {
            const string nothingDeleted = "Nothing was deleted: something in it is in use, or you may not delete it. All of it is still here.";
            string deleting = DeletingOf(item.Folder);
            if (!Directory.Exists(item.Folder)) return NotHere;
            if (IsLinked(item.Folder)) return BehindLink;
            // the list said that this is not the last one
            if (item.StillThere && !IsAt(item.Record.From, item.Record.Key)) return "It is no longer at its old place as it was, so nothing was deleted.";
            try
            {
                if (Directory.Exists(ContentOf(item.Folder)))
                {
                    Directory.Move(ContentOf(item.Folder), deleting);
                    if (!ForAll(LongDirectory(deleting), LeftoverPlaces.CanDelete))
                    {
                        Directory.Move(deleting, ContentOf(item.Folder));
                        return nothingDeleted;
                    }
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Quarantine: {item.Folder} was not deleted: {ex.Message}");
                return nothingDeleted;
            }
            bool all = (!Directory.Exists(deleting) || ForAll(LongDirectory(deleting), LeftoverPlaces.DeleteOne)) && ForAll(LongDirectory(item.Folder), LeftoverPlaces.DeleteOne);
            return all ? null : "Not all of it could be deleted: something in it is in use, or you may not delete it. What is left is still here.";
        }

        // written this way Windows takes a path of any length, and a name that ends in a dot or a space as it is
        private static DirectoryInfo LongDirectory(string path) => new DirectoryInfo(@"\\?\" + path);

        /// <summary>Does it for a file, or for all that is in a folder and then for the folder. A link is never gone into. Where it fails the
        /// rest is still done, but not the folders around it: false then.</summary>
        private static bool ForAll(FileSystemInfo what, Func<FileSystemInfo, bool> one)
        {
            bool all = true;
            if (what is DirectoryInfo folder && (what.Attributes & FileAttributes.ReparsePoint) == 0)
            {
                try
                {
                    foreach (FileSystemInfo below in folder.GetFileSystemInfos()) all &= ForAll(below, one);
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ShellLogger.Warning($"Quarantine: {folder.FullName} cannot be read: {ex.Message}");
                    return false;
                }
            }
            return all && one(what);
        }

        private static QuarantineRecord ReadRecord(string item)
        {
            var record = JsonSerializer.Deserialize<QuarantineRecord>(File.ReadAllText(RecordOf(item)), Json);
            return record?.From == null ? throw new JsonException("it does not say where it was") : record;
        }

        /// <summary>Forgets an item whose things are not in the quarantine: its record goes, and its folder when that is empty.</summary>
        private static void Drop(string item)
        {
            if (Directory.Exists(ContentOf(item))) return;
            try
            {
                File.Delete(RecordOf(item));
                Directory.Delete(item);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Quarantine: {item} could not be cleared away: {ex.Message}");
            }
        }
    }
}
#endif
