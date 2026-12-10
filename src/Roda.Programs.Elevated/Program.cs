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
                result = verb switch
                {
                    "install" when source.Equals("chocolatey", StringComparison.OrdinalIgnoreCase) =>
                        await engine.InstallAsync(new ProgramEntry { Choco = id }, options),
                    "install" => await engine.InstallAsync(new ProgramEntry { Id = id, Source = source }, options),
                    "update" => await engine.UpdateAsync(source, id, options),
                    "uninstall" => await engine.UninstallAsync(source, id, options),
                    _ => null,
                };
                if (result == null) return 2;
            }
            catch (Exception ex)
            {
                result = new OperationResult
                {
                    Kind = verb == "uninstall" ? OperationKind.Uninstall : verb == "update" ? OperationKind.Update : OperationKind.Install,
                    Source = source,
                    Id = id,
                    Outcome = OperationOutcome.Failed,
                    Message = ex.Message,
                };
            }

            File.WriteAllText(resultFile, JsonSerializer.Serialize(result));
            return result.Succeeded ? 0 : 1;
        }
    }
}
