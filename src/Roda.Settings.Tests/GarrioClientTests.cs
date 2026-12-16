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
using System.Linq;
using System.Text.Json;
using System.Threading;
using Roda.Common.Garrio;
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
        public void TheDeveloperFileNamesTheProgramAndItsVariables()
        {
            var options = GarrioOptions.Parse("{\"exe\":\"x.exe\",\"pipe\":\"Garrio.test\",\"env\":{\"A\":\"1\"}}");
            Assert.Equal("x.exe", options.ExePath);
            Assert.Equal("Garrio.test", options.PipeName);
            Assert.Equal("1", options.Environment["A"]);
        }
    }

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

        private sealed class Engine : IDisposable
        {
            public readonly string Pipe = NewPipeName();
            public readonly string Scratch = Path.Combine(Path.GetTempPath(), "garrio-test-" + Guid.NewGuid().ToString("N"));
            public readonly GarrioOptions Options;
            public Engine()
            {
                string prefix = Environment.GetEnvironmentVariable("RODA_TEST_GARRIO_PREFIX");
                string msys2 = Environment.GetEnvironmentVariable("RODA_TEST_GARRIO_MSYS2");
                Directory.CreateDirectory(Scratch);
                Options = new GarrioOptions
                {
                    ExePath = Environment.GetEnvironmentVariable("RODA_TEST_GARRIO_HOST"),
                    PipeName = Pipe,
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
                using var client = new GarrioClient(new GarrioOptions { ExePath = null, PipeName = Pipe }, TimeSpan.FromMilliseconds(100));
                client.Start();
                if (WaitFor(() => client.IsAvailable, 2)) client.Send("quit");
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
                    ("settings", new Dictionary<string, string> { ["display-name"] = "Test User" })));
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
            using var again = new GarrioClient(new GarrioOptions { ExePath = null, PipeName = engine.Pipe });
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

            // "Stop Garrio": the engine ends, the pipe drops, the client sees it and brings an engine back.
            second.Send("quit");
            Assert.True(WaitFor(() => !second.IsAvailable));
            Assert.True(WaitFor(() => second.IsAvailable, 30));
        }
    }
}
