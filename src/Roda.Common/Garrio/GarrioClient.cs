// Roda addition (16 Dec 2026, decision 3110B). Licensed under the Apache License 2.0, like the rest of this tree.
// Roda's client of the Garrio chat engine (Spoke-Garrio, a program of its own under GPL-2.0-or-later: it is talked to
// over a named pipe, never linked or copied). The contract is docs/garrio-engine-contract.md.
//
// One client keeps one connection: it connects to the engine's pipe; when there is no engine it starts the program
// (once), waits for the pipe and connects; when the pipe drops it goes round again. It never starts a second engine:
// it starts none while the one it started is still running, and the engine itself exits with code 3 when its pipe name
// is taken, which is read as "already running, connect to that one".
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;
using ManagedShell.Common.Logging;
using Roda.Common.Ego;

namespace Roda.Common.Garrio
{
    public enum GarrioState
    {
        /// <summary>Not looking yet (Start was not called, or the client was disposed).</summary>
        Stopped,
        /// <summary>Looking for the engine, or starting it.</summary>
        Connecting,
        /// <summary>Connected; commands go through.</summary>
        Connected,
        /// <summary>No engine program where Roda looks, and none running: what needs it is greyed.</summary>
        Missing,
        /// <summary>The engine program is there but did not come up (it exited, or never opened its pipe).</summary>
        Failed
    }

    /// <summary>The engine's history (3112B) as the room shows it.</summary>
    public enum GarrioHistoryState
    {
        /// <summary>Not connected, or the engine has not answered yet.</summary>
        Unknown,
        /// <summary>No key (or no recorded confirm for unencrypted history): history stays closed and the user must choose.</summary>
        KeyNeeded,
        /// <summary>The stored key does not open the existing archive: history is closed, the archive untouched, and
        /// the engine keeps new rows in memory until the right key is sent.</summary>
        WrongKey,
        /// <summary>A saved archive is damaged or in use: history is closed as with a wrong key, but no key helps.</summary>
        Unreadable,
        /// <summary>A key is stored, but Spoke-Ego did not hand it out (it is not running, the person said no, or Windows Hello
        /// failed): history stays closed and the key is kept. No new key is asked for.</summary>
        KeyRefused,
        OpenEncrypted,
        OpenPlain
    }

    /// <summary>The files where the engine keeps the logins of WhatsApp, Messenger and Instagram.</summary>
    public enum GarrioLogins
    {
        /// <summary>Nothing is wrong, or the engine has not said.</summary>
        Fine,
        /// <summary>They are locked, and Spoke-Ego, which has the key, does not give it: the accounts wait.</summary>
        WaitForEgo,
        /// <summary>They are locked, and there is no key or another one: the accounts wait until the user signs in anew.</summary>
        NoKey
    }

    public sealed class GarrioClient : IDisposable
    {
        private const int EngineAlreadyRunningExitCode = 3;
        private static readonly UTF8Encoding Utf8 = new UTF8Encoding(false);

        private readonly GarrioOptions _options;
        private readonly CancellationTokenSource _stop = new CancellationTokenSource();
        private readonly SemaphoreSlim _writeLock = new SemaphoreSlim(1, 1);
        private readonly TimeSpan _retryAfterFailure;
        private Process _engine;
        private StreamWriter _writer;
        private Task _loop;
        private bool _disposed;
        private volatile GarrioState _state = GarrioState.Stopped;

        /// <param name="retryAfterFailure">How long to wait before trying again when there is no engine or it failed.</param>
        public GarrioClient(GarrioOptions options, TimeSpan? retryAfterFailure = null)
        {
            _options = options;
            _retryAfterFailure = retryAfterFailure ?? TimeSpan.FromSeconds(10);
            GarrioSecrets.HistoryChanged += OnHistoryChanged;
            if (_options.Secrets != null)
            {
                _options.Secrets.GrantRevoked += OnGrantRevoked;
                _options.Secrets.EgoConnected += OnEgoConnected;
            }
        }

        // Sign-ins the store did not take: used from here while Roda runs, and stored when Spoke-Ego connects again
        private readonly ConcurrentDictionary<(string Protocol, string Name), string> _notStored = new();

