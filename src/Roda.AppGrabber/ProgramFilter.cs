// Roda addition (new file, 11 Dec 2026). Licensed under the Apache License 2.0.
// What the Programs menu leaves out because it is not a program of its own: a text file opened in Notepad, a codec's
// settings panel (rundll32), a command that starts or stops a service, and the same program listed twice; with the
// helpers it left out already (Uninstall, Help, a web link; ProgramClassifier.IsHelper). Nothing is removed: the search
// still finds them, and the menu's edit mode lists them so any of them can be put back (kept) with a tick.
// Two files in %LOCALAPPDATA%\Roda: programs-left-out.txt (key, TAB, reason; what the last read left out, so the menu
// is right before the next read is done) and programs-kept.txt (what the user put back, one key a line).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ManagedShell.Common.Logging;

namespace Roda.AppGrabber
{
    public static class ProgramFilter
    {
        public const string Helper = "helper";
        public const string TextFile = "text";
        public const string Panel = "panel";
        public const string Command = "command";
        public const string Duplicate = "duplicate";

        // programs that only run or show what their arguments say: never compared by their own file
        private static readonly HashSet<string> Hosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
        {
            "rundll32.exe", "notepad.exe", "wordpad.exe", "write.exe", "mmc.exe", "cmd.exe", "powershell.exe", "pwsh.exe", "powershell_ise.exe",
            "net.exe", "net1.exe", "sc.exe", "explorer.exe", "control.exe", "wscript.exe", "cscript.exe", "mshta.exe", "msiexec.exe",
            "python.exe", "pythonw.exe", "java.exe", "javaw.exe", "chrome_proxy.exe", "msedge_proxy.exe", "steam.exe", "wsl.exe", "wslg.exe",
            "shutdown.exe", "taskkill.exe", "conhost.exe", "bash.exe", "mintty.exe", "dosbox.exe", "electron.exe", "node.exe", "update.exe",
            "roda.exe"   // 3910C: every web app is "Roda.exe /web-app <address>"
        };

        private static readonly HashSet<string> TextHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "notepad.exe", "wordpad.exe", "write.exe" };
        private static readonly HashSet<string> ServiceHosts = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "net.exe", "net1.exe", "sc.exe" };

        private static string FileName(string path)
        {
            try { return string.IsNullOrEmpty(path) ? "" : Path.GetFileName(path.Trim()); } catch { return ""; }
        }

        private static bool HasArguments(ApplicationInfo app) => !string.IsNullOrWhiteSpace(app.Arguments);

        /// <summary>True when the program only runs what its arguments say, so its own file says nothing about it.</summary>
        public static bool IsHost(string target) => Hosts.Contains(FileName(target));

        /// <summary>A desktop shortcut that runs one of Windows' commands ("Restart Windows"): not shown on top of the
        /// menu, where a slip of the mouse would run it.</summary>
        public static bool IsCommandShortcut(ApplicationInfo app)
        {
            if (app == null || app.IsStoreApp) return false;
            string exe = FileName(app.Target).ToLowerInvariant();
            return ServiceHosts.Contains(exe) || exe == "shutdown.exe" || exe == "taskkill.exe" || exe == "cmd.exe" && HasArguments(app);
        }

        /// <summary>The file a program starts, to tell that two entries are the same one; empty when unknown, or when
        /// the file says nothing (a host).</summary>
        public static string TargetKey(ApplicationInfo app)
        {
            if (app == null) return "";
            string target = (app.Target ?? "").Trim();
            if (target.Length == 0 || !app.IsStoreApp && IsHost(target)) return "";
            if (app.IsStoreApp) return target.ToLowerInvariant();
            try { target = Environment.ExpandEnvironmentVariables(target); } catch { }
            return target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? target.ToLowerInvariant() : "";
        }

        /// <summary>Why this entry alone is not a program, or null.</summary>
        public static string ReasonFor(ApplicationInfo app)
        {
            if (app == null || app.IsStoreApp) return null;
            if (app.IsHelper) return Helper;
            if (!HasArguments(app)) return null;
            string exe = FileName(app.Target);
            if (TextHosts.Contains(exe)) return TextFile;
            if (exe.Equals("rundll32.exe", StringComparison.OrdinalIgnoreCase)) return Panel;
            if (ServiceHosts.Contains(exe)) return Command;
            return null;
        }

        /// <summary>What is left out of the list, key -> reason; never what the user put back.</summary>
        public static Dictionary<string, string> Find(IEnumerable<ApplicationInfo> installed, ISet<string> kept)
        {
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            var real = new List<ApplicationInfo>();
            foreach (ApplicationInfo app in installed ?? Enumerable.Empty<ApplicationInfo>())
            {
                string key = app == null ? "" : ProgramSorter.KeyOf(app);
                if (key.Length == 0) continue;
                string reason = ReasonFor(app);
                if (reason == null) real.Add(app);
                else if (kept == null || !kept.Contains(key)) found[key] = reason;
            }

            foreach (var same in real.Where(a => TargetKey(a).Length > 0).GroupBy(TargetKey).Where(g => g.Count() > 1))
            {
                foreach (ApplicationInfo app in same.OrderBy(Plainness).ThenBy(a => a.Name.Length).ThenBy(a => a.Path, StringComparer.OrdinalIgnoreCase).Skip(1))
                {
                    string key = ProgramSorter.KeyOf(app);
                    if (kept == null || !kept.Contains(key)) found[key] = Duplicate;
                }
            }
            return found;
        }

        /// <summary>Lower for the entry that is the program itself: no arguments, a plain name, put there by the
        /// program's own installer (in a folder of its own).</summary>
        private static int Plainness(ApplicationInfo app)
        {
            string name = app.Name ?? "";
            int n = 0;
            if (HasArguments(app)) n += 8;
            if (name.Contains('(') || name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n += 4;
            if (ProgramFacts.StartMenuFolders(app.Path).Count == 0) n += 1;
            return n;
        }

        #region Files
        private static string LeftOutFile => ProgramSorter.FileInDataFolder("programs-left-out.txt");
        private static string KeptFile => ProgramSorter.FileInDataFolder("programs-kept.txt");

        public static Dictionary<string, string> ReadLeftOut()
        {
            var found = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (string line in ProgramSorter.ReadLines(LeftOutFile))
            {
                int tab = line.IndexOf('\t');
                if (tab > 0) found[line.Substring(0, tab)] = line.Substring(tab + 1);
            }
            return found;
        }

        public static void WriteLeftOut(IReadOnlyDictionary<string, string> found) =>
            ProgramSorter.WriteLines(LeftOutFile, found.OrderBy(f => f.Key, StringComparer.Ordinal).Select(f => f.Key + "\t" + f.Value));

        public static HashSet<string> ReadKept() => new HashSet<string>(ProgramSorter.ReadLines(KeptFile), StringComparer.Ordinal);

        public static void WriteKept(IEnumerable<string> kept) => ProgramSorter.WriteLines(KeptFile, kept.OrderBy(k => k, StringComparer.Ordinal));
        #endregion
    }
}
