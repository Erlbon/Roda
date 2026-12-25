// Roda addition (23 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
// Starting capio.exe (Spoke-Capio) and reading its answer. Compiled into Roda.Programs and into RodaPrograms.exe, which
// does the same with administrator rights.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Programs
{
    internal static class CapioProgram
    {
        public const string Chocolatey = "chocolatey";

        /// <summary>The command line of one install, update or uninstall; <paramref name="choco"/> is an install's
        /// Chocolatey package, tried when no winget route could start the installer.</summary>
        public static List<string> Arguments(string verb, string source, string id, string choco, bool accept)
        {
            var args = new List<string> { verb };
            if (verb == "install" && source.Equals(Chocolatey, StringComparison.OrdinalIgnoreCase)) args.AddRange(new[] { "--choco", id });
            else args.AddRange(new[] { id, "--source", source });
            if (choco != null) args.AddRange(new[] { "--choco", choco });
            if (accept) args.Add("--accept-agreements");
            return args;
        }

        /// <summary>One run of the capio.exe in <paramref name="folder"/>: its JSON document. Cancelling ends capio.exe,
        /// not an installer it has started.</summary>
        public static async Task<string> RunAsync(string folder, IEnumerable<string> args, CancellationToken cancel = default)
        {
            var start = new ProcessStartInfo(Path.Combine(folder, "capio.exe"))
            {
                UseShellExecute = false, CreateNoWindow = true, RedirectStandardOutput = true, RedirectStandardError = true,
                StandardOutputEncoding = Encoding.UTF8, StandardErrorEncoding = Encoding.UTF8,
            };
            start.Environment.Remove("DOTNET_STARTUP_HOOKS");   // RodaPrograms.exe starts it as administrator: only Capio's own code runs in it
            foreach (string a in args) start.ArgumentList.Add(a);
            start.ArgumentList.Add("--json");
            using Process p = Process.Start(start);
            Task<string> json = p.StandardOutput.ReadToEndAsync(), error = p.StandardError.ReadToEndAsync();
            try { await p.WaitForExitAsync(cancel).ConfigureAwait(false); }
            catch (OperationCanceledException) { p.Kill(); throw; }
            string answer = await json.ConfigureAwait(false);
            if (answer.Trim().Length > 0) return answer;   // its exit code only repeats what the document says
            string why = (await error.ConfigureAwait(false)).Trim();
            throw new InvalidOperationException(why.Length > 0 ? why : $"capio.exe ended with code {p.ExitCode}");
        }
    }
}
