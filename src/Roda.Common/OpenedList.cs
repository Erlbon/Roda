// Roda addition (new file, 25 Dec 2026, card 4255A). Licensed under the Apache License 2.0, like the rest of this tree.
// The files and folders opened lately, read from the list Windows keeps itself: a shortcut for each in the user's Recent
// folder, written again when the thing is opened again, so the shortcut's own date is when that was. Only read; Roda
// writes nothing down. "Where was I" (Roda.MenuBar) shows it.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using System.Threading;
using ManagedShell.ShellFolders;
using ManagedShell.ShellFolders.Enums;
using ManagedShell.ShellFolders.Interfaces;
using ManagedShell.ShellFolders.Structs;

namespace Roda.Common
{
    public sealed class OpenedItem
    {
        public string Path { get; init; }
        public string Name { get; init; }
        /// <summary>The folder it stands in; empty for a drive.</summary>
        public string Folder { get; init; }
        public bool IsFolder { get; init; }
        public DateTime Opened { get; init; }
    }

    public static class OpenedList
    {
        public static string WindowsFolder => Environment.GetFolderPath(Environment.SpecialFolder.Recent);

        /// <summary>Newest first, each file once. A shortcut to something that is no file or folder (a page of Windows'
        /// Settings) is left out. The files themselves are not looked at, so one on a drive that is away holds nothing up.
        /// Call it off the UI thread, on one with COM started.</summary>
        public static List<OpenedItem> Read(string folder, CancellationToken stop)
        {
            var found = new List<OpenedItem>();
            foreach (FileInfo link in new DirectoryInfo(folder).EnumerateFiles("*.lnk", new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 }))
            {
                stop.ThrowIfCancellationRequested();
                (string path, bool isFolder) = TargetOf(link.FullName);
                if (string.IsNullOrEmpty(path)) continue;
                string name = Path.GetFileName(path.TrimEnd('\\'));
                found.Add(new OpenedItem
                {
                    Path = path, Name = name.Length > 0 ? name : path, Folder = Path.GetDirectoryName(path.TrimEnd('\\')) ?? "",
                    IsFolder = isFolder, Opened = link.LastWriteTime,
                });
            }
            return found.OrderByDescending(f => f.Opened).DistinctBy(f => f.Path, StringComparer.OrdinalIgnoreCase).ToList();
        }

        /// <summary>Every word typed is in the name or the folder.</summary>
        public static bool Matches(OpenedItem item, string typed) =>
            typed.Split(' ', StringSplitOptions.RemoveEmptyEntries).All(word => item.Path.Contains(word, StringComparison.CurrentCultureIgnoreCase));

        // Not ShellLinkHelper.Load: it asks Windows to look for a target that has moved, which takes seconds and can write
        // the shortcut anew.
        private static (string Path, bool IsFolder) TargetOf(string link)
        {
            IShellLink shell = ShellLinkHelper.Create();
            try
            {
                ((IPersistFile)shell).Load(link, 0);
                var path = new StringBuilder(260);
                shell.GetPath(path, path.Capacity, out WIN32_FIND_DATA data, 0);
                return (path.ToString(), ((FileAttributes)data.dwFileAttributes & FileAttributes.Directory) != 0);
            }
            catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException)
            {
                return (null, false);   // no shortcut, or one Windows is writing just now
            }
            finally
            {
                Marshal.FinalReleaseComObject(shell);
            }
        }
    }
}