        /// <summary>Raised on any thread, with the account's name, when its sign-in could not be stored: it is asked for again
        /// after Roda or the engine has restarted.</summary>
        public event Action<string> SignInNotStored;

        private void KeepOrTell(string protocol, string name, string secret)
        {
            if (!KeepSecret(protocol, name, secret)) SignInNotStored?.Invoke(name);
        }

        private bool KeepSecret(string protocol, string name, string secret)
        {
            try
            {
                _options.Secrets.SetAccountSecret(protocol, name, secret);
                _notStored.TryRemove((protocol, name), out _);
                return true;
            }
            catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is EgoRpcException || ex is ArgumentException)
            {
                // Ego refused it, or Credential Manager did (which takes 2557 characters at most)
                ShellLogger.Warning($"Garrio: a sign-in could not be stored ({ex.GetType().Name})");
                _notStored[(protocol, name)] = secret;
                return false;
            }
        }

        private string AccountSecret(string protocol, string name) =>
            _notStored.TryGetValue((protocol, name), out string secret) ? secret : _options.Secrets.AccountSecret(protocol, name);

        public void ForgetAccountSecret(string protocol, string name)
        {
            _notStored.TryRemove((protocol, name), out _);
            _options.Secrets.ForgetAccountSecret(protocol, name);
        }

        private void OnEgoConnected()
        {
            if (!_notStored.IsEmpty) Task.Run(() => { foreach (var kept in _notStored) KeepSecret(kept.Key.Protocol, kept.Key.Name, kept.Value); });
            if (_writer != null && _history is GarrioHistoryState.KeyRefused or GarrioHistoryState.KeyNeeded) Task.Run(OpenHistory);
            if (_writer != null && _loginFiles != null) Task.Run(OpenLogins);
        }

        // An engine that cannot close an open history leaves a forgotten key in use until it restarts
        private void OnHistoryChanged(GarrioSecrets changed)
        {
            if (_writer != null && (_closesHistory || _options.Secrets.Choice != HistoryChoice.None)) OpenHistory();
        }

        private void OnGrantRevoked(EgoGrantRevokedEvent revoked)
        {
            // Not on this thread: it brings Ego's answers, and OpenHistory can hold the gate while it waits for one
            if (_closesHistory && CoversHistoryKey(revoked.Scope)) Task.Run(() =>
            {
                // Ego also says it when the key was deleted: what is held now decides then. Otherwise the key is still in Ego, so
                // the state is KeyRefused: asking for a new key would replace it
                if (revoked.Reason == "secret_deleted") OpenHistory();
                else lock (_openHistoryGate) CloseHistory(GarrioHistoryState.KeyRefused);
            });
            GrantRevoked?.Invoke(revoked);
        }

        // A scope is one secret, or "garrio/*" for all of them
        private static bool CoversHistoryKey(string scope) => scope.EndsWith("/*", StringComparison.Ordinal)
            ? GarrioSecrets.EgoHistoryKeyId.StartsWith(scope[..^1], StringComparison.Ordinal)
            : scope == GarrioSecrets.EgoHistoryKeyId;

        /// <summary>Raised when Spoke-Ego revokes a grant affecting Garrio.</summary>
        public event Action<EgoGrantRevokedEvent> GrantRevoked;

        public GarrioState State => _state;

        /// <summary>The Spoke rule (ROADMAP section 5): Roda works without the engine, and what needs it is greyed.
        /// True only while connected; <see cref="Reason"/> says why not.</summary>
        public bool IsAvailable => _state == GarrioState.Connected;

        public string Reason => _state switch
        {
            GarrioState.Connected => "",
            GarrioState.Connecting => "Garrio is starting",
            GarrioState.Missing => "Garrio is not installed",
            GarrioState.Failed => "Garrio did not start",
            _ => "Garrio is off"
        };

        /// <summary>Raised on a background thread when the state changes.</summary>
        public event Action<GarrioState> StateChanged;

        /// <summary>Raised on a background thread for every line the engine sends: the event's name (the "event" field)
        /// and the whole object. Unknown events and fields are the caller's to ignore (INTERFACE.md, section 5).</summary>
        public event Action<string, JsonElement> EventReceived;

