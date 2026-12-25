// Roda addition (new file, 16 Dec 2026, card 3222B). Licensed under the Apache License 2.0.
// Turn off, and Undo, for the entries of the Startup list: a Run-key value is taken out of its key, a startup-folder file
// or a browser add-on (its folder or file) is moved to a quarantine folder, a Windows proxy setting is switched off, a service is set to Disabled, a scheduled task is disabled. Every one is written to a
// log first, so Undo still works after Roda restarts. Spoke-Vigil only reads; it names where each entry lives.
// Needs administrator rights for the all-users places, services and most tasks (3226A, the button for that, is not built).
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Text.Json;
using Microsoft.Win32;
using Roda.Places;

namespace Roda.ActionCentre
{
    /// <summary>What was changed, with what Undo needs.</summary>
    public sealed class TurnedOff
    {
        public string Id { get; set; }
        public string Kind { get; set; }
        public string Where { get; set; }
        public string Name { get; set; }
        public string Title { get; set; }
        /// <summary>The value's data, the file's old path, or the service's old Start value.</summary>
        public string Data { get; set; }
        /// <summary>The value's registry kind, or where the file was moved to.</summary>
        public string Extra { get; set; }
        public DateTime When { get; set; }
    }

    public sealed class StartupTurnOffLog
    {
        private readonly string _path;
        private readonly List<TurnedOff> _items;

        public StartupTurnOffLog(string path)
        {
            _path = path;
            _items = new List<TurnedOff>();
            if (File.Exists(path))
            {
                try { _items = JsonSerializer.Deserialize<List<TurnedOff>>(File.ReadAllText(path)) ?? new List<TurnedOff>(); }
                catch (JsonException) { _items = new List<TurnedOff>(); File.Move(path, path + ".bad", true); }   // kept aside, not overwritten
            }
        }

        public static StartupTurnOffLog Default() => new StartupTurnOffLog(RodaFolder.InLocalData("StartupTurnedOff.json"));

        public IReadOnlyList<TurnedOff> Items => _items;

        public void Add(TurnedOff t) { _items.Add(t); Save(); }

        public void Remove(TurnedOff t) { _items.Remove(t); Save(); }

