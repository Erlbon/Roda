// Roda addition (new file, 6 Dec 2026). Licensed under the Apache License 2.0.
// "Roda.exe /quit": asks the Roda running in this Windows session to end the way "Exit Roda..." does, without the
// question: Explorer's taskbar gets its own setting back, and the watchdog sees an intentional end and does not start
// Roda again. Killing the process skips all that (found in the live test, 6 Dec 2026: Explorer's taskbars stayed on
// auto-hide). For scripts and for AI-assisted development (the owner, 6 Dec 2026).
// How: the running Roda waits on a named event in this session; /quit sets it, then waits for Roda's single-instance
// mutex to come free. Exit codes: 0 Roda ended, 2 no Roda was running, 3 Roda did not end within the wait.

using System;
using System.Linq;
using System.Threading;

namespace Roda
{
    internal static class QuitSignal
    {
        // no "Global\" prefix: this session only, like the single-instance mutex
        private const string EventName = "Roda.Quit";
        private const int WaitForEndMs = 20000;

        private static EventWaitHandle _event;
        private static RegisteredWaitHandle _wait;

        /// <summary>True when the command line asks for /quit (or /quit=true); exitCode is then Main's exit code.</summary>
        internal static bool TryRunFromCommandLine(string[] args, string mutexName, out int exitCode)
        {
            exitCode = 0;
            if (!args.Any(a => a.TrimStart('/', '-').Equals("quit", StringComparison.OrdinalIgnoreCase) ||
                               a.TrimStart('/', '-').Equals("quit=true", StringComparison.OrdinalIgnoreCase)))
                return false;

            if (!Ask())
            {
                exitCode = 2;
                return true;
            }

            // Roda has ended when its single-instance mutex can be taken (an abandoned mutex counts as free too)
            using var mutex = new Mutex(false, mutexName);
            try
            {
                if (!mutex.WaitOne(WaitForEndMs)) { exitCode = 3; return true; }
            }
            catch (AbandonedMutexException) { }
            mutex.ReleaseMutex();
            exitCode = 0;
            return true;
        }

        /// <summary>Asks the running Roda to end; false when none listens.</summary>
        internal static bool Ask()
        {
            if (!EventWaitHandle.TryOpenExisting(EventName, out EventWaitHandle quit)) return false;
            using (quit) return quit.Set();
        }

        /// <summary>In the running Roda: calls quit (on a thread-pool thread) when a /quit arrives.</summary>
        internal static void Listen(Action quit)
        {
            _event = new EventWaitHandle(false, EventResetMode.AutoReset, EventName);
            _wait = ThreadPool.RegisterWaitForSingleObject(_event, (s, timedOut) => quit(), null, Timeout.Infinite, true);
        }
    }
}
