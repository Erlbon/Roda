// Roda addition (26 Dec 2026, cards 4342B-4349B): what a tape, a list and the dial are.
using System;
using System.Collections.Generic;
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
        public void M3uPreservesVlcOptionsAndRedactsFallbackCredentials()
        {
            string m3u = "#EXTM3U\n"
                + "#EXTINF:-1 http-user-agent=\"RodaTest/1\",Channel One\n"
                + "#EXTVLCOPT:http-referrer=https://example.test/\n"
                + "http://alice:secret@example.test:8080/live/1.ts\n"
                + "https://bob:hunter2@example.test/stream.m3u8?token=xyz\n";
            var items = DeckRules.ParseList(m3u, null);
            Assert.Equal(2, items.Count);
            Assert.Equal("Channel One", items[0].Name);
            Assert.Equal("http://alice:secret@example.test:8080/live/1.ts", items[0].Source);
            Assert.Equal(new[] { "http-user-agent=RodaTest/1", "http-referrer=https://example.test/" }, items[0].Options);
            Assert.Equal("https://example.test/stream.m3u8", items[1].Name);
            Assert.Equal("https://bob:hunter2@example.test/stream.m3u8?token=xyz", items[1].Source);
            Assert.Null(items[1].Options);
        }

        [Fact]
        public void FavouriteChannelsPersistWithOrderAndOptions()
        {
            var dir = Directory.CreateTempSubdirectory("roda-deck");
            try
            {
                string file = Path.Combine(dir.FullName, "Deck", "deck.json");
                var memory = new DeckMemory { Channels = DeckRules.FavouritesSource, TvGlassPercent = 45, TvFillScreen = false, TvGlowRaster = false };
                memory.FavouriteChannels.Add(new DeckItem("NRK 1", "http://example.test/nrk1.m3u8", new[] { "http-user-agent=Roda/1" }));
                memory.FavouriteChannels.Add(new DeckItem("TV 2", "http://example.test/tv2.m3u8"));
                memory.Save(file);

                var back = DeckMemory.Load(file);
                Assert.Equal(DeckRules.FavouritesSource, back.Channels);
                Assert.Equal(45, back.TvGlassPercent);
                Assert.False(back.TvFillScreen);
                Assert.False(back.TvGlowRaster);
                Assert.Equal(new[] { "NRK 1", "TV 2" }, back.FavouriteChannels.Select(c => c.Name));
                Assert.Equal(new[] { "http-user-agent=Roda/1" }, back.FavouriteChannels[0].Options);
                Assert.Null(back.FavouriteChannels[1].Options);
            }
            finally { dir.Delete(recursive: true); }
        }

        [Fact]
        public void XtreamParsesCategoriesLiveAndMovieStreamsAndSplitsM3uUrls()
        {
            Assert.True(XtreamClient.TrySplitM3uUrl(
                "http://tv.example.test:8080/get.php?username=alice&password=secret&type=m3u_plus",
                out string srv, out string u, out string p));
            Assert.Equal("http://tv.example.test:8080", srv);
            Assert.Equal("alice", u);
            Assert.Equal("secret", p);

            Assert.Equal("http://tv.example.test:8080", XtreamClient.NormalizeServer("tv.example.test:8080/player_api.php/"));
            Assert.True(XtreamClient.TryParseSource(XtreamClient.LiveCategory("42"), out bool isMovie1, out string cat1));
            Assert.False(isMovie1);
            Assert.Equal("42", cat1);
            Assert.True(XtreamClient.TryParseSource(XtreamClient.MoviesCategory("99"), out bool isMovie2, out string cat2));
            Assert.True(isMovie2);
            Assert.Equal("99", cat2);

            var cats = XtreamClient.ParseCategoriesJson("[{\"category_id\":\"10\",\"category_name\":\"Norway\"},{\"category_id\":20,\"category_name\":\"Movies\"}]");
            Assert.Equal(new[] { "10:Norway", "20:Movies" }, cats.Select(c => $"{c.Id}:{c.Name}"));

            var account = new XtreamAccount { Server = "http://tv.example.test:8080", Username = "alice" };
            account.SetPassword("secret");
            Assert.Equal("secret", account.ReadPassword());
            Assert.NotEqual("secret", account.ProtectedPassword);

            var live = XtreamClient.ParseStreamsJson("[{\"stream_id\":101,\"name\":\"NRK 1 HD\"}]", account, movies: false);
            Assert.Single(live);
            Assert.Equal("NRK 1 HD", live[0].Name);
            Assert.Equal("http://tv.example.test:8080/live/alice/secret/101.ts", live[0].Source);
            Assert.Equal(new[] { "http-user-agent=" + XtreamClient.DefaultUserAgent }, live[0].Options);

            var vod = XtreamClient.ParseStreamsJson("[{\"stream_id\":9001,\"name\":\"Classic Film\",\"container_extension\":\"mkv\"}]", account, movies: true);
            Assert.Single(vod);
            Assert.Equal("Classic Film", vod[0].Name);
            Assert.Equal("http://tv.example.test:8080/movie/alice/secret/9001.mkv", vod[0].Source);

            // Saved M3U list with embedded password encrypts source with DPAPI and strips credentials from display Name
            var secretM3u = SavedSource.Create("http://tv.example.test:8080/get.php?username=alice&password=secret&type=m3u_plus");
            Assert.Null(secretM3u.Source);
            Assert.NotNull(secretM3u.ProtectedSource);
            Assert.Equal("tv.example.test", secretM3u.Name);
            Assert.Equal("http://tv.example.test:8080/get.php?username=alice&password=secret&type=m3u_plus", secretM3u.ReadSource());

            string localPath = Path.Combine(Path.GetTempPath(), "My Channels.m3u");
            var localM3u = SavedSource.Create(localPath);
            Assert.Equal("My Channels", localM3u.Name);
            Assert.Equal(localPath, localM3u.ReadSource());
            Assert.Null(localM3u.ProtectedSource);
        }

        [Fact]
        public void CategoryFilterAutoCompactsToAllowlistOrBlocklistAndParsesM3uGroups()
        {
            string[] all = new[] { "NO | Generell", "NO | Nyheter", "UK | News", "DE | Sport", "FR | Cinéma", "XXX | Adult" };

            // Keeping 2 of 6 compacts into future-proof allowlist ("only"), so newly added junk groups stay hidden
            var hidden4 = new HashSet<string>(new[] { "UK | News", "DE | Sport", "FR | Cinéma", "XXX | Adult" }, StringComparer.OrdinalIgnoreCase);
            CategoryFilter allow = CategoryFilter.FromHidden(all, hidden4);
            Assert.NotNull(allow);
            Assert.Equal("only", allow.Mode);
            Assert.True(allow.Allows("NO | Generell"));
            Assert.False(allow.Allows("AR | Newly Added Bloat"));

            // Hiding 1 of 6 compacts into blocklist ("hide"), so new normal groups appear automatically
            var hidden1 = new HashSet<string>(new[] { "XXX | Adult" }, StringComparer.OrdinalIgnoreCase);
            CategoryFilter block = CategoryFilter.FromHidden(all, hidden1);
            Assert.NotNull(block);
            Assert.Equal("hide", block.Mode);
            Assert.False(block.Allows("XXX | Adult"));
            Assert.True(block.Allows("SE | Allmänt"));

            // Hiding none returns null (no filter needed)
            Assert.Null(CategoryFilter.FromHidden(all, new HashSet<string>()));

            // ParseList captures group-title and ApplyCategoryFilter filters entries cleanly
            string m3u = "#EXTM3U\n#EXTINF:-1 group-title=\"NO | Generell\",NRK1\nhttp://tv.example.test/1.ts\n#EXTINF:-1 group-title=\"XXX | Adult\",SkipMe\nhttp://tv.example.test/2.ts\n";
            List<DeckItem> parsed = DeckRules.ParseList(m3u, null);
            Assert.Equal(2, parsed.Count);
            Assert.Equal("NO | Generell", parsed[0].Group);
            Assert.Equal("XXX | Adult", parsed[1].Group);
            List<DeckItem> filtered = DeckRules.ApplyCategoryFilter(parsed, block);
            Assert.Single(filtered);
            Assert.Equal("NRK1", filtered[0].Name);
        }

        [Fact]
        public void XtreamEpgDecodesBase64AndComputesProgressAndResumeStripsSecrets()
        {
            string titleB64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Dagsrevyen"));
            string descB64 = Convert.ToBase64String(System.Text.Encoding.UTF8.GetBytes("Nyheter fra Norge og verden."));
            DateTimeOffset now = new DateTimeOffset(2026, 12, 30, 19, 15, 0, TimeSpan.Zero);
            long start = new DateTimeOffset(2026, 12, 30, 19, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
            long stop = new DateTimeOffset(2026, 12, 30, 20, 0, 0, TimeSpan.Zero).ToUnixTimeSeconds();
            string json = $"{{\"epg_listings\":[{{\"title\":\"{titleB64}\",\"description\":\"{descB64}\",\"start_timestamp\":\"{start}\",\"stop_timestamp\":\"{stop}\"}}]}}";

            List<EpgItem> epg = XtreamClient.ParseShortEpgJson(json, now);
            Assert.Single(epg);
            Assert.Equal("Dagsrevyen", epg[0].Title);
            Assert.Equal("Nyheter fra Norge og verden.", epg[0].Desc);
            Assert.InRange(epg[0].Pct, 0.24, 0.26);
            Assert.Equal("101", XtreamClient.TryExtractLiveStreamId("http://tv.example.test:8080/live/alice/secret/101.ts"));

            // Resume key strips credentials from Xtream movie URLs and clears once watched past 94%
            var mem = new DeckMemory();
            string movieUrl = "http://tv.example.test:8080/movie/alice/secret/9001.mkv";
            Assert.DoesNotContain("secret", DeckRules.ResumeKey(movieUrl));
            Assert.True(DeckRules.RecordResume(mem, movieUrl, 1200, 5400, seekable: true));
            Assert.Equal(1200, DeckRules.GetResumeSeconds(mem, movieUrl));
            Assert.True(DeckRules.RecordResume(mem, movieUrl, 5200, 5400, seekable: true));
            Assert.Null(DeckRules.GetResumeSeconds(mem, movieUrl));
        }

        [Fact]
        public void TrackerChiptuneAndMidiFilesArePlayableIncludingAmigaPrefixes()
        {
            Assert.True(DeckRules.IsPlayable("second_reality.s3m"));
            Assert.True(DeckRules.IsPlayable("space_debris.mod"));
            Assert.True(DeckRules.IsPlayable("mod.stardust"));
            Assert.True(DeckRules.IsPlayable("xm.nordic_lights"));
            Assert.True(DeckRules.IsPlayable("tune.xm"));
            Assert.True(DeckRules.IsPlayable("song.it"));
            Assert.True(DeckRules.IsPlayable("song.mptm"));
            Assert.True(DeckRules.IsPlayable("commando.sid"));
            Assert.True(DeckRules.IsPlayable("chrono.spc"));
            Assert.True(DeckRules.IsPlayable("monkey.mid"));
            Assert.True(DeckRules.IsMidi("monkey.mid"));
            Assert.True(DeckRules.IsMidi("karaoke.kar"));
            Assert.False(DeckRules.IsMidi("space_debris.mod"));
            Assert.NotEmpty(DeckRules.SceneRadioStations);
        }

        [Fact]
        public void HiFiPreferencesRoundTripInDeckMemory()
        {
            string file = Path.Combine(Path.GetTempPath(), "roda-deck-hifi-" + Guid.NewGuid().ToString("N") + ".json");
            try
            {
                var mem = new DeckMemory
                {
                    TvScanlines = true,
                    LoudnessNorm = false,
                    EqPreset = "vinyl",
                    ShowTvForMusic = true,
                    OnlineLyrics = false,
                };
                mem.Save(file);
                DeckMemory loaded = DeckMemory.Load(file);
                Assert.True(loaded.TvScanlines);
                Assert.False(loaded.LoudnessNorm);
                Assert.Equal("vinyl", loaded.EqPreset);
                Assert.True(loaded.ShowTvForMusic);
                Assert.False(loaded.OnlineLyrics);
            }
            finally
            {
                if (File.Exists(file)) File.Delete(file);
            }
        }

        [Fact]
        public void MediaServerSecretsUseDpapiAndWebChannelHostsAreRecognized()
        {
            var srv = new MediaServerAccount { Id = "srv1", Kind = "subsonic", Name = "Home", Server = "http://music.example.test:4533", Username = "alice" };
            srv.SetSecret("s3cr3t");
            Assert.Equal("s3cr3t", srv.ReadSecret());
            Assert.NotEqual("s3cr3t", srv.ProtectedSecret);

            Assert.True(MediaServerClient.IsWebChannelUrl("https://www.youtube.com/watch?v=dQw4w9WgXcQ"));
            Assert.True(MediaServerClient.IsWebChannelUrl("https://tv.nrk.no/direkte/nrk1"));
            Assert.True(MediaServerClient.IsWebChannelUrl("https://www.svtplay.se/kanaler/svt1"));
            Assert.True(MediaServerClient.IsWebChannelUrl("https://www.twitch.tv/demo"));
            Assert.True(MediaServerClient.IsWebChannelUrl("ytdlp:https://example.test/stream"));
            Assert.False(MediaServerClient.IsWebChannelUrl("http://192.168.1.10/live/stream.ts"));
            Assert.Equal("https://tv.nrk.no/direkte/nrk1", MediaServerClient.StripWebPrefix("ytdlp:https://tv.nrk.no/direkte/nrk1"));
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
