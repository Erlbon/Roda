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
    /// Moves Roda's Windows Credential Manager secrets into Spoke-Ego (3855A): those from before Ego, and what was saved or
    /// forgotten while Ego was not running. The newest change wins.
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

            await ForgetAsync(client, prefix, ct).ConfigureAwait(false);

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

            int replaced = 0;
            if (result.SkippedExisting.Length > 0)
            {
                Dictionary<string, DateTimeOffset> inEgo = await UpdatedTimesAsync(client, ct).ConfigureAwait(false);
                foreach (EgoMigrateItem item in items)
                {
                    string target = targetBySecretId[item.SecretId];
                    if (Array.IndexOf(result.SkippedExisting, item.SecretId) < 0)
                        continue;
                    if (!(WindowsCredentials.LastWritten(target) > inEgo[item.SecretId]))
                    {
                        WindowsCredentials.Delete(target);   // Ego's is the newer: the copy here is outdated, and would be sent while Ego is away
                        continue;
                    }

                    await client.SetSecretAsync(item.SecretId, item.Label, item.Value, item.OwnerCaller, ct: ct).ConfigureAwait(false);
                    WindowsCredentials.Delete(target);
                    replaced++;
                }
            }

            return new EgoMigrationSummary(result.Migrated.Length + replaced, result.SkippedExisting.Length - replaced);
        }

        /// <summary>Remembers that a secret was forgotten while Ego was not running, so Ego forgets it too when it is back.</summary>
        public static void RememberForgotten(string prefix, string legacyTarget) =>
            WindowsCredentials.Write(prefix + ForgottenSuffix + legacyTarget.Substring(prefix.Length), "1");

        private const string ForgottenSuffix = "-forgotten";

        private static async Task ForgetAsync(EgoPipeClient client, string prefix, CancellationToken ct)
        {
            string[] markers = WindowsCredentials.ListTargets(prefix + ForgottenSuffix + "/*");
            if (markers.Length == 0) return;

            Dictionary<string, DateTimeOffset> inEgo = await UpdatedTimesAsync(client, ct).ConfigureAwait(false);
            foreach (string marker in markers)
            {
                if (TryMapGarrioTarget(prefix + ForgottenSuffix, marker, out string secretId, out _) &&
                    inEgo.TryGetValue(secretId, out DateTimeOffset updated) && WindowsCredentials.LastWritten(marker) > updated)
                    await client.DeleteSecretAsync(secretId, ct).ConfigureAwait(false);
                WindowsCredentials.Delete(marker);
            }
        }

        /// <summary>Notes in Credential Manager which of Garrio's secrets Ego holds: their names, never the secrets. Without it a
        /// key that was moved looks missing while Ego is not running, and a new key made then would replace the real one
        /// when Ego is back (the newest change wins).</summary>
        public static async Task NoteHeldAsync(EgoPipeClient client, string prefix, CancellationToken ct)
        {
            Dictionary<string, DateTimeOffset> inEgo = await UpdatedTimesAsync(client, ct).ConfigureAwait(false);
            var notes = new HashSet<string>(StringComparer.Ordinal);
            foreach (string secretId in inEgo.Keys) notes.Add(HeldNote(prefix, secretId));

            foreach (string note in WindowsCredentials.ListTargets(prefix + HeldSuffix + "/*"))
                if (!notes.Remove(note)) WindowsCredentials.Delete(note);
            foreach (string note in notes) WindowsCredentials.Write(note, "1");
        }

        public static string HeldNote(string prefix, string secretId) =>
            prefix + HeldSuffix + "/" + secretId.Substring("garrio/".Length);

        private const string HeldSuffix = "-in-ego";

        private static async Task<Dictionary<string, DateTimeOffset>> UpdatedTimesAsync(EgoPipeClient client, CancellationToken ct)
        {
            var times = new Dictionary<string, DateTimeOffset>(StringComparer.Ordinal);
            foreach (EgoSecretMeta secret in await client.ListSecretsMetaAsync("garrio", ct).ConfigureAwait(false))
                times[secret.SecretId] = secret.UpdatedUtc;
            return times;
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
            if (string.Equals(suffix, "history-key-old", StringComparison.Ordinal))
            {
                secretId = GarrioSecrets.EgoOldHistoryKeyId;
                label = "Chat history key before the change";
                return true;
            }
            if (string.Equals(suffix, "history-key-new", StringComparison.Ordinal))
            {
                secretId = GarrioSecrets.EgoNewHistoryKeyId;
                label = "Chat history key is new";
                return true;
            }
            // These two are only ever in Ego; the names are here for a delete that waits until Ego runs again
            if (string.Equals(suffix, "history-key-forgotten", StringComparison.Ordinal))
            {
                secretId = GarrioSecrets.EgoForgottenHistoryKeyId;
                label = GarrioSecrets.ForgottenHistoryKeyLabel;
                return true;
            }
            if (string.Equals(suffix, "history-key-shown", StringComparison.Ordinal))
            {
                secretId = GarrioSecrets.EgoShownHistoryKeyId;
                label = "Chat history key";
                return true;
            }
            if (string.Equals(suffix, "history-plain-confirmed", StringComparison.Ordinal))
            {
                secretId = "garrio/history-plain-confirmed";
                label = "Chat history unencrypted confirm";
                return true;
            }
            if (string.Equals(suffix, "history-decided", StringComparison.Ordinal))
            {
                secretId = GarrioSecrets.EgoHistoryDecidedId;
                label = "Chat history was set up";
                return true;
            }
            if (string.Equals(suffix, "login-key", StringComparison.Ordinal))
            {
                secretId = GarrioSecrets.EgoLoginKeyId;
                label = GarrioSecrets.LoginKeyLabel;
                return true;
            }
            if (string.Equals(suffix, "history-key-not-copied", StringComparison.Ordinal))
            {
                secretId = GarrioSecrets.EgoKeyNotCopiedId;
                label = "Chat history key has no copy yet";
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
