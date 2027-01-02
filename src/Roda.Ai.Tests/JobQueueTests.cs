using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Windows.Threading;
using Roda.Ai;
using Roda.Common;
using Xunit;

namespace Roda.Ai.Tests
{
    /// <summary>The Code room's Jobs list: reading the dispatcher's queue folder, Allow and Cancel (card 2754B, 12 Dec 2026).</summary>
    public class JobQueueTests : IDisposable
    {
        private readonly string _root = Path.Combine(Path.GetTempPath(), "roda-jobs-" + Guid.NewGuid().ToString("N"));
        private static readonly DateTime Now = new DateTime(2026, 12, 12, 19, 30, 0);

        public JobQueueTests() => Directory.CreateDirectory(_root);
        public void Dispose() { try { Directory.Delete(_root, true); } catch (IOException) { } }

        private string Put(string folder, string id, string json)
        {
            string dir = Path.Combine(_root, folder);
            Directory.CreateDirectory(dir);
            string path = Path.Combine(dir, id + ".json");
            File.WriteAllText(path, json, new UTF8Encoding(false));
            return path;
        }

        private static string Claude(string id, bool allowed, string prompt = "Read the README and list three problems.", string condition = "null") =>
            @"{ ""id"": """ + id + @""", ""agent"": ""claude-code"", ""createdAt"": ""2026-12-12 18:00:00"", ""needsAllow"": true, ""allowedAt"": " +
            (allowed ? @"""2026-12-12 18:01:00""" : "null") + @", ""condition"": " + condition +
            @", ""action"": { ""command"": ""claude"", ""args"": [ ""-p"", ""--output-format"", ""json"", ""--model"", ""haiku"" ], ""workdir"": null, ""stdin"": " +
            System.Text.Json.JsonSerializer.Serialize(prompt) + " } }";

        private static string Script(string id, string condition = "null") =>
            @"{ ""id"": """ + id + @""", ""agent"": ""script"", ""createdAt"": ""2026-12-12 18:00:00"", ""condition"": " + condition +
            @", ""action"": { ""command"": ""powershell.exe"", ""args"": ""-NoProfile"", ""workdir"": null } }";

        [Fact]
        public void NoFolderIsNoDispatcherYet()
        {
            JobQueueSnapshot s = JobQueue.Read(Path.Combine(_root, "nothing"), Now);
            Assert.True(s.FolderMissing);
            Assert.False(s.DispatcherRunning);
            Assert.Equal(0, s.Count);
        }

        [Fact]
        public void AClaudeJobThatNeedsAllowIsWaitingWithModelPromptAndCondition()
        {
            Put("queue", "20261212-180000-review", Claude("20261212-180000-review", false, condition: @"{ ""type"": ""after"", ""at"": ""2026-12-12T20:00:00"" }"));
            JobQueueSnapshot s = JobQueue.Read(_root, Now);
            JobEntry e = Assert.Single(s.Waiting);
            Assert.Empty(s.Queued);
            Assert.Equal(JobState.Waiting, e.State);
            Assert.Equal("review", e.Name);
            Assert.True(e.IsClaude);
            Assert.Equal(new[] { "Claude Code, haiku", "Starts after 20:00" }, e.Parts);
            Assert.Equal("Read the README and list three problems.", e.Prompt);
        }

        [Fact]
        public void AnAllowedJobAndAScriptJobAreQueuedNotWaiting()
        {
            Put("queue", "20261212-180000-a", Claude("20261212-180000-a", true));
            Put("queue", "20261212-180100-vm-test", Script("20261212-180100-vm-test", @"{ ""type"": ""fileExists"", ""path"": ""builds\\roda.zip"" }"));
            Put("queue", "20261212-180200-p", Script("20261212-180200-p", @"{ ""type"": ""processExited"", ""pid"": 4242 }"));
            JobQueueSnapshot s = JobQueue.Read(_root, Now);
            Assert.Empty(s.Waiting);
            Assert.Equal(3, s.Queued.Count);
            Assert.Equal("Starts at the next check", s.Queued[0].Parts[1]);
            Assert.Equal(new[] { "Script", "Starts when roda.zip appears" }, s.Queued[1].Parts);   // the file's name only, never its folder
            Assert.Equal("vm-test", s.Queued[1].Name);
            Assert.Equal("Starts when process 4242 ends", s.Queued[2].Parts[1]);
        }

        private static string Limited(string id, string limit, string hold) =>
            Claude(id, true).Replace("\"action\"", "\"quotaLimit\": " + limit + (hold == null ? "" : ", \"quotaHold\": " + hold) + ", \"action\"");

        [Fact]
        public void AQuotaLimitAndWhyTheJobIsHeldAreShown()
        {
            Put("queue", "20261212-180000-a", Limited("20261212-180000-a", @"{ ""fiveHourMaxPercent"": 80, ""weekMaxPercent"": 90 }", @"{ ""reason"": ""over"", ""window"": ""fiveHour"", ""used"": 94.6, ""max"": 80 }"));
            Put("queue", "20261212-180100-b", Limited("20261212-180100-b", @"{ ""fiveHourMaxPercent"": 80 }", @"{ ""reason"": ""over"", ""window"": ""week"", ""used"": 91, ""max"": 90 }"));
            Put("queue", "20261212-180200-c", Limited("20261212-180200-c", @"{ ""fiveHourMaxPercent"": 80 }", @"{ ""reason"": ""unknown"", ""window"": null }"));
            Put("queue", "20261212-180300-d", Limited("20261212-180300-d", @"{ ""fiveHourMaxPercent"": 80 }", @"{ ""reason"": ""stale"" }"));
            Put("queue", "20261212-180400-e", Limited("20261212-180400-e", @"{ ""waitForFiveHourReset"": true }", @"{ ""reason"": ""reset"", ""window"": ""fiveHour"", ""resetsAt"": ""2026-12-12T23:15:00+00:00"" }"));
            Put("queue", "20261212-180500-f", Limited("20261212-180500-f", @"{ ""fiveHourMaxPercent"": 70 }", null));
            var q = JobQueue.Read(_root, Now).Queued;
            Assert.Equal(6, q.Count);
            Assert.Equal(new[] { "Claude Code, haiku", "Starts at the next check", "Limit: 5-hour at most 80%", "Limit: week at most 90%", "Held: 5-hour limit is at 95%, above 80%" }, q[0].Parts);
            Assert.Equal("Held: week limit is at 91%, above 90%", q[1].Parts[3]);
            Assert.Equal("Held: no quota reading yet", q[2].Parts[3]);
            Assert.Equal("Held: the quota reading is more than an hour old", q[3].Parts[3]);
            Assert.Equal("Limit: waits for the 5-hour reset", q[4].Parts[2]);
            Assert.StartsWith("Held: waiting for the reset at ", q[4].Parts[3]);
            Assert.Equal(new[] { "Claude Code, haiku", "Starts at the next check", "Limit: 5-hour at most 70%" }, q[5].Parts);   // no hold = nothing held
        }

        [Fact]
        public void RunningAndDoneTodayAreListedDoneOtherDaysAreNot()
        {
            Put("running", "20261212-184900-nightly", Script("20261212-184900-nightly").Replace("\"action\"", "\"startedAt\": \"2026-12-12 18:49:05\", \"action\""));
            Put("done", "20261212-184900-realrun",
                @"{ ""id"": ""20261212-184900-realrun"", ""agent"": ""claude-code"", ""state"": ""done"", ""startedAt"": ""2026-12-12 18:49:05"", ""endedAt"": ""2026-12-12 18:49:30"", ""note"": """",
                    ""action"": { ""args"": [""-p"", ""--model"", ""haiku""], ""stdin"": ""Reply with the single word ok."" },
                    ""result"": { ""costUsd"": 0.0056, ""resultFile"": ""logs\\20261212-184900-realrun.result.txt"" } }");
            Directory.CreateDirectory(Path.Combine(_root, "logs"));
            File.WriteAllText(Path.Combine(_root, "logs", "20261212-184900-realrun.result.txt"), "ok\n\n- and a second paragraph", new UTF8Encoding(false));
            Put("done", "20261211-090000-old", @"{ ""id"": ""20261211-090000-old"", ""agent"": ""script"", ""state"": ""done"", ""endedAt"": ""2026-12-11 09:01:00"", ""action"": { } }");
            JobQueueSnapshot s = JobQueue.Read(_root, Now);
            Assert.Equal(new[] { "Script", "Started 18:49" }, Assert.Single(s.Running).Parts);
            JobEntry d = Assert.Single(s.Today);
            Assert.Equal(JobState.Done, d.State);
            Assert.Equal(new[] { "Claude Code, haiku", "Done 18:49", "about 0.006 US dollars" }, d.Parts);
            Assert.Equal("ok", d.Answer);   // the list's one line
            Assert.Equal("ok\n\n- and a second paragraph", d.AnswerText);   // the answer window's whole answer (3008A)
            Assert.Equal("Reply with the single word ok.", d.FullPrompt);
            Assert.Equal(new DateTime(2026, 12, 12, 18, 49, 5), d.Started);
        }

        [Fact]
        public void AnAnswerFileInASiblingFolderWithTheSameStartIsNotRead()
        {
            string sibling = _root + "-evil";
            Directory.CreateDirectory(sibling);
            try
            {
                File.WriteAllText(Path.Combine(sibling, "secret.txt"), "not yours", new UTF8Encoding(false));
                Put("done", "20261212-184900-sib",
                    @"{ ""id"": ""20261212-184900-sib"", ""agent"": ""script"", ""state"": ""done"", ""startedAt"": ""2026-12-12 18:49:05"", ""endedAt"": ""2026-12-12 18:49:30"", ""action"": { },
                        ""result"": { ""resultFile"": ""..\\" + Path.GetFileName(sibling) + @"\\secret.txt"" } }");
                Assert.Null(Assert.Single(JobQueue.Read(_root, Now).Today).AnswerText);
            }
            finally { Directory.Delete(sibling, true); }
        }

        [Fact]
        public void FailedAndLostShowTheirNoteAndCancelledShowsNone()
        {
            Put("done", "20261212-100000-f", @"{ ""id"": ""20261212-100000-f"", ""agent"": ""script"", ""state"": ""failed"", ""endedAt"": ""2026-12-12 10:00:30"", ""note"": ""command not found: nope"", ""action"": { } }");
            Put("done", "20261212-110000-c", @"{ ""id"": ""20261212-110000-c"", ""agent"": ""script"", ""state"": ""cancelled"", ""endedAt"": ""2026-12-12 11:00:30"", ""note"": ""cancelled before it started"", ""action"": { } }");
            Put("done", "20261212-120000-l", @"{ ""id"": ""20261212-120000-l"", ""agent"": ""script"", ""state"": ""lost"", ""endedAt"": ""2026-12-12 12:00:30"", ""note"": """", ""action"": { } }");
            JobQueueSnapshot s = JobQueue.Read(_root, Now);
            Assert.Equal(new[] { JobState.Lost, JobState.Cancelled, JobState.Failed }, s.Today.Select(e => e.State).ToArray());   // newest first
            Assert.Equal("command not found: nope", s.Today[2].Answer);
            Assert.Null(s.Today[1].Answer);
            Assert.Equal("Failed 10:00", s.Today[2].Parts[1]);
        }

        [Fact]
        public void DoneTodayIsLimitedToTheNewestFive()
        {
            for (int i = 0; i < 8; i++)
                Put("done", "20261212-10000" + i + "-j" + i, @"{ ""id"": ""20261212-10000" + i + "-j" + i + @""", ""agent"": ""script"", ""state"": ""done"", ""endedAt"": ""2026-12-12 10:0" + i + @":00"", ""action"": { } }");
            JobQueueSnapshot s = JobQueue.Read(_root, Now);
            Assert.Equal(JobQueue.TodayLimit, s.Today.Count);
            Assert.Equal("j7", s.Today[0].Name);
        }

        [Theory]
        [InlineData("2026-12-12 19:29:10", true)]
        [InlineData("2026-12-12 19:28:00", true)]
        [InlineData("2026-12-12 19:26:00", false)]
        [InlineData("2026-12-12 19:20:00", false)]
        [InlineData("garbage", false)]
        public void TheDispatcherRunsWhenItsHeartbeatIsRecent(string line, bool running)
        {
            File.WriteAllText(Path.Combine(_root, "heartbeat.txt"), line + "\r\nuser: me\r\n");
            JobQueueSnapshot s = JobQueue.Read(_root, Now);
            Assert.Equal(running, s.DispatcherRunning);
            Assert.Equal(running || line.StartsWith("2026"), s.Heartbeat != null);
        }

        [Fact]
        public void AllowSetsAllowedAtAndKeepsEverythingElse()
        {
            string prompt = "Hei " + "\u00e6\u00f8\u00e5" + " \"quoted\"";
            string path = Put("queue", "20261212-180000-x", Claude("20261212-180000-x", false, prompt));
            Assert.True(JobQueue.Allow(_root, "20261212-180000-x", Now));
            string text = File.ReadAllText(path, Encoding.UTF8);
            Assert.Contains("\"allowedAt\": \"2026-12-12 19:30:00\"", text);
            JobQueueSnapshot s = JobQueue.Read(_root, Now);
            Assert.Empty(s.Waiting);
            JobEntry e = Assert.Single(s.Queued);
            Assert.Equal(prompt, e.Prompt);
            Assert.Contains("ALLOW 20261212-180000-x", File.ReadAllText(Path.Combine(_root, "dispatcher.log")));
            Assert.False(File.Exists(path + ".tmp"));
        }

        // 4262A. 2 Jan 2027: the dispatcher's folder can lie on a drive that does not answer, so the window thread does not write
        [Fact]
        public void OnlyJobsThatNeedAllowWaitAndAnAnswerIsWrittenOffTheWindowThreadThenToldToEveryPlaceThatShowsThem()
        {
            Put("queue", "20261212-180200-late", Claude("20261212-180200-late", false));
            Put("queue", "20261212-180000-early", Claude("20261212-180000-early", false));
            Put("queue", "20261212-180100-ok", Claude("20261212-180100-ok", true));
            Put("queue", "20261212-180100-s", Script("20261212-180100-s"));
            Assert.Equal(new[] { "early", "late" }, JobQueue.Waiting(_root).Select(j => j.Name));

            var answers = new List<bool>();
            int told = 0;
            bool wroteOffWindowThread = true, toldOnWindowThread = true, toldAfterTheAnswer = true;
            var window = new Thread(() =>
            {
                Dispatcher dispatcher = Dispatcher.CurrentDispatcher;
                Action count = () =>
                {
                    toldOnWindowThread &= Dispatcher.FromThread(Thread.CurrentThread) == dispatcher;
                    toldAfterTheAnswer &= answers.Count == told + 1;
                    if (++told == 3) dispatcher.InvokeShutdown();
                };
                JobQueue.Changed += count;
                var drive = new DriveRead();
                void Answer(Func<bool> write) => JobQueue.Write(drive, () =>
                {
                    wroteOffWindowThread &= Dispatcher.FromThread(Thread.CurrentThread) != dispatcher;
                    return write();
                }, answers.Add, ex => dispatcher.InvokeShutdown());
                Answer(() => JobQueue.Allow(_root, "20261212-180000-early", Now));
                Answer(() => JobQueue.Cancel(_root, "20261212-180200-late", Now));
                Answer(() => JobQueue.Cancel(_root, "20261212-180200-late", Now));   // not in the queue any more
                Dispatcher.Run();
                JobQueue.Changed -= count;
            });
            window.SetApartmentState(ApartmentState.STA);
            window.Start();
            Assert.True(window.Join(TimeSpan.FromSeconds(30)), "the answers never came back");
            Assert.Equal(new[] { true, true, false }, answers);
            Assert.Equal(3, told);
            Assert.True(wroteOffWindowThread);
            Assert.True(toldOnWindowThread);
            Assert.True(toldAfterTheAnswer);
            Assert.Empty(JobQueue.Waiting(_root));
            Assert.Empty(JobQueue.Waiting(Path.Combine(_root, "none")));
        }

        [Fact]
        public void AllowRefusesAScriptJobAMissingJobAndAnUnsafeId()
        {
            Put("queue", "20261212-180100-s", Script("20261212-180100-s"));
            Assert.False(JobQueue.Allow(_root, "20261212-180100-s", Now));
            Assert.False(JobQueue.Allow(_root, "20261212-999999-nope", Now));
            Assert.False(JobQueue.Allow(_root, @"..\queue\20261212-180100-s", Now));
            Assert.False(JobQueue.Allow(_root, "", Now));
        }

        [Fact]
        public void CancelMovesAQueuedJobToDoneAsCancelledAndOnlyOnce()
        {
            string path = Put("queue", "20261212-180000-c", Claude("20261212-180000-c", false, "keep my prompt"));
            Assert.True(JobQueue.Cancel(_root, "20261212-180000-c", Now));
            Assert.False(File.Exists(path));
            JobQueueSnapshot s = JobQueue.Read(_root, Now);
            Assert.Empty(s.Waiting);
            JobEntry e = Assert.Single(s.Today);
            Assert.Equal(JobState.Cancelled, e.State);
            Assert.Equal("keep my prompt", e.Prompt);
            Assert.Equal("Cancelled 19:30", e.Parts[1]);
            Assert.False(JobQueue.Cancel(_root, "20261212-180000-c", Now));   // not in the queue any more
        }

        [Fact]
        public void AJobThatStartedCannotBeCancelled()
        {
            Put("running", "20261212-180000-r", Script("20261212-180000-r"));
            Assert.False(JobQueue.Cancel(_root, "20261212-180000-r", Now));
            Assert.Single(JobQueue.Read(_root, Now).Running);
        }

        [Fact]
        public void AnAnswerFileOutsideTheDispatcherFolderIsNeverRead()
        {
            string outside = Path.Combine(Path.GetTempPath(), "roda-jobs-outside-" + Guid.NewGuid().ToString("N") + ".txt");
            File.WriteAllText(outside, "secret");
            try
            {
                Put("done", "20261212-100000-e", @"{ ""id"": ""20261212-100000-e"", ""agent"": ""claude-code"", ""state"": ""done"", ""endedAt"": ""2026-12-12 10:00:30"", ""action"": { }, ""result"": { ""resultFile"": " +
                    System.Text.Json.JsonSerializer.Serialize(@"..\" + Path.GetFileName(outside)) + " } }");
                Assert.Null(Assert.Single(JobQueue.Read(_root, Now).Today).Answer);
            }
            finally { File.Delete(outside); }
        }

        [Fact]
        public void AFileThatIsNotAJobIsSkipped()
        {
            Put("queue", "broken", "{ not json");
            Put("queue", "noid", @"{ ""agent"": ""script"" }");
            Put("queue", "array", "[]");
            Put("queue", "number", "7");
            Put("queue", "20261212-180100-ok", Script("20261212-180100-ok"));
            Assert.Single(JobQueue.Read(_root, Now).Queued);
        }

        private static NewJob Form(Action<NewJob> change = null)
        {
            var j = new NewJob { Name = "review", Prompt = "Read the README and list three problems.", Model = "haiku", AllowNow = true };
            change?.Invoke(j);
            return j;
        }

        [Fact]
        public void ANewJobFromTheFormIsAJobTheListAndTheDispatcherRead()
        {
            string id = JobQueue.Enqueue(_root, Form(j => { j.Start = JobStart.After; j.At = new DateTime(2026, 12, 12, 20, 0, 0); j.Limit = JobQuotaLimit.FiveHour; j.FiveHourPercent = 80; j.WeekPercent = 90; }), Now);
            Assert.Equal("20261212-193000-review", id);

            var raw = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "queue", id + ".json")));
            Assert.Equal("claude-code", (string)raw["agent"]);
            Assert.Equal("claude", (string)raw["action"]["command"]);
            Assert.Equal(new[] { "-p", "--output-format", "json", "--model", "haiku" }, raw["action"]["args"].AsArray().Select(a => (string)a));
            Assert.Equal("Read the README and list three problems.", (string)raw["action"]["stdin"]);
            Assert.Equal("2026-12-12T20:00:00", (string)raw["condition"]["at"]);
            Assert.Equal(80, (int)raw["quotaLimit"]["fiveHourMaxPercent"]);
            Assert.Equal(90, (int)raw["quotaLimit"]["weekMaxPercent"]);

            JobEntry e = Assert.Single(JobQueue.Read(_root, Now).Queued);
            Assert.Equal("review", e.Name);
            Assert.Equal(new[] { "Claude Code, haiku", "Starts after 20:00", "Limit: 5-hour at most 80%", "Limit: week at most 90%" }, e.Parts);
        }

        [Fact]
        public void TheWebBoxIsWrittenAndShownAndAJobThatMeetsACheckWaitsForTheUser()
        {
            string id = JobQueue.Enqueue(_root, Form(j => j.AllowWeb = true), Now);
            var raw = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "queue", id + ".json")));
            Assert.True((bool)raw["allowWeb"]);
            Assert.Contains("May read public web pages", Assert.Single(JobQueue.Read(_root, Now).Queued).Parts);
            Assert.DoesNotContain("allowWeb", File.ReadAllText(Path.Combine(_root, "queue", JobQueue.Enqueue(_root, Form(), Now) + ".json")));

            Put("running", "20261212-184900-nightly", Script("20261212-184900-nightly").Replace("\"action\"",
                "\"startedAt\": \"2026-12-12 18:49:05\", \"waitingFor\": { \"reason\": \"check\", \"site\": \"loc.gov\", \"url\": \"https://www.loc.gov/\" }, \"action\""));
            JobEntry e = Assert.Single(JobQueue.Read(_root, Now).Running);
            Assert.Equal("loc.gov", e.WaitingForSite);
            Assert.Equal(new[] { "Waiting for you: finish the check at loc.gov", "Script", "Started 18:49" }, e.Parts);
        }

        [Theory]
        [InlineData("claude-code", "0f8fad5b-d9cb-469f-a165-70867728950e", true)]
        [InlineData("claude-code", "--not-an-id", false)]
        [InlineData("agy", "0f8fad5b-d9cb-469f-a165-70867728950e", false)]
        public void AFinishedClaudeCodeJobCanBeContinuedInTheFolderItRanIn(string agent, string session, bool can)
        {
            string json = $$"""
                { "id": "20261212-184900-review", "agent": "{{agent}}", "state": "done", "endedAt": "2026-12-12 18:52:00",
                  "action": { "command": "claude", "args": ["-p"], "workdir": null }, "result": { "sessionId": "{{session}}", "folder": "C:\\work" } }
                """;
            JobEntry e = JobQueue.Parse(json, inQueue: false, inRunning: false, _root);
            Assert.Equal(can ? session : null, e.SessionId);
            Assert.Equal(can ? "C:\\work" : null, e.SessionFolder);
        }

        [Fact]
        public void WithoutTheAllowBoxANewJobWaitsForAllowAndASecondOneKeepsItsOwnFile()
        {
            string a = JobQueue.Enqueue(_root, Form(j => j.AllowNow = false), Now);
            string b = JobQueue.Enqueue(_root, Form(j => j.AllowNow = false), Now);
            Assert.NotEqual(a, b);
            Assert.Equal(2, JobQueue.Read(_root, Now).Waiting.Count);
            Assert.True(JobQueue.Allow(_root, a, Now));
            Assert.Single(JobQueue.Read(_root, Now).Queued);
        }

        [Fact]
        public void ANewJobWithNoConditionAndNoLimitHasNeitherInItsFile()
        {
            string id = JobQueue.Enqueue(_root, Form(j => j.Model = ""), Now);
            var raw = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "queue", id + ".json")));
            Assert.Null(raw["condition"]);
            Assert.Null(raw["quotaLimit"]);
            Assert.Equal(new[] { "-p", "--output-format", "json" }, raw["action"]["args"].AsArray().Select(a => (string)a));
        }

        [Fact]
        public void WaitingForTheResetIsWrittenAsTheDispatcherReadsIt()
        {
            string id = JobQueue.Enqueue(_root, Form(j => j.Limit = JobQuotaLimit.WaitForReset), Now);
            var raw = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "queue", id + ".json")));
            Assert.True((bool)raw["quotaLimit"]["waitForFiveHourReset"]);
            Assert.Null(raw["quotaLimit"]["fiveHourMaxPercent"]);
        }

        [Theory]
        [InlineData(45, 45)]
        [InlineData(null, 0)]
        public void TheTimeLimitIsWrittenInMinutesAndNoLimitIsZero(int? asked, int written)
        {
            string id = JobQueue.Enqueue(_root, Form(j => j.TimeLimitMinutes = asked), Now);
            var raw = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "queue", id + ".json")));
            Assert.Equal(written, (int)raw["timeLimitMinutes"]);
        }

        [Fact]
        public void TheFormRefusesATimeLimitOfZeroMinutes() =>
            Assert.Equal("The time limit must be a whole number of minutes", JobQueue.Validate(Form(j => j.TimeLimitMinutes = 0)));

        private System.Text.Json.Nodes.JsonNode Queued(string id) => System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "queue", id + ".json")));

        [Fact]
        public void AnAgyJobIsTheFileEnqueueAgyWritesAndTheListReadsIt()
        {
            string id = JobQueue.Enqueue(_root, Form(j => { j.Tool = JobTool.Agy; j.Model = "claude-sonnet-5-5-low"; j.AgyMode = "plan"; j.Limit = JobQuotaLimit.FiveHour; j.FiveHourPercent = 80; }), Now);
            var raw = Queued(id);
            Assert.Equal("agy", (string)raw["agent"]);
            Assert.Equal("agy", (string)raw["action"]["command"]);
            Assert.Equal(new[] { "--input-format", "stream-json", "--output-format", "stream-json", "--model", "claude-sonnet-5-5-low", "--mode", "plan" }, raw["action"]["args"].AsArray().Select(a => (string)a));
            Assert.Equal("Read the README and list three problems.", (string)raw["action"]["stdin"]);   // plain text: the dispatcher wraps it
            Assert.Equal("agy-claude", (string)raw["quotaLimit"]["source"]);

            JobEntry e = Assert.Single(JobQueue.Read(_root, Now).Queued);
            Assert.True(e.IsAgy);
            Assert.False(e.IsClaude);
            Assert.Equal("Antigravity CLI, claude-sonnet-5-5-low", e.Parts[0]);
            Assert.Equal("Read the README and list three problems.", e.Prompt);
        }

        [Fact]
        public void ApproveEverythingReplacesTheModeAndAnAgyModelOtherThanClaudeReadsTheGeminiQuota()
        {
            string id = JobQueue.Enqueue(_root, Form(j => { j.Tool = JobTool.Agy; j.Model = "gemini-4-neon-low"; j.AgyMode = "auto"; j.ApproveEverything = true; j.WeekPercent = 90; }), Now);
            var raw = Queued(id);
            string[] args = raw["action"]["args"].AsArray().Select(a => (string)a).ToArray();
            Assert.Contains("--dangerously-skip-permissions", args);
            Assert.DoesNotContain("--mode", args);
            Assert.Equal("agy-gemini", (string)raw["quotaLimit"]["source"]);
            Assert.Equal("agy-gemini", JobQueue.AgyQuotaSource(""));
        }

        private string Ended(string id, string state)
        {
            string job = Claude(id, true, condition: @"{ ""type"": ""after"", ""at"": ""2026-12-12T09:00:00"" }");
            job = job.Substring(0, job.LastIndexOf('}'));   // the job object's own closing brace
            return Put("done", id, job + @", ""state"": """ + state + @""", ""note"": ""x"", ""endedAt"": ""2026-12-12 19:00:00"", ""startedAt"": ""2026-12-12 18:50:00"", ""runnerPid"": 1234 }");
        }

        [Fact]
        public void ALostJobRunsAgainAsANewJobThatWaitsForAllowAndKeepsItsPrompt()
        {
            Ended("20261212-180000-lost", "lost");
            Assert.True(Assert.Single(JobQueue.Read(_root, Now).Today).CanRerun);

            string id = JobQueue.Rerun(_root, "20261212-180000-lost", Now);

            Assert.Equal("20261212-193000-lost", id);
            var raw = System.Text.Json.Nodes.JsonNode.Parse(File.ReadAllText(Path.Combine(_root, "queue", id + ".json")));
            Assert.Equal("Read the README and list three problems.", (string)raw["action"]["stdin"]);
            Assert.Null(raw["condition"]);
            Assert.Null(raw["allowedAt"]);
            Assert.Null(raw["state"]);
            Assert.Null(raw["runnerPid"]);
            Assert.Null(raw["endedAt"]);
            Assert.Equal(id, (string)raw["id"]);
            JobQueueSnapshot s = JobQueue.Read(_root, Now);
            Assert.Single(s.Waiting);
            Assert.Single(s.Today);   // the record of what happened stays
        }

        [Fact]
        public void OnlyALostOrFailedJobWhoseFileSaysWhatToRunCanRunAgain()
        {
            Ended("20261212-180000-ok", "done");
            Ended("20261212-180100-cancelled", "cancelled");
            Put("done", "20261212-180200-stub", @"{ ""id"": ""20261212-180200-stub"", ""agent"": ""script"", ""state"": ""failed"", ""note"": ""unreadable job file"", ""endedAt"": ""2026-12-12 19:00:00"" }");

            Assert.Null(JobQueue.Rerun(_root, "20261212-180000-ok", Now));
            Assert.Null(JobQueue.Rerun(_root, "20261212-180100-cancelled", Now));
            Assert.Null(JobQueue.Rerun(_root, "20261212-180200-stub", Now));
            Assert.Null(JobQueue.Rerun(_root, "20261212-999999-gone", Now));
            Assert.Null(JobQueue.Rerun(_root, @"..\done\20261212-180000-ok", Now));
            Assert.False(Directory.Exists(Path.Combine(_root, "queue")));
            Assert.DoesNotContain(JobQueue.Read(_root, Now).Today, e => e.CanRerun);
        }

        [Theory]
        [InlineData("", "Read it", "Enter a name for the job")]
        [InlineData("!!!", "Read it", "Enter a name for the job")]
        [InlineData("review", "  ", "Enter the prompt")]
        public void TheFormRefusesAJobWithNoNameOrPrompt(string name, string prompt, string error) =>
            Assert.Equal(error, JobQueue.Validate(Form(j => { j.Name = name; j.Prompt = prompt; })));

        [Fact]
        public void TheFormRefusesAFolderThatIsNotThereAndALimitOutOfRange()
        {
            Assert.Equal("That work folder does not exist", JobQueue.Validate(Form(j => j.WorkDir = Path.Combine(_root, "no-such-folder"))));
            Assert.Equal("Enter the path of the file to wait for", JobQueue.Validate(Form(j => j.Start = JobStart.FileAppears)));
            Assert.Equal("A limit must be a whole number from 0 to 100", JobQueue.Validate(Form(j => { j.Limit = JobQuotaLimit.FiveHour; j.FiveHourPercent = 101; })));
            Assert.Null(JobQueue.Validate(Form(j => { j.WorkDir = _root; j.Limit = JobQuotaLimit.FiveHour; j.FiveHourPercent = 80; j.WeekPercent = 100; })));
        }

        [Theory]
        [InlineData("20:00", 2026, 12, 12, 20, 0)]
        [InlineData("7:05", 2026, 12, 13, 7, 5)]
        [InlineData("19:30", 2026, 12, 13, 19, 30)]
        public void AClockTimeMeansTheNextTimeTheClockShowsIt(string text, int y, int mo, int d, int h, int mi) =>
            Assert.Equal(new DateTime(y, mo, d, h, mi, 0), JobQueue.NextClock(text, Now));

        [Theory]
        [InlineData("")]
        [InlineData("8")]
        [InlineData("25:00")]
        [InlineData("20:61")]
        public void ATextThatIsNotAClockTimeIsNone(string text) => Assert.Null(JobQueue.NextClock(text, Now));

        [Theory]
        [InlineData("80", 80)]
        [InlineData(" 0 ", 0)]
        [InlineData("100", 100)]
        public void APercentIsAWholeNumberFromZeroToAHundred(string text, int expected) => Assert.Equal(expected, JobQueue.ParsePercent(text));

        [Theory]
        [InlineData("101")]
        [InlineData("-1")]
        [InlineData("8.5")]
        [InlineData("")]
        public void ATextThatIsNotAPercentIsNone(string text) => Assert.Null(JobQueue.ParsePercent(text));

        [Theory]
        [InlineData("20261212-184900-realrun", "realrun")]
        [InlineData("20261212-184900-a-b", "a-b")]
        [InlineData("odd", "odd")]
        public void TheNameIsTheIdWithoutItsStamp(string id, string name) => Assert.Equal(name, JobQueue.NameOf(id));

        [Fact]
        public void ALongPromptIsCutAtItsFirstLine()
        {
            Assert.Equal("first", JobQueue.Shorten("first\nsecond", 90));
            Assert.Equal(90, JobQueue.Shorten(new string('x', 200), 90).Length);
            Assert.EndsWith("...", JobQueue.Shorten(new string('x', 200), 90));
            Assert.Null(JobQueue.Shorten("  ", 90));
        }
    }
}
