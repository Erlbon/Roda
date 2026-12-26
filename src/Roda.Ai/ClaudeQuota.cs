// Roda addition (new file, 12 Dec 2026; card 2751A, the owner's answer A of 12 Dec 2026). Licensed under the Apache License 2.0.
// The Code room's quota strip reads the quota file that Spoke-Struo's Claude Code adapter writes
// (github.com/Erlbon/Spoke-Struo, dispatcher/adapters/claude-statusline.ps1): the 5-hour and the weekly limit of the
// account the terminal "claude" command is signed in to, taken from Claude Code's status-line feed. The file is
//   %USERPROFILE%\.spoke-struo\quota\claude-code-cli.json   (the folder STRUO_HOME replaces)
//   { "schema": 1, "label": "Claude Code CLI (Max)", "plan": "Max", "writtenAt": "<ISO 8601 with offset>",
//     "fiveHour": { "usedPercent": 45, "resetsAt": "<ISO 8601>" }, "sevenDay": { ... } }
// Never a guessed number: no file, an unreadable file or an unknown format is "unknown"; a window whose reset time has
// passed since the file was written shows no number (the old one says nothing about the new window); a number is
// always shown with the age of the file. Only a terminal Claude Code session runs the status line (measured
// 12 Dec 2026), so the file is as fresh as the last one. Pure logic, no WPF: tests in Roda.Ai.Tests.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text.Json;

namespace Roda.Ai
{
    public enum QuotaState { Unknown, Ok }

    /// <summary>One limit window: the percent used, or null when the window has reset since the file was written.</summary>
    public sealed class QuotaWindow
    {
        public double? UsedPercent { get; set; }
        public DateTimeOffset? ResetsAt { get; set; }
        public bool ResetPassed { get; set; }
    }

    public sealed class QuotaReading
    {
        public QuotaState State { get; set; } = QuotaState.Unknown;
        public string Label { get; set; } = "Claude Code CLI";
        public string Plan { get; set; }
        public DateTimeOffset? WrittenAt { get; set; }
        public TimeSpan Age { get; set; }
        public QuotaWindow FiveHour { get; set; }
        public QuotaWindow SevenDay { get; set; }

        /// <summary>Why the state is unknown (for the hover box).</summary>
        public string Note { get; set; } = "";

        /// <summary>A reading older than an hour is drawn dim: the numbers may have moved a lot since.</summary>
        public bool IsStale => State == QuotaState.Ok && Age > StaleAfter;

        public static readonly TimeSpan StaleAfter = TimeSpan.FromHours(1);
    }

    public static class ClaudeQuota
    {
        /// <summary>The quota file's place: STRUO_HOME if set, else the user's profile (not AppData). The source is the file's
        /// name: claude-code-cli, or agy-gemini and agy-claude, which the dispatcher writes from `agy usage --json` (card 3006A,
        /// the same format, so <see cref="Read"/> reads all three).</summary>
        public static string DefaultPath(string source = "claude-code-cli")
        {
            string home = Environment.GetEnvironmentVariable("STRUO_HOME");
            if (string.IsNullOrWhiteSpace(home))
                home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".spoke-struo");
            return Path.Combine(home, "quota", source + ".json");
        }

        public static QuotaReading Read(string path = null, DateTimeOffset? now = null)
        {
            path ??= DefaultPath();
            DateTimeOffset at = now ?? DateTimeOffset.Now;
            var r = new QuotaReading();
            string text;
            try
            {
                if (!File.Exists(path)) { r.Note = "No quota file yet: a Claude Code terminal session writes it."; return r; }
                text = File.ReadAllText(path);
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { r.Note = "The quota file cannot be read."; return r; }
            try
            {
                using JsonDocument doc = JsonDocument.Parse(text);
                JsonElement root = doc.RootElement;
                if (root.ValueKind != JsonValueKind.Object || !root.TryGetProperty("schema", out JsonElement schema)
                    || schema.ValueKind != JsonValueKind.Number || schema.GetInt32() != 1)
                { r.Note = "The quota file has an unknown format."; return r; }
                if (!root.TryGetProperty("writtenAt", out JsonElement w) || w.ValueKind != JsonValueKind.String
                    || !DateTimeOffset.TryParse(w.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset written))
                { r.Note = "The quota file has no usable time."; return r; }
                r.State = QuotaState.Ok;
                r.WrittenAt = written;
                r.Age = at - written < TimeSpan.Zero ? TimeSpan.Zero : at - written;
                if (root.TryGetProperty("label", out JsonElement l) && l.ValueKind == JsonValueKind.String && !string.IsNullOrWhiteSpace(l.GetString())) r.Label = l.GetString();
                if (root.TryGetProperty("plan", out JsonElement p) && p.ValueKind == JsonValueKind.String) r.Plan = p.GetString();
                r.FiveHour = Window(root, "fiveHour", at);
                r.SevenDay = Window(root, "sevenDay", at);
                return r;
            }
            catch (Exception ex) when (ex is JsonException || ex is InvalidOperationException || ex is FormatException)
            {
                r.State = QuotaState.Unknown;
                r.Note = "The quota file cannot be read.";
                return r;
            }
        }

        private static QuotaWindow Window(JsonElement root, string name, DateTimeOffset now)
        {
            if (!root.TryGetProperty(name, out JsonElement w) || w.ValueKind != JsonValueKind.Object) return null;
            var win = new QuotaWindow();
            if (w.TryGetProperty("resetsAt", out JsonElement ra) && ra.ValueKind == JsonValueKind.String
                && DateTimeOffset.TryParse(ra.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTimeOffset reset))
            {
                win.ResetsAt = reset;
                if (now >= reset) win.ResetPassed = true;
            }
            if (!win.ResetPassed && w.TryGetProperty("usedPercent", out JsonElement up) && up.ValueKind == JsonValueKind.Number)
                win.UsedPercent = up.GetDouble();
            return win;
        }
    }

