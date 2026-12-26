// Roda addition (10 Dec 2026, Spoke Manager first slice). Licensed under the Apache License 2.0, like the rest of this
// tree. The one piece of code that finds, downloads and checks a release, for Roda's own update (RodaUpdater), the
// Spoke Manager's parts (Spokes, Roda's wallpapers, Roda's QEMU) and Roda's Aesop Fenestra. It replaces the two copies
// that were in RodaUpdater and QemuRelease.
//
// Card 411 stands: nothing here runs by itself; each call follows a press. A file is used only after it matches the
// release's SHA256SUMS and GitHub's own fingerprint (2319A, 2627A); a file that fails is deleted at once.
using ManagedShell.Common.Logging;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.NetworkInformation;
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
        private static readonly HttpClient Http = MakeClient(new HttpClientHandler(), TimeSpan.FromMinutes(30));
        /// <summary>For the release link: the answer is where it points, so it is not followed.</summary>
        private static readonly HttpClient Links = MakeClient(new HttpClientHandler { AllowAutoRedirect = false }, TimeSpan.FromSeconds(30));

        /// <summary>What the API said about each repository's latest release, kept on disk.</summary>
        private static readonly Lazy<SavedReleases> Saved = new Lazy<SavedReleases>(() => new SavedReleases(Path.Combine(RodaPaths.DataFolder, "releases-seen.json")));

        /// <summary>A repository's latest release. The tag comes from the public release link, which does not count against
        /// the API's limit; the API is asked only for a tag not seen before, or once a day.</summary>
        public static Task<LatestAnswer> LatestAsync(string repository, CancellationToken cancel = default) =>
            LatestAsync(repository, Saved.Value, r => LatestTagAsync(r, cancel), r => AskLatestAsync(r, cancel), DateTime.UtcNow);

        internal static async Task<LatestAnswer> LatestAsync(string repository, SavedReleases saved, Func<string, Task<LatestTag>> readTag,
            Func<string, Task<LatestAnswer>> askApi, DateTime now)
        {
            if (!ReleaseRules.IsRepository(repository)) return new LatestAnswer { Error = "the repository name is not one Roda can use" };
            var latest = await readTag(repository).ConfigureAwait(false);
            if (latest.NoRelease) return new LatestAnswer { NoRelease = true };
            var seen = saved.Get(repository);
            bool same = latest.Tag != null && seen?.Release.Tag == latest.Tag;
            if (same && seen.HoldsAt(now)) return new LatestAnswer { Release = seen.Release };
            var answer = await askApi(repository).ConfigureAwait(false);
            if (answer.Release != null) saved.Set(repository, answer.Release, now);
            return answer.Error != null && same ? new LatestAnswer { Release = seen.Release } : answer;
        }

        /// <summary>Where github.com's "latest release" link points. Neither a tag nor NoRelease: the link did not say, and
        /// the API is asked.</summary>
        private static async Task<LatestTag> LatestTagAsync(string repository, CancellationToken cancel)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Head, ReleaseRules.LatestPage(repository));
                using var response = await Links.SendAsync(request, cancel).ConfigureAwait(false);
                var latest = response.StatusCode == HttpStatusCode.NotFound ? new LatestTag(null, true) : ReleaseRules.TagFromLink(response.Headers.Location);
                ShellLogger.Info($"Releases: {repository} is at {latest.Tag ?? (latest.NoRelease ? "no release (or is private)" : $"an address Roda does not know ({(int)response.StatusCode})")}");
                return latest;
            }
            catch (Exception e) when (e is HttpRequestException || (e is TaskCanceledException && !cancel.IsCancellationRequested) || e is IOException)
            {
                ShellLogger.Warning($"Releases: the release link of {repository} did not answer: {e.Message}");
                return default;
            }
        }

        /// <summary>Asks GitHub's API for a repository's latest release (one small request, counted against the limit).</summary>
        private static async Task<LatestAnswer> AskLatestAsync(string repository, CancellationToken cancel)
        {
            if (LimitMessage() is string limited) return new LatestAnswer { Error = limited };
            string url = ReleaseRules.LatestUrl(repository);
            ShellLogger.Info($"Releases: asking {url}");
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                using var response = await Http.SendAsync(request, cancel).ConfigureAwait(false);
                NoteLimit(response);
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

        /// <summary>Asks GitHub for a repository's recent releases, newest first (one small request to api.github.com).
        /// Used to find the release to go back to.</summary>
        public static async Task<(IReadOnlyList<GitHubRelease> releases, string error)> ListAsync(string repository, CancellationToken cancel = default)
        {
            if (!ReleaseRules.IsRepository(repository)) return (null, "the repository name is not one Roda can use");
            if (LimitMessage() is string limited) return (null, limited);
            string url = ReleaseRules.ListUrl(repository);
            ShellLogger.Info($"Releases: asking {url}");
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                request.Headers.Accept.ParseAdd("application/vnd.github+json");
                using var response = await Http.SendAsync(request, cancel).ConfigureAwait(false);
                NoteLimit(response);
                string body = await response.Content.ReadAsStringAsync(cancel).ConfigureAwait(false);
                if (!response.IsSuccessStatusCode)
                {
                    ShellLogger.Warning($"Releases: GitHub answered {(int)response.StatusCode} {response.ReasonPhrase} for the releases of {repository}");
                    return (null, $"GitHub answered {(int)response.StatusCode} {response.ReasonPhrase}");
                }
                var list = ReleaseRules.ParseList(body, repository);
                ShellLogger.Info($"Releases: {repository} lists {list.Count} releases");
                return (list, null);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException)
            {
                ShellLogger.Warning($"Releases: could not reach GitHub for the releases of {repository}: {e.Message}");
                return (null, $"could not reach GitHub: {e.Message}");
            }
        }

        /// <summary>The SHA256SUMS file of one release, by its tag, without the API. Exists false: there is no such release.
        /// Sums null with no error: the release has no such file.</summary>
        public static async Task<(bool exists, string sums, string error)> SumsOfTagAsync(string repository, string tag, CancellationToken cancel = default)
        {
            try
            {
                using (var page = new HttpRequestMessage(HttpMethod.Head, ReleaseRules.TagPage(repository, tag)))
                using (var answer = await Http.SendAsync(page, cancel).ConfigureAwait(false))
                {
                    if (answer.StatusCode == HttpStatusCode.NotFound) return (false, null, null);
                    if (!answer.IsSuccessStatusCode) return (false, null, $"GitHub answered {(int)answer.StatusCode} {answer.ReasonPhrase}");
                }
                foreach (string name in new[] { "SHA256SUMS.txt", "SHA256SUMS" })
                {
                    try { return (true, await ReadTextBoundedAsync(ReleaseRules.FileOfTag(repository, tag, name), MaxSumsBytes, cancel).ConfigureAwait(false), null); }
                    catch (HttpRequestException e) when (e.StatusCode == HttpStatusCode.NotFound) { }
                }
                return (true, null, null);
            }
            catch (Exception e) when (e is HttpRequestException || (e is TaskCanceledException && !cancel.IsCancellationRequested) || e is IOException)
            {
                ShellLogger.Warning($"Releases: could not read the checksums of {repository} {tag}: {e.Message}");
                return (false, null, $"could not reach GitHub: {e.Message}");
            }
        }

        // ---- GitHub's limit: after a 403 or 429 the API is left alone until its reset ----

        private static DateTime _limitedUntil = DateTime.MinValue;

        private static string LimitMessage() =>
            DateTime.Now < _limitedUntil ? $"GitHub's limit for this PC is reached; Roda asks again after {_limitedUntil:HH:mm}" : null;

        private static void NoteLimit(HttpResponseMessage response)
        {
            if (response.StatusCode != HttpStatusCode.Forbidden && (int)response.StatusCode != 429) return;
            DateTime until = DateTime.Now.AddHours(1);
            if (response.Headers.RetryAfter?.Delta is TimeSpan wait) until = DateTime.Now + wait;
            else if (response.Headers.TryGetValues("x-ratelimit-reset", out var reset) && long.TryParse(reset.FirstOrDefault(), out long unix))
                until = DateTimeOffset.FromUnixTimeSeconds(unix).LocalDateTime;
            if (until > _limitedUntil) _limitedUntil = until;
            ShellLogger.Warning($"Releases: GitHub's limit reached; no more asks until {_limitedUntil:HH:mm}");
        }

        /// <summary>3341A: the size of a file on a project's own server (one HEAD request), so Add can say it before the
        /// download. Size null and error null: the server has no such file (yet).</summary>
        public static async Task<(long? size, string error)> SizeAsync(string url, CancellationToken cancel = default)
        {
            if (!DownloadRules.AllowedUrl(url)) return (null, "Roda downloads only over HTTPS");
            ShellLogger.Info($"Releases: asking the size of {url}");
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Head, url);
                using var response = await Http.SendAsync(request, cancel).ConfigureAwait(false);
                if (response.StatusCode == HttpStatusCode.NotFound) return (null, null);
                if (!response.IsSuccessStatusCode)
                    return (null, $"{new Uri(url).Host} answered {(int)response.StatusCode} {response.ReasonPhrase}");
                return (response.Content.Headers.ContentLength ?? 0, null);
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException)
            {
                ShellLogger.Warning($"Releases: could not reach {url}: {e.Message}");
                return (null, $"could not reach {new Uri(url).Host}: {e.Message}");
            }
        }

        /// <summary>
        /// Downloads one file of a release into a folder and checks it against the release's SHA256SUMS and GitHub's
        /// fingerprint. Returns the checked file's path, or null with the reason. A file that fails the check is deleted.
        /// A broken download goes on from where it stopped, now or at the next try (its partial file is kept for
        /// <see cref="DownloadRules.KeepPartial"/>), and is tried again with a growing pause; a try during which the network
        /// changed or went away is not counted, and Roda waits for the network to come back (DownloadRules).
        /// </summary>
        private const int MaxSumsBytes = 1024 * 1024;   // 1 MB safety cap for SHA256SUMS.txt

        private static async Task<string> ReadTextBoundedAsync(string url, int maxBytes, CancellationToken cancel)
        {
            using var resp = await Http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false);
            resp.EnsureSuccessStatusCode();
            if (resp.Content.Headers.ContentLength is long len && len > maxBytes)
                throw new IOException("SHA256SUMS file exceeds safety size limit.");
            using var s = await resp.Content.ReadAsStreamAsync(cancel).ConfigureAwait(false);
            using var ms = new MemoryStream();
            byte[] buf = new byte[8192];
            int total = 0, n;
            while ((n = await s.ReadAsync(buf, 0, buf.Length, cancel).ConfigureAwait(false)) > 0)
            {
                total += n;
                if (total > maxBytes) throw new IOException("SHA256SUMS file exceeds safety size limit.");
                ms.Write(buf, 0, n);
            }
            return System.Text.Encoding.UTF8.GetString(ms.ToArray());
        }

        public static async Task<(string path, string error)> DownloadCheckedAsync(GitHubRelease release, ReleaseFile file, string folder,
            IProgress<double> progress, CancellationToken cancel = default)
        {
            if (release == null || file == null) return (null, "the release has no such file");
            // 3341A: a file on its project's own server is checked against the "<file>.sha256" beside it (ScummVM's)
            ReleaseFile sumsFile = release.OwnServer ? release.Find(file.Name + ".sha256") : release.Sums;
            // 3342A: a project that publishes no SHA256SUMS (ares) is checked against GitHub's own fingerprint alone
            string fingerprint = file.Sha512 ?? file.Sha256;
            bool fingerprintOnly = sumsFile == null && !release.OwnServer && fingerprint != null;
            if (sumsFile == null && !fingerprintOnly)
                return (null, release.OwnServer ? "the release has no SHA256SUMS file" : "the release has neither a SHA256SUMS file nor GitHub's fingerprint");
            if (string.IsNullOrWhiteSpace(file.Name) || file.Name == "." || file.Name == ".." || file.Name != Path.GetFileName(file.Name))
                return (null, "the release has no such file");
            if (!DownloadRules.AllowedUrl(file.Url) || (sumsFile != null && !DownloadRules.AllowedUrl(sumsFile.Url))) return (null, "Roda downloads only over HTTPS");
            string path = Path.Combine(folder, file.Name);
            string part = null;
            try
            {
                Directory.CreateDirectory(folder);
                string sumsHex = fingerprint;
                if (!fingerprintOnly)
                {
                    ShellLogger.Info($"Releases: downloading {sumsFile.Url}");
                    string sums = await ReadTextBoundedAsync(sumsFile.Url, MaxSumsBytes, cancel).ConfigureAwait(false);
                    sumsHex = release.OwnServer ? UpdateRules.HashBeside(sums, file.Name) : UpdateRules.HashFromSums(sums, file.Name);
                }
                part = Path.Combine(folder, DownloadRules.PartName(file.Name, sumsHex));
                foreach (string old in Directory.GetFiles(folder, file.Name + "*.part").Where(f => DownloadRules.IsPartOf(file.Name, Path.GetFileName(f))))
                {
                    // a partial file of another release of this file is of no use any more
                    if (!string.Equals(old, part, StringComparison.OrdinalIgnoreCase) && TryDelete(old))
                        ShellLogger.Info($"Releases: deleted {old}, a partial download of another release");
                }

                ShellLogger.Info($"Releases: downloading {file.Url} ({file.Size} bytes) to {path}");
                string failure = await DownloadWithRetriesAsync(file.Url, part, file.Size, progress, cancel).ConfigureAwait(false);
                if (failure != null) return (null, failure);

                string actual;
                using (var stream = File.OpenRead(part))
                    actual = Convert.ToHexString(file.Sha512 != null ? SHA512.HashData(stream) : SHA256.HashData(stream)).ToLowerInvariant();
                string why = ReleaseRules.WhyNotSafe(actual, sumsHex, fingerprint);
                if (why != null && release.OwnServer) why = sumsHex == null ? "the checksum published beside the file could not be read" : "the downloaded file does not match the checksum published beside it";
                if (why != null && fingerprintOnly) why = release.Pinned ? "the downloaded file does not match the checksum in Roda's parts list" : "the downloaded file does not match GitHub's fingerprint";
                if (why != null)
                {
                    ShellLogger.Warning($"Releases: {file.Name} refused: {why} (file {actual}, SHA256SUMS {sumsHex ?? "none"}, GitHub {file.Sha256 ?? "none"}); deleted");
                    TryDelete(part);   // a damaged file is never gone on from
                    Saved.Value.Forget(release.Repository);   // the file may have been replaced under the same tag
                    return (null, why);
                }
                File.Move(part, path, overwrite: true);
                ShellLogger.Info($"Releases: {file.Name} matches {(release.Pinned ? "the checksum in Roda's parts list" : fingerprintOnly ? "GitHub's fingerprint (no SHA256SUMS)" : "the release's SHA256SUMS")}{(!fingerprintOnly && file.Sha256 != null ? " and GitHub's fingerprint" : "")} ({actual})");
                return (path, null);
            }
            catch (OperationCanceledException) when (cancel.IsCancellationRequested)
            {
                // The partial file stays, so the next try goes on from here; Roda deletes it when it is old.
                ShellLogger.Info($"Releases: the download of {file.Name} was cancelled");
                return (null, "cancelled");
            }
            catch (Exception e) when (e is HttpRequestException || e is TaskCanceledException || e is IOException || e is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"Releases: the download of {file.Name} failed: {e.Message}");
                return (null, cancel.IsCancellationRequested ? "cancelled" : $"the download failed: {e.Message}");
            }
        }

        // ---- Going on after a break (DownloadRules) ----

        private static int _networkChanges;
        private static event Action NetworkMoved;

        static ReleaseFetch()
        {
            try
            {
                NetworkChange.NetworkAddressChanged += (s, e) => { Interlocked.Increment(ref _networkChanges); NetworkMoved?.Invoke(); };
                NetworkChange.NetworkAvailabilityChanged += (s, e) => { Interlocked.Increment(ref _networkChanges); NetworkMoved?.Invoke(); };
            }
            catch (Exception e) when (e is NetworkInformationException || e is PlatformNotSupportedException)
            {
                ShellLogger.Warning($"Releases: network changes cannot be followed: {e.Message}");
            }
        }

        private static bool NetworkUp()
        {
            try { return NetworkInterface.GetIsNetworkAvailable(); }
            catch (NetworkInformationException) { return true; }
        }

        /// <summary>Downloads <paramref name="url"/> into <paramref name="part"/>, going on from what is there. Null when the
        /// file is whole; otherwise why not. A refusal by the server, or more bytes than listed, deletes the partial file;
        /// a broken network keeps it.</summary>
        private static async Task<string> DownloadWithRetriesAsync(string url, string part, long expected, IProgress<double> progress, CancellationToken cancel)
        {
            int attempt = 1, uncounted = 0;
            while (true)
            {
                long from = DownloadRules.ResumeFrom(File.Exists(part) ? new FileInfo(part).Length : 0, expected);
                if (expected > 0 && from == expected) return null;   // whole already: only the check is left
                if (from == 0) TryDelete(part);
                else ShellLogger.Info($"Releases: going on from byte {from} of {expected}");

                int changes = Volatile.Read(ref _networkChanges);
                var (status, error, keep) = await AttemptAsync(url, part, from, expected, progress, cancel).ConfigureAwait(false);
                if (error == null) return null;
                if (!keep)
                {
                    TryDelete(part);
                    return $"the download failed: {error}";
                }
                if (!DownloadRules.Retryable(status)) return $"the download failed: {error}";

                bool networkMoved = Volatile.Read(ref _networkChanges) != changes || !NetworkUp();
                if (networkMoved && uncounted < DownloadRules.UncountedAttempts)
                {
                    uncounted++;
                    ShellLogger.Info($"Releases: the network changed during the download ({error}); going on when it is back");
                    await WaitForNetworkAsync(cancel).ConfigureAwait(false);
                    await Task.Delay(DownloadRules.Pause(2), cancel).ConfigureAwait(false);
                    continue;
                }
                if (attempt >= DownloadRules.Attempts)
                {
                    ShellLogger.Warning($"Releases: gave up after {attempt} tries: {error}");
                    return $"the download failed: {error}";
                }
                attempt++;
                ShellLogger.Info($"Releases: try {attempt} of {DownloadRules.Attempts} after: {error}");
                await Task.Delay(DownloadRules.Pause(attempt), cancel).ConfigureAwait(false);
            }
        }

        /// <summary>One request. Error null: the part is whole. Keep false: the partial file is of no use any more.
        /// Status null: the connection broke or stalled, or the network changed under it.</summary>
        private static async Task<(int? status, string error, bool keep)> AttemptAsync(string url, string part, long from, long expected,
            IProgress<double> progress, CancellationToken cancel)
        {
            using var watch = CancellationTokenSource.CreateLinkedTokenSource(cancel);
            Action moved = () => { try { watch.Cancel(); } catch (ObjectDisposedException) { } };
            NetworkMoved += moved;   // a connection whose network went away would otherwise wait for its time-out
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Get, url);
                if (from > 0) request.Headers.Range = new RangeHeaderValue(from, null);
                watch.CancelAfter(DownloadRules.Stall);
                using var response = await Http.SendAsync(request, HttpCompletionOption.ResponseHeadersRead, watch.Token).ConfigureAwait(false);
                int status = (int)response.StatusCode;
                switch (DownloadRules.AnswerTo(status, from))
                {
                    case DownloadAnswer.Complete:
                        return (status, null, true);
                    case DownloadAnswer.Fail:
                        string refused = $"the server answered {status} {response.ReasonPhrase}";
                        return (status, refused, DownloadRules.Retryable(status));
                }
                bool append = DownloadRules.AnswerTo(status, from) == DownloadAnswer.Append;
                long done = append ? from : 0;
                long total = expected > 0 ? expected : (response.Content.Headers.ContentLength ?? 0) + done;
                using var body = await response.Content.ReadAsStreamAsync(watch.Token).ConfigureAwait(false);
                using var to = new FileStream(part, append ? FileMode.Append : FileMode.Create, FileAccess.Write, FileShare.None);
                var buffer = new byte[81920];
                int lastPercent = -1, n;
                progress?.Report(total > 0 ? (double)done / total : 0);
                while (true)
                {
                    watch.CancelAfter(DownloadRules.Stall);
                    n = await body.ReadAsync(buffer, watch.Token).ConfigureAwait(false);
                    if (n == 0) break;
                    if (DownloadRules.TooLarge(done + n, expected)) return (status, "the server sent more than the release lists", false);
                    await to.WriteAsync(buffer.AsMemory(0, n), cancel).ConfigureAwait(false);
                    done += n;
                    int p = total > 0 ? (int)(done * 100 / total) : 0;
                    if (p != lastPercent) { lastPercent = p; progress?.Report(total > 0 ? (double)done / total : 0); }
                }
                if (expected > 0 && done < expected) return (null, $"the download stopped at {done} of {expected} bytes", true);
                return (status, null, true);
            }
            catch (OperationCanceledException) when (!cancel.IsCancellationRequested)
            {
                return (null, "the connection stalled or the network changed", true);
            }
            catch (HttpRequestException e)
            {
                return ((int?)e.StatusCode, e.Message, true);
            }
            catch (IOException e) when (!cancel.IsCancellationRequested)
            {
                return (null, e.Message, true);
            }
            finally
            {
                NetworkMoved -= moved;
            }
        }

        /// <summary>Waits until Windows reports a network, at most <see cref="DownloadRules.NetworkWait"/>.</summary>
        private static async Task WaitForNetworkAsync(CancellationToken cancel)
        {
            if (NetworkUp()) return;
            ShellLogger.Info("Releases: waiting for a network");
            var back = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            Action moved = () => { if (NetworkUp()) back.TrySetResult(true); };
            NetworkMoved += moved;
            try
            {
                if (NetworkUp()) return;
                await Task.WhenAny(back.Task, Task.Delay(DownloadRules.NetworkWait, cancel)).ConfigureAwait(false);
                cancel.ThrowIfCancellationRequested();
            }
            finally
            {
                NetworkMoved -= moved;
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

        private static HttpClient MakeClient(HttpMessageHandler handler, TimeSpan timeout)
        {
            var c = new HttpClient(handler) { Timeout = timeout };
            // GitHub's API wants a User-Agent; this one names only the program
            c.DefaultRequestHeaders.UserAgent.ParseAdd("Roda-update-check");
            return c;
        }
    }
}
