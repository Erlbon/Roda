// Roda addition (10 Dec 2026, Spoke-Capio slice 5). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Programs.Elevated
{
    /// <summary>
    /// RodaPrograms.exe &lt;result file&gt; [--accept-agreements] (install|update|uninstall &lt;source&gt; &lt;id&gt; &lt;chocolatey fallback or -&gt;)...
    /// Runs the operations in order through the capio.exe beside it (Spoke-Capio, each with its after-check), so a batch of
    /// programs needs one UAC prompt. Never the newer Capio of the Spokes page: that folder is the user's to change, and an
    /// administrator runs only what lies in the locked copy of Roda (ProtectedFolder). Writes each operation as one line
    /// of JSON to the result file the moment it is done. Exit code 0 when all succeeded, 1 when not, 2 for a bad command line.
    /// </summary>
    internal static class Program
    {
        private static readonly string[] AllowedSources = { "winget", "chocolatey", "msstore" };
        private static readonly Regex ResultFileNamePattern = new Regex(@"^roda-programs-[0-9a-f]{32}\.json$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        internal static bool IsValidSource(string source) =>
            !string.IsNullOrWhiteSpace(source)
            && AllowedSources.Any(s => string.Equals(s, source, StringComparison.OrdinalIgnoreCase));

        internal static bool IsValidPackageId(string id) =>
            !string.IsNullOrWhiteSpace(id)
            && id.Length <= 256
            && id[0] != '-'
            && id[0] != '/'
            && !id.Any(c => char.IsWhiteSpace(c) || char.IsControl(c));

        internal static bool TryValidateResultFile(string resultFile, out string validatedPath)
        {
            validatedPath = null;
            if (string.IsNullOrWhiteSpace(resultFile)) return false;
            try
            {
                string tempDir = Path.GetFullPath(Path.GetTempPath()).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                string full = Path.GetFullPath(resultFile);
                string parent = Path.GetDirectoryName(full)?.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
                if (!string.Equals(parent, tempDir, StringComparison.OrdinalIgnoreCase)) return false;
                if (!ResultFileNamePattern.IsMatch(Path.GetFileName(full))) return false;
                if (File.Exists(full) || Directory.Exists(full)) return false;
                if ((new DirectoryInfo(tempDir).Attributes & FileAttributes.ReparsePoint) != 0) return false;
                validatedPath = full;
                return true;
            }
            catch
            {
                return false;
            }
        }

        internal sealed record Operation(string Verb, string Source, string Id, string Choco);

        private const int MaxOperations = 200;

        internal static bool TryParse(string[] args, out string resultFile, out bool accept, out Operation[] operations)
        {
            resultFile = args.Length > 0 ? args[0] : null;
            accept = args.Length > 1 && args[1] == "--accept-agreements";
            operations = null;
            int first = accept ? 2 : 1, rest = args.Length - first;
            if (rest < 4 || rest % 4 != 0 || rest / 4 > MaxOperations) return false;
            operations = new Operation[rest / 4];
            for (int i = 0; i < operations.Length; i++)
            {
                int at = first + i * 4;
                string verb = args[at].ToLowerInvariant(), source = args[at + 1], id = args[at + 2], choco = args[at + 3] == "-" ? null : args[at + 3];
                if (verb is not ("install" or "update" or "uninstall") || !IsValidSource(source) || !IsValidPackageId(id)
                    || (choco != null && (verb != "install" || !IsValidPackageId(choco))))
                    return false;
                operations[i] = new Operation(verb, source, id, choco);
            }
            return true;
        }

        private static async Task<int> Main(string[] args)
        {
            if (!TryParse(args, out string resultFile, out bool accept, out Operation[] operations)
                || !TryValidateResultFile(resultFile, out string safeResultPath))
                return 2;

            // CreateNew guarantees the elevated helper will never overwrite an existing or pre-planted file. Roda reads
            // it while it grows, so each result shows as soon as it is done.
            using var fs = new FileStream(safeResultPath, FileMode.CreateNew, FileAccess.Write, FileShare.Read);
            using var writer = new StreamWriter(fs, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
            void Write(object line)
            {
                writer.Write(JsonSerializer.Serialize(line) + "\n");
                writer.Flush();
            }

            string controlPath = Path.ChangeExtension(safeResultPath, ".control");
            bool allSucceeded = true;
            foreach (Operation op in operations)
            {
                if (!await MayGoOnAsync(controlPath)) return 1;
                try
                {
                    // 2833 (E6): Roda, not elevated, cannot end this program, so it limits itself: past the limit it writes
                    // a failed result and ends, and Roda's lock for program work is free again.
                    using var limit = new CancellationTokenSource(Limit);
                    using JsonDocument answer = JsonDocument.Parse(await CapioProgram.RunAsync(AppContext.BaseDirectory,
                        CapioProgram.Arguments(op.Verb, op.Source, op.Id, op.Choco, accept), limit.Token));
                    if (answer.RootElement.TryGetProperty("error", out JsonElement error)) throw new InvalidOperationException(error.GetString());
                    JsonElement done = answer.RootElement.GetProperty("operations")[0];
                    Write(done);
                    allSucceeded &= done.GetProperty("ok").GetBoolean();
                }
                catch (OperationCanceledException)
                {
                    Write(Failed(op, $"RodaPrograms.exe did not finish within {Limit.TotalHours:0.#} hours and was stopped."));
                    return 1;
                }
                catch (Exception ex)
                {
                    Write(Failed(op, ex.Message));
                    allSucceeded = false;
                }
            }
            return allSucceeded ? 0 : 1;
        }

        /// <summary>Roda's Pause and Stop, read before each program from the control file beside the result file: waits
        /// while it says "pause" (at most <see cref="Limit"/>, so a helper whose Roda is gone does not wait for ever),
        /// false at "stop". No file means go on.</summary>
        private static async Task<bool> MayGoOnAsync(string controlPath)
        {
            DateTime pausedSince = DateTime.UtcNow;
            while (true)
            {
                string control;
                try { control = File.ReadAllText(controlPath).Trim(); }
                catch (FileNotFoundException) { return true; }
                catch (IOException) { control = "pause"; }   // Roda is writing it: look again
                if (control == "stop" || DateTime.UtcNow - pausedSince > Limit) return false;
                if (control != "pause") return true;
                await Task.Delay(500);
            }
        }

        /// <summary>How long one operation may take here. Longer than Spoke-Capio's own limit for an installer whose
        /// windows show (4 hours), so Capio normally stops a hung choco or winget first and reports it.</summary>
        internal static readonly TimeSpan Limit = TimeSpan.FromHours(4.25);

        private static object Failed(Operation op, string message) =>
            new { kind = op.Verb, source = op.Source, id = op.Id, outcome = "failed", message };
    }
}
