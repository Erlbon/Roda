using System;
using System.IO;
using System.Linq;
using System.Text.Json.Nodes;
using Roda.Ai;
using Xunit;

namespace Roda.Ai.Tests
{
    public class HookConnectorTests
    {
        private const string Exe = @"C:\Program Files\Roda\Roda.exe";
        private static string Shipped => Path.Combine(AppContext.BaseDirectory, ProfileStore.FolderName);
        private static ClientProfile Profile(string id) => ProfileStore.Load(Shipped).Find(id);

        private const string UserSettings = "{\n  \"model\": \"opus\",\n  \"hooks\": {\n    \"Stop\": [\n      {\n        \"hooks\": [ { \"type\": \"command\", \"command\": \"my-own-thing\" } ]\n      }\n    ]\n  }\n}\n";

        [Fact]
        public void ExpandFileFillsInTheUserFolder()
        {
            Assert.Equal(@"C:\Users\x\.claude\settings.json", HookConnector.ExpandFile("~/.claude/settings.json", @"C:\Users\x"));
        }

        [Fact]
        public void ClientsWithoutHooksNeedNothing()
        {
            Assert.Equal(ConnectState.NotNeeded, HookConnector.StateOf(Profile("chatgpt"), null, Exe));
        }

        [Fact]
        public void ConnectIntoAMissingFileWritesOnlyRodasLines()
        {
            var p = Profile("claude-code");
            Assert.Equal(ConnectState.NotConnected, HookConnector.StateOf(p, null, Exe));
            var plan = HookConnector.PlanConnect(p, null, Exe);
            Assert.True(plan.Changes);
            Assert.Null(plan.Refusal);
            var after = JsonNode.Parse(plan.After).AsObject();
            Assert.Single(after);   // only "hooks"
            Assert.Contains("C:/Program Files/Roda/Roda.exe", plan.After);
            Assert.Equal(ConnectState.Connected, HookConnector.StateOf(p, plan.After, Exe));
        }

        [Fact]
        public void ConnectKeepsTheUsersOwnSettingsAndHooks()
        {
            var p = Profile("claude-code");
            var plan = HookConnector.PlanConnect(p, UserSettings, Exe);
            var after = JsonNode.Parse(plan.After).AsObject();
            Assert.Equal("opus", (string)after["model"]);
            var stop = after["hooks"]["Stop"].AsArray();
            Assert.Equal(2, stop.Count);
            Assert.Contains("my-own-thing", stop[0].ToJsonString());   // the user's first, Roda's after it
            Assert.Contains("ai-state", stop[1].ToJsonString());
            Assert.Equal(ConnectState.Connected, HookConnector.StateOf(p, plan.After, Exe));
        }

