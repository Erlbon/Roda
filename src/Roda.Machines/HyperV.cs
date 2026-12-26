// Roda addition (7 Dec 2026, 1930A-1935A, 1948B). Licensed under the Apache License 2.0, like the rest of this tree.
// Hyper-V through its own WMI interface, root\virtualization\v2. Reading needs the account to be in Hyper-V
// Administrators (or Roda to run as administrator); without it Hyper-V shows only the host, and Roda says so (1935A).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Management;
using System.Security.Principal;
using System.ServiceProcess;

namespace Roda.Machines
{
    public enum HyperVAvailability
    {
        /// <summary>Hyper-V is not on this PC (or its service is off): no section (1935A).</summary>
        NotInstalled,
        /// <summary>On, but this account may not use it: the section says so and offers to allow it.</summary>
        NoAccess,
        Ready,
    }

    public static class HyperV
    {
        private const string Namespace = @"root\virtualization\v2";

        /// <summary>The well-known SID of the local group "Hyper-V Administrators" (its name is translated).</summary>
        public const string AdministratorsGroupSid = "S-1-5-32-578";

        public static string VmConnectPath => Path.Combine(Environment.SystemDirectory, "vmconnect.exe");
        public static string ManagerPath => Path.Combine(Environment.SystemDirectory, "virtmgmt.msc");

        public static bool IsInstalled()
        {
            try
            {
                using var service = new ServiceController("vmms");
                return service.Status == ServiceControllerStatus.Running;
            }
            catch
            {
                return false;   // no such service
            }
        }

