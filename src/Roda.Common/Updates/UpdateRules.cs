// Roda addition (7 Dec 2026, cards 2315C-2320A): the rules behind Roda's two update buttons, kept free of
// windows and the network so they can be tested. Roda never looks by itself (card 411 stands): only "Check for
// updates" asks GitHub, and only "Update now" downloads. An update is the newer setup run silently over the old Roda
// (453A); the setup is checked against the release's SHA256SUMS.txt and GitHub's own fingerprint first (2319A).
using System;
using System.Globalization;
using System.IO;
using System.Text.Json;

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
            if (string.IsNullOrWhiteSpace(text)) return null;
            string t = text.Trim();
            int cut = t.IndexOfAny(new[] { '+', '-', ' ' });
            if (cut >= 0) t = t.Substring(0, cut);
            if (!Version.TryParse(t, out var v)) return null;
            return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
        }

        /// <summary>True when the release is newer than the running Roda (major.minor.build).</summary>
        public static bool IsNewer(Version running, Version release)
        {
            if (running == null || release == null) return false;
            return Trim(release).CompareTo(Trim(running)) > 0;
        }

        private static Version Trim(Version v) => new Version(v.Major, v.Minor, Math.Max(v.Build, 0));

        /// <summary>The setup's file name for a version: RodaSetup-0.4.605-x64.exe.</summary>
        public static string SetupName(Version v) => $"RodaSetup-{v.Major}.{v.Minor}.{v.Build}-x64.exe";

        /// <summary>
        /// Reads GitHub's answer for the latest release. Returns null for a draft, a pre-release, a tag that is not
        /// "roda-x.y.z", or an answer that cannot be read.
        /// </summary>
        public static ReleaseInfo ParseLatest(string json)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using var doc = JsonDocument.Parse(json);
                var r = doc.RootElement;
                if (r.ValueKind != JsonValueKind.Object) return null;
                if (Bool(r, "draft") || Bool(r, "prerelease")) return null;
                string tag = Str(r, "tag_name");
                var version = VersionFromTag(tag);
                if (version == null) return null;

                DateTime published = DateTime.MinValue;
                string when = Str(r, "published_at");
                if (when != null) DateTime.TryParse(when, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out published);

                ReleaseFile setup = null, sums = null;
                string setupName = SetupName(version);
                if (r.TryGetProperty("assets", out var assets) && assets.ValueKind == JsonValueKind.Array)
                {
                    foreach (var a in assets.EnumerateArray())
                    {
                        string name = Str(a, "name");
                        if (name == null) continue;
                        var file = new ReleaseFile
                        {
                            Name = name,
                            Size = a.TryGetProperty("size", out var s) && s.TryGetInt64(out long n) ? n : 0,
                            Url = Str(a, "browser_download_url"),
                            Sha256 = DigestHex(Str(a, "digest")),
                        };
                        if (string.Equals(name, setupName, StringComparison.OrdinalIgnoreCase)) setup = file;
                        else if (string.Equals(name, SumsName, StringComparison.OrdinalIgnoreCase)) sums = file;
                    }
                }

                return new ReleaseInfo
                {
                    Tag = tag,
                    Version = version,
                    Published = published,
                    PageUrl = Str(r, "html_url") ?? ReleasesPage,
                    Setup = setup,
                    Sums = sums,
                };
            }
            catch (JsonException)
            {
                return null;
            }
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
            if (string.IsNullOrEmpty(sumsText) || string.IsNullOrEmpty(fileName)) return null;
            using var reader = new StringReader(sumsText);
            string line;
            while ((line = reader.ReadLine()) != null)
            {
                line = line.Trim();
                if (line.Length < 66) continue;
                string hex = line.Substring(0, 64).ToLowerInvariant();
                if (!IsSha256Hex(hex) || !char.IsWhiteSpace(line[64])) continue;
                string name = line.Substring(65).TrimStart().TrimStart('*').Trim();
                if (string.Equals(name, fileName, StringComparison.OrdinalIgnoreCase)) return hex;
            }
            return null;
        }

        /// <summary>
        /// 2319A: the downloaded setup may run only if its fingerprint is the one in SHA256SUMS.txt, and also the one
        /// GitHub shows when GitHub shows one. Returns null when it may run, else the reason in plain words.
        /// </summary>
        public static string WhyNotSafe(string actualHex, string sumsHex, string githubHex)
        {
            if (string.IsNullOrEmpty(actualHex)) return "the downloaded file could not be read";
            if (string.IsNullOrEmpty(sumsHex)) return "the release does not list the setup in SHA256SUMS.txt";
            if (!string.Equals(actualHex, sumsHex, StringComparison.OrdinalIgnoreCase)) return "the downloaded file does not match SHA256SUMS.txt";
            if (!string.IsNullOrEmpty(githubHex) && !string.Equals(actualHex, githubHex, StringComparison.OrdinalIgnoreCase))
                return "the downloaded file does not match GitHub's fingerprint";
            return null;
        }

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

        /// <summary>A size for people: "79 MB", "512 KB".</summary>
        public static string SizeText(long bytes)
        {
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

        private static string Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static bool Bool(JsonElement e, string name) =>
            e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;
    }
}
