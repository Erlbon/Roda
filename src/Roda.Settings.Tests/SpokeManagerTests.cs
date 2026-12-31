// Roda addition (10 Dec 2026, Spoke Manager first slice): the shared release rules (ReleaseRules), spokes.json and its
// rules (SpokeList), the rows of the Spokes page (PartRules), the record of installed parts and the folder work.
// Every file these tests write is in a folder of their own under the system's temp folder, deleted afterwards.
using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using Roda.Common.Localization;
using Roda.Common.Spokes;
using Roda.Common.Updates;
using Xunit;

namespace Roda.Settings.Tests
{
    public class ReleaseRulesTests
    {
        private const string Hash = "9814b0bddfee431d9d75f4c3f0c7caf00e49ea524e070c166a484a014f66fbff";

        private static string Release(string tag, params string[] assets) => "{\"tag_name\":\"" + tag + "\",\"html_url\":\"https://github.com/Erlbon/qemu/releases/tag/" + tag +
            "\",\"published_at\":\"2026-12-10T12:00:00Z\",\"assets\":[" +
            string.Join(",", assets.Select(a => "{\"name\":\"" + a + "\",\"size\":123,\"digest\":\"sha256:" + Hash + "\",\"browser_download_url\":\"https://x/" + a + "\"}")) + "]}";

        [Theory]
        [InlineData("roda-0.4.770", "0.4.770")]
        [InlineData("v9.2.0", "9.2.0")]
        [InlineData("qemu-9.2.0-roda.1", "9.2.0")]
        [InlineData("roda-11.2.0-1", "11.2.0")]
        [InlineData("peroxide-2026-12-17", "2026.12.17")]
        [InlineData("peroxide-2026-12-04", "2026.12.4")]
        public void VersionFromAnyTag_reads_from_the_first_digit(string tag, string expected) =>
            Assert.Equal(Version.Parse(expected), ReleaseRules.VersionFromAnyTag(tag));

        [Fact]
        public void A_later_dated_tag_is_a_newer_version()
        {
            var installed = ReleaseRules.VersionFromAnyTag("peroxide-2026-12-14");
            var available = ReleaseRules.VersionFromAnyTag("peroxide-2026-12-17");
            Assert.True(UpdateRules.IsNewer(installed, available));
            Assert.False(UpdateRules.IsNewer(available, installed));
        }

        [Theory]
        [InlineData("latest")]
        [InlineData("")]
        [InlineData(null)]
        public void VersionFromAnyTag_gives_null_without_digits(string tag) => Assert.Null(ReleaseRules.VersionFromAnyTag(tag));

        [Theory]
        [InlineData("qemu-roda-win64.zip", "*win64*.zip", true)]
        [InlineData("QEMU-RODA-WIN64.ZIP", "*win64*.zip", true)]
        [InlineData("source.tar.xz", "*win64*.zip", false)]
        [InlineData("Roda-wallpapers.zip", "Roda-wallpapers*.zip", true)]
        [InlineData("Roda-wallpapers-0.4.770.zip", "Roda-wallpapers*.zip", true)]
        [InlineData("Roda-wallpapers.zip.sig", "Roda-wallpapers*.zip", false)]
        [InlineData("a+b(c).zip", "a+b(c).zip", true)]
        public void NameFits_uses_star_only(string name, string pattern, bool fits) => Assert.Equal(fits, ReleaseRules.NameFits(name, pattern));

        [Theory]
        [InlineData("Erlbon/qemu", true)]
        [InlineData("Erlbon/Spoke-Capio", true)]
        [InlineData("Erlbon/../x", false)]
        [InlineData("https://evil/x", false)]
        [InlineData("Erlbon", false)]
        [InlineData("Erlbon/qemu/releases", false)]
        [InlineData("", false)]
        public void IsRepository_takes_only_owner_and_name(string text, bool ok) => Assert.Equal(ok, ReleaseRules.IsRepository(text));

        [Fact]
        public void Parse_reads_every_file_and_finds_the_sums()
        {
            var r = ReleaseRules.Parse(Release("roda-11.2.0-1", "source.tar.xz", "qemu-roda-win64.zip", "SHA256SUMS"), "Erlbon/qemu");
            Assert.Equal("Erlbon/qemu", r.Repository);
            Assert.Equal(new Version(11, 2, 0), r.Version);
            Assert.Equal(3, r.Assets.Count);
            Assert.Equal("qemu-roda-win64.zip", r.Find("*win64*.zip").Name);
            Assert.Equal(123, r.Find("*win64*.zip").Size);
            Assert.Equal(Hash, r.Find("*win64*.zip").Sha256);
            Assert.Equal("SHA256SUMS", r.Sums.Name);
            Assert.Null(r.Find("*.exe"));
            Assert.False(r.Draft);
        }

        [Fact]
        public void Parse_refuses_what_it_cannot_read()
        {
            Assert.Null(ReleaseRules.Parse("not json", "Erlbon/qemu"));
            Assert.Null(ReleaseRules.Parse("{\"message\":\"Not Found\"}", "Erlbon/qemu"));
            Assert.Empty(ReleaseRules.Parse("{\"tag_name\":\"v1\",\"assets\":[{\"size\":1}]}", "Erlbon/qemu").Assets);
        }

        [Fact]
        public void Roda_update_reads_the_same_release()
        {
            string json = Release("roda-0.4.770", "RodaSetup-0.4.770-x64.exe", "SHA256SUMS.txt", "spokes.json", "Roda-wallpapers.zip");
            var info = UpdateRules.ParseLatest(json);
            Assert.Equal("RodaSetup-0.4.770-x64.exe", info.Setup.Name);
            Assert.Equal("SHA256SUMS.txt", info.Sums.Name);
            Assert.Equal("spokes.json", info.Release.Find(SpokeList.FileName).Name);
            Assert.NotNull(info.Release.Find("Roda-wallpapers*.zip"));
        }

        [Fact]
        public void WhyNotSafe_needs_the_sums_and_github_to_agree()
        {
            const string other = "ee87815224bc793529fa07bb0e1be31f12fd3301957bafb011bd39fcee3600d3";
            Assert.Null(ReleaseRules.WhyNotSafe(Hash, Hash, Hash));
            Assert.Null(ReleaseRules.WhyNotSafe(Hash, Hash.ToUpperInvariant(), null));
            Assert.NotNull(ReleaseRules.WhyNotSafe(Hash, null, Hash));
            Assert.NotNull(ReleaseRules.WhyNotSafe(Hash, other, Hash));
            Assert.NotNull(ReleaseRules.WhyNotSafe(Hash, Hash, other));
        }
    }

    public class SpokeListTests
    {
        // 4259A: the written list must not fall out of step with what it starts
        [Fact]
        public void Every_job_in_the_list_can_be_started_and_has_Norwegian()
        {
            string src = LanguageTests.SourceFolder();
            string code = string.Join("\n", System.IO.Directory.GetFiles(src, "*Command.cs", System.IO.SearchOption.AllDirectories)
                .Append(System.IO.Path.Combine(src, "Roda", "JobStarter.cs")).Select(System.IO.File.ReadAllText));
            var jobs = SpokeList.BuiltInList().SelectMany(p => p.Jobs.Select(j => (Part: p, Job: j))).ToList();
            Assert.NotEmpty(jobs);
            Assert.All(jobs, x =>
            {
                Assert.True(x.Job.Command == null ? x.Part.Opens
                    : code.Contains($"Identifier => \"{x.Job.Command}\"") || code.Contains($"[\"{x.Job.Command}\"] ="), x.Job.Text);
                Assert.NotNull(TextsFile.Lookup("nb_NO", x.Job.Text));
            });
        }

        [Theory]
        [InlineData("find", "Find duplicate files", "Find what fills a disk")]
        [InlineData("dup", "Find duplicate files")]
        [InlineData("disk full", "Find what fills a disk", "Free up space on the Windows drive")]
        [InlineData("garrio", "Open your chats")]
        [InlineData("whats", "Open your chats")]
        [InlineData("uplicate")]
        public void What_is_typed_finds_the_jobs(string typed, params string[] jobs) =>
            Assert.Equal(jobs, SpokeJobs.Match(SpokeList.BuiltInList(), typed, 4).Select(x => x.Job.Text));

