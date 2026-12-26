// Roda addition (13 Dec 2026, 2772A, 2770A step 3). Licensed under the Apache License 2.0, like the rest of this tree.
// Moving the Roda folder to the place the user chose. Roda checks first: not into itself, no name that is there
// already, room on the new drive, Roda may write there. On one drive each item is renamed, at once. To another drive
// it is copied with progress, and the old copy is deleted only once everything arrived, so a cancel or an error leaves
// the old folder whole. A folder Roda shut off from other accounts (a machine's, Android's) keeps its permissions.
// What this account may not read (another account's folder, a file an administrator's run made) stays where it is, and
// is named. What other files say about the old place (part records, shortcuts, machine.json) their owners rewrite with
// Rebase.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Threading;

namespace Roda.Places
{
    /// <summary>What a check found against a move: an English text for the translation table, and its values.</summary>
    public sealed class MoveProblem
    {
        public MoveProblem(string text, params object[] args) { Text = text; Args = args; }
        public string Text { get; }
        public object[] Args { get; }
    }

    /// <summary>The size of what is in the Roda folder, and the folders in it this account may not read.</summary>
    public sealed class FolderMeasure
    {
        public long Bytes { get; set; }
        public int Files { get; set; }
        public List<string> Unreadable { get; } = new List<string>();
    }

    public static class RodaFolderMove
    {
        /// <summary><paramref name="path"/> with <paramref name="from"/> at its start changed to <paramref name="to"/>;
        /// any other path as it is.</summary>
        public static string Rebase(string path, string from, string to)
        {
            if (string.IsNullOrEmpty(to) || !IsInside(path, from)) return path;
            return to.TrimEnd('\\') + path.Substring(from.TrimEnd('\\').Length);
        }

