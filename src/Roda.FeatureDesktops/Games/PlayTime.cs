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

    /// <summary>The game running now, kept in a file while it runs, so the time is not lost when Roda ends first. Roda
    /// writes <see cref="LastSeen"/> once a minute. At its next start the same process (same id and same start time) is
    /// followed again; a game that has ended since counts up to <see cref="LastSeen"/>, the last time it was seen running.</summary>
    public sealed class PlayingNote
    {
        public string GamePath { get; set; }
        public string Name { get; set; }
        public string ProgramPath { get; set; }
        public int ProcessId { get; set; }
        public DateTime? ProcessStart { get; set; }
        public DateTime Started { get; set; }
        public DateTime LastSeen { get; set; }

        /// <summary>Null when there is no file; throws when the file is damaged.</summary>
        public static PlayingNote Read(string file) =>
            File.Exists(file) ? JsonSerializer.Deserialize<PlayingNote>(File.ReadAllText(file)) : null;

        public void Write(string file) => Roda.Common.Helpers.AtomicFile.WriteAllText(file, JsonSerializer.Serialize(this));

        /// <summary>True only when the process now holding the id started when the game's did; an id used again by another
        /// program, or a start time that was never known, is not the game.</summary>
        public bool IsStillRunning(DateTime? processStartNow) => ProcessStart != null && processStartNow == ProcessStart;

        /// <summary>What is known to have been played: up to the last time the game was seen running.</summary>
        public TimeSpan KnownTime => LastSeen > Started ? LastSeen - Started : TimeSpan.Zero;
    }
}