        [Fact]
        public void AgysHooksGoBesideTheUsersOwnAndComeOutAgain()
        {
            var p = Profile("agy");
            const string own = "{ \"lint\": { \"Stop\": [ { \"type\": \"command\", \"command\": \"./lint.sh\" } ] } }";
            string connected = HookConnector.PlanConnect(p, own, Exe).After;
            var after = JsonNode.Parse(connected).AsObject();
            Assert.Equal("./lint.sh", (string)after["lint"]["Stop"][0]["command"]);
            Assert.Contains("done client=agy", (string)after["roda"]["Stop"][0]["command"]);
            Assert.Equal("ask_question", (string)after["roda"]["PreToolUse"][0]["matcher"]);
            Assert.Equal(ConnectState.Connected, HookConnector.StateOf(p, connected, Exe));
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(own), JsonNode.Parse(HookConnector.PlanDisconnect(p, connected, Exe).After)));
        }

        [Fact]
        public void ConnectTwiceChangesNothing()
        {
            var p = Profile("claude-code");
            string once = HookConnector.PlanConnect(p, UserSettings, Exe).After;
            var twice = HookConnector.PlanConnect(p, once, Exe);
            Assert.False(twice.Changes);
            Assert.Equal(once, twice.After);
        }

        [Fact]
        public void DisconnectGivesBackTheUsersFile()
        {
            var p = Profile("claude-code");
            string connected = HookConnector.PlanConnect(p, UserSettings, Exe).After;
            var plan = HookConnector.PlanDisconnect(p, connected, Exe);
            Assert.True(plan.Changes);
            Assert.True(JsonNode.DeepEquals(JsonNode.Parse(UserSettings), JsonNode.Parse(plan.After)));
            Assert.Equal(ConnectState.NotConnected, HookConnector.StateOf(p, plan.After, Exe));
        }

        [Fact]
        public void DisconnectOfAFileRodaMadeLeavesAnEmptyObject()
        {
            var p = Profile("claude-code");
            string connected = HookConnector.PlanConnect(p, null, Exe).After;
            var plan = HookConnector.PlanDisconnect(p, connected, Exe);
            Assert.Empty(JsonNode.Parse(plan.After).AsObject());
        }

        [Fact]
        public void AMovedRodaIsPartlyConnectedAndConnectReplacesTheOldPath()
        {
            var p = Profile("claude-code");
            string old = HookConnector.PlanConnect(p, UserSettings, @"D:\Old\Roda.exe").After;
            Assert.Equal(ConnectState.Partly, HookConnector.StateOf(p, old, Exe));
            var plan = HookConnector.PlanConnect(p, old, Exe);
            Assert.DoesNotContain("D:/Old", plan.After);
            Assert.Equal(ConnectState.Connected, HookConnector.StateOf(p, plan.After, Exe));
            Assert.Equal(2, JsonNode.Parse(plan.After)["hooks"]["Stop"].AsArray().Count);
        }

        [Fact]
        public void AFileWithCommentsIsLeftAlone()
        {
            var p = Profile("claude-code");
            string text = "{ // mine\n \"model\": \"opus\" }";
            Assert.Equal(ConnectState.Unreadable, HookConnector.StateOf(p, text, Exe));
            var plan = HookConnector.PlanConnect(p, text, Exe);
            Assert.NotNull(plan.Refusal);
            Assert.False(plan.Changes);
            Assert.Equal(text, plan.After);
        }

        [Fact]
        public void WindowsLineEndingsAreKept()
        {
            var p = Profile("claude-code");
            var plan = HookConnector.PlanConnect(p, UserSettings.Replace("\n", "\r\n"), Exe);
            Assert.DoesNotContain("\n", plan.After.Replace("\r\n", ""));
        }

        [Fact]
        public void CodexGetsOneNotifyLineAtTheTop()
        {
            var p = Profile("codex-cli");
            string file = "model = \"o4\"\n\n[profiles.x]\nnotify = \"not top level\"\n";
            Assert.Equal(ConnectState.NotConnected, HookConnector.StateOf(p, file, Exe));
            var plan = HookConnector.PlanConnect(p, file, Exe);
            Assert.True(plan.Changes);
            Assert.StartsWith("notify = [\"C:/Program Files/Roda/Roda.exe\"", plan.After);
            Assert.EndsWith(file, plan.After);
            Assert.Equal(ConnectState.Connected, HookConnector.StateOf(p, plan.After, Exe));
            var back = HookConnector.PlanDisconnect(p, plan.After, Exe);
            Assert.Equal(file, back.After);
        }

        [Fact]
        public void CodexWithSomeoneElsesNotifyIsRefused()
        {
            var p = Profile("codex-cli");
            string file = "notify = [\"python\", \"my-notifier.py\"]\n";
            Assert.Equal(ConnectState.OtherNotify, HookConnector.StateOf(p, file, Exe));
            var plan = HookConnector.PlanConnect(p, file, Exe);
            Assert.NotNull(plan.Refusal);
            Assert.False(plan.Changes);
            Assert.Equal(file, plan.After);
        }

        [Fact]
        public void CodexIntoAMissingFile()
        {
            var p = Profile("codex-cli");
            var plan = HookConnector.PlanConnect(p, null, Exe);
            Assert.True(plan.Changes);
            Assert.EndsWith("\n", plan.After);
            Assert.Equal(ConnectState.Connected, HookConnector.StateOf(p, plan.After, Exe));
        }

        [Fact]
        public void TheDiffShowsOnlyTheAddedLines()
        {
            var d = LineDiff.Compute("a\nb\nc\n", "a\nx\nb\nc\n");
            Assert.Equal(new[] { "  a", "+ x", "  b", "  c" }, d.Select(l => l.ToString()).ToArray());
            var r = LineDiff.Compute("a\nb\n", "a\n");
            Assert.Equal(new[] { "  a", "- b" }, r.Select(l => l.ToString()).ToArray());
        }
    }

    public class AiPicturesTests
    {
        [Fact]
        public void NamesAreRodasOwnAndFreeOnes()
        {
            var when = new DateTime(2026, 12, 7, 14, 15, 3);
            string first = AiPictures.FreeName(@"C:\x", when, _ => false);
            Assert.Equal(@"C:\x\Roda AI 2026-12-07 141503.png", first);
            string second = AiPictures.FreeName(@"C:\x", when, p => p == first);
            Assert.Equal(@"C:\x\Roda AI 2026-12-07 141503 (2).png", second);
            Assert.True(AiPictures.IsOurs(Path.GetFileName(second), out var w));
            Assert.Equal(when, w);
            Assert.False(AiPictures.IsOurs("holiday.png", out _));
            Assert.False(AiPictures.IsOurs("Roda AI 2026-12-07 141503 copy.png", out _));
        }

        [Fact]
        public void OnlyOldPicturesOfRodasAreExpired()
        {
            var now = new DateTime(2026, 12, 7, 12, 0, 0);
            var files = new[]
            {
                @"C:\x\Roda AI 2026-11-29 120000.png",   // 8 days: goes
                @"C:\x\Roda AI 2026-12-06 120000.png",   // 1 day: stays
                @"C:\x\my own picture.png",             // not Roda's: stays
            };
            Assert.Equal(new[] { files[0] }, AiPictures.Expired(files, 7, now).ToArray());
            Assert.Empty(AiPictures.Expired(files, 0, now));   // never
        }

        [Fact]
        public void CleanUpDeletesOnlyExpiredFiles()
        {
            var dir = Directory.CreateTempSubdirectory("roda-ai-pictures-");
            try
            {
                string old = Path.Combine(dir.FullName, "Roda AI 2026-11-01 090000.png");
                string mine = Path.Combine(dir.FullName, "keep me.png");
                File.WriteAllText(old, "x");
                File.WriteAllText(mine, "x");
                Assert.Equal(1, AiPictures.CleanUp(dir.FullName, 7, new DateTime(2026, 12, 7)));
                Assert.False(File.Exists(old));
                Assert.True(File.Exists(mine));
            }
            finally { dir.Delete(true); }
        }

        [Fact]
        public void SettingsFallBackToTheDefaults()
        {
            Assert.Equal(AiPictures.DefaultFolder, AiPictures.FolderOr(" "));
            Assert.Equal(7, AiPictures.DaysOr(null));
            Assert.Equal(7, AiPictures.DaysOr(5));
            Assert.Equal(0, AiPictures.DaysOr(0));
        }
    }

    public class SendTargetTests
    {
        private static readonly ClientProfile Code = new ClientProfile { Id = "claude-code", Name = "Claude Code", Takes = SendTakes.Path };
        private static readonly ClientProfile Gpt = new ClientProfile { Id = "chatgpt", Name = "ChatGPT", Takes = SendTakes.Picture };

        private static AiSession Session(string cwd)
        {
            var s = new AiSessions();
            return s.Apply(new AiStateMessage { Session = cwd, Client = "claude-code", State = AiState.Working, Cwd = cwd }, DateTime.Now).Session;
        }

        [Fact]
        public void LastUsedIsTheOneMostRecentlyInFront()
        {
            var a = new SendTarget { Hwnd = 1, Client = Gpt, LastUsed = new DateTime(2026, 12, 7, 10, 0, 0) };
            var b = new SendTarget { Hwnd = 2, Client = Code, LastUsed = new DateTime(2026, 12, 7, 11, 0, 0) };
            var c = new SendTarget { Hwnd = 3, Client = Code };
            Assert.Same(b, SendTargets.LastUsed(new[] { a, b, c }));
            Assert.Null(SendTargets.LastUsed(new[] { c }));   // 2139A: never used, so the list opens
        }

        [Fact]
        public void TheBestGuessComesFirstAndIsMarked()
        {
            var roda = new SendTarget { Hwnd = 1, Client = Code, Session = Session(@"C:\Code\Roda"), LastUsed = new DateTime(2026, 12, 7, 9, 0, 0) };
            var notes = new SendTarget { Hwnd = 2, Client = Code, Session = Session(@"C:\Code\Notes"), LastUsed = new DateTime(2026, 12, 7, 11, 0, 0) };
            var gpt = new SendTarget { Hwnd = 3, Client = Gpt, LastUsed = new DateTime(2026, 12, 7, 10, 0, 0) };
            var list = SendTargets.Order(new[] { roda, notes, gpt }, "Roda Settings - Roda");
            Assert.Same(roda, list[0]);
            Assert.True(roda.BestGuess);
            Assert.False(notes.BestGuess);
            Assert.Equal(new[] { notes, gpt }, list.Skip(1).ToArray());
        }

        [Fact]
        public void NoGuessWithoutAWholeWordMatch()
        {
            var roda = new SendTarget { Hwnd = 1, Client = Code, Session = Session(@"C:\Code\Roda") };
            var list = SendTargets.Order(new[] { roda }, "Rodahouse - Notepad");
            Assert.False(list[0].BestGuess);
        }

        [Fact]
        public void TheFullPathBeatsTheFolderName()
        {
            var a = new SendTarget { Hwnd = 1, Client = Code, Session = Session(@"C:\Other\Roda") };
            var b = new SendTarget { Hwnd = 2, Client = Code, Session = Session(@"C:\Code\Roda") };
            var list = SendTargets.Order(new[] { a, b }, @"C:\Code\Roda - Visual Studio Code");
            Assert.Same(b, list[0]);
        }

        [Fact]
        public void LabelsNameTheClientAndTheWindow()
        {
            var t = new SendTarget { Client = Code, Title = "Fix the build", Session = Session(@"C:\Code\Roda") };
            Assert.Equal("Claude Code: Fix the build (Roda)", t.Label);
            Assert.Equal("ChatGPT", new SendTarget { Client = Gpt, Title = "ChatGPT" }.Label);
        }

        [Fact]
        public void PathsAreQuotedAndNeverEndWithEnter()
        {
            string typed = SendTargets.PathsToType(new[] { @"C:\a b\x.png", @"C:\y.txt" });
            Assert.Equal("\"C:\\a b\\x.png\" \"C:\\y.txt\"", typed);
            Assert.DoesNotContain("\n", typed);
            Assert.DoesNotContain("\r", typed);
        }
    }
}
