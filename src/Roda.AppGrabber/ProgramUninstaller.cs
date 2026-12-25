// Roda addition (new file, 8 Dec 2026, 2386C 2387B). Licensed under the Apache License 2.0. Desktop build only: WinPE
// has no list of installed programs to uninstall from (RodaPE gets the edit mode without the bin).
// Uninstalls the programs marked in the Programs menu's edit mode, one after the other, after one question:
//  - a Store app is removed for the user's own account (Remove-AppxPackage, quietly);
//  - a Windows installer package with msiexec /x, quietly (/passive shows only a progress bar);
//  - any other program with its own uninstaller (the entry's UninstallString), in its own windows;
//  - a program with no entry in Windows' list: Windows' "Installed apps" page is opened instead.
// No network. Nothing runs without the user's click and the question.

#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Xml;
using Microsoft.Win32;
using ManagedShell.Common.Logging;

namespace Roda.AppGrabber
{
    public enum UninstallKind { StoreApp, Msi, Uninstaller, NoEntry, PartOfPackage }

    /// <summary>How one program will be uninstalled.</summary>
    public sealed class UninstallPlan
    {
        public ApplicationInfo App { get; init; }
        public UninstallKind Kind { get; init; }
        public string Maker { get; init; }
        public UninstallMatch Match { get; init; }
        /// <summary>For a Store app: the package full names of its family.</summary>
        public IReadOnlyList<string> Packages { get; init; } = Array.Empty<string>();

        /// <summary>"Name (Maker)" for the question.</summary>
        public string Line => string.IsNullOrWhiteSpace(Maker) ? App.Name : $"{App.Name} ({Maker})";
    }

    public sealed class UninstallResult
    {
        public UninstallPlan Plan { get; init; }
        public bool Done { get; init; }
        public string Problem { get; init; }
    }

    public static class ProgramUninstaller
    {
        private const string UninstallKey = @"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall";
        private const string PackagesKey = @"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages";

        /// <summary>Every entry of Windows' list of installed programs (both registry views, the machine's and the
        /// user's), leaving out Windows' own parts and updates; with <paramref name="everything"/> those too, and the ones
        /// without a name or an uninstaller.</summary>
        public static List<UninstallEntry> ReadEntries(bool everything = false)
        {
            var entries = new List<UninstallEntry>();
            foreach (var (hive, view) in new[] { (RegistryHive.LocalMachine, RegistryView.Registry64), (RegistryHive.LocalMachine, RegistryView.Registry32),
                                                  (RegistryHive.CurrentUser, RegistryView.Registry64), (RegistryHive.CurrentUser, RegistryView.Registry32) })
            {
                try
                {
                    using RegistryKey root = RegistryKey.OpenBaseKey(hive, view);
                    using RegistryKey list = root.OpenSubKey(UninstallKey);
                    if (list == null) continue;
                    foreach (string name in list.GetSubKeyNames())
                    {
                        try
                        {
                            using RegistryKey k = list.OpenSubKey(name);
                            if (k == null) continue;
                            string display = k.GetValue("DisplayName") as string;
                            string uninstall = k.GetValue("UninstallString") as string;
                            if (!everything)
                            {
                                if (string.IsNullOrWhiteSpace(display) || string.IsNullOrWhiteSpace(uninstall)) continue;
                                if (k.GetValue("SystemComponent") is int sc && sc == 1) continue;
                                if (k.GetValue("ParentKeyName") != null) continue;   // updates of another entry
                                if (entries.Any(e => e.KeyName == name && e.DisplayName == display)) continue;   // the same key seen through both views
                            }
                            entries.Add(new UninstallEntry
                            {
                                KeyName = name,
                                DisplayName = display?.Trim(),
                                Publisher = (k.GetValue("Publisher") as string)?.Trim(),
                                UninstallString = uninstall?.Trim(),
                                InstallLocation = k.GetValue("InstallLocation") as string,
                                DisplayIcon = k.GetValue("DisplayIcon") as string,
                                IsMsi = k.GetValue("WindowsInstaller") is int wi && wi == 1,
                                OfUser = hive == RegistryHive.CurrentUser
                            });
                        }
                        catch (Exception ex)
                        {
                            ShellLogger.Debug($"ProgramUninstaller: skipped the entry {name}: {ex.Message}");
                        }
                    }
                }
                catch (Exception ex)
                {
                    ShellLogger.Debug($"ProgramUninstaller: could not read {hive} {view}: {ex.Message}");
                }
            }
            return entries;
        }