        /// <summary>True when <paramref name="path"/> is <paramref name="folder"/> or lies inside it.</summary>
        public static bool IsInside(string path, string folder)
        {
            if (string.IsNullOrEmpty(path) || string.IsNullOrEmpty(folder)) return false;
            folder = folder.TrimEnd('\\');
            return path.Equals(folder, StringComparison.OrdinalIgnoreCase) || path.StartsWith(folder + "\\", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Every <paramref name="from"/> path inside a text (a shortcut's arguments) changed to
        /// <paramref name="to"/>.</summary>
        public static string RebaseText(string text, string from, string to)
        {
            if (string.IsNullOrEmpty(text) || string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) return text;
            return System.Text.RegularExpressions.Regex.Replace(text, System.Text.RegularExpressions.Regex.Escape(from.TrimEnd('\\')) + @"(?=[\\""\s]|$)",
                to.TrimEnd('\\').Replace("$", "$$"), System.Text.RegularExpressions.RegexOptions.IgnoreCase);
        }

        /// <summary>The folder a pick means: a whole drive (D:\) becomes D:\Roda, so Roda's things never lie loose on
        /// a drive.</summary>
        public static string Target(string picked)
        {
            string full = Path.GetFullPath(picked);
            string root = Path.GetPathRoot(full);
            return string.Equals(full.TrimEnd('\\'), root?.TrimEnd('\\'), StringComparison.OrdinalIgnoreCase)
                ? Path.Combine(root, RodaFolder.Name)
                : full.TrimEnd('\\');
        }

        public static bool SameDrive(string a, string b) =>
            string.Equals(Path.GetPathRoot(Path.GetFullPath(a)), Path.GetPathRoot(Path.GetFullPath(b)), StringComparison.OrdinalIgnoreCase);

        /// <summary>The first reason the move cannot be made, or null.</summary>
        public static MoveProblem Check(string from, string to, FolderMeasure measure, long? freeOverride = null)
        {
            from = from.TrimEnd('\\');
            to = to.TrimEnd('\\');
            string root = Path.GetPathRoot(to);
            if (!Path.IsPathFullyQualified(to) || root == null || root.StartsWith(@"\\", StringComparison.Ordinal))
                return new MoveProblem("{0} is not a folder on this PC's drives.", to);
            if (freeOverride == null && !new DriveInfo(root).IsReady)
                return new MoveProblem("{0} is not ready.", root);
            if (to.Equals(from, StringComparison.OrdinalIgnoreCase))
                return new MoveProblem("{0} is Roda's folder already.", to);
            if (to.StartsWith(from + "\\", StringComparison.OrdinalIgnoreCase))
                return new MoveProblem("{0} is inside Roda's folder. Pick a place outside it.", to);
            if (Directory.Exists(from) && Directory.Exists(to))
            {
                foreach (string entry in Directory.EnumerateFileSystemEntries(from))
                {
                    string name = Path.GetFileName(entry);
                    string there = Path.Combine(to, name);
                    if (Directory.Exists(there) || File.Exists(there))
                        return new MoveProblem("{0} has a {1} already. Pick an empty folder, or a new one.", to, name);
                }
            }
            if (measure != null && !SameDrive(from, to))
            {
                long free = freeOverride ?? new DriveInfo(root).AvailableFreeSpace;
                if (measure.Bytes > free)
                    return new MoveProblem("Roda's folder holds {0}, and {1} has {2} free.", SizeText(measure.Bytes), root, SizeText(free));
            }
            if (!MayWrite(to))
                return new MoveProblem("Roda is not allowed to make folders in {0}.", NearestFolder(to));
            return null;
        }

        /// <summary>Everything in <paramref name="from"/>: its size, and the folders this account may not read.</summary>
        public static FolderMeasure Measure(string from)
        {
            var m = new FolderMeasure();
            if (!Directory.Exists(from)) return m;
            var todo = new Stack<string>();
            todo.Push(from);
            while (todo.Count > 0)
            {
                string dir = todo.Pop();
                try
                {
                    foreach (string f in Directory.EnumerateFiles(dir))
                    {
                        m.Bytes += new FileInfo(f).Length;
                        m.Files++;
                    }
                    foreach (string d in Directory.EnumerateDirectories(dir)) if (!IsLink(d)) todo.Push(d);   // a junction's target is not Roda's (card 3437)
                }
                catch (UnauthorizedAccessException)
                {
                    m.Unreadable.Add(dir);
                }
            }
            return m;
        }

        /// <summary>The programs running from <paramref name="from"/> (QEMU, adb, a Spoke). A program run as
        /// administrator cannot be looked into, and is not listed.</summary>
        public static List<Process> RunningFrom(string from)
        {
            var list = new List<Process>();
            string prefix = from.TrimEnd('\\') + "\\";
            foreach (var p in Process.GetProcesses())
            {
                string exe = null;
                try { exe = p.MainModule?.FileName; }
                catch (Exception e) when (e is System.ComponentModel.Win32Exception || e is InvalidOperationException) { }
                if (exe != null && exe.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) list.Add(p);
                else p.Dispose();
            }
            return list;
        }

        /// <summary>Moves everything in <paramref name="from"/> into <paramref name="to"/>, but the entry named
        /// <paramref name="keep"/> (2777A: Roda's own System, moved by its new copy). Returns what is left behind (this
        /// account may not read it). Throws on cancel or error, with the old folder whole.</summary>
        public static List<string> Move(string from, string to, FolderMeasure measure, IProgress<long> bytesDone, CancellationToken cancel, string keep = null) =>
            Move(from, to, measure, bytesDone, cancel, copy: !SameDrive(from, to), keep);

        // copy: tests run the other-drive way on one drive
        internal static List<string> Move(string from, string to, FolderMeasure measure, IProgress<long> bytesDone, CancellationToken cancel, bool copy, string keep = null)
        {
            var left = new List<string>();
            Directory.CreateDirectory(to);
            if (!Directory.Exists(from)) return left;
            CopyProtectedAccess(from, to);
            var entries = Directory.EnumerateFileSystemEntries(from)
                .Where(e => keep == null || !Path.GetFileName(e).Equals(keep, StringComparison.OrdinalIgnoreCase)).ToList();
            foreach (string dir in entries.Where(Directory.Exists).Append(from)) LetMeMove(dir);
            var skip = new HashSet<string>(measure?.Unreadable ?? new List<string>(), StringComparer.OrdinalIgnoreCase);

            if (!copy)
            {
                var moved = new List<(string src, string dst)>();
                var made = new List<string>();
                try
                {
                    foreach (string src in entries) Rename(src, Path.Combine(to, Path.GetFileName(src)), skip, moved, made, cancel);
                }
                catch
                {
                    for (int i = moved.Count - 1; i >= 0; i--)
                    {
                        var (src, dst) = moved[i];
                        if (Directory.Exists(dst)) Directory.Move(dst, src); else File.Move(dst, src);
                    }
                    for (int i = made.Count - 1; i >= 0; i--)
                    {
                        LetMeMove(made[i]);
                        Directory.Delete(made[i]);
                    }
                    LetMeMove(to);
                    throw;
                }
                bytesDone?.Report(measure?.Bytes ?? 0);
            }
            else
            {
                long done = 0;
                var made = new List<string>();
                try
                {
                    foreach (string src in entries)
                    {
                        string dst = Path.Combine(to, Path.GetFileName(src));
                        made.Add(dst);
                        if (Directory.Exists(src)) CopyTree(src, dst, skip, ref done, bytesDone, cancel);
                        else CopyFile(src, dst, skip, ref done, bytesDone, cancel);
                    }
                }
                catch
                {
                    foreach (string dst in made) TryDelete(dst, new HashSet<string>());
                    LetMeMove(to);   // it took the old folder's rules, and whoever called the move off deletes it
                    throw;
                }
                // everything has arrived: what cannot be cleared away stays, and does not undo the move
                foreach (string src in entries) TryDelete(src, skip);
            }
            left.AddRange(skip.Where(Path.Exists));

            try { Directory.Delete(from); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }   // not empty, or C:\Roda's own permissions
            return left;
        }

        /// <summary>2777A: a copy of <paramref name="from"/> in <paramref name="to"/>, with progress; on cancel or error
        /// no half copy stays.</summary>
        public static void CopyFolder(string from, string to, IProgress<long> bytesDone, CancellationToken cancel)
        {
            long done = 0;
            try
            {
                CopyTree(from, to, null, ref done, bytesDone, cancel);
            }
            catch
            {
                TryDelete(to, new HashSet<string>());
                throw;
            }
        }

        /// <summary>Deletes a folder and everything in it, read-only files too.</summary>
        public static void Delete(string folder) => DeleteTree(folder, new HashSet<string>());

        public static string SizeText(long bytes) =>
            bytes >= 1L << 30 ? $"{bytes / (double)(1L << 30):0.#} GB" : $"{Math.Max(1, bytes >> 20)} MB";

        // A folder is renamed whole, but one with something in it that stays behind (another account's Home) is gone through.
        private static void Rename(string src, string dst, HashSet<string> skip, List<(string src, string dst)> moved, List<string> made, CancellationToken cancel)
        {
            if (skip.Contains(src)) return;
            cancel.ThrowIfCancellationRequested();
            if (skip.Any(s => IsInside(s, src)))
            {
                Directory.CreateDirectory(dst);
                made.Add(dst);
                foreach (string entry in Directory.GetFileSystemEntries(src)) Rename(entry, Path.Combine(dst, Path.GetFileName(entry)), skip, moved, made, cancel);
                CopyProtectedAccess(src, dst);
                return;
            }
            if (Directory.Exists(src))
            {
                LetMeMove(src);
                Directory.Move(src, dst);
            }
            else
            {
                File.Move(src, dst);
            }
            moved.Add((src, dst));
        }

        // skip: what stays behind; a file that cannot be read joins it. Null: everything must come along.
        private static void CopyTree(string src, string dst, HashSet<string>? skip, ref long done, IProgress<long> progress, CancellationToken cancel)
        {
            Directory.CreateDirectory(dst);
            CopyProtectedAccess(src, dst);
            foreach (string f in Directory.EnumerateFiles(src)) CopyFile(f, Path.Combine(dst, Path.GetFileName(f)), skip, ref done, progress, cancel);
            foreach (string d in Directory.EnumerateDirectories(src))
            {
                if (skip?.Contains(d) == true || IsLink(d)) continue;   // a link is not followed; it is deleted at the old place, not carried over
                CopyTree(d, Path.Combine(dst, Path.GetFileName(d)), skip, ref done, progress, cancel);
            }
        }

        private static void CopyFile(string src, string dst, HashSet<string>? skip, ref long done, IProgress<long> progress, CancellationToken cancel)
        {
            FileStream input;
            try { input = new FileStream(src, FileMode.Open, FileAccess.Read, FileShare.Read); }
            catch (UnauthorizedAccessException) when (skip != null)
            {
                skip.Add(src);
                return;
            }
            var buffer = new byte[1 << 20];
            using (input)
            using (var output = new FileStream(dst, FileMode.CreateNew, FileAccess.Write))
            {
                int n;
                while ((n = input.Read(buffer, 0, buffer.Length)) > 0)
                {
                    cancel.ThrowIfCancellationRequested();
                    output.Write(buffer, 0, n);
                    done += n;
                    progress?.Report(done);
                }
            }
            File.SetLastWriteTimeUtc(dst, File.GetLastWriteTimeUtc(src));
            File.SetAttributes(dst, File.GetAttributes(src));
        }

        /// <summary>A folder Roda shut off from other accounts keeps that; any other takes the new place's own.</summary>
        private static void CopyProtectedAccess(string src, string dst)
        {
            var s = new DirectoryInfo(src).GetAccessControl(AccessControlSections.Access);
            if (!s.AreAccessRulesProtected) return;
            var d = new DirectorySecurity();
            d.SetAccessRuleProtection(true, false);
            foreach (FileSystemAccessRule r in s.GetAccessRules(true, false, typeof(SecurityIdentifier))) d.AddAccessRule(r);
            new DirectoryInfo(dst).SetAccessControl(d);
        }

        /// <summary>A shared folder (RodaFolderAccess) gives its maker no right to rename or delete it. The maker, as
        /// owner, may add that right; another account's folder stays as it is.</summary>
        private static void LetMeMove(string folder)
        {
            try
            {
                var info = new DirectoryInfo(folder);
                var s = info.GetAccessControl(AccessControlSections.Access);
                if (!s.AreAccessRulesProtected) return;
                s.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.Delete, AccessControlType.Allow));
                info.SetAccessControl(s);
            }
            catch (UnauthorizedAccessException) { }
        }

        private static bool IsLink(string path) => (File.GetAttributes(path) & FileAttributes.ReparsePoint) != 0;

        private static void DeleteTree(string path, HashSet<string> skip)
        {
            if (skip.Contains(path)) return;
            if (File.Exists(path))
            {
                File.SetAttributes(path, FileAttributes.Normal);
                File.Delete(path);
                return;
            }
            if (IsLink(path))
            {
                Directory.Delete(path);   // only the link goes, never what it points to
                return;
            }
            foreach (string f in Directory.EnumerateFiles(path)) DeleteTree(f, skip);
            foreach (string d in Directory.EnumerateDirectories(path)) DeleteTree(d, skip);
            if (!Directory.EnumerateFileSystemEntries(path).Any()) Directory.Delete(path);
        }

        private static void TryDelete(string path, HashSet<string> skip)
        {
            try
            {
                if (Directory.Exists(path) || File.Exists(path)) DeleteTree(path, skip);
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { }
        }

        private static string NearestFolder(string path)
        {
            string p = path;
            while (p != null && !Directory.Exists(p)) p = Path.GetDirectoryName(p);
            return p ?? path;
        }

        private static bool MayWrite(string to)
        {
            string probe = Path.Combine(NearestFolder(to), ".roda-" + Guid.NewGuid().ToString("N"));
            try { Directory.CreateDirectory(probe); Directory.Delete(probe); return true; }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return false; }
        }
    }
}
