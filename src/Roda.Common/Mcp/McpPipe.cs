// Roda addition (26 Dec 2026, 1982C). Licensed under the Apache License 2.0.
// The channel between "Roda.exe --mcp" (McpStdioServer) and the running Roda: a named pipe that only this Windows user, in
// this Windows session, can open (the pipe's access list names this user and refuses the NETWORK group, so another user, a
// sandboxed program and another PC's program are refused by Windows). Nothing listens on a port. When Roda runs as
// administrator, a program that does not gets Roda's own sentence about it instead.
// One request, one answer, each one line. The request is a tool's name and nothing else, so there is nothing to parse
// and nothing to inject; the answer is {"ok":true,"data":...} or {"ok":false,"error":"..."}.
// The server runs only while the tick in Roda's settings is on; turning it off closes the pipe and every connection at once.
#if !RODAPE
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Security.AccessControl;
using System.Security.Principal;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Microsoft.Win32.SafeHandles;
using Roda.Interop;

namespace Roda.Common.Mcp
{
    /// <summary>A tool that cannot answer now, with the plain words for the AI program.</summary>
    public sealed class McpRefusal : Exception
    {
        public McpRefusal(string message) : base(message) { }
    }

    public static class McpPipe
    {
        public static string PipeName => "Roda.Mcp." + Process.GetCurrentProcess().SessionId;

        internal const int MaxRequest = 64;
        internal const int MaxAnswer = 256 * 1024;

        public const string NotThere = "Roda is not running, or its MCP server is turned off. The person can turn it on in Roda's settings, on the AI page.";

        public const string NotLetIn = "Roda's MCP channel did not let this program in. It is open only to ordinary programs of the same Windows user on this PC, not to sandboxed programs or programs on another PC.";

        private static bool OwnedByThisUser(NamedPipeClientStream pipe)
        {
            try
            {
                using WindowsIdentity me = WindowsIdentity.GetCurrent();
                return me.User.Equals(pipe.GetAccessControl().GetOwner(typeof(SecurityIdentifier)));
            }
            catch (UnauthorizedAccessException) { return false; }
        }

        /// <summary>The client half: asks the running Roda for one tool's data. Never throws.</summary>
        public static McpToolAnswer Ask(string pipeName, string tool)
        {
            if (!Exists(pipeName)) return new McpToolAnswer(false, NotThere);
            try
            {
                using var pipe = new NamedPipeClientStream(".", pipeName, PipeDirection.InOut, PipeOptions.Asynchronous);
                pipe.Connect(1000);
                if (!OwnedByThisUser(pipe)) return new McpToolAnswer(false, NotLetIn);   // a pipe of that name that another user made
                byte[] request = Encoding.UTF8.GetBytes(tool + "\n");
                using var limit = new CancellationTokenSource(6000);
                pipe.WriteAsync(request, 0, request.Length, limit.Token).GetAwaiter().GetResult();   // an unbuffered pipe holds the writer until it is read: the limit covers this too
                string line = ReadLine(pipe, MaxAnswer, limit.Token).GetAwaiter().GetResult();
                if (string.IsNullOrEmpty(line)) return new McpToolAnswer(false, NotThere);
                using JsonDocument doc = JsonDocument.Parse(line);
                JsonElement root = doc.RootElement;
                if (root.GetProperty("ok").GetBoolean()) return new McpToolAnswer(true, root.GetProperty("data").GetRawText());
                return new McpToolAnswer(false, root.GetProperty("error").GetString());
            }
            catch (UnauthorizedAccessException) { return new McpToolAnswer(false, NotLetIn); }
            catch (Exception ex) when (ex is OperationCanceledException || ex is TimeoutException) { return new McpToolAnswer(false, "Roda did not answer in time. Try again in a moment."); }   // TimeoutException: every place in the pipe is taken
            catch (Exception ex) when (ex is IOException || ex is JsonException || ex is InvalidOperationException || ex is KeyNotFoundException)
            {
                return new McpToolAnswer(false, NotThere);
            }
        }

