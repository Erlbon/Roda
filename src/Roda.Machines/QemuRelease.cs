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
        public static async Task<QemuReleaseInfo> LatestAsync(CancellationToken cancel = default)
        {
            using var http = Client();
            using var response = await http.GetAsync($"https://api.github.com/repos/{Repository}/releases/latest", cancel);
            if (response.StatusCode == HttpStatusCode.NotFound) return null;
            response.EnsureSuccessStatusCode();
            return FromReleaseJson(JsonNode.Parse(await response.Content.ReadAsStringAsync(cancel)));
        }

        /// <summary>Downloads and unpacks the package into C:\Roda\QEMU (replacing what is there). Returns the path of
        /// qemu-system-x86_64.exe.</summary>
        public static async Task<string> DownloadAsync(QemuReleaseInfo release, IProgress<double> progress, CancellationToken cancel = default)
        {
            string target = RodaDrive.EnsureProgramFolder(RodaDrive.Qemu);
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
            string unpack = Path.Combine(target, "new");
            if (Directory.Exists(unpack)) Directory.Delete(unpack, true);
            ZipFile.ExtractToDirectory(zip, unpack);
            File.Delete(zip);
            // the package may hold one top folder; its contents go straight into C:\Roda\QEMU
            string root = Directory.GetFiles(unpack, QemuFinder.ExeName).Any() ? unpack
                : Directory.GetDirectories(unpack).FirstOrDefault(d => File.Exists(Path.Combine(d, QemuFinder.ExeName)));
            if (root == null) throw new InvalidOperationException(MachinesText.L("The package has no {0}.", QemuFinder.ExeName));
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
            return Path.Combine(target, QemuFinder.ExeName);
        }
    }
}