    /// <summary>The words of the strip: percent, age, reset time and the hover box's lines.</summary>
    public static class QuotaText
    {
        /// <summary>"45%", or "-" for a window with no number.</summary>
        public static string Percent(QuotaWindow w) =>
            w?.UsedPercent == null ? "-" : Math.Round(w.UsedPercent.Value, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) + "%";

        // Every text below is a whole English sentence with {0}-style holes, as texts.json keeps them, so Roda's
        // translation (AutoTranslate) finds each one as it is shown.

        /// <summary>The strip's age note: "read just now", "read 12 min ago", "read 3 h ago", "read 2 days ago".</summary>
        public static string AgeNote(TimeSpan age)
        {
            if (age < TimeSpan.FromMinutes(1)) return "read just now";
            if (age < TimeSpan.FromHours(1)) return $"read {(int)age.TotalMinutes} min ago";
            if (age < TimeSpan.FromDays(1)) return $"read {(int)age.TotalHours} h ago";
            int days = (int)age.TotalDays;
            return days == 1 ? $"read {days} day ago" : $"read {days} days ago";
        }

        /// <summary>The hover box's last line: "Read 12 min ago, from a terminal session".</summary>
        public static string ReadLine(TimeSpan age)
        {
            if (age < TimeSpan.FromMinutes(1)) return "Read just now, from a terminal session";
            if (age < TimeSpan.FromHours(1)) return $"Read {(int)age.TotalMinutes} min ago, from a terminal session";
            if (age < TimeSpan.FromDays(1)) return $"Read {(int)age.TotalHours} h ago, from a terminal session";
            int days = (int)age.TotalDays;
            return days == 1 ? $"Read {days} day ago, from a terminal session" : $"Read {days} days ago, from a terminal session";
        }

        /// <summary>The reset time in local time: "01:40" when it is within a day, else "Thu 17 Dec 23:00".</summary>
        public static string Reset(DateTimeOffset resetsAt, DateTimeOffset now)
        {
            DateTimeOffset local = resetsAt.ToLocalTime();
            bool soon = resetsAt - now < TimeSpan.FromHours(24);
            return local.ToString(soon ? "HH:mm" : "ddd d MMM HH:mm", CultureInfo.InvariantCulture);
        }

        private static string WindowLine(bool week, QuotaWindow w, DateTimeOffset now, bool terminal)
        {
            if (w == null) return week ? "Week: not reported" : "5-hour: not reported";
            if (w.ResetPassed)
            {
                if (!terminal) return week ? "Week: reset since the last reading, no number until the next reading" : "5-hour: reset since the last reading, no number until the next reading";
                return week ? "Week: reset since the last reading, no number until a terminal session reports"
                            : "5-hour: reset since the last reading, no number until a terminal session reports";
            }
            string used = Percent(w);
            if (w.ResetsAt == null) return week ? $"Week: {used} used" : $"5-hour: {used} used";
            string reset = Reset(w.ResetsAt.Value, now);
            return week ? $"Week: {used} used, resets {reset}" : $"5-hour: {used} used, resets {reset}";
        }

        /// <summary>The hover box: the label, the two windows, and how old the numbers are (or why there are none).
        /// <paramref name="terminal"/> false is a reading the dispatcher took itself (agy's), not a terminal session's.</summary>
        public static IReadOnlyList<string> HoverLines(QuotaReading r, DateTimeOffset now, bool terminal = true)
        {
            var lines = new List<string> { r.Label };
            if (r.State != QuotaState.Ok)
            {
                lines.Add("Quota unknown");
                if (!string.IsNullOrEmpty(r.Note)) lines.Add(r.Note);
                return lines;
            }
            lines.Add(WindowLine(false, r.FiveHour, now, terminal));
            lines.Add(WindowLine(true, r.SevenDay, now, terminal));
            lines.Add(terminal ? ReadLine(r.Age) : AgeNote(r.Age));
            return lines;
        }
    }
}
