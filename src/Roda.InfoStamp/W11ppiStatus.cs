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

        /// <summary>
        /// W11PPI's access guard, which every 15 minutes checks (and where set to, repairs) what remote access needs:
        /// Remote Desktop, its firewall rules, the accounts, Tailscale. Shown in Reach under Remote Desktop as
        /// "Access check: checked 7 min ago, all in order" (the owner, 7 Dec 2026: "Access guard" said nothing).
        /// Yellow when the last check is old or something is off and only reported; red when a repair failed.
        /// </summary>
        public static StampRow AccessGuard(string json, DateTime now)
        {
            if (string.IsNullOrWhiteSpace(json)) return null;
            const string label = "Access check";
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                JsonElement g = doc.RootElement;
                DateTime? until = Date(g, "until");
                if (Bool(g, "paused") && until.HasValue && until.Value > now)
                    return new StampRow(StampRows.KindAccessGuard, label, "repairs paused until " + until.Value.ToString("yyyy-MM-dd HH:mm", Inv), StampLevel.Warn);

                DateTime? last = Date(g, "lastRun");
                if (!last.HasValue) return null;
                int age = Math.Max(0, (int)(now - last.Value).TotalMinutes);
                // a status file from an older guard has no mode, and that guard repaired
                bool reportOnly = g.TryGetProperty("mode", out JsonElement mode) && mode.ValueKind == JsonValueKind.String && mode.GetString() != "repair";
                long found = Num(g, "found"), changes = Num(g, "changes"), failures = Num(g, "failures");
                StampLevel level = failures > 0 ? StampLevel.Bad : (age > 45 || (reportOnly && found > 0)) ? StampLevel.Warn : StampLevel.Normal;

                var bits = new List<string>();
                if (!reportOnly && changes > 0) bits.Add(string.Format(Inv, "{0} repaired", changes));
                if (reportOnly && found > 0) bits.Add(string.Format(Inv, "{0} off (only reported, not repaired)", found));
                if (failures > 0) bits.Add(string.Format(Inv, "{0} could not be repaired", failures));
                if (bits.Count == 0) bits.Add("all in order");
                string when = age < 120 ? string.Format(Inv, "{0} min ago", age) : string.Format(Inv, "{0} h ago", age / 60);
                return new StampRow(StampRows.KindAccessGuard, label, "checked " + when + ", " + string.Join(", ", bits), level);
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
            return new StampRow(StampRows.KindPatch, "Updates", string.Join(", ", bits), level);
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

        /// <summary>
        /// Each physical drive in health-disks.json: its name, temperature (0 there means the drive does not say) and
        /// problems. 2336A: the Storage group shows these on each drive's own line, instead of W11PPI's "N drive(s) healthy".
        /// </summary>
        public static List<DriveHealthEntry> HealthDisks(string json)
        {
            var list = new List<DriveHealthEntry>();
            if (string.IsNullOrWhiteSpace(json)) return list;
            try
            {
                using JsonDocument doc = JsonDocument.Parse(json);
                if (!doc.RootElement.TryGetProperty("disks", out JsonElement disks)) return list;
                foreach (JsonElement d in Entries(disks))
                {
                    double? temp = null;
                    if (d.TryGetProperty("temperature", out JsonElement t) && t.ValueKind == JsonValueKind.Number && t.TryGetDouble(out double v) && v > 0) temp = v;
                    List<string> problems = d.TryGetProperty("problems", out JsonElement p) ? Entries(p).Select(x => x.ToString()).ToList() : new List<string>();
                    list.Add(new DriveHealthEntry(Str(d, "name"), temp, problems));
                }
            }
            catch (Exception) { }
            return list;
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

    /// <summary>One drive in W11PPI's health-disks.json.</summary>
    public sealed class DriveHealthEntry
    {
        public DriveHealthEntry(string name, double? temperature, List<string> problems)
        {
            Name = name ?? "";
            Temperature = temperature;
            Problems = problems ?? new List<string>();
        }

        public string Name { get; }
        public double? Temperature { get; }
        public List<string> Problems { get; }
    }
}
