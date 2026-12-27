// Roda addition (new file, 16 Dec 2026, card 3222B). Licensed under the Apache License 2.0.
// Turn off, and Undo, for the entries of the Startup list: a Run-key value is taken out of its key, a startup-folder file
// or a browser add-on (its folder or file) is moved to a quarantine folder, a Windows proxy setting is switched off, a service is set to Disabled, a scheduled task is disabled. Every one is written to a
// log first, so Undo still works after Roda restarts. Spoke-Vigil only reads; it names where each entry lives.
// Needs administrator rights for the all-users places, services and most tasks (3226A, StartupAdmin). What is turned off
// with those rights has a list and a quarantine of its own that only administrators can write (4315A).
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Security;
using System.Security.Principal;
using System.Text.Json;
using Microsoft.Win32;
using Roda.Common;
using Roda.Common.Localization;
using Roda.Places;

namespace Roda.ActionCentre
{
    /// <summary>What was changed, with what Undo needs.</summary>
    public sealed class TurnedOff
    {
        public string Id { get; set; }
        /// <summary>Names this one line of the list; null in a line from before 4315A.</summary>
        public string Key { get; set; }
        /// <summary>Whose HKCU it was (a SID): everyone on the PC shares the protected list. Null for what is not in HKCU.</summary>
        public string User { get; set; }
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
        /// <summary>The folder in %ProgramFiles%\Roda that holds the list and the files of what was turned off as administrator.</summary>
        public const string ProtectedPlace = "StartupTurnedOff";

        private readonly string _path;
        private readonly List<TurnedOff> _items;
        private bool _unreadable;

        /// <summary>The list is there but is damaged; null when it is not.</summary>
        public string Damaged => _unreadable ? $"The list of what was turned off is damaged, so it cannot be shown: {_path}" : null;

        public StartupTurnOffLog(string path)
        {
            _path = path;
            _items = new List<TurnedOff>();
            if (File.Exists(path))
            {
                try { _items = JsonSerializer.Deserialize<List<TurnedOff>>(File.ReadAllText(path)) ?? new List<TurnedOff>(); }
                catch (JsonException) { _items = new List<TurnedOff>(); _unreadable = true; }
            }
        }

        public static StartupTurnOffLog Default() => new StartupTurnOffLog(RodaFolder.InLocalData("StartupTurnedOff.json"));

        public static string FileIn(string protectedFolder) => Path.Combine(protectedFolder, "list.json");

        public static StartupTurnOffLog In(string protectedFolder) => new StartupTurnOffLog(FileIn(protectedFolder));

        /// <summary>What was turned off as administrator, to show. Only the administrator step writes it.</summary>
        public static StartupTurnOffLog Protected() => In(Path.Combine(ProtectedFolder.Root, ProtectedPlace));

        public IReadOnlyList<TurnedOff> Items => _items;

        public void Add(TurnedOff t) { _items.Add(t); Save(); }

        public void Remove(TurnedOff t) { _items.Remove(t); Save(); }

        public void Save()
        {
            if (_unreadable) File.Move(_path, _path + ".bad", true);   // kept aside, not overwritten
            _unreadable = false;
            Roda.Common.Helpers.AtomicFile.WriteAllText(_path, JsonSerializer.Serialize(_items));
        }
    }

    public static class StartupTurnOff
    {
        public const string NeedsAdmin = "This needs administrator rights. Turn it off in the Startup list, which asks Windows for them.";
        public const string CloseBrowser = "Close the browser first.";
        public const string MoveItYourself = "Roda moves files as administrator only out of the startup folder for everyone on this PC. You can move this one away yourself.";
        public const string SwitchItOffInFirefox = "Roda does not turn this add-on off as administrator. Switch it off in Firefox's Add-ons page.";
        public const string PlaceTaken = "Not put back: something else is in its place now. Roda does not overwrite it.";
        public const string TaskGone = "That scheduled task is no longer there.";

