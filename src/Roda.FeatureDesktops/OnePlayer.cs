// Roda addition (new file, 7 Dec 2026, 1991B, 2155A). Licensed under the Apache License 2.0.
// One media player sounding at a time on the media screen: when one starts playing, the others of the media screen
// that are playing are paused (through Windows' media controls). Players outside the media screen are left alone
// (2155A). Pure, so it is tested without players.

using System;
using System.Collections.Generic;
using System.Linq;

namespace Roda.FeatureDesktops
{
    /// <summary>One player as Windows' media controls report it.</summary>
    public sealed class PlayerFacts
    {
        /// <summary>The app id Windows' media controls give the session (its source app).</summary>
        public string SourceAppId { get; set; }

        public bool Playing { get; set; }

        /// <summary>True when the player belongs to the media screen's programs.</summary>
        public bool OnMediaScreen { get; set; }
    }

    public static class OnePlayer
    {
        /// <summary>True when the media-controls app id belongs to this program: the program's file name with or
        /// without ".exe" (how Windows names desktop players), or one of its Store app ids.</summary>
        public static bool Belongs(string appId, string programPath, IEnumerable<IFeatureProgram> programs)
        {
            if (string.IsNullOrEmpty(appId) || string.IsNullOrEmpty(programPath)) return false;
            string file = System.IO.Path.GetFileName(programPath);
            if (appId.Equals(file, StringComparison.OrdinalIgnoreCase)
                || appId.Equals(System.IO.Path.GetFileNameWithoutExtension(file), StringComparison.OrdinalIgnoreCase))
                return true;
            IFeatureProgram p = programs.FirstOrDefault(x => x.Matches(programPath, null));
            return p != null && p.Matches(null, appId);
        }

        /// <summary>The players to pause because <paramref name="started"/> just started playing.</summary>
        public static IReadOnlyList<PlayerFacts> ToPause(PlayerFacts started, IEnumerable<PlayerFacts> all)
        {
            if (started == null || !started.Playing || !started.OnMediaScreen) return Array.Empty<PlayerFacts>();
            return all.Where(p => p != null && !ReferenceEquals(p, started) && p.Playing && p.OnMediaScreen
                                  && !string.Equals(p.SourceAppId, started.SourceAppId, StringComparison.OrdinalIgnoreCase))
                      .ToList();
        }
    }
}
