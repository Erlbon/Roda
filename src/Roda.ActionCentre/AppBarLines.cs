using System;
using System.Collections.Generic;

namespace Roda.ActionCentre
{
    /// <summary>Which open window belongs to which program (1798A): the same key from a window and from a program.</summary>
    public static class AppBarLines
    {
        /// <summary>The program a window belongs to: its Store app id, or its program file.</summary>
        public static string KeyOf(OpenWindow w)
        {
            if (!string.IsNullOrEmpty(w.AppId)) return "app:" + w.AppId.ToLowerInvariant();
            if (!string.IsNullOrEmpty(w.ExePath)) return "exe:" + Normalise(w.ExePath);
            return "hwnd:" + w.Handle.ToInt64();
        }

        /// <summary>The program a program starts: a Store app's id, else the shortcut's target or the file itself when that is a
        /// program file. Null when neither names a program file.</summary>
        public static string KeyOf(PinnedProgram p)
        {
            if (p.IsStoreApp) return string.IsNullOrEmpty(p.Target) ? null : "app:" + p.Target.ToLowerInvariant();
            foreach (string candidate in new[] { p.Target, p.Path })
            {
                if (string.IsNullOrEmpty(candidate)) continue;
                string expanded = Environment.ExpandEnvironmentVariables(candidate.Trim().Trim('"'));
                if (expanded.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return "exe:" + Normalise(InExistingProgramFiles(expanded));
            }
            return null;
        }

        /// <summary>A taskbar pin read by a 32-bit program names "Program Files (x86)" for a 64-bit program (Chrome, found
        /// live 6 Dec 2026): when the file is not there, look in the other Program Files folder. Only for matching; nothing is saved.</summary>
        private static string InExistingProgramFiles(string path)
        {
            if (System.IO.File.Exists(path)) return path;
            string pf64 = Environment.GetEnvironmentVariable("ProgramW6432") ?? Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            string pf86 = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
            foreach ((string from, string to) in new[] { (pf86, pf64), (pf64, pf86) })
            {
                if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) continue;
                string prefix = from.TrimEnd('\\') + "\\";
                if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                string other = to.TrimEnd('\\') + "\\" + path.Substring(prefix.Length);
                if (System.IO.File.Exists(other)) return other;
            }
            return path;
        }

        private static string Normalise(string path)
        {
            try { path = System.IO.Path.GetFullPath(path); }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is System.IO.PathTooLongException) { }
            return path.ToLowerInvariant();
        }
    }

    /// <summary>A program as the program panel's launcher sees it (2596A): a favourite, or one of all programs.</summary>
    public sealed class PinnedProgram
    {
        /// <summary>The host's own object for it (Roda: an AppGrabber ApplicationInfo). Its Icon property is read through a
        /// binding, so an icon that arrives late shows without the panel being drawn again.</summary>
        public object Source { get; set; }
        public string Name { get; set; }
        /// <summary>What it starts: the program file (or the shortcut's target), or a Store app's id.</summary>
        public string Target { get; set; }
        /// <summary>The file it was pinned as (a shortcut or a program file); empty for a Store app.</summary>
        public string Path { get; set; }
        public bool IsStoreApp { get; set; }
        /// <summary>An Android app from the Android room (2650A): a small green mark on its icon.</summary>
        public bool IsAndroid { get; set; }
        /// <summary>It is one of the favourites (the Programs list's Quick Launch category, 1621B).</summary>
        public bool IsPinned { get; set; }
    }

    /// <summary>One of the owner's groups of programs (a category of the Programs list), shown as a folder.</summary>
    public sealed class ProgramFolder
    {
        public string Name { get; set; }
        public IReadOnlyList<PinnedProgram> Programs { get; set; }
    }
}
