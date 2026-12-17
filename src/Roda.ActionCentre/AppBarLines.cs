using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.ActionCentre
{
    /// <summary>A pinned program (the Programs list's Quick Launch category, 1621B), as the app bar sees it.</summary>
    public sealed class PinnedProgram
    {
        /// <summary>The host's own object for it (Roda: an AppGrabber ApplicationInfo).</summary>
        public object Source { get; set; }
        public string Name { get; set; }
        /// <summary>What it starts: the program file (or the shortcut's target), or a Store app's id.</summary>
        public string Target { get; set; }
        /// <summary>The file it was pinned as (a shortcut or a program file); empty for a Store app.</summary>
        public string Path { get; set; }
        public bool IsStoreApp { get; set; }
        /// <summary>An Android app from the Android room (2650A): a small green mark on its icon.</summary>
        public bool IsAndroid { get; set; }
        /// <summary>An ImageSource (object, so the logic stays free of WPF).</summary>
        public object Icon { get; set; }
    }

    /// <summary>An open window that a taskbar would show.</summary>
    public sealed class OpenWindow
    {
        public IntPtr Handle { get; set; }
        public string Title { get; set; }
        /// <summary>The program file of the window's process.</summary>
        public string ExePath { get; set; }
        /// <summary>A Store app's id (its windows belong to ApplicationFrameHost, so the file says nothing).</summary>
        public string AppId { get; set; }
        /// <summary>The program's name for a line of its own (file description, Store name, or the file name).</summary>
        public string ProgramName { get; set; }
        public object Icon { get; set; }
        /// <summary>The virtual desktop it is on (2195A), or null when Windows does not say.</summary>
        public Guid? DesktopId { get; set; }
        /// <summary>Shown on every desktop, itself or its whole program (2200A).</summary>
        public bool OnEveryDesktop { get; set; }
    }

    /// <summary>One line of the app bar: a program, pinned or open, with its windows under it (1816A).</summary>
    public sealed class ProgramLine
    {
        public string Key { get; set; }
        public string Name { get; set; }
        public object Icon { get; set; }
        /// <summary>Null for an open program that is not pinned.</summary>
        public PinnedProgram Pinned { get; set; }
        public List<OpenWindow> Windows { get; } = new List<OpenWindow>();
        public bool IsPinned => Pinned != null;
        public bool IsRunning => Windows.Count > 0;
        /// <summary>Its program file (for "Start" and "Pin" on an open program), or null.</summary>
        public string ExePath => Pinned == null ? Windows.Select(w => w.ExePath).FirstOrDefault(p => !string.IsNullOrEmpty(p)) : null;
        public string AppId => Pinned != null ? (Pinned.IsStoreApp ? Pinned.Target : null) : Windows.Select(w => w.AppId).FirstOrDefault(a => !string.IsNullOrEmpty(a));
    }

    /// <summary>
    /// The app bar's list (1798A, 1800A, 1816A, 1818A): the pinned programs first, in their order, each with its open
    /// windows; then the open programs that are not pinned, in the order their first window appeared. Windows of
    /// every screen (1818A). Pure logic.
    /// </summary>
    public static class AppBarLines
    {
        /// <summary>The program a window belongs to: its Store app id, or its program file.</summary>
        public static string KeyOf(OpenWindow w)
        {
            if (!string.IsNullOrEmpty(w.AppId)) return "app:" + w.AppId.ToLowerInvariant();
            if (!string.IsNullOrEmpty(w.ExePath)) return "exe:" + Normalise(w.ExePath);
            return "hwnd:" + w.Handle.ToInt64();
        }

        /// <summary>The program a pin starts: a Store app's id, else the shortcut's target or the pinned file itself
        /// when that is a program file. Null when neither names a program file (a pinned document or folder).</summary>
        public static string KeyOf(PinnedProgram p)
        {
            if (p.IsStoreApp) return string.IsNullOrEmpty(p.Target) ? null : "app:" + p.Target.ToLowerInvariant();
            foreach (string candidate in new[] { p.Target, p.Path })
            {
                if (string.IsNullOrEmpty(candidate)) continue;
                string expanded = Environment.ExpandEnvironmentVariables(candidate.Trim().Trim('"'));
                if (expanded.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) return "exe:" + Normalise(expanded);
            }
            return null;
        }

        /// <summary>A pin's saved program file that does not exist, looked for in the other Program Files folder.
        /// A shortcut read by a 32-bit program comes out as "Program Files (x86)" (Windows redirects it), so the
        /// Windows taskbar pins taken over earlier can name the wrong folder (found live, 6 Dec 2026: Chrome).
        /// Returns the path unchanged when it exists or no other one does.</summary>
        public static string FixProgramFiles(string path, Func<string, bool> exists, string programFiles64, string programFiles86)
        {
            if (string.IsNullOrEmpty(path) || exists(path)) return path;
            foreach ((string from, string to) in new[] { (programFiles86, programFiles64), (programFiles64, programFiles86) })
            {
                if (string.IsNullOrEmpty(from) || string.IsNullOrEmpty(to)) continue;
                string prefix = from.TrimEnd('\\') + "\\";
                if (!path.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                string other = to.TrimEnd('\\') + "\\" + path.Substring(prefix.Length);
                if (exists(other)) return other;
            }
            return path;
        }

        private static string Normalise(string path)
        {
            try { path = System.IO.Path.GetFullPath(path); }
            catch (Exception ex) when (ex is ArgumentException || ex is NotSupportedException || ex is System.IO.PathTooLongException) { }
            return path.ToLowerInvariant();
        }

        /// <summary>The windows the app bar lists (1845B): only this desktop's, unless "Show all desktops" is on. A window
        /// on every desktop is on this one too; one whose desktop Windows does not say is kept.</summary>
        public static List<OpenWindow> OnDesktop(IEnumerable<OpenWindow> windows, Guid? current, bool allDesktops)
        {
            if (allDesktops || current == null) return windows.ToList();
            return windows.Where(w => w.OnEveryDesktop || w.DesktopId == null || w.DesktopId == current).ToList();
        }

        /// <summary>The desktops a line's windows are on, in the order of the desktop list, for the icons beside the
        /// line (1824B); empty when it has no windows. Windows on every desktop are left out (they get the "all" mark).</summary>
        public static List<Guid> DesktopsOf(ProgramLine line, IList<Guid> order)
        {
            var ids = line.Windows.Where(w => !w.OnEveryDesktop && w.DesktopId.HasValue).Select(w => w.DesktopId.Value).Distinct().ToList();
            return ids.OrderBy(id => { int i = order?.IndexOf(id) ?? -1; return i < 0 ? int.MaxValue : i; }).ToList();
        }

        /// <param name="windows">In the order they first appeared.</param>
        public static List<ProgramLine> Build(IReadOnlyList<PinnedProgram> pinned, IReadOnlyList<OpenWindow> windows)
        {
            var lines = new List<ProgramLine>();
            var byKey = new Dictionary<string, ProgramLine>();

            foreach (PinnedProgram p in pinned)
            {
                string key = KeyOf(p);
                var line = new ProgramLine { Key = key ?? ("pin:" + lines.Count), Name = p.Name, Icon = p.Icon, Pinned = p };
                lines.Add(line);
                if (key != null && !byKey.ContainsKey(key)) byKey[key] = line;   // a second pin of the same program gets no windows
            }

            foreach (OpenWindow w in windows)
            {
                string key = KeyOf(w);
                if (!byKey.TryGetValue(key, out ProgramLine line))
                {
                    line = new ProgramLine { Key = key, Name = NameFor(w), Icon = w.Icon };
                    byKey[key] = line;
                    lines.Add(line);
                }
                if (line.Icon == null) line.Icon = w.Icon;
                line.Windows.Add(w);
            }
            return lines;
        }

        private static string NameFor(OpenWindow w)
        {
            if (!string.IsNullOrWhiteSpace(w.ProgramName)) return w.ProgramName.Trim();
            if (!string.IsNullOrEmpty(w.ExePath)) return System.IO.Path.GetFileNameWithoutExtension(w.ExePath);
            return string.IsNullOrEmpty(w.Title) ? "Program" : w.Title;
        }

        /// <summary>The window a click on a program line brings forward (1816A, 1817A): the one used last; one never
        /// used since Roda started counts as older than any used one, and among those the first listed wins.</summary>
        /// <param name="lastUsed">When each window was last in front (any increasing number), by handle.</param>
        public static OpenWindow PickWindow(ProgramLine line, IReadOnlyDictionary<IntPtr, long> lastUsed)
        {
            OpenWindow best = null;
            long bestAt = long.MinValue;
            foreach (OpenWindow w in line.Windows)
            {
                long at = lastUsed != null && lastUsed.TryGetValue(w.Handle, out long t) ? t : long.MinValue + 1;
                if (best == null || at > bestAt)
                {
                    best = w;
                    bestAt = at;
                }
            }
            return best;
        }

        /// <summary>What a click on a program line does (1817A): bring its window forward if it runs, else start it;
        /// with Shift (or a middle click) always start a new copy.</summary>
        public static ClickAction ClickOn(ProgramLine line, bool newCopy)
        {
            if (newCopy || !line.IsRunning) return line.IsPinned || line.ExePath != null || line.AppId != null ? ClickAction.Start : ClickAction.None;
            return ClickAction.BringForward;
        }
    }

    public enum ClickAction { None, Start, BringForward }
}
