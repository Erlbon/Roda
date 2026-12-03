// Roda addition (3 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// RodaPE runs from the PE's RAM disk (X:), so %LOCALAPPDATA%\Roda\settings.json there is the copy the build baked in,
// and every change made in Roda Settings was lost at the next boot. The Ianitor stick is the one place that survives
// a reboot, so the PE build keeps a second copy of settings.json on it:
//   <stick>\ianitorpe\roda\settings.json
// The stick is found by the same rule as Ianitor's boot scripts (ianitor-override.ps1, the panel's Find-Stick): a ready,
// non-network, non-CD drive holding \ianitorpe\stick.id or \w11ppi\stick.id, never the PE's own system drive, C: last.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using ManagedShell.Common.Logging;

namespace CairoDesktop.Common
{
    public static class RodaStick
    {
        public sealed class DriveEntry
        {
            public string Root { get; set; }        // "E:\"
            public DriveType Type { get; set; }
            public bool IsReady { get; set; }
        }

        /// <summary>The stick's root ("E:\"), or null. <paramref name="fileExists"/> is File.Exists in normal use.</summary>
        public static string FindStickRoot(IEnumerable<DriveEntry> drives, string systemRoot, Func<string, bool> fileExists)
        {
            string sysLetter = string.IsNullOrEmpty(systemRoot) ? "" : systemRoot.Substring(0, 1).ToUpperInvariant();
            var list = (drives ?? Enumerable.Empty<DriveEntry>()).Where(d => d != null && !string.IsNullOrEmpty(d.Root)).ToList();
            var ordered = list.Where(d => !IsC(d)).Concat(list.Where(IsC));
            foreach (var d in ordered)
            {
                try
                {
                    string letter = d.Root.Substring(0, 1).ToUpperInvariant();
                    if (letter == sysLetter || letter == "X") continue;
                    if (d.Type == DriveType.Network || d.Type == DriveType.CDRom || !d.IsReady) continue;
                    if (fileExists(Path.Combine(d.Root, "ianitorpe", "stick.id")) || fileExists(Path.Combine(d.Root, "w11ppi", "stick.id")))
                        return d.Root;
                }
                catch
                {
                    // a drive that cannot be asked is not the stick
                }
            }
            return null;
        }

        private static bool IsC(DriveEntry d) => d.Root.StartsWith("C", StringComparison.OrdinalIgnoreCase);

        /// <summary>&lt;stick&gt;\ianitorpe\roda\settings.json for a stick root.</summary>
        public static string SettingsCopyFor(string stickRoot) => Path.Combine(stickRoot, "ianitorpe", "roda", "settings.json");

        private static readonly object _lock = new object();
        private static string _cachedRoot;
        private static DateTime _nextLookup = DateTime.MinValue;

        /// <summary>The stick copy of settings.json on this machine, or null when no stick is found. The stick found is
        /// kept for the run (looked up again when its drive goes away); when none is found, it is looked for again at
        /// most once a minute. Never throws.</summary>
        public static string SettingsCopyPath()
        {
            lock (_lock)
            {
                try
                {
                    if (_cachedRoot != null && Directory.Exists(_cachedRoot)) return SettingsCopyFor(_cachedRoot);
                    if (_cachedRoot == null && DateTime.UtcNow < _nextLookup) return null;

                    var drives = new List<DriveEntry>();
                    foreach (var di in DriveInfo.GetDrives())
                    {
                        bool ready = false;
                        try { ready = di.IsReady; } catch { }
                        drives.Add(new DriveEntry { Root = di.Name, Type = di.DriveType, IsReady = ready });
                    }

                    string root = FindStickRoot(drives, Environment.SystemDirectory, File.Exists);
                    if (root != _cachedRoot)
                        ShellLogger.Info(root == null ? "RodaStick: no Ianitor stick found; settings are kept on X: only (lost at reboot)."
                                                      : $"RodaStick: settings are also kept on the stick, {SettingsCopyFor(root)}");
                    _cachedRoot = root;
                    if (root == null) _nextLookup = DateTime.UtcNow.AddMinutes(1);
                    return root == null ? null : SettingsCopyFor(root);
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"RodaStick: could not look for the stick: {ex.Message}");
                    return null;
                }
            }
        }
    }
}