        private volatile GarrioHistoryState _history = GarrioHistoryState.Unknown, _closedAs;
        private volatile bool _changesKeys, _closesHistory;
        private readonly object _openHistoryGate = new object();

        public GarrioHistoryState HistoryState => _history;

        /// <summary>Raised on a background thread when the history state changes.</summary>
        public event Action<GarrioHistoryState> HistoryStateChanged;

        /// <summary>Sends history_open with what Credential Manager holds: the key, or a blank password when the user's
        /// confirm for unencrypted history is recorded. With neither, Roda makes the first key itself when Spoke-Ego can keep it;
        /// otherwise history is closed and the state is KeyNeeded. A stored key
        /// that Spoke-Ego did not hand out gives KeyRefused, so no new key is asked for over it. It runs
        /// by itself after every "ready" (every connect), and again when the user makes or changes the key. After a change of
        /// key the old one goes with it, so that the engine moves the saved chats. An engine that cannot do that would close
        /// the history and save nothing, so it goes on with the old key until it is updated.</summary>
        public void OpenHistory()
        {
            // the engine's read thread, a pool thread and the window thread can all come here: one that read the key before
            // a change must not send after the one that read it after
            lock (_openHistoryGate)
            {
                _options.Secrets.MakeFirstHistoryKey();
                string key = _options.Secrets.HistoryKey;
                string old = key != null ? _options.Secrets.OldHistoryKey : null;
                bool refused = key == null ? _options.Secrets.HistoryKeyHeld : old == null && _options.Secrets.KeyChangeWaits;
                if (refused) CloseHistory(GarrioHistoryState.KeyRefused);
                else if (old != null && _changesKeys) Send("history_open", ("password", key), ("old_password", old));
                else if (old != null) Send("history_open", ("password", old));
                else if (key != null) Send("history_open", ("password", key), ("new_key", _options.Secrets.HistoryKeyIsNew));
                else if (_options.Secrets.HistoryPlainConfirmed)
                    Send("history_open", ("password", ""), ("confirm_plain", true), ("new_key", _options.Secrets.HistoryKeyIsNew));
                else CloseHistory(GarrioHistoryState.KeyNeeded);
            }
        }

        // What the engine says of its login files: "locked", "plain", "open" or "none"; null for one that knows no key
        private volatile string _loginFiles;
        private GarrioLogins _logins = GarrioLogins.Fine;

        /// <summary>Raised on any thread when <see cref="GarrioLogins"/> changes.</summary>
        public event Action<GarrioLogins> LoginsChanged;

        /// <summary>Gives the engine the key to its login files, and makes one when it has none (the owner, 30 Dec 2026: Spoke-Ego
        /// keeps it). Until Ego runs, files that are not encrypted yet stay as they are, and those that are wait.</summary>
        private void OpenLogins()
        {
            lock (_openHistoryGate)
            {
                bool held = _options.Secrets.LoginKeyHeld, locked = _loginFiles == "locked";
                string key = held ? _options.Secrets.LoginKey : _loginFiles is "none" or "plain" ? _options.Secrets.MakeLoginKey() : null;
                if (key != null) Send("login_key", ("key", key));
                else if (locked) SetLogins(held || !_options.Secrets.EgoIsConnected ? GarrioLogins.WaitForEgo : GarrioLogins.NoKey);
            }
        }

        /// <summary>The key is lost: the engine puts the locked files aside, and their accounts sign in anew. False, with nothing
        /// done, when Spoke-Ego cannot keep the new key.</summary>
        public bool StartLoginsAfresh()
        {
            lock (_openHistoryGate)
                return _options.Secrets.MakeLoginKey() is { } key && Send("login_key", ("key", key), ("fresh", true));
        }

        private void HandleLogins(string name, JsonElement body)
        {
            if (name is not ("ready" or "login_key")) return;
            _loginFiles = body.TryGetProperty("logins", out var files) ? files.GetString() : null;
            if (name == "ready")
            {
                SetLogins(GarrioLogins.Fine);
                if (_loginFiles != null) OpenLogins();
            }
            else if (body.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True) SetLogins(GarrioLogins.Fine);
            else if (_loginFiles == "locked") SetLogins(GarrioLogins.NoKey);
        }

        private void SetLogins(GarrioLogins logins)
        {
            if (_logins == logins) return;
            _logins = logins;
            LoginsChanged?.Invoke(logins);
        }

