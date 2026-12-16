// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026: what Roda's exit code tells the watchdog (Watchdog.cs) and Windows. Only 1 means "ended on purpose,
// start nothing". Before this, two ends that were not on purpose also gave 1, and the watchdog stopped with no shell
// left: the error handler giving up, and a restarted copy that never got the old copy's place.

namespace Roda
{
    internal static class ExitCodes
    {
        /// <summary>Roda ended on purpose (Quit, sign-out): the watchdog stops and Windows starts no shell.</summary>
        public const int Intentional = 1;

        /// <summary>Roda could not go on and could not restart itself: to the watchdog this is a crash (start Roda
        /// again; Explorer after a second one within a minute).</summary>
        public const int GaveUp = 3;

        /// <summary>This copy started a new copy (a restart asked for, or after an error): the watchdog watches the new
        /// one.</summary>
        public const int Restarting = 4;

        /// <summary>A restarted copy that never got Roda's single-instance name, because another copy holds it (the
        /// watchdog's copy when Windows started one too).</summary>
        public const int PlaceTaken = 5;

        /// <summary>The watchdog ended a Roda that had not answered for about twenty seconds (card 2827): to the rule
        /// this is a crash like any other.</summary>
        public const int Hung = 6;

        /// <summary>This copy started a new copy because of an error (card 2829): the watchdog counts it as an unexpected end,
        /// so a restart that repeats ends in safe mode and then Explorer, where a file in the temp folder used to stop it.</summary>
        public const int RestartedAfterError = 7;
    }
}
