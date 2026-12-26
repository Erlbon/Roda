// Roda addition (7 Dec 2026, cards 2315C-2320A): the rules behind Roda's two update buttons, kept free of
// windows and the network so they can be tested. Roda asks GitHub once a day and on "Check for updates" (3024A, 13 Dec
// 2026, changed card 411's "never by itself"); only "Update now" downloads. An update is the newer setup run silently over the old Roda
// (453A); the setup is checked against the release's SHA256SUMS.txt and GitHub's own fingerprint first (2319A).
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;

namespace Roda.Common.Updates
{
    /// <summary>One file on a GitHub release.</summary>
    public sealed class ReleaseFile
    {
        public string Name { get; init; }
        public long Size { get; init; }
        public string Url { get; init; }
        /// <summary>GitHub's fingerprint of the file, as hex (from "sha256:..."); null when GitHub gave none.</summary>
        public string Sha256 { get; init; }
        /// <summary>The SHA-512 in Roda's parts list, as hex, for a project that publishes that (.NET); null for every other file.</summary>
        public string Sha512 { get; init; }
    }

    /// <summary>The newest Roda release, as far as the update buttons need it.</summary>
    public sealed class ReleaseInfo
    {
        public string Tag { get; init; }
        public Version Version { get; init; }
        public DateTime Published { get; init; }
        public string PageUrl { get; init; }
        /// <summary>RodaSetup-x.y.z-x64.exe; null when the release has none.</summary>
        public ReleaseFile Setup { get; init; }
        /// <summary>SHA256SUMS.txt; null when the release has none.</summary>
        public ReleaseFile Sums { get; init; }
        /// <summary>The whole release (Spoke Manager, 10 Dec 2026): Roda's own parts, spokes.json and the wallpapers,
        /// are files of the same release.</summary>
        public GitHubRelease Release { get; init; }
    }

    public static class UpdateRules
    {
        public const string Owner = "Erlbon";
        public const string Repo = "Roda";
        /// <summary>GitHub's "latest release": never a draft and never a pre-release (the RodaPE builds are pre-releases).</summary>
        public static readonly string LatestUrl = $"https://api.github.com/repos/{Owner}/{Repo}/releases/latest";
        public static readonly string ReleasesPage = $"https://github.com/{Owner}/{Repo}/releases";
        public const string SumsName = "SHA256SUMS.txt";
        public const string TagPrefix = "roda-";

        /// <summary>"roda-0.4.605" gives 0.4.605; anything else (a RodaPE tag, a typo) gives null.</summary>
        public static Version VersionFromTag(string tag)
        {
            if (string.IsNullOrWhiteSpace(tag) || !tag.StartsWith(TagPrefix, StringComparison.OrdinalIgnoreCase)) return null;
            return ParseVersion(tag.Substring(TagPrefix.Length));
        }

        /// <summary>"0.4.605", "0.4.605.45356" or "0.4.605+b12c0ed" give 0.4.605 (major.minor.build only).</summary>
        public static Version ParseVersion(string text)
        {
            var v = ParsePartVersion(text);
            return v == null ? null : Trim(v);
        }

        /// <summary>As <see cref="ParseVersion"/>, but a fourth number above 0 is kept: a part's 0.1.2.1 is a release
        /// after 0.1.2. Roda's own fourth number comes from its commit, so Roda never reads itself with this.</summary>
        public static Version ParsePartVersion(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string t = text.Trim();
            int cut = t.IndexOfAny(new[] { '+', '-', ' ' });
            if (cut >= 0) t = t.Substring(0, cut);
            if (!Version.TryParse(t, out var v)) return null;
            return v.Revision > 0 ? v : Trim(v);
        }

        /// <summary>3024A: a look once a day, and one after each start: what a look finds is only in memory, so a
        /// restarted Roda has nothing to show until it has looked. A look that failed for Roda or a part
        /// (<paramref name="complete"/> false) is made again at the next hour.</summary>
        public static bool LookIsDue(bool complete, DateTime? lookedAt, DateTime now) =>
            !complete || lookedAt == null || now - lookedAt.Value >= TimeSpan.FromDays(1);

        /// <summary>True when the release is newer than the running Roda (major.minor.build).</summary>
        public static bool IsNewer(Version running, Version release)
        {
            if (running == null || release == null) return false;
            return Trim(release).CompareTo(Trim(running)) > 0;
        }

        private static Version Trim(Version v) => new Version(v.Major, v.Minor, Math.Max(v.Build, 0));

        /// <summary>
        /// "Go back to the previous version" (11 Dec 2026, after WSA-Next's roll back): the release to go back to. The
        /// version this Roda was updated from, when Roda recorded one and it is older and still a release with a setup;
        /// otherwise the newest release older than this Roda that has a setup and SHA256SUMS.txt. Never a draft, a
        /// pre-release or a release as new as this Roda. Null when there is none.
        /// </summary>
        public static ReleaseInfo GoBackTo(IEnumerable<GitHubRelease> releases, Version running, Version updatedFrom)
        {
            if (releases == null || running == null) return null;
            var usable = releases.Select(FromRelease)
                .Where(r => r != null && r.Setup != null && r.Sums != null && IsNewer(r.Version, running))
                .OrderByDescending(r => r.Version)
                .ToList();
            if (updatedFrom != null)
            {
                var recorded = usable.FirstOrDefault(r => Trim(r.Version).Equals(Trim(updatedFrom)));
                if (recorded != null) return recorded;
            }
            return usable.FirstOrDefault();
        }