        private static string List(string parts) => "{\"format\":1,\"parts\":[" + parts + "]}";

        private const string Wallpapers = "{\"id\":\"wallpapers\",\"name\":\"Roda's wallpapers\",\"kind\":\"roda\",\"repository\":\"Erlbon/Roda\",\"asset\":\"Roda-wallpapers*.zip\",\"folder\":\"roda:Wallpapers\",\"check\":\"wallpapers.json\"}";

        private static string SetupPart(string asset, string setup) =>
            "{\"id\":\"dossier\",\"name\":\"Dossier\",\"kind\":\"program\",\"repository\":\"Erlbon/dossier\",\"asset\":\"" + asset +
            "\",\"setup\":\"" + setup + "\",\"folder\":\"drive:Dossier\",\"check\":\"dossier.exe\"}";

        [Fact]
        public void A_part_whose_release_file_is_its_own_setup_needs_an_exe_and_an_Inno_AppId()
        {
            const string id = "{C61A77AD-D4A2-44EB-8CFB-B15A58A735F3}";
            Assert.Equal(id, Assert.Single(SpokeList.Parse(List(SetupPart("dossier-setup.exe", id)))).Setup);
            Assert.Empty(SpokeList.Parse(List(SetupPart("dossier.zip", id))));                       // a setup is an .exe
            Assert.Empty(SpokeList.Parse(List(SetupPart("dossier-setup.exe", "not-a-guid"))));       // the id goes into a registry path
        }

        [Fact]
        public void ScummVM_comes_from_its_own_server_at_the_version_of_its_latest_GitHub_tag()
        {
            var scummvm = SpokeList.BuiltInList().Single(p => p.Id == "scummvm");
            Assert.Equal("https://downloads.scummvm.org/frs/scummvm/2026.4.0/scummvm-2026.4.0-win32-x86_64.zip",
                ReleaseRules.DownloadUrl(scummvm.Download, "v2026.4.0"));
            Assert.Null(ReleaseRules.DownloadUrl(scummvm.Download, "nightly"));                                  // no version in the tag
            Assert.Null(ReleaseRules.DownloadUrl(scummvm.Download, "v1.0/../../x"));                             // nothing but a version goes into the address
            Assert.Null(ReleaseRules.DownloadUrl("http://downloads.scummvm.org/{version}/s-{version}.zip", "v1.0.0"));   // https only
            Assert.Empty(SpokeList.Parse(List("{\"id\":\"s\",\"name\":\"S\",\"kind\":\"program\",\"repository\":\"scummvm/scummvm\",\"download\":\"https://x.org/s.zip\",\"folder\":\"drive:S\",\"check\":\"s.exe\"}")));   // no {version}

            var release = ReleaseRules.OnOwnServer(new GitHubRelease { Repository = "scummvm/scummvm", Tag = "v2026.4.0", Version = new Version(2026, 4, 0) },
                ReleaseRules.DownloadUrl(scummvm.Download, "v2026.4.0"), 123_325_985);
            Assert.Equal(new[] { "scummvm-2026.4.0-win32-x86_64.zip", "scummvm-2026.4.0-win32-x86_64.zip.sha256" }, release.Assets.Select(a => a.Name).ToArray());
            Assert.Equal(123_325_985, release.Assets[0].Size);
            Assert.Null(release.Sums);   // checked against the .sha256 beside it, never a SHA256SUMS
        }

        [Fact]
        public void A_part_with_no_release_names_one_fixed_file_and_its_sha256_in_the_list()
        {
            static string Pinned(string download, string sha, string version, string check) =>
                "{\"id\":\"gu\",\"name\":\"GU\",\"kind\":\"program\",\"repository\":\"mrbumpy409/GeneralUser-GS\",\"download\":\"" + download +
                "\",\"sha256\":\"" + sha + "\",\"version\":\"" + version + "\",\"folder\":\"drive:GU\",\"check\":\"" + check + "\"}";
            const string url = "https://raw.githubusercontent.com/mrbumpy409/GeneralUser-GS/97049183643d5fc5a9322a69c5b09efb667c6c3a/GeneralUser-GS.sf2";
            string sha = new string('a', 64);
            var part = SpokeList.Parse(List(Pinned(url, sha.ToUpperInvariant(), "2.0.3", "GeneralUser-GS.sf2"))).Single();
            Assert.True(part.IsPinned);
            Assert.Equal(sha, part.Sha256);
            Assert.Equal("2.0.3", part.PinnedVersion);
            Assert.Empty(SpokeList.Parse(List(Pinned(url, sha, "2.0.3", "other.sf2"))));                    // the check is the file itself
            Assert.Empty(SpokeList.Parse(List(Pinned(url, "abc", "2.0.3", "GeneralUser-GS.sf2"))));          // not a SHA-256
            Assert.Empty(SpokeList.Parse(List(Pinned(url, sha, "latest", "GeneralUser-GS.sf2"))));           // no version
            Assert.Empty(SpokeList.Parse(List(Pinned("http" + url.Substring(5), sha, "2.0.3", "GeneralUser-GS.sf2"))));   // https only

            // 4402A: a zip is unpacked, and what shows that it is there may be in one folder in it
            Assert.Single(SpokeList.Parse(List(Pinned("https://x/ffmpeg-9.1.zip", sha, "9.1", @"bin\\ffmpeg.exe"))));
            Assert.Empty(SpokeList.Parse(List(Pinned("https://x/ffmpeg-9.1.zip", sha, "9.1", @"..\\ffmpeg.exe"))));
            Assert.Empty(SpokeList.Parse(List(Pinned("https://x/ffmpeg-9.1.zip", sha, "9.1", @"C:\\ffmpeg.exe"))));
            Assert.Empty(SpokeList.Parse(List(Pinned("https://x/ffmpeg-9.1.zip", sha, "9.1", @"a\\b\\ffmpeg.exe"))));
            Assert.Equal(@"bin\ffmpeg.exe", SpokeList.BuiltInList().Single(p => p.Id == "ffmpeg").Check);

            var generalUser = SpokeList.BuiltInList().Single(p => p.Id == "generaluser-gs");   // 3381C, read 17 Dec 2026
            Assert.True(generalUser.IsPinned);
            Assert.Equal(url, generalUser.Download);
        }

        [Fact]
        public void The_sha256_beside_a_file_may_hold_the_hash_alone_or_a_sha256sum_line()
        {
            const string hash = "fb60cfc0828ed86ef24a60c04b9390676493ab85892d81c56d1de90367d56736";
            Assert.Equal(hash, UpdateRules.HashBeside(hash + "\n", "scummvm.zip"));                  // ScummVM's, 17 Dec 2026
            Assert.Equal(hash, UpdateRules.HashBeside(hash + "  scummvm.zip\n", "scummvm.zip"));
            Assert.Null(UpdateRules.HashBeside("not a hash\n", "scummvm.zip"));
        }

        [Fact]
        public void A_part_may_name_one_other_part_it_needs_but_never_itself()
        {
            static string Agent(string needs) =>
                "{\"id\":\"phonebox\",\"name\":\"PhoneBox\",\"kind\":\"program\",\"repository\":\"ersinkoc/phonebox\",\"asset\":\"PhoneBoxAgent-*-win-x64.zip\"," +
                "\"folder\":\"drive:PhoneBox\",\"check\":\"PhoneBoxAgent.exe\",\"needs\":\"" + needs + "\"}";
            Assert.Equal("scrcpy", Assert.Single(SpokeList.Parse(List(Agent("scrcpy")))).Needs);
            Assert.Empty(SpokeList.Parse(List(Agent("phonebox"))));
            Assert.Empty(SpokeList.Parse(List(Agent("../scrcpy"))));
        }

