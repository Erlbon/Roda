// 1982C: Roda's read-only MCP server for the user's own AI programs. The protocol runs against made-up data; the pipe
// runs with a made-up provider on a pipe name of its own. Nothing here shows a window or touches Roda's real data.
using System;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using Roda.Common.Mcp;
using Xunit;

namespace Roda.Settings.Tests
{
    public class McpTests
    {
        private static McpToolAnswer Made(string tool) => new McpToolAnswer(true, JsonSerializer.Serialize(new { tool, made = "up" }));

        private static JsonDocument[] Run(Func<string, McpToolAnswer> ask, params string[] lines)
        {
            var input = new MemoryStream(Encoding.UTF8.GetBytes(string.Join("\n", lines) + "\n"));
            var output = new MemoryStream();
            new McpStdioServer(ask).Run(input, output);
            return Encoding.UTF8.GetString(output.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries).Select(l => JsonDocument.Parse(l)).ToArray();
        }

        private const string ModernMeta = "\"_meta\":{\"io.modelcontextprotocol/protocolVersion\":\"2026-07-28\",\"io.modelcontextprotocol/clientCapabilities\":{}}";

        [Fact]
        public void A_modern_client_discovers_lists_and_calls_every_tool()
        {
            var lines = new[]
            {
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"server/discover\",\"params\":{" + ModernMeta + "}}",
                "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\",\"params\":{" + ModernMeta + "}}",
            }.Concat(McpTools.All.Select((t, i) =>
                "{\"jsonrpc\":\"2.0\",\"id\":\"c" + i + "\",\"method\":\"tools/call\",\"params\":{\"name\":\"" + t.Name + "\"," + ModernMeta + "}}")).ToArray();
            JsonElement[] answers = Run(Made, lines).Select(d => d.RootElement).ToArray();

            Assert.Equal(2 + McpTools.All.Count, answers.Length);
            JsonElement discover = answers[0].GetProperty("result");
            Assert.Equal("complete", discover.GetProperty("resultType").GetString());
            Assert.Equal("2026-07-28", discover.GetProperty("supportedVersions")[0].GetString());
            JsonElement tools = answers[1].GetProperty("result").GetProperty("tools");
            Assert.Equal(McpTools.All.Select(t => t.Name), tools.EnumerateArray().Select(t => t.GetProperty("name").GetString()));
            Assert.All(tools.EnumerateArray(), t => Assert.True(t.GetProperty("annotations").GetProperty("readOnlyHint").GetBoolean()));
            for (int i = 0; i < McpTools.All.Count; i++)
            {
                JsonElement call = answers[2 + i].GetProperty("result");
                Assert.False(call.GetProperty("isError").GetBoolean());
                Assert.Contains(McpTools.All[i].Name, call.GetProperty("content")[0].GetProperty("text").GetString());
            }
        }

        [Fact]
        public void A_legacy_client_starts_with_initialize_and_gets_no_answer_to_its_notification()
        {
            JsonElement[] answers = Run(Made,
                "{\"jsonrpc\":\"2.0\",\"id\":0,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"2025-11-25\",\"capabilities\":{},\"clientInfo\":{\"name\":\"x\",\"version\":\"1\"}}}",
                "{\"jsonrpc\":\"2.0\",\"method\":\"notifications/initialized\"}",
                "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/list\"}",
                "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/call\",\"params\":{\"name\":\"roda_screens\",\"arguments\":{}}}").Select(d => d.RootElement).ToArray();

            Assert.Equal(3, answers.Length);
            Assert.Equal("2025-11-25", answers[0].GetProperty("result").GetProperty("protocolVersion").GetString());
            Assert.Equal(McpTools.All.Count, answers[1].GetProperty("result").GetProperty("tools").GetArrayLength());
            Assert.Contains("roda_screens", answers[2].GetProperty("result").GetProperty("content")[0].GetProperty("text").GetString());
        }

        [Theory]
        [InlineData("2025-06-18", "2025-06-18")]
        [InlineData("2024-11-05", "2024-11-05")]
        [InlineData("2025-03-26", "2025-11-25")]
        public void Initialize_answers_with_the_clients_own_version_when_it_is_followed(string asked, string answered)
        {
            JsonElement[] answers = Run(Made, "{\"jsonrpc\":\"2.0\",\"id\":0,\"method\":\"initialize\",\"params\":{\"protocolVersion\":\"" + asked + "\",\"capabilities\":{}}}")
                .Select(d => d.RootElement).ToArray();
            Assert.Equal(answered, answers[0].GetProperty("result").GetProperty("protocolVersion").GetString());
        }

