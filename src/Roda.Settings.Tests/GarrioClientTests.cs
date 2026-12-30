// Roda addition (16 Dec 2026, decision 3110B): the client of the Garrio engine. The engine tests use the real engine
// (garrio-host.exe from a Spoke-Garrio build, Demo protocol, no network, no account, no window: the engine is a console
// program started with no window). They run only when these variables name it, so a PC without it skips them:
//   RODA_TEST_GARRIO_HOST    the garrio-host.exe
//   RODA_TEST_GARRIO_PREFIX  the libpurple 3 install folder (its bin and share folders are used)
//   RODA_TEST_GARRIO_MSYS2   the MSYS2 ucrt64\bin folder
//   RODA_TEST_GARRIO_PLUGINS the folder with the protocol plugin DLLs (libdemo.dll)
// Every file the engine writes is in a folder of its own under the system's temp folder, deleted afterwards.
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Text.Json;
using System.Threading;
using Roda.Common.Garrio;
using Roda.Common.Spokes;
using Xunit;

namespace Roda.Settings.Tests
{
    public sealed class RealEngineFactAttribute : FactAttribute
    {
        public RealEngineFactAttribute()
        {
            if (Environment.GetEnvironmentVariable("RODA_TEST_GARRIO_HOST") == null)
                Skip = "RODA_TEST_GARRIO_HOST is not set (no Garrio engine on this PC)";
        }
    }

    public class GarrioOptionsTests
    {
        [Fact]
        public void A_damaged_dev_file_falls_back_to_the_Spokes_own_engine()
        {
            string folder = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "roda-garrio-" + Guid.NewGuid().ToString("N"));
            System.IO.Directory.CreateDirectory(folder);
            try
            {
                System.IO.File.WriteAllText(System.IO.Path.Combine(folder, GarrioOptions.DevFileName), "{ not json");
                Assert.Equal(GarrioOptions.SpokeExePath, GarrioOptions.Load(folder).ExePath);
            }
            finally { System.IO.Directory.Delete(folder, true); }
        }