        private void Save() => Roda.Common.Helpers.AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(_items));
    }

    public static class StartupTurnOff
    {
        public const string NeedsAdmin = "This needs administrator rights. Start Roda as administrator to turn it off.";
        public const string CloseBrowser = "Close the browser first.";

        public static bool CanTurnOff(StartupListItem item) => item.OffKind != null;

        /// <summary>A driver that starts at boot: turning it off can stop Windows from starting.</summary>
        public static bool IsRiskyDriver(StartupListItem item) =>
            item.OffKind == "service" && (item.OffName == "0" || item.OffName == "1");

        /// <summary>Null when it worked, else what went wrong in plain words.</summary>
        public static string TurnOff(StartupListItem item, StartupTurnOffLog log, string quarantineFolder)
        {
            var t = new TurnedOff { Id = item.Id, Kind = item.OffKind, Where = item.OffWhere, Name = item.OffName, Title = item.Name, When = DateTime.Now };
            try
            {
                switch (item.OffKind)
                {
                    case "run-value":
                    {
                        using var key = OpenRunKey(item.OffWhere, writable: true);
                        if (key == null) return "That startup entry is no longer there.";
                        object data = key.GetValue(item.OffName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        if (data == null) return "That startup entry is no longer there.";
                        t.Data = data.ToString();
                        t.Extra = key.GetValueKind(item.OffName).ToString();
                        log.Add(t);
                        key.DeleteValue(item.OffName, throwOnMissingValue: false);
                        return null;
                    }
                    case "startup-file":
                    case "extension-folder":
                    case "extension-file":
                    {
                        string from = item.OffWhere.TrimEnd(Path.DirectorySeparatorChar);
                        bool isFolder = Directory.Exists(from);
                        if (!isFolder && !File.Exists(from))
                            return item.OffKind == "startup-file" ? "That startup file is no longer there." : "That browser add-on is no longer there.";
                        Directory.CreateDirectory(quarantineFolder);
                        string dest = Path.Combine(quarantineFolder, DateTime.UtcNow.ToString("yyyyMMddHHmmss") + "_" + Path.GetFileName(from));
                        if (isFolder && !string.Equals(Path.GetPathRoot(Path.GetFullPath(dest)), Path.GetPathRoot(Path.GetFullPath(from)), StringComparison.OrdinalIgnoreCase))
                            return "The browser add-on is on another drive than Roda's quarantine folder, so it cannot be moved.";
                        t.Data = from;
                        t.Extra = dest;
                        log.Add(t);
                        Move(from, dest, isFolder);
                        return null;
                    }
                    case "proxy":
                    {
                        using var key = OpenRunKey(item.OffWhere, writable: true);
                        object data = key?.GetValue(item.OffName, null, RegistryValueOptions.DoNotExpandEnvironmentNames);
                        if (data == null) return "That proxy setting is no longer there.";
                        t.Data = data.ToString();
                        t.Extra = key.GetValueKind(item.OffName).ToString();
                        log.Add(t);
                        if (item.OffName == "ProxyEnable") key.SetValue("ProxyEnable", 0, RegistryValueKind.DWord);
                        else key.DeleteValue(item.OffName, throwOnMissingValue: false);
                        return null;
                    }
                    case "service":
                    {
                        using var key = Registry.LocalMachine.OpenSubKey(ServiceKey(item.OffWhere), writable: true);
                        if (key == null) return "That service is no longer there.";
                        t.Data = (key.GetValue("Start") ?? item.OffName).ToString();
                        log.Add(t);
                        key.SetValue("Start", 4, RegistryValueKind.DWord);
                        return null;
                    }
                    case "task":
                    {
                        log.Add(t);
                        string error = Schtasks(item.OffWhere, "/DISABLE");
                        if (error != null) log.Remove(t);
                        return error;
                    }
                    default:
                        return "This kind of entry cannot be turned off from here yet.";
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is SecurityException)
            {
                log.Remove(t);
                return NeedsAdmin;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException)
            {
                log.Remove(t);
                return IsBrowserAddOn(item.OffKind) ? CloseBrowser : ex.Message;
            }
        }

        private static bool IsBrowserAddOn(string kind) => kind == "extension-folder" || kind == "extension-file";

        private static void Move(string from, string to, bool isFolder)
        {
            if (isFolder) Directory.Move(from, to);
            else File.Move(from, to, overwrite: true);
        }

        /// <summary>Null when it worked, else what went wrong in plain words.</summary>
        public static string Undo(TurnedOff t, StartupTurnOffLog log)
        {
            try
            {
                switch (t.Kind)
                {
                    case "run-value":
                    case "proxy":
                    {
                        using var key = OpenRunKey(t.Where, writable: true, create: true);
                        key.SetValue(t.Name, t.Data, Enum.TryParse(t.Extra, out RegistryValueKind k) ? k : RegistryValueKind.String);
                        break;
                    }
                    case "startup-file":
                    case "extension-folder":
                    case "extension-file":
                    {
                        bool isFolder = Directory.Exists(t.Extra);
                        if (!isFolder && !File.Exists(t.Extra)) return "The quarantined file could not be found.";
                        if (isFolder && Directory.Exists(t.Data)) return "The browser has put something in the add-on's place; remove that first.";
                        Directory.CreateDirectory(Path.GetDirectoryName(t.Data));
                        Move(t.Extra, t.Data, isFolder);
                        break;
                    }
                    case "service":
                    {
                        using var key = Registry.LocalMachine.OpenSubKey(ServiceKey(t.Where), writable: true);
                        if (key == null) return "That service is no longer there.";
                        key.SetValue("Start", int.Parse(t.Data), RegistryValueKind.DWord);
                        break;
                    }
                    case "task":
                    {
                        string error = Schtasks(t.Where, "/ENABLE");
                        if (error != null) return error;
                        break;
                    }
                }
                log.Remove(t);
                return null;
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException || ex is SecurityException)
            {
                return NeedsAdmin;
            }
            catch (Exception ex) when (ex is IOException || ex is InvalidOperationException)
            {
                return IsBrowserAddOn(t.Kind) ? CloseBrowser : ex.Message;
            }
        }

        private static string ServiceKey(string service) => @"SYSTEM\CurrentControlSet\Services\" + service;

        /// <summary>"HKLM\SOFTWARE\..." or "HKCU\Software\..." as Vigil names it.</summary>
        private static RegistryKey OpenRunKey(string where, bool writable, bool create = false)
        {
            int slash = where.IndexOf('\\');
            string rest = where.Substring(slash + 1);
            RegistryKey root = where.StartsWith("HKLM", StringComparison.Ordinal) ? Registry.LocalMachine : Registry.CurrentUser;
            return create ? root.CreateSubKey(rest) : root.OpenSubKey(rest, writable);
        }

        private static string Schtasks(string taskName, string flag)
        {
            if (taskName.Contains('"')) return "That scheduled task's name cannot be used.";
            var start = new ProcessStartInfo(System.IO.Path.Combine(Environment.SystemDirectory, "schtasks.exe"))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
            };
            foreach (string a in new[] { "/Change", "/TN", taskName, flag }) start.ArgumentList.Add(a);
            using var p = Process.Start(start);
            string err = p.StandardError.ReadToEnd();
            p.StandardOutput.ReadToEnd();
            p.WaitForExit();
            if (p.ExitCode == 0) return null;
            return err.Contains("Access is denied", StringComparison.OrdinalIgnoreCase) ? NeedsAdmin : err.Trim();
        }
    }
}
#endif
