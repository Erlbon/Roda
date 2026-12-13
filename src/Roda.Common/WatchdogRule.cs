// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 13 Dec 2026: what the watchdog (src/Roda/Watchdog.cs) does when Roda ended not on purpose. Here so it can be tested.
namespace Roda.Common
{
    public enum WatchdogStep
    {
        /// <summary>Watch the Roda that is already running.</summary>
        Follow,
        /// <summary>Start Roda again.</summary>
        Start,
        /// <summary>Give up on Roda: Explorer becomes the shell.</summary>
        Explorer
    }

    /// <summary>One per watchdog: it remembers the last unexpected end.</summary>
    public sealed class WatchdogRule
    {
        private const long SecondEndWindowMs = 60_000;
        private long? _lastUnexpectedMs;

        /// <param name="handedOver">The exit code says another copy was to take over (Roda's own restart).</param>
        /// <param name="otherRoda">A Roda is running now.</param>
        /// <param name="endedMs">When the watched copy ended.</param>
        public WatchdogStep AfterEnd(bool handedOver, bool otherRoda, long endedMs)
        {
            if (handedOver && otherRoda) return WatchdogStep.Follow;

            // Windows (AutoRestartShell) can start Roda again before the watchdog looks: that end counts all the same
            bool again = _lastUnexpectedMs is long last && endedMs - last < SecondEndWindowMs;
            _lastUnexpectedMs = endedMs;
            if (again) return WatchdogStep.Explorer;
            return otherRoda ? WatchdogStep.Follow : WatchdogStep.Start;
        }
    }
}