        [Fact]
        public void The_helper_ends_when_the_clients_end_of_its_input_closes()
        {
            using var toServer = new System.IO.Pipes.AnonymousPipeServerStream(PipeDirection.Out);
            using var fromClient = new System.IO.Pipes.AnonymousPipeClientStream(PipeDirection.In, toServer.ClientSafePipeHandle);
            var output = new MemoryStream();
            Task ended = Task.Run(() => new McpStdioServer(Made).Run(fromClient, output));
            Assert.False(ended.Wait(300));
            toServer.Dispose();
            Assert.True(ended.Wait(5000), "the helper did not end when its input closed");
        }

        [Fact]
        public void Rubbish_and_a_huge_line_get_an_error_and_the_next_message_is_still_served()
        {
            string huge = new string('x', McpStdioServer.MaxLine * 4);
            JsonElement[] answers = Run(Made,
                "this is not json", huge, "[1,2]", "{\"jsonrpc\":\"2.0\",\"id\":1,\"method\":\"tools/call\",\"params\":{\"name\":\"delete_everything\"}}",
                "{\"jsonrpc\":\"2.0\",\"id\":2,\"method\":\"tools/list\",\"params\":{\"_meta\":{\"io.modelcontextprotocol/protocolVersion\":\"1900-01-01\"}}}",
                "{\"jsonrpc\":\"2.0\",\"id\":3,\"method\":\"tools/list\"}").Select(d => d.RootElement).ToArray();

            Assert.Equal(new[] { -32700, -32700, -32600, -32602, -32022 }, answers.Take(5).Select(a => a.GetProperty("error").GetProperty("code").GetInt32()));
            Assert.Equal(McpTools.All.Count, answers[5].GetProperty("result").GetProperty("tools").GetArrayLength());
        }

        private static string NewPipeName() => "Roda.Mcp.test." + Guid.NewGuid().ToString("N");

        // a pipe that never answers must fail the test, not hang the whole run
        private static void Within(Action<Action<string>> body)
        {
            string stage = "start";
            Task t = Task.Run(() => body(s => stage = s));
            Assert.True(t.Wait(30000), "stuck at: " + stage);
        }

        [Fact]
        public void With_nothing_listening_the_client_is_told_so_plainly()
        {
            McpToolAnswer a = McpPipe.Ask(NewPipeName(), "roda_windows");
            Assert.False(a.Ok);
            Assert.Equal(McpPipe.NotThere, a.Text);
        }

        [Fact]
        public void The_pipe_answers_known_tools_survives_rubbish_and_is_closed_at_once_when_turned_off()
        {
            Within(mark =>
            {
                string name = NewPipeName();
                using var entered = new ManualResetEventSlim();
                using var release = new ManualResetEventSlim();
                var server = new McpPipeServer(name, tool =>
                {
                    if (tool == "roda_alerts") { entered.Set(); release.Wait(5000); }
                    return JsonSerializer.Serialize(new { tool });
                }, refuseUnelevatedClients: false);
                server.Start();

                mark("first ask");
                McpToolAnswer ok = McpPipe.Ask(name, "roda_screens");
                Assert.True(ok.Ok);
                Assert.Contains("roda_screens", ok.Text);

                // a program that sends rubbish, then one that sends a line far over the limit, then nothing at all
                foreach (string rubbish in new[] { "{\"cmd\":\"quit\"}\n", new string('z', 1000) + "\n" })
                {
                    mark("rubbish " + rubbish.Length);
                    using var raw = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.None);
                    raw.Connect(2000);
                    byte[] bytes = Encoding.UTF8.GetBytes(rubbish);
                    raw.Write(bytes, 0, bytes.Length);
                    Assert.Contains("\"ok\":false", new StreamReader(raw).ReadLine());
                }
                mark("silent");
                using (var silent = new NamedPipeClientStream(".", name, PipeDirection.InOut, PipeOptions.None)) silent.Connect(2000);
                Assert.True(McpPipe.Ask(name, "roda_screens").Ok);

                // turned off while a call is under way: that client gets no data, and the pipe is gone
                mark("in flight");
                Task<McpToolAnswer> inFlight = Task.Run(() => McpPipe.Ask(name, "roda_alerts"));
                Assert.True(entered.Wait(5000));
                mark("dispose");
                server.Dispose();
                release.Set();
                mark("result");
                Assert.False(inFlight.Result.Ok);
                Assert.Equal(McpPipe.NotThere, McpPipe.Ask(name, "roda_screens").Text);
            });
        }