        [Fact]
        public void The_shared_NET_comes_from_Microsoft_and_a_part_with_an_unchecked_zip_is_left_out()
        {
            var net = SpokeList.BuiltInList().Single(p => p.Id == SpokeList.DotNetId);
            var release = ReleaseRules.Listed(net.Repository, net.PinnedVersion, net.Packages);
            Assert.Equal(new[] { $"dotnet-runtime-{net.PinnedVersion}-win-x64.zip", $"windowsdesktop-runtime-{net.PinnedVersion}-win-x64.zip" }, release.Assets.Select(a => a.Name));
            Assert.All(release.Assets, a => Assert.StartsWith("https://builds.dotnet.microsoft.com/", a.Url));

            static string Net(string sha) => "{\"id\":\"dotnet\",\"name\":\".NET\",\"kind\":\"program\",\"repository\":\"dotnet/dotnet\",\"version\":\"10.0.16\"," +
                "\"folder\":\"programs:Spoke-DotNet\",\"check\":\"dotnet.exe\",\"packages\":[{\"url\":\"https://x/a.zip\",\"size\":1,\"sha512\":\"" + sha + "\"}]}";
            Assert.Single(SpokeList.Parse(List(Net(new string('a', 128)))));
            Assert.Empty(SpokeList.Parse(List(Net(new string('a', 64)))));
        }

        [Fact]
        public void The_small_file_of_a_Spoke_is_never_taken_by_a_Roda_that_does_not_know_the_shared_NET()
        {
            var sharing = SpokeList.BuiltInList().Where(p => p.Shared != null).ToList();
            Assert.NotEmpty(sharing);
            Assert.All(sharing, p => Assert.False(ReleaseRules.NameFits(p.Shared.Replace("*", "1.2.3"), p.Asset)));
        }

        [Fact]
        public void The_setup_runs_silently_with_no_optional_tasks_into_the_part_folder()
        {
            string args = PartFiles.SetupArguments(@"C:\Roda\Dossier");
            Assert.Contains("/VERYSILENT", args);
            Assert.Contains("/TASKS=\"\"", args);
            Assert.Contains("/DIR=\"C:\\Roda\\Dossier\"", args);
        }

