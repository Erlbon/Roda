// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 13 Dec 2026: what the watchdog (src/Roda/Watchdog.cs) does when Roda ended not on purpose. Here so it can be tested.
// 14 Dec 2026, cards 2829 and 2839: the ladder. First end: Roda again. A second end within five minutes, or a fifth in
// one session: Roda in safe mode. Safe mode ending within five minutes of its start: the last step (Explorer).
using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.Common
{
    public enum WatchdogStep
    {
        /// <summary>Watch the Roda that is already running.</summary>
        Follow,
        /// <summary>Start Roda again.</summary>
        Start,
        /// <summary>Start Roda again with its extras off (safe mode).</summary>
        Safe,
        /// <summary>Give up on Roda: Explorer becomes the shell.</summary>
        Explorer
    }

    /// <summary>1860C: what became of "Keep Roda as your shell?" in this session.</summary>
    public enum KeepAnswer
    {
        /// <summary>Not the first sign-in, answered at an earlier one, or left for the next one.</summary>
        NotAsked,
        /// <summary>No answer yet, or Windows closed the question because the session is ending.</summary>
        Waiting,
        Keep,
        /// <summary>Explorer, chosen or because the minute ran out.</summary>
        Explorer
    }

    /// <summary>One per watchdog: it remembers this session's unexpected ends, in its own memory.</summary>
    public sealed class WatchdogRule
    {
        private const long WindowMs = 5 * 60_000;
        private const int EndsInASession = 5;
        private readonly List<long> _ends = new List<long>();
        private bool _inSafeMode;
        private long _safeSinceMs;

        /// <param name="startedSafe">The watched Roda was started in safe mode already (2814A).</param>
        /// <param name="nowMs">When the watched copy started.</param>
        public WatchdogRule(bool startedSafe = false, long nowMs = 0)
        {
            _inSafeMode = startedSafe;
            _safeSinceMs = nowMs;
        }

        /// <summary>Shift held at sign-in. True, and this Roda stops, only when Explorer did become the desktop: no watchdog is
        /// there yet to help a screen with no shell.</summary>
        public static bool StopsForExplorer(bool shiftAtSignIn, Func<bool> startExplorer) => shiftAtSignIn && startExplorer();

        /// <summary>1860C: Roda is gone where the rescue panel would show. Explorer comes in its place, for good, when Roda could
        /// not stay up before anybody said yes to it. An end on purpose is no answer to the question.</summary>
        public static bool GivesWayForGood(KeepAnswer answer, bool endedOnPurpose) =>
            answer == KeepAnswer.Explorer || (answer == KeepAnswer.Waiting && !endedOnPurpose);

        /// <param name="handedOver">The exit code says another copy was to take over (Roda's own restart).</param>
        /// <param name="otherRoda">A Roda is running now.</param>
        /// <param name="endedMs">When the watched copy ended.</param>
        public WatchdogStep AfterEnd(bool handedOver, bool otherRoda, long endedMs)
        {
            if (handedOver && otherRoda) return WatchdogStep.Follow;

            // Windows (AutoRestartShell) can start Roda again before the watchdog looks: that end counts all the same
            _ends.Add(endedMs);

            if (_inSafeMode)
            {
                if (endedMs - _safeSinceMs < WindowMs) return WatchdogStep.Explorer;
                _safeSinceMs = endedMs;
                return WatchdogStep.Safe;
            }

            if (_ends.Count(t => endedMs - t < WindowMs) >= 2 || _ends.Count >= EndsInASession)
            {
                _inSafeMode = true;
                _safeSinceMs = endedMs;
                return WatchdogStep.Safe;
            }
            return otherRoda ? WatchdogStep.Follow : WatchdogStep.Start;
        }
    }
}
