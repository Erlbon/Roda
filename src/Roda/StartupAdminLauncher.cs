// Roda addition (new file, 16 Dec 2026, card 3226A). Licensed under the Apache License 2.0. Desktop build only.
// Starts Roda.exe once with the administrator prompt for one Startup-list job, and reads its answer. The copy that
// runs elevated is this release's Roda.exe in the protected folder (ProtectedFolder), with "/startup-admin <action> <id>
// <answer token>" (see Program.Main); it starts no shell and takes no path from the command line (card 3400).

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using ManagedShell.Common.Logging;
using Roda.ActionCentre;
using Roda.Common;

namespace Roda
{
    internal static class StartupAdminLauncher
    {
        private const string Switch = "/startup-admin";
        private const int CancelledByUser = 1223;
        private const string NoPermission = "Windows did not get your permission.";

        /// <summary>True when the command line is "/startup-admin &lt;action&gt; &lt;id&gt; &lt;token&gt;"; Main then ends with exitCode.</summary>
        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            int i = Array.FindIndex(args, a => string.Equals(a, Switch, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return false;
            if (i + 3 >= args.Length || !StartupAdmin.Execute(args[i + 1], args[i + 2], args[i + 3])) exitCode = 1;
            return true;
        }

        /// <summary>Runs one job as administrator and waits. Blocks: call it off the UI thread. For "undo" the id is the turned-off entry's id.</summary>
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
            string dir = StartupAdmin.AnswerFolder(token);
            Directory.CreateDirectory(dir);
            try
            {
                var start = new ProcessStartInfo(exe)
                {
                    UseShellExecute = true,
                    Verb = "runas",
                };
                foreach (string a in new[] { Switch, action, id ?? "", token }) start.ArgumentList.Add(a);
                try
                {
                    using var p = Process.Start(start);
                    p.WaitForExit();
                }
                catch (Win32Exception ex) when (ex.NativeErrorCode == CancelledByUser)
                {
                    return new StartupAdminResult { Error = NoPermission };
                }
                string answer = Path.Combine(dir, "answer.json");
                if (!File.Exists(answer)) return new StartupAdminResult { Error = "The administrator copy of Roda gave no answer." };
                return JsonSerializer.Deserialize<StartupAdminResult>(File.ReadAllText(answer));
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { }
            }
        }
    }
}
