// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2824 (findings A8, A9 in docs/shell-robustness.md): the steps of Roda's start each run in their
// own guard. Before, one bar or the desktop failing while it started took the whole start down, into an error box
// whose "Yes" restarted Roda into the same error.
using System;
using System.Collections.Generic;

namespace Roda.Common
{
    /// <summary>A part Roda cannot do without (the menu bar, the window bar) failed while starting.</summary>
    public sealed class CorePartFailedException : Exception
    {
        public string Part { get; }

        public CorePartFailedException(string part, Exception inner)
            : base("Roda could not start " + part + ": " + inner?.Message, inner)
        {
            Part = part;
        }
    }

    /// <summary>
    /// Runs the steps of a start. An optional part that fails is reported and left off, and the start goes on; a core
    /// part that fails stops the start with a <see cref="CorePartFailedException"/>, which names the part. No WPF.
    /// </summary>
    public sealed class StartSteps
    {
        private readonly Action<string, Exception> _report;
        private readonly List<string> _leftOff = new List<string>();

        /// <param name="report">Told of every failure, with the part's name: the log.</param>
        public StartSteps(Action<string, Exception> report = null)
        {
            _report = report;
        }

        /// <summary>The optional parts that failed and were left off, in the order they failed.</summary>
        public IReadOnlyList<string> LeftOff => _leftOff;

        /// <summary>Starts an optional part. False when it failed: it is left off and the start goes on.</summary>
        public bool Optional(string part, Action start)
        {
            try
            {
                start();
                return true;
            }
            catch (CorePartFailedException)
            {
                throw; // a core part started from inside this step: not this step's to swallow
            }
            catch (Exception ex)
            {
                _leftOff.Add(part);
                Report(part, ex);
                return false;
            }
        }

        /// <summary>Starts a core part. A failure stops the start and names the part.</summary>
        public void Core(string part, Action start)
        {
            try
            {
                start();
            }
            catch (CorePartFailedException)
            {
                throw;
            }
            catch (Exception ex)
            {
                Report(part, ex);
                throw new CorePartFailedException(part, ex);
            }
        }

        private void Report(string part, Exception ex)
        {
            try { _report?.Invoke(part, ex); }
            catch (Exception) { /* the log must not be what stops a start */ }
        }
    }
}
