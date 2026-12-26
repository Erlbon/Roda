// Roda addition (12 Dec 2026, 2770A step 1). Licensed under the Apache License 2.0, like the rest of this tree.
// Every place Roda keeps something, asked here and nowhere else (the owner, 12 Dec 2026: one Roda folder for all content,
// anywhere the user chooses, "less Windows-like, and more portable"; ROADMAP section 3al).
//
//   Root           the Roda folder: C:\Roda (the system drive's root) by default; large files and parts (2642B)
//   System         Root\System: Roda itself, one copy for the PC (2775A, step 5)
//   Home           Root\Home\<account>: settings.json, Logs, the Programs menu, stacks and other small files (2775A)
//   Spokes         Root\Spokes\<Name>, one folder per Spoke (2771B, step 2)
// Step 3 (13 Dec 2026): the chosen folder (2773), kept in HKCU\Software\Roda; RodaFolderMove moves the contents (2772A).
// Step 5 (13 Dec 2026): Roda finds its folder from where it runs (2776A): Roda.exe in <folder>\System means <folder>.
// Only such a Roda keeps its small files in Home; a Roda run from elsewhere (a build being tested, the tests) keeps the
// profile's places until an installed Roda moved them, so a test run never moves anybody's settings. RodaPE keeps its own.
using System;
using System.IO;
using System.Linq;

namespace Roda.Places
{
    public enum FolderStep { Go, KeepQuietly, Ask }

    public static class RodaFolder
    {
        public const string Name = "Roda";
        public const string SystemName = "System";
        public const string HomeName = "Home";

        /// <summary>For tests, and for the move window (which reads from the old folder): a Roda folder of their own.</summary>
        public static string? RootOverride { get; set; }

        /// <summary>For tests: a folder of their own instead of Home and the profile's places.</summary>
        public static string? DataOverride { get; set; }

