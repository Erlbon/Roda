// Roda addition (new file, 12 Dec 2026; card 2754B, the owner's choice "A, Jobs button" of 12 Dec 2026). Licensed under the Apache License 2.0.
// The Code room's Jobs list reads the queue of Spoke-Struo's job dispatcher (github.com/Erlbon/Spoke-Struo, dispatcher/):
//   %USERPROFILE%\.spoke-struo\dispatcher\   (the folder STRUO_HOME replaces)
//     queue\<id>.json     a job that has not started; "needsAllow" with no "allowedAt" = waiting for Allow
//     running\<id>.json   a job that has started
//     done\<id>.json      a job that has ended: state done, failed, cancelled or lost, "endedAt"
//     logs\<id>.result.txt the answer of a Claude Code job
//     heartbeat.txt       the first line is the time of the dispatcher's last check (it checks every minute)
// Allow sets "allowedAt" in the job's file; Cancel moves a job that has not started to done\ as "cancelled". Both do what
// the dispatcher's allow-job.ps1 and cancel-job.ps1 do, so the buttons and the scripts can be used side by side.
// Nothing is guessed: no folder is "no dispatcher yet", a file that cannot be read is skipped. Pure logic, no WPF
// (but for Write, the window thread's way to the actions): tests in Roda.Ai.Tests.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Roda.Ai
{
    public enum JobState { Waiting, Queued, Running, Done, Failed, Cancelled, Lost }

    /// <summary>One job as the list shows it. Parts are whole English sentences ("Starts after 20:00") so the list can
    /// translate each; Prompt is the job's own text (never translated).</summary>
    public sealed class JobEntry
    {
        public string Id { get; set; }
        public string Name { get; set; }
        public string Agent { get; set; }
        public bool IsClaude { get; set; }
        /// <summary>An Antigravity CLI (agy) prompt job (card 3004A).</summary>
        public bool IsAgy { get; set; }
        public JobState State { get; set; }
        public List<string> Parts { get; set; } = new List<string>();
        public string Prompt { get; set; }
        public string Answer { get; set; }

        /// <summary>3008A-3010B: what the answer window shows: the whole answer of a finished agent job, the whole prompt, and when it ran.</summary>
        public string AnswerText { get; set; }
        public string FullPrompt { get; set; }
        public DateTime? Started { get; set; }
        public DateTime? Ended { get; set; }
        public DateTime? Created { get; set; }
        /// <summary>A lost or failed job whose file still says what to run: the list offers Run again (card 2984C).</summary>
        public bool CanRerun { get; set; }
        /// <summary>A running job that waits for the user: the site whose check they must finish (Spoke-Struo's web tool); null = it does not wait.</summary>
        public string WaitingForSite { get; set; }
        /// <summary>A finished Claude Code job's session, for Continue in Spoke-Compitum; null when there is none to continue.</summary>
        public string SessionId { get; set; }
        /// <summary>The folder that session ran in: Claude Code can continue it only from there.</summary>
        public string SessionFolder { get; set; }
    }

    public enum JobStart { NextCheck, After, FileAppears }

    public enum JobQuotaLimit { None, FiveHour, WaitForReset }

    public enum JobTool { ClaudeCode, Agy }

    /// <summary>What the Jobs list's New job form asks for (card 2752B and the Code room's job form, 12 Dec 2026).</summary>
    public sealed class NewJob
    {
        public string Name { get; set; }
        public string Prompt { get; set; }
        public string WorkDir { get; set; }
        /// <summary>The agent that runs the prompt (card 3004A).</summary>
        public JobTool Tool { get; set; }
        /// <summary>A claude --model value ("haiku", "sonnet", "opus") or an agy model slug ("claude-sonnet-5-5-low"); empty = the tool's own default.</summary>
        public string Model { get; set; }
        /// <summary>agy's --mode: accept-edits, auto or plan; empty = agy's own setting (card 3005C).</summary>
        public string AgyMode { get; set; }
        /// <summary>agy's --dangerously-skip-permissions: every tool call is approved. Replaces <see cref="AgyMode"/> (card 3005C).</summary>
        public bool ApproveEverything { get; set; }
        public JobStart Start { get; set; }
        public DateTime At { get; set; }
        public string FilePath { get; set; }
        public JobQuotaLimit Limit { get; set; }
        public int FiveHourPercent { get; set; }
        public int? WeekPercent { get; set; }
        /// <summary>Minutes the dispatcher lets the job run before it stops it (card 2982B); null = never (written as 0).</summary>
        public int? TimeLimitMinutes { get; set; }
        /// <summary>The form's "Allow it to start" box: the user's OK, so the job need not wait for Allow.</summary>
        public bool AllowNow { get; set; }
        /// <summary>The job may read public web pages with Spoke-Struo's web tool.</summary>
        public bool AllowWeb { get; set; }
    }

    public sealed class JobQueueSnapshot
    {
        public bool FolderMissing { get; set; }
        public DateTime? Heartbeat { get; set; }
        public bool DispatcherRunning { get; set; }
        public List<JobEntry> Waiting { get; } = new List<JobEntry>();
        public List<JobEntry> Queued { get; } = new List<JobEntry>();
        public List<JobEntry> Running { get; } = new List<JobEntry>();
        public List<JobEntry> Today { get; } = new List<JobEntry>();
        public int Count => Waiting.Count + Queued.Count + Running.Count + Today.Count;
    }

    public static class JobQueue
    {
        /// <summary>The dispatcher's data folder; STRUO_HOME replaces %USERPROFILE%\.spoke-struo.</summary>
        public static string DefaultRoot()
        {
            string home = Environment.GetEnvironmentVariable("STRUO_HOME");
            if (string.IsNullOrWhiteSpace(home))
                home = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), ".spoke-struo");
            return Path.Combine(home, "dispatcher");
        }

        /// <summary>The dispatcher checks every minute; three minutes without a heartbeat means it is not running.</summary>
        public static readonly TimeSpan HeartbeatLimit = TimeSpan.FromMinutes(3);

        public const int TodayLimit = 5;

        /// <summary>Raised on the window thread when a write Roda made (<see cref="Write"/>) has come back, so every
        /// place that shows the queue agrees (4262A).</summary>
        public static event Action Changed;

        /// <summary>What a click asks of the queue (<see cref="Allow"/>, <see cref="Cancel"/>, <see cref="Enqueue"/>,
        /// <see cref="Rerun"/>) is made through this, on the window thread: the dispatcher's folder can lie on a drive
        /// that does not answer, so the write runs on another thread, in its turn (2 Jan 2027). The window thread gets
        /// the answer, or what the write threw, and then <see cref="Changed"/>.</summary>
        public static void Write<T>(Roda.Common.DriveRead drive, Func<T> write, Action<T> done, Action<Exception> failed) =>
            drive.InTurn(write, answer => { done(answer); Changed?.Invoke(); }, ex => { failed(ex); Changed?.Invoke(); });

        /// <summary>4262A: only the jobs that wait for Allow, oldest first.</summary>
        public static List<JobEntry> Waiting(string root)
        {
            List<JobEntry> waiting = Entries(Path.Combine(root, "queue"), root).Where(e => e.State == JobState.Waiting).ToList();
            waiting.Sort(ByCreated);
            return waiting;
        }

        public static JobQueueSnapshot Read(string root, DateTime now)
        {
            var s = new JobQueueSnapshot();
            if (!Directory.Exists(root)) { s.FolderMissing = true; return s; }

            s.Heartbeat = ReadHeartbeat(Path.Combine(root, "heartbeat.txt"));
            s.DispatcherRunning = s.Heartbeat != null && now - s.Heartbeat.Value < HeartbeatLimit && now - s.Heartbeat.Value > TimeSpan.FromMinutes(-1);

            foreach (JobEntry e in Entries(Path.Combine(root, "queue"), root))
                (e.State == JobState.Waiting ? s.Waiting : s.Queued).Add(e);
            foreach (JobEntry e in Entries(Path.Combine(root, "running"), root)) s.Running.Add(e);
            foreach (JobEntry e in Entries(Path.Combine(root, "done"), root))
                if (e.Ended != null && e.Ended.Value.Date == now.Date) s.Today.Add(e);

            s.Waiting.Sort(ByCreated);
            s.Queued.Sort(ByCreated);
            s.Running.Sort(ByCreated);
            s.Today.Sort((a, b) => Nullable.Compare(b.Ended, a.Ended));
            if (s.Today.Count > TodayLimit) s.Today.RemoveRange(TodayLimit, s.Today.Count - TodayLimit);
            return s;
        }

        private static int ByCreated(JobEntry a, JobEntry b) => string.CompareOrdinal(a.Id, b.Id);

        private static DateTime? ReadHeartbeat(string path)
        {
            try
            {
                if (!File.Exists(path)) return null;
                string first = File.ReadLines(path).FirstOrDefault();
                return Time(first);
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static DateTime? Time(string text) =>
            DateTime.TryParseExact(text?.Trim(), "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime t) ? t : (DateTime?)null;

        private static IEnumerable<JobEntry> Entries(string folder, string root)
        {
            if (!Directory.Exists(folder)) yield break;
            bool queue = Path.GetFileName(folder) == "queue", running = Path.GetFileName(folder) == "running";
            foreach (string file in Directory.EnumerateFiles(folder, "*.json"))
            {
                JobEntry e = null;
                try { e = Parse(File.ReadAllText(file, Encoding.UTF8), queue, running, root); }
                catch (IOException) { }
                catch (UnauthorizedAccessException) { }
                catch (JsonException) { }
                if (e != null) yield return e;
            }
        }

        /// <summary>One job file; null when it is not a usable job. The folder says which list it is in.</summary>
        public static JobEntry Parse(string json, bool inQueue, bool inRunning, string root)
        {
            if (!(JsonNode.Parse(json) is JsonObject n)) return null;
            string id = Str(n["id"]);
            if (!SafeId(id)) return null;
            string agent = Str(n["agent"]) ?? "script";
            bool claude = agent == "claude-code", agy = agent == "agy";
            JsonNode action = n["action"];

            var e = new JobEntry { Id = id, Agent = agent, IsClaude = claude, IsAgy = agy, Name = NameOf(id), Created = Time(Str(n["createdAt"])) };

            bool needsAllow = n["needsAllow"] is JsonValue nv && nv.TryGetValue(out bool b) && b;
            if (inQueue) e.State = needsAllow && string.IsNullOrEmpty(Str(n["allowedAt"])) ? JobState.Waiting : JobState.Queued;
            else if (inRunning) e.State = JobState.Running;
            else
            {
                switch (Str(n["state"]))
                {
                    case "done": e.State = JobState.Done; break;
                    case "cancelled": e.State = JobState.Cancelled; break;
                    case "lost": e.State = JobState.Lost; break;
                    default: e.State = JobState.Failed; break;
                }
                e.Ended = Time(Str(n["endedAt"]));
                e.Started = Time(Str(n["startedAt"]));
                e.CanRerun = (e.State == JobState.Lost || e.State == JobState.Failed) && Str(action?["command"]) != null;
            }

            if (claude || agy)
            {
                string model = ModelOf(action?["args"]);
                e.Parts.Add(claude ? (model == null ? "Claude Code" : $"Claude Code, {model}") : (model == null ? "Antigravity CLI" : $"Antigravity CLI, {model}"));
                e.FullPrompt = Str(action?["stdin"]);
                e.Prompt = Shorten(e.FullPrompt, 90);
            }
            else e.Parts.Add("Script");

            if (inQueue)
            {
                e.Parts.Add(Condition(n["condition"]));
                AddQuotaParts(e.Parts, n);
                if (n["allowWeb"] is JsonValue web && web.TryGetValue(out bool mayRead) && mayRead) e.Parts.Add("May read public web pages");
            }
            else if (inRunning)
            {
                string since = ClockOf(Str(n["startedAt"]));
                e.Parts.Add($"Started {since}");
                // Spoke-Struo's web tool writes "waitingFor": { "reason": "check", "site": "loc.gov", "url": ..., "since": ... } while a page needs the user
                e.WaitingForSite = n["waitingFor"] is JsonObject w ? Str(w["site"]) : null;
                if (e.WaitingForSite != null) e.Parts.Insert(0, $"Waiting for you: finish the check at {e.WaitingForSite}");
            }
            else
            {
                string at = e.Ended?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "-";
                e.Parts.Add(e.State == JobState.Done ? $"Done {at}" : e.State == JobState.Cancelled ? $"Cancelled {at}" : e.State == JobState.Lost ? $"Lost {at}" : $"Failed {at}");
                JsonNode cost = n["result"]?["costUsd"];
                if (cost is JsonValue cv && cv.TryGetValue(out double usd) && usd > 0)
                    e.Parts.Add($"about {usd.ToString("0.000", CultureInfo.InvariantCulture)} US dollars");
                string note = Str(n["note"]);
                if (!string.IsNullOrEmpty(note) && e.State != JobState.Done && e.State != JobState.Cancelled) e.Answer = Shorten(note, 100);
                string folder = Str(n["result"]?["folder"]) ?? Str(action?["workdir"]);   // a job from before Struo 0.1.3 has no "folder"
                if (claude && !string.IsNullOrEmpty(folder) && Guid.TryParse(Str(n["result"]?["sessionId"]), out Guid session))
                {
                    e.SessionId = session.ToString();
                    e.SessionFolder = folder;
                }
                string rf = Str(n["result"]?["resultFile"]);
                if (e.State == JobState.Done && !string.IsNullOrEmpty(rf))
                {
                    e.AnswerText = ReadAnswer(root, rf);
                    e.Answer = Shorten(e.AnswerText, 100);
                }
            }
            return e;
        }

        // A job's quota limit and why the dispatcher holds it (card 2752B, Spoke-Struo's quota-limit.ps1):
        //   "quotaLimit": { "fiveHourMaxPercent": 80, "weekMaxPercent": 90, "waitForFiveHourReset": true }
        //   "quotaHold":  { "reason": "unknown"|"stale"|"over"|"reset", "window": "fiveHour"|"week", "used": 95, "max": 80, "resetsAt": "<ISO 8601>" }
        private static void AddQuotaParts(List<string> parts, JsonNode n)
        {
            JsonNode limit = n["quotaLimit"];
            if (limit is JsonObject)
            {
                string five = Number(limit["fiveHourMaxPercent"]), week = Number(limit["weekMaxPercent"]);
                if (five != null) parts.Add($"Limit: 5-hour at most {five}%");
                if (week != null) parts.Add($"Limit: week at most {week}%");
                if (limit["waitForFiveHourReset"] is JsonValue w && w.TryGetValue(out bool wait) && wait) parts.Add("Limit: waits for the 5-hour reset");
            }
            JsonNode hold = n["quotaHold"];
            if (!(hold is JsonObject)) return;
            string used = Number(hold["used"]), max = Number(hold["max"]);
            bool week2 = Str(hold["window"]) == "week";
            switch (Str(hold["reason"]))
            {
                case "unknown": parts.Add("Held: no quota reading yet"); break;
                case "stale": parts.Add("Held: the quota reading is more than an hour old"); break;
                case "over" when used != null && max != null:
                    parts.Add(week2 ? $"Held: week limit is at {used}%, above {max}%" : $"Held: 5-hour limit is at {used}%, above {max}%");
                    break;
                case "reset":
                    DateTimeOffset at;
                    string clock = DateTimeOffset.TryParse(Str(hold["resetsAt"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out at) ? at.ToLocalTime().ToString("HH:mm", CultureInfo.InvariantCulture) : "-";
                    parts.Add($"Held: waiting for the reset at {clock}");
                    break;
            }
        }

        /// <summary>A JSON number as plain text, rounded to a whole percent; null when it is not a number.</summary>
        private static string Number(JsonNode n) =>
            n is JsonValue v && v.TryGetValue(out double d) ? Math.Round(d, MidpointRounding.AwayFromZero).ToString("0", CultureInfo.InvariantCulture) : null;

        /// <summary>True when the full path is below the root. The separator matters: "root-evil" starts with "root" (card 3417).</summary>
        private static bool IsInside(string root, string full) =>
            full.StartsWith(Path.GetFullPath(root).TrimEnd(Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);

        private static string ReadAnswer(string root, string relative)
        {
            try
            {
                string full = Path.GetFullPath(Path.Combine(root, relative));
                if (!IsInside(root, full)) return null;   // never outside the dispatcher folder
                return File.Exists(full) ? File.ReadAllText(full, Encoding.UTF8) : null;
            }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static string ClockOf(string stamp) => Time(stamp)?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "-";

        private static string Condition(JsonNode c)
        {
            switch (Str(c?["type"]))
            {
                case "after": { DateTime? at = DateTime.TryParse(Str(c["at"]), CultureInfo.InvariantCulture, DateTimeStyles.None, out DateTime t) ? t : (DateTime?)null; return $"Starts after {at?.ToString("HH:mm", CultureInfo.InvariantCulture) ?? "-"}"; }
                case "fileExists": return $"Starts when {Path.GetFileName(Str(c["path"]) ?? "")} appears";
                case "processExited": return $"Starts when process {Str(c["pid"])} ends";
                default: return "Starts at the next check";
            }
        }

        private static string ModelOf(JsonNode args)
        {
            List<string> list = args is JsonArray a ? a.Select(Str).ToList() : args is JsonValue ? new List<string> { Str(args) } : new List<string>();
            int i = list.IndexOf("--model");
            return i >= 0 && i + 1 < list.Count ? list[i + 1] : null;
        }

        /// <summary>The name part of "20261212-184900-realrun".</summary>
        public static string NameOf(string id)
        {
            string[] p = id.Split(new[] { '-' }, 3);
            return p.Length == 3 && p[0].Length == 8 && p[1].Length == 6 ? p[2] : id;
        }

        /// <summary>An id is a file name: letters, digits, dot, dash, underscore, nothing else (never a path).</summary>
        public static bool SafeId(string id) =>
            !string.IsNullOrEmpty(id) && id.Length <= 120 && id.All(c => char.IsLetterOrDigit(c) || c == '-' || c == '_' || c == '.') && !id.StartsWith(".");

        private static string Str(JsonNode n) => n is JsonValue v && v.TryGetValue(out string s) ? s : n is JsonValue v2 ? v2.ToString() : null;

        /// <summary>The first line, cut to a length, with "..." when cut; null for an empty text.</summary>
        public static string Shorten(string text, int max)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string line = text.Trim().Split('\n')[0].Trim();
            return line.Length <= max ? line : line.Substring(0, max - 3).TrimEnd() + "...";
        }

        // ------------------------------------------------------------------------------------------- actions

        /// <summary>Allow: sets allowedAt in a queued job's file. False when the job is not in the queue any more
        /// (it started or was cancelled) or needs no Allow.</summary>
        public static bool Allow(string root, string id, DateTime now)
        {
            if (!SafeId(id)) return false;
            string path = Path.Combine(root, "queue", id + ".json");
            if (!File.Exists(path)) return false;
            JsonNode n = JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8));
            if (!(n["needsAllow"] is JsonValue nv && nv.TryGetValue(out bool b) && b)) return false;
            n["allowedAt"] = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            WriteAtomic(path, n);
            Log(root, "ALLOW " + id, now);
            return true;
        }

        /// <summary>Cancel: a job that has not started moves to done\ as "cancelled". False when it is not in the queue.</summary>
        public static bool Cancel(string root, string id, DateTime now)
        {
            if (!SafeId(id)) return false;
            string path = Path.Combine(root, "queue", id + ".json");
            if (!File.Exists(path)) return false;
            JsonNode n = JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8));
            string stamp = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            n["state"] = "cancelled";
            n["note"] = "cancelled before it started";
            n["endedAt"] = stamp;
            string done = Path.Combine(root, "done");
            Directory.CreateDirectory(done);
            WriteAtomic(Path.Combine(done, id + ".json"), n);
            File.Delete(path);
            Log(root, "CANCEL " + id, now);
            return true;
        }

        // ------------------------------------------------------------------------------------------- a new job

        /// <summary>The error to show for a New job form, as a whole English sentence; null when the job can be queued.
        /// The form is the boundary: <see cref="Enqueue"/> trusts what passed here.</summary>
        public static string Validate(NewJob j)
        {
            if (SafeName(j.Name).Length == 0) return "Enter a name for the job";
            if (string.IsNullOrWhiteSpace(j.Prompt)) return "Enter the prompt";
            if (!string.IsNullOrWhiteSpace(j.WorkDir) && !Directory.Exists(j.WorkDir.Trim())) return "That work folder does not exist";
            if (j.Start == JobStart.FileAppears && string.IsNullOrWhiteSpace(j.FilePath)) return "Enter the path of the file to wait for";
            if (j.Limit == JobQuotaLimit.FiveHour && !IsPercent(j.FiveHourPercent)) return "A limit must be a whole number from 0 to 100";
            if (j.WeekPercent != null && !IsPercent(j.WeekPercent.Value)) return "A limit must be a whole number from 0 to 100";
            if (j.TimeLimitMinutes != null && j.TimeLimitMinutes.Value < 1) return "The time limit must be a whole number of minutes";
            return null;
        }

        /// <summary>The values agy's --mode takes (read from `agy --help`, 13 Dec 2026); the form offers them in this order.</summary>
        public static readonly string[] AgyModes = { "auto", "accept-edits", "plan" };

        /// <summary>A whole number of minutes, 1 or more, typed in a box; null when it is not one.</summary>
        public static int? ParseMinutes(string text) =>
            int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int m) && m >= 1 ? m : (int?)null;

        private static bool IsPercent(int p) => p >= 0 && p <= 100;

        /// <summary>"20:00" as the next time that clock shows after now (today, or tomorrow when it has passed); null when
        /// the text is not a clock time.</summary>
        public static DateTime? NextClock(string text, DateTime now)
        {
            if (!TimeSpan.TryParseExact(text?.Trim(), new[] { "h\\:mm", "hh\\:mm" }, CultureInfo.InvariantCulture, out TimeSpan t) || t >= TimeSpan.FromDays(1)) return null;
            DateTime at = now.Date + t;
            return at > now ? at : at.AddDays(1);
        }

        /// <summary>A whole number from 0 to 100 typed in a box; null when it is not one.</summary>
        public static int? ParsePercent(string text) =>
            int.TryParse(text?.Trim(), NumberStyles.None, CultureInfo.InvariantCulture, out int p) && IsPercent(p) ? p : (int?)null;

        private static string SafeName(string name)
        {
            string s = new string((name ?? "").Trim().Replace(' ', '-').Where(c => char.IsLetterOrDigit(c) || c == '-' || c == '_').ToArray());
            return s.Length > 50 ? s.Substring(0, 50) : s;
        }

        /// <summary>Which of agy's quota files a job's limit reads: the Claude and GPT group for a claude-* model, else the Gemini
        /// group (agy's own default model is assumed to be a Gemini one). Spoke-Struo writes both, dispatcher/adapters/agy.ps1.</summary>
        public static string AgyQuotaSource(string model) =>
            model != null && model.Trim().StartsWith("claude-", StringComparison.OrdinalIgnoreCase) ? "agy-claude" : "agy-gemini";

        /// <summary>Queues a prompt job: the same file Spoke-Struo's enqueue-claude.ps1 or enqueue-agy.ps1 writes, so the
        /// dispatcher starts it like any other. With <see cref="NewJob.AllowNow"/> the file already carries allowedAt (the
        /// form's checkbox is the user's OK); without it the job waits for Allow. Returns the job's id.</summary>
        public static string Enqueue(string root, NewJob j, DateTime now)
        {
            string queue = Path.Combine(root, "queue");
            Directory.CreateDirectory(queue);
            string stamp = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            string id = NewId(queue, now, j.Name);

            JsonNode condition = null;
            if (j.Start == JobStart.After) condition = new JsonObject { ["type"] = "after", ["at"] = j.At.ToString("yyyy-MM-ddTHH:mm:ss", CultureInfo.InvariantCulture) };
            else if (j.Start == JobStart.FileAppears) condition = new JsonObject { ["type"] = "fileExists", ["path"] = j.FilePath.Trim() };

            bool agy = j.Tool == JobTool.Agy;
            var args = agy ? new JsonArray { "--input-format", "stream-json", "--output-format", "stream-json" } : new JsonArray { "-p", "--output-format", "json" };
            if (!string.IsNullOrWhiteSpace(j.Model)) { args.Add("--model"); args.Add(j.Model.Trim()); }
            if (agy && j.ApproveEverything) args.Add("--dangerously-skip-permissions");
            else if (agy && !string.IsNullOrEmpty(j.AgyMode)) { args.Add("--mode"); args.Add(j.AgyMode); }

            var job = new JsonObject
            {
                ["id"] = id,
                ["agent"] = agy ? "agy" : "claude-code",
                ["createdAt"] = stamp,
                ["needsAllow"] = true,
                ["allowedAt"] = j.AllowNow ? stamp : null,
                ["condition"] = condition,
                ["action"] = new JsonObject { ["command"] = agy ? "agy" : "claude", ["args"] = args, ["workdir"] = string.IsNullOrWhiteSpace(j.WorkDir) ? null : j.WorkDir.Trim(), ["stdin"] = j.Prompt },
            };
            if (j.Limit != JobQuotaLimit.None || j.WeekPercent != null)
            {
                var limit = new JsonObject { ["source"] = agy ? AgyQuotaSource(j.Model) : "claude-code-cli" };
                if (j.Limit == JobQuotaLimit.FiveHour) limit["fiveHourMaxPercent"] = j.FiveHourPercent;
                if (j.WeekPercent != null) limit["weekMaxPercent"] = j.WeekPercent.Value;
                if (j.Limit == JobQuotaLimit.WaitForReset) limit["waitForFiveHourReset"] = true;
                job["quotaLimit"] = limit;
            }
            job["timeLimitMinutes"] = j.TimeLimitMinutes ?? 0;
            if (j.AllowWeb) job["allowWeb"] = true;
            WriteAtomic(Path.Combine(queue, id + ".json"), job);
            Log(root, "NEW " + id, now);
            return id;
        }

        private static string NewId(string queue, DateTime now, string name)
        {
            string baseId = now.ToString("yyyyMMdd-HHmmss", CultureInfo.InvariantCulture) + "-" + SafeName(name), id = baseId;
            for (int n = 2; File.Exists(Path.Combine(queue, id + ".json")); n++) id = baseId + "-" + n;
            return id;
        }

        /// <summary>Run again (card 2984C): a lost or failed job goes back into the queue as a new job with the same command
        /// and prompt, due at the next check. An agent prompt waits for Allow again. Returns the new id; null when the job
        /// is not a lost or failed one in done\, or its file does not say what to run (an unreadable file).</summary>
        public static string Rerun(string root, string id, DateTime now)
        {
            if (!SafeId(id)) return null;
            string path = Path.Combine(root, "done", id + ".json");
            if (!File.Exists(path)) return null;
            JsonObject job = JsonNode.Parse(File.ReadAllText(path, Encoding.UTF8)) as JsonObject;
            string state = Str(job?["state"]);
            if ((state != "lost" && state != "failed") || Str(job["action"]?["command"]) == null) return null;

            foreach (string key in new[] { "state", "exitCode", "note", "result", "runnerPid", "startedAt", "endedAt", "quotaHold", "quotaResetAt" }) job.Remove(key);
            string queue = Path.Combine(root, "queue");
            Directory.CreateDirectory(queue);
            string newId = NewId(queue, now, NameOf(id));
            job["id"] = newId;
            job["createdAt"] = now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);
            job["allowedAt"] = null;
            job["condition"] = null;
            WriteAtomic(Path.Combine(queue, newId + ".json"), job);
            Log(root, "RERUN " + id + " as " + newId, now);
            return newId;
        }

        private static void WriteAtomic(string path, JsonNode n)
        {
            string tmp = path + ".tmp";
            File.WriteAllText(tmp, n.ToJsonString(new JsonSerializerOptions { WriteIndented = true, Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping }), new UTF8Encoding(false));
            File.Move(tmp, path, true);
        }

        private static void Log(string root, string line, DateTime now)
        {
            try { File.AppendAllText(Path.Combine(root, "dispatcher.log"), now.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture) + " " + line + Environment.NewLine, Encoding.ASCII); }
            catch (IOException) { }
        }
    }
}
