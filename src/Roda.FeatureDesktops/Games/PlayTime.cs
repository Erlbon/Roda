// Roda addition (22 Dec 2026, card 3981A). Licensed under the Apache License 2.0, like the rest of this tree.
// How long each game Roda started has run, kept in a file of its own in the Games folder (the console library file
// belongs to Spoke-Otium). Steam games keep Steam's own numbers and are not counted here.

using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;

namespace Roda.FeatureDesktops.Games
{
    public sealed class PlayTime
    {
        private readonly Dictionary<string, long> _seconds;

        private PlayTime(Dictionary<string, long> seconds) => _seconds = seconds;

        public static PlayTime Load(string file) =>
            new PlayTime(new Dictionary<string, long>(File.Exists(file) ? JsonSerializer.Deserialize<Dictionary<string, long>>(File.ReadAllText(file)) : new Dictionary<string, long>(), StringComparer.OrdinalIgnoreCase));

        public void Save(string file) => Roda.Common.Helpers.AtomicFile.WriteAllText(file, JsonSerializer.Serialize(_seconds));

        /// <summary>Whole minutes played; 0 for a game not counted yet.</summary>
        public int Minutes(string gamePath) => _seconds.TryGetValue(gamePath, out long s) ? (int)Math.Min(int.MaxValue, s / 60) : 0;

        public void Add(string gamePath, TimeSpan played)
        {
            if (played <= TimeSpan.Zero) return;
            _seconds[gamePath] = (_seconds.TryGetValue(gamePath, out long s) ? s : 0) + (long)played.TotalSeconds;
        }
    }
}
