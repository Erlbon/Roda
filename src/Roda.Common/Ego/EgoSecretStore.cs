// Roda addition (20 Dec 2026, cards 3850A-3858A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.Common.Garrio;

namespace Roda.Common.Ego
{
    /// <summary>
    /// Ego-backed ISecretStore with MSJW fallback to Windows Credential Manager when Spoke-Ego is not running.
    /// Maps Ego secret IDs (e.g. "garrio/history-key") to legacy Credential Manager target names
    /// ("Roda/Garrio/history-key") when falling back.
    /// </summary>
    public sealed class EgoSecretStore : ISecretStore, IDisposable
    {
        private readonly string _pipeName;
        private readonly string _legacyPrefix;
        private readonly bool _allowLegacyFallback;
        private readonly object _lock = new object();
        private EgoPipeClient _client;
        private volatile bool _moved;
        private bool _disposed;

        public event Action Connected;
        public event Action<EgoGrantRevokedEvent> GrantRevoked;
        public event Action<EgoSecretChangedEvent> SecretChanged;
        public Func<EgoApprovalPromptRequest, System.Threading.Tasks.Task<string>> ApprovalPromptHandler { get; set; }

        public EgoSecretStore(string pipeName = null, string legacyPrefix = "Roda", bool allowLegacyFallback = true)
        {
            _pipeName = pipeName;
            _legacyPrefix = legacyPrefix ?? "Roda";
            _allowLegacyFallback = allowLegacyFallback;
        }

        private string GarrioPrefix => _legacyPrefix + "/Garrio";

        public bool IsEgoConnected
        {
            get
            {
                lock (_lock) return _client != null;
            }
        }

        /// <summary>
        /// Connects to Spoke-Ego if available. Returns true when connected.
        /// </summary>
        public bool TryConnect(int timeoutMs = 250)
        {
            lock (_lock)
            {
                if (_disposed) return false;
                if (_client != null) return true;
            }

            EgoPipeClient connected = EgoPipeClient.TryConnectAsync(_pipeName, timeoutMs).GetAwaiter().GetResult();
            if (connected == null)
                return false;

            // Before anything is read: what was saved or forgotten in Credential Manager while Ego was away counts first
            bool moved = !_allowLegacyFallback || MoveIntoEgo(connected, firstTry: true);

            lock (_lock)
            {
                if (_disposed)
                {
                    connected.Dispose();
                    return false;
                }
                if (_client != null)
                {
                    connected.Dispose();
                    return true;
                }

                connected.GrantRevoked += OnGrantRevoked;
                connected.SecretChanged += OnSecretChanged;
                connected.ApprovalPromptHandler = req => ApprovalPromptHandler != null
                    ? ApprovalPromptHandler(req)
                    : System.Threading.Tasks.Task.FromResult("Deny");
                _client = connected;
                _moved = moved;
            }
            Connected?.Invoke();
            return true;
        }

        /// <summary>Moves Credential Manager's secrets into Ego (3855A). False when the move did not finish: the connection is
        /// kept all the same (Ego asks its questions through it), what was not moved stays in Credential Manager and is
        /// read from there, and <see cref="StayConnectedAsync"/> tries again. Before 24 Dec 2026 a move that did not finish
        /// on the first connection was only tried again when Ego restarted.</summary>
        private bool MoveIntoEgo(EgoPipeClient client, bool firstTry)
        {
            try
            {
                using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                EgoMigrator.MigrateGarrioAsync(client, GarrioPrefix, limit.Token).GetAwaiter().GetResult();
                EgoMigrator.NoteHeldAsync(client, GarrioPrefix, limit.Token).GetAwaiter().GetResult();
                return true;
            }
            catch (Exception ex)
            {
                if (firstTry)
                    ShellLogger.Warning($"EgoSecretStore: moving Credential Manager's secrets into Spoke-Ego did not finish ({ex.GetType().Name}: {ex.Message}); trying again while connected");
                return false;
            }
        }

