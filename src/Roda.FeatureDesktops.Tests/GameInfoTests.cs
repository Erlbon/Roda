// Roda addition (22 Dec 2026, card 3982A): what Steam's public answers become on a game's page.
using System;
using System.IO;
using System.Threading.Tasks;
using Roda.FeatureDesktops.Games;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class GameInfoTests
    {
        private const string Details = "{\"620\":{\"success\":true,\"data\":{\"name\":\"Portal 2\",\"short_description\":\"The &quot;Perpetual Testing&quot; has grown.<br>More.\","
            + "\"developers\":[\"Valve\"],\"genres\":[{\"id\":\"1\",\"description\":\"Action\"},{\"id\":\"25\",\"description\":\"Adventure\"}],\"release_date\":{\"coming_soon\":false,\"date\":\"18 Apr, 2011\"},"
            + "\"pc_requirements\":{\"minimum\":\"<strong>Minimum:</strong><br><ul><li><strong>OS:</strong> Windows 7</li><li><strong>Memory:</strong> 2 GB RAM</li></ul>\"},"
            + "\"metacritic\":{\"score\":95,\"url\":\"x\"},\"recommendations\":{\"total\":394554},"
            + "\"screenshots\":[{\"id\":0,\"path_thumbnail\":\"https://example.test/a.jpg\"},{\"id\":1,\"path_thumbnail\":\"https://example.test/b.jpg\"}]}}}";

        [Fact]
        public void TheStoresAnswerBecomesPlainFacts()
        {
            GameInfo info = GameInfo.FromAppDetails(Details, 620);
            Assert.Equal("Portal 2", info.Name);
            Assert.Equal("The \"Perpetual Testing\" has grown.\nMore.", info.Short);
            Assert.Equal("Valve", info.Developers);
            Assert.Equal("Action, Adventure", info.Genres);
            Assert.Equal("18 Apr, 2011", info.Release);
            Assert.Equal(95, info.Metacritic);
            Assert.Equal(394554, info.Recommendations);
            Assert.Equal(2, info.Screenshots.Count);
            Assert.Contains("OS: Windows 7", info.Minimum.Replace("\n", " "));
            Assert.DoesNotContain("<", info.Minimum);
        }

        [Fact]
        public void AGameSteamHasNoPageForGivesNothing()
        {
            Assert.Null(GameInfo.FromAppDetails("{\"999\":{\"success\":false}}", 999));
        }

        [Fact]
        public void PlayersAndNewsAreRead()
        {
            Assert.Equal(3077, GameInfo.PlayersFrom("{\"response\":{\"player_count\":3077,\"result\":1}}"));
            var news = GameInfo.NewsFrom("{\"appnews\":{\"appid\":620,\"newsitems\":[{\"title\":\"Patch\",\"contents\":\"Fixed <b>bugs</b>\",\"date\":1790000000}]}}");
            Assert.Single(news);
            Assert.Equal("Patch", news[0].Title);
            Assert.Equal("Fixed bugs", news[0].Text);
        }

        [Fact]
        public async Task WithLookingUpOffOnlyTheCacheIsUsedAndNothingIsSent()
        {
            string folder = Path.Combine(Path.GetTempPath(), "roda-gameinfo-" + Guid.NewGuid().ToString("N"));
            try
            {
                Assert.Null(await GameInfo.GetAsync(620, folder, online: false));
                Directory.CreateDirectory(folder);
                File.WriteAllText(Path.Combine(folder, "620.json"), System.Text.Json.JsonSerializer.Serialize(new GameInfo { Name = "Portal 2", Fetched = DateTime.UtcNow.AddDays(-3) }));
                Assert.Equal("Portal 2", (await GameInfo.GetAsync(620, folder, online: false)).Name);
            }
            finally { if (Directory.Exists(folder)) Directory.Delete(folder, true); }
        }
    }
}
