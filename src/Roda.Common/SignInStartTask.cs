// Roda addition (new file, 11 Dec 2026). Licensed under the Apache License 2.0.
// The Task Scheduler task that starts Roda at sign-in, beside Explorer (its rules and its XML; Roda's SignInStart
// registers it). Why a task: programs in the registry's Run key wait in Windows' queue (measured 11 Dec 2026, seven
// sign-ins: the first program of the user's Run key started 54 to 103 s after sign-in). A task starts at once.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Security;

namespace Roda.Common
{
    public static class SignInStartTask
    {
        public const string TaskName = "Roda start";

        /// <summary>On the command line of a Roda the task starts: Explorer may not be up yet, so Roda waits for it.</summary>
        public const string SignInArg = "/signin=true";

        public static bool HasSignInArg(IEnumerable<string> args) => Has(args, "signin=true");

        /// <summary>"/signin-start=on" or "=off" (the installer): true or false; null when neither is given.</summary>
        public static bool? AskedFor(IEnumerable<string> args) =>
            Has(args, "signin-start=on") ? true : Has(args, "signin-start=off") ? false : (bool?)null;

        private static bool Has(IEnumerable<string> args, string wanted) =>
            args != null && args.Any(a => a != null && a.TrimStart('/', '-').Equals(wanted, StringComparison.OrdinalIgnoreCase));

        /// <summary>True when the old Run value is this Roda's own and is not switched off in Task Manager: it then
        /// becomes the task. A build started from another folder leaves the installed Roda's value alone.</summary>
        /// <param name="runValue">The Run key's "Roda" value, or null.</param>
        /// <param name="approved">Task Manager's bytes for it (StartupApproved\Run), or null. An odd first byte is off.</param>
        /// <param name="exePath">This Roda.exe.</param>
        public static bool ShouldMove(string runValue, byte[] approved, string exePath)
        {
            if (string.IsNullOrWhiteSpace(runValue) || string.IsNullOrEmpty(exePath)) return false;
            if (approved != null && approved.Length > 0 && (approved[0] & 1) == 1) return false;
            return string.Equals(runValue.Trim().Trim('"'), exePath, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>The task: this user's sign-in, ordinary rights, no time limit, on battery too, and priority 4 (a
        /// task's own default, 7, is below normal and would slow Roda's start).</summary>
        public static string BuildXml(string user, string exePath, string folder) =>
            $@"<?xml version=""1.0"" encoding=""UTF-16""?>
<Task version=""1.2"" xmlns=""http://schemas.microsoft.com/windows/2004/02/mit/task"">
  <Triggers>
    <LogonTrigger><Enabled>true</Enabled><UserId>{SecurityElement.Escape(user)}</UserId></LogonTrigger>
  </Triggers>
  <Principals>
    <Principal id=""Author"">
      <UserId>{SecurityElement.Escape(user)}</UserId>
      <LogonType>InteractiveToken</LogonType>
      <RunLevel>LeastPrivilege</RunLevel>
    </Principal>
  </Principals>
  <Settings>
    <MultipleInstancesPolicy>IgnoreNew</MultipleInstancesPolicy>
    <DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>
    <StopIfGoingOnBatteries>false</StopIfGoingOnBatteries>
    <ExecutionTimeLimit>PT0S</ExecutionTimeLimit>
    <AllowStartOnDemand>true</AllowStartOnDemand>
    <Enabled>true</Enabled>
    <Priority>4</Priority>
  </Settings>
  <Actions Context=""Author"">
    <Exec>
      <Command>{SecurityElement.Escape(exePath)}</Command>
      <Arguments>{SignInArg}</Arguments>
      <WorkingDirectory>{SecurityElement.Escape(folder)}</WorkingDirectory>
    </Exec>
  </Actions>
</Task>";
    }
}
