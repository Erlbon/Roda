// Roda addition (11 Dec 2026): a download that breaks goes on from where it stopped (DownloadRules, ReleaseFetch).
using System;
using System.Collections.Concurrent;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Roda.Common.Updates;
using Xunit;

namespace Roda.Settings.Tests
{
    public class DownloadRulesTests
    {
        [Fact]
        public void PartName_CarriesTheExpectedHash_SoAnotherReleaseIsNeverContinued()
        {
            Assert.Equal("RodaSetup.exe.ab12cd34ef56.part", DownloadRules.PartName("RodaSetup.exe", "AB12CD34EF567890"));
            Assert.Equal("RodaSetup.exe.part", DownloadRules.PartName("RodaSetup.exe", null));
            Assert.Equal("RodaSetup.exe.part", DownloadRules.PartName("RodaSetup.exe", "ab12"));
        }

        [Theory]
        [InlineData("RodaSetup.exe.ab12cd34ef56.part", true)]
        [InlineData("RodaSetup.exe.part", true)]
        [InlineData("RodaSetup.exe.sig.ab12cd34ef56.part", false)]
        [InlineData("RodaSetup.exe2.part", false)]
        public void OnlyAPartialFileOfThatFileIsDeletedAsAnOldOne(string candidate, bool expected) =>
            Assert.Equal(expected, DownloadRules.IsPartOf("RodaSetup.exe", candidate));

        [Theory]
        [InlineData(0, 100, 0)]
        [InlineData(40, 100, 40)]
        [InlineData(100, 100, 100)]   // whole: only the check is left
        [InlineData(140, 100, 0)]     // too long to be this file: start over
        [InlineData(40, 0, 0)]        // no size to check against: start over
        public void ResumeFrom(long part, long size, long expected) => Assert.Equal(expected, DownloadRules.ResumeFrom(part, size));

        [Theory]
        [InlineData(206, 40, DownloadAnswer.Append)]
        [InlineData(200, 40, DownloadAnswer.StartOver)]   // the server ignored the range
        [InlineData(416, 40, DownloadAnswer.Complete)]
        [InlineData(404, 40, DownloadAnswer.Fail)]
        [InlineData(200, 0, DownloadAnswer.StartOver)]
        [InlineData(206, 0, DownloadAnswer.Fail)]
        [InlineData(503, 0, DownloadAnswer.Fail)]
        public void AnswerTo(int status, long from, DownloadAnswer expected) => Assert.Equal(expected, DownloadRules.AnswerTo(status, from));

        [Fact]
        public void Retryable_OnlyWhenTryingAgainCanHelp()
        {
            Assert.True(DownloadRules.Retryable(null));
            Assert.True(DownloadRules.Retryable(408));
            Assert.True(DownloadRules.Retryable(429));
            Assert.True(DownloadRules.Retryable(503));
            Assert.False(DownloadRules.Retryable(404));
            Assert.False(DownloadRules.Retryable(403));
            Assert.False(DownloadRules.Retryable(200));
        }

        [Fact]
        public void Pause_GrowsWithEachTry()
        {
            Assert.Equal(TimeSpan.FromSeconds(2), DownloadRules.Pause(2));
            Assert.Equal(TimeSpan.FromSeconds(4), DownloadRules.Pause(3));
            Assert.Equal(TimeSpan.FromSeconds(8), DownloadRules.Pause(5));
        }

        [Fact]
        public void TooLarge_And_Urls_And_OldPartials()
        {
            Assert.True(DownloadRules.TooLarge(101, 100));
            Assert.False(DownloadRules.TooLarge(100, 100));
            Assert.False(DownloadRules.TooLarge(500, 0));
            Assert.True(DownloadRules.AllowedUrl("https://github.com/x"));
            Assert.True(DownloadRules.AllowedUrl("http://127.0.0.1:5000/x"));
            Assert.False(DownloadRules.AllowedUrl("http://github.com/x"));
            Assert.False(DownloadRules.AllowedUrl("ftp://github.com/x"));
            var now = new DateTime(2026, 12, 11, 12, 0, 0, DateTimeKind.Utc);
            Assert.False(DownloadRules.StalePartial(now.AddDays(-6), now));
            Assert.True(DownloadRules.StalePartial(now.AddDays(-8), now));
        }

