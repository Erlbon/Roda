// Roda addition (new file, 16 Dec 2026, card 3226A). Licensed under the Apache License 2.0. Desktop build only.
// Starts Roda.exe once with the administrator prompt for one Startup-list job, and reads its answer. The copy that
// runs elevated is this release's Roda.exe in the protected folder (ProtectedFolder), with "/startup-admin <action> <id>
// <answer token> <language>" (see Program.Main); it starts no shell and takes no path from the command line (card 3400).

using System;
using System.ComponentModel;
using System.Diagnostics;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Common;
using Roda.Common.Localization;

namespace Roda
{
    internal static class StartupAdminLauncher
    {
        private const string Switch = "/startup-admin";
        private const int CancelledByUser = 1223;
        private const string NoPermission = "Windows did not get your permission.";

        /// <summary>True when the command line is "/startup-admin &lt;action&gt; &lt;id&gt; &lt;token&gt; &lt;language&gt;"; Main then ends with exitCode.</summary>
        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            int i = Array.FindIndex(args, a => string.Equals(a, Switch, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return false;
            if (i + 4 >= args.Length || !StartupAdmin.Execute(args[i + 1], args[i + 2], args[i + 3], args[i + 4])) exitCode = 1;
            return true;
        }

        /// <summary>Runs one job as administrator and waits. Blocks: call it off the UI thread. For "undo" the id is the key of a line in the protected list.</summary>
        /// <param name="askingForCopy">Called just before Windows' question for the protected copy, when that has to be made first.</param>
        internal static StartupAdminResult Run(string action, string id, Action askingForCopy)
        {
            var copy = ProtectedFolder.EnsureAsync("roda", ProtectedFolder.RunningTag, askingForCopy).GetAwaiter().GetResult();
            string exe = ProtectedFolder.ProgramToElevate(copy, "roda", "Roda.exe", Environment.ProcessPath, out string problem);
            if (exe == null)
            {
                if (problem == null) return new StartupAdminResult { Error = NoPermission };
                ShellLogger.Warning($"Startup list: no protected copy of Roda: {problem}");
                return new StartupAdminResult { Error = $"Not done: Roda could not make the protected copy that administrator rights need: {problem}." };
            }
            if (copy.Folder == null)
                ShellLogger.Warning("Startup list: this Roda has no release on GitHub to check a protected copy against; the administrator step runs Roda.exe from Roda's own folder");
            string token = Guid.NewGuid().ToString("N");
            var start = new ProcessStartInfo(exe)
            {
                UseShellExecute = true,
                Verb = "runas",
            };
            foreach (string a in new[] { Switch, action, id ?? "", token, AutoTranslate.LanguageShown }) start.ArgumentList.Add(a);
            try
            {
                return StartupAdmin.Ask(token, () =>
                {
                    using var p = Process.Start(start);
                    p.WaitForExit();
                    return p.ExitCode;
                });
            }
            catch (Win32Exception ex) when (ex.NativeErrorCode == CancelledByUser)
            {
                return new StartupAdminResult { Error = NoPermission };
            }
        }
    }
}
