// Roda addition (new file, 14 Dec 2026, 2243C). Licensed under the Apache License 2.0.
// A game window that has just opened is held on the games screen for a while: some games move themselves back to the
// screen they remember after they are shown. A drag by the person releases it. Plain C#, tested.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.FeatureDesktops.Games
{
    public sealed class GameHold
    {
        private static readonly TimeSpan For = TimeSpan.FromMinutes(1);
        private readonly Dictionary<long, DateTime> _until = new Dictionary<long, DateTime>();

        public void Start(long window, DateTime now) => _until[window] = now + For;

        public void Release(long window) => _until.Remove(window);

        /// <summary>The held windows that are no longer on the games screen.</summary>
        /// <param name="monitorOf">The screen a window is on, or null when it is not to be moved now (minimised,
        /// hidden or gone).</param>
        public List<long> Strayed(string home, DateTime now, Func<long, string> monitorOf)
        {
            foreach (long over in _until.Where(p => p.Value <= now).Select(p => p.Key).ToList()) _until.Remove(over);
            return _until.Keys.Where(w => monitorOf(w) is string on && !string.Equals(on, home, StringComparison.OrdinalIgnoreCase)).ToList();
        }
    }
}
