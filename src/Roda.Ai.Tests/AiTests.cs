using System;
using System.IO;
using System.Linq;
using Roda.Ai;
using Roda.Common;
using Xunit;

namespace Roda.Ai.Tests
{
    public class SessionWindowRuleTests
    {
        [Fact]
        public void AWindowsTerminalTabRecordsTheTerminalWindow() =>
            Assert.Equal(ConsoleChoice.Owner, SessionWindowRule.Choose("PseudoConsoleWindow", true, true, true));

        [Fact]
        public void AClassicConsoleRecordsItself() =>
            Assert.Equal(ConsoleChoice.Console, SessionWindowRule.Choose("ConsoleWindowClass", true, false, false));

        [Fact]
        public void APseudoConsoleWithNoOwnerAsksTheParents() =>
            Assert.Equal(ConsoleChoice.Parents, SessionWindowRule.Choose("PseudoConsoleWindow", true, false, false));

        [Fact]
        public void AHiddenConsoleOrHiddenOwnerAsksTheParents()
        {
            Assert.Equal(ConsoleChoice.Parents, SessionWindowRule.Choose("ConsoleWindowClass", false, false, false));
            Assert.Equal(ConsoleChoice.Parents, SessionWindowRule.Choose("PseudoConsoleWindow", true, true, false));
        }
    }

    public class ProfileTests
    {
        private static string Shipped => Path.Combine(AppContext.BaseDirectory, ProfileStore.FolderName);

        private static readonly string[] AiPrograms = { "agy", "chatgpt", "claude-app", "claude-code", "codex-cli", "copilot", "gemini", "gemini-cli", "lm-studio", "ollama" };

        private static readonly string[] Tools =   // 4324A
        {
            "antigravity", "antigravity-ide", "clion", "cursor", "dataspell", "git-gui", "github-desktop", "goland", "intellij-idea", "mps",
            "phpstorm", "pycharm", "rider", "rubymine", "rustrover", "visual-studio", "vs-code", "webstorm", "zed",
        };

        [Fact]
        public void EveryShippedProfileLoads()
        {
            var store = ProfileStore.Load(Shipped);
            Assert.Empty(store.Problems);
            var ids = store.Profiles.Where(p => p.Kind != "media").Select(p => p.Id).OrderBy(i => i).ToArray();
            Assert.Equal(AiPrograms.Concat(Tools).OrderBy(i => i), ids);
            Assert.Equal(24, store.Profiles.Count(p => p.Kind == "media"));   // 1988A: the Media list, compared in MediaProfileTests
        }

        [Fact]
        public void ShippedFileNamesAreTheirIds()
        {
            foreach (var p in ProfileStore.Load(Shipped).Profiles)
                Assert.Equal(p.Id + ".json", Path.GetFileName(p.SourcePath));
        }

        [Fact]
        public void TerminalToolsTakePathsAiAppsTakePicturesAndProgrammingToolsNothing()
        {
            var store = ProfileStore.Load(Shipped);
            foreach (var p in store.Profiles)
                Assert.Equal(p.Windows.Terminal ? SendTakes.Path : Tools.Contains(p.Id) || p.Kind == "media" ? SendTakes.None : SendTakes.Picture, p.Takes);
        }

        [Theory] // 4324A
        [InlineData(@"D:\Programs\Microsoft VS Code\Code.exe", "vs-code")]
        [InlineData(@"C:\Program Files\Microsoft Visual Studio\18\Community\Common7\IDE\devenv.exe", "visual-studio")]
        [InlineData(@"D:\GitHubDesktop\app-4.0.1\GitHubDesktop.exe", "github-desktop")]
        [InlineData(@"C:\Program Files\JetBrains\Rider\bin\rider64.exe", "rider")]
        [InlineData("C:/Program Files/Git/ucrt64/libexec/git-core/git-gui", "git-gui")]
        [InlineData(@"C:\Program Files\VSCodium\VSCodium.exe", null)]
        [InlineData(@"C:\code-oss\Code - OSS.exe", null)]
        [InlineData(@"D:\Programs\Windsurf\Windsurf.exe", null)]
        [InlineData(@"C:\Program Files\Git\ucrt64\bin\gitk", null)]
        [InlineData(@"C:\Program Files\Git\ucrt64\bin\wish.exe", null)]
        [InlineData(@"C:\Program Files\Git\git-bash.exe", null)]
        [InlineData(@"C:\Program Files\JetBrains\DataGrip\bin\datagrip64.exe", null)]
        public void AProgrammingToolIsKnownByItsOwnFileOnly(string program, string id) =>
            Assert.Equal(id, ProfileStore.Load(Shipped).ForWindow(program, null)?.Id);

