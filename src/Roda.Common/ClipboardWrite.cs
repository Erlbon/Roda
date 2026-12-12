// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2833 (finding B6 in docs/shell-robustness.md): a write to the clipboard fails while another
// program holds it open (clipboard managers, remote desktop). That is ordinary, short-lived and not Roda's fault:
// try again a few times, then give up quietly and let the caller decide what to say.
using System;
using System.Runtime.InteropServices;
using System.Threading;

namespace Roda.Common
{
    public static class ClipboardWrite
    {
        public const int DefaultTries = 10;
        public const int DefaultWaitMs = 100;

        /// <summary>
        /// Runs the write, again after a short wait when the clipboard was busy. True when it went through; false
        /// when it was still busy after the last try. Only "the clipboard is busy" errors are taken; anything else
        /// is the caller's to see.
        /// </summary>
        public static bool Try(Action write, int tries = DefaultTries, int waitMs = DefaultWaitMs, Action<int> wait = null)
        {
            if (write == null) throw new ArgumentNullException(nameof(write));
            wait ??= Thread.Sleep;
            for (int i = 1; ; i++)
            {
                try
                {
                    write();
                    return true;
                }
                catch (ExternalException) when (i < tries)   // CLIPBRD_E_CANT_OPEN and its kin
                {
                    wait(waitMs);
                }
                catch (ExternalException)
                {
                    return false;
                }
            }
        }
    }
}