        /// <summary>How a program would be uninstalled (read from the registry and the disk; no change).</summary>
        public static UninstallPlan PlanFor(ApplicationInfo app, IReadOnlyList<UninstallEntry> entries, IEnumerable<ApplicationInfo> allPrograms)
        {
            if (app.IsStoreApp)
            {
                var packages = StorePackages(app.Target, out string publisher);
                return new UninstallPlan { App = app, Kind = packages.Count > 0 ? UninstallKind.StoreApp : UninstallKind.NoEntry, Maker = publisher, Packages = packages };
            }

            UninstallMatch match = UninstallFinder.Find(app, entries, allPrograms);
            string maker = match?.Entry?.Publisher;
            if (string.IsNullOrWhiteSpace(maker)) maker = CompanyOf(app);
            if (match == null) return new UninstallPlan { App = app, Kind = UninstallKind.NoEntry, Maker = maker };
            if (match.IsPartOfPackage) return new UninstallPlan { App = app, Kind = UninstallKind.PartOfPackage, Maker = maker, Match = match };
            bool msi = match.Entry.IsMsi && UninstallFinder.ProductCodeOf(match.Entry) != null;
            return new UninstallPlan { App = app, Kind = msi ? UninstallKind.Msi : UninstallKind.Uninstaller, Maker = maker, Match = match };
        }

        /// <summary>Runs one plan and waits for it (call it off the UI thread). Plans with no entry are not run here:
        /// the menu opens the Installed apps page once for them.</summary>
        public static UninstallResult Run(UninstallPlan plan)
        {
            try
            {
                switch (plan.Kind)
                {
                    case UninstallKind.StoreApp:
                        foreach (string full in plan.Packages)
                        {
                            // the package's full name is letters, digits, dots, dashes and underscores only (Windows' rule)
                            if (full.Any(c => !(char.IsLetterOrDigit(c) || c == '.' || c == '-' || c == '_' || c == '~')))
                                return Fail(plan, "unexpected package name");
                            int code = RunAndWait(new ProcessStartInfo("powershell.exe",
                                "-NoProfile -NonInteractive -ExecutionPolicy Bypass -Command \"try { Remove-AppxPackage -Package '" + full + "' -ErrorAction Stop; exit 0 } catch { exit 1 }\"")
                            { UseShellExecute = false, CreateNoWindow = true });
                            if (code != 0) return Fail(plan, $"Remove-AppxPackage ended with {code}");
                        }
                        return Ok(plan);

                    case UninstallKind.Msi:
                    {
                        string product = UninstallFinder.ProductCodeOf(plan.Match.Entry);
                        int code = RunAndWait(new ProcessStartInfo("msiexec.exe", $"/x {product} /passive /norestart") { UseShellExecute = true });
                        // 0 done, 3010 done and a restart is wanted, 1605 already gone
                        return code == 0 || code == 3010 || code == 1605 ? Ok(plan) : Fail(plan, $"msiexec ended with {code}");
                    }

                    case UninstallKind.Uninstaller:
                    {
                        var (file, args) = UninstallFinder.SplitCommand(plan.Match.Entry.UninstallString);
                        if (string.IsNullOrEmpty(file)) return Fail(plan, "no uninstaller");
                        file = Environment.ExpandEnvironmentVariables(file);
                        int code = RunAndWaitForAll(new ProcessStartInfo(file, args) { UseShellExecute = true }, () => IsGone(plan.App), LongestWait);
                        return code == 0 ? Ok(plan) : Fail(plan, $"the uninstaller ended with {code}");
                    }

                    default:
                        return Fail(plan, "not uninstalled here");
                }
            }
            catch (System.ComponentModel.Win32Exception ex) when (ex.NativeErrorCode == 1223)
            {
                return Fail(plan, "cancelled");   // the administrator question was answered No
            }
            catch (Exception ex)
            {
                ShellLogger.Warning($"ProgramUninstaller: {plan.App.Name}: {ex.Message}");
                return Fail(plan, ex.Message);
            }
        }