        // ---- Against a small server on this PC that breaks the way networks do ----

        private static readonly byte[] Payload = Enumerable.Range(0, 300_000).Select(i => (byte)(i * 7 + i / 251)).ToArray();

        [Fact]
        public async Task ABrokenDownload_GoesOnFromWhereItStopped()
        {
            using var server = new FlakyServer(Payload) { DropFirstAfter = 100_000 };
            var (path, error) = await Fetch(server);
            Assert.Null(error);
            Assert.Equal(Payload, File.ReadAllBytes(path));
            Assert.Equal(2, server.FileRequests.Length);
            Assert.Null(server.FileRequests[0]);
            Assert.Equal("bytes=100000-", server.FileRequests[1]);
        }

        [Fact]
        public async Task AServerThatIgnoresTheRange_StartsOver()
        {
            using var server = new FlakyServer(Payload) { DropFirstAfter = 100_000, IgnoreRange = true };
            var (path, error) = await Fetch(server);
            Assert.Null(error);
            Assert.Equal(Payload, File.ReadAllBytes(path));
        }

        [Fact]
        public async Task APartialFileFromAnEarlierTry_IsContinued()
        {
            using var server = new FlakyServer(Payload);
            string folder = NewFolder();
            string part = Path.Combine(folder, DownloadRules.PartName("setup.exe", server.Hash));
            File.WriteAllBytes(part, Payload.Take(250_000).ToArray());
            var (path, error) = await Fetch(server, folder);
            Assert.Null(error);
            Assert.Equal(Payload, File.ReadAllBytes(path));
            Assert.Equal("bytes=250000-", Assert.Single(server.FileRequests));
            Assert.False(File.Exists(part));
        }

        [Fact]
        public async Task APartialFileOfAnotherRelease_IsDeleted()
        {
            using var server = new FlakyServer(Payload);
            string folder = NewFolder();
            string other = Path.Combine(folder, DownloadRules.PartName("setup.exe", "0123456789abcdef"));
            File.WriteAllBytes(other, new byte[1000]);
            var (path, error) = await Fetch(server, folder);
            Assert.Null(error);
            Assert.False(File.Exists(other));
            Assert.Null(Assert.Single(server.FileRequests));
        }

        [Fact]
        public async Task ARefusal_IsNotTriedAgain_AndLeavesNoPartialFile()
        {
            using var server = new FlakyServer(Payload) { Status = 404 };
            string folder = NewFolder();
            var (path, error) = await Fetch(server, folder);
            Assert.Null(path);
            Assert.StartsWith("the download failed: the server answered 404", error);
            Assert.Single(server.FileRequests);
            Assert.Empty(Directory.GetFiles(folder, "*.part"));
        }

        [Fact]
        public async Task MoreBytesThanTheReleaseLists_StopsAtOnce()
        {
            using var server = new FlakyServer(Payload);
            string folder = NewFolder();
            var (path, error) = await Fetch(server, folder, size: 200_000);
            Assert.Null(path);
            Assert.Equal("the download failed: the server sent more than the release lists", error);
            Assert.Empty(Directory.GetFiles(folder, "*.part"));
        }

        [Fact]
        public async Task ADamagedPartialFile_IsRefusedByTheCheck_AndDeleted()
        {
            using var server = new FlakyServer(Payload);
            string folder = NewFolder();
            string part = Path.Combine(folder, DownloadRules.PartName("setup.exe", server.Hash));
            File.WriteAllBytes(part, new byte[250_000]);   // the right length, the wrong bytes
            var (path, error) = await Fetch(server, folder);
            Assert.Null(path);
            Assert.NotNull(error);
            Assert.False(File.Exists(part));
        }

        private static Task<(string path, string error)> FetchFromOwnServer(FlakyServer server, string folder)
        {
            var release = ReleaseRules.OnOwnServer(new GitHubRelease { Repository = "scummvm/scummvm", Tag = "v2026.4.0" },
                server.Url + "scummvm-2026.4.0-win32-x86_64.zip", Payload.Length);
            return ReleaseFetch.DownloadCheckedAsync(release, release.Assets[0], folder, null);
        }