        public static bool CanTurnOff(StartupListItem item) => item.OffKind != null;

        /// <summary>A driver that starts at boot: turning it off can stop Windows from starting.</summary>
        public static bool IsRiskyDriver(StartupListItem item) =>
            item.OffKind == "service" && (item.OffName == "0" || item.OffName == "1");

        /// <summary>Null when the administrator step may turn the entry off, else what to do instead. A file whose place comes from
        /// the user's own folders or settings (a browser's profile, the user's startup folder) is never moved as administrator.</summary>
        public static string NotAsAdministrator(StartupListItem item, string everyonesStartup) =>
            IsBrowserAddOn(item.OffKind) ? SwitchItOffInFirefox
            : item.OffKind == "startup-file" && !IsEveryonesFile(item, everyonesStartup) ? MoveItYourself
            : null;

        // Vigil lists the default folder too when the folder has been moved
        private static bool IsEveryonesFile(StartupListItem item, string everyonesStartup) =>
            item.OffKind == "startup-file" && (IsIn(everyonesStartup, item) || IsIn(DefaultEveryonesStartup, item));

        private static bool IsIn(string folder, StartupListItem item) => string.Equals(Path.GetDirectoryName(item.OffWhere), folder, StringComparison.OrdinalIgnoreCase);

        public static string EveryonesStartup => Environment.GetFolderPath(Environment.SpecialFolder.CommonStartup);

        public static string DefaultEveryonesStartup => Path.Combine(Path.GetPathRoot(Environment.SystemDirectory), @"ProgramData\Microsoft\Windows\Start Menu\Programs\StartUp");

        /// <summary>True when only the administrator step may turn the entry off, also when Roda has the rights already: what is
        /// turned off as administrator belongs in the protected list (4315A). Some PCs let a user delete in everyone's startup
        /// folder but not create: the file would go and Undo could not bring it back.</summary>
        public static bool IsForAdministratorStep(StartupListItem item, string everyonesStartup, bool runsAsAdministrator) =>
            IsEveryonesFile(item, everyonesStartup)
            || runsAsAdministrator && (item.OffKind == "service" || item.OffKind == "task" || item.OffWhere?.StartsWith("HKLM", StringComparison.Ordinal) == true);

        private static string Me()
        {
            using var me = WindowsIdentity.GetCurrent();
            return me.User.Value;
        }

        /// <summary>False for an entry in another user's HKCU.</summary>
        public static bool IsMine(TurnedOff t) => t.User == null || t.User == Me();