        /// <summary>Opens Windows' "Installed apps" page (Settings), for programs Roda has no uninstaller for.</summary>
        public static void OpenInstalledApps()
        {
            try { Process.Start(new ProcessStartInfo("ms-settings:appsfeatures") { UseShellExecute = true }); }
            catch (Exception ex) { ShellLogger.Warning($"ProgramUninstaller: could not open Installed apps: {ex.Message}"); }
        }

        /// <summary>True when the program is gone after its uninstaller ran (its shortcut or its package).</summary>
        public static bool IsGone(ApplicationInfo app)
        {
            try
            {
                if (app.IsStoreApp)
                {
                    using RegistryKey list = Registry.CurrentUser.OpenSubKey(PackagesKey);
                    return list == null || !list.GetSubKeyNames().Any(full => IsPackageOf(full, app.Target));
                }
                return !File.Exists(app.Path) && (string.IsNullOrEmpty(app.Target) || !File.Exists(app.Target));
            }
            catch { return false; }
        }

        private static int RunAndWait(ProcessStartInfo info)
        {
            ShellLogger.Info($"ProgramUninstaller: running {info.FileName} {info.Arguments}");
            using Process p = Process.Start(info);
            if (p == null) return -1;
            p.WaitForExit();
            return p.ExitCode;
        }

        // Roda addition (11 Dec 2026): many uninstallers copy themselves to the temp folder, start the copy and end at
        // once. Waiting for the first one only made Roda say "still installed" while the copy was still on screen.
        private static readonly TimeSpan LongestWait = TimeSpan.FromMinutes(10);

        /// <summary>Runs a program and waits for it and for every program it started, but no longer than
        /// <paramref name="isDone"/> says, or the longest wait, once the first has ended. The first one's exit code.</summary>
        public static int RunAndWaitForAll(ProcessStartInfo info, Func<bool> isDone, TimeSpan longest)
        {
            ShellLogger.Info($"ProgramUninstaller: running {info.FileName} {info.Arguments}");
            using Process p = Process.Start(info);
            if (p == null) return -1;
            var family = new HashSet<int> { p.Id };
            while (!p.WaitForExit(250)) AnyAlive(family, p.Id);
            int code = p.ExitCode;
            var waited = Stopwatch.StartNew();
            while (AnyAlive(family, p.Id) && waited.Elapsed < longest && !isDone()) System.Threading.Thread.Sleep(250);
            return code;
        }

        /// <summary>Adds what the family has started since the last look; true when one other than the first runs.</summary>
        private static bool AnyAlive(HashSet<int> family, int first)
        {
            var parents = RunningWithParents();
            int before;
            do
            {
                before = family.Count;
                foreach (var (id, parent) in parents)
                    if (id != 0 && family.Contains(parent)) family.Add(id);
            } while (family.Count > before);
            return parents.Any(x => x.Id != first && family.Contains(x.Id));
        }

        private static List<(int Id, int Parent)> RunningWithParents()
        {
            var list = new List<(int, int)>();
            IntPtr snapshot = CreateToolhelp32Snapshot(2 /* TH32CS_SNAPPROCESS */, 0);
            if (snapshot == new IntPtr(-1)) return list;
            try
            {
                var entry = new ProcessEntry { Size = (uint)Marshal.SizeOf<ProcessEntry>() };
                for (bool more = Process32FirstW(snapshot, ref entry); more; more = Process32NextW(snapshot, ref entry))
                    list.Add(((int)entry.Id, (int)entry.ParentId));
            }
            finally { CloseHandle(snapshot); }
            return list;
        }

