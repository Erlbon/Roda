// Roda addition (2 Dec 2026, card 439A). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's own data places, and the one-time move from Cairo's names. Since 2775A (13 Dec 2026) an installed Roda keeps
// all three in <Roda folder>\Home\<account> (Roda.Places.RodaFolder) and moves them there once:
//   %LOCALAPPDATA%\Roda            settings.json, Logs, Themes   (was %LOCALAPPDATA%\Cairo Desktop)
//   %APPDATA%\Roda\AppConfig.xml   Programs menu categories      (was %APPDATA%\CairoAppConfig.xml)
//   %APPDATA%\Roda\StacksConfig.xml  stacks                      (was %APPDATA%\CairoStacksConfig.xml)
// When the new data folder does not exist yet and the old one does, settings.json is copied over once. The two XML
// files are read from the old place while the new one is missing; the next save writes the new one. Old files are
// never changed or deleted.

using System;
using System.IO;
using ManagedShell.Common.Logging;

namespace Roda.Common
{
    public static class RodaPaths
    {
        public const string Name = "Roda";

        private static readonly object _migrateLock = new object();
        private static bool _migrated;

        private static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static string RoamingAppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        private static string NewDataFolder => Roda.Places.RodaFolder.LocalData;

        /// <summary>%LOCALAPPDATA%\Roda: settings.json, Logs, user themes. The first use runs the one-time copy from
        /// the old folder, so whatever creates the folder first (the log, a crash note, settings) cannot skip it.</summary>
        public static string DataFolder
        {
            get
            {
                MigrateDataFolderOnce();
                return NewDataFolder;
            }
        }

        /// <summary>%LOCALAPPDATA%\Cairo Desktop: the folder Roda used before card 439A.</summary>
        public static string OldDataFolder => Path.Combine(LocalAppData, "Cairo Desktop");

        public static string LogsFolder => Path.Combine(DataFolder, "Logs");

        public static string SettingsFile => Path.Combine(DataFolder, "settings.json");

        /// <summary>%APPDATA%\Roda: the Programs menu and stacks files.</summary>
        public static string RoamingFolder => Roda.Places.RodaFolder.RoamingData;

        public static string AppConfigFile => Path.Combine(RoamingFolder, "AppConfig.xml");

        public static string OldAppConfigFile => Path.Combine(RoamingAppData, "CairoAppConfig.xml");

        public static string StacksConfigFile => Path.Combine(RoamingFolder, "StacksConfig.xml");

        public static string OldStacksConfigFile => Path.Combine(RoamingAppData, "CairoStacksConfig.xml");

        /// <summary>The Roda folder this account's Home was fetched from in this run (another account had moved Roda away), or null.</summary>
        public static string HomeFetchedFrom { get; private set; }

        /// <summary>Once per run. A Home left behind when another account moved Roda's folder comes first. 2775A: a Roda that runs from its folder's System moves %LOCALAPPDATA%\Roda and
        /// %APPDATA%\Roda into Home\&lt;account&gt; while Home has no settings yet (W11PPI's info-stamp.json and Spoke-Ego's
        /// vault stay: their own programs read them there; and the quarantine, which is on the drive its things came from).
        /// Then, when there are still no settings and %LOCALAPPDATA%\Cairo Desktop has some, they are copied over. Never throws.</summary>
        public static void MigrateDataFolderOnce()
        {
            lock (_migrateLock)
            {
                if (_migrated) return;
                _migrated = true;

                try
                {
                    string newFolder = NewDataFolder;
                    string newSettings = Path.Combine(newFolder, "settings.json");
#if !RODAPE
                    if (Roda.Places.RodaFolder.DataOverride == null && Roda.Places.RodaFolder.FromProgram != null)
                    {
                        Roda.Places.RodaFolder.EnsureHome();
                        if (!File.Exists(newSettings))
                        {
                            HomeFetchedFrom = Roda.Places.RodaFolder.LeftBehindIn(Roda.Places.RodaFolder.Chosen, Roda.Places.RodaFolder.Root, Environment.UserName);
                            if (HomeFetchedFrom != null) MoveInto(Path.Combine(HomeFetchedFrom, Roda.Places.RodaFolder.HomeName, Environment.UserName), newFolder);
                            MoveInto(Roda.Places.RodaFolder.OldLocalData, newFolder, "info-stamp.json", "Spoke-Ego", "Quarantine");
                            MoveInto(Roda.Places.RodaFolder.OldRoamingData, newFolder);
                        }
                    }
#endif
                    string oldSettings = Path.Combine(OldDataFolder, "settings.json");
                    if (File.Exists(newSettings) || !File.Exists(oldSettings)) return;

                    Directory.CreateDirectory(newFolder);
                    File.Copy(oldSettings, newSettings, false);
                    ShellLogger.Info($"RodaPaths: copied {oldSettings} to {newSettings} (one-time move from the old name).");
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"RodaPaths: could not move the old settings into {NewDataFolder}: {ex.Message}");
                }
            }
        }

#if !RODAPE
        /// <summary>Moves each file and folder of <paramref name="from"/> into <paramref name="to"/>, one by one, so one
        /// that is in use stays (logged) and the rest still arrive. A name already in <paramref name="to"/> stays too.</summary>
        internal static void MoveInto(string from, string to, params string[] keep)
        {
            if (!Directory.Exists(from)) return;
            int moved = 0;
            foreach (string src in Directory.GetFileSystemEntries(from))
            {
                string name = Path.GetFileName(src);
                if (keep.Contains(name, StringComparer.OrdinalIgnoreCase)) continue;
                string dst = Path.Combine(to, name);
                try
                {
                    if (File.Exists(dst) || Directory.Exists(dst)) throw new IOException($"{dst} is there already");
                    if (File.Exists(src)) File.Move(src, dst);
                    else
                        foreach (string left in Roda.Places.RodaFolderMove.Move(src, dst, null, null, System.Threading.CancellationToken.None))
                            ShellLogger.Warning($"RodaPaths: {left} stays where it is: this account may not read it");
                    moved++;
                }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
                {
                    ShellLogger.Warning($"RodaPaths: {src} stays where it is: {ex.Message}");
                }
            }
            try { Directory.Delete(from); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }   // something stayed
            ShellLogger.Info($"RodaPaths: moved {moved} of Roda's files and folders from {from} into {to} (2775A).");
        }
#endif

        /// <summary>The file to read: the new one when it exists, otherwise the old one when that exists, otherwise
        /// the new one (so "not found" logic sees the new name).</summary>
        public static string ReadPath(string newFile, string oldFile)
        {
            try
            {
                if (!File.Exists(newFile) && !string.IsNullOrEmpty(oldFile) && File.Exists(oldFile))
                {
                    ShellLogger.Info($"RodaPaths: {newFile} not found; reading the old {oldFile} (the next save writes the new file).");
                    return oldFile;
                }
            }
            catch
            {
                // fall through to the new name
            }
            return newFile;
        }
    }
}