        // The engine outlives Roda (3110B), so it can still have history open with a key that Roda no longer holds. The
        // state waits for its "history_closed": an answer to an earlier history_open can still be on its way
        private void CloseHistory(GarrioHistoryState state)
        {
            _closedAs = state;
            if (_closesHistory) Send("history_close");
            else SetHistory(state);
        }

        /// <summary>Sends add_account, with the account's password (if any) in the "secret" field. A password given here is
        /// stored first; otherwise the stored one is sent. It never goes anywhere else.</summary>
        public bool AddAccount(string protocol, string name, IReadOnlyDictionary<string, object> settings = null, string password = null)
        {
            var fields = new List<(string, object)> { ("protocol", protocol), ("name", name) };
            if (settings != null) fields.Add(("settings", settings));
            if (password != null) KeepOrTell(protocol, name, password);
            string secret = AccountSecret(protocol, name);
            if (secret != null) fields.Add(("secret", secret));
            return Send("add_account", fields.ToArray());
        }

        /// <summary>Stores the password the user typed and sends it to the account that waits for it.</summary>
        public bool SetPassword(string account, string protocol, string name, string password)
        {
            KeepOrTell(protocol, name, password);
            return Send("set_password", ("account", account), ("password", password));
        }

        /// <summary>A kept account asks for its password after an engine start: Roda answers with the stored one and nobody
        /// is bothered. With "error" the last one was rejected, so the user is asked. True when it was answered here.</summary>
        private bool AnswerPassword(string name, JsonElement body)
        {
            if (name != "password_needed" || body.TryGetProperty("error", out _)) return false;
            string secret = AccountSecret(body.GetProperty("protocol").GetString(), body.GetProperty("name").GetString());
            return secret != null && Send("set_password", ("account", body.GetProperty("account").GetString()), ("password", secret));
        }

        /// <summary>A sign-in the protocol made itself (Discord's QR code) is kept like a typed password, so that the account
        /// signs in by itself after an engine start. With "copy" the engine has it on disk, encrypted, until it hears that it
        /// is stored here; when it cannot be, that copy signs in after a restart, so there is nothing to warn of.</summary>
        private void KeepPassword(JsonElement body)
        {
            string protocol = body.GetProperty("protocol").GetString(), name = body.GetProperty("name").GetString(),
                password = body.GetProperty("password").GetString();
            if (!body.TryGetProperty("copy", out var copy)) KeepOrTell(protocol, name, password);
            else if (KeepSecret(protocol, name, password))
                Send("password_kept", ("account", body.GetProperty("account").GetString()), ("copy", copy.GetInt64()));
        }

        private void HandleHistory(string name, JsonElement body)
        {
            if (name == "ready")
            {
                _changesKeys = body.TryGetProperty("history_key_change", out var can) && can.ValueKind == JsonValueKind.True;
                _closesHistory = body.TryGetProperty("history_close", out var close) && close.ValueKind == JsonValueKind.True;
                OpenHistory();
            }
            else if (name == "history_open" && body.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.True)
            {
                bool encrypted = body.TryGetProperty("encrypted", out var e) && e.ValueKind == JsonValueKind.True;
                if (body.TryGetProperty("old_key_needed", out var needed) && needed.ValueKind == JsonValueKind.False)
                    _options.Secrets.ForgetOldHistoryKey();
                _options.Secrets.HistoryKeyOpened();
                SetHistory(encrypted ? GarrioHistoryState.OpenEncrypted : GarrioHistoryState.OpenPlain);
            }
            else if (name == "history_closed") SetHistory(_closedAs);
            else if (name == "error" && body.TryGetProperty("text", out var text) && text.ValueKind == JsonValueKind.String
                     && text.GetString().StartsWith("history closed", StringComparison.Ordinal))
            {
                // The rest of the text is libzip's: "Wrong password provided", or "No password provided" for a blank key.
                // Engine 0.1.2 also closes history over a damaged archive; newer ones set it aside and go on
                SetHistory(text.GetString().EndsWith("password provided", StringComparison.Ordinal) ? GarrioHistoryState.WrongKey : GarrioHistoryState.Unreadable);
            }
        }