        [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
        private struct ProcessEntry   // PROCESSENTRY32W
        {
            public uint Size, Usage, Id;
            public UIntPtr HeapId;
            public uint ModuleId, Threads, ParentId;
            public int Priority;
            public uint Flags;
            [MarshalAs(UnmanagedType.ByValTStr, SizeConst = 260)] public string File;
        }

        [DllImport("kernel32.dll", SetLastError = true)] private static extern IntPtr CreateToolhelp32Snapshot(uint flags, uint processId);
        [DllImport("kernel32.dll")] private static extern bool Process32FirstW(IntPtr snapshot, ref ProcessEntry entry);
        [DllImport("kernel32.dll")] private static extern bool Process32NextW(IntPtr snapshot, ref ProcessEntry entry);
        [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);

        private static UninstallResult Ok(UninstallPlan plan) => new UninstallResult { Plan = plan, Done = true };

        private static UninstallResult Fail(UninstallPlan plan, string problem)
        {
            ShellLogger.Warning($"ProgramUninstaller: {plan.App.Name} was not uninstalled: {problem}");
            return new UninstallResult { Plan = plan, Done = false, Problem = problem };
        }

        /// <summary>True when the package with this full name is of the app's family. Some of Windows' own apps have a ResourceId.</summary>
        internal static bool IsPackageOf(string full, string appUserModelId)
        {
            // Name_Version_Architecture_ResourceId_PublisherId
            string package = OftenRemoved.PackageNameOf(appUserModelId);
            if (package == null) return false;
            string family = appUserModelId.Split('!')[0];
            return full.StartsWith(package + "_", StringComparison.OrdinalIgnoreCase)
                && full.EndsWith(family.Substring(family.LastIndexOf('_')), StringComparison.OrdinalIgnoreCase)
                && full.Substring(package.Length + 1).Count(c => c == '_') == 3;
        }

        /// <summary>The installed main packages of a Store app's family, for this user (from the user's package
        /// repository in the registry), and the publisher's name from the package's manifest.</summary>
        private static List<string> StorePackages(string appUserModelId, out string publisher)
        {
            publisher = null;
            var found = new List<string>();
            string package = OftenRemoved.PackageNameOf(appUserModelId);
            if (package == null) return found;
            int bang = appUserModelId.IndexOf('!');
            string family = bang > 0 ? appUserModelId.Substring(0, bang) : appUserModelId;
            string publisherId = family.Substring(family.LastIndexOf('_') + 1);

            using RegistryKey list = Registry.CurrentUser.OpenSubKey(PackagesKey);
            if (list == null) return found;
            foreach (string full in list.GetSubKeyNames())
            {
                // a main package has no ResourceId ("__")
                if (!IsPackageOf(full, appUserModelId) || !full.EndsWith("__" + publisherId, StringComparison.OrdinalIgnoreCase)) continue;
                found.Add(full);
                if (publisher == null)
                {
                    try
                    {
                        using RegistryKey k = list.OpenSubKey(full);
                        if (k?.GetValue("PackageRootFolder") is string folder)
                        {
                            var doc = new XmlDocument();
                            doc.Load(Path.Combine(folder, "AppxManifest.xml"));
                            publisher = doc.GetElementsByTagName("PublisherDisplayName").Cast<XmlNode>().FirstOrDefault()?.InnerText?.Trim();
                        }
                    }
                    catch (Exception ex)
                    {
                        ShellLogger.Debug($"ProgramUninstaller: no publisher for {full}: {ex.Message}");
                    }
                }
            }
            return found;
        }

        private static string CompanyOf(ApplicationInfo app)
        {
            try
            {
                string file = string.IsNullOrEmpty(app.Target) ? app.Path : app.Target;
                if (string.IsNullOrEmpty(file) || !file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) || !File.Exists(file)) return null;
                return FileVersionInfo.GetVersionInfo(file).CompanyName?.Trim();
            }
            catch
            {
                return null;
            }
        }
    }
}
#endif
