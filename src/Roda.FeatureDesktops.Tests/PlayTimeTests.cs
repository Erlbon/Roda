// Roda addition (22 Dec 2026, card 3981A): play time is added per game, survives a save, and shows in the game's line.
using System;
using System.IO;
using Otium.Engine;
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
        public void TheLineShowsPlayTimeOnlyOnceThereIsSome()
        {
            var game = new GameEntry("C:/games/z.nes", null, "Zelda", 0, null);
            Assert.Equal(new[] { "Never played" }, ConsoleLibraryView.FactParts(game, 0));
            Assert.Contains("1.5 h played", ConsoleLibraryView.FactParts(game, 90));
        }
    }
}