        [Fact]
        public void The_list_built_into_Roda_holds_Capio_Fanum_Aliquid_Otium_Vigil_the_wallpapers_and_QEMU()
        {
            var list = SpokeList.BuiltInList();
            Assert.Equal(new[] { "capio", "fanum", "aliquid", "otium", "vigil", "wallpapers", "qemu", "aesopfenestra", "scrcpy", "generalmajor", "quadrum", "quaero", "ego", "garrio", "sincere", "peroxide", "gdu", "czkawka", "dossier", "ares", "scummvm", "generaluser-gs", "dosbox-staging", "phonebox", "littlejs", "puzzles", "aedilis", "east-delta", "struo", "compitum", "perdifficile", "imagemagick", "ffmpeg", "imaguncula", "dotnet", "presentmon", "enuntio", "enuntio-speech", "enuntio-norwegian", "enuntio-alba", "enuntio-jenny", "enuntio-aru", "tabula", "vlc", "fruor", "yt-dlp" }, list.Select(p => p.Id).ToArray());
            var tabula = list[^4];                                              // Spoke-Tabula: the change board
            Assert.Equal("Erlbon/Spoke-Tabula", tabula.Repository);
            Assert.True(ReleaseRules.NameFits("Spoke-Tabula-0.1.0-win-x64.zip", tabula.Asset));
            Assert.Null(tabula.Shared);                                        // 0.1.0 cannot find the shared .NET
            Assert.NotNull(TextsFile.Lookup("nb_NO", tabula.About));
            var vlc = list[^3];                                                 // 4342B: a fixed zip, unpacked
            Assert.True(vlc.IsPinned && !vlc.IsOneFile);
            Assert.Equal("libvlc.dll", vlc.Check);
            var fruor = list[^2];                                               // Spoke-Fruor: standalone TV & media Spoke
            Assert.Equal(PartKind.Spoke, fruor.Kind);
            Assert.Equal("Erlbon/Spoke-Fruor", fruor.Repository);
            Assert.Equal("programs:Spoke-Fruor", fruor.Folder);
            Assert.Equal("fruor.exe", fruor.Check);
            Assert.True(fruor.Opens);
            Assert.Equal("vlc", fruor.Needs);
            Assert.True(ReleaseRules.NameFits("Spoke-Fruor-0.1.1-win-x64.zip", fruor.Asset));
            Assert.True(ReleaseRules.NameFits("Spoke-Fruor-0.1.1-win-x64-net10.zip", fruor.Shared));
            Assert.NotNull(TextsFile.Lookup("nb_NO", fruor.About));
            var ytdlp = list[^1];                                               // yt-dlp: optional web channels resolver
            Assert.True(ytdlp.IsPinned && ytdlp.IsOneFile);
            Assert.Equal("yt-dlp.exe", ytdlp.Check);
            Assert.NotNull(TextsFile.Lookup("nb_NO", ytdlp.About));
            var ego = list[12];                                                 // 3857A: Spoke-Ego local identity vault
            Assert.Equal(PartKind.Spoke, ego.Kind);
            Assert.Equal("Erlbon/Spoke-Ego", ego.Repository);
            Assert.Equal("programs:Spoke-Ego", ego.Folder);
            Assert.Equal("ego-daemon.exe", ego.Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Ego-0.1.0-win-x64.zip", ego.Asset));
            var phoneBox = list[23];                                            // 3663A 3664A: the agent zip, with scrcpy's adb
            Assert.Equal("scrcpy", phoneBox.Needs);
            Assert.True(ReleaseRules.NameFits("PhoneBoxAgent-0.11.6-win-x64.zip", phoneBox.Asset));
            Assert.False(ReleaseRules.NameFits("PhoneBoxAgent-0.11.6-win-arm64.zip", phoneBox.Asset));
            Assert.False(ReleaseRules.NameFits("PhoneBox-0.11.6-win-x64-setup.exe", phoneBox.Asset));
            var dosBox = list[22];                                              // 3383A: the Windows x64 zip of DOSBox Staging 0.83.1's release
            Assert.True(ReleaseRules.NameFits("dosbox-staging-windows-x64-v0.83.1.zip", dosBox.Asset));
            Assert.False(ReleaseRules.NameFits("dosbox-staging-windows-x64-v0.83.1-setup.exe", dosBox.Asset));
            Assert.Equal(PartKind.Spoke, list[0].Kind);                         // Spoke-Capio, a part of its own (23 Dec 2026)
            Assert.Equal("capio.exe", list[0].Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Capio-0.1.0.1-win-x64.zip", list[0].Asset));
            Assert.Equal("Erlbon/Spoke-Capio", list[0].Repository);
            Assert.Equal(PartKind.Spoke, list[1].Kind);                         // Spoke-Fanum, a part of its own (22 Dec 2026)
            Assert.Equal("fanum.exe", list[1].Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Fanum-0.1.0.1-win-x64.zip", list[1].Asset));
            Assert.Equal("Erlbon/Spoke-Fanum", list[1].Repository);
            Assert.Equal(PartKind.Spoke, list[2].Kind);                         // Spoke-Aliquid, a part of its own (22 Dec 2026)
            Assert.Equal("RodaFind.exe", list[2].Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Aliquid-0.1.0.1-win-x64.zip", list[2].Asset));
            Assert.Equal("Erlbon/Spoke-Aliquid", list[2].Repository);
            Assert.Equal(PartKind.Spoke, list[3].Kind);                         // Spoke-Otium, a part of its own (22 Dec 2026)
            Assert.Equal("otium.exe", list[3].Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Otium-0.1.0.1-win-x64.zip", list[3].Asset));
            Assert.Equal("Erlbon/Spoke-Otium", list[3].Repository);
            Assert.Equal(PartKind.Spoke, list[4].Kind);                         // Spoke-Vigil, a part of its own (22 Dec 2026)
            Assert.Equal("vigil.exe", list[4].Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Vigil-0.1.0.1-win-x64.zip", list[4].Asset));
            Assert.Equal("Erlbon/Spoke-Vigil", list[4].Repository);
            Assert.Equal(PartKind.Roda, list[5].Kind);                          // 2672C
            Assert.Equal("Erlbon/Roda", list[5].Repository);
            Assert.Equal("drive:QEMU", list[6].Folder);                         // 2671A, 2642B
            Assert.Equal("qemu-system-x86_64.exe", list[6].Check);
            Assert.Equal(PartKind.Program, list[7].Kind);                       // 2677A: Aesop Fenestra is a part
            Assert.Equal("Erlbon/aesop-fenestra", list[7].Repository);
            Assert.Equal("drive:AesopFenestra", list[7].Folder);
            Assert.Equal("aesopfenestra.exe", list[7].Check);
            Assert.Equal(PartKind.Spoke, list[9].Kind);                         // the first Spoke of its own
            Assert.Equal("Erlbon/Spoke-Generalmajor", list[9].Repository);
            Assert.Equal("programs:Spoke-Generalmajor", list[9].Folder);        // where its own setup puts it too
            Assert.Equal("Generalmajor.exe", list[9].Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Generalmajor-0.1.0-win-x64.zip", list[9].Asset));
            Assert.False(ReleaseRules.NameFits("Spoke-Generalmajor-0.1.0-tools-source.zip", list[9].Asset));
            Assert.Equal(PartKind.Spoke, list[10].Kind);                         // Spoke-Quadrum (2560A, 2910A)
            Assert.Equal("Erlbon/Spoke-Quadrum", list[10].Repository);
            Assert.Equal("programs:Spoke-Quadrum", list[10].Folder);
            Assert.Equal("Quadrum.exe", list[10].Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Quadrum-0.1.0-win-x64.zip", list[10].Asset));
            var sincere = list[14];
            Assert.Equal(PartKind.Spoke, sincere.Kind);
            Assert.Equal("Erlbon/Spoke-Sincere", sincere.Repository);
            Assert.Equal("programs:Spoke-Sincere", sincere.Folder);             // its own setup's record is "Sincere" too
            Assert.Equal("SincereWindow.exe", sincere.Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Sincere-0.1.0.2-win-x64.zip", sincere.Asset));
            Assert.False(ReleaseRules.NameFits("SincereSetup-0.1.0.2.exe", sincere.Asset));
            var aedilis = list[26];                                             // 4274A 4286A: Spoke-Aedilis, the administration tools
            Assert.Equal(PartKind.Spoke, aedilis.Kind);
            Assert.Equal("Erlbon/Spoke-Aedilis", aedilis.Repository);
            Assert.Equal("programs:Spoke-Aedilis", aedilis.Folder);
            Assert.Equal("aedilis.exe", aedilis.Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Aedilis-0.1.0-win-x64.zip", aedilis.Asset));
            var struo = list[28];                                               // Spoke-Struo: its window, and the dispatcher that Start it registers
            Assert.Equal(PartKind.Spoke, struo.Kind);
            Assert.Equal("Erlbon/Spoke-Struo", struo.Repository);
            Assert.Equal("programs:Spoke-Struo", struo.Folder);
            Assert.Equal("Struo.exe", struo.Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Struo-0.1.0-win-x64.zip", struo.Asset));
            var compitum = list[29];                                            // Spoke-Compitum: Open asks for the folder to work in
            Assert.Equal(PartKind.Spoke, compitum.Kind);
            Assert.Equal("Erlbon/Spoke-Compitum", compitum.Repository);
            Assert.Equal("programs:Spoke-Compitum", compitum.Folder);
            Assert.Equal("Compitum.exe", compitum.Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Compitum-0.1.0-win-x64.zip", compitum.Asset));
            var perdifficile = list[30];                                        // Spoke-Perdifficile: the PDF program (4370A)
            Assert.Equal(PartKind.Spoke, perdifficile.Kind);
            Assert.Equal("Erlbon/Spoke-Perdifficile", perdifficile.Repository);
            Assert.Equal("programs:Spoke-Perdifficile", perdifficile.Folder);
            Assert.Equal("Perdifficile.exe", perdifficile.Check);
            Assert.True(ReleaseRules.NameFits("Spoke-Perdifficile-0.1.0.1-win-x64.zip", perdifficile.Asset));
            Assert.True(ReleaseRules.NameFits("Spoke-Perdifficile-0.1.0.1-win-x64-net10.zip", perdifficile.Shared));
            Assert.NotNull(TextsFile.Lookup("nb_NO", perdifficile.About));
            var imageMagick = list[31];                                         // 4354A: ImageMagick's own release, one of its many files
            Assert.True(ReleaseRules.NameFits("ImageMagick-7.1.2-39-portable-Q16-x64.7z", imageMagick.Asset));
            Assert.False(ReleaseRules.NameFits("ImageMagick-7.1.2-39-portable-Q16-HDRI-x64.7z", imageMagick.Asset));
            Assert.False(ReleaseRules.NameFits("ImageMagick-7.1.2-39-portable-Q16-arm64.7z", imageMagick.Asset));
            Assert.Equal("drive:ImageMagick", imageMagick.Folder);              // where Imaguncula looks for it
            Assert.Equal("imagemagick", list[33].Needs);
            Assert.Equal("ffmpeg", list.Single(p => p.Id == "garrio").Needs);   // 4402A
        }

        [Fact]
        public void Only_the_Spokes_that_start_without_options_have_an_Open_button()
        {
            // Quadrum needs a computer to connect to: started alone it only shows an error
            Assert.Equal(new[] { "generalmajor", "quaero", "sincere", "aedilis", "struo", "compitum", "perdifficile", "imaguncula", "tabula", "fruor" }, SpokeList.BuiltInList().Where(p => p.Opens).Select(p => p.Id).ToArray());
        }

        [Fact]
        public void Only_Compitum_asks_for_a_folder_first_and_the_question_has_Norwegian()
        {
            var part = Assert.Single(SpokeList.BuiltInList(), p => p.AsksFolder != null);
            Assert.Equal("compitum", part.Id);
            Assert.True(part.Opens);
            Assert.NotNull(TextsFile.Lookup("nb_NO", part.AsksFolder));
            Assert.NotNull(TextsFile.Lookup("nb_NO", part.About));
        }

        [Fact]
        public void A_part_that_opens_must_name_a_program()
        {
            static string Part(string check) =>
                "{\"id\":\"a\",\"name\":\"A\",\"kind\":\"spoke\",\"repository\":\"Erlbon/Spoke-A\",\"asset\":\"*.zip\",\"folder\":\"programs:Spoke-A\",\"check\":\"" + check + "\",\"opens\":true}";
            Assert.True(Assert.Single(SpokeList.Parse(List(Part("a.exe")))).Opens);
            Assert.Empty(SpokeList.Parse(List(Part("a.json"))));
        }

        [Fact]
        public void A_newer_format_or_an_unreadable_list_is_not_used()
        {
            Assert.Null(SpokeList.Parse("{\"format\":2,\"parts\":[]}"));
            Assert.Null(SpokeList.Parse("{\"parts\":[]}"));
            Assert.Null(SpokeList.Parse("garbage"));
            Assert.Null(SpokeList.Parse(""));
        }

        [Fact]
        public void Lines_that_break_a_rule_are_left_out()
        {
            var list = SpokeList.Parse(List(string.Join(",",
                Wallpapers,
                Wallpapers,                                                                     // the same id twice
                "{\"id\":\"Bad Id\",\"name\":\"x\",\"kind\":\"spoke\",\"repository\":\"Erlbon/Spoke-B\",\"asset\":\"*.zip\",\"folder\":\"programs:Spoke-B\",\"check\":\"a.exe\"}",
                "{\"id\":\"nokind\",\"name\":\"x\"}",
                "{\"id\":\"far\",\"name\":\"x\",\"kind\":\"spoke\",\"repository\":\"Erlbon/Spoke-Far\",\"asset\":\"*.zip\",\"folder\":\"roda:..\\\\..\\\\Windows\",\"check\":\"a.exe\"}",
                "{\"id\":\"path\",\"name\":\"x\",\"kind\":\"spoke\",\"repository\":\"Erlbon/Spoke-P\",\"asset\":\"*.zip\",\"folder\":\"C:\\\\Windows\",\"check\":\"a.exe\"}",
                "{\"id\":\"exe\",\"name\":\"x\",\"kind\":\"spoke\",\"repository\":\"Erlbon/Spoke-E\",\"asset\":\"*.exe\",\"folder\":\"programs:Spoke-E\",\"check\":\"a.exe\"}",
                "{\"id\":\"norepo\",\"name\":\"x\",\"kind\":\"program\",\"asset\":\"*.zip\",\"folder\":\"drive:X\",\"check\":\"a.exe\"}",
                "{\"id\":\"data\",\"name\":\"x\",\"kind\":\"spoke\",\"repository\":\"Erlbon/Spoke-D\",\"asset\":\"*.zip\",\"folder\":\"programs:Spoke-D\",\"check\":\"a.exe\",\"data\":\"data:Roda\"}",
                "{\"id\":\"vigil\",\"name\":\"Spoke-Vigil\",\"kind\":\"spoke\",\"repository\":\"Erlbon/Spoke-Vigil\",\"asset\":\"*win64*.zip\",\"folder\":\"programs:Spoke-Vigil\",\"check\":\"vigil.exe\",\"data\":\"data:Spoke-Vigil\",\"minRoda\":\"0.4.770\"}")));
            Assert.Equal(new[] { "wallpapers", "vigil" }, list.Select(p => p.Id).ToArray());
            Assert.Equal(new Version(0, 4, 770), list[1].MinRoda);
        }

        [Theory]
        [InlineData("roda:Wallpapers", false, true)]
        [InlineData("drive:QEMU", false, true)]
        [InlineData("programs:Spoke-Vigil", false, true)]
        [InlineData("programs:Roda", false, false)]          // only a Spoke's own folder in Programs
        [InlineData("data:Spoke-Vigil", true, true)]
        [InlineData("data:Roda", true, false)]               // the tick can never reach Roda's own settings
        [InlineData("data:Spoke-", true, false)]
        [InlineData("roda:Spoke-Vigil", true, false)]
        [InlineData("roda:..", false, false)]
        [InlineData("roda:a\\b", false, false)]
        [InlineData("roda:", false, false)]
        [InlineData("windows:System32", false, false)]
        [InlineData("Wallpapers", false, false)]
        public void Folder_tokens_name_one_folder_in_a_known_place(string token, bool data, bool ok) =>
            Assert.Equal(ok, SpokeList.FolderTokenOk(token, data));

        [Fact]
        public void Folder_tokens_resolve_under_their_roots()
        {
            var places = new PartPlaces { RodaFolder = @"C:\P\Roda", DriveRoot = @"D:\Roda", SpokesFolder = @"D:\Roda\Spokes", ProgramsFolder = @"C:\L\Programs", DataRoot = @"C:\L" };
            Assert.Equal(@"C:\P\Roda\Wallpapers", SpokeList.ResolveFolder("roda:Wallpapers", places));
            Assert.Equal(@"D:\Roda\QEMU", SpokeList.ResolveFolder("drive:QEMU", places));
            // 2771B: a Spoke goes in the Roda folder's Spokes\<Name>; the old place is only looked in
            Assert.Equal(@"D:\Roda\Spokes\Vigil", SpokeList.ResolveFolder("programs:Spoke-Vigil", places));
            Assert.Equal(@"C:\L\Programs\Spoke-Vigil", SpokeList.OldSpokeFolder("programs:Spoke-Vigil", places));
            Assert.Null(SpokeList.OldSpokeFolder("drive:QEMU", places));
            Assert.Equal(@"C:\L\Spoke-Vigil", SpokeList.ResolveFolder("data:Spoke-Vigil", places, data: true));
            Assert.Null(SpokeList.ResolveFolder("data:Spoke-Vigil", places));                 // data only where data is asked for
            Assert.Null(SpokeList.ResolveFolder("roda:..", places));
        }

        [Fact]
        public void Spoke_Ego_says_where_the_vault_stays_and_names_no_folder_that_Remove_may_take()
        {
            PartEntry ego = SpokeList.BuiltInList().Single(p => p.Id == "ego");
            Assert.Equal(Roda.Common.Ego.EgoCallerManifest.DefaultDataDirectory, ego.DataStays);
            Assert.Null(ego.Data);
        }

        [Fact]
        public void Remove_names_the_folder_a_Spoke_has_its_data_in_now()
        {
            string root = Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString("N"));
            string before = Path.Combine(root, "windows"), home = Path.Combine(root, "Home", Environment.UserName, "Tabula");
            var tabula = new PartEntry { Name = "Spoke-Tabula", DataStays = before };
            string was = Roda.Places.RodaFolder.RootOverride;
            Roda.Places.RodaFolder.RootOverride = root;
            try
            {
                Assert.Equal(before, tabula.DataPlace);
                Directory.CreateDirectory(home);
                Assert.Equal(home, tabula.DataPlace);
                Directory.CreateDirectory(before);   // a Spoke from before the move
                Assert.Equal(before, tabula.DataPlace);
            }
            finally
            {
                Roda.Places.RodaFolder.RootOverride = was;
                Directory.Delete(root, true);
            }
        }

        [Fact]
        public void Garrio_says_where_the_saved_chats_stay_and_names_no_folder_that_Remove_may_take()
        {
            PartEntry garrio = SpokeList.BuiltInList().Single(p => p.Id == "garrio");
            Assert.Equal(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "purple"), garrio.DataStays);
            Assert.Null(garrio.Data);
        }

        [Fact]
        public void FitsRoda_follows_the_list_2623B()
        {
            var e = new PartEntry { Id = "x", Name = "x", Kind = PartKind.Spoke, MinRoda = new Version(0, 4, 770), MaxRoda = new Version(0, 9, 0) };
            Assert.False(SpokeList.FitsRoda(e, new Version(0, 4, 761)));
            Assert.True(SpokeList.FitsRoda(e, new Version(0, 4, 770)));
            Assert.False(SpokeList.FitsRoda(e, new Version(0, 9, 1)));
            Assert.True(SpokeList.FitsRoda(new PartEntry { Id = "y", Name = "y" }, new Version(0, 1, 0)));
        }

        [Fact]
        public void FitsRelease_reads_part_json_2626A()
        {
            var roda = new Version(0, 4, 770);
            Assert.Equal((true, false), SpokeList.FitsRelease(null, roda));
            Assert.Equal((true, false), SpokeList.FitsRelease("{\"channels\":[1,2]}", roda));
            Assert.Equal((false, true), SpokeList.FitsRelease("{\"channels\":[2]}", roda));     // a newer Roda speaks 2
            Assert.Equal((false, false), SpokeList.FitsRelease("{\"channels\":[0]}", roda));    // this Roda has outgrown it
            Assert.Equal((false, true), SpokeList.FitsRelease("{\"minRoda\":\"0.4.800\"}", roda));
            Assert.Equal((true, false), SpokeList.FitsRelease("{\"minRoda\":\"0.4.700\",\"channels\":[1]}", roda));
            Assert.Equal((true, false), SpokeList.FitsRelease("not json", roda));
        }
    }

    public class PartRulesTests
    {
        private static readonly Version Roda = new Version(0, 4, 770);
        private static readonly PartEntry Qemu = SpokeList.BuiltInList().First(p => p.Id == "qemu");
        private static readonly PartEntry Capio = SpokeList.BuiltInList().First(p => p.Id == "capio");

        private static PartLookup Found(string tag, long size = 52428800, bool fits = true, bool newerFits = false)
        {
            var file = new ReleaseFile { Name = "qemu-roda-win64.zip", Size = size, Url = "https://x/q" };
            var release = new GitHubRelease { Repository = "Erlbon/qemu", Tag = tag, Version = ReleaseRules.VersionFromAnyTag(tag), Assets = new[] { file } };
            return new PartLookup { Release = release, File = file, Fits = fits, NewerRodaFits = newerFits };
        }

        private static PartState State(InstalledPart record, bool there, PartLookup lookup, bool readOnly = false) =>
            PartRules.StateOf(Qemu, record, there, lookup, Roda, readOnly);

        [Fact]
        public void Not_there_before_a_check_can_still_be_added()
        {
            var s = State(null, false, null);
            Assert.Equal(PartStatus.NotInstalled, s.Status);
            Assert.True(s.CanAdd);
            Assert.Equal(0, s.Size);
        }

        [Fact]
        public void Not_there_after_a_check_shows_the_size()
        {
            var s = State(null, false, Found("v9.2.0"));
            Assert.Equal(PartStatus.NotInstalled, s.Status);
            Assert.Equal(52428800, s.Size);
            Assert.Equal(new Version(9, 2, 0), s.Available);
            Assert.True(s.CanAdd);
        }

        [Fact]
        public void No_release_is_not_released_yet_2623B()
        {
            Assert.Equal(PartStatus.NotReleased, State(null, false, new PartLookup { NoRelease = true }).Status);
            var noFile = new PartLookup { Release = new GitHubRelease { Tag = "v1", Assets = Array.Empty<ReleaseFile>() } };
            Assert.Equal(PartStatus.NotReleased, State(null, false, noFile).Status);
            Assert.False(State(null, false, noFile).CanAdd);
        }

        [Fact]
        public void A_failed_look_up_keeps_Add()
        {
            var s = State(null, false, new PartLookup { Error = "could not reach GitHub" });
            Assert.Equal(PartStatus.NotInstalled, s.Status);
            Assert.Equal("could not reach GitHub", s.LookupError);
            Assert.True(s.CanAdd);
        }

        [Fact]
        public void A_release_that_needs_a_newer_Roda_is_not_offered_2626A()
        {
            Assert.Equal(PartStatus.NeedsNewerRoda, State(null, false, Found("v9.2.0", fits: false, newerFits: true)).Status);
            Assert.Equal(PartStatus.NotForThisRoda, State(null, false, Found("v9.2.0", fits: false, newerFits: false)).Status);
            Assert.False(State(null, false, Found("v9.2.0", fits: false, newerFits: true)).CanAdd);
        }

        [Fact]
        public void Installed_with_a_newer_release_is_an_update_2624A()
        {
            var record = new InstalledPart { Version = "9.1.0", Tag = "v9.1.0" };
            var s = State(record, true, Found("v9.2.0"));
            Assert.Equal(PartStatus.UpdateReady, s.Status);
            Assert.Equal(new Version(9, 1, 0), s.Installed);
            Assert.True(s.CanUpdate && s.CanRemove);
            Assert.Equal(PartStatus.Installed, State(record, true, Found("v9.1.0")).Status);
            Assert.Equal(PartStatus.Installed, State(record, true, null).Status);
        }

        // Spoke-Quadrum 0.1.2 -> 0.1.2.1 was never offered: the fourth number was dropped
        [Theory]
        [InlineData("0.1.2", "v0.1.2", "v0.1.2.1", "0.1.2", "0.1.2.1", true)]
        [InlineData("0.1.2", "v0.1.2.1", "v0.1.2.1", "0.1.2.1", "0.1.2.1", false)]   // recorded by a Roda that dropped it
        [InlineData("0.1.2.1", "v0.1.2.1", "v0.1.3", "0.1.2.1", "0.1.3", true)]
        [InlineData("0.1.0.2", "v0.1.0.2", "v0.1.0.1", "0.1.0.2", "0.1.0.1", false)]
        public void A_parts_fourth_number_is_a_release_of_its_own(string version, string tag, string latest, string shown, string newest, bool update)
        {
            var s = State(new InstalledPart { Version = version, Tag = tag }, true, Found(latest));
            Assert.Equal(update, s.CanUpdate);
            Assert.Equal((shown, newest), (s.InstalledName, s.AvailableName));
        }

        [Theory]
        [InlineData("v148", "v149", true)]
        [InlineData("v148", "v148", false)]
        [InlineData("v11.1.93-roda1", "v11.1.93-roda2", true)]
        [InlineData("v2026-12-17-01", "v2026-12-17-02", true)]
        [InlineData("v9.2.0", "v9.1.0-late", false)]      // an older version is never offered
        public void A_release_with_the_same_or_no_version_is_told_by_its_tag(string installed, string latest, bool update)
        {
            var record = new InstalledPart { Version = ReleaseRules.VersionFromAnyTag(installed)?.ToString(), Tag = installed };
            var s = State(record, true, Found(latest));
            Assert.Equal(update, s.CanUpdate);
            if (update) Assert.Equal((installed, latest), (s.InstalledName, s.AvailableName));
        }

        [Fact]
        public void A_failed_look_keeps_what_an_earlier_one_found()
        {
            var record = new InstalledPart { Version = "9.1.0", Tag = "v9.1.0" };
            var s = State(record, true, PartRules.AfterLook(Found("v9.2.0"), new PartLookup { Error = "limit" }));
            Assert.True(s.CanUpdate);
            Assert.Null(s.LookupError);
            Assert.Equal("9.2.0", State(null, false, PartRules.AfterLook(Found("v9.2.0"), new PartLookup { Error = "limit" })).AvailableName);
            Assert.Equal("limit", State(record, true, PartRules.AfterLook(null, new PartLookup { Error = "limit" })).LookupError);
        }

        [Fact]
        public void An_update_that_needs_a_newer_Roda_is_held_back_2626A()
        {
            var s = State(new InstalledPart { Version = "9.1.0" }, true, Found("v9.2.0", fits: false, newerFits: true));
            Assert.Equal(PartStatus.Installed, s.Status);
            Assert.True(s.NewerNeedsRoda);
            Assert.False(s.CanUpdate);
        }

        [Fact]
        public void A_part_that_came_another_way_keeps_what_it_has_2672C()
        {
            // the setup's wallpapers, or a QEMU fetched before the manager: there, but no version on record
            var s = State(null, true, Found("v9.2.0"));
            Assert.Equal(PartStatus.Installed, s.Status);
            Assert.Null(s.Installed);
            Assert.False(s.CanUpdate);
            Assert.True(s.CanRemove);
        }

        [Fact]
        public void A_record_without_files_counts_as_not_there()
        {
            Assert.Equal(PartStatus.NotInstalled, State(new InstalledPart { Version = "9.1.0" }, false, null).Status);
        }

        [Fact]
        public void RodaPE_only_shows_what_is_there_2629A()
        {
            var there = State(new InstalledPart { Version = "9.1.0" }, true, Found("v9.2.0"), readOnly: true);
            Assert.Equal(PartStatus.Installed, there.Status);
            Assert.False(there.CanUpdate || there.CanRemove);
            Assert.False(State(null, false, null, readOnly: true).CanAdd);
        }

        [Fact]
        public void The_list_limits_come_first()
        {
            var old = new PartEntry { Id = "v", Name = "v", Kind = PartKind.Spoke, Repository = "Erlbon/Spoke-V", Asset = "*.zip", Folder = "programs:Spoke-V", Check = "v.exe", MinRoda = new Version(0, 5, 0) };
            Assert.Equal(PartStatus.NeedsNewerRoda, PartRules.StateOf(old, null, false, null, Roda, false).Status);
            var gone = new PartEntry { Id = "g", Name = "g", Kind = PartKind.Spoke, Repository = "Erlbon/Spoke-G", Asset = "*.zip", Folder = "programs:Spoke-G", Check = "g.exe", MaxRoda = new Version(0, 4, 0) };
            Assert.Equal(PartStatus.NotForThisRoda, PartRules.StateOf(gone, null, false, null, Roda, false).Status);
        }

        [Fact]
        public void UpdatesReady_lists_only_ready_parts()
        {
            var rows = new List<(PartEntry, PartState)>
            {
                (Capio, PartRules.StateOf(Capio, null, false, null, Roda, false)),
                (Qemu, State(new InstalledPart { Version = "9.1.0" }, true, Found("v9.2.0"))),
            };
            Assert.Equal(new[] { "qemu" }, PartRules.UpdatesReady(rows).ToArray());
        }
    }

    [Collection("Language shown")]   // the message on a file in use
    public sealed class PartFilesTests : IDisposable
    {
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "roda-spoke-tests-" + Guid.NewGuid().ToString("N"));

        public PartFilesTests() => Directory.CreateDirectory(_dir);

        public void Dispose()
        {
            try { Directory.Delete(_dir, true); } catch (IOException) { }
        }

        private string Zip(string name, params (string path, string text)[] entries)
        {
            string zip = Path.Combine(_dir, name);
            using var archive = ZipFile.Open(zip, ZipArchiveMode.Create);
            foreach (var (path, text) in entries)
            {
                using var w = new StreamWriter(archive.CreateEntry(path).Open());
                w.Write(text);
            }
            return zip;
        }

        [Fact]
        public void UnpackInto_replaces_the_folder_contents()
        {
            string target = Path.Combine(_dir, "Wallpapers");
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "old.jpg"), "old");
            PartFiles.UnpackInto(Zip("w.zip", ("wallpapers.json", "{}"), ("Roda_desktop_dark.jpg", "jpg")), target, "wallpapers.json");
            Assert.True(File.Exists(Path.Combine(target, "wallpapers.json")));
            Assert.True(File.Exists(Path.Combine(target, "Roda_desktop_dark.jpg")));
            Assert.False(File.Exists(Path.Combine(target, "old.jpg")));
            Assert.Empty(Directory.GetDirectories(target));
            Assert.True(PartFiles.IsThere(target, "wallpapers.json"));
        }

        private string DotNetZip(string version) => Zip($"net-{version}.zip", ("dotnet.exe", version), ($"host/fxr/{version}/hostfxr.dll", "fxr"),
            ($"shared/Microsoft.NETCore.App/{version}/coreclr.dll", "clr"), ($"shared/Microsoft.NETCore.App/{version}/System.dll", "sys"));

        [Fact]
        public void A_newer_shared_NET_goes_beside_one_that_a_Spoke_runs_on_and_replaces_it_when_nothing_does()
        {
            string target = Path.Combine(_dir, "DotNet"), apps = Path.Combine(target, "shared", "Microsoft.NETCore.App");
            PartFiles.UnpackDotNet(new[] { DotNetZip("10.0.16"), Zip("desk.zip", ("LICENSE.txt", "MIT"), ("shared/Microsoft.WindowsDesktop.App/10.0.16/wpf.dll", "wpf")) }, target, "dotnet.exe");
            Assert.True(File.Exists(Path.Combine(target, "shared", "Microsoft.WindowsDesktop.App", "10.0.16", "wpf.dll")));

            // a real library, loaded as a running Spoke has it: Windows would let its folder be renamed
            string runsOn = Path.Combine(apps, "10.0.16", "coreclr.dll");
            File.Copy(Path.Combine(Environment.SystemDirectory, "version.dll"), runsOn, overwrite: true);
            IntPtr loaded = System.Runtime.InteropServices.NativeLibrary.Load(runsOn);
            try { PartFiles.UnpackDotNet(new[] { DotNetZip("10.0.17") }, target, "dotnet.exe"); }
            finally { System.Runtime.InteropServices.NativeLibrary.Free(loaded); }
            Assert.Equal(new[] { "10.0.16", "10.0.17" }, Directory.GetDirectories(apps).Select(Path.GetFileName).Order());
            Assert.Equal(2, Directory.GetFiles(Path.Combine(apps, "10.0.16")).Length);   // whole: the Spoke still loads from it

            PartFiles.UnpackDotNet(new[] { DotNetZip("10.0.18") }, target, "dotnet.exe");
            Assert.Equal(new[] { "10.0.18" }, Directory.GetDirectories(apps).Select(Path.GetFileName));
        }

        [Fact]
        public void The_shared_NET_put_back_after_a_broken_off_removal_is_whole()
        {
            string target = Path.Combine(_dir, "DotNet"), system = Path.Combine(target, "shared", "Microsoft.NETCore.App", "10.0.16", "System.dll");
            string zip = DotNetZip("10.0.16");
            PartFiles.UnpackDotNet(new[] { zip }, target, "dotnet.exe");
            File.Delete(Path.Combine(target, "dotnet.exe"));
            File.Delete(system);
            PartFiles.UnpackDotNet(new[] { zip }, target, "dotnet.exe");
            Assert.True(File.Exists(system));
            Assert.True(PartFiles.IsThere(target, "dotnet.exe"));
        }

        [Fact]
        public void UnpackInto_waits_for_a_file_another_program_is_still_reading()
        {
            string target = Path.Combine(_dir, "Puzzles"), fonts = Path.Combine(target, "fonts");
            Directory.CreateDirectory(fonts);
            File.WriteAllText(Path.Combine(fonts, "old.ttf"), "old");
            var reader = File.OpenRead(Path.Combine(fonts, "old.ttf"));
            var done = System.Threading.Tasks.Task.Delay(700).ContinueWith(_ => reader.Dispose());
            PartFiles.UnpackInto(Zip("p.zip", ("games.json", "[]")), target, "games.json");
            done.Wait();
            Assert.True(File.Exists(Path.Combine(target, "games.json")));
            Assert.False(Directory.Exists(fonts));
        }

        [Fact]
        public void UnpackInto_lifts_one_top_folder()
        {
            string target = Path.Combine(_dir, "QEMU");
            PartFiles.UnpackInto(Zip("q.zip", ("qemu-roda/qemu-system-x86_64.exe", "exe"), ("qemu-roda/share/edk2.fd", "fd")), target, "qemu-system-x86_64.exe");
            Assert.True(File.Exists(Path.Combine(target, "qemu-system-x86_64.exe")));
            Assert.True(File.Exists(Path.Combine(target, "share", "edk2.fd")));

            string ffmpeg = Path.Combine(_dir, "ffmpeg");                       // 4402A: BtbN's zip, the check in a folder in it
            PartFiles.UnpackInto(Zip("f.zip", ("ffmpeg-n9.1-win64/bin/ffmpeg.exe", "exe"), ("ffmpeg-n9.1-win64/LICENSE.txt", "LGPL")), ffmpeg, @"bin\ffmpeg.exe");
            Assert.True(PartFiles.IsThere(ffmpeg, @"bin\ffmpeg.exe"));
            Assert.True(File.Exists(Path.Combine(ffmpeg, "LICENSE.txt")));
        }

        [Fact]
        public void UnpackInto_says_which_file_is_in_use_and_leaves_the_old_files_when_a_program_runs_from_the_folder()
        {
            string target = Path.Combine(_dir, "Engine");
            Directory.CreateDirectory(target);
            string exe = Path.Combine(target, "engine.exe");
            File.WriteAllText(exe, "the old one");
            using (new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read))   // a running program is held as this is
            {
                var e = Assert.Throws<IOException>(() => PartFiles.UnpackInto(Zip("e.zip", ("engine.exe", "new")), target, "engine.exe"));
                Assert.Contains("engine.exe is in use", e.Message);
            }
            Assert.Equal("the old one", File.ReadAllText(exe));
        }

        [Fact]
        public void UnpackInto_leaves_the_folder_alone_when_the_package_lacks_the_check_file()
        {
            string target = Path.Combine(_dir, "QEMU");
            Directory.CreateDirectory(target);
            File.WriteAllText(Path.Combine(target, "qemu-system-x86_64.exe"), "the old one");
            Assert.Throws<InvalidDataException>(() => PartFiles.UnpackInto(Zip("bad.zip", ("readme.txt", "x")), target, "qemu-system-x86_64.exe"));
            Assert.Equal("the old one", File.ReadAllText(Path.Combine(target, "qemu-system-x86_64.exe")));
            Assert.Single(Directory.GetFileSystemEntries(target));
        }

        private string SevenZip(string name, string from, params string[] what)
        {
            string file = Path.Combine(_dir, name);
            using var tar = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(Path.Combine(Environment.SystemDirectory, "tar.exe"),
                new[] { "-P", "--format", "7zip", "-cf", file }.Concat(what)) { WorkingDirectory = from, CreateNoWindow = true });
            tar.WaitForExit();
            Assert.Equal(0, tar.ExitCode);
            return file;
        }

        [Fact]
        public void UnpackInto_reads_a_7z_and_keeps_the_old_files_when_it_is_damaged_or_reaches_outside_the_folder()
        {
            string from = Path.Combine(_dir, "from"), target = Path.Combine(_dir, "Bjørn 日本", "ImageMagick"), exe = Path.Combine(target, "magick.exe");
            Directory.CreateDirectory(Path.Combine(from, "x"));
            File.WriteAllText(Path.Combine(from, "magick.exe"), "the program");
            File.WriteAllText(Path.Combine(from, "outside.txt"), "x");
            string good = SevenZip("good.7z", from, "magick.exe"), evil = SevenZip("evil.7z", Path.Combine(from, "x"), "../magick.exe", "../outside.txt");
            PartFiles.UnpackInto(good, target, "magick.exe");
            Assert.Equal("the program", File.ReadAllText(exe));

            File.WriteAllBytes(Path.Combine(_dir, "bad.7z"), File.ReadAllBytes(good)[..^20]);
            Assert.Throws<InvalidDataException>(() => PartFiles.UnpackInto(Path.Combine(_dir, "bad.7z"), target, "magick.exe"));
            Assert.Throws<InvalidDataException>(() => PartFiles.UnpackInto(evil, target, "magick.exe"));
            Assert.Equal(new[] { exe }, Directory.GetFileSystemEntries(target));
            Assert.Empty(Directory.GetFiles(_dir, "outside.txt", SearchOption.AllDirectories).Where(f => !f.StartsWith(from)));
        }

        [Fact]
        public void UnpackInto_refuses_entries_outside_the_folder()
        {
            string target = Path.Combine(_dir, "Spoke-X");
            Assert.ThrowsAny<IOException>(() => PartFiles.UnpackInto(Zip("evil.zip", ("../outside.txt", "x"), ("x.exe", "x")), target, "x.exe"));
            Assert.False(File.Exists(Path.Combine(_dir, "outside.txt")));
        }

        [Fact]
        public void Remove_keeps_settings_and_data_unless_ticked_2630A()
        {
            string folder = Path.Combine(_dir, "Spoke-V"), data = Path.Combine(_dir, "data", "Spoke-V");
            Directory.CreateDirectory(folder);
            Directory.CreateDirectory(data);
            PartFiles.Remove(folder, data, alsoData: false);
            Assert.False(Directory.Exists(folder));
            Assert.True(Directory.Exists(data));
            Directory.CreateDirectory(folder);
            PartFiles.Remove(folder, data, alsoData: true);
            Assert.False(Directory.Exists(data));
        }

        [Fact]
        public void Remove_waits_for_a_program_that_has_just_ended()
        {
            string folder = Path.Combine(_dir, "Spoke-V");
            Directory.CreateDirectory(folder);
            var held = File.Create(Path.Combine(folder, "v.exe"));
            var ended = System.Threading.Tasks.Task.Run(() => { System.Threading.Thread.Sleep(300); held.Dispose(); });
            PartFiles.Remove(folder, null, alsoData: false);
            Assert.False(Directory.Exists(folder));
            ended.Wait();
        }

        [Fact]
        public void Remove_deletes_nothing_while_the_program_runs()
        {
            string folder = Path.Combine(_dir, "Spoke-V"), exe = Path.Combine(folder, "v.exe"), rules = Path.Combine(folder, "Rules", "a.xml");
            Directory.CreateDirectory(Path.GetDirectoryName(rules));
            File.WriteAllText(rules, "x");
            File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), exe);
            using var running = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "-n 60 127.0.0.1") { CreateNoWindow = true });
            try
            {
                Assert.StartsWith("Spoke-V ", Assert.Throws<IOException>(() => PartFiles.Remove(folder, null, alsoData: false)).Message);
                Assert.True(File.Exists(rules));
            }
            finally
            {
                running.Kill();
                running.WaitForExit();
            }
            PartFiles.Remove(folder, null, alsoData: false);
            Assert.False(Directory.Exists(folder));
        }

        [Fact]
        public void A_program_left_open_can_be_updated_twice()
        {
            string folder = Path.Combine(_dir, "Spoke-W"), exe = Path.Combine(folder, "w.exe");
            Directory.CreateDirectory(folder);
            File.Copy(Path.Combine(Environment.SystemDirectory, "PING.EXE"), exe);
            using (var running = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe, "-n 60 127.0.0.1") { CreateNoWindow = true }))
            using (new FileStream(exe, FileMode.Open, FileAccess.Read, FileShare.Read | FileShare.Delete))   // as .NET keeps an app's files open
            {
                try
                {
                    PartFiles.UnpackInto(Zip("w1.zip", ("w.exe", "one")), folder, "w.exe");
                    PartFiles.UnpackInto(Zip("w2.zip", ("w.exe", "two")), folder, "w.exe");
                    Assert.Equal("two", File.ReadAllText(exe));
                }
                finally
                {
                    running.Kill();
                    running.WaitForExit();
                }
            }
            PartFiles.UnpackInto(Zip("w3.zip", ("w.exe", "three")), folder, "w.exe");
            Assert.Equal(exe, Assert.Single(Directory.GetFileSystemEntries(folder)));   // the leftovers go once the program is closed
        }

