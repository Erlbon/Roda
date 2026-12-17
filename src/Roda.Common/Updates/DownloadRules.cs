// Roda addition (11 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree.
//
// The rules ReleaseFetch follows when a download breaks: go on from where it stopped instead of starting over, try
// again with a growing pause, and never take more bytes than the release lists. Written for Roda after the downloader
// of WSA-Next (https://github.com/wesmar/wsa-next, src/net/Downloader.cpp, MIT; see THIRD-PARTY-NOTICES.md). Kept apart
// from the network code so they can be tested.
using System;
using System.IO;

namespace Roda.Common.Updates
{
    /// <summary>What to do with a server's answer to a download request.</summary>
    public enum DownloadAnswer
    {
        /// <summary>Write from the start (a fresh download, or a server that ignored the range).</summary>
        StartOver,

        /// <summary>Add to the partial file: the server sends the rest.</summary>
        Append,

        /// <summary>Nothing is left to send: the partial file is whole and only needs checking.</summary>
        Complete,

        /// <summary>The server refused; the status says why.</summary>
        Fail,
    }

    public static class DownloadRules
    {
        /// <summary>Tries before giving up. A try during which the network changed or went away is not counted.</summary>
        public const int Attempts = 5;

        /// <summary>Tries that are not counted, at most, so a network that keeps changing still ends.</summary>
        public const int UncountedAttempts = 20;

        /// <summary>How long a download may go without a byte before the try counts as broken.</summary>
        public static readonly TimeSpan Stall = TimeSpan.FromSeconds(60);

        /// <summary>How long Roda waits for a network to come back before the try counts.</summary>
        public static readonly TimeSpan NetworkWait = TimeSpan.FromMinutes(10);

        /// <summary>A partial download older than this is deleted when Roda starts.</summary>
        public static readonly TimeSpan KeepPartial = TimeSpan.FromDays(7);

        /// <summary>The partial file's name: the file's name and the start of its expected SHA-256, so that a partial
        /// file of another release is never continued. "RodaSetup.exe" and "ab12..." give "RodaSetup.exe.ab12cd34ef56.part".</summary>
        public static string PartName(string fileName, string expectedHex)
        {
            string tag = !string.IsNullOrEmpty(expectedHex) && expectedHex.Length >= 12 ? "." + expectedHex.Substring(0, 12).ToLowerInvariant() : "";
            return fileName + tag + ".part";
        }

        /// <summary>Whether <paramref name="candidate"/> is a partial file of <paramref name="fileName"/> (any release of it), and not
        /// of another file whose name starts the same.</summary>
        public static bool IsPartOf(string fileName, string candidate) =>
            System.Text.RegularExpressions.Regex.IsMatch(candidate, "^" + System.Text.RegularExpressions.Regex.Escape(fileName) + @"(\.[0-9a-fA-F]{12})?\.part$",
                System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant);

        /// <summary>Where to go on from: the partial file's length while it is shorter than the file, the file's size when
        /// it is whole, and 0 when there is nothing to go on from or the partial file is too long to be this file.</summary>
        public static long ResumeFrom(long partLength, long expectedSize)
        {
            if (partLength <= 0) return 0;
            if (expectedSize <= 0) return 0;   // no size to check a partial file against: start over
            return partLength <= expectedSize ? partLength : 0;
        }

        /// <summary>What a status means for a request that asked to go on from <paramref name="from"/> (0: from the start).</summary>
        public static DownloadAnswer AnswerTo(int status, long from)
        {
            if (from > 0)
            {
                if (status == 206) return DownloadAnswer.Append;
                if (status == 200) return DownloadAnswer.StartOver;   // the server ignored the range
                if (status == 416) return DownloadAnswer.Complete;    // nothing left to send
                return DownloadAnswer.Fail;
            }
            return status == 200 ? DownloadAnswer.StartOver : DownloadAnswer.Fail;
        }

        /// <summary>Whether trying again can help: a broken connection or a timeout (no status), or a server that is busy
        /// or failed for now. A refusal (404, 403, ...) stays a refusal.</summary>
        public static bool Retryable(int? status) =>
            status is not int s || s == 408 || s == 429 || (s >= 500 && s <= 599);

        /// <summary>The pause before try <paramref name="attempt"/> (2, 3, 4, ...): 2 seconds for each try made.</summary>
        public static TimeSpan Pause(int attempt) => TimeSpan.FromSeconds(2 * Math.Max(1, attempt - 1));

        /// <summary>True when more bytes came than the release lists: the download stops at once.</summary>
        public static bool TooLarge(long done, long expectedSize) => expectedSize > 0 && done > expectedSize;

        /// <summary>Only HTTPS, and plain HTTP to this PC itself (for tests).</summary>
        public static bool AllowedUrl(string url)
        {
            if (!Uri.TryCreate(url, UriKind.Absolute, out Uri uri)) return false;
            if (uri.Scheme == Uri.UriSchemeHttps) return true;
            return uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback;
        }

        /// <summary>A partial file to delete when Roda starts: older than <see cref="KeepPartial"/>.</summary>
        public static bool StalePartial(DateTime lastWriteUtc, DateTime nowUtc) => nowUtc - lastWriteUtc > KeepPartial;
    }
}
