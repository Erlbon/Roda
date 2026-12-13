// Roda addition (10 Dec 2026, 2642B; moved here from Roda.Machines' RodaDrive 13 Dec 2026 for 2775A, so the Home
// folder gets the same rules). Licensed under the Apache License 2.0, like the rest of this tree.
// A folder made on C:\ inherits C:\'s own permissions, which on a usual Windows let every signed-in account read,
// change and delete it, so Roda sets the permissions itself:
//   shared    SYSTEM and Administrators full; signed-in accounts may look in and make a folder (this folder only); the
//             account that makes a folder below gets full control of it (CREATOR OWNER). The Roda folder, Machines, Home.
//   private   SYSTEM, Administrators and this account, nobody else; not inherited. A machine's folder, Android.
//   program   SYSTEM and Administrators full; this account may change it; every account may read and run it. QEMU,
//             Drivers (one copy for the PC).
using System.IO;
using System.Security.AccessControl;
using System.Security.Principal;

namespace Roda.Places
{
    public static class RodaFolderAccess
    {
        private static readonly SecurityIdentifier LocalSystem = new SecurityIdentifier(WellKnownSidType.LocalSystemSid, null);
        private static readonly SecurityIdentifier Admins = new SecurityIdentifier(WellKnownSidType.BuiltinAdministratorsSid, null);
        private static readonly SecurityIdentifier Users = new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null);
        private static readonly SecurityIdentifier SignedIn = new SecurityIdentifier(WellKnownSidType.AuthenticatedUserSid, null);
        private static readonly SecurityIdentifier CreatorOwner = new SecurityIdentifier(WellKnownSidType.CreatorOwnerSid, null);
        private const InheritanceFlags All = InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit;

        private static DirectorySecurity Protected()
        {
            var s = new DirectorySecurity();
            s.SetAccessRuleProtection(true, false);   // C:\'s own rules no longer apply
            s.AddAccessRule(new FileSystemAccessRule(LocalSystem, FileSystemRights.FullControl, All, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(Admins, FileSystemRights.FullControl, All, PropagationFlags.None, AccessControlType.Allow));
            return s;
        }

        public static void SetShared(string folder)
        {
            var s = Protected();
            s.AddAccessRule(new FileSystemAccessRule(SignedIn,
                FileSystemRights.ReadAndExecute | FileSystemRights.CreateDirectories, InheritanceFlags.None, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(CreatorOwner, FileSystemRights.FullControl, All, PropagationFlags.InheritOnly, AccessControlType.Allow));
            new DirectoryInfo(folder).SetAccessControl(s);
        }

        public static void SetPrivate(string folder)
        {
            var s = Protected();
            s.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.FullControl, All, PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(folder).SetAccessControl(s);
        }

        public static void SetProgramFolder(string folder)
        {
            var s = Protected();
            s.AddAccessRule(new FileSystemAccessRule(Users, FileSystemRights.ReadAndExecute, All, PropagationFlags.None, AccessControlType.Allow));
            s.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User, FileSystemRights.Modify, All, PropagationFlags.None, AccessControlType.Allow));
            new DirectoryInfo(folder).SetAccessControl(s);
        }
    }
}
