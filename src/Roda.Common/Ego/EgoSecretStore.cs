// Roda addition (20 Dec 2026, cards 3850A-3858A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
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
        private bool _disposed;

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
            if (_allowLegacyFallback)
            {
                try
                {
                    using var limit = new CancellationTokenSource(TimeSpan.FromSeconds(5));
                    EgoMigrator.MigrateGarrioAsync(connected, GarrioPrefix, limit.Token).GetAwaiter().GetResult();
                }
                catch
                {
                    // Nothing is lost: what was not moved stays in Credential Manager for the next connection
                }
            }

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
            }
            Connected?.Invoke();
            return true;
        }

        /// <summary>Raised (on the connecting thread) each time Ego is connected, at start or after it was away.</summary>
        public event Action Connected;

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
                    await Task.WhenAny(client.Closed).ConfigureAwait(false);
                    DropClient(client);
                }
                await Task.Delay(retry).ConfigureAwait(false);
            }
        }

        public string Read(string secretId, string reason = null)
        {
            EgoPipeClient client = GetClientOrTryConnect();
            if (client != null)
            {
                try
                {
                    return Answer(client.GetSecretAsync(secretId, reason));
                }
                catch (EgoRpcException ex) when (ex.ErrorCode == -32003 || ex.ErrorCode == -32004)
                {
                    // Denied or Windows Hello failed: never silently bypass Ego into legacy store.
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

            return _allowLegacyFallback && WindowsCredentials.Read(ToLegacyTarget(secretId)) != null;
        }

        public void Write(string secretId, string label, string secret, string ownerCaller = null)
        {
            EgoPipeClient client = GetClientOrTryConnect();
            if (client != null)
            {
                try
                {
                    Await(client.SetSecretAsync(secretId, label, secret, ownerCaller));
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
                if (secretId.StartsWith("garrio/", StringComparison.Ordinal))
                    EgoMigrator.RememberForgotten(GarrioPrefix, target);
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
