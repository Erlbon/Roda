// Roda addition (10 Dec 2026, 2642B). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's large files live in a folder at the root of the system drive (Erlend: "the point is that it should be in the
// root"): C:\Roda\Machines, C:\Roda\QEMU, C:\Roda\Drivers. Settings and logs stay in %LOCALAPPDATA%\Roda.
// A folder made on C:\ inherits C:\'s own permissions, which on a usual Windows let every signed-in account read,
// change and delete it, so Roda sets the permissions itself:
//   C:\Roda, C:\Roda\Machines   SYSTEM and Administrators full; signed-in accounts may look in and make a folder
//                                 (this folder only); the account that makes a folder below gets full control of it
//                                 (CREATOR OWNER).
//   C:\Roda\Machines\<machine>   SYSTEM, Administrators and the account that made it, nobody else; not inherited.
//   C:\Roda\QEMU, C:\Roda\Drivers  SYSTEM and Administrators full; the account that fetched it may change it; every
//                                 account may read and run it (one QEMU for the PC).
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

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

        /// <summary>C:\Roda\Android: the Android room's WineDroid prefix, its apps and their data (2654B).</summary>
        public static string Android => Path.Combine(Root, "Android");

        /// <summary>C:\Roda\WineDroid: "Get Roda's WineDroid" puts the engine here (2657A).</summary>
        public static string WineDroid => Path.Combine(Root, "WineDroid");

        /// <summary>C:\Roda\scrcpy: the scrcpy part, with the adb that comes with it (Milestone A, your phone in Roda).</summary>
        public static string Scrcpy => Path.Combine(Root, "scrcpy");

        /// <summary>Makes C:\Roda\Android when it is missing: SYSTEM, Administrators and this account, nobody else, as a
        /// machine's folder (the apps' data is the account's own). Returns the folder.</summary>
        public static string EnsurePrivateFolder(string folder)
        {
            EnsureShared(Root);
            if (!Directory.Exists(folder))
            {
                Directory.CreateDirectory(folder);
                if (RootOverride == null) SetPrivateAccess(folder);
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
                SetProgramFolderAccess(folder);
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
            if (RootOverride == null) SetPrivateAccess(folder);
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
            if (RootOverride == null) SetSharedAccess(folder);
        }

        private static readonly SecurityIdentifier System = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        private static readonly SecurityIdentifier Admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        private static readonly SecurityIdentifier Users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
        private static readonly SecurityIdentifier SignedIn = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);
        private static readonly SecurityIdentifier CreatorOwner = new SecurityIdentifier(WellKnownSidType.CreatorOwnerSid, null);
        private const InheritanceFlags All = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

        private static DirectorySecurity Protected()
        {
            var s = new DirectorySecurity();
            s.SetAccessRuleProtection(true, false);   // C:\'s own rules no longer apply
            s.AddAccessRule(new FileSystemAccessRule(System, FileSystemRights.FullControl, All, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(Admins, FileSystemRights.FullControl, All, PropagationFlags.None, AccessControlType.Allow));
            return s;
        }

        private static void SetSharedAccess(string folder)
        {
            var s = Protected();
            s.AddAccessRule(new FileSystemAccessRule(SignedIn,
                FileSystemRights.ReadAndExecute | FileSystemRights.CreateDirectories, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(CreatorOwner, FileSystemRights.FullControl, All, PropagationFlags.InheritOnly, AccessControlType.Allow));
            new DirectoryInfo(folder).SetAccessControl(s);
        }

        private static void SetPrivateAccess(string folder)
        {
            var s = Protected();
            s.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.FullControl, All, PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(folder).SetAccessControl(s);
        }

        private static void SetProgramFolderAccess(string folder)
        {
            if (RootOverride != null) return;
            var s = Protected();
            s.AddAccessRule(new FileSystemAccessRule(Users, FileSystemRights.ReadAndExecute, All, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.Modify, All, PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(folder).SetAccessControl(s);
        }
    }
}
