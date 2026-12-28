// Roda addition (28 Dec 2026, card 4250B; moved out of HyperV.cs, 1935A). Licensed under the Apache License 2.0, like the
// rest of this tree. This account in one of Windows' own local groups. A group is named by its SID, so a translated
// Windows works too.
using System;
using System.Diagnostics;
using System.Management;
using System.Security.Principal;
using Roda.Common;

namespace Roda.Machines
{
    public static class WindowsGroup
    {
        /// <summary>The group "Performance Log Users": its members may read Windows' event traces.</summary>
        public const string PerformanceLogUsers = "S-1-5-32-559";

        /// <summary>True when this account signed in as a member of the group, or runs elevated.</summary>
        public static bool Has(string groupSid)
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                if (principal.IsInRole(new SecurityIdentifier(groupSid))) return true;
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>The account was added to the group but has not signed out and in yet: Windows only reads group
        /// membership at sign-in. Read from the group itself.</summary>
        public static bool AddedButNotSignedInAgain(string groupSid)
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                string me = identity.User?.Value;
                using var searcher = new ManagementObjectSearcher(@"root\cimv2",
                    $"SELECT * FROM Win32_Group WHERE LocalAccount=TRUE AND SID='{groupSid}'");
                foreach (ManagementObject group in searcher.Get())
                {
                    foreach (ManagementObject member in group.GetRelated("Win32_Account", "Win32_GroupUser", null, null, "PartComponent", "GroupComponent", false, null))
                    {
                        if (string.Equals(member["SID"] as string, me, StringComparison.OrdinalIgnoreCase)) return true;
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        /// <summary>Adds this account to the group. Windows' own administrator box asks first. Returns false when it was
        /// cancelled or failed.</summary>
        public static bool AddThisAccount(string groupSid)
        {
            string account;
            using (var identity = WindowsIdentity.GetCurrent()) account = identity.Name;
            string script = AdministratorScript.OnlyWindowsCommands + "Add-LocalGroupMember -SID " + AdministratorScript.PsLiteral(groupSid) + " -Member " + AdministratorScript.PsLiteral(account) + " -ErrorAction Stop";
            string encoded = Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
            try
            {
                using var p = Process.Start(new ProcessStartInfo(Remote.PowerShellPath,
                    "-NoProfile -NonInteractive -WindowStyle Hidden -EncodedCommand " + encoded)
                { UseShellExecute = true, Verb = "runas", WindowStyle = ProcessWindowStyle.Hidden });
                p?.WaitForExit(60000);
                return p != null && p.HasExited && p.ExitCode == 0;
            }
            catch
            {
                return false;   // the administrator box was cancelled
            }
        }
    }
}