        /// <summary>Reads to the end of the line; a longer line comes back cut at max bytes (the caller refuses it). The rest is read and thrown away,
        /// because an unbuffered pipe holds the sender until it is read; the caller's time limit ends a sender that never stops.</summary>
        internal static async Task<string> ReadLine(Stream s, int max, CancellationToken cancel)
        {
            var bytes = new byte[max];
            var one = new byte[1];
            int n = 0;
            while (await s.ReadAsync(one, 0, 1, cancel) == 1 && one[0] != '\n') { if (n < max) bytes[n++] = one[0]; }
            return Encoding.UTF8.GetString(bytes, 0, n).TrimEnd('\r');
        }

        /// <summary>Whether the pipe is there, without opening it (opening one that is not there would wait out the time).</summary>
        private static bool Exists(string pipeName)
        {
            if (WaitNamedPipe(@"\\.\pipe\" + pipeName, 1)) return true;
            return Marshal.GetLastWin32Error() != 2;   // not found; any other answer (busy, denied) means it is there
        }

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true, EntryPoint = "WaitNamedPipeW")]
        private static extern bool WaitNamedPipe(string name, uint timeoutMs);
    }

    /// <summary>The server half, inside Roda. <c>data</c> answers a tool's name with JSON or throws McpRefusal.</summary>
    public sealed class McpPipeServer : IDisposable
    {
        private const int MaxInstances = 4;
        private static readonly TimeSpan ReadLimit = TimeSpan.FromSeconds(3);

        private readonly string _name;
        private readonly Func<string, string> _data;
        private readonly bool _refuseUnelevatedClients;
        private readonly ConcurrentDictionary<NamedPipeServerStream, byte> _open = new ConcurrentDictionary<NamedPipeServerStream, byte>();
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private volatile bool _closed;

        /// <param name="refuseUnelevatedClients">Set when Roda runs as administrator: a program without those rights then gets
        /// nothing, so it cannot read through Roda what it could not read itself.</param>
        public McpPipeServer(string pipeName, Func<string, string> data, bool refuseUnelevatedClients)
        {
            _name = pipeName;
            _data = data;
            _refuseUnelevatedClients = refuseUnelevatedClients;
        }

        internal NamedPipeServerStream[] OpenPipes => _open.Keys.ToArray();

        /// <summary>The first pipe exists when this returns, so a client that asks at once finds it. It must be the first of its name:
        /// Roda never joins a pipe another program made under it. While the name is taken (a moment after a quick off and on, or by
        /// another program) Listen tries again until it is free.</summary>
        /// <returns>False when the name was taken.</returns>
        public bool Start()
        {
            NamedPipeServerStream first = null;
            try { first = Create(first: true); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                ShellLogger.Warning($"MCP channel: the pipe {_name} could not be made yet, tried again until it can (another program may hold the name): {ex.Message}");
            }
            Task.Run(() => Listen(first));
            return first != null;
        }

        /// <summary>Closes the pipe and every connection at once; nothing is answered after this.</summary>
        public void Dispose()
        {
            _closed = true;
            _stop.Cancel();
            foreach (NamedPipeServerStream p in _open.Keys) { try { p.Dispose(); } catch (IOException) { } }
        }

        /// <summary>Only this Windows user may open it, and not over the network: the access list gives this user the pipe and refuses
        /// the NETWORK group, because another PC's program that signs in as this user would otherwise be let in. (.NET's
        /// CurrentUserOnly does not refuse it, and for an administrator it names the Administrators group, which would turn
        /// an ordinary program away before Roda can tell it why.)</summary>
        private NamedPipeServerStream Create(bool first = false)
        {
            var security = new PipeSecurity();
            SecurityIdentifier me;
            using (WindowsIdentity identity = WindowsIdentity.GetCurrent()) me = identity.User;
            security.SetOwner(me);
            security.AddAccessRule(new PipeAccessRule(new SecurityIdentifier(WellKnownSidType.NetworkSid, null), PipeAccessRights.FullControl, AccessControlType.Deny));
            security.AddAccessRule(new PipeAccessRule(me, PipeAccessRights.FullControl, AccessControlType.Allow));
            NamedPipeServerStream pipe = NamedPipeServerStreamAcl.Create(_name, PipeDirection.InOut, MaxInstances, PipeTransmissionMode.Byte,
                PipeOptions.Asynchronous | (first ? PipeOptions.FirstPipeInstance : PipeOptions.None), 0, 0, security);
            _open[pipe] = 0;
            if (_closed)   // turned off while this was being made: Dispose may already have gone through the list
            {
                _open.TryRemove(pipe, out _);
                pipe.Dispose();
                throw new ObjectDisposedException(nameof(McpPipeServer));
            }
            return pipe;
        }

