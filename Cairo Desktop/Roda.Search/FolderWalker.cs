using System;
using System.Collections.Generic;
using System.IO;
using System.Threading;

namespace Roda.Search
{
    /// <summary>
    /// The fallback for drives that are not NTFS (FAT32 / exFAT sticks) or whose table cannot be read: a plain folder
    /// walk into the same kind of index. Junctions and symbolic links are not followed.
    /// </summary>
    public static class FolderWalker
    {
        public static FileIndex Walk(string root, char drive, CancellationToken cancel = default, Action<int> progress = null)
        {
            var index = new FileIndex(drive, keepDeleted: false);
            index.InitWalk();
            var options = new EnumerationOptions
            {
                IgnoreInaccessible = true,
                RecurseSubdirectories = false,
                AttributesToSkip = 0,
                ReturnSpecialDirectories = false
            };
            var stack = new Stack<(string Path, int Number)>();
            stack.Push((root, FileIndex.RootRecord));
            int seen = 0;
            while (stack.Count > 0)
            {
                cancel.ThrowIfCancellationRequested();
                var (path, number) = stack.Pop();
                IEnumerable<FileSystemInfo> items;
                try { items = new DirectoryInfo(path).EnumerateFileSystemInfos("*", options); }
                catch (IOException) { continue; }
                catch (UnauthorizedAccessException) { continue; }
                try
                {
                    foreach (var item in items)
                    {
                        bool dir = (item.Attributes & FileAttributes.Directory) != 0;
                        long size = dir ? 0 : ((FileInfo)item).Length;
                        long modified = 0;
                        try { modified = item.LastWriteTimeUtc.ToFileTimeUtc(); } catch (ArgumentOutOfRangeException) { }
                        int child = index.AddWalked(number, item.Name, dir, size, modified);
                        if (dir && (item.Attributes & FileAttributes.ReparsePoint) == 0) stack.Push((item.FullName, child));
                        if (++seen % 5000 == 0) progress?.Invoke(seen);
                    }
                }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
            }
            index.FinishWalk();
            return index;
        }
    }
}