        [Fact]
        public async Task AFileOnItsProjectsOwnServer_IsCheckedAgainstTheSha256BesideIt()
        {
            using var server = new FlakyServer(Payload);
            string folder = NewFolder();
            var (path, error) = await FetchFromOwnServer(server, folder);
            Assert.Null(error);
            Assert.Equal(Payload, File.ReadAllBytes(path));
        }

        [Fact]
        public async Task AFileThatDoesNotMatchTheSha256BesideIt_IsRefused_AndNothingIsKept()
        {
            using var server = new FlakyServer(Payload) { Beside = new string('0', 64) };
            string folder = NewFolder();
            var (path, error) = await FetchFromOwnServer(server, folder);
            Assert.Null(path);
            Assert.Equal("the downloaded file does not match the checksum published beside it", error);
            Assert.Empty(Directory.GetFiles(folder));
        }

        private static Task<(string path, string error)> FetchWithoutSums(FlakyServer server, string folder, string fingerprint)
        {
            var file = new ReleaseFile { Name = "ares-windows-x64.zip", Size = Payload.Length, Url = server.Url + "ares-windows-x64.zip", Sha256 = fingerprint };
            var release = new GitHubRelease { Repository = "ares-emulator/ares", Tag = "v148", Assets = new[] { file } };
            return ReleaseFetch.DownloadCheckedAsync(release, file, folder, null);
        }

        [Fact]
        public async Task AReleaseWithoutSha256Sums_IsCheckedAgainstGitHubsFingerprint()
        {
            using var server = new FlakyServer(Payload);
            string folder = NewFolder();
            var (path, error) = await FetchWithoutSums(server, folder, server.Hash);
            Assert.Null(error);
            Assert.Equal(Payload, File.ReadAllBytes(path));
        }

        [Fact]
        public async Task AReleaseWithoutSha256Sums_WhoseFileDoesNotMatchGitHubsFingerprint_IsRefused_AndNothingIsKept()
        {
            using var server = new FlakyServer(Payload);
            string folder = NewFolder();
            var (path, error) = await FetchWithoutSums(server, folder, new string('0', 64));
            Assert.Null(path);
            Assert.Equal("the downloaded file does not match GitHub's fingerprint", error);
            Assert.Empty(Directory.GetFiles(folder));

            (path, error) = await FetchWithoutSums(server, folder, null);
            Assert.Null(path);
            Assert.Equal("the release has neither a SHA256SUMS file nor GitHub's fingerprint", error);
        }

        [Fact]
        public async Task AFixedFile_IsCheckedAgainstTheSha256InRodasPartsList_AndAMismatchIsRefused()
        {
            using var server = new FlakyServer(Payload);
            string folder = NewFolder();
            var good = ReleaseRules.Pinned("mrbumpy409/GeneralUser-GS", "2.0.3", server.Url + "GeneralUser-GS.sf2", server.Hash, Payload.Length);
            var (path, error) = await ReleaseFetch.DownloadCheckedAsync(good, good.Assets[0], folder, null);
            Assert.Null(error);
            Assert.Equal(Payload, File.ReadAllBytes(path));
            Assert.Equal(new Version(2, 0, 3), good.Version);

            string other = NewFolder();
            var bad = ReleaseRules.Pinned("mrbumpy409/GeneralUser-GS", "2.0.3", server.Url + "GeneralUser-GS.sf2", new string('0', 64), Payload.Length);
            (path, error) = await ReleaseFetch.DownloadCheckedAsync(bad, bad.Assets[0], other, null);
            Assert.Null(path);
            Assert.Equal("the downloaded file does not match the checksum in Roda's parts list", error);
            Assert.Empty(Directory.GetFiles(other));
        }

