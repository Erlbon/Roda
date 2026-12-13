// Roda addition (12 Dec 2026, 2770A step 1). Licensed under the Apache License 2.0, like the rest of this tree.
// Every place Roda keeps something, asked here and nowhere else (Erlend, 12 Dec 2026: one Roda folder for all content,
// anywhere the user chooses, "less Windows-like, and more portable"; ROADMAP section 3al).
//
// Step 1 moves nothing: the places are the ones Roda used before, only named here once.
//   Root           the Roda folder: C:\Roda (the system drive's root) by default; large files and parts (2642B)
//   LocalData      %LOCALAPPDATA%\Roda: settings.json, Logs, updates and other small files (into Root with 2774B)
//   RoamingData    %APPDATA%\Roda: the Programs menu and stacks files (into Root with 2774B)
//   Spokes         Root\Spokes\<Name>, one folder per Spoke (2771B, step 2)
// Step 3 (13 Dec 2026): the chosen folder (2773), kept in HKCU\Software\Roda; RodaFolderMove moves the contents (2772A).
// Step 5 changes only this file: everything in Root (2774B).
using System;
using System.IO;
using System.Linq;

namespace Roda.Places
{
    public enum FolderStep { Go, KeepQuietly, Ask }

    public static class RodaFolder
    {
        public const string Name = "Roda";

        /// <summary>For tests: a Roda folder of their own instead of C:\Roda.</summary>
        public static string? RootOverride { get; set; }

        /// <summary>For tests: a folder of their own instead of %LOCALAPPDATA%\Roda and %APPDATA%\Roda.</summary>
        public static string? DataOverride { get; set; }

        /// <summary>C:\Roda on the system drive, the default Roda folder.</summary>
        public static string DefaultRoot => Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\", Name);

        // Beside the setup's Install_Dir, so the setup reads it too (2773); not in settings.json, which moves into the
        // folder itself with 2774B.
        public const string ChoiceKey = @"Software\Roda";
        public const string ChoiceValue = "Folder";

        private static string _chosen;
        private static bool _chosenRead;

        /// <summary>The folder the user chose (2773); null while nobody has chosen, and C:\Roda is used.</summary>
        public static string Chosen
        {
            get
            {
                if (!_chosenRead)
                {
                    using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ChoiceKey);
                    string value = key?.GetValue(ChoiceValue) as string;
                    _chosen = string.IsNullOrWhiteSpace(value) ? null : value.TrimEnd('\\');
                    _chosenRead = true;
                }
                return _chosen;
            }
        }

        /// <summary>True once the folder was chosen: the setup, the first download and Settings ask only until then.</summary>
        public static bool IsChosen => Chosen != null;

        /// <summary>2773, step 4: what the first put in the folder does. Go on when a folder is set; keep the folder
        /// quietly when it already holds Roda's things (put there before Roda asked); else ask.</summary>
        public static FolderStep FirstPut(bool chosen, string root)
        {
            if (chosen) return FolderStep.Go;
            return Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root).Any() ? FolderStep.KeepQuietly : FolderStep.Ask;
        }

        /// <summary>Keeps <paramref name="folder"/> as the Roda folder. Moving what is in it is RodaFolderMove's.</summary>
        public static void Choose(string folder)
        {
            folder = Path.GetFullPath(folder).TrimEnd('\\');
            using (var key = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(ChoiceKey))
                key.SetValue(ChoiceValue, folder);
            _chosen = folder;
            _chosenRead = true;
        }

        /// <summary>The Roda folder: machines, QEMU, drivers, Android, parts.</summary>
        public static string Root => RootOverride ?? Chosen ?? DefaultRoot;

        /// <summary>%LOCALAPPDATA%\Roda today: settings.json, Logs, Updates, web data, AI profiles and pictures.</summary>
        public static string LocalData => DataOverride != null ? Path.Combine(DataOverride, "Local")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);

        /// <summary>%APPDATA%\Roda today: AppConfig.xml and StacksConfig.xml.</summary>
        public static string RoamingData => DataOverride != null ? Path.Combine(DataOverride, "Roaming")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);

        /// <summary>The Roda folder's Spokes: one folder per Spoke, Spokes\&lt;Name&gt; (2771B).</summary>
        public static string Spokes => Path.Combine(Root, "Spokes");

        // The Roda folder's other subfolders (Machines, QEMU, Drivers, Android, WineDroid, scrcpy) are named in
        // Roda.Machines' RodaDrive, from Root.

        // Roda's own small files
        public static string Logs => Path.Combine(LocalData, "Logs");
        public static string SettingsFile => Path.Combine(LocalData, "settings.json");
        public static string Updates => Path.Combine(LocalData, "Updates");
        public static string ApkQueue => Path.Combine(LocalData, "add-apk");
        public static string AiPictures => Path.Combine(LocalData, "AiPictures");
        public static string Web => Path.Combine(LocalData, "Web");
        public static string Clipboard => Path.Combine(LocalData, "Clipboard");

        /// <summary>A named folder in Roda's small files, e.g. the AI client profiles.</summary>
        public static string InLocalData(string name) => Path.Combine(LocalData, name);
    }
}
