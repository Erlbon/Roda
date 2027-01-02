// Roda addition (23 Dec 2026, 4213, 4215). Licensed under the Apache License 2.0, like the rest of this tree. Desktop build only.
#if !RODAPE
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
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
    /// The Tasks menu and window ask from their background readings. A program file can lie on a drive that does not
    /// answer, so nothing is locked while one is read (2 Jan 2027): the window thread only looks up what is known
    /// (<see cref="Icon"/>, <see cref="Regroup"/>, <see cref="UsualGroup"/>) and never waits for a reading.</summary>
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

        private static readonly ConcurrentDictionary<string, (string File, string Group)> Tasks = new ConcurrentDictionary<string, (string, string)>();
        private static readonly ConcurrentDictionary<string, string> Names = new ConcurrentDictionary<string, string>();   // by file
        private static readonly ConcurrentDictionary<string, ImageSource> Icons = new ConcurrentDictionary<string, ImageSource>();   // by file
        private static readonly ConcurrentDictionary<string, string> Users = new ConcurrentDictionary<string, string>();   // by task
        private static readonly ConcurrentDictionary<string, string> Publishers = new ConcurrentDictionary<string, string>();   // by file

        /// <summary>Gives every task its file, its program's name and its group: the one of <paramref name="own"/> that has the
        /// program, or the one its file belongs to. Reads program files, so it is for a background reading. A program whose
        /// drive has not answered keeps the task's own name, and is asked again at the next reading.</summary>
        public static void Fill(IReadOnlyList<RunningTask> tasks, IReadOnlyList<OwnTaskGroup> own)
        {
            if (Tasks.Count > 5000) Tasks.Clear();
            foreach (RunningTask t in tasks)
            {
                (t.File, t.Group) = Tasks.GetOrAdd(TaskTree.KeyOf(t), _ =>
                {
                    string file = TaskFiles.Of(t.Pid);
                    return (file, TaskFiles.GroupOf(file, new[] { RodaFolder.Root, AppContext.BaseDirectory }));
                });
                if (t.File != null)
                {
                    if (!Names.TryGetValue(t.File, out string name) && (name = ProgramNames.OfTask(t.Pid, t.File)) != null) Names[t.File] = name;
                    if (name != null) t.Title = name;
                }
                else if (Aliases.TryGetValue(t.Name, out string alias)) t.Title = DisplayString.Translate(alias);
            }
            OwnTaskGroups.Assign(tasks, own);
        }

        /// <summary>The person changed their groups: every task gets its group again, from what is known.</summary>
        public static void Regroup(IReadOnlyList<RunningTask> tasks, IReadOnlyList<OwnTaskGroup> own)
        {
            foreach (RunningTask t in tasks) t.Group = UsualGroup(t);
            OwnTaskGroups.Assign(tasks, own);
        }

        /// <summary>Gives every task its user or publisher, for the columns that show them. For a background reading: an account's
        /// name can take Windows long to find.</summary>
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
        public static string UsualGroup(RunningTask task) =>
            Tasks.TryGetValue(TaskTree.KeyOf(task), out var known) ? known.Group : task.Group;

        /// <summary>Reads the icons of the tasks' program files that are not known yet, so that the drawing only looks them
        /// up. For a background reading. The files are read on Roda's icon worker, one after another, so that a drive that
        /// does not answer costs its time limit twice and no more; its programs then go without an icon.</summary>
        public static void ReadIcons(IReadOnlyList<RunningTask> tasks)
        {
            foreach (string file in tasks.Select(t => t.File).Where(file => file != null && !Icons.ContainsKey(file)).Distinct())
            {
                ImageSource[] read = IconWork.Shared.Run(IconWork.KindOf(file), () => new[] { Read(file) }).Result;
                if (read != null) Icons[file] = read[0];   // null: the worker gave the file up, so it is asked again at the next reading
            }
        }

        /// <summary>The program file's icon as <see cref="ReadIcons"/> found it; null when there is no file, or it has not been or
        /// cannot be read.</summary>
        public static ImageSource Icon(string file) => file != null && Icons.TryGetValue(file, out ImageSource icon) ? icon : null;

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