        private void SetHistory(GarrioHistoryState state)
        {
            if (_history == state) return;
            _history = state;
            HistoryStateChanged?.Invoke(state);
        }

        /// <summary>Begins connecting in the background and keeps the connection up until Dispose.</summary>
        public void Start()
        {
            if (_loop != null) return;
            _loop = Task.Run(() => Run(_stop.Token));
        }

        /// <summary>Sends one command, e.g. Send("open_dm", ("account", id), ("contact", "echo")). False when there is no
        /// connection (nothing is queued: the engine drops what it cannot take, and the caller shows it as unavailable).</summary>
        public bool Send(string cmd, params (string Key, object Value)[] fields)
        {
            var command = new Dictionary<string, object> { ["cmd"] = cmd };
            foreach (var (key, value) in fields) command[key] = value;
            return SendLine(JsonSerializer.Serialize(command));
        }

        private bool SendLine(string json)
        {
            var writer = _writer;
            if (writer == null) return false;
            _writeLock.Wait();
            try
            {
                writer.WriteLine(json);
                writer.Flush();
                return true;
            }
            catch (IOException)
            {
                return false;   // the pipe dropped; the read side notices and reconnects
            }
            catch (ObjectDisposedException)
            {
                return false;
            }
            finally
            {
                _writeLock.Release();
            }
        }

        private async Task Run(CancellationToken stop)
        {
            while (!stop.IsCancellationRequested)
            {
                SetState(GarrioState.Connecting);
                NamedPipeClientStream pipe = await FindOrStartEngine(stop).ConfigureAwait(false);
                if (pipe != null)
                {
                    await Serve(pipe, stop).ConfigureAwait(false);
                    continue;   // dropped: look again at once, the engine may be just restarting
                }
                if (stop.IsCancellationRequested) break;
                try { await Task.Delay(_retryAfterFailure, stop).ConfigureAwait(false); }
                catch (OperationCanceledException) { break; }
            }
            SetState(GarrioState.Stopped);
        }

        /// <summary>Connect to a running engine; else start one and wait for its pipe. Null when there is none (state
        /// Missing or Failed is set).</summary>
        private async Task<NamedPipeClientStream> FindOrStartEngine(CancellationToken stop)
        {
            var pipe = await TryConnect(300, stop).ConfigureAwait(false);
            if (pipe != null) return pipe;

            if (_engine == null || _engine.HasExited)
            {
                if (string.IsNullOrEmpty(_options.ExePath) || !File.Exists(_options.ExePath))
                {
                    SetState(GarrioState.Missing);
                    return null;
                }
                try { _engine = StartEngine(); }
                catch (Exception ex) when (ex is System.ComponentModel.Win32Exception || ex is InvalidOperationException)
                {
                    SetState(GarrioState.Failed);
                    return null;
                }
            }

            // The engine needs a moment to load libpurple before it opens the pipe, and on a busy PC long: while the program
            // runs, it is starting.
            var deadline = DateTime.UtcNow + _options.StartTimeout;
            while ((DateTime.UtcNow < deadline || !_engine.HasExited) && !stop.IsCancellationRequested)
            {
                pipe = await TryConnect(200, stop).ConfigureAwait(false);
                if (pipe != null) return pipe;
                bool exited = _engine.HasExited;
                if (exited && _engine.ExitCode != EngineAlreadyRunningExitCode)
                {
                    SetState(GarrioState.Failed);
                    return null;
                }
                // Exit code 3: another engine owns the pipe name, so keep trying to connect to that one.
                try { await Task.Delay(100, stop).ConfigureAwait(false); }
                catch (OperationCanceledException) { return null; }
            }
            if (!stop.IsCancellationRequested) SetState(GarrioState.Failed);
            return null;
        }

        private Process StartEngine()
        {
            var info = new ProcessStartInfo(_options.ExePath)
            {
                UseShellExecute = false,
                CreateNoWindow = true,   // a console program: never a window
                WorkingDirectory = Path.GetDirectoryName(_options.ExePath)
            };
            foreach (var pair in _options.Environment) info.Environment[pair.Key] = pair.Value;
            info.Environment["GARRIO_PIPE"] = _options.PipeName;
            return Process.Start(info);
        }