        [Fact]
        public void Only_this_Windows_user_is_let_into_the_pipe()
        {
            Within(mark =>
            {
                string name = NewPipeName();
                using var server = new McpPipeServer(name, tool => "{}", refuseUnelevatedClients: false);
                server.Start();
                mark("wait for the pipe");
                Assert.True(SpinWait.SpinUntil(() => server.OpenPipes.Length > 0, 2000));

                SecurityIdentifier me = WindowsIdentity.GetCurrent().User;
                foreach (NamedPipeServerStream pipe in server.OpenPipes)
                {
                    mark("access rules");
                    var rules = pipe.GetAccessControl().GetAccessRules(true, true, typeof(SecurityIdentifier)).Cast<AccessRule>().ToList();
                    Assert.NotEmpty(rules);
                    var network = new SecurityIdentifier(WellKnownSidType.NetworkSid, null);
                    Assert.All(rules, r => Assert.True(
                        (r.AccessControlType == AccessControlType.Allow && r.IdentityReference.Equals(me)) || (r.AccessControlType == AccessControlType.Deny && r.IdentityReference.Equals(network)),
                        "a rule lets someone else in: " + r.IdentityReference));
                    Assert.Contains(rules, r => r.AccessControlType == AccessControlType.Deny && r.IdentityReference.Equals(network));   // another PC's program, signed in as this user
                    Assert.Equal(me, pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier)));
                }
                mark("dispose");
            });
        }

        [Fact]
        public void Turning_it_off_and_on_quickly_leaves_no_dead_pipe_and_never_joins_another_programs_pipe()
        {
            Within(mark =>
            {
                string name = NewPipeName();
                for (int i = 0; i < 20; i++)
                {
                    var quick = new McpPipeServer(name, tool => "{}", refuseUnelevatedClients: false);
                    quick.Start();
                    quick.Dispose();
                }
                Thread.Sleep(300);
                mark("no pipe left");
                Assert.Equal(McpPipe.NotThere, McpPipe.Ask(name, "roda_screens").Text);

                using var first = new McpPipeServer(name, tool => "{\"from\":\"first\"}", refuseUnelevatedClients: false);
                first.Start();
                using var second = new McpPipeServer(name, tool => "{\"from\":\"second\"}", refuseUnelevatedClients: false);
                second.Start();   // the name is taken: it offers nothing, and does not throw
                mark("first answers");
                Assert.Empty(second.OpenPipes);
                Assert.Contains("first", McpPipe.Ask(name, "roda_screens").Text);

                first.Dispose();
                mark("the name is free: the second takes over");
                Assert.True(SpinWait.SpinUntil(() => second.OpenPipes.Length > 0, 3000));
                Assert.Contains("second", McpPipe.Ask(name, "roda_screens").Text);
            });
        }

        [Fact]
        public void A_program_that_holds_the_name_and_never_reads_does_not_hold_the_helper()
        {
            Within(mark =>
            {
                string name = NewPipeName();
                SecurityIdentifier me = WindowsIdentity.GetCurrent().User;
                var security = new PipeSecurity();
                security.SetOwner(me);   // run as administrator, the Administrators group would own it, and the helper refuses such a pipe unasked
                security.AddAccessRule(new PipeAccessRule(me, PipeAccessRights.FullControl, AccessControlType.Allow));
                using NamedPipeServerStream silent = NamedPipeServerStreamAcl.Create(name, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous, 0, 0, security);
                Task connected = silent.WaitForConnectionAsync();
                mark("ask");
                McpToolAnswer a = McpPipe.Ask(name, "roda_screens");
                Assert.True(connected.IsCompleted);
                Assert.Contains("in time", a.Text);
            });
        }

        [Fact]
        public void A_Roda_that_runs_as_administrator_refuses_a_program_that_does_not()
        {
            if (Environment.IsPrivilegedProcess) return;   // this test run is itself elevated: nothing to refuse
            Within(mark =>
            {
                string name = NewPipeName();
                using var server = new McpPipeServer(name, tool => "{}", refuseUnelevatedClients: true);
                server.Start();
                mark("ask");
                McpToolAnswer a = McpPipe.Ask(name, "roda_screens");
                Assert.False(a.Ok);
                Assert.Contains("administrator", a.Text);
                mark("dispose");
            });
        }
    }
}
