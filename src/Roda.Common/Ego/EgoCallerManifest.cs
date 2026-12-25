// Roda addition (20 Dec 2026, card 3852A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Security.Cryptography;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Roda.Common.Ego
{
    public sealed record EgoCallerManifestEntry(
        [property: JsonPropertyName("caller_id")] string CallerId,
        [property: JsonPropertyName("path")] string Path,
        [property: JsonPropertyName("sha256")] string Sha256);

    /// <summary>
    /// Builds and atomically writes Spoke-Ego's trusted callers manifest (<c>callers.json</c>, 3852A)
    /// from Roda's own executable and installed Spoke executables.
    /// </summary>
    public static class EgoCallerManifest
    {
        private static readonly object WriteLock = new object();

        private static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            WriteIndented = true
        };

        public static string DefaultDataDirectory => Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "Roda", "Spoke-Ego");

        public static string DefaultManifestPath => Path.Combine(DefaultDataDirectory, "callers.json");

        public static string ComputeFileSha256(string filePath)
        {
            using var stream = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            byte[] hash = SHA256.HashData(stream);
            return Convert.ToHexString(hash).ToLowerInvariant();
        }

        /// <summary>
        /// Computes SHA-256 hashes for all existing executable paths in <paramref name="callers"/>
        /// and writes them atomically to <paramref name="manifestPath"/>.
        /// </summary>
        public static EgoCallerManifestEntry[] WriteManifest(
            string manifestPath,
            IEnumerable<(string CallerId, string ExecutablePath)> callers)
        {
            if (string.IsNullOrWhiteSpace(manifestPath))
                throw new ArgumentException("Manifest path is required.", nameof(manifestPath));
            if (callers == null)
                throw new ArgumentNullException(nameof(callers));

            var entries = new List<EgoCallerManifestEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            foreach ((string callerId, string exePath) in callers)
            {
                if (string.IsNullOrWhiteSpace(callerId) || string.IsNullOrWhiteSpace(exePath))
                    continue;
                if (!File.Exists(exePath))
                    continue;

                string fullPath = Path.GetFullPath(exePath);
                string dedupeKey = callerId + "|" + fullPath;
                if (!seen.Add(dedupeKey))
                    continue;

                try
                {
                    string sha = ComputeFileSha256(fullPath);
                    entries.Add(new EgoCallerManifestEntry(callerId, fullPath, sha));
                }
                catch
                {
                    // Skip unreadable executable rather than failing the whole manifest write.
                }
            }

            string dir = Path.GetDirectoryName(manifestPath);
            if (!string.IsNullOrEmpty(dir))
                Directory.CreateDirectory(dir);

            EgoCallerManifestEntry[] result = entries.ToArray();
            byte[] bytes = JsonSerializer.SerializeToUtf8Bytes(result, JsonOptions);
            lock (WriteLock)   // one temp file: two writers at once would share it
            {
                string tmp = manifestPath + ".tmp";
                File.WriteAllBytes(tmp, bytes);
                File.Move(tmp, manifestPath, overwrite: true);
            }
            return result;
        }
    }
}
