// Roda addition (22 Dec 2026, card 3983A): the Epic and GOG tabs list games from what the launchers leave on the PC.
using System.Collections.Generic;
using Roda.FeatureDesktops.Games;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class StoreLibrariesTests
    {
        private const string Game = "{\"DisplayName\":\"Hades\",\"InstallLocation\":\"D:/Epic/Hades\",\"LaunchExecutable\":\"x64/Hades.exe\",\"AppName\":\"Min\","
            + "\"CatalogNamespace\":\"ns1\",\"CatalogItemId\":\"item1\",\"InstallSize\":123456,\"AppCategories\":[\"public\",\"games\",\"applications\"]}";

        [Fact]
        public void AnEpicGameIsListedWithTheLinkThatStartsIt()
        {
            var games = new List<SteamGame>();
            StoreLibraries.AddEpic(games, Game);
            SteamGame g = Assert.Single(games);
            Assert.Equal("Hades", g.Name);
            Assert.Equal("Epic", g.Store);
            Assert.Equal("D:/Epic/Hades", g.InstallPath);
            Assert.Equal(123456, g.SizeOnDisk);
            Assert.Equal("com.epicgames.launcher://apps/ns1%3Aitem1%3AMin?action=launch&silent=true", g.LaunchLink);
        }

        [Fact]
        public void EpicAddOnsToolsAndUnfinishedInstallsAreLeftOut()
        {
            var games = new List<SteamGame>();
            StoreLibraries.AddEpic(games, Game.Replace("\"AppName\":\"Min\"", "\"AppName\":\"Dlc\",\"MainGameAppName\":\"Min\""));
            StoreLibraries.AddEpic(games, Game.Replace("\"games\"", "\"addons\""));
            StoreLibraries.AddEpic(games, Game.Replace("\"AppName\"", "\"bIsIncompleteInstall\":true,\"AppName\""));
            Assert.Empty(games);
        }

        [Fact]
        public void AGogGameIsListedAndItsAddOnIsNot()
        {
            var game = new Dictionary<string, string> { ["gameID"] = "1207658930", ["gameName"] = "Fallout", ["path"] = "D:/GOG/Fallout", ["exe"] = "D:/GOG/Fallout/falloutw.exe", ["launchParam"] = "-x" };
            SteamGame g = StoreLibraries.GogGame(game);
            Assert.Equal("GOG", g.Store);
            Assert.Equal("D:/GOG/Fallout/falloutw.exe", g.Exe);
            Assert.Equal("-x", g.LaunchArgs);
            game["dependsOn"] = "1207658930";
            Assert.Null(StoreLibraries.GogGame(game));
        }

        [Fact]
        public void AGameKeepsItsNumberAndTwoGamesDoNotShareOne()
        {
            Assert.Equal(StoreLibraries.IdOf("epic:Min"), StoreLibraries.IdOf("epic:Min"));
            Assert.NotEqual(StoreLibraries.IdOf("epic:Min"), StoreLibraries.IdOf("gog:Min"));
        }

        [Fact]
        public void AStoreGamesLineSaysWhereItIsFromInsteadOfNeverPlayed()
        {
            var games = new List<SteamGame>();
            StoreLibraries.AddEpic(games, Game);
            Assert.Equal("From Epic", GameLibraryWindow.FactParts(games[0])[0]);
        }
    }
}
