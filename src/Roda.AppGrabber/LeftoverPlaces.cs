// Roda addition (new file, 25 Dec 2026, card 4278A). Licensed under the Apache License 2.0. Desktop build only.
// Where an uninstalled program's leftovers are looked for, and what may never be offered whatever its name says. Paths are
// compared folder by folder as Windows itself names them (RealPath), so a short name or another drive letter for the same
// folder hides nothing.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using Microsoft.Win32;
using Microsoft.Win32.SafeHandles;
using ManagedShell.Common.Logging;
using Roda.Places;

namespace Roda.AppGrabber
{
    /// <summary>A place whose folders or keys are looked through. Shared: every account on the PC has it in common.</summary>
    public sealed record LeftoverRoot(string Path, bool Shared);

    public sealed class LeftoverPlaces
    {
        public IReadOnlyList<LeftoverRoot> Folders { get; init; } = Array.Empty<LeftoverRoot>();
        public IReadOnlyList<LeftoverRoot> Keys { get; init; } = Array.Empty<LeftoverRoot>();
        /// <summary>Folders that hold many programs' things: never offered themselves, nor a folder they lie in.</summary>
        public IReadOnlyList<string> Holders { get; init; } = Array.Empty<string>();
        /// <summary>Windows', Roda's and the user's own folders: nothing in them is offered either.</summary>
        public IReadOnlyList<string> Closed { get; init; } = Array.Empty<string>();

        // folders and keys that Windows or many programs share, by name
        private static readonly HashSet<string> Shared = new HashSet<string>(new[]
        {
            "Common Files|Common|Packages|Package Cache|Programs|Program Files|Program Files (x86)|ProgramData|Temp|Tmp|WindowsApps|ModifiableWindowsApps|WindowsPowerShell".Split('|'),
            "WindowsHolographicDevices|Internet Explorer|Reference Assemblies|Uninstall Information|InstallShield Installation Information|Installer|MSBuild|dotnet|NuGet".Split('|'),
            "SoftwareDistribution|USOPrivate|USOShared|ssh|regid.1991-06.com.microsoft|Application Data|Local Settings|Desktop|Documents|Downloads|Templates|Start Menu".Split('|'),
            "Favorites|History|Temporary Internet Files|VirtualStore|Publishers|Comms|ConnectedDevicesPlatform|CrashDumps|D3DSCache|PeerDistRepub|PlaceholderTileLogoFolder".Split('|'),
            "Public|Default|OneDrive|Classes|Clients|Policies|RegisteredApplications|WOW6432Node|AppDataLow|ODBC|OEM|OpenSSH|Khronos|Partner|DefaultUserEnvironment".Split('|'),
            "SyncEngines|Netscape|MozillaPlugins|Intel|AMD|NVIDIA|NVIDIA Corporation|Realtek|Spokes|Roda".Split('|'),
        }.SelectMany(n => n), StringComparer.OrdinalIgnoreCase);

