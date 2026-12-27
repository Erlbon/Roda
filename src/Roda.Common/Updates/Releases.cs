// Roda addition (10 Dec 2026, Spoke Manager first slice, 2623B 2627A). Licensed under the Apache License 2.0, like the
// rest of this tree. One GitHub release of any of our repositories, read the same way for Roda's own update, the Spoke
// Manager's parts (Spokes, Roda's wallpapers, Roda's QEMU) and Roda's Aesop Fenestra. Pure: no network, no windows.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;
using System.Text.RegularExpressions;

namespace Roda.Common.Updates
{
    /// <summary>One release of a GitHub repository, with all its files.</summary>
    public sealed class GitHubRelease
    {
        public string Repository { get; init; }
        public string Tag { get; init; }
        /// <summary>The version in the tag ("roda-0.4.770", "v9.2.0", "qemu-9.2.0-roda.1" give 0.4.770, 9.2.0, 9.2.0); null
        /// when the tag has none.</summary>
        public Version Version { get; init; }
        public bool Draft { get; init; }
        public bool Prerelease { get; init; }
        public DateTime Published { get; init; }
        public string PageUrl { get; init; }
        /// <summary>The release notes markdown body from GitHub (shown inline in UpdateWindow).</summary>
        public string Body { get; init; }
        public IReadOnlyList<ReleaseFile> Assets { get; init; } = Array.Empty<ReleaseFile>();
        /// <summary>3341A: the files are on the project's own server, each checked against the "&lt;file&gt;.sha256" beside
        /// it, not a SHA256SUMS (<see cref="ReleaseRules.OnOwnServer"/>).</summary>
        public bool OwnServer { get; init; }
        /// <summary>3381C: one fixed file whose SHA-256 is in Roda's parts list (<see cref="ReleaseRules.Pinned"/>).</summary>
        public bool Pinned { get; init; }

        /// <summary>The release's SHA256SUMS file (SHA256SUMS, SHA256SUMS.txt); null when it has none.</summary>
        [JsonIgnore]
        public ReleaseFile Sums =>
            Assets.FirstOrDefault(a => a.Name.Equals("SHA256SUMS", StringComparison.OrdinalIgnoreCase) || a.Name.Equals("SHA256SUMS.txt", StringComparison.OrdinalIgnoreCase));

        /// <summary>The first file whose name fits the pattern ("*" stands for any run of characters); null when none.</summary>
        public ReleaseFile Find(string pattern) => string.IsNullOrEmpty(pattern) ? null : Assets.FirstOrDefault(a => ReleaseRules.NameFits(a.Name, pattern));
    }

    /// <summary>What a repository's "latest release" link says: its tag, or that there is no release; neither when it cannot be read.</summary>
    public readonly record struct LatestTag(string Tag, bool NoRelease);

    public static class ReleaseRules
    {
        private static readonly Regex RepositoryName = new Regex(@"^[A-Za-z0-9][A-Za-z0-9_.-]*/[A-Za-z0-9_.-]+$", RegexOptions.CultureInvariant);

        /// <summary>True for "Owner/name" as GitHub writes it, and nothing that could make another address.</summary>
        public static bool IsRepository(string text) => !string.IsNullOrEmpty(text) && RepositoryName.IsMatch(text) && !text.Contains("..");

        /// <summary>GitHub's "latest release" for a repository: never a draft, never a pre-release.</summary>
        public static string LatestUrl(string repository) => $"https://api.github.com/repos/{repository}/releases/latest";

        /// <summary>GitHub's list of a repository's releases, newest first (drafts only for its owners).</summary>
        public static string ListUrl(string repository, int count = 30) => $"https://api.github.com/repos/{repository}/releases?per_page={count}";

        /// <summary>The release page people can open.</summary>
        public static string ReleasesPage(string repository) => $"https://github.com/{repository}/releases";

        /// <summary>The link that leads to the latest release's page; reading it does not count against the API's limit.</summary>
        public static string LatestPage(string repository) => $"https://github.com/{repository}/releases/latest";

        public static string TagPage(string repository, string tag) => $"https://github.com/{repository}/releases/tag/{Uri.EscapeDataString(tag)}";

        public static string FileOfTag(string repository, string tag, string file) => $"https://github.com/{repository}/releases/download/{Uri.EscapeDataString(tag)}/{file}";

