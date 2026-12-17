// Roda addition. Licensed under the Apache License 2.0, like the rest of this tree.
// Shared deadlock-free external process runner with concurrent stdout/stderr draining and timeout enforcement.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Common.Helpers
{
    public readonly struct ProcessResult
    {
        public bool TimedOut { get; init; }
        public int ExitCode { get; init; }
        public string StandardOutput { get; init; }
        public string StandardError { get; init; }
        public bool Succeeded => !TimedOut && ExitCode == 0;
    }

    public static class ProcessRunner
    {
        /// <summary>
        /// Runs <paramref name="fileName"/> hidden with <paramref name="arguments"/>, draining stdout and stderr
        /// concurrently so buffers never deadlock, and enforcing <paramref name="timeoutMs"/>.
        /// </summary>
        public static ProcessResult Run(
            string fileName,
            IEnumerable<string> arguments,
            int timeoutMs = 15000,
            Encoding encoding = null,
            string workingDirectory = null)
        {
            using var process = Process.Start(StartInfo(fileName, arguments, encoding, workingDirectory));

            var clock = Stopwatch.StartNew();
            Task<string> outTask = process.StandardOutput.ReadToEndAsync();
            Task<string> errTask = process.StandardError.ReadToEndAsync();
            // a grandchild that holds the pipes open after the process ended must not defeat the timeout either
            if (!process.WaitForExit(timeoutMs) || !Task.WaitAll(new Task[] { outTask, errTask }, (int)Math.Max(0, timeoutMs - clock.ElapsedMilliseconds)))
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                return new ProcessResult { TimedOut = true, ExitCode = -1, StandardOutput = string.Empty, StandardError = string.Empty };
            }

            return new ProcessResult
            {
                TimedOut = false,
                ExitCode = process.ExitCode,
                StandardOutput = outTask.GetAwaiter().GetResult(),
                StandardError = errTask.GetAwaiter().GetResult(),
            };
        }

        public static async Task<ProcessResult> RunAsync(
            string fileName,
            IEnumerable<string> arguments,
            int timeoutMs = 15000,
            Encoding encoding = null,
            string workingDirectory = null,
            CancellationToken cancellationToken = default)
        {
            using var process = Process.Start(StartInfo(fileName, arguments, encoding, workingDirectory));

            using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            linked.CancelAfter(timeoutMs);
            Task<string> outTask = process.StandardOutput.ReadToEndAsync(linked.Token);
            Task<string> errTask = process.StandardError.ReadToEndAsync(linked.Token);
            try
            {
                await process.WaitForExitAsync(linked.Token).ConfigureAwait(false);
                return new ProcessResult
                {
                    TimedOut = false,
                    ExitCode = process.ExitCode,
                    StandardOutput = await outTask.ConfigureAwait(false),
                    StandardError = await errTask.ConfigureAwait(false),
                };
            }
            catch (OperationCanceledException)
            {
                try { process.Kill(entireProcessTree: true); } catch { }
                if (cancellationToken.IsCancellationRequested) throw;
                return new ProcessResult { TimedOut = true, ExitCode = -1, StandardOutput = string.Empty, StandardError = string.Empty };
            }
        }

        private static ProcessStartInfo StartInfo(string fileName, IEnumerable<string> arguments, Encoding encoding, string workingDirectory)
        {
            var psi = new ProcessStartInfo(fileName)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
            };
            if (encoding != null)
            {
                psi.StandardOutputEncoding = encoding;
                psi.StandardErrorEncoding = encoding;
            }
            if (!string.IsNullOrEmpty(workingDirectory))
                psi.WorkingDirectory = workingDirectory;
            if (arguments != null)
            {
                foreach (string arg in arguments)
                    psi.ArgumentList.Add(arg);
            }
            return psi;
        }
    }
}