        /// <summary>Connects as soon as Ego is there, and again each time the connection ends. Ego asks its questions
        /// through this connection and refuses the program when there is none.</summary>
        public async Task StayConnectedAsync(TimeSpan retry)
        {
            while (!_disposed)
            {
                TryConnect(timeoutMs: 0);
                EgoPipeClient client;
                lock (_lock) client = _client;
                if (client != null)
                {
                    // Twice as long between tries each time, up to five minutes, for a move Ego keeps refusing
                    for (TimeSpan wait = retry; !_moved && !client.Closed.IsCompleted; wait = TimeSpan.FromTicks(Math.Min(wait.Ticks * 2, TimeSpan.FromMinutes(5).Ticks)))
                    {
                        await Task.WhenAny(client.Closed, Task.Delay(wait)).ConfigureAwait(false);
                        if (!client.Closed.IsCompleted && MoveIntoEgo(client, firstTry: false))
                            _moved = true;
                    }
                    await Task.WhenAny(client.Closed).ConfigureAwait(false);
                    DropClient(client);
                }
                await Task.Delay(retry).ConfigureAwait(false);
            }
        }

        public string Read(string secretId, string reason = null)
        {
            EgoPipeClient client = GetClientOrTryConnect();
            string notMovedYet = NotMovedYet(client, secretId);
            if (notMovedYet != null)
                return notMovedYet;
            if (client != null)
            {
                try
                {
                    return Answer(client.GetSecretAsync(secretId, reason));
                }
                catch (EgoRpcException ex) when (ex.ErrorCode == -32003 || ex.ErrorCode == -32004 || ex.ErrorCode == EgoRpcException.SignInTimedOut)
                {
                    // Denied, Windows Hello failed, or nobody answered the question within Ego's time: never silently bypass
                    // Ego into legacy store, and keep the connection (dropping it made Roda connect again and ask again, each minute).
                    return null;
                }
                catch
                {
                    DropClient(client);
                }
            }

            return _allowLegacyFallback ? WindowsCredentials.Read(ToLegacyTarget(secretId)) : null;
        }

        public bool Exists(string secretId)
        {
            EgoPipeClient client = GetClientOrTryConnect();
            if (NotMovedYet(client, secretId) != null)
                return true;
            if (client != null)
            {
                try
                {
                    return Answer(client.SecretExistsAsync(secretId));
                }
                catch
                {
                    DropClient(client);
                }
            }

            return _allowLegacyFallback && (WindowsCredentials.Read(ToLegacyTarget(secretId)) != null || IsNotedAsHeld(secretId));
        }

        /// <summary>True when Ego held the secret the last time Roda saw it, also while Ego is not running.</summary>
        public bool IsNotedAsHeld(string secretId) =>
            _allowLegacyFallback && IsGarrios(secretId) && WindowsCredentials.Read(EgoMigrator.HeldNote(GarrioPrefix, secretId)) != null;

        private void NoteHeld(string secretId, bool held)
        {
            if (!_allowLegacyFallback || !IsGarrios(secretId)) return;
            string note = EgoMigrator.HeldNote(GarrioPrefix, secretId);
            if (held) WindowsCredentials.Write(note, "1");
            else WindowsCredentials.Delete(note);
        }

        private static bool IsGarrios(string secretId) => secretId.StartsWith("garrio/", StringComparison.Ordinal);

        public void Write(string secretId, string label, string secret, string ownerCaller = null)
        {
            EgoPipeClient client = GetClientOrTryConnect();
            if (client != null)
            {
                try
                {
                    Await(client.SetSecretAsync(secretId, label, secret, ownerCaller));
                    ForgetNotMoved(secretId);
                    NoteHeld(secretId, true);
                    return;
                }
                catch (EgoRpcException)
                {
                    throw;
                }
                catch
                {
                    DropClient(client);
                }
            }

            if (!_allowLegacyFallback)
                throw new InvalidOperationException("Spoke-Ego is not running.");

            WindowsCredentials.Write(ToLegacyTarget(secretId), secret);
        }

        public void Delete(string secretId)
        {
            EgoPipeClient client = GetClientOrTryConnect();
            if (client != null)
            {
                try
                {
                    Await(client.DeleteSecretAsync(secretId));
                    ForgetNotMoved(secretId);
                    NoteHeld(secretId, false);
                    return;
                }
                catch
                {
                    DropClient(client);
                }
            }

            if (_allowLegacyFallback)
            {
                string target = ToLegacyTarget(secretId);
                WindowsCredentials.Delete(target);
                NoteHeld(secretId, false);
                if (IsGarrios(secretId))
                    EgoMigrator.RememberForgotten(GarrioPrefix, target);
            }
        }