        [Fact]
        public void ClaudeAppIsRecognisedByProgramAndByPackage()
        {
            var store = ProfileStore.Load(Shipped);
            Assert.Equal("claude-app", store.ForWindow(@"C:\Program Files\WindowsApps\Claude_1.0_x64__pzs8sxrjxfjjc\app\claude.exe", null)?.Id);
            Assert.Equal("claude-app", store.ForWindow(null, "Claude_pzs8sxrjxfjjc!Claude")?.Id);
            Assert.Null(store.ForWindow(@"C:\Windows\notepad.exe", null));
        }

        [Fact]
        public void GeminiAppIsRecognisedInAnyVersionFolder()
        {
            // the Windows app (Sept 2026) installs per user, in a folder named after its version
            var store = ProfileStore.Load(Shipped);
            Assert.Equal("gemini", store.ForWindow(@"C:\Users\x\AppData\Local\Google\Gemini\app-1.24.1\Gemini.exe", null)?.Id);
            Assert.Equal("gemini", store.ForWindow(@"C:\Users\x\AppData\Local\Google\Gemini\app-2.0.0\Gemini.exe", null)?.Id);
        }

        [Fact]
        public void LinesFillInRodaWithForwardSlashes()
        {
            var p = ProfileStore.Load(Shipped).Find("claude-code");
            string text = p.State.LinesText(@"C:\Program Files\Roda\Roda.exe");
            Assert.Contains("C:/Program Files/Roda/Roda.exe", text);
            Assert.DoesNotContain("{roda}", text);
            Assert.Contains("UserPromptSubmit", text);

            var codex = ProfileStore.Load(Shipped).Find("codex-cli");
            Assert.StartsWith("notify = [\"C:/Program Files/Roda/Roda.exe\"", codex.State.LinesText(@"C:\Program Files\Roda\Roda.exe"));
        }

        [Fact]
        public void AMediaProfileNeedsNoSettingsFile()
        {
            var p = ClientProfile.Parse("{ \"id\": \"spotify\", \"name\": \"Spotify\", \"kind\": \"media\", \"windows\": { \"programs\": [ \"Spotify.exe\" ] }, \"takes\": \"none\", \"state\": { \"report\": \"media\" } }");
            Assert.Equal(StateReport.Media, p.State.Report);
            Assert.Equal("media", p.Kind);
            Assert.True(p.Matches(@"C:\Users\x\AppData\Roaming\Spotify\Spotify.exe", null));
        }

        [Fact]
        public void ASiteAppIsToldFromItsAddress() // 1962A, 1975B
        {
            Assert.Equal("agimnkijcaahngcdmfeangaknmldooml", SiteApps.AppId("https://www.youtube.com/?feature=ytca"));
            Assert.Equal("kjbdgfilnfhdoflbpgamdcdgpehopbep", SiteApps.AppId("https://calendar.google.com/calendar/r"));
            string[] youtube = { "https://www.youtube.com/?feature=ytca" };
            Assert.True(SiteApps.Matches("Chrome._crx_agimnkijcaahngcdmfeangaknmldooml.UserData.Default", youtube));
            // Windows' 64 letters: the browser keeps the first and last ten letters of "_crx_<id>"
            Assert.True(SiteApps.Matches("MSEdge._crx_agimnaknmldooml.UserData.Profile1", youtube));
            Assert.True(SiteApps.Matches("www.youtube.com-54E21B02_pd8mbgmqs65xy!App", youtube));   // Edge 159: the site as a Windows package
            Assert.False(SiteApps.Matches("music.youtube.com-54E21B02_pd8mbgmqs65xy!App", youtube));
            Assert.False(SiteApps.Matches("Chrome", youtube));
            Assert.False(SiteApps.Matches("Chrome._crx_kjbdgfilnfhdoflbpgamdcdgpehopbep.UserData.Default", youtube));
            Assert.True(SiteApps.Matches("Roda.Web.www.youtube.com", youtube));
            Assert.False(SiteApps.Matches("Roda.Web.example.com", youtube));
        }