        /// <summary>C:\Roda on the system drive, the default Roda folder.</summary>
        public static string DefaultRoot => Path.Combine(Path.GetPathRoot(Environment.SystemDirectory) ?? @"C:\", Name);

        // Beside the setup's Install_Dir, so the setup and the Spokes read it too (2773, 2776A).
        public const string ChoiceKey = @"Software\Roda";
        public const string ChoiceValue = "Folder";

        private static string? _chosen;
        private static bool _chosenRead;

        /// <summary>The folder the user chose (2773); null while nobody has chosen, and C:\Roda is used.</summary>
        public static string? Chosen
        {
            get
            {
                if (!_chosenRead)
                {
                    using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(ChoiceKey);
                    string? value = key?.GetValue(ChoiceValue) as string;
                    _chosen = string.IsNullOrWhiteSpace(value) ? null : value.TrimEnd('\\');
                    _chosenRead = true;
                }
                return _chosen;
            }
        }

        /// <summary>True once the folder was chosen: the setup, the first download and Settings ask only until then.</summary>
        public static bool IsChosen => Chosen != null;

        /// <summary>2773, step 4: what the first put in the folder does. Go on when a folder is set; keep the folder
        /// quietly when it already holds Roda's things (put there before Roda asked); else ask. Roda itself and the
        /// accounts' small files (System, Home) do not count: they are there from the first start.</summary>
        public static FolderStep FirstPut(bool chosen, string root)
        {
            if (chosen) return FolderStep.Go;
            bool things = Directory.Exists(root) && Directory.EnumerateFileSystemEntries(root)
                .Any(e => !Path.GetFileName(e).Equals(SystemName, StringComparison.OrdinalIgnoreCase)
                       && !Path.GetFileName(e).Equals(HomeName, StringComparison.OrdinalIgnoreCase));
            return things ? FolderStep.KeepQuietly : FolderStep.Ask;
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

        /// <summary>2776A: the Roda folder this Roda runs from (Roda.exe in &lt;folder&gt;\System), or null.</summary>
        public static string? FromProgram =>
#if RODAPE
            null;
#else
            RootOf(AppContext.BaseDirectory);
#endif

        internal static string? RootOf(string programFolder)
        {
            string dir = programFolder.TrimEnd('\\');
            return Path.GetFileName(dir).Equals(SystemName, StringComparison.OrdinalIgnoreCase) ? Path.GetDirectoryName(dir) : null;
        }

        /// <summary>2776A: the note in the registry follows the folder Roda runs from, for the setup and the Spokes.
        /// True when it changed.</summary>
        public static bool NoteWhereRodaRuns()
        {
            string? here = FromProgram;
            if (here == null || string.Equals(here, Chosen, StringComparison.OrdinalIgnoreCase)) return false;
            Choose(here);
            return true;
        }

        /// <summary>The Roda folder this account's note names (<paramref name="noted"/>), when another account has moved Roda from there
        /// to <paramref name="here"/>: nothing is left, or, after a move to another drive, only accounts' own homes and machines. Else null.</summary>
        public static string? MovedAwayFrom(string? noted, string here)
        {
            if (noted == null || string.Equals(noted, here, StringComparison.OrdinalIgnoreCase) || !Directory.Exists(Path.GetPathRoot(noted))) return null;
            bool more = Directory.Exists(noted) && Directory.EnumerateFileSystemEntries(noted)
                .Any(e => !Path.GetFileName(e).Equals(HomeName, StringComparison.OrdinalIgnoreCase) && !Path.GetFileName(e).Equals("Machines", StringComparison.OrdinalIgnoreCase));
            return more ? null : noted;
        }

        /// <summary>The Roda folder: Roda itself, the accounts' homes, machines, QEMU, drivers, Android, parts.</summary>
        public static string Root => RootOverride ?? FromProgram ?? Chosen ?? DefaultRoot;

        /// <summary>Root\System: Roda itself (2775A).</summary>
        public static string SystemFolder => Path.Combine(Root, SystemName);

        /// <summary>Root\Home: one folder per account (2775A).</summary>
        public static string HomeFolder => Path.Combine(Root, HomeName);

        /// <summary>Root\Home\&lt;account&gt;: this account's settings, logs and lists (2775A).</summary>
        public static string Home => Path.Combine(HomeFolder, Environment.UserName);

        /// <summary>Where Roda kept its small files before 2775A: %LOCALAPPDATA%\Roda and %APPDATA%\Roda.</summary>
        public static string OldLocalData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), Name);
        public static string OldRoamingData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), Name);

        private static bool? _usesHome;

        private static bool UsesHome => _usesHome ??= UsesHomeFor(FromProgram, Home);

        /// <summary>An installed Roda (one that runs from a Roda folder) keeps its small files in Home; any other Roda
        /// only once an installed one has put settings there.</summary>
        internal static bool UsesHomeFor(string? fromProgram, string home) =>
#if RODAPE
            false;
#else
            fromProgram != null || File.Exists(Path.Combine(home, "settings.json"));
#endif

        /// <summary>Home (2775A), or %LOCALAPPDATA%\Roda for a Roda that does not use it yet: settings.json, Logs,
        /// Updates, web data, AI profiles and pictures.</summary>
        public static string LocalData => DataOverride != null ? Path.Combine(DataOverride, "Local") : UsesHome ? Home : OldLocalData;

        /// <summary>Home (2775A), or %APPDATA%\Roda: AppConfig.xml and StacksConfig.xml.</summary>
        public static string RoamingData => DataOverride != null ? Path.Combine(DataOverride, "Roaming") : UsesHome ? Home : OldRoamingData;

        /// <summary>Makes Home\&lt;account&gt; when it is missing. Home is shared (each account makes its own folder
        /// there, which is then its alone); a drive without permissions (a FAT stick) just gets the folders.</summary>
        public static string EnsureHome()
        {
            string home = Home;
            if (Directory.Exists(home)) return home;
            if (!Directory.Exists(HomeFolder))
            {
                Directory.CreateDirectory(HomeFolder);
                try { RodaFolderAccess.SetShared(HomeFolder); }
                catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is PlatformNotSupportedException || e is InvalidOperationException) { }
            }
            Directory.CreateDirectory(home);
            return home;
        }

        /// <summary>The Roda folder's Spokes: one folder per Spoke, Spokes\&lt;Name&gt; (2771B).</summary>
        public static string Spokes => Path.Combine(Root, "Spokes");

        // The Roda folder's other subfolders (Machines, QEMU, Drivers, Android, Aesop Fenestra, scrcpy) are named in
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
