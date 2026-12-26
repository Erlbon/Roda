// Roda addition (new file, 7 Dec 2026, 1985C, 1988A). Licensed under the Apache License 2.0.
// A client profile: one small JSON file per program, saying how Roda recognises its windows, what it takes when
// something is sent to it, and how it reports its state. The format is written up in docs/ai-client-profiles.md.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Roda.Ai
{
    /// <summary>What a client takes when something is sent to it (1981C).</summary>
    public enum SendTakes
    {
        /// <summary>A picture pasted into its window (apps).</summary>
        Picture,
        /// <summary>The path of a file, typed into its window (terminal tools); a picture is saved to a file first.</summary>
        Path,
        /// <summary>Nothing can be sent to it.</summary>
        None,
    }

    /// <summary>How a client reports its state (1977A).</summary>
    public enum StateReport
    {
        /// <summary>It shows no state (no hooks).</summary>
        None,
        /// <summary>Hooks in a settings file run "Roda.exe /ai-state" (Claude Code, Gemini CLI).</summary>
        Hooks,
        /// <summary>A notify program runs once a turn ends (Codex CLI's "notify"): done only.</summary>
        Notify,
        /// <summary>The state comes from Windows' media controls (playing, paused, the title): no settings file (1989A).</summary>
        Media,
    }

    public sealed class ProfileWindows
    {
        /// <summary>Program file names, without folder ("claude.exe").</summary>
        [JsonPropertyName("programs")] public List<string> Programs { get; set; } = new List<string>();

        /// <summary>App ids of Store apps or site apps, or a package family name ("Claude_pzs8sxrjxfjjc").</summary>
        [JsonPropertyName("appIds")] public List<string> AppIds { get; set; } = new List<string>();

        /// <summary>Web addresses a site app of the client opens ("gemini.google.com"): a window of that site installed as an app
        /// from Edge or Chrome, or made a web app in Roda, belongs to the client (1975B).</summary>
        [JsonPropertyName("sites")] public List<string> Sites { get; set; } = new List<string>();

        /// <summary>True for a tool that runs inside a terminal: its window is the terminal's, found from the state
        /// message (the terminal that ran the hook), not from a program file.</summary>
        [JsonPropertyName("terminal")] public bool Terminal { get; set; }
    }

    public sealed class ProfileState
    {
        [JsonPropertyName("report")] public StateReport Report { get; set; } = StateReport.None;

        /// <summary>The client's settings file the lines go into, with ~ for the user's folder.</summary>
        [JsonPropertyName("file")] public string File { get; set; }

        /// <summary>"json" or "toml": how the lines are merged into the file.</summary>
        [JsonPropertyName("format")] public string Format { get; set; }

        /// <summary>The lines Roda adds on "Connect" and takes out on "Disconnect": for a JSON settings file a JSON
        /// object merged into it, for a TOML file a string of lines. {roda} stands for the full path of Roda.exe,
        /// written with forward slashes (C:/Program Files/Roda/Roda.exe), which works in cmd, PowerShell and bash and
        /// needs no escaping in JSON or TOML.</summary>
        [JsonPropertyName("lines")] public JsonElement Lines { get; set; }

        /// <summary>The lines as text, with {roda} filled in, the way the settings page and its Copy button show them.</summary>
        public string LinesText(string rodaExe)
        {
            if (Lines.ValueKind == JsonValueKind.Undefined || Lines.ValueKind == JsonValueKind.Null) return "";
            string text = Lines.ValueKind == JsonValueKind.String
                ? Lines.GetString()
                : JsonSerializer.Serialize(Lines, new JsonSerializerOptions { WriteIndented = true });
            return text.Replace("{roda}", RodaPathForLines(rodaExe));
        }

        /// <summary>Roda.exe's path with forward slashes.</summary>
        public static string RodaPathForLines(string rodaExe) => (rodaExe ?? "Roda.exe").Replace('\\', '/');

        /// <summary>A short note for people reading the profile (what each hook means).</summary>
        [JsonPropertyName("note")] public string Note { get; set; }
    }

    public sealed class ClientProfile
    {
        /// <summary>Short id, lower case with dashes ("claude-code"); also the file's name.</summary>
        [JsonPropertyName("id")] public string Id { get; set; }

        [JsonPropertyName("name")] public string Name { get; set; }

        /// <summary>The feature desktop kind it belongs to (1988A): "ai" (also the Code room's tools) or "media".</summary>
        [JsonPropertyName("kind")] public string Kind { get; set; } = "ai";

        [JsonPropertyName("windows")] public ProfileWindows Windows { get; set; } = new ProfileWindows();

        [JsonPropertyName("takes")] public SendTakes Takes { get; set; } = SendTakes.Picture;

        [JsonPropertyName("state")] public ProfileState State { get; set; } = new ProfileState();

        /// <summary>Where the profile was read from (not in the file).</summary>
        [JsonIgnore] public string SourcePath { get; set; }

        public static readonly JsonSerializerOptions JsonOptions = new JsonSerializerOptions
        {
            PropertyNameCaseInsensitive = true,
            ReadCommentHandling = JsonCommentHandling.Skip,
            AllowTrailingCommas = true,
            WriteIndented = true,
            Converters = { new JsonStringEnumConverter(JsonNamingPolicy.CamelCase) },
        };

        /// <summary>Reads one profile; throws FormatException with the reason when it is not a usable profile.</summary>
        public static ClientProfile Parse(string json)
        {
            ClientProfile p;
            try { p = JsonSerializer.Deserialize<ClientProfile>(json, JsonOptions); }
            catch (JsonException ex) { throw new FormatException("Not a client profile: " + ex.Message, ex); }
            if (p == null) throw new FormatException("Not a client profile: empty.");
            if (string.IsNullOrWhiteSpace(p.Id) || !IsGoodId(p.Id)) throw new FormatException("The profile needs an \"id\" of lower-case letters, digits and dashes.");
            if (string.IsNullOrWhiteSpace(p.Name)) throw new FormatException($"Profile \"{p.Id}\" needs a \"name\".");
            p.Windows ??= new ProfileWindows();
            p.State ??= new ProfileState();
            p.Windows.Programs ??= new List<string>();
            p.Windows.AppIds ??= new List<string>();
            p.Windows.Sites ??= new List<string>();
            bool writesFile = p.State.Report == StateReport.Hooks || p.State.Report == StateReport.Notify;
            if (writesFile && string.IsNullOrWhiteSpace(p.State.File))
                throw new FormatException($"Profile \"{p.Id}\" reports state but names no settings \"file\".");
            if (writesFile)
            {
                string format = (p.State.Format ?? "").ToLowerInvariant();
                if (format == "json" && p.State.Lines.ValueKind != JsonValueKind.Object)
                    throw new FormatException($"Profile \"{p.Id}\": for a JSON settings file, \"lines\" must be a JSON object.");
                if (format == "toml" && p.State.Lines.ValueKind != JsonValueKind.String)
                    throw new FormatException($"Profile \"{p.Id}\": for a TOML settings file, \"lines\" must be a string.");
                if (format != "json" && format != "toml")
                    throw new FormatException($"Profile \"{p.Id}\": \"format\" must be \"json\" or \"toml\".");
            }
            return p;
        }

        public static bool IsGoodId(string id) =>
            !string.IsNullOrEmpty(id) && id.All(c => (c >= 'a' && c <= 'z') || (c >= '0' && c <= '9') || c == '-');

        /// <summary>True when a window of this program file (full path or name) or app id belongs to this client.</summary>
        public bool Matches(string programPath, string appId)
        {
            string file = string.IsNullOrEmpty(programPath) ? null : System.IO.Path.GetFileName(programPath);
            if (file != null && Windows.Programs.Any(p => p.Equals(file, StringComparison.OrdinalIgnoreCase))) return true;
            if (!string.IsNullOrEmpty(appId))
                foreach (string id in Windows.AppIds)
                {
                    if (appId.Equals(id, StringComparison.OrdinalIgnoreCase)) return true;
                    // a package family name matches every app of the package ("Claude_pzs8sxrjxfjjc!Claude")
                    if (!id.Contains('!') && appId.StartsWith(id + "!", StringComparison.OrdinalIgnoreCase)) return true;
                }
            return Roda.Common.SiteApps.Matches(appId, Windows.Sites);
        }
    }
}
