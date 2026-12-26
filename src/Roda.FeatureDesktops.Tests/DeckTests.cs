// Roda addition (26 Dec 2026, cards 4342B-4349B): what a tape, a list and the dial are.
using System;
using System.IO;
using System.Linq;
using Roda.FeatureDesktops.Deck;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class DeckTests
    {
        [Fact]
        public void AChannelListGivesNamesAndAddressesAndFilesBesideIt()
        {
            string folder = Path.GetTempPath().TrimEnd('\\');
            var items = DeckRules.ParseList(
                "\uFEFF#EXTM3U\r\n#EXTINF:-1 tvg-id=\"a\" group-title=\"News, world\",News One\r\nhttp://example.test/one.m3u8\r\n\r\n#comment\r\nsong.mp3\r\n",
                folder);
            Assert.Equal(new[] { "News One", "song" }, items.Select(i => i.Name));
            Assert.Equal("http://example.test/one.m3u8", items[0].Source);
            Assert.Equal(Path.Combine(folder, "song.mp3"), items[1].Source);
        }

        [Fact]
        public void ATapeIsTheFoldersPlayableFilesWithTrackTwoBeforeTrackTen()
        {
            var dir = Directory.CreateTempSubdirectory("roda-deck");
            try
            {
                foreach (string name in new[] { "10 last.mp3", "2 first.flac", "cover.jpg" })
                    File.WriteAllText(Path.Combine(dir.FullName, name), "");
                Assert.Equal(new[] { "2 first", "10 last" }, DeckRules.FromFolder(dir.FullName).Select(i => i.Name));
            }
            finally { dir.Delete(recursive: true); }
        }

        [Fact]
        public void TheDialShowsSevenNamesAroundTheOneTunedInAndAClickFindsIt()
        {
            Assert.Equal((0, 3), DeckRules.DialWindow(3, 2));
            Assert.Equal((0, 7), DeckRules.DialWindow(500, 1));
            Assert.Equal((47, 7), DeckRules.DialWindow(500, 50));
            Assert.Equal((493, 7), DeckRules.DialWindow(500, 499));
            Assert.Equal(1, DeckRules.Station(DeckRules.StationAt(1, 3), 3));
            Assert.Equal(-1, DeckRules.Station(0.5, 0));
        }

        [Fact]
        public void TheDeckRemembersItsStationsAndStartsEmptyWithoutAFile()
        {
            var dir = Directory.CreateTempSubdirectory("roda-deck");
            try
            {
                string file = Path.Combine(dir.FullName, "Deck", "deck.json");
                Assert.Empty(DeckMemory.Load(file).Stations);
                var memory = new DeckMemory { Band = DialBand.Radio, Folded = true };
                memory.Stations.Add(new DeckItem("One", "http://example.test/one"));
                memory.Save(file);
                var back = DeckMemory.Load(file);
                Assert.Equal(DialBand.Radio, back.Band);
                Assert.True(back.Folded);
                Assert.Equal("One", Assert.Single(back.Stations).Name);
            }
            finally { dir.Delete(recursive: true); }
        }

        [Fact]
        public void ASingleVideoFileCanBePlayedDirectlyAsATape()
        {
            var dir = Directory.CreateTempSubdirectory("roda-deck");
            try
            {
                string film = Path.Combine(dir.FullName, "Evening News.mp4");
                File.WriteAllText(film, "");
                var item = Assert.Single(DeckRules.FromSource(film));
                Assert.Equal("Evening News", item.Name);
                Assert.Equal(film, item.Source);
            }
            finally { dir.Delete(recursive: true); }
        }

        [Fact]
        public void FullBandDialMapsPositionsAndDirectoriesCleanly()
        {
            Assert.Equal(0.005, DeckRules.BandPosition(0, 100), 3);
            Assert.Equal(0.995, DeckRules.BandPosition(99, 100), 3);
            Assert.Equal(0.25, DeckRules.BandPosition(0, 2), 3);
            Assert.Equal(0.75, DeckRules.BandPosition(1, 2), 3);
            Assert.Equal(0.5, DeckRules.BandPosition(0, 1));
            Assert.Equal(0, DeckRules.BandIndex(0.0, 100));
            Assert.Equal(99, DeckRules.BandIndex(1.0, 100));
            Assert.Equal(0, DeckRules.BandIndex(0.25, 2));
            Assert.Equal(1, DeckRules.BandIndex(0.75, 2));
            Assert.Equal(-1, DeckRules.BandIndex(0.5, 0));

            var combined = DeckRules.CombineStations(
                new[] { new DeckItem("Custom", "http://example.test/a") },
                new[] { new DeckItem("Dup", "http://example.test/a"), new DeckItem("Dir", "http://example.test/b") });
            Assert.Equal(new[] { "Custom", "Dir" }, combined.Select(i => i.Name));

            Assert.EndsWith("/countries/no.m3u", DeckRules.DefaultTvDirectory("NO"));
            Assert.EndsWith("/countries/uk.m3u", DeckRules.DefaultTvDirectory("GB"));
            Assert.EndsWith("/streams/gb/gb.m3u", DeckRules.DefaultRadioDirectory("GB"));
            Assert.EndsWith("/streams/no/no.m3u", DeckRules.DefaultRadioDirectory("NO"));
        }

        [Fact]
        public void TheDecksSoundsAreWavData()
        {
            byte[] wav = DeckSounds.Knock((0, 0.05, 200, 1));
            Assert.Equal("RIFF", System.Text.Encoding.ASCII.GetString(wav, 0, 4));
            Assert.Equal(wav.Length - 8, BitConverter.ToInt32(wav, 4));
        }
    }
}
