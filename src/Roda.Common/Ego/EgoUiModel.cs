// Roda addition (20 Dec 2026, cards 3860A-3865A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Roda.Common.Ego
{
    public sealed record EgoItemView(
        string SecretId,
        string Label,
        string ProgramName,
        string OwnerCaller,
        string Profile,
        string PolicyCode,
        string PolicyText);

    public sealed record EgoProgramGroup(string ProgramName, EgoItemView[] Items);

    /// <summary>What the last calendar read found wrong with each signed-in account, in the words the You panel shows
    /// under it. For <see cref="SignInAgain"/> the panel also offers "Sign in again".</summary>
    public static class GoogleAccountProblems
    {
        public const string SignInAgain = "Google no longer accepts this login.";

        /// <summary>Google answers 403 when the Calendar API is off in the project the registration file came from;
        /// a question, since a 403 can have other causes.</summary>
        public const string CalendarRefused = "Google refused to show the calendar. Is the Google Calendar API turned on in Google's console?";

        /// <summary>One or more of the ticked calendars gave an error; the others are shown.</summary>
        public static string CalendarsLeftOut(System.Collections.Generic.IEnumerable<string> names) =>
            Roda.Common.Localization.AutoTranslate.Text("Google would not show: ") + string.Join(", ", names) + ". " +
            Roda.Common.Localization.AutoTranslate.Text("The other calendars are shown.");

        private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, string> Problems =
            new System.Collections.Concurrent.ConcurrentDictionary<string, string>(StringComparer.Ordinal);

        /// <summary>Null when the last read went well.</summary>
        public static string Of(string accountId) => Problems.TryGetValue(accountId, out string problem) ? problem : null;

        public static void Set(string accountId, string problem)
        {
            if (problem != null) Problems[accountId] = problem;
            else Problems.TryRemove(accountId, out _);
        }
    }

    /// <summary>
    /// Plain-English formatting, program grouping (3861A), profile filtering (3864A),
    /// and activity-log formatting (3863A) for the Spoke-Ego UI.
    /// </summary>
    public static class EgoUiModel
    {
        public static string FriendlyProgramName(string callerOrNamespace)
        {
            if (string.IsNullOrWhiteSpace(callerOrNamespace)) return "Other";
            string key = callerOrNamespace.Trim().ToLowerInvariant();
            return key switch
            {
                "spoke-garrio" or "garrio" => "Chat (Spoke-Garrio)",
                "spoke-quaero" or "quaero" => "Databases (Spoke-Quaero)",
                "spoke-quadrum" or "quadrum" or "machines" => "Machines",
                "code" or "spoke-struo" => "Code room",
                "roda-shell" => "Roda",
                "ego-daemon" => "Spoke-Ego",
                "unknown" => "Unknown program",
                _ => callerOrNamespace
            };
        }

        public static string FriendlyPolicy(string policy) => policy switch
        {
            "Silent" => "Allowed",
            "WindowsHello" => "Windows Hello",
            "AskEveryTime" => "Ask every time",
            "AskOnce" => "Ask first time",
            "Deny" => "Blocked",
            _ => "Ask first time"
        };

        public static string ResolveEffectivePolicy(string callerId, string secretId, string ns, EgoGrantInfo[] grants)
        {
            if (grants != null)
            {
                foreach (EgoGrantInfo g in grants)
                {
                    if (string.Equals(g.CallerId, callerId, StringComparison.Ordinal) &&
                        string.Equals(g.Scope, secretId, StringComparison.Ordinal))
                        return g.Policy;
                }
                string wildcard = ns + "/*";
                foreach (EgoGrantInfo g in grants)
                {
                    if (string.Equals(g.CallerId, callerId, StringComparison.Ordinal) &&
                        string.Equals(g.Scope, wildcard, StringComparison.Ordinal))
                        return g.Policy;
                }
            }
            return "AskOnce";
        }

        /// <summary>The loosest permission any program has for the secret: Roda itself reads the chat secrets for Garrio.</summary>
        private static string LoosestPolicy(EgoSecretMeta s, EgoGrantInfo[] grants)
        {
            string[] looseToStrict = { "Silent", "AskOnce", "AskEveryTime", "WindowsHello", "Deny" };
            return (grants ?? Array.Empty<EgoGrantInfo>())
                .Where(g => g.Scope == s.SecretId || g.Scope == s.Namespace + "/*")
                .Select(g => g.CallerId)
                .Append(s.OwnerCaller)
                .Distinct(StringComparer.Ordinal)
                .Select(caller => ResolveEffectivePolicy(caller, s.SecretId, s.Namespace, grants))
                .MinBy(policy => Array.IndexOf(looseToStrict, policy));
        }

        /// <summary>Signed-in accounts and the registration are shown by the Google account section, not as keys to revoke.</summary>
        public static bool IsAccount(string secretId) => secretId != null && secretId.StartsWith("account/", StringComparison.Ordinal);

        /// <summary>The registration file Google gives for a "Desktop app": client id and secret under "installed". A "Web
        /// application" file has "web" instead and is refused.</summary>
        public static bool TryReadGoogleClient(string json, out string clientId, out string clientSecret)
        {
            clientId = clientSecret = null;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                if (doc.RootElement.ValueKind != JsonValueKind.Object ||
                    !doc.RootElement.TryGetProperty("installed", out JsonElement installed) ||
                    installed.ValueKind != JsonValueKind.Object ||
                    !installed.TryGetProperty("client_id", out JsonElement id) ||
                    id.ValueKind != JsonValueKind.String ||
                    string.IsNullOrWhiteSpace(id.GetString()))
                    return false;
                clientId = id.GetString();
                clientSecret = installed.TryGetProperty("client_secret", out JsonElement secret) && secret.ValueKind == JsonValueKind.String
                    ? secret.GetString()
                    : null;
                return true;
            }
            catch (JsonException)
            {
                return false;
            }
        }

        public static EgoProgramGroup[] GroupByProgram(EgoSecretMeta[] secrets, EgoGrantInfo[] grants, string profileFilter = "all")
        {
            if (secrets == null || secrets.Length == 0)
                return Array.Empty<EgoProgramGroup>();

            string filter = string.IsNullOrWhiteSpace(profileFilter) ? "all" : profileFilter.Trim().ToLowerInvariant();

            var items = new List<EgoItemView>();
            foreach (EgoSecretMeta s in secrets)
            {
                if (IsAccount(s.SecretId))
                    continue;

                string profile = string.IsNullOrWhiteSpace(s.Profile) ? "personal" : s.Profile.Trim().ToLowerInvariant();
                if (filter != "all" && !string.Equals(profile, filter, StringComparison.Ordinal))
                    continue;

                string policy = LoosestPolicy(s, grants);
                string program = FriendlyProgramName(!string.IsNullOrEmpty(s.OwnerCaller) ? s.OwnerCaller : s.Namespace);
                items.Add(new EgoItemView(
                    s.SecretId,
                    string.IsNullOrWhiteSpace(s.Label) ? s.SecretId : s.Label,
                    program,
                    s.OwnerCaller,
                    profile,
                    policy,
                    FriendlyPolicy(policy)));
            }

            return items
                .GroupBy(i => i.ProgramName, StringComparer.Ordinal)
                .OrderBy(g => g.Key, StringComparer.Ordinal)
                .Select(g => new EgoProgramGroup(g.Key, g.OrderBy(x => x.Label, StringComparer.Ordinal).ToArray()))
                .ToArray();
        }

        /// <summary>3863A: plain-English activity line, e.g. "14:22 · Chat (Spoke-Garrio) read garrio/history-key · Allowed".</summary>
        public static string FormatAuditLine(EgoAuditEntry entry)
        {
            if (entry == null) return "";
            string time = entry.Ts.ToLocalTime().ToString("HH:mm");
            string who = FriendlyProgramName(entry.CallerId);
            string verb = entry.Action switch
            {
                "secret.get" => "read",
                "secret.set" => "saved",
                "secret.delete" => "deleted",
                "secret.migrate" => "moved",
                "grant.set" => "changed permission for",
                "grant.revoke" => "revoked permission for",
                "connect" => "tried to connect",
                "audit.repair" => "repaired the activity log",
                "grant.reset" => "reset all permissions",
                "account.set_client" => "saved Google's file",
                "account.sign_in" => "asked to sign in with Google",
                "account.token" => "used the Google account",
                "account.sign_out" => "signed out of Google",
                _ => entry.Action
            };
            string outcome = entry.Outcome switch
            {
                "allowed" => "Allowed",
                "denied" => "Blocked",
                "hello_failed" => "Windows Hello cancelled",
                "created" => "Saved",
                "updated" => "Updated",
                "deleted" => "Deleted",
                "migrated" => "Moved",
                "revoked" => "Revoked",
                "prompt" => "Updated",
                "decrypt_failed" => "Could not be read",
                "damaged_end_removed" or "damaged_or_missing" => "Damaged file",
                "saved" => "Saved",
                "signed_in" => "Signed in",
                "sign_in_needed" => "Sign in again",
                "removed_here_only" => "Google could not be reached",
                "timed_out" => "Nobody answered",
                _ => entry.Outcome
            };
            string what = entry.SecretId == "*" || IsAccount(entry.SecretId) ? "" : " " + entry.SecretId;
            return $"{time} \u00B7 {who} {verb}{what} \u00B7 {outcome}";
        }

        public static string FormatAuditBadge(EgoAuditVerifyResult verify)
        {
            if (verify == null) return "Log unavailable";
            if (verify.Valid)
                return verify.EntriesChecked == 1 ? "\u2713 Log intact (1 entry)" : $"\u2713 Log intact ({verify.EntriesChecked} entries)";
            return $"\u26A0 Log changed at entry #{verify.FirstBrokenSeq}";
        }
    }
}
