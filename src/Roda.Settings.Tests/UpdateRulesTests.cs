// Roda addition (7 Dec 2026, 2315C-2320A): the update buttons' rules.
using System;
using Roda.Common.Updates;
using Xunit;

namespace Roda.Settings.Tests
{
    public class UpdateRulesTests
    {
        private const string SetupHash = "9814b0bddfee431d9d75f4c3f0c7caf00e49ea524e070c166a484a014f66fbff";
        private const string ZipHash = "ee87815224bc793529fa07bb0e1be31f12fd3301957bafb011bd39fcee3600d3";

        // Shaped like GitHub's answer for roda-0.4.605 (trimmed)
        private static string Latest(string tag = "roda-0.4.605", bool pre = false, bool draft = false, bool withSums = true) => $@"{{
  ""tag_name"": ""{tag}"", ""draft"": {(draft ? "true" : "false")}, ""prerelease"": {(pre ? "true" : "false")},
  ""html_url"": ""https://github.com/Erlbon/Roda/releases/tag/{tag}"",
  ""published_at"": ""2026-12-07T18:03:00Z"",
  ""assets"": [
    {{ ""name"": ""roda-0.4.605-x64.zip"", ""size"": 79913826, ""digest"": ""sha256:{ZipHash}"",
       ""browser_download_url"": ""https://github.com/Erlbon/Roda/releases/download/{tag}/roda-0.4.605-x64.zip"" }},
    {{ ""name"": ""RodaSetup-0.4.605-x64.exe"", ""size"": 79498795, ""digest"": ""sha256:{SetupHash.ToUpperInvariant()}"",
       ""browser_download_url"": ""https://github.com/Erlbon/Roda/releases/download/{tag}/RodaSetup-0.4.605-x64.exe"" }}
    {(withSums ? $@", {{ ""name"": ""SHA256SUMS.txt"", ""size"": 160, ""digest"": null,
       ""browser_download_url"": ""https://github.com/Erlbon/Roda/releases/download/{tag}/SHA256SUMS.txt"" }}" : "")}
  ]
}}";

        [Theory]
        [InlineData("roda-0.4.605", "0.4.605")]
        [InlineData("Roda-1.2.3", "1.2.3")]
        public void VersionFromTag_reads_roda_tags(string tag, string expected) =>
            Assert.Equal(Version.Parse(expected), UpdateRules.VersionFromTag(tag));

        [Theory]
        [InlineData("rodape-0.4.532")]
        [InlineData("v0.4.605")]
        [InlineData("roda-abc")]
        [InlineData("")]
        [InlineData(null)]
        public void VersionFromTag_refuses_other_tags(string tag) => Assert.Null(UpdateRules.VersionFromTag(tag));

        [Theory]
        [InlineData("0.4.605+b12c0edb60", "0.4.605")]
        [InlineData("0.4.605.45356", "0.4.605")]
        [InlineData("0.4", "0.4.0")]
        public void ParseVersion_keeps_major_minor_build(string text, string expected) =>
            Assert.Equal(Version.Parse(expected), UpdateRules.ParseVersion(text));

        [Theory]
        [InlineData(false, 1, true)]    // just started: looks, though it looked an hour ago
        [InlineData(true, 1, false)]
        [InlineData(true, 25, true)]
        public void LookIsDue_after_a_start_and_once_a_day(bool foundSinceStart, int hoursAgo, bool due) =>
            Assert.Equal(due, UpdateRules.LookIsDue(foundSinceStart, DateTime.Now.AddHours(-hoursAgo), DateTime.Now));

        [Theory]
        [InlineData("0.4.605", "0.4.640", true)]
        [InlineData("0.4.605", "0.5.0", true)]
        [InlineData("0.4.605", "0.4.605", false)]
        [InlineData("0.4.640", "0.4.605", false)]
        public void IsNewer_compares_versions(string running, string release, bool newer) =>
            Assert.Equal(newer, UpdateRules.IsNewer(Version.Parse(running), Version.Parse(release)));

        [Fact]
        public void IsNewer_ignores_the_revision_number() =>
            Assert.False(UpdateRules.IsNewer(new Version(0, 4, 605, 45356), new Version(0, 4, 605)));

        [Fact]
        public void A_release_page_outside_github_is_never_taken_as_the_page_to_open()
        {
            Assert.Equal("https://github.com/Erlbon/Roda/releases/tag/x", ReleaseRules.GitHubPageOnly("https://github.com/Erlbon/Roda/releases/tag/x"));
            Assert.Null(ReleaseRules.GitHubPageOnly("https://github.com.evil.example/x"));
            Assert.Null(ReleaseRules.GitHubPageOnly("file:///C:/Windows/System32/calc.exe"));
            Assert.Null(ReleaseRules.GitHubPageOnly(null));
        }

        [Fact]
        public void ParseLatest_finds_the_setup_and_the_sums()
        {
            var r = UpdateRules.ParseLatest(Latest());
            Assert.NotNull(r);
            Assert.Equal(new Version(0, 4, 605), r.Version);
            Assert.Equal(new DateTime(2026, 12, 7, 18, 3, 0, DateTimeKind.Utc), r.Published.ToUniversalTime());
            Assert.Equal("https://github.com/Erlbon/Roda/releases/tag/roda-0.4.605", r.PageUrl);
            Assert.Equal("RodaSetup-0.4.605-x64.exe", r.Setup.Name);
            Assert.Equal(79498795, r.Setup.Size);
            Assert.Equal(SetupHash, r.Setup.Sha256);   // lower-cased
            Assert.Equal("SHA256SUMS.txt", r.Sums.Name);
            Assert.Null(r.Sums.Sha256);
        }

        [Fact]
        public void ParseLatest_without_sums_still_reads_the_release() =>
            Assert.Null(UpdateRules.ParseLatest(Latest(withSums: false)).Sums);

        [Fact]
        public void ParseLatest_refuses_prereleases_drafts_and_rodape()
        {
            Assert.Null(UpdateRules.ParseLatest(Latest(pre: true)));
            Assert.Null(UpdateRules.ParseLatest(Latest(draft: true)));
            Assert.Null(UpdateRules.ParseLatest(Latest(tag: "rodape-0.4.532")));
        }

        [Theory]
        [InlineData("")]
        [InlineData("not json")]
        [InlineData("[]")]
        [InlineData("{\"message\":\"API rate limit exceeded\"}")]
        public void ParseLatest_refuses_answers_it_cannot_read(string json) => Assert.Null(UpdateRules.ParseLatest(json));

        [Fact]
        public void DigestHex_reads_only_sha256()
        {
            Assert.Equal(ZipHash, UpdateRules.DigestHex("sha256:" + ZipHash.ToUpperInvariant()));
            Assert.Null(UpdateRules.DigestHex("sha1:abc"));
            Assert.Null(UpdateRules.DigestHex("sha256:tooshort"));
            Assert.Null(UpdateRules.DigestHex(null));
        }

        [Fact]
        public void HashFromSums_reads_sha256sum_lines()
        {
            string sums = $"{ZipHash}  roda-0.4.605-x64.zip\r\n{SetupHash.ToUpperInvariant()} *RodaSetup-0.4.605-x64.exe\n";
            Assert.Equal(SetupHash, UpdateRules.HashFromSums(sums, "RodaSetup-0.4.605-x64.exe"));
            Assert.Equal(ZipHash, UpdateRules.HashFromSums(sums, "roda-0.4.605-x64.zip"));
            Assert.Null(UpdateRules.HashFromSums(sums, "RodaSetup-0.4.640-x64.exe"));
            Assert.Null(UpdateRules.HashFromSums("garbage", "RodaSetup-0.4.605-x64.exe"));
        }

        [Fact]
        public void WhyNotSafe_needs_the_sums_and_github_to_agree()
        {
            Assert.Null(UpdateRules.WhyNotSafe(SetupHash, SetupHash, SetupHash));
            Assert.Null(UpdateRules.WhyNotSafe(SetupHash, SetupHash.ToUpperInvariant(), null));   // GitHub gave none
            Assert.NotNull(UpdateRules.WhyNotSafe(SetupHash, null, SetupHash));                  // not in the sums
            Assert.NotNull(UpdateRules.WhyNotSafe(SetupHash, ZipHash, SetupHash));               // sums disagree
            Assert.NotNull(UpdateRules.WhyNotSafe(SetupHash, SetupHash, ZipHash));               // GitHub disagrees
            Assert.NotNull(UpdateRules.WhyNotSafe(null, SetupHash, SetupHash));
        }

        [Fact]
        public void IsSetupInstall_compares_folders()
        {
            Assert.True(UpdateRules.IsSetupInstall(@"C:\Users\x\AppData\Local\Programs\Roda", @"C:\Users\x\AppData\Local\Programs\Roda\"));
            Assert.True(UpdateRules.IsSetupInstall(@"c:\users\x\appdata\local\programs\roda", @"C:\Users\x\AppData\Local\Programs\Roda"));
            Assert.False(UpdateRules.IsSetupInstall(@"C:\Users\x\AppData\Local\Programs\Roda", @"D:\Tools\Roda"));
            Assert.False(UpdateRules.IsSetupInstall(null, @"D:\Tools\Roda"));
        }

        [Fact]
        public void SetupName_and_SizeText()
        {
            Assert.Equal("RodaSetup-0.4.605-x64.exe", UpdateRules.SetupName(new Version(0, 4, 605)));
            Assert.Equal("76 MB", UpdateRules.SizeText(79498795));
            Assert.Equal("2 KB", UpdateRules.SizeText(2048));
        }

        // 3024A (13 Dec 2026): the Roda menu's card says what is ready, Roda itself first; nothing ready, no line
        [Fact]
        public void The_ready_line_names_Roda_first_and_is_absent_when_nothing_is_ready_3024A()
        {
            Assert.Null(Roda.Common.RodaCardText.Ready(null, 0));
            Assert.Contains("0.7.0.1", Roda.Common.RodaCardText.Ready(new Version(0, 7, 0, 1), 3));
            Assert.Contains("2", Roda.Common.RodaCardText.Ready(null, 2));
        }

        // The registry's ProductName says "Windows 10" on Windows 11; the card must not
        [Fact]
        public void The_card_names_Windows_11_where_the_registry_says_10()
        {
            Assert.Equal("Windows 11 Pro", Roda.Common.RodaCardText.WindowsName("Windows 10 Pro", 26100));
            Assert.Equal("Windows 10 Pro", Roda.Common.RodaCardText.WindowsName("Windows 10 Pro", 19045));
            Assert.Equal("Windows", Roda.Common.RodaCardText.WindowsName(null, 26100));
        }

        // The manifest: signed with a key made here, checked against that key's public half
        private static (byte[] file, string signature, string x, string y) SignedManifest(string json)
        {
            using var key = System.Security.Cryptography.ECDsa.Create(System.Security.Cryptography.ECCurve.NamedCurves.nistP256);
            var q = key.ExportParameters(false).Q;
            byte[] file = System.Text.Encoding.UTF8.GetBytes(json);
            string signature = Convert.ToBase64String(key.SignData(file, System.Security.Cryptography.HashAlgorithmName.SHA256));
            return (file, signature, Convert.ToHexString(q.X), Convert.ToHexString(q.Y));
        }

        [Fact]
        public void Manifest_gives_each_repositorys_latest_release_and_null_for_none()
        {
            var (file, sig, x, y) = SignedManifest("{\"format\":1,\"releases\":{\"Erlbon/Roda\":" + Latest() + ",\"Erlbon/Empty\":null}}");
            var read = ReleaseManifest.Read(file, sig, x, y);
            Assert.Equal("roda-0.4.605", read["Erlbon/Roda"].Tag);
            Assert.True(read.ContainsKey("Erlbon/Empty"));
            Assert.Null(read["Erlbon/Empty"]);
        }

        [Fact]
        public void Manifest_that_was_changed_after_signing_or_signed_by_another_key_is_refused()
        {
            var (file, sig, x, y) = SignedManifest("{\"format\":1,\"releases\":{}}");
            var changed = System.Text.Encoding.UTF8.GetBytes("{\"format\":1,\"releases\":{\"Erlbon/Evil\":null}}");
            Assert.Null(ReleaseManifest.Read(changed, sig, x, y));
            var (_, _, otherX, otherY) = SignedManifest("{}");
            Assert.Null(ReleaseManifest.Read(file, sig, otherX, otherY));
            Assert.Null(ReleaseManifest.Read(file, "not base64!", x, y));
        }
    }
}
