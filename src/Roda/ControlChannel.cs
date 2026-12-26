// Roda addition (new file, 6 Dec 2026). Licensed under the Apache License 2.0.
// 1804A: a control channel for scripts and AI assistants. A named pipe that only this Windows user, in this Windows
// session, can open (PipeOptions.CurrentUserOnly, the session id in the name). One request, one answer, each a single
// line of JSON:   {"cmd":"status","args":{...}}   ->   {"ok":true,"result":{...}}  or  {"ok":false,"error":"..."}
// 1806B: the server runs only while "Developer tools" is ticked in Roda Settings, and never in RodaPE.
// The same commands from a terminal: Roda.exe /ctl <command> [action] [name=value ...]  (prints the answer).
// Roda.Mcp.exe (1805A, tools\Roda.Mcp) speaks this protocol too.

using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;

namespace Roda
{
    /// <summary>The client half: "Roda.exe /ctl ..." (in every build; RodaPE answers that the channel is off).</summary>
    internal static class ControlClient
    {
        internal static string PipeName => "Roda.Control." + Process.GetCurrentProcess().SessionId;

        /// <summary>True when the command line is /ctl; exitCode: 0 ok, 1 Roda answered with an error, 2 no channel
        /// (Roda not running, or Developer tools off).</summary>
        internal static bool TryRunFromCommandLine(string[] args, out int exitCode)
        {
            exitCode = 0;
            int at = Array.FindIndex(args, a => a.TrimStart('/', '-').Equals("ctl", StringComparison.OrdinalIgnoreCase));
            if (at < 0) return false;

            AttachConsole(ATTACH_PARENT_PROCESS);   // Roda.exe is a window program: borrow the terminal to print
            string[] rest = args.Skip(at + 1).ToArray();
            if (rest.Length == 0)
            {
                Write("Usage: Roda.exe /ctl <status|quit|restart|windows|panel|alert|picture|log|setting|ai> [action] [name=value ...]");
                exitCode = 1;
                return true;
            }
            var a = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string word in rest.Skip(1))
            {
                int eq = word.IndexOf('=');
                if (eq > 0) a[word.Substring(0, eq)] = word.Substring(eq + 1);
                else if (!a.ContainsKey("action")) a["action"] = word;
            }
#if RODAPE
            Write("{\"ok\":false,\"error\":\"RodaPE has no control channel.\"}");
            exitCode = 2;
#else
            // started from the terminal in front, this copy may hand Roda the right to bring a window it opens (Settings)
            // to the front; without it Settings came up behind the terminal's window (14 Dec 2026)
            AllowSetForegroundWindow(ASFW_ANY);
            string reply = Send(rest[0], a, 5000);
            if (reply == null)
            {
                Write("{\"ok\":false,\"error\":\"No control channel: Roda is not running, or Developer channel is off in Roda settings.\"}");
                exitCode = 2;
                return true;
            }
            Write(reply);
            exitCode = reply.StartsWith("{\"ok\":true", StringComparison.Ordinal) ? 0 : 1;
#endif
            return true;
        }

        /// <summary>Sends one command and returns the answer line, or null when there is no channel.</summary>
        internal static string Send(string cmd, IDictionary<string, string> args, int timeoutMs)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", PipeName, PipeDirection.InOut, PipeOptions.CurrentUserOnly);
                pipe.Connect(timeoutMs);
                var w = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
                var r = new StreamReader(pipe, Encoding.UTF8);
                w.WriteLine(JsonSerializer.Serialize(new { cmd, args }));
                return r.ReadLine();
            }
            catch (TimeoutException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        private static void Write(string line)
        {
            try { Console.Out.WriteLine(line); Console.Out.Flush(); } catch { }
        }

        private const int ATTACH_PARENT_PROCESS = -1;
        [DllImport("kernel32.dll")] private static extern bool AttachConsole(int pid);
        private const int ASFW_ANY = -1;
        [DllImport("user32.dll")] private static extern bool AllowSetForegroundWindow(int pid);
    }

