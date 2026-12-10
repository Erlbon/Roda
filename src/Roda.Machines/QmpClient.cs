// Roda addition (10 Dec 2026, 2632A). Licensed under the Apache License 2.0, like the rest of this tree.
// QEMU's machine protocol (QMP: one JSON object per line) over the machine's socket file qmp.sock. Tested with our
// QEMU build on Windows on 10 Dec 2026. QEMU takes one QMP client at a time on a socket, so Roda connects, asks and
// lets go; it never stays connected.
using System;
using System.IO;
using System.Net.Sockets;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Roda.Machines
{
    /// <summary>QEMU answered a command with an error.</summary>
    public sealed class QmpException : Exception
    {
        public QmpException(string errorClass, string message) : base(message) => ErrorClass = errorClass;
        public string ErrorClass { get; }
    }

    public sealed class QmpClient : IDisposable
    {
        private readonly Socket _socket;
        private readonly byte[] _buffer = new byte[65536];
        private readonly StringBuilder _pending = new StringBuilder();
        private readonly Decoder _decoder = Encoding.UTF8.GetDecoder();

        private QmpClient(Socket socket) => _socket = socket;

        /// <summary>The version QEMU gave in its greeting ("11.1.93"), or null.</summary>
        public string Version { get; private set; }

        /// <summary>Connects, reads the greeting and leaves the negotiation mode. Throws when nothing answers.</summary>
        public static QmpClient Connect(string socketFile, TimeSpan timeout)
        {
            var socket = new Socket(AddressFamily.Unix, SocketType.Stream, ProtocolType.Unspecified);
            try
            {
                socket.ReceiveTimeout = (int)timeout.TotalMilliseconds;
                socket.SendTimeout = (int)timeout.TotalMilliseconds;
                var connect = socket.BeginConnect(new UnixDomainSocketEndPoint(socketFile), null, null);
                if (!connect.AsyncWaitHandle.WaitOne(timeout)) throw new TimeoutException("QMP: no answer from " + socketFile);
                socket.EndConnect(connect);
                var client = new QmpClient(socket);
                var greeting = client.ReadMessage(timeout);
                if (greeting?["QMP"] == null) throw new IOException("QMP: no greeting from " + socketFile);
                var v = greeting["QMP"]?["version"]?["qemu"];
                if (v != null) client.Version = $"{v["major"]}.{v["minor"]}.{v["micro"]}";
                client.Execute("qmp_capabilities");
                return client;
            }
            catch
            {
                socket.Dispose();
                throw;
            }
        }

        /// <summary>True when something answers QMP on the socket file now.</summary>
        public static bool Answers(string socketFile, TimeSpan timeout)
        {
            if (!File.Exists(socketFile)) return false;
            try
            {
                using var c = Connect(socketFile, timeout);
                return true;
            }
            catch
            {
                return false;
            }
        }

        /// <summary>Runs one command and returns its "return" value; throws <see cref="QmpException"/> on an
        /// "error" answer. Events that arrive meanwhile are skipped.</summary>
        public JsonNode Execute(string command, JsonObject arguments = null, TimeSpan? timeout = null)
        {
            var message = new JsonObject { ["execute"] = command };
            if (arguments != null) message["arguments"] = arguments;
            Send(message.ToJsonString());
            var wait = timeout ?? TimeSpan.FromSeconds(10);
            while (true)
            {
                var answer = ReadMessage(wait) ?? throw new IOException("QMP: the connection closed during " + command);
                if (answer["event"] != null) continue;
                if (answer["error"] is JsonObject error)
                {
                    throw new QmpException((string)error["class"], (string)error["desc"] ?? command + " failed");
                }
                if (answer.AsObject().ContainsKey("return")) return answer["return"];
            }
        }

        /// <summary>A command of QEMU's human monitor (savevm, loadvm, delvm, info snapshots); returns its text.
        /// Those commands report failure as text, so that text is returned too.</summary>
        public string Hmp(string commandLine, TimeSpan? timeout = null) =>
            (string)Execute("human-monitor-command", new JsonObject { ["command-line"] = commandLine }, timeout) ?? "";

        private void Send(string line)
        {
            byte[] bytes = Encoding.UTF8.GetBytes(line + "\r\n");
            int sent = 0;
            while (sent < bytes.Length) sent += _socket.Send(bytes, sent, bytes.Length - sent, SocketFlags.None);
        }

        private JsonNode ReadMessage(TimeSpan timeout)
        {
            var until = DateTime.UtcNow + timeout;
            while (true)
            {
                string text = _pending.ToString();
                int nl = text.IndexOf('\n');
                if (nl >= 0)
                {
                    _pending.Remove(0, nl + 1);
                    string line = text.Substring(0, nl).Trim();
                    if (line.Length == 0) continue;
                    return JsonNode.Parse(line);
                }
                if (DateTime.UtcNow > until) throw new TimeoutException("QMP: no answer in time");
                int left = (int)Math.Max(1, (until - DateTime.UtcNow).TotalMilliseconds);
                _socket.ReceiveTimeout = left;
                int n;
                try
                {
                    n = _socket.Receive(_buffer);
                }
                catch (SocketException ex) when (ex.SocketErrorCode == SocketError.TimedOut || ex.SocketErrorCode == SocketError.WouldBlock)
                {
                    throw new TimeoutException("QMP: no answer in time");
                }
                if (n == 0) return null;
                // a decoder, so a letter split between two reads stays whole
                var chars = new char[_decoder.GetCharCount(_buffer, 0, n)];
                _decoder.GetChars(_buffer, 0, n, chars, 0);
                _pending.Append(chars);
            }
        }

        public void Dispose()
        {
            try { _socket.Shutdown(SocketShutdown.Both); } catch { }
            _socket.Dispose();
        }
    }

    /// <summary>QEMU's run states (query-status "status") as the menu shows them.</summary>
    public static class QmpStates
    {
        public static MachineState FromStatus(string status) => (status ?? "").ToLowerInvariant() switch
        {
            "running" => MachineState.Running,
            "paused" or "suspended" or "postmigrate" or "io-error" or "watchdog" or "guest-panicked" => MachineState.Paused,
            "inmigrate" or "restore-vm" or "prelaunch" => MachineState.Starting,
            "finish-migrate" or "save-vm" => MachineState.Saving,
            "shutdown" => MachineState.Stopping,
            _ => MachineState.Unknown,
        };
    }
}