        [Fact]
        public void The_record_keeps_what_was_put_where()
        {
            string path = Path.Combine(_dir, "Roda", "parts-installed.json");
            var records = new PartRecords(path);
            Assert.Null(records.Get("qemu"));
            records.Set("qemu", new InstalledPart { Version = "9.2.0", Tag = "v9.2.0", File = "qemu-roda-win64.zip", When = new DateTime(2026, 12, 10) });
            var again = new PartRecords(path);
            Assert.Equal("9.2.0", again.Get("qemu").Version);
            again.Set("qemu", null);
            Assert.Null(new PartRecords(path).Get("qemu"));
        }

        [Fact]
        public void An_unreadable_record_counts_as_empty()
        {
            string path = Path.Combine(_dir, "parts-installed.json");
            File.WriteAllText(path, "not json");
            Assert.Null(new PartRecords(path).Get("qemu"));
        }

        [Fact]
        public void A_bad_record_is_kept_aside_and_a_locked_one_is_never_written_over()
        {
            string bad = Path.Combine(_dir, "bad", "parts-installed.json");
            Directory.CreateDirectory(Path.GetDirectoryName(bad));
            File.WriteAllText(bad, "not json");
            new PartRecords(bad).Set("qemu", new InstalledPart { Version = "1" });
            Assert.Equal("not json", File.ReadAllText(bad + ".bad"));
            Assert.Equal("1", new PartRecords(bad).Get("qemu").Version);

            string locked = Path.Combine(_dir, "locked", "parts-installed.json");
            Directory.CreateDirectory(Path.GetDirectoryName(locked));
            new PartRecords(locked).Set("a", new InstalledPart { Version = "1" });
            var records = new PartRecords(locked);
            using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
                Assert.Throws<IOException>(() => records.Set("b", new InstalledPart { Version = "2" }));
            records.Set("b", new InstalledPart { Version = "2" });   // the lock is gone: read again, then saved with "a" still in it
            Assert.Equal("1", new PartRecords(locked).Get("a").Version);
            Assert.Equal("2", new PartRecords(locked).Get("b").Version);
        }
    }
}