#if !RODAPE
    /// <summary>The server half, inside the running Roda.</summary>
    internal sealed class ControlServer
    {
        private readonly RodaApplication _app;
        private readonly Common.Settings _settings;
        private readonly DateTime _started = DateTime.Now;
        private CancellationTokenSource _running;   // null while the channel is off

        private ControlServer(RodaApplication app, Common.Settings settings)
        {
            _app = app;
            _settings = settings;
        }

        /// <summary>Runs the server while Developer tools is ticked, and follows the tick (1806B).</summary>
        internal static void Attach(RodaApplication app, Common.Settings settings)
        {
            var server = new ControlServer(app, settings);
            settings.PropertyChanged += (s, e) =>
            {
                if (e.PropertyName == nameof(Common.Settings.EnableDeveloperTools)) server.Follow();
            };
            server.Follow();
        }

        private void Follow()
        {
            if (_settings.EnableDeveloperTools && _running == null) Begin();
            else if (!_settings.EnableDeveloperTools && _running != null) End();
        }

        private void Begin()
        {
            _running = new CancellationTokenSource();
            CancellationToken off = _running.Token;
            new Thread(() => Serve(off)) { IsBackground = true, Name = "Roda control channel" }.Start();
            ManagedShell.Common.Logging.ShellLogger.Info($"ControlChannel: open on pipe {ControlClient.PipeName} (Developer tools on).");
        }

        private void End()
        {
            _running.Cancel();   // ends the wait for a client
            _running = null;
            ManagedShell.Common.Logging.ShellLogger.Info("ControlChannel: closed (Developer tools off).");
        }

        private void Serve(CancellationToken off)
        {
            while (!off.IsCancellationRequested)
            {
                try
                {
                    using var pipe = new NamedPipeServerStream(ControlClient.PipeName, PipeDirection.InOut, 1,
                        PipeTransmissionMode.Byte, PipeOptions.CurrentUserOnly | PipeOptions.Asynchronous);   // without Asynchronous nothing ends the wait
                    pipe.WaitForConnectionAsync(off).GetAwaiter().GetResult();
                    var r = new StreamReader(pipe, Encoding.UTF8);
                    var w = new StreamWriter(pipe, new UTF8Encoding(false)) { AutoFlush = true };
                    string line = r.ReadLine();
                    if (off.IsCancellationRequested) return;   // connected before the channel was switched off
                    Action after = null;
                    string answer = Answer(line, ref after);
                    w.WriteLine(answer);
                    pipe.WaitForPipeDrain();
                    after?.Invoke();   // quit and restart: after the answer has gone out
                }
                catch (OperationCanceledException) when (off.IsCancellationRequested) { return; }
                catch (Exception ex)
                {
                    ManagedShell.Common.Logging.ShellLogger.Warning($"ControlChannel: {ex.Message}");
                    Thread.Sleep(200);
                }
            }
        }

        private string Answer(string line, ref Action after)
        {
            try
            {
                using JsonDocument doc = JsonDocument.Parse(line ?? "");
                string cmd = doc.RootElement.GetProperty("cmd").GetString()?.ToLowerInvariant();
                var args = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (doc.RootElement.TryGetProperty("args", out JsonElement a) && a.ValueKind == JsonValueKind.Object)
                    foreach (JsonProperty p in a.EnumerateObject())
                        args[p.Name] = p.Value.ValueKind == JsonValueKind.String ? p.Value.GetString() : p.Value.ToString();

                if (cmd == "quit") { after = () => _app.Dispatch(_app.ExitRoda); return Ok(new { quitting = true }); }
                if (cmd == "restart") { after = () => _app.Dispatch(() => _app.RestartRoda()); return Ok(new { restarting = true }); }
                if (cmd == "fault")
                {
                    // 2826: Roda fails on purpose, for tests (Faults.cs); after the answer has gone out
                    var fault = Common.FaultRequest.Parse(args, out string why) ?? throw new ControlException(why);
                    after = Faults.Plan(fault, System.Windows.Application.Current.Dispatcher);
                    return Ok(new { fault = fault.Kind.ToString().ToLowerInvariant(), seconds = fault.Seconds, code = fault.Code });
                }

                // everything else reads or changes Roda's windows: on the UI thread, with a time limit
                var op = System.Windows.Application.Current.Dispatcher.InvokeAsync(() => ControlCommands.Run(cmd, args, this));
                if (op.Wait(TimeSpan.FromSeconds(10)) != System.Windows.Threading.DispatcherOperationStatus.Completed)
                {
                    if (op.Abort()) return Fail("Roda's window thread did not answer within 10 seconds (busy or hung); the command was not run.");
                    return Fail("Roda's window thread did not answer within 10 seconds; the command had started and may still finish.");
                }
                object result = op.Task.GetAwaiter().GetResult();
                return Ok(result);
            }
            catch (ControlException ex) { return Fail(ex.Message); }
            catch (Exception ex) { return Fail(ex.GetType().Name + ": " + ex.Message); }
        }

        internal TimeSpan Uptime => DateTime.Now - _started;

        private static readonly JsonSerializerOptions Json = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        private static string Ok(object result) => JsonSerializer.Serialize(new { ok = true, result }, Json);
        private static string Fail(string error) => JsonSerializer.Serialize(new { ok = false, error }, Json);
    }

    internal sealed class ControlException : Exception
    {
        internal ControlException(string message) : base(message) { }
    }
#endif
}
