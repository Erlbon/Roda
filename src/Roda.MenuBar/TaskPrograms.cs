// Roda addition (23 Dec 2026, 4213, 4215). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
#if !RODAPE
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Roda.Common;
using Roda.Common.Localization;
using Roda.InfoStamp;
using Roda.Places;

namespace Roda.MenuBar
{
    /// <summary>The program behind each task: what it calls itself (2592A), its icon and whose it is, looked up once.
    /// The Tasks menu and window ask from their background readings, so it is locked.</summary>
    internal static class TaskPrograms
    {
        // Windows' tasks without a program file
        private static readonly Dictionary<string, string> Aliases = new Dictionary<string, string>
        {
            ["System"] = "Windows kernel",
            ["Registry"] = "Windows registry",
            ["Memory Compression"] = "Compressed memory",
            ["MemCompression"] = "Compressed memory",
            ["Secure System"] = "Windows secure kernel",
            ["vmmem"] = "Virtual machine memory",
            ["vmmemWSL"] = "Linux (WSL) memory",
        };

        private static readonly object Gate = new object();
        private static readonly Dictionary<string, (string File, string Group)> Tasks = new Dictionary<string, (string, string)>();
        private static readonly Dictionary<string, string> Names = new Dictionary<string, string>();   // by file
        private static readonly Dictionary<string, ImageSource> Icons = new Dictionary<string, ImageSource>();   // by file
        private static readonly ConcurrentDictionary<string, string> Users = new ConcurrentDictionary<string, string>();   // by task
        private static readonly ConcurrentDictionary<string, string> Publishers = new ConcurrentDictionary<string, string>();   // by file

        /// <summary>Gives every task its file, its program's name and its group: the one of <paramref name="own"/> that has the
        /// program, or the one its file belongs to.</summary>
        public static void Fill(IReadOnlyList<RunningTask> tasks, IReadOnlyList<OwnTaskGroup> own)
        {
            lock (Gate)
            {
                if (Tasks.Count > 5000) Tasks.Clear();
                foreach (RunningTask t in tasks)
                {
                    string key = TaskTree.KeyOf(t);
                    if (!Tasks.TryGetValue(key, out var known))
                    {
                        string file = TaskFiles.Of(t.Pid);
                        Tasks[key] = known = (file, TaskFiles.GroupOf(file, new[] { RodaFolder.Root, AppContext.BaseDirectory }));
                    }
                    (t.File, t.Group) = known;
                    if (t.File != null)
                    {
                        if (!Names.TryGetValue(t.File, out string name)) Names[t.File] = name = ProgramNames.OfTask(t.Pid, t.File);
                        t.Title = name;
                    }
                    else if (Aliases.TryGetValue(t.Name, out string alias)) t.Title = DisplayString.Translate(alias);
                }
                OwnTaskGroups.Assign(tasks, own);
            }
        }

        /// <summary>Gives every task its user or publisher, for the columns that show them. Outside the lock: an account's name can
        /// take Windows long to find, and the window's drawing waits for the lock.</summary>
        public static void FillDetails(IReadOnlyList<RunningTask> tasks, bool users, bool publishers)
        {
            if (Users.Count > 5000) Users.Clear();
            foreach (RunningTask t in tasks)
            {
                if (users) t.User = Users.GetOrAdd(TaskTree.KeyOf(t), _ => TaskFiles.UserOf(t.Pid));
                if (publishers && t.File != null) t.Publisher = Publishers.GetOrAdd(t.File, TaskFiles.PublisherOf);
            }
        }

        /// <summary>The group the task's file belongs to, whatever group the person put its program in.</summary>
        public static string UsualGroup(RunningTask task)
        {
            lock (Gate) return Tasks.TryGetValue(TaskTree.KeyOf(task), out var known) ? known.Group : task.Group;
        }

        /// <summary>The program file's icon; null when there is no file or it cannot be read.</summary>
        public static ImageSource Icon(string file)
        {
            if (file == null) return null;
            lock (Gate)
            {
                if (!Icons.TryGetValue(file, out ImageSource icon)) Icons[file] = icon = Read(file);
                return icon;
            }
        }

        private static ImageSource Read(string file)
        {
            try
            {
                using var icon = System.Drawing.Icon.ExtractAssociatedIcon(file);
                var picture = Imaging.CreateBitmapSourceFromHIcon(icon.Handle, Int32Rect.Empty, BitmapSizeOptions.FromEmptyOptions());
                picture.Freeze();
                return picture;
            }
            catch (Exception e) when (e is System.IO.IOException || e is ArgumentException || e is UnauthorizedAccessException || e is System.ComponentModel.Win32Exception)
            {
                return null;
            }
        }
    }
}
#endif
