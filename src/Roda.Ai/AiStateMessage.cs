// Roda addition (new file, 7 Dec 2026, 1977A). Licensed under the Apache License 2.0.
// The session-state message: "Roda.exe /ai-state <session> <state> [client=<id>] [name=<text>] [cwd=<folder>]".
//   <state>    working | waiting | done | ended   (ended takes the session off the menu bar)
//   <session>  any id the client gives its session; "-" reads it from the hook's JSON on standard input (Claude Code
//              and Gemini CLI give "session_id" and "cwd" there), or from a JSON argument at the end of the command line
//              (Codex CLI's notify adds one, with "thread-id" and "cwd").
// Roda.exe /ai-state finds the window the session runs in (the terminal or app that ran the hook) and sends the message
// to the running Roda over a pipe of its own that only listens for these messages (not the control channel, 1804A).

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Roda.Ai
{
    public enum AiState { Working, Waiting, Done, Ended }

    public sealed class AiStateMessage
    {
        [JsonPropertyName("session")] public string Session { get; set; }
        [JsonPropertyName("state")] public AiState State { get; set; }
        [JsonPropertyName("client")] public string Client { get; set; }
        [JsonPropertyName("name")] public string Name { get; set; }
        [JsonPropertyName("cwd")] public string Cwd { get; set; }
        /// <summary>The top-level window the session runs in, found by Roda.exe /ai-state (0 when none was found).</summary>
        [JsonPropertyName("hwnd")] public long Hwnd { get; set; }
        /// <summary>The process that owns that window.</summary>
        [JsonPropertyName("pid")] public int Pid { get; set; }

        public const int MaxLength = 200;   // ids, names and folders are cut to this many characters

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };

        public string ToJson() => JsonSerializer.Serialize(this, Json);

        /// <summary>Reads a message line from the pipe; throws FormatException when it is not one.</summary>
        public static AiStateMessage FromJson(string line)
        {
            AiStateMessage m;
            try { m = JsonSerializer.Deserialize<AiStateMessage>(line ?? "", Json); }
            catch (JsonException ex) { throw new FormatException("Not an AI state message: " + ex.Message, ex); }
            if (m == null || string.IsNullOrWhiteSpace(m.Session)) throw new FormatException("Not an AI state message: no session.");
            m.Session = Cut(m.Session);
            m.Client = Cut(m.Client);
            m.Name = Cut(m.Name);
            m.Cwd = Cut(m.Cwd);
            return m;
        }

        public static bool TryParseState(string word, out AiState state)
        {
            state = AiState.Working;
            switch ((word ?? "").Trim().ToLowerInvariant())
            {
                case "working": case "busy": state = AiState.Working; return true;
                case "waiting": case "wait": state = AiState.Waiting; return true;
                case "done": case "idle": state = AiState.Done; return true;
                case "ended": case "end": case "gone": state = AiState.Ended; return true;
                default: return false;
            }
        }

        public const string Usage = "Usage: Roda.exe /ai-state <session|-> <working|waiting|done|ended> [client=<id>] [name=<text>] [cwd=<folder>]";

        /// <summary>Reads the words after /ai-state. readStdin gives the hook's JSON when the session is "-" (null when
        /// there is none). Throws FormatException with a line for the terminal when the words are not a message.</summary>
        public static AiStateMessage FromArgs(IReadOnlyList<string> words, Func<string> readStdin)
        {
            var plain = new List<string>();
            var named = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            JsonElement? trailingJson = null;
            foreach (string w in words)
            {
                string t = w?.Trim() ?? "";
                if (t.StartsWith("{", StringComparison.Ordinal))
                {
                    try { using var d = JsonDocument.Parse(t); trailingJson = d.RootElement.Clone(); }
                    catch (JsonException) { }
                    continue;
                }
                int eq = t.IndexOf('=');
                if (eq > 0) named[t.Substring(0, eq)] = t.Substring(eq + 1);
                else if (t.Length > 0) plain.Add(t);
            }
            if (plain.Count < 2) throw new FormatException(Usage);
            if (!TryParseState(plain[1], out AiState state)) throw new FormatException($"Unknown state \"{plain[1]}\". " + Usage);

            var m = new AiStateMessage { Session = plain[0], State = state };
            named.TryGetValue("client", out string client); m.Client = client;
            named.TryGetValue("name", out string name); m.Name = name;
            named.TryGetValue("cwd", out string cwd); m.Cwd = cwd;

            if (m.Session == "-")
            {
                m.Session = null;
                JsonElement? hook = trailingJson;
                if (hook == null)
                {
                    string text = null;
                    try { text = readStdin?.Invoke(); } catch (IOException) { }
                    if (!string.IsNullOrWhiteSpace(text))
                        try { using var d = JsonDocument.Parse(text); hook = d.RootElement.Clone(); } catch (JsonException) { }
                }
                if (hook is JsonElement h && h.ValueKind == JsonValueKind.Object)
                {
                    m.Session = Str(h, "session_id") ?? Str(h, "sessionId") ?? Str(h, "thread-id") ?? Str(h, "thread_id") ?? Str(h, "conversationId");   // the last: agy
                    m.Cwd ??= Str(h, "cwd");
                }
                if (string.IsNullOrWhiteSpace(m.Session))
                    throw new FormatException("The session is \"-\" but no session id came with the hook (session_id or thread-id).");
            }
            m.Session = Cut(m.Session);
            m.Client = Cut(m.Client);
            m.Name = Cut(m.Name);
            m.Cwd = Cut(m.Cwd);
            return m;
        }

        private static string Str(JsonElement e, string name) =>
            e.TryGetProperty(name, out JsonElement v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static string Cut(string s) =>
            s == null ? null : (s.Length > MaxLength ? s.Substring(0, MaxLength) : s).Trim();
    }
}
