// Roda addition (new file, 8 Dec 2026, 2386C 2387B). Licensed under the Apache License 2.0.
// Finds a program's entry in Windows' list of installed programs (the Uninstall keys), offline. The matching is pure
// (tested); reading the registry and running the uninstallers is ProgramUninstaller (desktop build only).
//
// A program matches an entry when the entry's name is the program's name, else when the program's file lies inside
// the entry's install folder (InstallLocation, or the folder of DisplayIcon); the deepest folder wins. An entry that
// belongs to a larger package (Skype for Business inside Office) is one whose name has nothing in common with the
// program's and whose folder holds other programs too: uninstalling it would remove them all, so the menu says so and
// offers to hide the program instead.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.AppGrabber
{
    /// <summary>One entry of Windows' Uninstall keys.</summary>
    public sealed class UninstallEntry
    {
        public string KeyName { get; init; }
        public string DisplayName { get; init; }
        public string Publisher { get; init; }
        public string UninstallString { get; init; }
        public string InstallLocation { get; init; }
        public string DisplayIcon { get; init; }
        /// <summary>A Windows installer package (WindowsInstaller=1): removed with msiexec, quietly.</summary>
        public bool IsMsi { get; init; }
        /// <summary>Installed for this account only: the entry is in the user's own part of the registry.</summary>
        public bool OfUser { get; init; }

        /// <summary>The folders the entry's program lives in: its install folder and its icon's folder.</summary>
        public IEnumerable<string> Folders()
        {
            string location = UninstallFinder.CleanPath(InstallLocation);
            if (!string.IsNullOrEmpty(location) && !UninstallFinder.IsTooBroad(location)) yield return UninstallFinder.WithSlash(location);
            string icon = UninstallFinder.CleanPath(DisplayIcon);
            if (!string.IsNullOrEmpty(icon))
            {
                string folder = null;
                try { folder = Path.GetDirectoryName(icon); } catch { }
                if (!string.IsNullOrEmpty(folder) && !UninstallFinder.IsSystemFolder(folder) && !UninstallFinder.IsTooBroad(folder)) yield return UninstallFinder.WithSlash(folder);
            }
        }

        public override string ToString() => DisplayName;
    }

    /// <summary>What was found for one program.</summary>
    public sealed class UninstallMatch
    {
        public UninstallEntry Entry { get; init; }
        /// <summary>The entry is a larger package that holds other programs too (2386C).</summary>
        public bool IsPartOfPackage { get; init; }
        /// <summary>The other programs in that package (names), for the message.</summary>
        public IReadOnlyList<string> OtherPrograms { get; init; } = Array.Empty<string>();
    }

    public static class UninstallFinder
    {
        /// <summary>The entry of a desktop program, or null. Store apps have no entry here (they are removed as
        /// packages).</summary>
        public static UninstallMatch Find(ApplicationInfo app, IReadOnlyList<UninstallEntry> entries, IEnumerable<ApplicationInfo> allPrograms)
        {
            if (app == null || app.IsStoreApp || entries == null) return null;
            string name = (app.Name ?? "").Trim();

            UninstallEntry byName = entries.FirstOrDefault(e => string.Equals((e.DisplayName ?? "").Trim(), name, StringComparison.OrdinalIgnoreCase));
            if (byName != null) return new UninstallMatch { Entry = byName };

            string file = CleanPath(string.IsNullOrEmpty(app.Target) ? app.Path : app.Target);
            if (string.IsNullOrEmpty(file)) return null;

            UninstallEntry best = null;
            int bestLength = 0;
            foreach (UninstallEntry e in entries)
            {
                foreach (string folder in e.Folders())
                {
                    if (folder.Length > bestLength && file.StartsWith(folder, StringComparison.OrdinalIgnoreCase))
                    {
                        best = e;
                        bestLength = folder.Length;
                    }
                }
            }
            if (best == null) return null;
            if (NamesRelated(name, best.DisplayName)) return new UninstallMatch { Entry = best };

            // a package when its folder holds other programs too
            var others = new List<string>();
            var folders = best.Folders().ToList();
            foreach (ApplicationInfo other in allPrograms ?? Enumerable.Empty<ApplicationInfo>())
            {
                if (other == null || other.IsHelper || other.IsStoreApp || ReferenceEquals(other, app)) continue;
                if (string.Equals(other.Name, app.Name, StringComparison.OrdinalIgnoreCase)) continue;
                string otherFile = CleanPath(string.IsNullOrEmpty(other.Target) ? other.Path : other.Target);
                if (string.IsNullOrEmpty(otherFile)) continue;
                if (folders.Any(f => otherFile.StartsWith(f, StringComparison.OrdinalIgnoreCase)) && !others.Contains(other.Name, StringComparer.OrdinalIgnoreCase))
                    others.Add(other.Name);
            }
            others.Sort(StringComparer.CurrentCultureIgnoreCase);
            return new UninstallMatch { Entry = best, IsPartOfPackage = others.Count > 0, OtherPrograms = others };
        }

        private static readonly string[] Filler = { "microsoft", "the", "for", "and", "of", "x64", "x86", "64-bit", "32-bit", "bit" };

        /// <summary>True when the two names share a real word ("Git Bash" and "Git"; not "Skype for Business" and
        /// "Microsoft 365 Apps for enterprise").</summary>
        public static bool NamesRelated(string a, string b)
        {
            var wa = Words(a);
            var wb = Words(b);
            return wa.Count > 0 && wb.Count > 0 && wa.Overlaps(wb);
        }

        private static HashSet<string> Words(string s)
        {
            var words = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string w in (s ?? "").Split(new[] { ' ', '-', '(', ')', '.', ',', '_' }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (w.Length < 2 || Filler.Contains(w, StringComparer.OrdinalIgnoreCase) || w.All(c => char.IsDigit(c) || c == '.')) continue;
                words.Add(w);
            }
            return words;
        }

        /// <summary>A path from the registry without quotes, icon index (",0") or environment variables.</summary>
        public static string CleanPath(string value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            string s = value.Trim().Trim('"');
            int comma = s.LastIndexOf(',');
            if (comma > 0 && comma > s.LastIndexOf('\\') && int.TryParse(s.Substring(comma + 1).Trim(), out _)) s = s.Substring(0, comma);
            s = s.Trim().Trim('"');
            try { s = Environment.ExpandEnvironmentVariables(s); } catch { }
            return s.Length == 0 ? null : s;
        }

        public static string WithSlash(string folder) => folder.EndsWith("\\") ? folder : folder + "\\";

        /// <summary>Windows' own folders: an icon kept there (msiexec.exe, shell32.dll) says nothing about where a
        /// program lives.</summary>
        public static bool IsSystemFolder(string folder)
        {
            string windows = Environment.GetFolderPath(Environment.SpecialFolder.Windows);
            return !string.IsNullOrEmpty(windows) && WithSlash(folder).StartsWith(WithSlash(windows), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>A folder that holds many programs (a drive, Program Files, AppData...): an entry naming it as its
        /// install folder would match every program in it, so it is not used.</summary>
        public static bool IsTooBroad(string folder)
        {
            string f = WithSlash(folder.Trim());
            if (f.Length <= 3) return true;
            foreach (var special in new[]
            {
                Environment.SpecialFolder.ProgramFiles, Environment.SpecialFolder.ProgramFilesX86, Environment.SpecialFolder.CommonProgramFiles,
                Environment.SpecialFolder.CommonProgramFilesX86, Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolder.ApplicationData,
                Environment.SpecialFolder.CommonApplicationData, Environment.SpecialFolder.UserProfile
            })
            {
                string root = Environment.GetFolderPath(special);
                if (!string.IsNullOrEmpty(root) && string.Equals(f, WithSlash(root), StringComparison.OrdinalIgnoreCase)) return true;
            }
            string programs = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
            return !string.IsNullOrEmpty(programs) && string.Equals(f, WithSlash(Path.Combine(programs, "Programs")), StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Splits an UninstallString into the program and its arguments: a quoted program, else the longest
        /// start ending in ".exe" that exists (<paramref name="exists"/>), else the first word.</summary>
        public static (string File, string Arguments) SplitCommand(string command, Func<string, bool> exists = null)
        {
            if (string.IsNullOrWhiteSpace(command)) return (null, "");
            string s = command.Trim();
            if (s.StartsWith("\""))
            {
                int close = s.IndexOf('"', 1);
                if (close > 0) return (s.Substring(1, close - 1), s.Substring(close + 1).Trim());
                return (s.Trim('"'), "");
            }

            exists ??= File.Exists;
            int at = 0;
            (string, string)? found = null;
            while ((at = s.IndexOf(".exe", at, StringComparison.OrdinalIgnoreCase)) >= 0)
            {
                int end = at + 4;
                if (end == s.Length || s[end] == ' ')
                {
                    string file = s.Substring(0, end);
                    if (found == null || exists(file)) found = (file, s.Substring(end).Trim());
                    if (exists(file)) return found.Value;
                }
                at = end;
            }
            if (found != null) return found.Value;
            int space = s.IndexOf(' ');
            return space > 0 ? (s.Substring(0, space), s.Substring(space + 1).Trim()) : (s, "");
        }

        /// <summary>The product code ({...}) of a Windows installer entry: its key name, or the code in its
        /// UninstallString ("MsiExec.exe /X{...}").</summary>
        public static string ProductCodeOf(UninstallEntry entry)
        {
            if (entry == null) return null;
            if (IsGuid(entry.KeyName)) return entry.KeyName;
            string u = entry.UninstallString ?? "";
            int open = u.IndexOf('{');
            int close = open >= 0 ? u.IndexOf('}', open) : -1;
            if (open >= 0 && close > open && IsGuid(u.Substring(open, close - open + 1))) return u.Substring(open, close - open + 1);
            return null;
        }

        private static bool IsGuid(string s) => !string.IsNullOrEmpty(s) && s.StartsWith("{") && s.EndsWith("}") && Guid.TryParse(s, out _);
    }
}
