// Roda addition (22 Dec 2026, card 3981A): play time is added per game, survives a save, and shows in the game's line.
using System;
using System.IO;
using Roda.FeatureDesktops.Games;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class PlayTimeTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "roda-playtime-" + Guid.NewGuid().ToString("N"));

        public PlayTimeTests() => Directory.CreateDirectory(_folder);

        public void Dispose() => Directory.Delete(_folder, true);

        [Fact]
        public void TimeAddsUpPerGameAndSurvivesASave()
        {
            string file = Path.Combine(_folder, "playtime.json");
            PlayTime time = PlayTime.Load(file);
            time.Add("C:/games/a.nes", TimeSpan.FromMinutes(20));
            time.Add("C:/games/A.NES", TimeSpan.FromMinutes(25));
            time.Add("C:/games/b.sfc", TimeSpan.FromSeconds(30));
            time.Save(file);

            PlayTime again = PlayTime.Load(file);
            Assert.Equal(45, again.Minutes("C:/games/a.nes"));
            Assert.Equal(0, again.Minutes("C:/games/b.sfc"));
            Assert.Equal(0, again.Minutes("C:/games/never.nes"));
        }

        [Fact]
        public void ARunningGameSurvivesInTheNoteAndIsFollowedOnlyWhileItIsTheSameProcess()
        {
            string file = Path.Combine(_folder, "playing.json");
            DateTime start = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);
            new PlayingNote { GamePath = "C:/games/a.nes", Name = "A", ProcessId = 42, ProcessStart = start, Started = start, LastSeen = start.AddMinutes(30) }.Write(file);

            PlayingNote note = PlayingNote.Read(file);
            Assert.Equal("A", note.Name);
            Assert.True(note.IsStillRunning(start));
            Assert.False(note.IsStillRunning(start.AddHours(2)));   // the id belongs to another program now
            Assert.False(note.IsStillRunning(null));
            Assert.Equal(TimeSpan.FromMinutes(30), note.KnownTime);
        }

        [Fact]
        public void AGameWhoseStartTimeWasNeverKnownIsNotFollowedAndAClockStepBackCountsNothing()
        {
            DateTime t = new DateTime(2026, 12, 26, 10, 0, 0, DateTimeKind.Utc);
            var note = new PlayingNote { ProcessId = 42, Started = t, LastSeen = t.AddMinutes(-5) };
            Assert.False(note.IsStillRunning(t));
            Assert.Equal(TimeSpan.Zero, note.KnownTime);
        }

        [Fact]
        public void NoNoteIsNullAndADamagedNoteThrowsForTheCallerToSay()
        {
            string file = Path.Combine(_folder, "playing.json");
            Assert.Null(PlayingNote.Read(file));
            File.WriteAllText(file, "{ not json");
            Assert.ThrowsAny<System.Text.Json.JsonException>(() => PlayingNote.Read(file));
        }

        [Fact]
        public void TheLineShowsPlayTimeOnlyOnceThereIsSome()
        {
            var game = new GameEntry("C:/games/z.nes", null, "Zelda", 0, null);
            Assert.Equal(new[] { "Never played" }, ConsoleLibraryView.FactParts(game, 0));
            Assert.Contains("1.5 h played", ConsoleLibraryView.FactParts(game, 90));
        }
    }
}
