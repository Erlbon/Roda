// Roda addition (11 Dec 2026): "Go back to the previous version" picks the right release (UpdateRules.GoBackTo).
using System;
using System.Collections.Generic;
using Roda.Common.Updates;
using Xunit;

namespace Roda.Settings.Tests
{
    public class GoBackTests
    {
        private static GitHubRelease Release(string version, bool setup = true, bool sums = true, bool pre = false, bool draft = false)
        {
            var files = new List<ReleaseFile>();
            if (setup) files.Add(new ReleaseFile { Name = $"RodaSetup-{version}-x64.exe", Size = 1000, Url = "https://x/s" });
            if (sums) files.Add(new ReleaseFile { Name = "SHA256SUMS.txt", Size = 100, Url = "https://x/h" });
            return new GitHubRelease { Repository = "Erlbon/Roda", Tag = "roda-" + version, Prerelease = pre, Draft = draft, Assets = files };
        }

        private static readonly Version Running = new(0, 4, 710);

        [Fact]
        public void TheNewestOlderRelease_WhenNothingWasRecorded()
        {
            var list = new[] { Release("0.4.720"), Release("0.4.710"), Release("0.4.705"), Release("0.4.700") };
            Assert.Equal(new Version(0, 4, 705), UpdateRules.GoBackTo(list, Running, null).Version);
        }

        [Fact]
        public void TheVersionUpdatedFrom_WhenItIsStillARelease()
        {
            var list = new[] { Release("0.4.710"), Release("0.4.705"), Release("0.4.700") };
            Assert.Equal(new Version(0, 4, 700), UpdateRules.GoBackTo(list, Running, new Version(0, 4, 700)).Version);
        }

        [Fact]
        public void ARecordedVersionThatIsNotOlder_OrGone_FallsBackToTheNewestOlder()
        {
            var list = new[] { Release("0.4.720"), Release("0.4.705") };
            Assert.Equal(new Version(0, 4, 705), UpdateRules.GoBackTo(list, Running, new Version(0, 4, 720)).Version);
            Assert.Equal(new Version(0, 4, 705), UpdateRules.GoBackTo(list, Running, new Version(0, 4, 690)).Version);
        }

        [Fact]
        public void NeverAPreReleaseADraft_OrOneWithoutSetupOrSums()
        {
            var list = new[] { Release("0.4.709", pre: true), Release("0.4.708", draft: true), Release("0.4.707", setup: false),
                Release("0.4.706", sums: false), Release("0.4.700") };
            Assert.Equal(new Version(0, 4, 700), UpdateRules.GoBackTo(list, Running, null).Version);
        }

        [Fact]
        public void NothingOlder_GivesNull()
        {
            Assert.Null(UpdateRules.GoBackTo(new[] { Release("0.4.710"), Release("0.4.720") }, Running, null));
            Assert.Null(UpdateRules.GoBackTo(Array.Empty<GitHubRelease>(), Running, null));
            Assert.Null(UpdateRules.GoBackTo(null, Running, null));
        }

        [Fact]
        public void ParseList_ReadsGitHubsListOfReleases()
        {
            const string json = @"[
  { ""tag_name"": ""roda-0.4.710"", ""draft"": false, ""prerelease"": false, ""published_at"": ""2026-12-11T10:00:00Z"",
    ""assets"": [ { ""name"": ""RodaSetup-0.4.710-x64.exe"", ""size"": 5, ""browser_download_url"": ""https://x/a"" } ] },
  { ""no_tag"": true },
  { ""tag_name"": ""rodape-0.4.709"", ""prerelease"": true, ""assets"": [] }
]";
            var list = ReleaseRules.ParseList(json, "Erlbon/Roda");
            Assert.Equal(2, list.Count);
            Assert.Equal("roda-0.4.710", list[0].Tag);
            Assert.Single(list[0].Assets);
            Assert.True(list[1].Prerelease);
            Assert.Empty(ReleaseRules.ParseList("{}", "Erlbon/Roda"));
            Assert.Empty(ReleaseRules.ParseList("not json", "Erlbon/Roda"));
        }
    }
}
