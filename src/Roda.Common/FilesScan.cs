// Roda addition (new file, 13 Dec 2026, 3000A). Licensed under the Apache License 2.0, like the rest of this tree.
// What the Files menu shows, read from the user's folders off the UI thread: each folder's subfolders with their size
// and its newest files, and the newest files of all of them (the Recent box). The menu bar draws it (FilesMenu.cs).
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Enumeration;
using System.Linq;
using System.Threading;

namespace Roda.Common
{
    public sealed class FileLine
    {
        public string Name { get; init; }
        public string Path { get; init; }
        public DateTime Changed { get; init; }
        public long Length { get; init; }
    }

    public sealed class FolderTop
    {
        public string Path { get; init; }
        public List<string> Subfolders { get; init; } = new List<string>();
        /// <summary>When each subfolder was changed, by its full path.</summary>
        public Dictionary<string, DateTime> SubfolderChanged { get; } = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);
        public List<FileLine> Files { get; init; } = new List<FileLine>();
    }

    public sealed class FolderWalk
    {
        /// <summary>Each subfolder's size in bytes, by its full path; a subfolder the walk had no time for is missing.</summary>
        public Dictionary<string, long> Sizes { get; } = new Dictionary<string, long>(StringComparer.OrdinalIgnoreCase);
        /// <summary>The subfolders with nothing in them, by their full path.</summary>
        public HashSet<string> Empty { get; } = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        /// <summary>The newest files anywhere under the folder, newest first.</summary>
        public List<FileLine> Newest { get; } = new List<FileLine>();
    }

    public static class FilesScan
    {
        private static readonly string[] NotWork = { ".tmp", ".crdownload", ".part", ".partial", ".lnk", ".url" };

        /// <summary>A file the person made or fetched: not hidden or the system's, not a download in progress or a
        /// shortcut, and not inside a folder of a tool's own (.git, node_modules).</summary>
        public static bool IsWork(string relativePath, FileAttributes attributes)
        {
            if ((attributes & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.Temporary)) != 0) return false;
            string name = Path.GetFileName(relativePath);
            if (name.StartsWith("~$") || NotWork.Contains(Path.GetExtension(name), StringComparer.OrdinalIgnoreCase)) return false;
            string[] parts = relativePath.Split('\\', '/');
            for (int i = 0; i < parts.Length - 1; i++)
                if (parts[i].StartsWith(".") || parts[i].Equals("node_modules", StringComparison.OrdinalIgnoreCase)) return false;
            return true;
        }

        /// <summary>The folder itself: its subfolders by name and its newest files. Quick: nothing below is read.</summary>
        public static FolderTop Top(string folder, int files)
        {
            var top = new FolderTop { Path = folder };
            var dir = new DirectoryInfo(folder);
            if (!dir.Exists) return top;
            var options = new EnumerationOptions { IgnoreInaccessible = true };
            var subs = dir.EnumerateDirectories("*", options).OrderBy(d => d.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
            top.Subfolders.AddRange(subs.Select(d => d.FullName));
            foreach (DirectoryInfo d in subs) top.SubfolderChanged[d.FullName] = d.LastWriteTime;
            top.Files.AddRange(dir.EnumerateFiles("*", options).Where(f => IsWork(f.Name, f.Attributes))
                .OrderByDescending(f => f.LastWriteTime).Take(files)
                .Select(f => new FileLine { Name = f.Name, Path = f.FullName, Changed = f.LastWriteTime, Length = f.Length }));
            return top;
        }

        /// <summary>Walks everything under the folder, one subfolder at a time, until <paramref name="stop"/>: the
        /// subfolders' sizes and the newest files.</summary>
        public static FolderWalk Walk(string folder, int newest, CancellationToken stop)
        {
            var walk = new FolderWalk();
            var keep = new List<FileLine>();
            void Consider(string path, long length, DateTime changed, FileAttributes attributes)
            {
                if (keep.Count == newest && changed <= keep[^1].Changed) return;
                if (!IsWork(Path.GetRelativePath(folder, path), attributes)) return;
                int at = keep.FindIndex(f => f.Changed < changed);
                keep.Insert(at < 0 ? keep.Count : at, new FileLine { Name = Path.GetFileName(path), Path = path, Changed = changed, Length = length });
                if (keep.Count > newest) keep.RemoveAt(keep.Count - 1);
            }

            if (!Directory.Exists(folder)) return walk;
            foreach (var f in Entries(folder, false)) Consider(f.Path, f.Length, f.Changed, f.Attributes);
            foreach (string sub in Directory.EnumerateDirectories(folder, "*", new EnumerationOptions { IgnoreInaccessible = true })
                .Where(s => (File.GetAttributes(s) & FileAttributes.ReparsePoint) == 0))
            {
                long size = 0;
                bool done = true;
                foreach (var f in Entries(sub, true))
                {
                    if (stop.IsCancellationRequested) { done = false; break; }
                    size += f.Length;
                    Consider(f.Path, f.Length, f.Changed, f.Attributes);
                }
                if (!done) break;
                walk.Sizes[sub] = size;
                if (size == 0 && IsEmpty(sub)) walk.Empty.Add(sub);
            }
            walk.Newest.AddRange(keep);
            return walk;
        }

        /// <summary>Nothing in the folder, hidden things included. One that may not be read is not called empty.</summary>
        private static bool IsEmpty(string folder)
        {
            try { return !Directory.EnumerateFileSystemEntries(folder).Any(); }
            catch (UnauthorizedAccessException) { return false; }
        }

        private static IEnumerable<(string Path, long Length, DateTime Changed, FileAttributes Attributes)> Entries(string folder, bool below)
        {
            // Hidden and system files count towards a folder's size, as in the folder's Properties. No link (junction or
            // symlink) is followed: it leads out of the folder, maybe into a loop.
            var options = new EnumerationOptions
            {
                RecurseSubdirectories = below, IgnoreInaccessible = true, AttributesToSkip = 0, MaxRecursionDepth = 32,
            };
            return new FileSystemEnumerable<(string, long, DateTime, FileAttributes)>(folder,
                (ref FileSystemEntry e) => (e.ToFullPath(), e.Length, e.LastWriteTimeUtc.LocalDateTime, e.Attributes), options)
            {
                ShouldIncludePredicate = (ref FileSystemEntry e) => !e.IsDirectory,
                ShouldRecursePredicate = (ref FileSystemEntry e) => (e.Attributes & FileAttributes.ReparsePoint) == 0,
            };
        }

        /// <summary>When a file was changed, short: "14:05" today, "yesterday", "Thu" this week, "2 Dec" before.</summary>
        public static string WhenText(DateTime changed, DateTime now)
        {
            if (changed.Date == now.Date) return changed.ToString("HH:mm");
            if (changed.Date == now.Date.AddDays(-1)) return "yesterday";
            if (changed.Date > now.Date.AddDays(-7)) return changed.ToString("ddd");
            return changed.Year == now.Year ? changed.ToString("d MMM") : changed.ToString("d MMM yyyy");
        }
    }
}
