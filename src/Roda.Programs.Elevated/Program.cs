// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.IO;
using System.Text.Json;
using System.Threading.Tasks;
using Capio.Engine;
using Capio.Engine.Operations;

namespace Roda.Programs.Elevated
{
    /// <summary>
    /// RodaPrograms.exe install|update|uninstall &lt;source&gt; &lt;id&gt; &lt;result file&gt; [--accept-agreements]
    /// Runs one operation through Spoke-Capio (with its after-check) and writes the OperationResult as JSON to the result
    /// file. Exit code 0 when it succeeded, 1 when not, 2 for a bad command line.
    /// </summary>
    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            if (args.Length < 4 || args.Length > 5 || (args.Length == 5 && args[4] != "--accept-agreements"))
                return 2;
            string verb = args[0].ToLowerInvariant(), source = args[1], id = args[2], resultFile = args[3];
            var options = new ActionOptions { AcceptPackageAgreements = args.Length == 5 };

            OperationResult result;
            try
            {
                using var engine = new ProgramsEngine();
                Task<OperationResult> work = verb switch
                {
                    "install" when source.Equals("chocolatey", StringComparison.OrdinalIgnoreCase) =>
                        engine.InstallAsync(new ProgramEntry { Choco = id }, options),
                    "install" => engine.InstallAsync(new ProgramEntry { Id = id, Source = source }, options),
                    "update" => engine.UpdateAsync(source, id, options),
                    "uninstall" => engine.UninstallAsync(source, id, options),
                    _ => null,
                };
                if (work == null) return 2;
                // 2833 (E6): Roda, not elevated, cannot end this program, so it limits itself: past the limit it writes
                // a failed result and ends, and Roda's lock for program work is free again.
                if (await Task.WhenAny(work, Task.Delay(Limit)) != work)
                {
                    WriteResult(resultFile, Failed(verb, source, id,
                        new TimeoutException($"RodaPrograms.exe did not finish within {Limit.TotalHours:0.#} hours and was stopped.").Message));
                    Environment.Exit(1);
                }
                result = await work;
            }
            catch (Exception ex)
            {
                result = Failed(verb, source, id, ex.Message);
            }

            WriteResult(resultFile, result);
            return result.Succeeded ? 0 : 1;
        }

        /// <summary>How long one operation may take here. Longer than Spoke-Capio's own limit for an installer whose
        /// windows show (4 hours), so Capio normally stops a hung choco or winget first and reports it.</summary>
        internal static readonly TimeSpan Limit = TimeSpan.FromHours(4.25);

        private static OperationResult Failed(string verb, string source, string id, string message) => new OperationResult
        {
            Kind = verb == "uninstall" ? OperationKind.Uninstall : verb == "update" ? OperationKind.Update : OperationKind.Install,
            Source = source,
            Id = id,
            Outcome = OperationOutcome.Failed,
            Message = message,
        };

        private static void WriteResult(string resultFile, OperationResult result) =>
            File.WriteAllText(resultFile, JsonSerializer.Serialize(result));
    }
}
