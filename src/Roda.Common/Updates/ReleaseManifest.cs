// Roda addition (18 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree. GitHub's API lets an
// anonymous PC ask 60 times an hour, and one look for Roda and its parts took about 23 asks. The release script now asks
// once, with a login, and puts the answers in one signed file; Roda reads that file instead. Pure: no network, no windows.
using System;
using System.Collections.Generic;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Roda.Common.Updates
{
    public static class ReleaseManifest
    {
        /// <summary>Where the manifest and its signature are (a prerelease named "manifest" on Roda's own releases, so
        /// GitHub's "latest" never picks it).</summary>
        public const string Url = "https://github.com/Erlbon/Roda/releases/download/manifest/parts.json";
        public const string SignatureUrl = Url + ".sig";

        // The public half of the key Installer\Make-Manifest.ps1 signs with (NIST P-256, X and Y in hex)
        private const string PublicX = "9efdf11045ddbd00b69ee532ee74740c2e198db2359fc67e6d5b6a7a5ba59be9";
        private const string PublicY = "41ade53124ff1226fee09054a4f16cc99bc134635bf0025fdce81c7074ff7e28";

        /// <summary>True when the signature (base64, r then s) is the publisher's over exactly these bytes.</summary>
        public static bool IsSigned(byte[] manifest, string signatureBase64, string x = PublicX, string y = PublicY)
        {
            try
            {
                using var key = ECDsa.Create(new ECParameters
                {
                    Curve = ECCurve.NamedCurves.nistP256,
                    Q = new ECPoint { X = Convert.FromHexString(x), Y = Convert.FromHexString(y) },
                });
                return key.VerifyData(manifest, Convert.FromBase64String(signatureBase64.Trim()), HashAlgorithmName.SHA256);
            }
            catch (Exception e) when (e is FormatException || e is CryptographicException || e is ArgumentException)
            {
                return false;
            }
        }

        /// <summary>
        /// Reads the manifest: each repository's latest release as GitHub's "latest" answer gives it, or null for a
        /// repository with no release. Null when the file is not signed, not valid, or of a format Roda does not know.
        /// </summary>
        public static Dictionary<string, GitHubRelease> Read(byte[] manifest, string signatureBase64, string x = PublicX, string y = PublicY)
        {
            if (manifest == null || signatureBase64 == null || !IsSigned(manifest, signatureBase64, x, y)) return null;
            try
            {
                using var doc = JsonDocument.Parse(Encoding.UTF8.GetString(manifest));
                var root = doc.RootElement;
                if (!root.TryGetProperty("format", out var format) || !format.TryGetInt32(out int f) || f != 1) return null;
                if (!root.TryGetProperty("releases", out var releases) || releases.ValueKind != JsonValueKind.Object) return null;
                var answers = new Dictionary<string, GitHubRelease>(StringComparer.OrdinalIgnoreCase);
                foreach (var entry in releases.EnumerateObject())
                {
                    if (!ReleaseRules.IsRepository(entry.Name)) continue;
                    answers[entry.Name] = entry.Value.ValueKind == JsonValueKind.Object ? ReleaseRules.Parse(entry.Value.GetRawText(), entry.Name) : null;
                }
                return answers;
            }
            catch (JsonException)
            {
                return null;
            }
        }
    }
}
