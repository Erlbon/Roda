using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using Roda.Places;

namespace Roda.ActionCentre
{
    /// <summary>One entry in Windows' startup places (2503C).</summary>
    public sealed class StartupEntry
    {
        public string Key { get; init; }
        public string Name { get; init; }
        public string Location { get; init; }
        public string Command { get; init; }
        public bool IsRegistry { get; init; }
        public bool IsMachine { get; init; }
        public string RegistryValueName { get; init; }
        public string FilePath { get; init; }
    }

    /// <summary>Spoke-Vigil's verdict on a new startup entry (3225B): "Suspicious", "LookAtThis" or "LooksFine", with its reasons.</summary>
    public sealed class StartupJudgement
    {
        public string Mark { get; init; }
        public string Reason { get; init; }
    }

    /// <summary>
    /// Pure baseline-and-diff state for the startup-places watcher (2503C). Kept free of Registry/IO so tests can
    /// verify it deterministically without touching the machine.
    /// </summary>
    public sealed class StartupDiff
    {
        private readonly HashSet<string> _seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private bool _seeded;

        public bool IsSeeded => _seeded;

        public void Seed(IEnumerable<StartupEntry> baseline)
        {
            _seen.Clear();
            if (baseline != null)
            {
                foreach (var e in baseline)
                {
                    if (!string.IsNullOrEmpty(e?.Key)) _seen.Add(e.Key);
                }
            }
            _seeded = true;
        }

        public List<StartupEntry> FindNew(IEnumerable<StartupEntry> current)
        {
            var added = new List<StartupEntry>();
            if (current == null) return added;
            if (!_seeded)
            {
                Seed(current);
                return added;
            }
            foreach (var e in current)
            {
                if (e != null && !string.IsNullOrEmpty(e.Key) && _seen.Add(e.Key))
                    added.Add(e);
            }
            return added;
        }

        /// <summary>Extracts the executable or target path from a Run command line (quoted or unquoted).</summary>
        public static string ExtractExecutablePath(string command)
        {
            if (string.IsNullOrWhiteSpace(command)) return null;
            string s = Environment.ExpandEnvironmentVariables(command.Trim());
            if (s.StartsWith("\""))
            {
                int end = s.IndexOf('"', 1);
                return end > 1 ? s.Substring(1, end - 1) : s.Trim('"');
            }
            // Unquoted: try progressively shorter prefixes ending at spaces when a file exists, else first token.
            int space = s.IndexOf(' ');
            if (space < 0) return s;
            for (int i = s.Length; i > 0; i = s.LastIndexOf(' ', i - 1))
            {
                string cand = s.Substring(0, i);
                if (File.Exists(cand)) return cand;
            }
            return s.Substring(0, space);
        }
    }

    /// <summary>Reads Windows' standard Run keys and Startup folders (read-only).</summary>
    public static class StartupSnapshot
    {
        public const string RunSubKey = @"Software\Microsoft\Windows\CurrentVersion\Run";

        public static List<StartupEntry> ReadLive()
        {
            var list = new List<StartupEntry>();
            ReadRunKey(Registry.CurrentUser, isMachine: false, "Current user Run", list);
            ReadRunKey(Registry.LocalMachine, isMachine: true, "All users Run", list);
            ReadFolder(Environment.GetFolderPath(Environment.SpecialFolder.Startup), isMachine: false, "User Startup folder", list);
            ReadFolder(Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup), isMachine: true, "All users Startup folder", list);
            return list;
        }

        private static void ReadRunKey(RegistryKey root, bool isMachine, string label, List<StartupEntry> list)
        {
            try
            {
                using var key = root.OpenSubKey(RunSubKey, writable: false);
                if (key == null) return;
                string prefix = isMachine ? "HKLM\\Run:" : "HKCU\\Run:";
                foreach (string name in key.GetValueNames())
                {
                    string cmd = key.GetValue(name)?.ToString() ?? "";
                    list.Add(new StartupEntry
                    {
                        Key = prefix + name + "=" + cmd,
                        Name = string.IsNullOrEmpty(name) ? "(default)" : name,
                        Location = label,
                        Command = cmd,
                        IsRegistry = true,
                        IsMachine = isMachine,
                        RegistryValueName = name,
                    });
                }
            }
            catch { }
        }

        private static void ReadFolder(string folder, bool isMachine, string label, List<StartupEntry> list)
        {
            if (string.IsNullOrWhiteSpace(folder) || !Directory.Exists(folder)) return;
            try
            {
                string prefix = isMachine ? "CommonStartup:" : "UserStartup:";
                foreach (string file in Directory.EnumerateFiles(folder))
                {
                    string name = Path.GetFileName(file);
                    if (name.Equals("desktop.ini", StringComparison.OrdinalIgnoreCase)) continue;
                    list.Add(new StartupEntry
                    {
                        Key = prefix + file,
                        Name = Path.GetFileNameWithoutExtension(file),
                        Location = label,
                        Command = file,
                        IsRegistry = false,
                        IsMachine = isMachine,
                        FilePath = file,
                    });
                }
            }
            catch { }
        }
    }

    /// <summary>Reversible quarantine for startup entries ("Turn off, which can be undone", 2503C).</summary>
    public static class StartupQuarantine
    {
        public static string QuarantineFolder => RodaFolder.InLocalData("StartupQuarantine");

        public static void ShowInFolder(StartupEntry entry)
        {
            if (entry == null) return;
            try
            {
                string target = entry.IsRegistry ? StartupDiff.ExtractExecutablePath(entry.Command) : entry.FilePath;
                if (!string.IsNullOrEmpty(target) && File.Exists(target))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{target}\"") { UseShellExecute = true });
                    return;
                }
                string folder = !string.IsNullOrEmpty(target) ? Path.GetDirectoryName(target) : null;
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder))
                    folder = Environment.GetFolderPath(entry.IsMachine ? Environment.SpecialFolder.CommonStartup : Environment.SpecialFolder.Startup);
                if (!string.IsNullOrEmpty(folder) && Directory.Exists(folder))
                    Process.Start(new ProcessStartInfo("explorer.exe", $"\"{folder}\"") { UseShellExecute = true });
            }
            catch { }
        }
    }
}
