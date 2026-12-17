// Roda addition (new file, 16 Dec 2026, card 3226A). Licensed under the Apache License 2.0. Desktop build only.
// Starts Roda.exe once with the administrator prompt for one Startup-list job, and reads its answer. The copy that
// runs elevated is this same exe with "/startup-admin <action> <id> <answer token>" (see Program.Main); it starts no
// shell and takes no path from the command line (card 3400).

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Text.Json;
using Roda.ActionCentre;

namespace Roda
{
    internal static class StartupAdminLauncher
    {
        private const string Switch = "/startup-admin";
        private const int CancelledByUser = 1223;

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
        internal static StartupAdminResult Run(string action, string id)
        {
            string token = Guid.NewGuid().ToString("N");
            string dir = StartupAdmin.AnswerFolder(token);
            Directory.CreateDirectory(dir);
            try
            {
                var start = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName)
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
                    return new StartupAdminResult { Error = "Windows did not get your permission." };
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