        /// <summary>The setup's file name for a version: RodaSetup-0.4.605-x64.exe.</summary>
        public static string SetupName(Version v) => $"RodaSetup-{v.Major}.{v.Minor}.{v.Build}-x64.exe";

        /// <summary>
        /// Reads GitHub's answer for the latest release. Returns null for a draft, a pre-release, a tag that is not
        /// "roda-x.y.z", or an answer that cannot be read.
        /// </summary>
        public static ReleaseInfo ParseLatest(string json) => FromRelease(ReleaseRules.Parse(json, $"{Owner}/{Repo}"));

        /// <summary>The same for a release read by ReleaseRules.Parse (the shared fetch, 10 Dec 2026).</summary>
        public static ReleaseInfo FromRelease(GitHubRelease r)
        {
            if (r == null || r.Draft || r.Prerelease) return null;
            var version = VersionFromTag(r.Tag);
            if (version == null) return null;
            string setupName = SetupName(version);
            return new ReleaseInfo
            {
                Tag = r.Tag,
                Version = version,
                Published = r.Published,
                PageUrl = r.PageUrl ?? ReleasesPage,
                Setup = r.Assets.FirstOrDefault(a => string.Equals(a.Name, setupName, StringComparison.OrdinalIgnoreCase)),
                Sums = r.Assets.FirstOrDefault(a => string.Equals(a.Name, SumsName, StringComparison.OrdinalIgnoreCase)),
                Release = r,
            };
        }

        /// <summary>GitHub's "sha256:ABC..." as lower-case hex; null for anything else.</summary>
        public static string DigestHex(string digest)
        {
            if (string.IsNullOrWhiteSpace(digest)) return null;
            const string p = "sha256:";
            if (!digest.StartsWith(p, StringComparison.OrdinalIgnoreCase)) return null;
            string hex = digest.Substring(p.Length).Trim().ToLowerInvariant();
            return IsSha256Hex(hex) ? hex : null;
        }

        /// <summary>
        /// The fingerprint for one file in a SHA256SUMS.txt ("hash  name" or "hash *name", one per line, as
        /// sha256sum writes it). Null when the file is not listed.
        /// </summary>
        public static string HashFromSums(string sumsText, string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return null;
            return SumsLines(sumsText).FirstOrDefault(l => string.Equals(l.name, fileName, StringComparison.OrdinalIgnoreCase)).hex;
        }

        /// <summary>Each file a SHA256SUMS lists, with its fingerprint.</summary>
        public static IEnumerable<(string hex, string name)> SumsLines(string sumsText)
        {
            using var reader = new StringReader(sumsText ?? "");
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.Length < 66) continue;
                string hex = line.Substring(0, 64).ToLowerInvariant();
                if (!IsSha256Hex(hex) || !char.IsWhiteSpace(line[64])) continue;
                yield return (hex, line.Substring(65).TrimStart().TrimStart('*').Trim());
            }
        }

        /// <summary>
        /// 3341A: the fingerprint in a "&lt;file&gt;.sha256" published beside one file: a sha256sum line, or the hash
        /// alone (ScummVM's). Null when it holds neither.
        /// </summary>
        public static string HashBeside(string text, string fileName)
        {
            if (HashFromSums(text, fileName) is string listed) return listed;
            string hex = text?.Trim().ToLowerInvariant();
            return IsSha256Hex(hex) ? hex : null;
        }

        /// <summary>
        /// 2319A: the downloaded setup may run only if its fingerprint is the one in SHA256SUMS.txt, and also the one
        /// GitHub shows when GitHub shows one. Returns null when it may run, else the reason in plain words.
        /// </summary>
        public static string WhyNotSafe(string actualHex, string sumsHex, string githubHex) => ReleaseRules.WhyNotSafe(actualHex, sumsHex, githubHex);

        /// <summary>
        /// 2320A: true when this Roda runs from the folder the setup recorded (HKCU\Software\Roda, Install_Dir);
        /// false for a Roda unzipped somewhere else (or run from a build folder).
        /// </summary>
        public static bool IsSetupInstall(string installDir, string runningFrom)
        {
            if (string.IsNullOrWhiteSpace(installDir) || string.IsNullOrWhiteSpace(runningFrom)) return false;
            try
            {
                string a = Path.GetFullPath(installDir).TrimEnd('\\', '/');
                string b = Path.GetFullPath(runningFrom).TrimEnd('\\', '/');
                return string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception)
            {
                return false;
            }
        }

        /// <summary>A size for people: "1.4 GB", "79 MB", "512 KB".</summary>
        public static string SizeText(long bytes)
        {
            const double Gb = 1024.0 * 1024 * 1024;
            if (bytes >= 10 * Gb) return $"{Math.Round(bytes / Gb):0} GB";
            if (bytes >= 1000L * 1024 * 1024) return $"{bytes / Gb:0.0} GB";
            if (bytes >= 1024L * 1024) return $"{Math.Round(bytes / (1024.0 * 1024)):0} MB";
            if (bytes >= 1024) return $"{Math.Round(bytes / 1024.0):0} KB";
            return $"{bytes} bytes";
        }

        private static bool IsSha256Hex(string s)
        {
            if (s == null || s.Length != 64) return false;
            foreach (char c in s) if (!Uri.IsHexDigit(c)) return false;
            return true;
        }
    }
}
