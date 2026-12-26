// Roda addition (10 Dec 2026, 2642B). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's large files live in a folder at the root of the system drive (the owner: "the point is that it should be in the
// root"): C:\Roda\Machines, C:\Roda\QEMU, C:\Roda\Drivers. Roda sets their permissions itself (Roda.Places'
// RodaFolderAccess): C:\Roda and Machines shared, a machine's folder private, QEMU and Drivers program folders.
using System;
using System.Collections.Generic;
using System.IO;
using Roda.Places;

namespace Roda.Machines
{
    public static class RodaDrive
    {
        /// <summary>For tests: a root of their own instead of the Roda folder.</summary>
        public static string RootOverride { get; set; }

        /// <summary>The Roda folder (C:\Roda by default; Roda.Places.RodaFolder, 2770A).</summary>
        public static string Root => RootOverride ?? Roda.Places.RodaFolder.Root;

        public static string Machines => Path.Combine(Root, "Machines");
        public static string Qemu => Path.Combine(Root, "QEMU");
        public static string Drivers => Path.Combine(Root, "Drivers");

        /// <summary>C:\Roda\Android: the Android room's Aesop Fenestra prefix, its apps and their data (2654B).</summary>
        public static string Android => Path.Combine(Root, "Android");

        /// <summary>C:\Roda\AesopFenestra: "Get Roda's Aesop Fenestra" puts the engine here (2657A).</summary>
        public static string AesopFenestra => Path.Combine(Root, "AesopFenestra");

        /// <summary>C:\Roda\scrcpy: the scrcpy part, with the adb that comes with it (Milestone A, your phone in Roda).</summary>
        public static string Scrcpy => Path.Combine(Root, "scrcpy");

        /// <summary>C:\Roda\Backups\Phones: user phone backups (3872A, private per-phone folders).</summary>
        public static string PhoneBackups => Path.Combine(Root, "Backups", "Phones");

        /// <summary>Makes C:\Roda\Android when it is missing: SYSTEM, Administrators and this account, nobody else, as a
        /// machine's folder (the apps' data is the account's own). Returns the folder.</summary>
        public static string EnsurePrivateFolder(string folder)
        {
            EnsureShared(Root);
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                if (RootOverride == null) RodaFolderAccess.SetPrivate(folder);
            }
            return folder;
        }

        /// <summary>Makes C:\Roda\Machines (and C:\Roda) with Roda's permissions when they are missing. Returns the
        /// folder; throws when it cannot be made.</summary>
        public static string EnsureMachines()
        {
            EnsureShared(Root);
            EnsureShared(Machines);
            return Machines;
        }

        /// <summary>Makes C:\Roda\QEMU or C:\Roda\Drivers with Roda's permissions when it is missing.</summary>
        public static string EnsureProgramFolder(string folder)
        {
            EnsureShared(Root);
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                if (RootOverride == null) RodaFolderAccess.SetProgramFolder(folder);
            }
            return folder;
        }

        /// <summary>Makes a machine's own folder under <paramref name="parent"/>: only this account, SYSTEM and
        /// Administrators.</summary>
        public static string MakeMachineFolder(string parent, string name)
        {
            string folder = Path.Combine(parent, name);
            if (Directory.Exists(folder)) throw new IOException(MachinesText.L("There is already a folder {0}.", folder));
            Directory.CreateDirectory(folder);
            if (RootOverride == null) RodaFolderAccess.SetPrivate(folder);
            return folder;
        }

        /// <summary>2772A: after the Roda folder moved from <paramref name="from"/>, each machine's machine.json and each
        /// Android app's shortcut name the new place. Returns the machines and shortcuts it could not change.</summary>
        public static List<string> AfterMove(string from, string to, string shortcutFolder = null)
        {
            var failed = new List<string>();
            if (Directory.Exists(Machines))
            {
                foreach (string folder in Directory.GetDirectories(Machines))
                {
                    try
                    {
                        var c = QemuMachineConfig.Load(folder);
                        if (c == null) continue;
                        string disk = c.Disk, baseDisk = c.BaseDisk, cd = c.Cd, driverCd = c.DriverCd;
                        c.Disk = Roda.Places.RodaFolderMove.Rebase(c.Disk, from, to);
                        c.BaseDisk = Roda.Places.RodaFolderMove.Rebase(c.BaseDisk, from, to);
                        c.Cd = Roda.Places.RodaFolderMove.Rebase(c.Cd, from, to);
                        c.DriverCd = Roda.Places.RodaFolderMove.Rebase(c.DriverCd, from, to);
                        if (c.Disk != disk || c.BaseDisk != baseDisk || c.Cd != cd || c.DriverCd != driverCd) c.Save(folder);
                    }
                    catch (Exception e) when (e is IOException || e is UnauthorizedAccessException)
                    {
                        failed.Add(folder);   // another account's machine
                    }
                }
            }
            try
            {
                AndroidShortcuts.Rebase(from, to, shortcutFolder);
                if (shortcutFolder == null) WebAppShortcuts.Rebase(from, to);   // 3910C: the web apps' shortcuts start Roda.exe too
            }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException || e is System.Runtime.InteropServices.COMException)
            {
                failed.Add(shortcutFolder ?? AndroidShortcuts.Folder);
            }
            return failed;
        }

        private static void EnsureShared(string folder)
        {
            if (Directory.Exists(folder)) return;
            Directory.CreateDirectory(folder);
            if (RootOverride == null) RodaFolderAccess.SetShared(folder);
        }

    }
}