        /// <summary>Reads where <see cref="LatestPage"/> points: ".../releases/tag/v5.1", or ".../releases" for a repository
        /// with no release.</summary>
        public static LatestTag TagFromLink(Uri location)
        {
            if (location == null || !location.IsAbsoluteUri || location.Host != "github.com") return default;
            string path = location.AbsolutePath;
            const string mark = "/releases/tag/";
            int at = path.IndexOf(mark, StringComparison.Ordinal);
            if (at >= 0 && path.Length > at + mark.Length) return new LatestTag(Uri.UnescapeDataString(path.Substring(at + mark.Length)), false);
            return new LatestTag(null, path.EndsWith("/releases", StringComparison.Ordinal));
        }

        private static readonly Regex DateTag = new Regex(@"^(\d{4})-(\d{2})-(\d{2})", RegexOptions.CultureInvariant);

        /// <summary>The version in a tag: from its first digit ("roda-0.4.770", "v9.2.0", "qemu-9.2.0-roda.1"); a date
        /// ("peroxide-2026-12-17") is read as 2026.12.17, since a version is cut at the first "-". Null when there is none.</summary>
        public static Version VersionFromAnyTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag)) return null;
            int first = tag.IndexOfAny("0123456789".ToCharArray());
            if (first < 0) return null;
            string text = DateTag.Replace(tag.Substring(first), "$1.$2.$3");
            return UpdateRules.ParsePartVersion(text);
        }

        /// <summary>True when a file name fits a pattern with "*" for any run of characters (case ignored).</summary>
        public static bool NameFits(string name, string pattern)
        {
            if (string.IsNullOrEmpty(name) || string.IsNullOrEmpty(pattern)) return false;
            string rx = "^" + string.Join(".*", pattern.Split('*').Select(Regex.Escape)) + "$";
            return Regex.IsMatch(name, rx, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
        }

        /// <summary>
        /// Reads GitHub's answer for one release (api.github.com/repos/{repository}/releases/...). Null when the answer
        /// cannot be read or names no tag. Drafts and pre-releases are read as they are; the caller decides.
        /// </summary>
        public static GitHubRelease Parse(string json, string repository)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using var doc = JsonDocument.Parse(json);
                return Parse(doc.RootElement, repository);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        /// <summary>Reads GitHub's list of releases (<see cref="ListUrl"/>): each one Roda can read, in GitHub's order.
        /// Empty when the answer cannot be read.</summary>
        public static IReadOnlyList<GitHubRelease> ParseList(string json, string repository)
        {
            var list = new List<GitHubRelease>();
            if (string.IsNullOrWhiteSpace(json)) return list;
            try
            {
                using var doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Array) return list;
                foreach (var e in doc.RootElement.EnumerateArray())
                {
                    var r = Parse(e, repository);
                    if (r != null) list.Add(r);
                }
            }
            catch (JsonException) { }
            return list;
        }

        private static GitHubRelease Parse(JsonElement r, string repository)
        {
            if (r.ValueKind != JsonValueKind.Object) return null;
            string tag = Str(r, "tag_name");
            if (string.IsNullOrWhiteSpace(tag)) return null;

            DateTime published = DateTime.MinValue;
            string when = Str(r, "published_at");
            if (when != null) DateTime.TryParse(when, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out published);

            var files = new List<ReleaseFile>();
            if (r.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
            {
                foreach (var a in assets.EnumerateArray())
                {
                    if (a.ValueKind != JsonValueKind.Object) continue;
                    string name = Str(a, "name");
                    if (string.IsNullOrEmpty(name)) continue;
                    files.Add(new ReleaseFile
                    {
                        Name = name,
                        Size = a.TryGetProperty("size", out var s) && s.TryGetInt64(out long n) ? n : 0,
                        Url = Str(a, "browser_download_url"),
                        Sha256 = UpdateRules.DigestHex(Str(a, "digest")),
                    });
                }
            }

            return new GitHubRelease
            {
                Repository = repository,
                Tag = tag,
                Version = VersionFromAnyTag(tag),
                Draft = Bool(r, "draft"),
                Prerelease = Bool(r, "prerelease"),
                Published = published,
                PageUrl = GitHubPageOnly(Str(r, "html_url")) ?? (repository != null ? ReleasesPage(repository) : null),
                Body = Str(r, "body"),
                Assets = files,
            };
        }

        private static readonly Regex VersionText = new Regex(@"^[0-9][0-9A-Za-z.-]*$", RegexOptions.CultureInvariant);

        /// <summary>
        /// 3341A: a part's "download" address for a tag: "{version}" becomes the tag from its first digit ("v2026.4.0"
        /// gives 2026.4.0). Null when the address is not https, holds no "{version}" or names no zip, or the tag has no
        /// version that is safe in an address.
        /// </summary>
        public static string DownloadUrl(string template, string tag)
        {
            if (string.IsNullOrEmpty(template) || !template.Contains("{version}") || string.IsNullOrEmpty(tag)) return null;
            int first = tag.IndexOfAny("0123456789".ToCharArray());
            string version = first < 0 ? null : tag.Substring(first);
            if (version == null || !VersionText.IsMatch(version) || version.Contains("..")) return null;
            string url = template.Replace("{version}", version);
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || uri.Scheme != Uri.UriSchemeHttps) return null;
            string name = uri.Segments.LastOrDefault();
            return name != null && name.EndsWith(".zip", StringComparison.OrdinalIgnoreCase) ? url : null;
        }

        /// <summary>
        /// 3341A: the release of a part whose file is on its project's own server: the GitHub release's tag and version,
        /// with the file at <paramref name="url"/> and the "&lt;file&gt;.sha256" beside it as its files.
        /// </summary>
        public static GitHubRelease OnOwnServer(GitHubRelease tagged, string url, long size)
        {
            string name = Uri.UnescapeDataString(new Uri(url).Segments.Last());
            return new GitHubRelease
            {
                Repository = tagged.Repository,
                Tag = tagged.Tag,
                Version = tagged.Version,
                Draft = tagged.Draft,
                Prerelease = tagged.Prerelease,
                Published = tagged.Published,
                PageUrl = tagged.PageUrl,
                OwnServer = true,
                Assets = new[]
                {
                    new ReleaseFile { Name = name, Size = size, Url = url },
                    new ReleaseFile { Name = name + ".sha256", Url = url + ".sha256" },
                },
            };
        }

        /// <summary>3381C: the file name of a fixed https address (no "{version}"); null when the address is not one.</summary>
        public static string PinnedName(string url)
        {
            if (string.IsNullOrEmpty(url) || url.Contains('{') || !Uri.TryCreate(url, UriKind.Absolute, out Uri uri) || uri.Scheme != Uri.UriSchemeHttps) return null;
            string name = Uri.UnescapeDataString(uri.Segments.Last());
            return name.Length == 0 || name.EndsWith("/") || name == "." || name == ".." || name.IndexOfAny(System.IO.Path.GetInvalidFileNameChars()) >= 0 ? null : name;
        }

        /// <summary>
        /// 3381C: the "release" of a part with one fixed file: the list's version, and the file with the list's SHA-256 as
        /// its fingerprint, so the download is checked against that alone.
        /// </summary>
        public static GitHubRelease Pinned(string repository, string version, string url, string sha256, long size) => new GitHubRelease
        {
            Repository = repository,
            Tag = version,
            Version = UpdateRules.ParsePartVersion(version),
            Pinned = true,
            Assets = new[] { new ReleaseFile { Name = Uri.UnescapeDataString(new Uri(url).Segments.Last()), Size = size, Url = url, Sha256 = sha256 } },
        };

        /// <summary>The "release" of a part whose zips the list itself names (.NET): the list's version, and each zip with
        /// the list's SHA-512 as its fingerprint.</summary>
        public static GitHubRelease Listed(string repository, string version, IEnumerable<Roda.Common.Spokes.PartPackage> packages) => new GitHubRelease
        {
            Repository = repository,
            Tag = version,
            Version = UpdateRules.ParsePartVersion(version),
            Pinned = true,
            Assets = packages.Select(p => new ReleaseFile { Name = PinnedName(p.Url), Size = p.Size, Url = p.Url, Sha512 = p.Sha512 }).ToList(),
        };

        /// <summary>
        /// 2319A, 2627A: a downloaded file may be used only if its fingerprint is the one in the release's SHA256SUMS,
        /// and also the one GitHub shows when GitHub shows one. Returns null when it may be used, else the reason.
        /// </summary>
        public static string WhyNotSafe(string actualHex, string sumsHex, string githubHex)
        {
            if (string.IsNullOrEmpty(actualHex)) return "the downloaded file could not be read";
            if (string.IsNullOrEmpty(sumsHex)) return "the release's SHA256SUMS does not list the file";
            if (!string.Equals(actualHex, sumsHex, StringComparison.OrdinalIgnoreCase)) return "the downloaded file does not match the release's SHA256SUMS";
            if (!string.IsNullOrEmpty(githubHex) && !string.Equals(actualHex, githubHex, StringComparison.OrdinalIgnoreCase))
                return "the downloaded file does not match GitHub's fingerprint";
            return null;
        }

        /// <summary>The page URL is opened in the browser, so only a github.com page is taken (card 3401).</summary>
        internal static string GitHubPageOnly(string url) =>
            url != null && url.StartsWith("https://github.com/", StringComparison.OrdinalIgnoreCase) ? url : null;

        private static string Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static bool Bool(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
    }
}
