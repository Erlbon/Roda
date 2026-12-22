// Roda addition (20 Dec 2026, cards 3855A and 3858A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Roda.Common.Garrio;

namespace Roda.Common.Ego
{
    public sealed record EgoMigrationSummary(int MigratedCount, int SkippedCount);

    /// <summary>
    /// Automatic one-time migration from Roda's interim Windows Credential Manager secrets into Spoke-Ego (3855A).
    /// Deletes each legacy Credential Manager entry only after Ego confirms the secret was written and verified.
    /// </summary>
    public static class EgoMigrator
    {
        public static async Task<EgoMigrationSummary> MigrateGarrioAsync(
            EgoPipeClient client,
            string legacyPrefix = GarrioSecrets.DefaultPrefix,
            CancellationToken ct = default)
        {
            if (client == null) throw new ArgumentNullException(nameof(client));
            string prefix = string.IsNullOrWhiteSpace(legacyPrefix) ? GarrioSecrets.DefaultPrefix : legacyPrefix.TrimEnd('/');

            string[] targets = WindowsCredentials.ListTargets(prefix + "/*");
            if (targets.Length == 0)
                return new EgoMigrationSummary(0, 0);

            var items = new List<EgoMigrateItem>();
            var targetBySecretId = new Dictionary<string, string>(StringComparer.Ordinal);

            foreach (string target in targets)
            {
                if (!TryMapGarrioTarget(prefix, target, out string secretId, out string label))
                    continue;

                string value = WindowsCredentials.Read(target);
                if (string.IsNullOrEmpty(value))
                    continue;

                items.Add(new EgoMigrateItem(
                    secretId,
                    label,
                    value,
                    "utf8",
                    "spoke-garrio",
                    "windows-credential-manager"));
                targetBySecretId[secretId] = target;
            }

            if (items.Count == 0)
                return new EgoMigrationSummary(0, 0);

            EgoMigrateResult result = await client.MigrateBatchAsync(items.ToArray(), ct).ConfigureAwait(false);

            // Delete legacy entries ONLY for secrets confirmed migrated by Ego (THREAT-MODEL T9, 3855A).
            foreach (string migratedId in result.Migrated)
            {
                if (targetBySecretId.TryGetValue(migratedId, out string legacyTarget))
                    WindowsCredentials.Delete(legacyTarget);
            }

            return new EgoMigrationSummary(result.Migrated.Length, result.SkippedExisting.Length);
        }

        public static bool TryMapGarrioTarget(string prefix, string legacyTarget, out string secretId, out string label)
        {
            secretId = null;
            label = null;
            if (string.IsNullOrEmpty(legacyTarget)) return false;

            string expectedStart = prefix + "/";
            if (!legacyTarget.StartsWith(expectedStart, StringComparison.Ordinal))
                return false;

            string suffix = legacyTarget.Substring(expectedStart.Length);
            if (string.Equals(suffix, "history-key", StringComparison.Ordinal))
            {
                secretId = "garrio/history-key";
                label = "Chat history key";
                return true;
            }
            if (string.Equals(suffix, "history-plain-confirmed", StringComparison.Ordinal))
            {
                secretId = "garrio/history-plain-confirmed";
                label = "Chat history unencrypted confirm";
                return true;
            }
            if (string.Equals(suffix, "history-key-new", StringComparison.Ordinal))
            {
                secretId = "garrio/history-key-new";
                label = "Chat history key is new";
                return true;
            }
            if (suffix.StartsWith("account/", StringComparison.Ordinal))
            {
                string sanitized = SanitizePath(suffix.Substring("account/".Length));
                if (string.IsNullOrEmpty(sanitized)) return false;
                secretId = "garrio/account/" + sanitized;
                label = "Chat account " + suffix.Substring("account/".Length);
                return true;
            }
            return false;
        }

        internal static string SanitizePath(string raw)
        {
            if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
            string lower = raw.Trim().ToLowerInvariant();
            string cleaned = Regex.Replace(lower, @"[^a-z0-9._/-]+", "-");
            cleaned = cleaned.Replace("..", "-");
            return cleaned.Trim('/');
        }
    }
}
