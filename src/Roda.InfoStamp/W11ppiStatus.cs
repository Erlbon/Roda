using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text.Json;

namespace Roda.InfoStamp
{
    /// <summary>
    /// The rows that read W11PPI's status files in %ProgramData%\W11PPI (2015C: shown only when the file is there). The
    /// rules are the same as in W11PPI's Show-Info.ps1, so the stamp says what W11PPI's panel said. A file that cannot be
    /// read gives no row, as there.
    /// </summary>
    public static class W11ppiStatus
    {
        private static readonly CultureInfo Inv = CultureInfo.InvariantCulture;

        /// <summary>Access guard: paused, report only, or repairs; yellow when the last run is old or there is something to fix.</summary>
        public static StampRow AccessGuard(string json, DateTime now)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement g = doc.RootElement;
                DateTime? until = Date(g, "until");
                if (Bool(g, "paused") && until.HasValue && until.Value > now)
                    return new StampRow(StampRows.KindAccessGuard, "Access guard", "PAUSED until " + until.Value.ToString("yyyy-MM-dd HH:mm", Inv), StampLevel.Warn);

                DateTime? last = Date(g, "lastRun");
                if (!last.HasValue) return null;
                int age = (int)(now - last.Value).TotalMinutes;
                // a status file from an older guard has no mode, and that guard repaired
                bool reportOnly = g.TryGetProperty("mode", out JsonElement mode) && mode.ValueKind == JsonValueKind.String && mode.GetString() != "repair";
                long found = Num(g, "found"), changes = Num(g, "changes"), failures = Num(g, "failures");
                StampLevel level = failures > 0 ? StampLevel.Bad : (age > 45 || (reportOnly && found > 0)) ? StampLevel.Warn : StampLevel.Normal;
                string value = reportOnly
                    ? string.Format(Inv, "last run {0} min ago, report only: {1} to fix, {2} failures", age, found, failures)
                    : string.Format(Inv, "last run {0} min ago, {1} repairs, {2} failures", age, changes, failures);
                return new StampRow(StampRows.KindAccessGuard, "Access guard", value, level);
            }
            catch (Exception) { return null; }
        }

        /// <summary>The account names in initial-passwords.json (the reader asks Windows when each password was set).</summary>
        public static IReadOnlyList<string> InitialPasswordNames(string json)
        {
            var names = new List<string>();
            if (string.IsNullOrWhiteSpace(json)) return names;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                foreach (JsonElement e in Entries(doc.RootElement))
                {
                    if (e.TryGetProperty("name", out JsonElement n) && n.ValueKind == JsonValueKind.String) names.Add(n.GetString());
                }
            }
            catch (Exception) { }
            return names;
        }

        /// <summary>
        /// Accounts that still have the install password: the password was last set when the deploy set it (two minutes of
        /// slack). Red, as W11PPI.
        /// </summary>
        public static StampRow Passwords(string json, IReadOnlyDictionary<string, DateTime?> lastSet)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                var still = new List<string>();
                foreach (JsonElement e in Entries(doc.RootElement))
                {
                    if (!e.TryGetProperty("name", out JsonElement n) || n.ValueKind != JsonValueKind.String) continue;
                    string name = n.GetString();
                    DateTime? deploySet = Date(e, "passwordLastSet");
                    if (!deploySet.HasValue || lastSet == null || !lastSet.TryGetValue(name, out DateTime? set) || !set.HasValue) continue;
                    if (set.Value <= deploySet.Value.AddMinutes(2)) still.Add(name);
                }
                return still.Count == 0 ? null
                    : new StampRow(StampRows.KindPasswords, "Passwords", "CHANGE the install password of: " + string.Join(", ", still), StampLevel.Bad);
            }
            catch (Exception) { return null; }
        }

        /// <summary>Patch window: the next run, what the last run did; red on a failure, yellow when the last run is over 45 days old.</summary>
        public static StampRow PatchWindow(bool taskExists, DateTime? nextRun, string statusJson, DateTime now)
        {
            if (!taskExists) return null;
            var bits = new List<string>();
            StampLevel level = StampLevel.Normal;
            if (nextRun.HasValue && nextRun.Value > now) bits.Add("next " + nextRun.Value.ToString("ddd yyyy-MM-dd HH:mm", Inv));
            if (statusJson == null)
            {
                bits.Add("not run yet");
            }
            else
            {
                try
                {
                    using JsonDocument doc = JsonDocument.Parse(statusJson);
                    JsonElement s = doc.RootElement;
                    DateTime? last = Date(s, "lastRun");
                    if (last.HasValue)
                    {
                        bits.Add(string.Format(Inv, "last {0:yyyy-MM-dd}: {1} installed", last.Value, Num(s, "installed")));
                        string error = Str(s, "error");
                        long failed = Num(s, "failed");
                        if (failed > 0 || !string.IsNullOrEmpty(error))
                        {
                            bits.Add((string.IsNullOrEmpty(error) ? failed.ToString(Inv) : "error") + " FAILED");
                            level = StampLevel.Bad;
                        }
                        else if ((now - last.Value).TotalDays > 45)
                        {
                            level = StampLevel.Warn;
                        }
                    }
                }
                catch (Exception) { }
            }
            return new StampRow(StampRows.KindPatch, "Patch window", string.Join(", ", bits), level);
        }

        /// <summary>Unexpected restarts (red within 7 days, else yellow) and disk errors (red), from health-events.json.</summary>
        public static IEnumerable<StampRow> HealthEvents(string json, DateTime now)
        {
            var rows = new List<StampRow>();
            if (string.IsNullOrWhiteSpace(json)) return rows;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement h = doc.RootElement;
                long unexpected = Num(h, "unexpected_count");
                DateTime? lastUnexpected = Date(h, "last_unexpected");
                if (unexpected > 0 && lastUnexpected.HasValue)
                {
                    bool recent = (now - lastUnexpected.Value).TotalDays < 7;
                    rows.Add(new StampRow(StampRows.KindRestarts, "Unexpected restarts",
                        string.Format(Inv, "{0} in 14 days, last {1:yyyy-MM-dd HH:mm}", unexpected, lastUnexpected.Value),
                        recent ? StampLevel.Bad : StampLevel.Warn));
                }
                else
                {
                    rows.Add(new StampRow(StampRows.KindRestarts, "Unexpected restarts", "none in 14 days"));
                }
                long diskErrors = Num(h, "disk_error_count");
                DateTime? lastDiskError = Date(h, "last_disk_error");
                if (diskErrors > 0)
                {
                    string when = lastDiskError.HasValue ? lastDiskError.Value.ToString("yyyy-MM-dd HH:mm", Inv) : "?";
                    rows.Add(new StampRow(StampRows.KindDiskErrors, "Disk errors",
                        string.Format(Inv, "{0} in 14 days, last {1}", diskErrors, when), StampLevel.Bad));
                }
            }
            catch (Exception) { }
            return rows;
        }

        /// <summary>Drive health from health-disks.json: "N drive(s) healthy", or a red row for each drive with problems.</summary>
        public static IEnumerable<StampRow> DriveHealth(string json)
        {
            var rows = new List<StampRow>();
            if (string.IsNullOrWhiteSpace(json)) return rows;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("disks", out JsonElement disks)) return rows;
                List<JsonElement> all = Entries(disks).ToList();
                var bad = all.Where(d => d.TryGetProperty("problems", out JsonElement p) && Entries(p).Any()).ToList();
                if (bad.Count == 0)
                {
                    rows.Add(new StampRow(StampRows.KindDriveHealth, "Drive health", all.Count.ToString(Inv) + " drive(s) healthy"));
                }
                else
                {
                    foreach (JsonElement b in bad)
                    {
                        string problems = string.Join(", ", Entries(b.GetProperty("problems")).Select(p => p.ToString()));
                        rows.Add(new StampRow(StampRows.KindDriveHealth, "Drive health", Str(b, "name") + ": " + problems, StampLevel.Bad));
                    }
                }
            }
            catch (Exception) { }
            return rows;
        }

        // ------------------------------------------------------------------ small JSON helpers

        // PowerShell 5.1 writes a one-item array as the item itself, and some files as one nested array: both are unrolled
        private static IEnumerable<JsonElement> Entries(JsonElement e)
        {
            if (e.ValueKind == JsonValueKind.Array)
            {
                foreach (JsonElement x in e.EnumerateArray())
                {
                    if (x.ValueKind == JsonValueKind.Array) { foreach (JsonElement y in x.EnumerateArray()) yield return y; }
                    else yield return x;
                }
            }
            else if (e.ValueKind == JsonValueKind.Object)
            {
                yield return e;
            }
        }

        private static DateTime? Date(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out JsonElement v) || v.ValueKind != JsonValueKind.String) return null;
            string s = v.GetString();
            if (DateTime.TryParse(s, Inv, DateTimeStyles.AllowWhiteSpaces, out DateTime d)) return d;
            return null;
        }

        private static long Num(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out JsonElement v)) return 0;
            if (v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out long n)) return n;
            if (v.ValueKind == JsonValueKind.String && long.TryParse(v.GetString(), NumberStyles.Integer, Inv, out long m)) return m;
            return 0;
        }

        private static bool Bool(JsonElement e, string name)
            => e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.True;

        private static string Str(JsonElement e, string name)
            => e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : (e.TryGetProperty(name, out v) && v.ValueKind != JsonValueKind.Null ? v.ToString() : "");
    }
}
