// Roda addition (new file, 11 Dec 2026). Licensed under the Apache License 2.0.
// The icons on top of the Programs menu: the programs the user pinned to Windows' taskbar, then the ones on his own
// desktop (not the desktop all users share: installers fill that one), then what he put there himself in the menu's
// edit mode. Read from Windows each time they change; Roda never changes the taskbar or the desktop. What the edit mode
// adds or takes away is kept in %LOCALAPPDATA%\Roda\programs-top.txt: "+" or "-", TAB, the program's key.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using ManagedShell.Common.Logging;

namespace Roda.AppGrabber
{
    /// <summary>What the edit mode added to the top of the menu (in order) and took away from it.</summary>
    public sealed class TopChoices
    {
        public List<string> Added { get; } = new List<string>();
        public HashSet<string> Removed { get; } = new HashSet<string>(StringComparer.Ordinal);

        public void Add(string key)
        {
            Removed.Remove(key);
            if (!Added.Contains(key)) Added.Add(key);
        }

        public void Remove(string key)
        {
            Added.Remove(key);
            Removed.Add(key);
        }

        private static string TopFile => ProgramSorter.FileInDataFolder("programs-top.txt");

        public static TopChoices Read()
        {
            var choices = new TopChoices();
            foreach (string line in ProgramSorter.ReadLines(TopFile))
            {
                if (line.StartsWith("+\t", StringComparison.Ordinal)) choices.Add(line.Substring(2));
                else if (line.StartsWith("-\t", StringComparison.Ordinal)) choices.Removed.Add(line.Substring(2));
            }
            return choices;
        }

        public void Save() => ProgramSorter.WriteLines(TopFile, Added.Select(k => "+\t" + k).Concat(Removed.OrderBy(k => k, StringComparer.Ordinal).Select(k => "-\t" + k)));
    }

    public static class TopPrograms
    {
        /// <summary>The programs on top of the menu, each once. A pinned shortcut is shown as the menu's own entry for
        /// that program when there is one, so the menu can leave it out of its group.</summary>
        public static List<ApplicationInfo> Choose(IEnumerable<ApplicationInfo> taskbar, IEnumerable<ApplicationInfo> desktop,
            IReadOnlyList<ApplicationInfo> menu, TopChoices choices)
        {
            var top = new List<ApplicationInfo>();
            var keys = new HashSet<string>(StringComparer.Ordinal);

            void Take(ApplicationInfo pin)
            {
                if (pin == null || pin.IsHelper || ProgramFilter.IsCommandShortcut(pin) || ProgramFilter.ReasonFor(pin) != null) return;
                ApplicationInfo entry = MatchIn(pin, menu) ?? pin;
                string key = ProgramSorter.KeyOf(entry);
                if (key.Length == 0 || entry.IsHidden || choices.Removed.Contains(key) || choices.Removed.Contains(ProgramSorter.KeyOf(pin))) return;
                if (keys.Add(key) && !top.Any(t => SameProgram(t, entry))) top.Add(entry);
            }

            foreach (ApplicationInfo pin in taskbar) Take(pin);
            foreach (ApplicationInfo pin in desktop.OrderBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)) Take(pin);
            foreach (string key in choices.Added)
            {
                ApplicationInfo entry = menu.FirstOrDefault(a => ProgramSorter.KeyOf(a) == key);
                if (!ReferenceEquals(entry, null) && !entry.IsHidden && keys.Add(key)) top.Add(entry);
            }
            return top;
        }

#if !RODAPE
        private const int MostUsedShown = 6;

        /// <summary>4320A: the programs started most, the most started first; none that was never started or is uninstalled.</summary>
        public static List<ApplicationInfo> MostUsed(IEnumerable<ApplicationInfo> programs, Func<ApplicationInfo, int> count) =>
            programs.Where(a => count(a) > 0)
                .OrderByDescending(count)
                .ThenBy(a => a.Name, StringComparer.CurrentCultureIgnoreCase)
                .Where(a => !ProgramUninstaller.IsGone(a))
                .Take(MostUsedShown)
                .ToList();
#endif