        public bool CanLockAway => InEgo(async client => await client.IsWindowsHelloAvailableAsync().ConfigureAwait(false));

        public bool LockAway(string secretId, string label, string secret)
        {
            bool stored = InEgo(async client =>
            {
                await client.LockAwayAsync(secretId, label, secret).ConfigureAwait(false);
                return true;
            });
            if (stored) NoteHeld(secretId, true);
            return stored;
        }

        // False when Ego is away or refuses: there is no fallback to Credential Manager, which asks for no Windows Hello
        private bool InEgo(Func<EgoPipeClient, Task<bool>> call)
        {
            EgoPipeClient client = GetClientOrTryConnect();
            if (client == null) return false;
            try
            {
                return Answer(call(client));
            }
            catch (EgoRpcException)
            {
                return false;
            }
            catch
            {
                DropClient(client);
                return false;
            }
        }

        /// <summary>Runs a call on the connection the store keeps (the one Ego asks its questions through).</summary>
        public Task<T> UseClientAsync<T>(Func<EgoPipeClient, Task<T>> call)
        {
            EgoPipeClient client;
            lock (_lock) client = _client;
            if (client == null)
                throw new System.IO.IOException("Spoke-Ego is not running.");
            return call(client);
        }

        /// <summary>Waits for Ego. Ego may ask the person before it answers, and that question is shown on Roda's window
        /// thread: waiting there keeps the thread working, or each waits for the other and Roda freezes.</summary>
        internal static void Await(Task answer)
        {
            if (Dispatcher.FromThread(Thread.CurrentThread) != null && !answer.IsCompleted)
            {
                var frame = new DispatcherFrame();
                answer.ContinueWith(_ => frame.Continue = false, TaskScheduler.Default);
                Dispatcher.PushFrame(frame);
            }
            answer.GetAwaiter().GetResult();
        }

        private static T Answer<T>(Task<T> answer)
        {
            Await(answer);
            return answer.Result;
        }

        /// <summary>While the move into Ego has not finished, a secret still in Credential Manager is the one that counts:
        /// Ego does not have it yet, and asking Ego would make a stored key look missing.</summary>
        private string NotMovedYet(EgoPipeClient client, string secretId) =>
            client != null && !_moved && _allowLegacyFallback ? WindowsCredentials.Read(ToLegacyTarget(secretId)) : null;

        /// <summary>What was just written to or deleted from Ego is newer than a copy that was not moved yet.</summary>
        private void ForgetNotMoved(string secretId)
        {
            if (!_moved && _allowLegacyFallback)
                WindowsCredentials.Delete(ToLegacyTarget(secretId));
        }

        private EgoPipeClient GetClientOrTryConnect()
        {
            lock (_lock)
            {
                if (_client != null) return _client;
            }
            TryConnect();
            lock (_lock) return _client;
        }

        private void DropClient(EgoPipeClient failed)
        {
            lock (_lock)
            {
                if (_client == failed)
                {
                    _client.GrantRevoked -= OnGrantRevoked;
                    _client.SecretChanged -= OnSecretChanged;
                    _client = null;
                }
            }
            try { failed.Dispose(); } catch { }
        }

        private void OnGrantRevoked(EgoGrantRevokedEvent e) => GrantRevoked?.Invoke(e);
        private void OnSecretChanged(EgoSecretChangedEvent e) => SecretChanged?.Invoke(e);

        /// <summary>
        /// Maps "garrio/history-key" -> "Roda/Garrio/history-key" to preserve existing Credential Manager names.
        /// </summary>
        public string ToLegacyTarget(string secretId)
        {
            if (string.IsNullOrEmpty(secretId)) return _legacyPrefix;
            if (secretId.StartsWith("garrio/", StringComparison.Ordinal))
                return GarrioPrefix + "/" + secretId.Substring("garrio/".Length);
            return _legacyPrefix + "/" + secretId;
        }

        public void Dispose()
        {
            EgoPipeClient toDispose;
            lock (_lock)
            {
                if (_disposed) return;
                _disposed = true;
                toDispose = _client;
                _client = null;
            }
            if (toDispose != null)
            {
                toDispose.GrantRevoked -= OnGrantRevoked;
                toDispose.SecretChanged -= OnSecretChanged;
                toDispose.Dispose();
            }
        }
    }
}
