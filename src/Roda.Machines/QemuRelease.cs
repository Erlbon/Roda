// Roda addition (10 Dec 2026, 2630A). Licensed under the Apache License 2.0, like the rest of this tree.
// "Get Roda's QEMU": our QEMU build is published as a release of github.com/Erlbon/qemu (GPL-2.0, its source beside
// it). Roda looks up the latest release, shows its size, and downloads it into C:\Roda\QEMU only on a yes.
using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Text.Json.Nodes;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Machines
{
    public sealed class QemuReleaseInfo
    {
        public string Tag { get; set; }
        public string AssetName { get; set; }
        public string DownloadUrl { get; set; }
        public long Size { get; set; }

        /// <summary>The release's SHA256SUMS file, when it has one (10 Dec 2026, 2657A).</summary>
        public string SumsUrl { get; set; }
    }

    public static class QemuRelease
    {
        public const string Repository = "Erlbon/qemu";

        /// <summary>The release's Windows package: the first .zip asset whose name says win64 or windows, else the
        /// first .zip. Null when the release has none.</summary>
        public static QemuReleaseInfo FromReleaseJson(JsonNode release)
        {
            if (release?["assets"] is not JsonArray assets) return null;
            var zips = assets.Where(a => ((string)a?["name"] ?? "").EndsWith(".zip", StringComparison.OrdinalIgnoreCase)).ToList();
            var pick = zips.FirstOrDefault(a => ((string)a["name"]).IndexOf("win64", StringComparison.OrdinalIgnoreCase) >= 0 ||
                                                ((string)a["name"]).IndexOf("windows", StringComparison.OrdinalIgnoreCase) >= 0) ?? zips.FirstOrDefault();
            if (pick == null) return null;
            return new QemuReleaseInfo
            {
                Tag = (string)release["tag_name"],
                AssetName = (string)pick["name"],
                DownloadUrl = (string)pick["browser_download_url"],
                Size = pick["size"]?.GetValue<long>() ?? 0,
                SumsUrl = (string)assets.FirstOrDefault(a => ((string)a?["name"] ?? "").StartsWith("SHA256SUMS", StringComparison.OrdinalIgnoreCase))?["browser_download_url"],
            };
        }

        private static HttpClient Client()
        {
            var http = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
            http.DefaultRequestHeaders.UserAgent.ParseAdd("Roda");
            return http;
        }

        /// <summary>The latest release's package; null when none is published yet. Throws when GitHub cannot be
        /// reached.</summary>
        public static Task<QemuReleaseInfo> LatestAsync(CancellationToken cancel = default) => LatestAsync(Repository, cancel);

        /// <summary>The same for another of our repositories (Erlbon/winedroid, 2657A).</summary>
        public static async Task<QemuReleaseInfo> LatestAsync(string repository, CancellationToken cancel = default)
        {
            using var http = Client();
            using var response = await http.GetAsync($"https://api.github.com/repos/{repository}/releases/latest", cancel);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.EnsureSuccessStatusCode();
            return FromReleaseJson(JsonNode.Parse(await response.Content.ReadAsStringAsync(cancel)));
        }

        /// <summary>Downloads and unpacks the package into C:\Roda\QEMU (replacing what is there). Returns the path of
        /// qemu-system-x86_64.exe.</summary>
        public static Task<string> DownloadAsync(QemuReleaseInfo release, IProgress<double> progress, CancellationToken cancel = default) =>
            DownloadAsync(release, progress, RodaDrive.Qemu, QemuFinder.ExeName, requireSums: false, cancel);

        /// <summary>Downloads and unpacks a package into one of Roda's program folders (replacing what is there).
        /// requireSums: refuse a release without a SHA256SUMS file, and a package whose SHA-256 is not in it (2657A).
        /// Returns the path of the exe.</summary>
        public static async Task<string> DownloadAsync(QemuReleaseInfo release, IProgress<double> progress, string folder, string exeName,
            bool requireSums, CancellationToken cancel = default)
        {
            string sums = null;
            if (requireSums)
            {
                if (string.IsNullOrEmpty(release.SumsUrl)) throw new InvalidOperationException(MachinesText.L("The release has no SHA256SUMS file."));
                using var http = Client();
                sums = await http.GetStringAsync(release.SumsUrl, cancel);
            }
            string target = RodaDrive.EnsureProgramFolder(folder);
            string zip = Path.Combine(target, release.AssetName + ".part");
            using (var http = Client())
            using (var response = await http.GetAsync(release.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, cancel))
            {
                response.EnsureSuccessStatusCode();
                long total = response.Content.Headers.ContentLength ?? release.Size;
                using var source = await response.Content.ReadAsStreamAsync(cancel);
                using var file = File.Create(zip);
                var buffer = new byte[1 << 16];
                long done = 0;
                int n;
                while ((n = await source.ReadAsync(buffer, cancel)) > 0)
                {
                    await file.WriteAsync(buffer.AsMemory(0, n), cancel);
                    done += n;
                    if (total > 0) progress?.Report((double)done / total);
                }
            }
            if (sums != null)
            {
                string actual;
                using (var stream = File.OpenRead(zip)) actual = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(stream));
                if (!SumMatches(sums, release.AssetName, actual))
                {
                    File.Delete(zip);
                    throw new InvalidOperationException(MachinesText.L("{0} does not match the release's SHA256SUMS; nothing was put in place.", release.AssetName));
                }
            }
            string unpack = Path.Combine(target, "new");
            if (Directory.Exists(unpack)) Directory.Delete(unpack, true);
            ZipFile.ExtractToDirectory(zip, unpack);
            File.Delete(zip);
            // the package may hold one top folder; its contents go straight into the target folder (C:\Roda\QEMU)
            string root = Directory.GetFiles(unpack, exeName).Any() ? unpack
                : Directory.GetDirectories(unpack).FirstOrDefault(d => File.Exists(Path.Combine(d, exeName)));
            if (root == null) throw new InvalidOperationException(MachinesText.L("The package has no {0}.", exeName));
            foreach (var entry in Directory.GetFileSystemEntries(target))
            {
                if (string.Equals(entry, unpack, StringComparison.OrdinalIgnoreCase)) continue;
                if (Directory.Exists(entry)) Directory.Delete(entry, true); else File.Delete(entry);
            }
            foreach (var entry in Directory.GetFileSystemEntries(root))
            {
                string to = Path.Combine(target, Path.GetFileName(entry));
                if (Directory.Exists(entry)) Directory.Move(entry, to); else File.Move(entry, to);
            }
            Directory.Delete(unpack, true);
            return Path.Combine(target, exeName);
        }

        /// <summary>True when a SHA256SUMS text ("&lt;hex&gt;  &lt;name&gt;" or "&lt;hex&gt; *&lt;name&gt;" per line) gives this
        /// file this hash. Pure.</summary>
        public static bool SumMatches(string sums, string fileName, string hexHash)
        {
            foreach (string raw in (sums ?? "").Split('\n'))
            {
                string line = raw.Trim();
                int space = line.IndexOf(' ');
                if (space <= 0) continue;
                string hash = line.Substring(0, space);
                string name = line.Substring(space).Trim().TrimStart('*');
                if (string.Equals(name, fileName, StringComparison.Ordinal))
                    return string.Equals(hash, hexHash, StringComparison.OrdinalIgnoreCase);
            }
            return false;
        }
    }
}