        /// <summary>True when this account is in Hyper-V Administrators or runs elevated.</summary>
        public static bool AccountMayUse()
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                var principal = new WindowsPrincipal(identity);
                if (principal.IsInRole(new SecurityIdentifier(AdministratorsGroupSid))) return true;
                return principal.IsInRole(WindowsBuiltInRole.Administrator);
            }
            catch
            {
                return false;
            }
        }

        /// <summary>The account was added to the group but has not signed out and in yet: Windows only reads group
        /// membership at sign-in. Read from the group itself.</summary>
        public static bool AddedButNotSignedInAgain()
        {
            try
            {
                using var identity = WindowsIdentity.GetCurrent();
                string me = identity.User?.Value;
                using var searcher = new ManagementObjectSearcher(@"root\cimv2",
                    $"SELECT * FROM Win32_Group WHERE LocalAccount=TRUE AND SID='{AdministratorsGroupSid}'");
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

        public static HyperVAvailability Availability()
        {
            if (!IsInstalled()) return HyperVAvailability.NotInstalled;
            return AccountMayUse() ? HyperVAvailability.Ready : HyperVAvailability.NoAccess;
        }

        /// <summary>The virtual machines and their states. Reading only. Machines are the Msvm_ComputerSystem objects
        /// whose Name is a GUID (the host's Name is the computer name; Caption is translated, so it is not used).</summary>
        public static List<Machine> ReadMachines()
        {
            var list = new List<Machine>();
            using var searcher = new ManagementObjectSearcher(Namespace, "SELECT Name, ElementName, EnabledState, OnTimeInMilliseconds FROM Msvm_ComputerSystem");
            foreach (ManagementObject vm in searcher.Get())
            {
                using (vm)
                {
                    string name = vm["Name"] as string;
                    if (!Guid.TryParse(name, out _)) continue;
                    int state = Convert.ToInt32(vm["EnabledState"] ?? 0);
                    var machine = new Machine
                    {
                        Id = "hyperv:" + name.ToLowerInvariant(),
                        Kind = MachineKind.HyperV,
                        InternalName = vm["ElementName"] as string ?? name,
                        State = HyperVStates.FromEnabledState(state),
                        Engine = "Hyper-V",
                    };
                    // 2924C: Hyper-V counts the time since the machine last came on
                    if (machine.State == MachineState.Running && vm["OnTimeInMilliseconds"] is object onTime)
                    {
                        machine.Started = DateTime.Now - TimeSpan.FromMilliseconds(Convert.ToInt64(onTime));
                    }
                    list.Add(machine);
                }
            }
            return list.OrderBy(m => m.InternalName, StringComparer.CurrentCultureIgnoreCase).ToList();
        }

        public static string GuidOf(Machine m) => m.Id.StartsWith("hyperv:") ? m.Id.Substring(7) : null;

        private static ManagementObject Find(string guid)
        {
            using var searcher = new ManagementObjectSearcher(Namespace, $"SELECT * FROM Msvm_ComputerSystem WHERE Name='{guid.Replace("'", "")}'");
            return searcher.Get().Cast<ManagementObject>().FirstOrDefault();
        }

        /// <summary>Asks Hyper-V for a state (start, turn off, save). Returns null when Hyper-V took the request, or
        /// Hyper-V's reason when it refused at once; a job that fails later is followed by <see cref="WaitForJob"/>.</summary>
        public static string RequestState(Machine m, int requestedState, Action<string> jobFailed = null)
        {
            try
            {
                using var vm = Find(GuidOf(m));
                if (vm == null) return "Hyper-V no longer has this machine.";
                using var inParams = vm.GetMethodParameters("RequestStateChange");
                inParams["RequestedState"] = (ushort)requestedState;
                using var result = vm.InvokeMethod("RequestStateChange", inParams, null);
                return FollowResult(result, jobFailed);
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        /// <summary>Shut down through the machine's integration services (the guest shuts itself down).</summary>
        public static string ShutDown(Machine m, Action<string> jobFailed = null)
        {
            try
            {
                string guid = GuidOf(m).Replace("'", "");
                using var searcher = new ManagementObjectSearcher(Namespace, $"SELECT * FROM Msvm_ShutdownComponent WHERE SystemName='{guid}'");
                using var component = searcher.Get().Cast<ManagementObject>().FirstOrDefault();
                if (component == null) return "This machine has no shutdown service (integration services are off or not installed). Use Turn off.";
                using var inParams = component.GetMethodParameters("InitiateShutdown");
                inParams["Force"] = false;
                inParams["Reason"] = "Shut down from Roda's Machines menu";
                using var result = component.InvokeMethod("InitiateShutdown", inParams, null);
                // Live test, 7 Dec 2026: a machine with no system running inside answered code 32768, shown as
                // "Hyper-V failed (code 32768)". Said in plain words instead.
                uint code = Convert.ToUInt32(result["ReturnValue"] ?? 0u);
                if (code == 32768 || code == 32775)
                    return MachinesText.L("The machine did not answer: no system is running inside yet, or its shutdown service is off. Turn off stops it at once.");
                return FollowResult(result, jobFailed);
            }
            catch (Exception ex)
            {
                return ex.Message;
            }
        }

        // 0 done, 4096 job started; anything else is an error code
        private static string FollowResult(ManagementBaseObject result, Action<string> jobFailed)
        {
            uint code = Convert.ToUInt32(result["ReturnValue"] ?? 0u);
            if (code == 0) return null;
            if (code == 4096)
            {
                string jobPath = result["Job"] as string;
                if (jobFailed != null && !string.IsNullOrEmpty(jobPath))
                {
                    System.Threading.Tasks.Task.Run(() =>
                    {
                        string reason = WaitForJob(jobPath, TimeSpan.FromMinutes(3));
                        if (reason != null) jobFailed(reason);
                    });
                }
                return null;
            }
            return code switch
            {
                32775 => MachinesText.L("The machine is not in a state that allows this."),
                32768 => MachinesText.L("Hyper-V failed (code {0}).", code),
                32769 => MachinesText.L("Hyper-V refused: access denied."),
                32770 => MachinesText.L("Hyper-V does not support this."),
                32772 => MachinesText.L("Hyper-V timed out."),
                _ => MachinesText.L("Hyper-V returned code {0}.", code),
            };
        }

        /// <summary>Waits for a Hyper-V job; null when it completed, otherwise its error text.</summary>
        public static string WaitForJob(string jobPath, TimeSpan timeout)
        {
            var until = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < until)
            {
                try
                {
                    using var job = new ManagementObject(jobPath);
                    job.Get();
                    int state = Convert.ToInt32(job["JobState"] ?? 0);
                    // 7 completed, 8 terminated, 9 killed, 10 exception
                    if (state == 7) return null;
                    if (state >= 8)
                    {
                        string text = job["ErrorDescription"] as string;
                        return string.IsNullOrWhiteSpace(text) ? MachinesText.L("Hyper-V's job ended in state {0}.", state) : text.Trim();
                    }
                }
                catch (Exception ex)
                {
                    return ex.Message;
                }
                System.Threading.Thread.Sleep(500);
            }
            return null;   // still running: no news is not a failure
        }

        /// <summary>Windows' own VMConnect for the machine (1932C).</summary>
        public static void Connect(Machine m)
        {
            using var p = Process.Start(new ProcessStartInfo(VmConnectPath, $"localhost -G {GuidOf(m)}") { UseShellExecute = true });
        }

        public static void OpenManager()
        {
            using var p = Process.Start(new ProcessStartInfo("mmc.exe", "\"" + ManagerPath + "\"") { UseShellExecute = true });
        }

        /// <summary>1935A: adds this account to Hyper-V Administrators. Windows' own administrator box asks first;
        /// the group is named by its SID, so a translated Windows works too. Returns false when it was cancelled or
        /// failed.</summary>
        public static bool AllowThisAccount()
        {
            string account;
            using (var identity = WindowsIdentity.GetCurrent()) account = identity.Name;
            string script = Roda.Common.AdministratorScript.OnlyWindowsCommands + "Add-LocalGroupMember -SID " + Roda.Common.AdministratorScript.PsLiteral(AdministratorsGroupSid) + " -Member " + Roda.Common.AdministratorScript.PsLiteral(account) + " -ErrorAction Stop";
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
