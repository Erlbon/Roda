// Roda addition (2 Dec 2026, card 433). Licensed under the Apache License 2.0, like the rest of this tree.
// Sits between ManagedShell's ShellLogger and Roda's log outputs (file and console). ManagedShell's icon code logs
// "ShellItem: Unable to get icon from ShellItemImageFactory ..." as an Error once per icon in the PE (a COM class WinPE
// lacks); the icon falls back and nothing breaks. The first such line is written as a Warning with
// "(further ones at Debug level)", the later ones at Debug level (so they only show when the log level is Debug).

using MsSeverity = ManagedShell.Common.Logging.LogSeverity;
using ManagedShell.Common.Logging;
using System;
using System.Threading;

namespace CairoDesktop.Common.Logging.Other
{
    public sealed class RepeatedErrorLogFilter : ILog
    {
        private const string ShellItemIconError = "ShellItem: Unable to get icon from ShellItemImageFactory";

        private readonly ILog[] _outputs;
        private int _shellItemIconCount;

        public RepeatedErrorLogFilter(params ILog[] outputs)
        {
            _outputs = outputs ?? Array.Empty<ILog>();
        }

        public void Log(object sender, LogEventArgs e)
        {
            LogEventArgs toWrite = e;

            if (e != null && (e.Severity == MsSeverity.Error || e.Severity == MsSeverity.Warning || e.Severity == MsSeverity.Fatal) && e.Message != null &&
                e.Message.IndexOf(ShellItemIconError, StringComparison.Ordinal) >= 0)
            {
                if (Interlocked.Increment(ref _shellItemIconCount) == 1)
                {
                    toWrite = new LogEventArgs(MsSeverity.Warning, e.Message + " (further ones at Debug level)", e.Exception, e.Date);
                }
                else
                {
                    if (ShellLogger.Severity != MsSeverity.Debug)
                    {
                        return;
                    }
                    toWrite = new LogEventArgs(MsSeverity.Debug, e.Message, e.Exception, e.Date);
                }
            }

            foreach (ILog output in _outputs)
            {
                try
                {
                    output?.Log(sender, toWrite);
                }
                catch
                {
                    // one broken output must not stop the others
                }
            }
        }

        // The outputs are not disposed here: ManagedShellLoggerProvider owns the file log and disposes it.
    }
}
