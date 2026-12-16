// Roda addition (new file, 16 Dec 2026, card 3226A). Licensed under the Apache License 2.0. Desktop build only.
// Starts Roda.exe once with the administrator prompt for one Startup-list job, and reads its answer. The copy that
// runs elevated is this same exe with "/startup-admin <job file>" (see Program.Main); it starts no shell.

using System;
using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text.Json;
using Roda.ActionCentre;

namespace Roda
{
    internal static class StartupAdminLauncher
    {
        private const string Switch = "/startup-admin";
        private const int CancelledByUser = 1223;

        /// <summary>True when the command line is "/startup-admin &lt;job file&gt;"; Main then ends with exitCode.</summary>
        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            int i = Array.FindIndex(args, a => string.Equals(a, Switch, StringComparison.OrdinalIgnoreCase));
            if (i < 0) return false;
            if (i + 1 >= args.Length || !File.Exists(args[i + 1])) { exitCode = 1; return true; }
            StartupAdmin.Execute(args[i + 1]);
            return true;
        }

        /// <summary>Runs the job as administrator and waits. Blocks: call it off the UI thread.</summary>
        internal static StartupAdminResult Run(StartupAdminJob job)
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-startup-admin-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                job.Out = Path.Combine(dir, "answer.json");
                string jobFile = Path.Combine(dir, "job.json");
                File.WriteAllText(jobFile, JsonSerializer.Serialize(job));
                var start = new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName, Switch + " \"" + jobFile + "\"")
                {
                    UseShellExecute = true,
                    Verb = "runas",
                };
                try
                {
                    using var p = Process.Start(start);
                    p.WaitForExit();
                }
                catch (Win32Exception ex) when (ex.NativeErrorCode == CancelledByUser)
                {
                    return new StartupAdminResult { Error = "Windows did not get your permission." };
                }
                if (!File.Exists(job.Out)) return new StartupAdminResult { Error = "The administrator copy of Roda gave no answer." };
                return JsonSerializer.Deserialize<StartupAdminResult>(File.ReadAllText(job.Out));
            }
            finally
            {
                try { Directory.Delete(dir, true); } catch (IOException) { }
            }
        }
    }
}