        private static string NewFolder()
        {
            string folder = Path.Combine(Path.GetTempPath(), "roda-download-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(folder);
            return folder;
        }

        private static Task<(string path, string error)> Fetch(FlakyServer server, string folder = null, long size = 0)
        {
            var file = new ReleaseFile { Name = "setup.exe", Size = size > 0 ? size : Payload.Length, Url = server.Url + "setup.exe" };
            var sums = new ReleaseFile { Name = "SHA256SUMS", Size = 100, Url = server.Url + "SHA256SUMS" };
            var release = new GitHubRelease { Repository = "Erlbon/Roda", Tag = "v1", Assets = new[] { file, sums } };
            return ReleaseFetch.DownloadCheckedAsync(release, file, folder ?? NewFolder(), null);
        }

        /// <summary>Serves SHA256SUMS and setup.exe over plain HTTP on 127.0.0.1, honours a byte range, and can cut the
        /// first download off part way.</summary>
        private sealed class FlakyServer : IDisposable
        {
            private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
            private readonly byte[] _body;
            private readonly CancellationTokenSource _stop = new();
            private int _fileRequests;

            public long DropFirstAfter { get; init; }
            public bool IgnoreRange { get; init; }
            public int Status { get; init; } = 200;
            /// <summary>The hash the ".sha256" beside a file says; null for the file's own.</summary>
            public string Beside { get; init; }
            public string Hash { get; }
            public string Url { get; }
            private readonly ConcurrentQueue<string> _requests = new();
            public string[] FileRequests => _requests.ToArray();

            public FlakyServer(byte[] body)
            {
                _body = body;
                Hash = Convert.ToHexString(SHA256.HashData(body)).ToLowerInvariant();
                _listener.Start();
                Url = $"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/";
                _ = Task.Run(Loop);
            }

            private async Task Loop()
            {
                while (!_stop.IsCancellationRequested)
                {
                    TcpClient client;
                    try { client = await _listener.AcceptTcpClientAsync(_stop.Token); }
                    catch (Exception) { return; }
                    _ = Task.Run(() => Serve(client));
                }
            }

            private async Task Serve(TcpClient client)
            {
                using (client)
                using (var stream = client.GetStream())
                {
                    var reader = new StreamReader(stream, Encoding.ASCII);
                    string first = await reader.ReadLineAsync();
                    if (first == null) return;
                    string range = null, line;
                    while (!string.IsNullOrEmpty(line = await reader.ReadLineAsync()))
                        if (line.StartsWith("Range:", StringComparison.OrdinalIgnoreCase)) range = line.Substring(6).Trim();
                    string target = first.Split(' ')[1];
                    try
                    {
                        if (target.EndsWith("SHA256SUMS"))
                        {
                            await Send(stream, 200, "OK", Encoding.ASCII.GetBytes($"{Hash}  setup.exe\n"), null);
                            return;
                        }
                        if (target.EndsWith(".sha256"))
                        {
                            await Send(stream, 200, "OK", Encoding.ASCII.GetBytes($"{Beside ?? Hash}\n"), null);   // the hash alone, as ScummVM's
                            return;
                        }
                        int n = Interlocked.Increment(ref _fileRequests);
                        _requests.Enqueue(range);
                        if (Status != 200)
                        {
                            await Send(stream, Status, "Not Found", Encoding.ASCII.GetBytes("no"), null);
                            return;
                        }
                        long from = 0;
                        if (range != null && !IgnoreRange) from = long.Parse(range.Substring(6).TrimEnd('-'));
                        byte[] rest = _body.Skip((int)from).ToArray();
                        string contentRange = from > 0 ? $"bytes {from}-{_body.Length - 1}/{_body.Length}" : null;
                        long cut = n == 1 && DropFirstAfter > 0 ? DropFirstAfter : -1;
                        await Send(stream, from > 0 ? 206 : 200, from > 0 ? "Partial Content" : "OK", rest, contentRange, cut);
                    }
                    catch (IOException) { }
                }
            }

            private static async Task Send(NetworkStream stream, int status, string reason, byte[] body, string contentRange, long cut = -1)
            {
                var head = new StringBuilder();
                head.Append($"HTTP/1.1 {status} {reason}\r\nContent-Length: {body.Length}\r\nConnection: close\r\n");
                if (contentRange != null) head.Append($"Content-Range: {contentRange}\r\n");
                head.Append("\r\n");
                await stream.WriteAsync(Encoding.ASCII.GetBytes(head.ToString()));
                int length = cut >= 0 ? (int)Math.Min(cut, body.Length) : body.Length;
                await stream.WriteAsync(body.AsMemory(0, length));
                await stream.FlushAsync();
            }

            public void Dispose()
            {
                _stop.Cancel();
                _listener.Stop();
            }
        }
    }
}