        private async Task Listen(NamedPipeServerStream pipe)
        {
            bool begun = pipe != null;
            while (!_closed)
            {
                if (pipe == null)
                {
                    try
                    {
                        pipe = Create(first: !begun);
                        begun = true;
                    }
                    catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)   // every instance is in use, or the name is taken
                    {
                        await Task.Delay(begun ? 50 : 250);
                        continue;
                    }
                    catch (ObjectDisposedException) { return; }
                }
                try { await pipe.WaitForConnectionAsync(_stop.Token); }
                catch (Exception ex) when (ex is OperationCanceledException || ex is ObjectDisposedException || ex is IOException)
                {
                    _open.TryRemove(pipe, out _);
                    pipe.Dispose();
                    pipe = null;
                    continue;
                }
                // the next pipe is made before this one is served, so there is no moment when a client finds no pipe at all
                NamedPipeServerStream next = null;
                try { next = Create(); }
                catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ObjectDisposedException) { }   // tried again at the top of the loop
                _ = Serve(pipe);
                pipe = next;
            }
        }

        private async Task Serve(NamedPipeServerStream pipe)
        {
            try
            {
                using var limit = new CancellationTokenSource(ReadLimit);
                string tool = await McpPipe.ReadLine(pipe, McpPipe.MaxRequest, limit.Token);
                string reply;
                if (_refuseUnelevatedClients && !ClientIsElevated(pipe)) reply = Fail("Roda runs as administrator, so only a program that runs as administrator too may ask it. Start this program as administrator, or run Roda without administrator rights.");
                else if (!McpTools.IsKnown(tool)) reply = Fail("Unknown request.");
                else
                {
                    try { reply = "{\"ok\":true,\"data\":" + _data(tool) + "}"; }
                    catch (McpRefusal r) { reply = Fail(r.Message); }
                    catch (Exception ex)
                    {
                        ShellLogger.Warning($"MCP channel: {tool}: {ex.Message}");
                        reply = Fail("Roda could not read that just now.");
                    }
                    if (reply.Length > McpPipe.MaxAnswer) reply = Fail("The answer is too large.");
                }
                if (_closed) return;
                byte[] bytes = Encoding.UTF8.GetBytes(reply + "\n");
                // a client that never reads must not hold a pipe for ever; closing at once would throw the answer away,
                // so wait until the client has read it and closed its end (or three seconds)
                using var gone = new CancellationTokenSource(ReadLimit);
                await pipe.WriteAsync(bytes, 0, bytes.Length, gone.Token);
                await pipe.FlushAsync(gone.Token);
                var rest = new byte[256];
                while (await pipe.ReadAsync(rest, 0, rest.Length, gone.Token) > 0) { }
            }
            catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException) { }   // the client left, or Roda turned it off
            finally
            {
                _open.TryRemove(pipe, out _);
                pipe.Dispose();
            }
        }

        private static string Fail(string error) => JsonSerializer.Serialize(new { ok = false, error });

        private static bool ClientIsElevated(NamedPipeServerStream pipe) =>
            GetNamedPipeClientProcessId(pipe.SafePipeHandle, out uint pid) && WindowInterop.IsElevated(pid) == true;

        [DllImport("kernel32.dll", SetLastError = true)]
        private static extern bool GetNamedPipeClientProcessId(SafePipeHandle pipe, out uint pid);
    }
}
#endif
