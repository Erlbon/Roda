// Roda addition (new file, 16 Dec 2026, card 878). Licensed under the Apache License 2.0.
// How often each program is started, to rank the search results (the idea is Open-Shell's, which reads the same Windows
// counts). Roda's own count is kept in %LOCALAPPDATA%\Roda\programs-used.txt: the count, TAB, the program's key. It is
// counted where Roda starts a program (AppGrabberService). Added to it is what Windows counted itself (UserAssist).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using ManagedShell.Common.Logging;
using Microsoft.Win32;

namespace Roda.AppGrabber
{
    public static class LaunchCounts
    {
        private static readonly object _lock = new object();
        private static Dictionary<string, int> _own;
        private static string _ownFile;

        private static string UsedFile => ProgramSorter.FileInDataFolder("programs-used.txt");

        private static Dictionary<string, int> Own()
        {
            string file = UsedFile;
            if (_own != null && _ownFile == file) return _own;
            _own = new Dictionary<string, int>(StringComparer.Ordinal);
            _ownFile = file;
            foreach (string line in ProgramSorter.ReadLines(file))
            {
                int tab = line.IndexOf('\t');
                if (tab > 0 && int.TryParse(line.Substring(0, tab), out int n)) _own[line.Substring(tab + 1)] = n;
            }
            return _own;
        }

        /// <summary>Counts one start of the program.</summary>
        public static void Record(ApplicationInfo app)
        {
            string key = app == null ? "" : ProgramSorter.KeyOf(app);
            if (key.Length == 0) return;
            lock (_lock)
            {
                Dictionary<string, int> own = Own();
                own[key] = (own.TryGetValue(key, out int n) ? n : 0) + 1;
                ProgramSorter.WriteLines(UsedFile, own.OrderByDescending(p => p.Value).ThenBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value + "\t" + p.Key));
            }
        }

        /// <summary>Roda's own starts of the program.</summary>
        internal static int OwnCount(ApplicationInfo app)
        {
            lock (_lock) return Own().TryGetValue(ProgramSorter.KeyOf(app), out int n) ? n : 0;
        }