        /// <summary>Where an entry of the user's own list stood, for one that only an administrator can put back: such a list is
        /// never put back from with administrator rights (4315A).</summary>
        public static string ByHand(TurnedOff t)
        {
            var lines = new List<string>
            {
                AutoTranslate.Text("Only an administrator can put this back, and it is not in the list that only administrators can write. So Roda does not put it back. You can do it by hand:"),
                "",
            };
            void Line(string english, string value) => lines.Add(AutoTranslate.Text(english) + " " + value);
            void Value(string key, string name, string data, string kind)
            {
                Line("Registry key:", key);
                Line("Value name:", name);
                Line("Value data:", data);
                Line("Value type:", kind);
            }
            switch (t.Kind)
            {
                case "run-value":
                case "proxy":
                    Value(t.Where, t.Name, t.Data, t.Extra);
                    break;
                case "service":
                    Value(@"HKLM\" + ServiceKey(t.Where), "Start", t.Data, nameof(RegistryValueKind.DWord));
                    break;
                case "task":
                    Line("Switch this task on in Windows' Task Scheduler:", t.Where);
                    break;
                default:
                    Line("The file is here now:", t.Extra);
                    Line("It stood here:", t.Data);
                    break;
            }
            return string.Join(Environment.NewLine, lines);
        }

        /// <summary>Null when it worked, else what went wrong in plain words.</summary>
        /// <param name="asAdministrator">The log and the quarantine folder are the protected ones.</param>
        public static string TurnOff(StartupListItem item, StartupTurnOffLog log, string quarantineFolder, bool asAdministrator = false)
        {
            if (!asAdministrator && IsForAdministratorStep(item, EveryonesStartup, Environment.IsPrivilegedProcess)) return NeedsAdmin;
            var t = new TurnedOff { Id = item.Id, Key = Guid.NewGuid().ToString("N"), Kind = item.OffKind, Where = item.OffWhere, Name = item.OffName, Title = item.Name, When = DateTime.Now };
            if (t.Where != null && t.Where.StartsWith("HKCU", StringComparison.Ordinal)) t.User = Me();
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
                        if (asAdministrator) CopyAndDelete(from, dest);
                        else Move(from, dest, isFolder);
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
                        if (error != null) { log.Remove(t); return error; }
                        t.Data = TaskId(item.OffWhere);
                        log.Save();
                        return null;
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

        // A moved file keeps who may write to it and stays open to whoever had it open; a new one gets the rights of its folder.
        private static void CopyAndDelete(string from, string to)
        {
            File.Copy(from, to, overwrite: true);
            File.SetAttributes(from, FileAttributes.Normal);
            File.Delete(from);
        }

        /// <summary>Null when it worked, else what went wrong in plain words.</summary>
        /// <param name="asAdministrator">The entry comes from the protected list.</param>
        public static string Undo(TurnedOff t, StartupTurnOffLog log, bool asAdministrator = false)
        {
            try
            {
                switch (t.Kind)
                {
                    case "run-value":
                    case "proxy":
                    {
                        using var key = OpenRunKey(t.Where, writable: true, create: true);
                        object now = key.GetValue(t.Name);
                        if (now != null && !(t.Name == "ProxyEnable" && now is 0)) return PlaceTaken;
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
                        if (File.Exists(t.Data) || Directory.Exists(t.Data)) return PlaceTaken;
                        Directory.CreateDirectory(Path.GetDirectoryName(t.Data));
                        if (asAdministrator) CopyAndDelete(t.Extra, t.Data);
                        else Move(t.Extra, t.Data, isFolder);
                        break;
                    }
                    case "service":
                    {
                        using var key = Registry.LocalMachine.OpenSubKey(ServiceKey(t.Where), writable: true);
                        if (key == null) return "That service is no longer there.";
                        if (key.GetValue("Start") is not 4) return PlaceTaken;
                        key.SetValue("Start", int.Parse(t.Data), RegistryValueKind.DWord);
                        break;
                    }
                    case "task":
                    {
                        string id = TaskId(t.Where);
                        if (id != null && t.Data != null && id != t.Data) return PlaceTaken;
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
            return p.ExitCode == 0 ? null : TaskProblem(TaskIsThere(taskName), Environment.IsPrivilegedProcess, err.Trim());
        }

        /// <summary>schtasks tells the reason only in Windows' language, its code is the same for all, and it says "does not
        /// exist" of a task that this user may not see.</summary>
        internal static string TaskProblem(bool isThere, bool asAdministrator, string error) =>
            !isThere ? TaskGone : asAdministrator ? error : NeedsAdmin;

        // Windows' own index of the tasks. A user may not read it, but learns from the refusal that the task is there.
        private const string TaskIndex = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Schedule\TaskCache\Tree";

        private static bool TaskIsThere(string taskName)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(TaskIndex + taskName);
                return key != null;
            }
            catch (SecurityException) { return true; }
        }

        /// <summary>Tells a task from a later one with the same name; null without administrator rights.</summary>
        private static string TaskId(string taskName)
        {
            try
            {
                using var key = Registry.LocalMachine.OpenSubKey(TaskIndex + taskName);
                return key?.GetValue("Id") as string;
            }
            catch (SecurityException) { return null; }
        }
    }
}
#endif
