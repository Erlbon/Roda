// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 25 Dec 2026, card 1859A: Roda, as the shell, asks its watchdog to start Explorer once Roda has ended. An event and not an
// exit code: after any code but 1 Windows starts Roda again itself, beside the Explorer that is on its way.
using System;
using System.Threading;

namespace Roda.Common
{
    /// <summary>Held by the watchdog. It is there only while a watchdog is, so Roda can tell whether it may end.</summary>
    public sealed class ExplorerRequest : IDisposable
    {
        /// <summary>A Roda that has not ended this long after the request is ended by the watchdog.</summary>
        public const long EndWithinMs = 30_000;

        private const string DefaultName = "Roda.Watchdog.Explorer";
        private readonly EventWaitHandle _made;
        private long? _seenMs;

        public ExplorerRequest(string name = DefaultName) => _made = new EventWaitHandle(false, EventResetMode.ManualReset, name);

        /// <summary>False when no watchdog is there to start Explorer: Roda must then stay.</summary>
        public static bool Make(string name = DefaultName)
        {
            if (!EventWaitHandle.TryOpenExisting(name, out EventWaitHandle request)) return false;
            using (request) return request.Set();
        }

        public bool IsMade => _made.WaitOne(0);

        /// <summary>Asked every few seconds while Roda still runs; the time counts from the first look that finds the request.</summary>
        public bool IsOverdue(long nowMs)
        {
            if (!IsMade) return false;
            _seenMs ??= nowMs;
            return nowMs - _seenMs >= EndWithinMs;
        }

        /// <summary>Explorer did not come and Roda runs again.</summary>
        public void TakeBack()
        {
            _made.Reset();
            _seenMs = null;
        }

        public void Dispose() => _made.Dispose();
    }
}