        /// <summary>Roda's starts plus Windows' own count: what the search ranks by, most started first.</summary>
        public static int Count(ApplicationInfo app) => app == null ? 0 : OwnCount(app) + UserAssistCounts.CountFor(app);
    }

    /// <summary>1629B: what was picked for the letters typed in the search boxes, kept in %LOCALAPPDATA%\Roda\search-picks.txt
    /// (the letters, TAB, the program's key; newest first, at most Max lines). Only programs are learnt, so the letters
    /// are the start of words in a program's name. The rule: of the programs that match what is typed, the one picked
    /// most recently for letters related to it (one is the start of the other) goes first, then the older picks.
    /// Delete the file to forget.</summary>
    public static class SearchPicks
    {
        internal const int Max = 100;
        private static readonly object _lock = new object();

        private static string PicksFile => ProgramSorter.FileInDataFolder("search-picks.txt");

        // Read each time (a few lines), so a deleted file is forgotten at once.
        private static List<(string Typed, string Key)> Picks()
        {
            var picks = new List<(string, string)>();
            foreach (string line in ProgramSorter.ReadLines(PicksFile))
            {
                int tab = line.IndexOf('\t');
                if (tab > 0) picks.Add((line.Substring(0, tab), line.Substring(tab + 1)));
            }
            return picks;
        }

        private static string Normal(string typed) => (typed ?? "").Trim().ToLowerInvariant();

        /// <summary>The program was picked for these letters.</summary>
        public static void Record(string typed, ApplicationInfo app)
        {
            typed = Normal(typed);
            string key = app == null ? "" : ProgramSorter.KeyOf(app);
            if (typed.Length == 0 || key.Length == 0) return;
            lock (_lock)
            {
                List<(string Typed, string Key)> picks = Picks();
                picks.RemoveAll(p => p.Typed == typed);
                picks.Insert(0, (typed, key));
                if (picks.Count > Max) picks.RemoveRange(Max, picks.Count - Max);
                ProgramSorter.WriteLines(PicksFile, picks.Select(p => p.Typed + "\t" + p.Key));
            }
        }

        /// <summary>The keys of the programs picked for letters related to these, the most recent first.</summary>
        public static List<string> PickedFor(string typed)
        {
            typed = Normal(typed);
            if (typed.Length == 0) return new List<string>();
            lock (_lock)
            {
                return Picks().Where(p => p.Typed.StartsWith(typed, StringComparison.Ordinal) || typed.StartsWith(p.Typed, StringComparison.Ordinal))
                    .Select(p => p.Key).Distinct().ToList();
            }
        }
    }

    /// <summary>What Windows counted: the UserAssist lists under the user's Explorer key (one for programs, one for
    /// shortcuts). A value's name is ROT13 text, a path that may start with a known folder's id; its data holds the number
    /// of starts at byte 4. Some PCs keep few of these (Windows 11 may have tracking switched off), so this only adds to
    /// Roda's own count.</summary>
    public static class UserAssistCounts
    {
        private const string Root = @"Software\Microsoft\Windows\CurrentVersion\Explorer\UserAssist\";
        private static readonly string[] Lists = { "{CEBFF5CD-ACE2-4F4F-9178-9926F41749EA}", "{F4E57C4B-2036-45F0-A9AB-443BCFE33D9F}" };
        private static readonly TimeSpan Fresh = TimeSpan.FromMinutes(5);
        private static readonly object _lock = new object();
        private static Dictionary<string, int> _counts;
        private static DateTime _readAt;

        /// <summary>Windows' count of starts of the program: the largest of what it counted for the shortcut, the file the
        /// shortcut starts and the Store app's id (one start can be counted under both the shortcut and the file).</summary>
        public static int CountFor(ApplicationInfo app) => CountFor(app, Counts());

        internal static int CountFor(ApplicationInfo app, Dictionary<string, int> counts)
        {
            int best = 0;
            // 4320A: the count of a file many entries share (Roda.exe for every web app, mmc.exe) is not the entry's own
            foreach (string key in new[] { app.Path, ProgramFilter.IsHost(app.Target) ? null : app.Target })
            {
                if (string.IsNullOrEmpty(key)) continue;
                if (counts.TryGetValue(key.Trim().ToLowerInvariant(), out int n)) best = Math.Max(best, n);
            }
            return best;
        }

        private static Dictionary<string, int> Counts()
        {
            lock (_lock)
            {
                if (_counts == null || DateTime.UtcNow - _readAt > Fresh)
                {
                    _counts = Read();
                    _readAt = DateTime.UtcNow;
                }
                return _counts;
            }
        }

        private static Dictionary<string, int> Read()
        {
            var counts = new Dictionary<string, int>(StringComparer.Ordinal);
            var folders = new Dictionary<Guid, string>();
            Func<Guid, string> knownFolder = id =>
            {
                if (!folders.TryGetValue(id, out string path)) folders[id] = path = KnownFolder(id);
                return path;
            };
            try
            {
                foreach (string list in Lists)
                {
                    using (RegistryKey key = Registry.CurrentUser.OpenSubKey(Root + list + @"\Count"))
                    {
                        if (key == null) continue;
                        foreach (string name in key.GetValueNames())
                        {
                            if (!TryParse(name, key.GetValue(name) as byte[], knownFolder, out string path, out int runs)) continue;
                            counts[path] = counts.TryGetValue(path, out int before) ? Math.Max(before, runs) : runs;
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"UserAssistCounts: could not read Windows' launch counts: {ex.Message}");
            }
            return counts;
        }

        /// <summary>One value: the path in lower case (a leading known-folder id replaced by the folder) and the number of
        /// starts. False for a value that is not a start count (too short) or has none, or whose folder is unknown.</summary>
        internal static bool TryParse(string rot13Name, byte[] data, Func<Guid, string> knownFolder, out string path, out int runs)
        {
            path = null;
            runs = 0;
            if (string.IsNullOrEmpty(rot13Name) || data == null || data.Length < 72) return false;
            uint count = BitConverter.ToUInt32(data, 4);
            if (count == 0) return false;
            runs = (int)Math.Min(count, int.MaxValue);
            string name = Rot13(rot13Name);
            if (name.Length > 39 && name[0] == '{' && name[37] == '}' && name[38] == '\\')
            {
                if (!Guid.TryParse(name.Substring(0, 38), out Guid id)) return false;
                string folder = knownFolder(id);
                if (string.IsNullOrEmpty(folder)) return false;
                name = Path.Combine(folder, name.Substring(39));
            }
            path = name.ToLowerInvariant();
            return true;
        }

        internal static string Rot13(string text)
        {
            var letters = text.ToCharArray();
            for (int i = 0; i < letters.Length; i++)
            {
                char c = letters[i];
                if (c >= 'a' && c <= 'z') letters[i] = (char)('a' + (c - 'a' + 13) % 26);
                else if (c >= 'A' && c <= 'Z') letters[i] = (char)('A' + (c - 'A' + 13) % 26);
            }
            return new string(letters);
        }

        [DllImport("shell32.dll")]
        private static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token,
            [MarshalAs(UnmanagedType.LPWStr)] out string path);

        private static string KnownFolder(Guid id) => SHGetKnownFolderPath(id, 0, IntPtr.Zero, out string path) == 0 ? path : null;
    }
}