        [Fact]
        public void TheDeveloperFileNamesTheProgramAndItsVariables()
        {
            var options = GarrioOptions.Parse("{\"exe\":\"x.exe\",\"pipe\":\"Garrio.test\",\"env\":{\"A\":\"1\"}}");
            Assert.Equal("x.exe", options.ExePath);
            Assert.Equal("Garrio.test", options.PipeName);
            Assert.Equal("1", options.Environment["A"]);
        }
    }

    // One after the other: a changed key is announced to every client in the process, also to the client of another test
    [Collection("Garrio secrets")]
    public class GarrioClientTests
    {
        private static string NewPipeName() => "Garrio.test." + Guid.NewGuid().ToString("N");

        private static bool WaitFor(Func<bool> condition, int seconds = 20)
        {
            var end = DateTime.UtcNow.AddSeconds(seconds);
            while (DateTime.UtcNow < end)
            {
                if (condition()) return true;
                Thread.Sleep(50);
            }
            return condition();
        }

        [Fact]
        public void WithoutTheEngineProgramTheClientIsMissingAndGreysOut()
        {
            string nowhere = Path.Combine(Path.GetTempPath(), "garrio-none-" + Guid.NewGuid().ToString("N"), "garrio-host.exe");
            using var client = new GarrioClient(new GarrioOptions { ExePath = nowhere, PipeName = NewPipeName() }, TimeSpan.FromMilliseconds(100));
            client.Start();
            Assert.True(WaitFor(() => client.State == GarrioState.Missing, 5));
            Assert.False(client.IsAvailable);
            Assert.Equal("Garrio is not installed", client.Reason);
            Assert.False(client.Send("protocols"));
        }

        [Fact]
        public void AnEngineThatTakesLongIsStarting_NotFailed()
        {
            // Runs for a few seconds without opening a pipe, and ends by itself
            string slow = Path.Combine(Path.GetTempPath(), "garrio-slow-" + Guid.NewGuid().ToString("N") + ".cmd");
            File.WriteAllText(slow, "@ping -n 8 127.0.0.1 >nul");
            string pipe = NewPipeName();
            var states = new ConcurrentQueue<GarrioState>();
            try
            {
                using var client = new GarrioClient(new GarrioOptions { ExePath = slow, PipeName = pipe, StartTimeout = TimeSpan.FromMilliseconds(300) });
                client.StateChanged += states.Enqueue;
                client.Start();
                Thread.Sleep(2000);
                Assert.Equal("Garrio is starting", client.Reason);
                using var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                    PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                Assert.True(WaitFor(() => client.State == GarrioState.Connected, 5));
                Assert.DoesNotContain(GarrioState.Failed, states);
            }
            finally { File.Delete(slow); }
        }

        [Fact]
        public void AStoredPasswordAnswersByItselfAndARejectedOneIsAskedOfTheUser()
        {
            var secrets = new GarrioSecrets("Roda/Garrio/test-" + Guid.NewGuid().ToString("N"));
            string pipe = NewPipeName();
            using var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var client = new GarrioClient(new GarrioOptions { PipeName = pipe, Secrets = secrets }, TimeSpan.FromMilliseconds(100));
            var events = new Events(client);
            try
            {
                secrets.SetAccountSecret("prpl-ircv3", "anna", "stored password");
                client.Start();
                Assert.True(server.WaitForConnectionAsync().Wait(5000));
                using var reader = new StreamReader(server);
                using var writer = new StreamWriter(server) { AutoFlush = true };
                const string needed = "{\"event\":\"password_needed\",\"account\":\"acc1\",\"protocol\":\"prpl-ircv3\",\"name\":\"anna\"";

                writer.WriteLine(needed + "}");
                var answer = reader.ReadLineAsync();
                Assert.True(answer.Wait(5000));
                Assert.Contains("\"set_password\"", answer.Result);
                Assert.Contains("stored password", answer.Result);
                Assert.Null(events.Wait("password_needed", seconds: 1));

                writer.WriteLine(needed + ",\"error\":\"rejected\"}");
                Assert.NotNull(events.Wait("password_needed", seconds: 5));

                var typed = reader.ReadLineAsync();
                Assert.True(client.SetPassword("acc1", "prpl-ircv3", "anna", "typed password"));
                Assert.True(typed.Wait(5000));
                Assert.Contains("typed password", typed.Result);
                Assert.Equal("typed password", secrets.AccountSecret("prpl-ircv3", "anna"));

                // A sign-in the protocol made itself is kept the same way, and is not passed on
                writer.WriteLine("{\"event\":\"password_changed\",\"account\":\"acc1\",\"protocol\":\"prpl-ircv3\",\"name\":\"anna\",\"password\":\"new token\"}");
                writer.WriteLine(needed + ",\"error\":\"again\"}");
                Assert.NotNull(events.Wait("password_needed", b => b.GetProperty("error").GetString() == "again", seconds: 5));
                Assert.Equal("new token", secrets.AccountSecret("prpl-ircv3", "anna"));

                // The engine's own copy of one may go once it is stored here
                var kept = reader.ReadLineAsync();
                writer.WriteLine("{\"event\":\"password_changed\",\"account\":\"acc1\",\"protocol\":\"prpl-ircv3\",\"name\":\"anna\",\"password\":\"newer token\",\"copy\":7}");
                Assert.True(kept.Wait(5000));
                Assert.Contains("\"password_kept\"", kept.Result);
                Assert.Contains("\"copy\":7", kept.Result);
                Assert.Equal("newer token", secrets.AccountSecret("prpl-ircv3", "anna"));
            }
            finally { secrets.ForgetAccountSecret("prpl-ircv3", "anna"); }
        }

        [Fact]
        public void ASignInThatCannotBeStoredKeepsTheConnection_AndIsUsedWhileRodaRuns()
        {
            var secrets = new GarrioSecrets("Roda/Garrio/test-" + Guid.NewGuid().ToString("N"));
            string pipe = NewPipeName();
            using var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var client = new GarrioClient(new GarrioOptions { PipeName = pipe, Secrets = secrets }, TimeSpan.FromMilliseconds(100));
            string told = null;
            client.SignInNotStored += name => told = name;
            client.Start();
            Assert.True(server.WaitForConnectionAsync().Wait(5000));
            using var reader = new StreamReader(server);
            using var writer = new StreamWriter(server) { AutoFlush = true };

            string token = new string('t', 5000);   // Credential Manager takes 2557 characters
            string changed = "{\"event\":\"password_changed\",\"account\":\"acc1\",\"protocol\":\"prpl-ircv3\",\"name\":\"anna\",\"password\":\"" + token + "\"";
            string needed = "{\"event\":\"password_needed\",\"account\":\"acc1\",\"protocol\":\"prpl-ircv3\",\"name\":\"anna\"}";

            // The engine keeps its copy then: no "password_kept", and nobody is warned
            writer.WriteLine(changed + ",\"copy\":1}");
            writer.WriteLine(needed);
            var first = reader.ReadLineAsync();
            Assert.True(first.Wait(5000));
            Assert.Contains("\"set_password\"", first.Result);
            Assert.Null(told);

            writer.WriteLine(changed + "}");
            writer.WriteLine(needed);

            var answer = reader.ReadLineAsync();
            Assert.True(answer.Wait(5000));
            Assert.Contains(token, answer.Result);
            Assert.Equal("anna", told);
            Assert.Null(secrets.AccountSecret("prpl-ircv3", "anna"));
        }

        [Theory]
        [InlineData("history closed, rows kept in memory: Wrong password provided", GarrioHistoryState.WrongKey)]
        [InlineData("history closed, rows kept in memory: Not a zip archive", GarrioHistoryState.Unreadable)]   // engine 0.1.2, damaged file
        [InlineData("A saved history file could not be read (Not a zip archive). It is kept as x, and new messages go to a new file.", GarrioHistoryState.OpenEncrypted)]
        public void OnlyARefusedKeyIsCalledAWrongKey(string error, GarrioHistoryState state)
        {
            string pipe = NewPipeName();
            using var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var client = new GarrioClient(new GarrioOptions { PipeName = pipe, Secrets = new GarrioSecrets("Roda/Garrio/test-" + Guid.NewGuid().ToString("N")) }, TimeSpan.FromMilliseconds(100));
            var events = new Events(client);
            client.Start();
            Assert.True(server.WaitForConnectionAsync().Wait(5000));
            using var writer = new StreamWriter(server) { AutoFlush = true };
            writer.WriteLine("{\"event\":\"history_open\",\"ok\":true,\"encrypted\":true}");
            writer.WriteLine("{\"event\":\"error\",\"text\":\"" + error + "\"}");
            Assert.NotNull(events.Wait("error", seconds: 5));
            Assert.Equal(state, client.HistoryState);
        }

        [Fact]
        public void AfterAChangeOfKeyTheOldOneIsSentUntilTheEngineIsDone_andAnOlderEngineGoesOnWithIt()
        {
            var secrets = new GarrioSecrets("Roda/Garrio/test-" + Guid.NewGuid().ToString("N"));
            string pipe = NewPipeName();
            using var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var client = new GarrioClient(new GarrioOptions { PipeName = pipe, Secrets = secrets }, TimeSpan.FromMilliseconds(100));
            var events = new Events(client);
            try
            {
                secrets.SetHistoryKey("the old key");
                secrets.ChangeHistoryKey("the old key", "the new key");
                client.Start();
                Assert.True(server.WaitForConnectionAsync().Wait(5000));
                using var reader = new StreamReader(server);
                using var writer = new StreamWriter(server) { AutoFlush = true };
                string Answer(string line)
                {
                    writer.WriteLine(line);
                    var sent = reader.ReadLineAsync();
                    Assert.True(sent.Wait(5000));
                    return sent.Result;
                }

                string older = Answer("{\"event\":\"ready\"}");
                Assert.Contains("the old key", older);
                Assert.DoesNotContain("the new key", older);

                string both = Answer("{\"event\":\"ready\",\"history_key_change\":true}");
                Assert.Contains("\"old_password\":\"the old key\"", both);
                Assert.Contains("\"password\":\"the new key\"", both);

                writer.WriteLine("{\"event\":\"history_open\",\"ok\":true,\"encrypted\":true,\"old_key_needed\":true}");
                Assert.NotNull(events.Wait("history_open", seconds: 5));
                Assert.Equal("the old key", secrets.OldHistoryKey);
                writer.WriteLine("{\"event\":\"history_open\",\"ok\":true,\"encrypted\":true,\"old_key_needed\":false}");
                Assert.NotNull(events.Wait("history_open", b => !b.GetProperty("old_key_needed").GetBoolean(), seconds: 5));
                Assert.Null(secrets.OldHistoryKey);
                Assert.Equal("the new key", secrets.HistoryKey);
            }
            finally { secrets.ForgetHistoryKey(); }
        }

        [Fact]
        public void AForgottenKeyClosesHistory_andAnEarlierAnswerDoesNotShowItOpenAgain()
        {
            var secrets = new GarrioSecrets("Roda/Garrio/test-" + Guid.NewGuid().ToString("N"));
            string pipe = NewPipeName();
            using var server = new NamedPipeServerStream(pipe, PipeDirection.InOut, 1, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            using var client = new GarrioClient(new GarrioOptions { PipeName = pipe, Secrets = secrets }, TimeSpan.FromMilliseconds(100));
            try
            {
                secrets.SetHistoryKey("the key");
                client.Start();
                Assert.True(server.WaitForConnectionAsync().Wait(5000));
                using var reader = new StreamReader(server);
                using var writer = new StreamWriter(server) { AutoFlush = true };
                string SentAfter(Action act)
                {
                    var line = reader.ReadLineAsync();   // first: a write to this pipe waits for its reader
                    act();
                    Assert.True(line.Wait(5000));
                    return line.Result;
                }

                Assert.Contains("\"history_open\"", SentAfter(() => writer.WriteLine("{\"event\":\"ready\",\"history_close\":true}")));
                Assert.Contains("\"history_close\"", SentAfter(secrets.ForgetHistoryKey));

                writer.WriteLine("{\"event\":\"history_open\",\"ok\":true,\"encrypted\":true}");   // to the key before it was forgotten
                writer.WriteLine("{\"event\":\"history_closed\"}");
                Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.KeyNeeded, 5));
            }
            finally { secrets.ForgetHistoryKey(); }
        }

        private sealed class Engine : IDisposable
        {
            public readonly string Pipe = NewPipeName();
            public readonly string Scratch = Path.Combine(Path.GetTempPath(), "garrio-test-" + Guid.NewGuid().ToString("N"));
            public readonly GarrioOptions Options;
            /// <summary>Credentials of this test only: never the real ones.</summary>
            public readonly GarrioSecrets Secrets = new GarrioSecrets("Roda/Garrio/test-" + Guid.NewGuid().ToString("N"));
            /// <summary>For a client that has no program to start and so can only find the running engine.</summary>
            public GarrioOptions NoProgram => new GarrioOptions { ExePath = null, PipeName = Pipe, Secrets = Secrets };
            public string DataDir => Path.Combine(Scratch, "data");
            public Engine()
            {
                string prefix = Environment.GetEnvironmentVariable("RODA_TEST_GARRIO_PREFIX");
                string msys2 = Environment.GetEnvironmentVariable("RODA_TEST_GARRIO_MSYS2");
                Directory.CreateDirectory(Scratch);
                Options = new GarrioOptions
                {
                    ExePath = Environment.GetEnvironmentVariable("RODA_TEST_GARRIO_HOST"),
                    PipeName = Pipe,
                    Secrets = Secrets,
                    Environment = new Dictionary<string, string>
                    {
                        ["PATH"] = Path.Combine(prefix, "bin") + ";" + msys2 + ";" + Environment.GetEnvironmentVariable("PATH"),
                        ["GSETTINGS_BACKEND"] = "memory",
                        ["GSETTINGS_SCHEMA_DIR"] = Path.Combine(prefix, "share", "glib-2.0", "schemas"),
                        ["PURPLE_PLUGINS_SKIP"] = "1",
                        ["PURPLE_PLUGIN_PATH"] = Environment.GetEnvironmentVariable("RODA_TEST_GARRIO_PLUGINS"),
                        ["GARRIO_DATA_DIR"] = Path.Combine(Scratch, "data")
                    }
                };
            }
            public void Dispose()
            {
                // the engine may already be gone; if it is still there, a client ends it
                using (var client = new GarrioClient(NoProgram, TimeSpan.FromMilliseconds(100)))
                {
                    client.Start();
                    if (WaitFor(() => client.IsAvailable, 2)) client.Send("quit");
                }
                Secrets.ForgetHistoryKey();
                Thread.Sleep(500);
                try { Directory.Delete(Scratch, true); } catch (IOException) { }
            }
        }

        private sealed class Events
        {
            private readonly ConcurrentQueue<(string Name, JsonElement Body)> _seen = new();
            public Events(GarrioClient client) { client.EventReceived += (n, b) => _seen.Enqueue((n, b)); }
            public JsonElement? Wait(string name, Func<JsonElement, bool> where = null, int seconds = 20)
            {
                JsonElement? found = null;
                int skip = 0;
                WaitFor(() =>
                {
                    foreach (var (n, b) in _seen.Skip(skip).ToList())
                    {
                        skip++;
                        if (n == name && (where == null || where(b))) { found = b; return true; }
                    }
                    return false;
                }, seconds);
                return found;
            }
        }

        [RealEngineFact]
        public void StartsTheEngineChatsThroughTheDemoProtocolAndLeavesItRunning()
        {
            using var engine = new Engine();
            using (var client = new GarrioClient(engine.Options))
            {
                var events = new Events(client);
                client.Start();   // no engine runs: the client starts it
                Assert.NotNull(events.Wait("ready"));
                Assert.True(client.IsAvailable);

                Assert.True(client.Send("add_account", ("protocol", "prpl-demo"), ("name", "test-user"),
                    ("settings", new Dictionary<string, object> { ["display-name"] = "Test User" })));
                var connected = events.Wait("account_state", b => b.GetProperty("state").GetInt32() == 2);
                Assert.NotNull(connected);
                string account = connected.Value.GetProperty("account").GetString();

                client.Send("open_dm", ("account", account), ("contact", "echo"));
                var conversation = events.Wait("conversation");
                Assert.NotNull(conversation);
                string id = conversation.Value.GetProperty("conversation").GetString();

                client.Send("send", ("account", account), ("conversation", id), ("text", "hello from Roda"));
                Assert.NotNull(events.Wait("sent", b => b.GetProperty("ok").GetBoolean()));
                Assert.NotNull(events.Wait("message", b => b.GetProperty("from").GetString() == "echo"
                    && b.GetProperty("text").GetString().Contains("hello from Roda")));
            }

            // The client left (3110B): the engine stays, and a client that has no program to start finds it again.
            using var again = new GarrioClient(engine.NoProgram);
            var againEvents = new Events(again);
            again.Start();
            Assert.NotNull(againEvents.Wait("ready"));
            Assert.True(again.IsAvailable);
        }

        [RealEngineFact]
        public void ConnectsToARunningEngineWithoutStartingAnotherAndStartsOneAgainWhenItEnds()
        {
            using var engine = new Engine();
            using var first = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            first.Start();
            Assert.True(WaitFor(() => first.IsAvailable));
            first.Dispose();   // leaves the engine running

            // The program is known, an engine runs: a new client must connect to it, not start a second (which would exit with 3).
            string pipeUsers() => string.Join(",", System.Diagnostics.Process.GetProcessesByName("garrio-host").Select(p => p.Id));
            string before = pipeUsers();
            using var second = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            second.Start();
            Assert.True(WaitFor(() => second.IsAvailable));
            Assert.Equal(before, pipeUsers());

            // Quit command: the engine ends, the pipe drops, the client sees it and brings an engine back.
            second.Send("quit");
            Assert.True(WaitFor(() => !second.IsAvailable));
            Assert.True(WaitFor(() => second.IsAvailable, 30));
        }

        // ---- 3111B and 3112B: the history key lives in Credential Manager and is sent after every "ready" ----

        private const string Sentence = "history sentence from Roda";

        /// <summary>One Demo chat; returns when the echo is back.</summary>
        private static void Chat(GarrioClient client, Events events)
        {
            Assert.True(WaitFor(() => client.IsAvailable));
            Assert.True(client.AddAccount("prpl-demo", "test-user", new Dictionary<string, object> { ["display-name"] = "Test User" }));
            var connected = events.Wait("account_state", b => b.GetProperty("state").GetInt32() == 2);
            Assert.NotNull(connected);
            string account = connected.Value.GetProperty("account").GetString();
            client.Send("open_dm", ("account", account), ("contact", "echo"));
            string id = events.Wait("conversation").Value.GetProperty("conversation").GetString();
            client.Send("send", ("account", account), ("conversation", id), ("text", Sentence));
            Assert.NotNull(events.Wait("message", b => b.GetProperty("from").GetString() == "echo"));
        }

        [RealEngineFact]
        public void EnableAccountBringsADisabledDemoAccountBackOnline()
        {
            using var engine = new Engine();
            using var client = new GarrioClient(engine.Options);
            var events = new Events(client);
            client.Start();
            Assert.True(WaitFor(() => client.IsAvailable));
            Assert.True(client.AddAccount("prpl-demo", "test-user", new Dictionary<string, object> { ["display-name"] = "Test User" }));
            string account = events.Wait("account_state", b => b.GetProperty("state").GetInt32() == 2).Value.GetProperty("account").GetString();

            client.Send("disable_account", ("account", account));
            Assert.NotNull(events.Wait("account_state", b => b.GetProperty("state").GetInt32() == 0));
            client.Send("enable_account", ("account", account));
            Assert.NotNull(events.Wait("account_state", b => b.GetProperty("state").GetInt32() == 2));
        }

        private static string[] Archives(Engine engine) =>
            Directory.Exists(engine.DataDir)
                ? Directory.GetFiles(engine.DataDir, "*.csv.zip", SearchOption.AllDirectories)
                : Array.Empty<string>();

        /// <summary>Chats with this key, ends the engine with quit (which writes the archive) and returns the archive's path.</summary>
        private static string MakeArchive(Engine engine, string key)
        {
            engine.Secrets.SetHistoryKey(key);
            using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            var events = new Events(client);
            client.Start();
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.OpenEncrypted));
            Chat(client, events);
            client.Send("quit");
            Assert.True(WaitFor(() => Archives(engine).Length == 1));
            return Archives(engine)[0];
        }

        [RealEngineFact]
        public void TheStoredKeyOpensEncryptedHistoryAfterEveryConnectAndTheArchiveReadsBack()
        {
            using var engine = new Engine();
            string archive = MakeArchive(engine, "correct horse");
            string raw = System.Text.Encoding.Latin1.GetString(File.ReadAllBytes(archive));
            Assert.DoesNotContain(Sentence, raw);   // encrypted at rest

            // The same client brings the engine back after quit; the key is sent again on that connect.
            using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            var events = new Events(client);
            client.Start();
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.OpenEncrypted, 30));
            string conversation = "garrio-dm-echo";
            client.Send("history_months", ("protocol", "prpl-demo"), ("conversation", conversation));
            var months = events.Wait("history_months");
            Assert.NotNull(months);
            string month = months.Value.GetProperty("months")[0].GetString();
            client.Send("history_read", ("protocol", "prpl-demo"), ("conversation", conversation), ("month", month));
            var history = events.Wait("history");
            Assert.NotNull(history);
            Assert.Contains(Sentence, history.Value.GetProperty("csv").GetString());
        }

        [RealEngineFact]
        public void WithoutAKeyHistoryStaysClosedAndSaysSo()
        {
            using var engine = new Engine();
            using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            var events = new Events(client);
            client.Start();
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.KeyNeeded));
            Assert.Null(events.Wait("history_open", seconds: 2));
            Chat(client, events);
            client.Send("quit");
            Thread.Sleep(1500);
            Assert.Empty(Archives(engine));   // history was never opened, so nothing is written
        }

        [RealEngineFact]
        public void AKeyMadeWhileConnectedOpensHistoryWithoutARestart()
        {
            using var engine = new Engine();
            using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            client.Start();
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.KeyNeeded));
            engine.Secrets.SetHistoryKey("correct horse");
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.OpenEncrypted));
        }

        [RealEngineFact]
        public void AfterTheKeyIsForgottenSavedChatsAreNotReadUntilItIsGivenAgain()
        {
            using var engine = new Engine();
            engine.Secrets.SetHistoryKey("correct horse");
            using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            var events = new Events(client);
            client.Start();
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.OpenEncrypted));
            Chat(client, events);
            void Read() => client.Send("history_read", ("protocol", "prpl-demo"), ("conversation", "garrio-dm-echo"),
                ("month", DateTime.UtcNow.ToString("yyyy-MM")));

            engine.Secrets.ForgetHistoryKey();
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.KeyNeeded));
            Read();
            Assert.NotNull(events.Wait("error", b => b.GetProperty("text").GetString().StartsWith("history is not open")));

            engine.Secrets.SetHistoryKey("correct horse");
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.OpenEncrypted));
            Read();
            Assert.NotNull(events.Wait("history"));
        }

        [RealEngineFact]
        public void ANewKeyBesideChatsLockedWithAnotherStartsANewHistoryAndKeepsThem()
        {
            using var engine = new Engine();
            byte[] before = File.ReadAllBytes(MakeArchive(engine, "correct horse"));
            engine.Secrets.ForgetHistoryKey();

            engine.Secrets.SetHistoryKey("battery staple");
            using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            var events = new Events(client);
            client.Start();
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.OpenEncrypted, 30));
            Assert.True(WaitFor(() => !engine.Secrets.HistoryKeyIsNew));
            Chat(client, events);
            client.Send("quit");
            Assert.True(WaitFor(() => Archives(engine).Length == 2));
            Assert.Equal(before, File.ReadAllBytes(Assert.Single(Archives(engine), a => a.Contains("history-locked"))));
        }

        [RealEngineFact]
        public void AWrongKeyClosesHistoryAndLeavesTheArchiveUntouched()
        {
            using var engine = new Engine();
            string archive = MakeArchive(engine, "correct horse");
            byte[] before = File.ReadAllBytes(archive);

            engine.Secrets.EnterHistoryKey("wrong horse");
            using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            var events = new Events(client);
            client.Start();
            // The engine reads an existing archive only when it has rows to add, so the wrong key shows after the first
            // message, within the engine's few seconds between writes (not at history_open: engine behaviour, 16 Dec 2026).
            Chat(client, events);
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.WrongKey, 30));
            client.Send("quit");
            Thread.Sleep(1500);
            Assert.Equal(before, File.ReadAllBytes(archive));
        }

        [RealEngineFact]
        public void ADamagedArchiveIsNotCalledAWrongKey()
        {
            using var engine = new Engine();
            string archive = MakeArchive(engine, "correct horse");
            File.WriteAllText(archive, "not a zip");

            using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            var events = new Events(client);
            var states = new ConcurrentQueue<GarrioHistoryState>();
            client.HistoryStateChanged += states.Enqueue;
            client.Start();
            Chat(client, events);
            // 0.1.2 closes history ("history closed, ..."); newer engines set the file aside and say so
            Assert.NotNull(events.Wait("error", b => b.GetProperty("text").GetString().Contains("istory"), 30));
            Assert.DoesNotContain(GarrioHistoryState.WrongKey, states);
        }

        [RealEngineFact]
        public void AnUnencryptedHistoryOpensOnlyAfterTheRecordedConfirm()
        {
            using var engine = new Engine();
            using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            client.Start();
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.KeyNeeded));   // blank, not confirmed: not opened

            engine.Secrets.ConfirmPlainHistory();
            client.OpenHistory();
            Assert.True(WaitFor(() => client.HistoryState == GarrioHistoryState.OpenPlain));
        }

        [RealEngineFact]
        public void OlderMonthsAreReadPastOneThatIsDamaged()
        {
            using var engine = new Engine();
            engine.Secrets.ConfirmPlainHistory();
            using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
            var events = new Events(client);
            var gate = new object();
            var model = new SomeRoomModel(client.Send);
            client.HistoryStateChanged += state => { lock (gate) model.SetHistory(state); };
            client.EventReceived += (name, body) => { lock (gate) model.Handle(name, body); };
            client.Start();
            Chat(client, events);
            Assert.True(WaitFor(() => Archives(engine).Length == 1));
            string folder = Path.GetDirectoryName(Archives(engine)[0]);
            File.WriteAllText(Path.Combine(folder, "2020-02.csv.zip"), "not a zip");
            using (var zip = System.IO.Compression.ZipFile.Open(Path.Combine(folder, "2020-01.csv.zip"), System.IO.Compression.ZipArchiveMode.Create))
            using (var csv = new StreamWriter(zip.CreateEntry("messages.csv").Open()))
                csv.Write("time,from,own,text,id,attachments\n\"2020-01-02T10:00:00Z\",\"echo\",0,\"long ago\",\"old1\",\"\"\n");

            var chat = model.Conversations.Single();
            lock (gate) model.Select(chat);
            Assert.True(WaitFor(() =>
            {
                lock (gate)
                {
                    model.LoadOlder(chat);
                    return chat.Lines[0].Text == "long ago";
                }
            }));
        }

        [RealEngineFact]
        public void AnAccountSecretGoesToTheEngineOnlyInAddAccount()
        {
            using var engine = new Engine();
            engine.Secrets.SetAccountSecret("prpl-demo", "test-user", "account secret");
            try
            {
                using var client = new GarrioClient(engine.Options, TimeSpan.FromMilliseconds(200));
                var events = new Events(client);
                client.Start();
                Assert.True(WaitFor(() => client.IsAvailable));
                Assert.True(client.AddAccount("prpl-demo", "test-user", new Dictionary<string, object> { ["display-name"] = "Test User" }));
                Assert.NotNull(events.Wait("account_state", b => b.GetProperty("state").GetInt32() == 2));
                Assert.Null(events.Wait("error", seconds: 1));
            }
            finally { engine.Secrets.ForgetAccountSecret("prpl-demo", "test-user"); }
        }
    }

    public class WindowsCredentialsTests
    {
        public static TheoryData<string> Secrets => new() { "pässword with ünicode", new string('t', 2557) };

        [Theory]
        [MemberData(nameof(Secrets))]
        public void ASecretIsWrittenReadBackAndDeleted(string secret)
        {
            string target = "Roda/Garrio/test-" + Guid.NewGuid().ToString("N");
            try
            {
                Assert.Null(WindowsCredentials.Read(target));
                WindowsCredentials.Write(target, secret);
                Assert.Equal(secret, WindowsCredentials.Read(target));
            }
            finally
            {
                WindowsCredentials.Delete(target);
            }
            Assert.Null(WindowsCredentials.Read(target));
        }
    }

    // 3250B-3253A (16 Dec 2026): Garrio as a part of the Spoke Manager
    public class GarrioPartTests
    {
        [Fact]
        public void TheListsGarrioRowPutsTheProgramWhereRodaLooksForIt()
        {
            var part = SpokeList.BuiltInList().Single(p => p.Id == "garrio");
            Assert.Contains("GPL", part.Licence);
            string spokes = Path.Combine(Path.GetTempPath(), "spokes-folder");
            string folder = SpokeList.ResolveFolder(part.Folder, new PartPlaces { SpokesFolder = spokes });
            Assert.Equal(Path.GetFileName(Path.GetDirectoryName(GarrioOptions.SpokeExePath)), Path.GetFileName(folder));
            Assert.Equal(Path.GetFileName(GarrioOptions.SpokeExePath), part.Check);
        }

        [Theory]
        [InlineData(false, false, GarrioState.Stopped, true)]    // never opened, no program, no engine running
        [InlineData(false, true, GarrioState.Stopped, false)]    // never opened, the program is there
        [InlineData(true, false, GarrioState.Missing, true)]     // opened, the client found no program
        [InlineData(true, true, GarrioState.Connecting, false)]
        [InlineData(true, false, GarrioState.Failed, false)]     // not installed is not the same as did not start
        public void GetSpokeGarrioShowsOnlyWhileTheEngineIsNotOnThisPc(bool started, bool there, GarrioState state, bool shown)
        {
            Assert.Equal(shown, SomeRoomModel.EngineMissing(started, there, state));
        }

        [Fact]
        public async System.Threading.Tasks.Task QuitSendsTheCommandAndWaitsUntilTheEngineIsGone()
        {
            string name = "Garrio.test." + Guid.NewGuid().ToString("N");
            using var server = new System.IO.Pipes.NamedPipeServerStream(name, System.IO.Pipes.PipeDirection.InOut, 1,
                System.IO.Pipes.PipeTransmissionMode.Byte, System.IO.Pipes.PipeOptions.Asynchronous | System.IO.Pipes.PipeOptions.CurrentUserOnly);
            string received = null;
            var engine = System.Threading.Tasks.Task.Run(async () =>
            {
                await server.WaitForConnectionAsync();
                received = await new StreamReader(server).ReadLineAsync();
                server.Dispose();   // the engine ends: its pipe goes
            });
            bool gone = await GarrioClient.QuitEngineAsync(new GarrioOptions { PipeName = name }, TimeSpan.FromSeconds(5));
            await engine;
            Assert.True(gone);
            Assert.Equal("quit", JsonDocument.Parse(received).RootElement.GetProperty("cmd").GetString());
        }

        [Fact]
        public async System.Threading.Tasks.Task QuitWithNoEngineThereIsDoneAtOnce()
        {
            Assert.True(await GarrioClient.QuitEngineAsync(new GarrioOptions { PipeName = "Garrio.test." + Guid.NewGuid().ToString("N") }, TimeSpan.FromSeconds(5)));
        }
    }
}