        [Fact]
        public void AnAiSiteAppBelongsToItsClient() // 1975B
        {
            ClientProfile claude = ProfileStore.Load(Shipped).Find("claude-app");
            Assert.True(claude.Matches(null, "Chrome._crx_" + SiteApps.AppId("https://claude.ai/") + ".UserData.Default"));
            Assert.True(claude.Matches(null, "Roda.Web.claude.ai"));
            Assert.False(claude.Matches(null, "Chrome"));
        }

        [Fact]
        public void HookLinesSurviveGitBash()
        {
            // Git Bash turns "/ai-state" into a file path (C:/Program Files/Git/ai-state); "--ai-state" it leaves alone
            foreach (var p in ProfileStore.Load(Shipped).Profiles.Where(p => p.State.Report != StateReport.None))
            {
                string text = p.State.LinesText(@"C:\Roda\Roda.exe");
                Assert.Contains("--ai-state", text);
                Assert.DoesNotContain(" /ai-state", text);
                Assert.DoesNotContain("\"/ai-state", text);
            }
        }

        [Fact]
        public void AUsersProfileReplacesTheShippedOne()
        {
            string mine = Path.Combine(Path.GetTempPath(), "roda-ai-tests-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(mine);
            try
            {
                File.WriteAllText(Path.Combine(mine, "chatgpt.json"), "{ \"id\": \"chatgpt\", \"name\": \"My ChatGPT\", \"takes\": \"path\" }");
                File.WriteAllText(Path.Combine(mine, "broken.json"), "{ not json");
                var store = ProfileStore.Load(Shipped, mine, Path.Combine(mine, "missing"));
                Assert.Equal("My ChatGPT", store.Find("chatgpt").Name);
                Assert.Equal(SendTakes.Path, store.Find("chatgpt").Takes);
                Assert.Single(store.Problems);
                Assert.Equal(ProfileStore.Load(Shipped).Profiles.Count, store.Profiles.Count);
            }
            finally { Directory.Delete(mine, true); }
        }

        [Theory]
        [InlineData("{ \"name\": \"x\" }")]
        [InlineData("{ \"id\": \"Bad Id\", \"name\": \"x\" }")]
        [InlineData("{ \"id\": \"x\" }")]
        [InlineData("{ \"id\": \"x\", \"name\": \"x\", \"state\": { \"report\": \"hooks\" } }")]
        [InlineData("{ \"id\": \"x\", \"name\": \"x\", \"state\": { \"report\": \"hooks\", \"file\": \"~/a.json\", \"format\": \"json\", \"lines\": \"text\" } }")]
        [InlineData("{ \"id\": \"x\", \"name\": \"x\", \"state\": { \"report\": \"notify\", \"file\": \"~/a.toml\", \"format\": \"yaml\", \"lines\": \"text\" } }")]
        public void BadProfilesAreRefusedWithAReason(string json)
        {
            var ex = Assert.Throws<FormatException>(() => ClientProfile.Parse(json));
            Assert.False(string.IsNullOrWhiteSpace(ex.Message));
        }
    }

    public class StateMessageTests
    {
        [Fact]
        public void PlainSessionAndState()
        {
            var m = AiStateMessage.FromArgs(new[] { "build-1", "waiting", "client=claude-code", "name=Roda build" }, null);
            Assert.Equal("build-1", m.Session);
            Assert.Equal(AiState.Waiting, m.State);
            Assert.Equal("claude-code", m.Client);
            Assert.Equal("Roda build", m.Name);
        }