        /// <summary>A name that is Windows', Microsoft's, a driver maker's, Roda's or shared by many programs.</summary>
        public static bool IsSharedName(string name)
        {
            string first = name.Trim().Split(' ', '.', '-', '_')[0];
            return Shared.Contains(name.Trim()) || first.Equals("Microsoft", StringComparison.OrdinalIgnoreCase) || first.Equals("Windows", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>True for a folder that may not be offered: one of <see cref="Holders"/> or <see cref="Closed"/> or a folder
        /// around one of them, a folder in <see cref="Closed"/>, a folder that holds or lies in one of
        /// <paramref name="othersUse"/>, a shared name, a link or a folder behind one, or not on a drive in this PC.</summary>
        public bool MayNotTake(string folder, IEnumerable<string> othersUse) =>
            !IsOnOwnDrive(folder) || IsSharedName(LastName(folder)) || SaysNothing(folder)
            || othersUse.Any(o => RodaFolderMove.IsInside(folder, o) || RodaFolderMove.IsInside(o, folder))
            || IsBehindLink(folder);

        /// <summary>True for a folder that is no program's own, even when Windows' list says that one is installed in it: it is one
        /// of <see cref="Holders"/> or <see cref="Closed"/>, holds one, or lies in a closed one.</summary>
        internal bool SaysNothing(string folder) =>
            Holders.Any(h => RodaFolderMove.IsInside(h, folder)) || Closed.Any(c => RodaFolderMove.IsInside(folder, c) || RodaFolderMove.IsInside(c, folder));

        private static bool IsOnOwnDrive(string folder) =>
            folder.Length > 3 && folder[1] == ':' && folder[2] == '\\' && new DriveInfo(folder).DriveType == DriveType.Fixed;

        internal static bool IsBehindLink(string path)
        {
            for (string p = path; p != null; p = Path.GetDirectoryName(p))
                if (Path.Exists(p) && (File.GetAttributes(p) & FileAttributes.ReparsePoint) != 0) return true;
            return false;
        }

        // a key's name may hold a "/", which Path.GetFileName takes for the end of a folder
        internal static string LastName(string path) => path.Substring(path.LastIndexOf('\\') + 1);

        /// <summary>The folders in a folder, without links to others; none when this account may not look into it.</summary>
        internal static IReadOnlyList<string> Below(string folder)
        {
            try
            {
                return new DirectoryInfo(folder).EnumerateDirectories("*", new EnumerationOptions { AttributesToSkip = FileAttributes.ReparsePoint, IgnoreInaccessible = true }).Select(d => d.Name).ToList();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return Array.Empty<string>();
            }
        }

        /// <summary>This PC's places, for the account Roda runs in.</summary>
        public static LeftoverPlaces OfThisPc() => From(Environment.GetFolderPath, MovedFolders().Concat(new[]
        {
            Path.GetTempPath(), Environment.GetEnvironmentVariable("PUBLIC"),
            AppContext.BaseDirectory, RodaFolder.Root, RodaFolder.LocalData, RodaFolder.RoamingData, RodaFolder.OldLocalData, RodaFolder.OldRoamingData,
        }));

        /// <param name="moreClosed">What is closed besides the folders that follow from <paramref name="Known"/>.</param>
        internal static LeftoverPlaces From(Func<Environment.SpecialFolder, string> Known, IEnumerable<string> moreClosed)
        {
            string profile = Known(Environment.SpecialFolder.UserProfile);
            string local = Known(Environment.SpecialFolder.LocalApplicationData);
            string roaming = Known(Environment.SpecialFolder.ApplicationData);
            string low = Path.Combine(profile, @"AppData\LocalLow");
            string shared = Known(Environment.SpecialFolder.CommonApplicationData);
            string programs = Known(Environment.SpecialFolder.ProgramFiles);
            string programs86 = Known(Environment.SpecialFolder.ProgramFilesX86);

            LeftoverRoot[] roots =
            {
                new(roaming, false), new(local, false), new(low, false), new(Path.Combine(local, "Programs"), false),
                new(shared, true), new(programs, true), new(programs86, true),
            };
            var closed = new List<string>
            {
                Known(Environment.SpecialFolder.Windows), Known(Environment.SpecialFolder.CommonProgramFiles), Known(Environment.SpecialFolder.CommonProgramFilesX86),
                Path.Combine(programs, "WindowsApps"), Path.Combine(shared, "Microsoft"), Path.Combine(shared, "Package Cache"),
                Path.Combine(local, "Microsoft"), Path.Combine(roaming, "Microsoft"), Path.Combine(low, "Microsoft"), Path.Combine(local, "Packages"), Path.Combine(local, "Temp"),
                Known(Environment.SpecialFolder.MyDocuments), Known(Environment.SpecialFolder.DesktopDirectory), Known(Environment.SpecialFolder.MyPictures),
                Known(Environment.SpecialFolder.MyMusic), Known(Environment.SpecialFolder.MyVideos), Known(Environment.SpecialFolder.Favorites),
            };
            closed.AddRange("Documents|Desktop|Downloads|Pictures|Music|Videos|Saved Games|OneDrive|Dropbox|Google Drive|iCloudDrive|Nextcloud|Box".Split('|').Select(n => Path.Combine(profile, n)));
            closed.AddRange(moreClosed);

            return new LeftoverPlaces
            {
                Folders = roots.Select(r => r with { Path = RealPath(r.Path) }).Where(r => r.Path != null).ToList(),
                Keys = new LeftoverRoot[] { new(@"HKCU\Software", false), new(@"HKLM\SOFTWARE", true), new(@"HKLM\SOFTWARE\WOW6432Node", true) },
                Holders = Real(Enum.GetValues<Environment.SpecialFolder>().Select(Known).Concat(roots.Select(r => r.Path))),
                Closed = Real(closed),
            };
        }

        /// <summary>The Downloads folder where the user has put it, and the folders that OneDrive and other cloud programs keep in
        /// step: from OneDrive's variables, and from Windows' list of such folders.</summary>
        private static IEnumerable<string> MovedFolders()
        {
            foreach (string name in new[] { "OneDrive", "OneDriveConsumer", "OneDriveCommercial" }) yield return Environment.GetEnvironmentVariable(name);
            const string downloads = "{374DE290-123F-4565-9164-39C4925E467B}";
            using (RegistryKey user = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Explorer\User Shell Folders")) yield return user?.GetValue(downloads) as string;
            using RegistryKey list = Registry.LocalMachine.OpenSubKey(@"SOFTWARE\Microsoft\Windows\CurrentVersion\Explorer\SyncRootManager");
            foreach (string provider in list?.GetSubKeyNames() ?? Array.Empty<string>())
            {
                using RegistryKey roots = list.OpenSubKey(provider + @"\UserSyncRoots");
                foreach (string account in roots?.GetValueNames() ?? Array.Empty<string>()) yield return roots.GetValue(account) as string;
            }
        }

        /// <summary>The paths as they are given and as Windows names them, without the empty ones.</summary>
        internal static List<string> Real(IEnumerable<string> paths) =>
            paths.Where(p => !string.IsNullOrWhiteSpace(p)).SelectMany(p => new[] { p.TrimEnd('\\'), RealPath(p) }).Where(p => p != null).Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        /// <summary>The path as Windows itself names it, with every link followed and every short name written out; null when it
        /// is not there or may not be opened.</summary>
        internal static string RealPath(string path)
        {
            using SafeFileHandle handle = CreateFileW(path, 0, ShareAll, IntPtr.Zero, OpenExisting, FolderToo, IntPtr.Zero);
            if (handle.IsInvalid) return null;
            var name = new StringBuilder(32768);
            int length = GetFinalPathNameByHandleW(handle, name, name.Capacity, 0);
            if (length == 0 || length >= name.Capacity) return null;
            string real = name.ToString();
            return real.StartsWith(@"\\?\UNC\", StringComparison.Ordinal) ? @"\\" + real.Substring(8) : real.StartsWith(@"\\?\", StringComparison.Ordinal) ? real.Substring(4) : real;
        }

        /// <summary>False when this account may not move the folder away. Nothing is changed.</summary>
        internal static bool MayMove(string folder)
        {
            using SafeFileHandle handle = CreateFileW(folder, 0x10000 /* DELETE */, ShareAll, IntPtr.Zero, OpenExisting, FolderToo | TheLinkItself, IntPtr.Zero);
            return !handle.IsInvalid || Marshal.GetLastWin32Error() != 5;   // ERROR_ACCESS_DENIED; in use is found out by the move
        }

        /// <summary>Deletes one file, empty folder or link; of a link only the link itself. A read-only one goes too, and its mark is not
        /// taken off first: a file elsewhere that shares its data (a hard link) has the same mark.</summary>
        internal static bool DeleteOne(FileSystemInfo what) => Mark(what, DeleteIt | 2 /* FILE_DISPOSITION_FLAG_POSIX_SEMANTICS: its name is gone at once */);

        /// <summary>True when <see cref="DeleteOne"/> could delete it now. A file is marked to go when it is closed, and the mark is taken off
        /// again before that: only this way does Windows tell of a program that runs from it. A folder cannot be marked while something is in it.</summary>
        internal static bool CanDelete(FileSystemInfo what) => what is DirectoryInfo ? MayMove(what.FullName) : Mark(what, DeleteIt, 0);

        private static bool Mark(FileSystemInfo what, params int[] marks)
        {
            using SafeFileHandle handle = CreateFileW(what.FullName, 0x10000 /* DELETE */, ShareAll, IntPtr.Zero, OpenExisting, FolderToo | TheLinkItself, IntPtr.Zero);
            if (!handle.IsInvalid && marks.All(mark => SetFileInformationByHandle(handle, FileDispositionInfoEx, ref mark, sizeof(int)))) return true;
            ShellLogger.Warning($"Quarantine: {what.FullName} cannot be deleted: {Marshal.GetLastPInvokeErrorMessage()}");
            return false;
        }

        private const int DeleteIt = 1 | 0x10;   // FILE_DISPOSITION_FLAG_DELETE, _IGNORE_READONLY_ATTRIBUTE
        private const int FileDispositionInfoEx = 21;
        private const int ShareAll = 7, OpenExisting = 3, FolderToo = 0x02000000 /* FILE_FLAG_BACKUP_SEMANTICS */, TheLinkItself = 0x00200000 /* FILE_FLAG_OPEN_REPARSE_POINT */;

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern SafeFileHandle CreateFileW(string path, int access, int share, IntPtr security, int creation, int flags, IntPtr template);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern bool SetFileInformationByHandle(SafeFileHandle file, int kind, ref int how, int size);
        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern int GetFinalPathNameByHandleW(SafeFileHandle file, StringBuilder path, int length, int flags);
    }
}
#endif