        private static bool SameProgram(ApplicationInfo a, ApplicationInfo b)
        {
            string t = ProgramFilter.TargetKey(a);
            return t.Length > 0 && t == ProgramFilter.TargetKey(b) && string.Equals(a.Name, b.Name, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The menu's entry for a pinned shortcut: the one that starts the same file (the one of the same name
        /// first); for a shortcut whose file says nothing (File Explorer, a web app), the one of the same name.</summary>
        public static ApplicationInfo MatchIn(ApplicationInfo pin, IReadOnlyList<ApplicationInfo> menu)
        {
            string name = pin.Name ?? "";
            string target = ProgramFilter.TargetKey(pin);
            if (target.Length == 0)
                return menu.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.CurrentCultureIgnoreCase));
            var same = menu.Where(a => ProgramFilter.TargetKey(a) == target).ToList();
            return same.FirstOrDefault(a => string.Equals(a.Name, name, StringComparison.CurrentCultureIgnoreCase))
                   ?? same.OrderBy(a => (a.Name ?? "").Length).FirstOrDefault();
        }
    }

    /// <summary>Windows' own pins and the user's desktop, read in the background and again when they change. One for all
    /// of Roda's menus. Desktop build only.</summary>
    public static class WindowsPins
    {
        private static readonly object _lock = new object();
        private static readonly List<FileSystemWatcher> _watchers = new List<FileSystemWatcher>();
        private static Timer _timer;
        private static bool _started;

        public static IReadOnlyList<ApplicationInfo> Taskbar { get; private set; } = new List<ApplicationInfo>();
        public static IReadOnlyList<ApplicationInfo> Desktop { get; private set; } = new List<ApplicationInfo>();
        public static bool IsRead { get; private set; }

        /// <summary>Raised on a background thread, after each read.</summary>
        public static event EventHandler Changed;

        private static string TaskbarFolder => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
            @"Microsoft\Internet Explorer\Quick Launch\User Pinned\TaskBar");
        private static string DesktopFolder => Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);

        public static void Start()
        {
            lock (_lock)
            {
                if (_started) return;
                _started = true;
                _timer = new Timer(_ => Read(), null, Timeout.Infinite, Timeout.Infinite);
                foreach (string folder in new[] { TaskbarFolder, DesktopFolder })
                {
                    try
                    {
                        if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) continue;
                        var w = new FileSystemWatcher(folder) { NotifyFilter = NotifyFilters.FileName | NotifyFilters.LastWrite };
                        w.Created += (s, e) => Soon();
                        w.Deleted += (s, e) => Soon();
                        w.Renamed += (s, e) => Soon();
                        w.Changed += (s, e) => Soon();
                        w.EnableRaisingEvents = true;
                        _watchers.Add(w);
                    }
                    catch (Exception ex)
                    {
                        ShellLogger.Warning($"WindowsPins: could not watch {folder}: {ex.Message}");
                    }
                }
            }
            Read();
        }

        private static void Soon() => _timer?.Change(1000, Timeout.Infinite);

        private static void Read()
        {
            var thread = new Thread(() =>
            {
                try
                {
                    Taskbar = InTaskbarOrder(Shortcuts(TaskbarFolder));
                    Desktop = Shortcuts(DesktopFolder);
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"WindowsPins: could not read the pinned programs: {ex.Message}");
                }
                IsRead = true;
                try { Changed?.Invoke(null, EventArgs.Empty); }
                catch (Exception ex) { ShellLogger.Warning($"WindowsPins: {ex}"); }
            }) { IsBackground = true, Name = "Roda pinned programs" };
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        private static List<ApplicationInfo> Shortcuts(string folder)
        {
            var found = new List<ApplicationInfo>();
            if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return found;
            foreach (string file in Directory.GetFiles(folder))
            {
                string ext = Path.GetExtension(file).ToLowerInvariant();
                if (ext != ".lnk" && ext != ".appref-ms" && ext != ".exe") continue;
                // the name from the file: the shell's display name may be localised or carry a "- Shortcut" ending
                ApplicationInfo app = AppGrabberService.PathToApp(file, Path.GetFileNameWithoutExtension(file), false, true);
                if (!ReferenceEquals(app, null)) found.Add(app);
            }
            return found;
        }

        /// <summary>The order on the taskbar: Windows keeps it in a block of binary data that holds each shortcut's file
        /// name; what cannot be found there comes last, A to Z.</summary>
        private static List<ApplicationInfo> InTaskbarOrder(List<ApplicationInfo> pins)
        {
            byte[] data = null;
            try
            {
                using (var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\Taskband"))
                    data = key?.GetValue("Favorites") as byte[];
            }
            catch (Exception ex) { ShellLogger.Debug($"WindowsPins: no taskbar order: {ex.Message}"); }
            return pins.OrderBy(p => Place(data, Path.GetFileName(p.Path))).ThenBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        /// <summary>Where a name stands in the data, as two-byte text; int.MaxValue when it does not.</summary>
        public static int Place(byte[] data, string name)
        {
            if (data == null || string.IsNullOrEmpty(name)) return int.MaxValue;
            int at = data.AsSpan().IndexOf(Encoding.Unicode.GetBytes(name));
            return at < 0 ? int.MaxValue : at;
        }
    }
}