        [Fact]
        public void DashReadsTheHookFromStandardInput()
        {
            string hook = "{\"session_id\":\"abc-123\",\"cwd\":\"C:\\\\Code\\\\Roda\",\"hook_event_name\":\"Stop\"}";
            var m = AiStateMessage.FromArgs(new[] { "-", "done", "client=claude-code" }, () => hook);
            Assert.Equal("abc-123", m.Session);
            Assert.Equal(@"C:\Code\Roda", m.Cwd);
            Assert.Equal(AiState.Done, m.State);
        }

        [Fact]
        public void DashReadsAgysConversation()
        {
            string hook = "{\"conversationId\":\"0b1c-9\",\"cwd\":\"D:\\\\work\",\"hookEventName\":\"Stop\"}";
            var m = AiStateMessage.FromArgs(new[] { "-", "done", "client=agy" }, () => hook);
            Assert.Equal("0b1c-9", m.Session);
            Assert.Equal(@"D:\work", m.Cwd);
        }

        [Fact]
        public void DashReadsCodexsJsonArgument()
        {
            string payload = "{\"type\":\"agent-turn-complete\",\"thread-id\":\"t-9\",\"cwd\":\"D:\\\\work\"}";
            var m = AiStateMessage.FromArgs(new[] { "-", "done", "client=codex-cli", payload }, () => throw new InvalidOperationException("stdin must not be read"));
            Assert.Equal("t-9", m.Session);
            Assert.Equal(@"D:\work", m.Cwd);
        }

        [Theory]
        [InlineData("")]
        [InlineData("only-session")]
        [InlineData("s sleeping")]
        public void BadWordsGiveTheUsage(string line)
        {
            string[] words = line.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            Assert.Throws<FormatException>(() => AiStateMessage.FromArgs(words, null));
        }

        [Fact]
        public void DashWithoutAHookIsRefused()
        {
            Assert.Throws<FormatException>(() => AiStateMessage.FromArgs(new[] { "-", "done" }, () => ""));
        }

        [Fact]
        public void RoundTripsOverThePipeAndCutsLongText()
        {
            var m = new AiStateMessage { Session = new string('s', 500), State = AiState.Working, Client = "claude-code", Hwnd = 12345, Pid = 77 };
            var back = AiStateMessage.FromJson(m.ToJson());
            Assert.Equal(AiStateMessage.MaxLength, back.Session.Length);
            Assert.Equal(AiState.Working, back.State);
            Assert.Equal(12345, back.Hwnd);
            Assert.Equal(77, back.Pid);
            Assert.Throws<FormatException>(() => AiStateMessage.FromJson("{\"state\":\"done\"}"));
            Assert.Throws<FormatException>(() => AiStateMessage.FromJson("nonsense"));
        }
    }

    public class SessionTests
    {
        private static readonly DateTime T0 = new DateTime(2026, 12, 7, 10, 0, 0);

        private static AiStateMessage M(string id, AiState s, string cwd = null, long hwnd = 0) =>
            new AiStateMessage { Session = id, State = s, Client = "claude-code", Cwd = cwd, Hwnd = hwnd };

        [Fact]
        public void WaitingStartsAndStopsOnce()
        {
            var list = new AiSessions();
            Assert.False(list.Apply(M("a", AiState.Working), T0).StartedWaiting);
            var c = list.Apply(M("a", AiState.Waiting), T0.AddSeconds(1));
            Assert.True(c.StartedWaiting);
            Assert.Null(list.Apply(M("a", AiState.Waiting), T0.AddSeconds(2)));   // no second alert
            Assert.True(list.Apply(M("a", AiState.Working), T0.AddSeconds(3)).StoppedWaiting);
        }

