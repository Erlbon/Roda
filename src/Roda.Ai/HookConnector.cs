// Roda addition (new file, 7 Dec 2026, 1978C, 2140A). Licensed under the Apache License 2.0.
// "Connect" and "Disconnect" on the AI settings page: what a client's settings file looks like with Roda's lines added
// or taken out. Plain text in, plain text out; the settings page shows the change, keeps a copy of the file as it was
// (<file>.before-roda) and writes. Only Roda's own lines are added or taken out:
//   JSON (Claude Code, Gemini CLI): the profile's object is merged in; arrays (the hooks lists) get Roda's entries
//     added after the user's own, never replaced. Roda's entries are the ones that run "--ai-state" for this client, so
//     an entry with an old path of Roda.exe is taken out and replaced on Connect.
//   TOML (Codex CLI): one "notify = [...]" line at the top. Codex has one notify line: if the file has someone else's,
//     Connect says so and changes nothing.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Roda.Ai
{
    public enum ConnectState
    {
        /// <summary>The client reports no state, so there is nothing to connect.</summary>
        NotNeeded,
        NotConnected,
        Connected,
        /// <summary>Some of Roda's lines are there, not all (or with another path of Roda.exe): Connect mends it.</summary>
        Partly,
        /// <summary>Codex: another program's notify line is there.</summary>
        OtherNotify,
        /// <summary>The file is not plain JSON (comments, a typing error): Roda leaves it alone.</summary>
        Unreadable,
    }

    /// <summary>What Connect or Disconnect would do to the file.</summary>
    public sealed class ConnectPlan
    {
        /// <summary>The file as it is ("" when there is none).</summary>
        public string Before { get; set; } = "";
        /// <summary>The file as it would be written.</summary>
        public string After { get; set; } = "";
        /// <summary>False when the file already says it (nothing to write).</summary>
        public bool Changes { get; set; }
        /// <summary>Why Roda will not change the file, or null.</summary>
        public string Refusal { get; set; }
    }

    public static class HookConnector
    {
        public const string BackupSuffix = ".before-roda";

        /// <summary>The settings file's full path: "~" is the user's folder, %NAME% are filled in.</summary>
        public static string ExpandFile(string file, string userFolder)
        {
            if (string.IsNullOrWhiteSpace(file)) return null;
            string f = file.Trim();
            if (f == "~" || f.StartsWith("~/", StringComparison.Ordinal) || f.StartsWith("~\\", StringComparison.Ordinal))
                f = userFolder.TrimEnd('\\', '/') + f.Substring(1);
            f = Environment.ExpandEnvironmentVariables(f);
            return f.Replace('/', '\\');
        }

        /// <summary>The client's state now. fileText is null when the file does not exist.</summary>
        public static ConnectState StateOf(ClientProfile p, string fileText, string rodaExe)
        {
            if (!NeedsFile(p)) return ConnectState.NotNeeded;
            return IsToml(p) ? TomlState(p, fileText, rodaExe) : JsonState(p, fileText, rodaExe);
        }

        public static ConnectPlan PlanConnect(ClientProfile p, string fileText, string rodaExe)
        {
            if (!NeedsFile(p)) return new ConnectPlan { Before = fileText ?? "", After = fileText ?? "", Refusal = $"{p.Name} reports no state; there is nothing to connect." };
            return IsToml(p) ? TomlConnect(p, fileText, rodaExe) : JsonChange(p, fileText, rodaExe, connect: true);
        }

        public static ConnectPlan PlanDisconnect(ClientProfile p, string fileText, string rodaExe)
        {
            if (!NeedsFile(p)) return new ConnectPlan { Before = fileText ?? "", After = fileText ?? "" };
            return IsToml(p) ? TomlDisconnect(p, fileText, rodaExe) : JsonChange(p, fileText, rodaExe, connect: false);
        }

        public static string StateText(ConnectState s) => s switch
        {
            ConnectState.NotNeeded => "Shows no state",
            ConnectState.Connected => "Connected",
            ConnectState.Partly => "Partly connected: Connect mends it",
            ConnectState.OtherNotify => "Another program uses its notify line",
            ConnectState.Unreadable => "Its settings file is not plain JSON: add the lines by hand",
            _ => "Not connected",
        };

        private static bool NeedsFile(ClientProfile p) =>
            p?.State != null && (p.State.Report == StateReport.Hooks || p.State.Report == StateReport.Notify) && !string.IsNullOrWhiteSpace(p.State.File);

        private static bool IsToml(ClientProfile p) => string.Equals(p.State.Format, "toml", StringComparison.OrdinalIgnoreCase);

        /// <summary>A line or entry is Roda's for this client when it runs the state command with client=&lt;id&gt;.</summary>
        private static bool IsOurs(string text, string clientId) =>
            text != null && text.IndexOf("ai-state", StringComparison.OrdinalIgnoreCase) >= 0
            && text.IndexOf("client=" + clientId, StringComparison.OrdinalIgnoreCase) >= 0;

        private static string Newline(string text) => text != null && text.Contains("\r\n") ? "\r\n" : "\n";

        // ---------------- JSON ----------------

        private static readonly JsonSerializerOptions WriteOptions = new JsonSerializerOptions
        {
            WriteIndented = true,
            Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        };

        private static readonly JsonDocumentOptions ReadOptions = new JsonDocumentOptions
        {
            AllowTrailingCommas = true,
            CommentHandling = JsonCommentHandling.Disallow,
        };

        private static JsonObject Ours(ClientProfile p, string rodaExe) =>
            JsonNode.Parse(p.State.LinesText(rodaExe)) as JsonObject ?? new JsonObject();

        /// <summary>Reads the file; null file or blank text is an empty object; throws on anything that is not a JSON object.</summary>
        private static JsonObject ReadJson(string fileText)
        {
            if (string.IsNullOrWhiteSpace(fileText)) return new JsonObject();
            var node = JsonNode.Parse(fileText, null, ReadOptions);
            return node as JsonObject ?? throw new JsonException("The file is not a JSON object.");
        }

        private static ConnectState JsonState(ClientProfile p, string fileText, string rodaExe)
        {
            JsonObject file;
            try { file = ReadJson(fileText); }
            catch (JsonException) { return ConnectState.Unreadable; }
            JsonObject ours = Ours(p, rodaExe);
            int wanted = 0, present = 0, oursAny = 0;
            CountJson(ours, file, p.Id, ref wanted, ref present, ref oursAny);
            if (wanted > 0 && present == wanted && oursAny == present) return ConnectState.Connected;
            if (present > 0 || oursAny > 0) return ConnectState.Partly;
            return ConnectState.NotConnected;
        }

        // wanted: Roda's array entries; present: those found exactly; oursAny: entries in the file that are Roda's
        private static void CountJson(JsonNode ours, JsonNode file, string id, ref int wanted, ref int present, ref int oursAny)
        {
            if (ours is JsonObject o)
            {
                foreach (var kv in o)
                    CountJson(kv.Value, (file as JsonObject)?[kv.Key], id, ref wanted, ref present, ref oursAny);
            }
            else if (ours is JsonArray a)
            {
                var fileArray = file as JsonArray;
                foreach (var entry in a)
                {
                    wanted++;
                    if (fileArray != null && fileArray.Any(e => JsonNode.DeepEquals(e, entry))) present++;
                }
                if (fileArray != null) oursAny += fileArray.Count(e => IsOurs(e?.ToJsonString(), id));
            }
        }

        private static ConnectPlan JsonChange(ClientProfile p, string fileText, string rodaExe, bool connect)
        {
            var plan = new ConnectPlan { Before = fileText ?? "" };
            JsonObject file;
            try { file = ReadJson(fileText); }
            catch (JsonException ex)
            {
                plan.After = plan.Before;
                plan.Refusal = "Roda cannot read the file as plain JSON (" + ex.Message + "). Nothing was changed; add the lines by hand with Copy.";
                return plan;
            }
            JsonObject before = (JsonObject)file.DeepClone();
            JsonObject ours = Ours(p, rodaExe);
            RemoveOurs(ours, file, p.Id);
            if (connect) Merge(ours, file);

            if (JsonNode.DeepEquals(before, file))
            {
                plan.After = plan.Before;
                plan.Changes = false;
                return plan;
            }
            string nl = Newline(fileText);
            plan.After = file.ToJsonString(WriteOptions).Replace("\r\n", "\n").Replace("\n", nl) + nl;
            plan.Changes = true;
            return plan;
        }

        // Adds Roda's object into the file's: objects key by key, arrays get Roda's entries at the end.
        private static void Merge(JsonObject ours, JsonObject file)
        {
            foreach (var kv in ours)
            {
                JsonNode have = file[kv.Key];
                if (have == null)
                {
                    file[kv.Key] = kv.Value?.DeepClone();
                }
                else if (kv.Value is JsonObject oo && have is JsonObject ho)
                {
                    Merge(oo, ho);
                }
                else if (kv.Value is JsonArray oa && have is JsonArray ha)
                {
                    foreach (var entry in oa)
                        if (!ha.Any(e => JsonNode.DeepEquals(e, entry))) ha.Add(entry?.DeepClone());
                }
                // a plain value the user set is left as it is
            }
        }

        // Takes Roda's entries out of every array Roda's object names; arrays and objects left empty go too.
        private static void RemoveOurs(JsonObject ours, JsonObject file, string id)
        {
            foreach (var kv in ours)
            {
                JsonNode have = file[kv.Key];
                if (kv.Value is JsonObject oo && have is JsonObject ho)
                {
                    RemoveOurs(oo, ho, id);
                    if (ho.Count == 0) file.Remove(kv.Key);
                }
                else if (kv.Value is JsonArray oa && have is JsonArray ha)
                {
                    for (int i = ha.Count - 1; i >= 0; i--)
                        if (oa.Any(e => JsonNode.DeepEquals(e, ha[i])) || IsOurs(ha[i]?.ToJsonString(), id)) ha.RemoveAt(i);
                    if (ha.Count == 0) file.Remove(kv.Key);
                }
            }
        }

        // ---------------- TOML ----------------

        /// <summary>The top-level "notify" lines (before the first [table]), by line index.</summary>
        private static List<int> NotifyLines(string[] lines)
        {
            var found = new List<int>();
            for (int i = 0; i < lines.Length; i++)
            {
                string t = lines[i].TrimStart();
                if (t.StartsWith("[", StringComparison.Ordinal)) break;
                if (t.StartsWith("notify", StringComparison.Ordinal))
                {
                    string rest = t.Substring(6).TrimStart();
                    if (rest.StartsWith("=", StringComparison.Ordinal)) found.Add(i);
                }
            }
            return found;
        }

        private static string[] SplitLines(string text) =>
            string.IsNullOrEmpty(text) ? new string[0] : text.Replace("\r\n", "\n").Split('\n');

        private static ConnectState TomlState(ClientProfile p, string fileText, string rodaExe)
        {
            string line = p.State.LinesText(rodaExe).Trim();
            string[] lines = SplitLines(fileText);
            var notify = NotifyLines(lines);
            if (notify.Any(i => lines[i].Trim() == line)) return ConnectState.Connected;
            if (notify.Any(i => IsOurs(lines[i], p.Id))) return ConnectState.Partly;
            if (notify.Count > 0) return ConnectState.OtherNotify;
            return ConnectState.NotConnected;
        }

        private static ConnectPlan TomlConnect(ClientProfile p, string fileText, string rodaExe)
        {
            var plan = new ConnectPlan { Before = fileText ?? "", After = fileText ?? "" };
            string line = p.State.LinesText(rodaExe).Trim();
            string nl = Newline(fileText);
            var lines = SplitLines(fileText).ToList();
            var notify = NotifyLines(lines.ToArray());
            if (notify.Any(i => lines[i].Trim() == line)) return plan;   // already there
            var foreign = notify.Where(i => !IsOurs(lines[i], p.Id)).ToList();
            if (foreign.Count > 0)
            {
                plan.Refusal = $"The file already has a notify line (line {foreign[0] + 1}), and {p.Name} takes only one. Roda changed nothing: add Roda's command to that line by hand, or take that line out first.";
                return plan;
            }
            foreach (int i in notify.OrderByDescending(i => i)) lines.RemoveAt(i);   // Roda's old line (another path)
            // a top-level key must come before the first [table]: the very top is always right
            lines.Insert(0, line);
            if (lines.Count == 1) lines.Add("");   // a new file ends with a newline
            plan.After = string.Join(nl, lines);
            plan.Changes = plan.After != plan.Before;
            return plan;
        }

        private static ConnectPlan TomlDisconnect(ClientProfile p, string fileText, string rodaExe)
        {
            var plan = new ConnectPlan { Before = fileText ?? "", After = fileText ?? "" };
            string line = p.State.LinesText(rodaExe).Trim();
            var lines = SplitLines(fileText).ToList();
            var ours = NotifyLines(lines.ToArray()).Where(i => lines[i].Trim() == line || IsOurs(lines[i], p.Id)).OrderByDescending(i => i).ToList();
            if (ours.Count == 0) return plan;
            foreach (int i in ours) lines.RemoveAt(i);
            plan.After = string.Join(Newline(fileText), lines);
            plan.Changes = true;
            return plan;
        }
    }

    /// <summary>A line-by-line difference, for showing what Connect or Disconnect changes.</summary>
    public static class LineDiff
    {
        public enum Kind { Same, Added, Removed }

        public readonly struct Line
        {
            public Line(Kind kind, string text) { What = kind; Text = text; }
            public Kind What { get; }
            public string Text { get; }
            public override string ToString() => (What == Kind.Added ? "+ " : What == Kind.Removed ? "- " : "  ") + Text;
        }

        public static List<Line> Compute(string before, string after)
        {
            string[] a = Split(before), b = Split(after);
            int n = a.Length, m = b.Length;
            var lcs = new int[n + 1, m + 1];
            for (int i = n - 1; i >= 0; i--)
                for (int j = m - 1; j >= 0; j--)
                    lcs[i, j] = a[i] == b[j] ? lcs[i + 1, j + 1] + 1 : Math.Max(lcs[i + 1, j], lcs[i, j + 1]);
            var result = new List<Line>();
            int x = 0, y = 0;
            while (x < n && y < m)
            {
                if (a[x] == b[y]) { result.Add(new Line(Kind.Same, a[x])); x++; y++; }
                else if (lcs[x + 1, y] >= lcs[x, y + 1]) { result.Add(new Line(Kind.Removed, a[x])); x++; }
                else { result.Add(new Line(Kind.Added, b[y])); y++; }
            }
            while (x < n) result.Add(new Line(Kind.Removed, a[x++]));
            while (y < m) result.Add(new Line(Kind.Added, b[y++]));
            return result;
        }

        private static string[] Split(string text)
        {
            if (string.IsNullOrEmpty(text)) return new string[0];
            var lines = text.Replace("\r\n", "\n").Split('\n').ToList();
            if (lines.Count > 0 && lines[lines.Count - 1] == "") lines.RemoveAt(lines.Count - 1);
            return lines.ToArray();
        }

        public static string ToText(IEnumerable<Line> lines)
        {
            var sb = new StringBuilder();
            foreach (var l in lines) sb.AppendLine(l.ToString());
            return sb.ToString();
        }
    }
}
