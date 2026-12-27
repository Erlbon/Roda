// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 14 Dec 2026, card 2827 (finding A5, builds 934): when the watchdog should call a Roda hung. The watchdog asks Roda's
// windows for an answer every few seconds; this decides from the answers. Here so it can be tested.
namespace Roda.Common
{
    public sealed class HangWatch
    {
        public const long SilentLimitMs = 20_000;
        public const long GraceMs = 60_000;

        private readonly long _startedMs;
        private long? _silentSinceMs;
        private long _askedMs;

        /// <param name="startedMs">When the watched copy started: a copy still starting up is not called hung.</param>
        public HangWatch(long startedMs) { _startedMs = startedMs; }

        /// <summary>True when Roda has not answered for about twenty seconds, outside the first minute after its start.</summary>
        public bool IsHung(bool answered, long nowMs)
        {
            // so long since the last question means that the PC slept (the clock goes on meanwhile), not that Roda was silent
            bool slept = nowMs - _askedMs >= SilentLimitMs;
            _askedMs = nowMs;
            if (slept) _silentSinceMs = null;
            if (answered || nowMs - _startedMs < GraceMs)
            {
                _silentSinceMs = null;
                return false;
            }
            _silentSinceMs ??= nowMs;
            return nowMs - _silentSinceMs.Value >= SilentLimitMs;
        }
    }
}