        [Fact]
        public void EndedTakesTheSessionOff()
        {
            var list = new AiSessions();
            list.Apply(M("a", AiState.Waiting), T0);
            var c = list.Apply(M("a", AiState.Ended), T0.AddMinutes(1));
            Assert.True(c.StoppedWaiting);
            Assert.Empty(list.All);
            Assert.Null(list.Apply(M("never-seen", AiState.Ended), T0));
        }

        [Fact]
        public void NameIsTheProjectFolderUnlessTheHookGaveOne()
        {
            var list = new AiSessions(id => id == "claude-code" ? "Claude Code" : null);
            list.Apply(M("abcdef123456", AiState.Working), T0);
            Assert.Equal("Claude Code abcdef12", list.All[0].Name);
            list.Apply(M("abcdef123456", AiState.Done, @"C:\Code\Roda\"), T0.AddSeconds(1));
            Assert.Equal("Roda", list.All[0].Name);
            var named = M("abcdef123456", AiState.Working);
            named.Name = "Release notes";
            list.Apply(named, T0.AddSeconds(2));
            Assert.Equal("Release notes", list.All[0].Name);
            list.Apply(M("abcdef123456", AiState.Done), T0.AddSeconds(3));
            Assert.Equal("Release notes", list.All[0].Name);
        }

        [Fact]
        public void IconsKeepTheirOrder()
        {
            var list = new AiSessions();
            list.Apply(M("b", AiState.Working), T0);
            list.Apply(M("a", AiState.Working), T0.AddSeconds(1));
            list.Apply(M("b", AiState.Done), T0.AddSeconds(2));
            Assert.Equal(new[] { "b", "a" }, list.All.Select(s => s.Id).ToArray());
        }

        [Fact]
        public void SameIdFromTwoClientsIsTwoSessions()
        {
            var list = new AiSessions();
            list.Apply(M("1", AiState.Working), T0);
            list.Apply(new AiStateMessage { Session = "1", State = AiState.Done, Client = "codex-cli" }, T0);
            Assert.Equal(2, list.All.Count);
        }

        [Fact]
        public void ClosedWindowsTakeTheirSessionsOff()
        {
            var list = new AiSessions();
            list.Apply(M("a", AiState.Working, hwnd: 100), T0);
            list.Apply(M("b", AiState.Working, hwnd: 200), T0);
            list.Apply(M("c", AiState.Working), T0);   // no window known: kept
            Assert.Equal(1, list.RemoveClosed(h => h == 200));
            Assert.Equal(new[] { "b", "c" }, list.All.Select(s => s.Id).ToArray());
        }

        [Fact]
        public void TheListIsCapped()
        {
            var list = new AiSessions();
            int ended = 0;
            list.Changed += c => { if (c.New == AiState.Ended) ended++; };
            for (int i = 0; i < AiSessions.MaxSessions + 3; i++) list.Apply(M("s" + i, AiState.Working), T0.AddSeconds(i));
            Assert.Equal(AiSessions.MaxSessions, list.All.Count);
            Assert.Equal(3, ended);
            Assert.Null(list.Find("claude-code", "s0"));
        }

        [Fact]
        public void AFullListDropsTheSessionHeardFromLongestAgo_notTheOneWhoseStateChangedLongestAgo()
        {
            var list = new AiSessions();
            for (int i = 0; i < AiSessions.MaxSessions; i++) list.Apply(M("s" + i, AiState.Working), T0.AddSeconds(i));
            list.Apply(M("s0", AiState.Working), T0.AddMinutes(5));   // same state, but still talking
            list.Apply(M("new", AiState.Working), T0.AddMinutes(6));
            Assert.NotNull(list.Find("claude-code", "s0"));
            Assert.Null(list.Find("claude-code", "s1"));
        }

        [Theory]
        [InlineData(@"C:\Code\Roda", "Roda")]
        [InlineData("/home/me/proj/", "proj")]
        [InlineData(@"D:\", @"D:")]
        [InlineData("", null)]
        public void FolderNames(string path, string expected) => Assert.Equal(expected, AiSessions.FolderName(path));
    }
}
