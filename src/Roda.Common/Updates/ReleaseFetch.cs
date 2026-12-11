// Roda addition (10 Dec 2026, Spoke Manager first slice). Licensed under the Apache License 2.0, like the rest of this
// tree. The one piece of code that finds, downloads and checks a release, for Roda's own update (RodaUpdater), the
// Spoke Manager's parts (Spokes, Roda's wallpapers, Roda's QEMU) and Roda's WineDroid. It replaces the two copies
// that were in RodaUpdater and QemuRelease.
//
// Card 411 stands: nothing here runs by itself; each call follows a press. A file is used only after it matches the
// release's SHA256SUMS and GitHub's own fingerprint (2319A, 2627A); a file that fails is deleted at once.
using ManagedShell.Common.Logging;
using System;
using System.IO;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Common.Updates
{
    /// <summary>What asking GitHub for a repository's latest release gave.</summary>
    public sealed class LatestAnswer
    {
        /// <summary>The latest release; null when there is none or GitHub could not be asked.</summary>
        public GitHubRelease Release { get; init; }
        /// <summary>True when GitHub says there is no release (none yet, or the repository is private, 2623B).</summary>
        public bool NoRelease { get; init; }
        /// <summary>Why GitHub could not be asked, in plain words; null when it answered.</summary>
        public string Error { get; init; }
    }

    public static class ReleaseFetch
    {
        private static readonly HttpClient Http = MakeClient();

        /// <summary>Asks GitHub for a repository's latest release (one small request to api.github.com).</summary>
        public static async Task<LatestAnswer> LatestAsync(string repository, CancellationToken cancel = default)
        {
            if (!ReleaseRules.IsRepository(repository)) return new LatestAnswer { Error = "the repository name is not one Roda can use" };
            string url = ReleaseRules.LatestUrl(repository);
            ShellLogger.Info($"Releases: asking {url}");
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                using var response = await Http.SendAsync(request, cancel).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotFound)
                {
                    ShellLogger.Info($"Releases: {repository} has no release (or is private)");
                    return new LatestAnswer { NoRelease = true };
                }
                string body = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    ShellLogger.Warning($"Releases: GitHub answered {(int)response.StatusCode} {response.ReasonPhrase} for {repository}");
                    return new LatestAnswer { Error = $"GitHub answered {(int)response.StatusCode} {response.ReasonPhrase}" };
                }
                var release = ReleaseRules.Parse(body, repository);
                if (release == null)
                {
                    ShellLogger.Warning($"Releases: GitHub's answer for {repository} has no release Roda can read");
                    return new LatestAnswer { Error = "GitHub's answer has no release Roda can read" };
                }
                ShellLogger.Info($"Releases: {repository} {release.Tag} ({release.Published:yyyy-MM-dd}), {release.Assets.Count} files, SHA256SUMS {(release.Sums != null ? "present" : "missing")}");
                return new LatestAnswer { Release = release };
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException)
            {
                ShellLogger.Warning($"Releases: could not reach GitHub for {repository}: {e.Message}");
                return new LatestAnswer { Error = $"could not reach GitHub: {e.Message}" };
            }
        }

        /// <summary>
        /// Downloads one file of a release into a folder and checks it against the release's SHA256SUMS and GitHub's
        /// fingerprint. Returns the checked file's path, or null with the reason. A file that fails is deleted.
        /// </summary>
        public static async Task<(string path, string error)> DownloadCheckedAsync(GitHubRelease release, ReleaseFile file, string folder,
            IProgress<double> progress, CancellationToken cancel = default)
        {
            if (release == null || file == null) return (null, "the release has no such file");
            if (release.Sums == null) return (null, "the release has no SHA256SUMS file");
            if (file.Name != Path.GetFileName(file.Name)) return (null, "the release has no such file");
            string path = Path.Combine(folder, file.Name);
            string part = path + ".part";
            try
            {
                Directory.CreateDirectory(folder);
                ShellLogger.Info($"Releases: downloading {release.Sums.Url}");
                string sums = await Http.GetStringAsync(release.Sums.Url, cancel).ConfigureAwait(false);
                string sumsHex = UpdateRules.HashFromSums(sums, file.Name);

                ShellLogger.Info($"Releases: downloading {file.Url} ({file.Size} bytes) to {path}");
                using (var response = await Http.GetAsync(file.Url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
                {
                    response.EnsureSuccessStatusCode();
                    long total = response.Content.Headers.ContentLength ?? file.Size;
                    using var from = await response.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
                    using var to = new FileStream(part, FileMode.Create, FileAccess.Write, FileShare.None);
                    var buffer = new byte[81920];
                    long done = 0;
                    int lastPercent = -1, n;
                    while ((n = await from.ReadAsync(buffer, cancel).ConfigureAwait(false)) > 0)
                    {
                        await to.WriteAsync(buffer.AsMemory(0, n), cancel).ConfigureAwait(false);
                        done += n;
                        int p = total > 0 ? (int)(done * 100 / total) : 0;
                        if (p != lastPercent) { lastPercent = p; progress?.Report(total > 0 ? (double)done / total : 0); }
                    }
                }

                string actual;
                using (var stream = File.OpenRead(part))
                    actual = Convert.ToHexString(SHA256.HashData(stream)).ToLowerInvariant();
                string why = ReleaseRules.WhyNotSafe(actual, sumsHex, file.Sha256);
                if (why != null)
                {
                    ShellLogger.Warning($"Releases: {file.Name} refused: {why} (file {actual}, SHA256SUMS {sumsHex ?? "none"}, GitHub {file.Sha256 ?? "none"}); deleted");
                    TryDelete(part);
                    return (null, why);
                }
                File.Move(part, path, overwrite: true);
                ShellLogger.Info($"Releases: {file.Name} matches the release's SHA256SUMS{(file.Sha256 != null ? " and GitHub's fingerprint" : "")} ({actual})");
                return (path, null);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException || e is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Releases: the download of {file.Name} failed: {e.Message}");
                TryDelete(part);
                return (null, cancel.IsCancellationRequested ? "cancelled" : $"the download failed: {e.Message}");
            }
        }

        /// <summary>A small checked text file of a release (spokes.json, part.json): downloaded into Roda's download
        /// folder, checked, read and deleted. Null with the reason when it cannot be had.</summary>
        public static async Task<(string text, string error)> DownloadCheckedTextAsync(GitHubRelease release, ReleaseFile file, string folder, CancellationToken cancel = default)
        {
            var (path, error) = await DownloadCheckedAsync(release, file, folder, null, cancel).ConfigureAwait(false);
            if (path == null) return (null, error);
            try { return (await File.ReadAllTextAsync(path, cancel).ConfigureAwait(false), null); }
            catch (Exception e) when (e is IOException || e is UnauthorizedAccessException) { return (null, e.Message); }
            finally { TryDelete(path); }
        }

        public static bool TryDelete(string path)
        {
            try { if (File.Exists(path)) { File.Delete(path); return true; } } catch (Exception) { }
            return false;
        }

        private static HttpClient MakeClient()
        {
            var c = new HttpClient { Timeout = TimeSpan.FromMinutes(30) };
            // GitHub's API wants a User-Agent; this one names only the program
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Roda-update-check");
            return c;
        }
    }
}