        private async Task<NamedPipeClientStream> TryConnect(int timeoutMs, CancellationToken stop)
        {
            var pipe = new NamedPipeClientStream(".", _options.PipeName, PipeDirection.InOut,
                PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                await pipe.ConnectAsync(timeoutMs, stop).ConfigureAwait(false);
                return pipe;
            }
            catch (Exception ex) when (ex is TimeoutException || ex is IOException || ex is OperationCanceledException || ex is UnauthorizedAccessException)
            {
                pipe.Dispose();
                return null;
            }
        }

        private async Task Serve(NamedPipeClientStream pipe, CancellationToken stop)
        {
            using (pipe)
            {
                var reader = new StreamReader(pipe, Utf8);
                _writer = new StreamWriter(pipe, Utf8) { AutoFlush = false };
                SetState(GarrioState.Connected);
                try
                {
                    while (!stop.IsCancellationRequested)
                    {
                        string line = await reader.ReadLineAsync(stop).ConfigureAwait(false);
                        if (line == null) break;   // the engine closed the pipe
                        Dispatch(line);
                    }
                }
                catch (Exception ex) when (ex is IOException || ex is ObjectDisposedException || ex is OperationCanceledException)
                {
                    // dropped, or Dispose: the caller loops or ends
                }
                finally
                {
                    _writer = null;
                    SetHistory(GarrioHistoryState.Unknown);
                }
            }
        }

        private void Dispatch(string line)
        {
            if (line.Length == 0) return;
            try
            {
                using var document = JsonDocument.Parse(line);
                var root = document.RootElement.Clone();
                string name = root.ValueKind == JsonValueKind.Object && root.TryGetProperty("event", out var e) && e.ValueKind == JsonValueKind.String
                    ? e.GetString() : null;
                if (name == null) return;
                HandleHistory(name, root);
                HandleLogins(name, root);
                if (name == "password_changed") KeepPassword(root);
                else if (!AnswerPassword(name, root)) EventReceived?.Invoke(name, root);
            }
            catch (JsonException)
            {
                // not one of ours (a stray log line); ignored like any unknown line
            }
            catch (System.ComponentModel.Win32Exception)
            {
                // Credential Manager failed while answering "ready" or "password_needed": the connection stays up, history stays unopened (card 3439)
            }
        }

        private void SetState(GarrioState state)
        {
            if (_state == state) return;
            _state = state;
            StateChanged?.Invoke(state);
        }

        /// <summary>3253A: ends a running engine with "quit" over a short connection of its own, and waits until its pipe is
        /// gone, so the Spoke Manager can replace or remove the program. A client of this process must be disposed first, or it
        /// starts the engine again. True when no engine answers any more.</summary>
        public static async Task<bool> QuitEngineAsync(GarrioOptions options, TimeSpan wait)
        {
            try
            {
                using var pipe = new NamedPipeClientStream(".", options.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                await pipe.ConnectAsync(500).ConfigureAwait(false);
                var writer = new StreamWriter(pipe, Utf8) { AutoFlush = true };
                await writer.WriteLineAsync("{\"cmd\":\"quit\"}").ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is TimeoutException || ex is IOException || ex is UnauthorizedAccessException)
            {
                return true;   // no engine there
            }
            var end = DateTime.UtcNow + wait;
            while (DateTime.UtcNow < end)
            {
                try
                {
                    using var probe = new NamedPipeClientStream(".", options.PipeName, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
                    await probe.ConnectAsync(100).ConfigureAwait(false);
                }
                catch (Exception ex) when (ex is TimeoutException || ex is IOException || ex is UnauthorizedAccessException)
                {
                    return true;
                }
                await Task.Delay(100).ConfigureAwait(false);
            }
            return false;
        }

        /// <summary>Ends this client. The engine keeps running (3110B): only the quit command or logoff ends it.</summary>
        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            GarrioSecrets.HistoryChanged -= OnHistoryChanged;
            if (_options.Secrets != null)
            {
                _options.Secrets.GrantRevoked -= OnGrantRevoked;
                _options.Secrets.EgoConnected -= OnEgoConnected;
            }
            _stop.Cancel();
            try { _loop?.Wait(2000); } catch (AggregateException) { }
            _stop.Dispose();
        }
    }
}
