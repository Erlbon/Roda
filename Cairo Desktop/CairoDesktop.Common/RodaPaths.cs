// Roda addition (2 Dec 2026, card 439A). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's own data places, and the one-time move from Cairo's names:
//   %LOCALAPPDATA%\Roda            settings.json, Logs, Themes   (was %LOCALAPPDATA%\Cairo Desktop)
//   %APPDATA%\Roda\AppConfig.xml   Programs menu categories      (was %APPDATA%\CairoAppConfig.xml)
//   %APPDATA%\Roda\StacksConfig.xml  stacks                      (was %APPDATA%\CairoStacksConfig.xml)
// When the new data folder does not exist yet and the old one does, settings.json is copied over once. The two XML
// files are read from the old place while the new one is missing; the next save writes the new one. Old files are
// never changed or deleted.

using System;
using System.IO;
using ManagedShell.Common.Logging;

namespace CairoDesktop.Common
{
    public static class RodaPaths
    {
        public const string Name = "Roda";

        private static readonly object _migrateLock = new object();
        private static bool _migrated;

        private static string LocalAppData => Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        private static string RoamingAppData => Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);

        private static string NewDataFolder => Path.Combine(LocalAppData, Name);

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
        public static string RoamingFolder => Path.Combine(RoamingAppData, Name);

        public static string AppConfigFile => Path.Combine(RoamingFolder, "AppConfig.xml");

        public static string OldAppConfigFile => Path.Combine(RoamingAppData, "CairoAppConfig.xml");

        public static string StacksConfigFile => Path.Combine(RoamingFolder, "StacksConfig.xml");

        public static string OldStacksConfigFile => Path.Combine(RoamingAppData, "CairoStacksConfig.xml");

        /// <summary>Once per run: when %LOCALAPPDATA%\Roda does not exist and %LOCALAPPDATA%\Cairo Desktop does,
        /// creates the new folder and copies settings.json into it. Never throws.</summary>
        public static void MigrateDataFolderOnce()
        {
            lock (_migrateLock)
            {
                if (_migrated) return;
                _migrated = true;

                try
                {
                    string newFolder = NewDataFolder;
                    if (Directory.Exists(newFolder) || !Directory.Exists(OldDataFolder)) return;

                    Directory.CreateDirectory(newFolder);
                    string oldSettings = Path.Combine(OldDataFolder, "settings.json");
                    string newSettings = Path.Combine(newFolder, "settings.json");
                    if (File.Exists(oldSettings))
                    {
                        File.Copy(oldSettings, newSettings, false);
                        ShellLogger.Info($"RodaPaths: copied {oldSettings} to {newSettings} (one-time move from the old name).");
                    }
                }
                catch (Exception ex)
                {
                    ShellLogger.Warning($"RodaPaths: could not copy the old settings from {OldDataFolder}: {ex.Message}");
                }
            }
        }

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
