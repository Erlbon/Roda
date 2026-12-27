// Roda addition (20 Dec 2026, cards 3850A-3858A). Licensed under the Apache License 2.0, like the rest of this tree.
// Zero-dependency JSON-RPC 2.0 client for Spoke-Ego over Windows named pipes (HeaderDelimited framing,
// compatible with StreamJsonRpc's HeaderDelimitedMessageHandler in Spoke-Ego's ego-daemon.exe).
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Security.Cryptography;
using System.Security.Principal;
using System.Text;
using System.Text.Json;
using System.Threading;
using System.Threading.Tasks;

namespace Roda.Common.Ego
{
    public sealed class EgoRpcException : Exception
    {
        public const int Refused = -32003;
        public const int SignInTimedOut = -32007;
        public const int SignInAgain = -32009;
        public const int GoogleUnreachable = -32010;

        public int ErrorCode { get; }

        public EgoRpcException(int errorCode, string message) : base(message)
        {
            ErrorCode = errorCode;
        }
    }

    public sealed record EgoGrantRevokedEvent(string Scope, string Reason, DateTimeOffset Ts);
    public sealed record EgoSecretChangedEvent(string SecretId, string Change, int Version, DateTimeOffset Ts);
    public sealed record EgoApprovalPromptRequest(string CallerId, string SecretId, string Label, string Reason);

    public sealed record EgoMigrateItem(
        string SecretId,
        string Label,
        string Value,
        string Encoding,
        string OwnerCaller,
        string Source);

    public sealed record EgoMigrateResult(string[] Migrated, string[] SkippedExisting);

    public sealed record EgoSecretMeta(
        string SecretId,
        string Namespace,
        string Label,
        string OwnerCaller,
        string Profile,
        DateTimeOffset CreatedUtc,
        DateTimeOffset UpdatedUtc,
        int Version);

    public sealed record EgoGrantInfo(
        string GrantId,
        string CallerId,
        string Scope,
        string Policy,
        DateTimeOffset UpdatedUtc);

    public sealed record EgoAuditEntry(
        long Seq,
        DateTimeOffset Ts,
        string CallerId,
        string Action,
        string SecretId,
        string Outcome,
        string Policy,
        string PrevHash,
        string EntryHash);

    public sealed record EgoAuditVerifyResult(bool Valid, long EntriesChecked, long? FirstBrokenSeq);

    /// <summary>
    /// Talks to Spoke-Ego's local named pipe (\\.\pipe\Roda.Ego.&lt;UserSID&gt;) using JSON-RPC 2.0
    /// with Content-Length header framing and per-request nonce/timestamp replay protection.
    /// </summary>
    public sealed class EgoPipeClient : IAsyncDisposable, IDisposable
    {
        private static readonly UTF8Encoding Utf8NoBom = new UTF8Encoding(false);

        private readonly NamedPipeClientStream _pipe;
        private readonly SemaphoreSlim _writeLock = new SemaphoreSlim(1, 1);
        private readonly ConcurrentDictionary<int, TaskCompletionSource<JsonElement>> _pending = new ConcurrentDictionary<int, TaskCompletionSource<JsonElement>>();
        private readonly CancellationTokenSource _cts = new CancellationTokenSource();
        private readonly Task _readLoop;
        private int _nextId;
        private bool _disposed;

        public event Action<EgoGrantRevokedEvent> GrantRevoked;
        public event Action<EgoSecretChangedEvent> SecretChanged;
        public Func<EgoApprovalPromptRequest, Task<string>> ApprovalPromptHandler { get; set; }

        /// <summary>Ends when the connection does, whichever side closed it.</summary>
        public Task Closed => _readLoop;

        private EgoPipeClient(NamedPipeClientStream pipe)
        {
            _pipe = pipe;
            _readLoop = Task.Run(() => ReadLoopAsync(_cts.Token));
        }

        public static string GetDefaultPipeName()
        {
            string sid = WindowsIdentity.GetCurrent().User?.Value ?? "unknown";
            return "Roda.Ego." + sid;
        }

        public static async Task<EgoPipeClient> ConnectAsync(string pipeName = null, int timeoutMs = 1000, CancellationToken ct = default)
        {
            string target = string.IsNullOrWhiteSpace(pipeName) ? GetDefaultPipeName() : pipeName;
            var pipe = new NamedPipeClientStream(".", target, PipeDirection.InOut, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
            try
            {
                await pipe.ConnectAsync(timeoutMs, ct).ConfigureAwait(false);
                return new EgoPipeClient(pipe);
            }
            catch
            {
                await pipe.DisposeAsync().ConfigureAwait(false);
                throw;
            }
        }

        public static async Task<EgoPipeClient> TryConnectAsync(string pipeName = null, int timeoutMs = 300, CancellationToken ct = default)
        {
            try
            {
                return await ConnectAsync(pipeName, timeoutMs, ct).ConfigureAwait(false);
            }
            catch (TimeoutException) { return null; }
            catch (IOException) { return null; }
            catch (UnauthorizedAccessException) { return null; }
        }

        public async Task<string> PingCallerIdAsync(CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("ego.ping", new { meta = NewMeta() }, ct).ConfigureAwait(false);
            return res.TryGetProperty("caller_id", out JsonElement cid) ? cid.GetString() : null;
        }

        public async Task<bool> IsWindowsHelloAvailableAsync(CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("ego.ping", new { meta = NewMeta() }, ct).ConfigureAwait(false);
            return res.TryGetProperty("windows_hello_available", out JsonElement hello) && hello.ValueKind == JsonValueKind.True;
        }

        /// <summary>Stores a secret that only Roda can read, and only after Windows Hello. The rules come first, so the secret is
        /// never there without them; Ego refuses them on a PC without Windows Hello.</summary>
        public async Task LockAwayAsync(string secretId, string label, string value, CancellationToken ct = default)
        {
            const string shell = "roda-shell";
            await SetGrantAsync(shell, secretId, "WindowsHello", ct).ConfigureAwait(false);
            string ns = secretId.Substring(0, secretId.IndexOf('/'));
            var others = new HashSet<string>(StringComparer.Ordinal) { "spoke-" + ns };
            foreach (EgoGrantInfo grant in await ListGrantsAsync(ct: ct).ConfigureAwait(false))
                if (grant.Scope == ns + "/*" && grant.CallerId != shell) others.Add(grant.CallerId);
            foreach (string caller in others)
                await SetGrantAsync(caller, secretId, "Deny", ct).ConfigureAwait(false);
            await SetSecretAsync(secretId, label, value, shell, ct: ct).ConfigureAwait(false);
        }

        public async Task<string> GetSecretAsync(string secretId, string reason = null, CancellationToken ct = default)
        {
            try
            {
                JsonElement res = await InvokeAsync("secret.get", new
                {
                    meta = NewMeta(),
                    secret_id = secretId,
                    reason
                }, ct).ConfigureAwait(false);
                return res.TryGetProperty("value", out JsonElement val) ? val.GetString() : null;
            }
            catch (EgoRpcException ex) when (ex.ErrorCode == -32005) // EGO_NOT_FOUND
            {
                return null;
            }
        }

        public async Task<bool> SecretExistsAsync(string secretId, CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("secret.exists", new
            {
                meta = NewMeta(),
                secret_id = secretId
            }, ct).ConfigureAwait(false);
            return res.TryGetProperty("exists", out JsonElement ex) && ex.GetBoolean();
        }

        public async Task<int> SetSecretAsync(
            string secretId,
            string label,
            string value,
            string ownerCaller = null,
            string encoding = "utf8",
            string profile = "personal",
            CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("secret.set", new
            {
                meta = NewMeta(),
                secret_id = secretId,
                label,
                value,
                encoding,
                profile,
                owner_caller = ownerCaller
            }, ct).ConfigureAwait(false);
            return res.TryGetProperty("version", out JsonElement v) ? v.GetInt32() : 1;
        }

        public async Task<bool> DeleteSecretAsync(string secretId, CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("secret.delete", new
            {
                meta = NewMeta(),
                secret_id = secretId
            }, ct).ConfigureAwait(false);
            return res.TryGetProperty("deleted", out JsonElement d) && d.GetBoolean();
        }

        public async Task<EgoMigrateResult> MigrateBatchAsync(EgoMigrateItem[] items, CancellationToken ct = default)
        {
            var wireItems = new object[items.Length];
            for (int i = 0; i < items.Length; i++)
            {
                EgoMigrateItem item = items[i];
                wireItems[i] = new
                {
                    secret_id = item.SecretId,
                    label = item.Label,
                    value = item.Value,
                    encoding = item.Encoding,
                    owner_caller = item.OwnerCaller,
                    source = item.Source
                };
            }

            JsonElement res = await InvokeAsync("secret.migrate_batch", new
            {
                meta = NewMeta(),
                items = wireItems
            }, ct).ConfigureAwait(false);

            string[] migrated = ReadStringArray(res, "migrated");
            string[] skipped = ReadStringArray(res, "skipped_existing");
            return new EgoMigrateResult(migrated, skipped);
        }

        public async Task<EgoSecretMeta[]> ListSecretsMetaAsync(string namespaceFilter = null, CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("secret.list_meta", new
            {
                meta = NewMeta(),
                @namespace = namespaceFilter
            }, ct).ConfigureAwait(false);

            if (!res.TryGetProperty("items", out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
                return Array.Empty<EgoSecretMeta>();

            var list = new EgoSecretMeta[arr.GetArrayLength()];
            int i = 0;
            foreach (JsonElement el in arr.EnumerateArray())
            {
                list[i++] = new EgoSecretMeta(
                    Str(el, "secret_id"),
                    Str(el, "namespace"),
                    Str(el, "label"),
                    Str(el, "owner_caller"),
                    Str(el, "profile", "personal"),
                    Dto(el, "created_utc"),
                    Dto(el, "updated_utc"),
                    el.TryGetProperty("version", out JsonElement v) ? v.GetInt32() : 1);
            }
            return list;
        }

        public async Task<EgoGrantInfo[]> ListGrantsAsync(string callerId = null, CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("grant.list", new
            {
                meta = NewMeta(),
                caller_id = callerId
            }, ct).ConfigureAwait(false);

            if (!res.TryGetProperty("grants", out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
                return Array.Empty<EgoGrantInfo>();

            var list = new EgoGrantInfo[arr.GetArrayLength()];
            int i = 0;
            foreach (JsonElement el in arr.EnumerateArray())
            {
                list[i++] = new EgoGrantInfo(
                    Str(el, "grant_id"),
                    Str(el, "caller_id"),
                    Str(el, "scope"),
                    Str(el, "policy"),
                    Dto(el, "updated_utc"));
            }
            return list;
        }

        public async Task SetGrantAsync(string callerId, string scope, string policy, CancellationToken ct = default)
        {
            await InvokeAsync("grant.set", new
            {
                meta = NewMeta(),
                caller_id = callerId,
                scope,
                policy
            }, ct).ConfigureAwait(false);
        }

        public async Task<bool> RevokeGrantAsync(string callerId, string scope, CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("grant.revoke", new
            {
                meta = NewMeta(),
                caller_id = callerId,
                scope
            }, ct).ConfigureAwait(false);
            return res.TryGetProperty("revoked", out JsonElement r) && r.GetBoolean();
        }

        /// <summary>Takes back standing permission for a secret from every program that has it. Roda itself reads the chat
        /// secrets for Garrio, so revoking only the owner would leave Roda reading them.</summary>
        public async Task RevokeSecretAsync(string ownerCaller, string secretId, CancellationToken ct = default)
        {
            string wildcard = secretId.Substring(0, secretId.IndexOf('/')) + "/*";
            var callers = new HashSet<string>(StringComparer.Ordinal) { ownerCaller };
            foreach (EgoGrantInfo grant in await ListGrantsAsync(ct: ct).ConfigureAwait(false))
            {
                if (grant.Scope == secretId || grant.Scope == wildcard)
                    callers.Add(grant.CallerId);
            }

            foreach (string caller in callers)
                await RevokeGrantAsync(caller, secretId, ct).ConfigureAwait(false);
        }

        public async Task<EgoAuditEntry[]> TailAuditAsync(int limit = 50, long? beforeSeq = null, CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("audit.tail", new
            {
                meta = NewMeta(),
                limit,
                before_seq = beforeSeq
            }, ct).ConfigureAwait(false);

            if (!res.TryGetProperty("entries", out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
                return Array.Empty<EgoAuditEntry>();

            var list = new EgoAuditEntry[arr.GetArrayLength()];
            int i = 0;
            foreach (JsonElement el in arr.EnumerateArray())
            {
                list[i++] = new EgoAuditEntry(
                    el.TryGetProperty("seq", out JsonElement sq) ? sq.GetInt64() : 0,
                    Dto(el, "ts"),
                    Str(el, "caller_id"),
                    Str(el, "action"),
                    Str(el, "secret_id"),
                    Str(el, "outcome"),
                    Str(el, "policy"),
                    Str(el, "prev_hash"),
                    Str(el, "entry_hash"));
            }
            return list;
        }

        public async Task<EgoAuditVerifyResult> VerifyAuditAsync(CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("audit.verify", new { meta = NewMeta() }, ct).ConfigureAwait(false);
            bool valid = res.TryGetProperty("valid", out JsonElement v) && v.GetBoolean();
            long count = res.TryGetProperty("entries_checked", out JsonElement c) ? c.GetInt64() : 0;
            long? broken = res.TryGetProperty("first_broken_seq", out JsonElement b) && b.ValueKind == JsonValueKind.Number ? b.GetInt64() : (long?)null;
            return new EgoAuditVerifyResult(valid, count, broken);
        }

        /// <summary>What this Ego can do; "accounts" is signing in with Google (Ego 0.1.1 lacks it).</summary>
        public async Task<string[]> GetCapabilitiesAsync(CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("ego.ping", new { meta = NewMeta() }, ct).ConfigureAwait(false);
            return ReadStringArray(res, "capabilities");
        }

        public async Task SetGoogleClientAsync(string clientId, string clientSecret, CancellationToken ct = default)
        {
            await InvokeAsync("account.set_client", new
            {
                meta = NewMeta(),
                client_id = clientId,
                client_secret = clientSecret
            }, ct).ConfigureAwait(false);
        }

        /// <summary>The address Roda opens in the default browser.</summary>
        public async Task<string> SignInStartAsync(CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("account.sign_in_start", new { meta = NewMeta() }, ct).ConfigureAwait(false);
            return Str(res, "url", null);
        }

        /// <summary>Waits (Ego gives up after 5 minutes) while the person signs in; the connection must stay open.</summary>
        public async Task<(string AccountId, string Email)> SignInFinishAsync(CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("account.sign_in_finish", new { meta = NewMeta() }, ct).ConfigureAwait(false);
            return (Str(res, "account_id"), Str(res, "email"));
        }

        public async Task SignInCancelAsync(CancellationToken ct = default)
        {
            await InvokeAsync("account.sign_in_cancel", new { meta = NewMeta() }, ct).ConfigureAwait(false);
        }

        public async Task<string> GetAccountTokenAsync(string accountId, CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("account.token", new { meta = NewMeta(), account_id = accountId }, ct).ConfigureAwait(false);
            return Str(res, "access_token", null);
        }

        /// <summary>False when the account is removed here but Google could not be reached to take back Roda's access.</summary>
        public async Task<bool> SignOutAsync(string accountId, CancellationToken ct = default)
        {
            JsonElement res = await InvokeAsync("account.sign_out", new { meta = NewMeta(), account_id = accountId }, ct).ConfigureAwait(false);
            return res.TryGetProperty("revoked_at_google", out JsonElement r) && r.ValueKind == JsonValueKind.True;
        }

        private static string Str(JsonElement obj, string prop, string fallback = "") =>
            obj.TryGetProperty(prop, out JsonElement el) && el.ValueKind == JsonValueKind.String ? el.GetString() : fallback;

        private static DateTimeOffset Dto(JsonElement obj, string prop) =>
            obj.TryGetProperty(prop, out JsonElement el) && el.TryGetDateTimeOffset(out var d) ? d : DateTimeOffset.MinValue;

        private async Task<JsonElement> InvokeAsync(string method, object parameters, CancellationToken ct)
        {
            int id = Interlocked.Increment(ref _nextId);
            var tcs = new TaskCompletionSource<JsonElement>(TaskCreationOptions.RunContinuationsAsynchronously);
            _pending[id] = tcs;

            using var reg = ct.Register(() => tcs.TrySetCanceled(ct));

            try
            {
                byte[] body = JsonSerializer.SerializeToUtf8Bytes(new
                {
                    jsonrpc = "2.0",
                    id,
                    method,
                    @params = parameters
                });

                byte[] header = Encoding.ASCII.GetBytes("Content-Length: " + body.Length.ToString() + "\r\n\r\n");

                await _writeLock.WaitAsync(ct).ConfigureAwait(false);
                try
                {
                    await _pipe.WriteAsync(header, 0, header.Length, ct).ConfigureAwait(false);
                    await _pipe.WriteAsync(body, 0, body.Length, ct).ConfigureAwait(false);
                    await _pipe.FlushAsync(ct).ConfigureAwait(false);
                }
                finally
                {
                    Array.Clear(body, 0, body.Length);
                    _writeLock.Release();
                }

                return await tcs.Task.ConfigureAwait(false);
            }
            catch
            {
                _pending.TryRemove(id, out _);
                throw;
            }
        }

        private async Task ReadLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested && _pipe.IsConnected)
                {
                    int contentLength = await ReadContentLengthAsync(ct).ConfigureAwait(false);
                    if (contentLength <= 0)
                        break;

                    byte[] payload = new byte[contentLength];
                    int read = 0;
                    while (read < contentLength)
                    {
                        int n = await _pipe.ReadAsync(payload, read, contentLength - read, ct).ConfigureAwait(false);
                        if (n == 0) return;
                        read += n;
                    }

                    try
                    {
                        using JsonDocument doc = JsonDocument.Parse(payload);
                        DispatchMessage(doc.RootElement);
                    }
                    finally
                    {
                        Array.Clear(payload, 0, payload.Length);
                    }
                }
            }
            catch (OperationCanceledException) { }
            catch (IOException) { }
            catch (ObjectDisposedException) { }
            finally
            {
                foreach (var kv in _pending)
                    kv.Value.TrySetException(new IOException("Spoke-Ego pipe connection closed."));
                _pending.Clear();
            }
        }

        private async Task<int> ReadContentLengthAsync(CancellationToken ct)
        {
            var headerBytes = new MemoryStream(64);
            byte[] one = new byte[1];
            int crlfCount = 0;

            while (true)
            {
                int n = await _pipe.ReadAsync(one, 0, 1, ct).ConfigureAwait(false);
                if (n == 0) return -1;

                byte b = one[0];
                headerBytes.WriteByte(b);

                if (b == '\r' && (crlfCount == 0 || crlfCount == 2)) crlfCount++;
                else if (b == '\n' && (crlfCount == 1 || crlfCount == 3)) crlfCount++;
                else crlfCount = 0;

                if (crlfCount == 4)
                    break;

                if (headerBytes.Length > 4096)
                    throw new IOException("Oversized JSON-RPC header.");
            }

            string headers = Encoding.ASCII.GetString(headerBytes.ToArray());
            foreach (string line in headers.Split(new[] { "\r\n" }, StringSplitOptions.RemoveEmptyEntries))
            {
                if (line.StartsWith("Content-Length:", StringComparison.OrdinalIgnoreCase))
                {
                    string num = line.Substring("Content-Length:".Length).Trim();
                    if (int.TryParse(num, out int len) && len > 0)
                        return len;
                }
            }

            return -1;
        }

        private void DispatchMessage(JsonElement root)
        {
            if (root.TryGetProperty("method", out JsonElement methodProp))
            {
                string method = methodProp.GetString();
                bool hasParams = root.TryGetProperty("params", out JsonElement p);

                if (root.TryGetProperty("id", out JsonElement reqIdProp))
                {
                    // Server-to-client JSON-RPC request (e.g. approval.prompt)
                    JsonElement idClone = reqIdProp.Clone();
                    JsonElement paramsClone = hasParams ? p.Clone() : default;
                    _ = Task.Run(() => HandleIncomingRequestAsync(idClone, method, paramsClone));
                    return;
                }

                if (!hasParams)
                    return;

                if (string.Equals(method, "grant.revoked", StringComparison.Ordinal))
                {
                    string scope = p.TryGetProperty("scope", out JsonElement s) ? s.GetString() : "";
                    string reason = p.TryGetProperty("reason", out JsonElement r) ? r.GetString() : "";
                    DateTimeOffset ts = p.TryGetProperty("ts", out JsonElement t) && t.TryGetDateTimeOffset(out var dto) ? dto : DateTimeOffset.UtcNow;
                    GrantRevoked?.Invoke(new EgoGrantRevokedEvent(scope, reason, ts));
                }
                else if (string.Equals(method, "secret.changed", StringComparison.Ordinal))
                {
                    string sid = p.TryGetProperty("secret_id", out JsonElement s) ? s.GetString() : "";
                    string change = p.TryGetProperty("change", out JsonElement c) ? c.GetString() : "";
                    int ver = p.TryGetProperty("version", out JsonElement v) ? v.GetInt32() : 0;
                    DateTimeOffset ts = p.TryGetProperty("ts", out JsonElement t) && t.TryGetDateTimeOffset(out var dto) ? dto : DateTimeOffset.UtcNow;
                    SecretChanged?.Invoke(new EgoSecretChangedEvent(sid, change, ver, ts));
                }
                return;
            }

            if (root.TryGetProperty("id", out JsonElement idProp) && idProp.ValueKind == JsonValueKind.Number)
            {
                int id = idProp.GetInt32();
                if (!_pending.TryRemove(id, out var tcs))
                    return;

                if (root.TryGetProperty("error", out JsonElement err))
                {
                    int code = err.TryGetProperty("code", out JsonElement c) ? c.GetInt32() : -32000;
                    string msg = err.TryGetProperty("message", out JsonElement m) ? m.GetString() : "Spoke-Ego RPC error.";
                    tcs.TrySetException(new EgoRpcException(code, msg));
                    return;
                }

                if (root.TryGetProperty("result", out JsonElement result))
                {
                    tcs.TrySetResult(result.Clone());
                    return;
                }

                tcs.TrySetResult(default);
            }
        }

        private async Task HandleIncomingRequestAsync(JsonElement idElement, string method, JsonElement p)
        {
            object idValue = idElement.ValueKind == JsonValueKind.Number && idElement.TryGetInt64(out long num)
                ? (object)num
                : idElement.GetString();

            try
            {
                // Without a handler the answer is "method not found", and Ego asks through another connection
                if (string.Equals(method, "approval.prompt", StringComparison.Ordinal) && ApprovalPromptHandler is { } handler)
                {
                    string callerId = p.ValueKind == JsonValueKind.Object && p.TryGetProperty("caller_id", out JsonElement c) ? c.GetString() : "";
                    string secretId = p.ValueKind == JsonValueKind.Object && p.TryGetProperty("secret_id", out JsonElement s) ? s.GetString() : "";
                    string label = p.ValueKind == JsonValueKind.Object && p.TryGetProperty("label", out JsonElement l) ? l.GetString() : secretId;
                    string reason = p.ValueKind == JsonValueKind.Object && p.TryGetProperty("reason", out JsonElement r) ? r.GetString() : null;

                    string decision = "Deny";
                    try
                    {
                        string res = await handler(new EgoApprovalPromptRequest(callerId, secretId, label, reason)).ConfigureAwait(false);
                        if (!string.IsNullOrWhiteSpace(res))
                            decision = res;
                    }
                    catch
                    {
                        decision = "Deny";
                    }

                    await SendRawMessageAsync(new
                    {
                        jsonrpc = "2.0",
                        id = idValue,
                        result = new { decision }
                    }).ConfigureAwait(false);
                    return;
                }

                await SendRawMessageAsync(new
                {
                    jsonrpc = "2.0",
                    id = idValue,
                    error = new { code = -32601, message = "Method not found: " + method }
                }).ConfigureAwait(false);
            }
            catch
            {
                // Pipe closing; ignore.
            }
        }

        private async Task SendRawMessageAsync(object payload)
        {
            byte[] body = JsonSerializer.SerializeToUtf8Bytes(payload);
            byte[] header = Encoding.ASCII.GetBytes($"Content-Length: {body.Length}\r\n\r\n");

            await _writeLock.WaitAsync(_cts.Token).ConfigureAwait(false);
            try
            {
                await _pipe.WriteAsync(header, 0, header.Length, _cts.Token).ConfigureAwait(false);
                await _pipe.WriteAsync(body, 0, body.Length, _cts.Token).ConfigureAwait(false);
                await _pipe.FlushAsync(_cts.Token).ConfigureAwait(false);
            }
            finally
            {
                _writeLock.Release();
            }
        }

        private static object NewMeta()
        {
            byte[] nonce = RandomNumberGenerator.GetBytes(16);
            return new
            {
                nonce = Convert.ToHexString(nonce).ToLowerInvariant(),
                ts = DateTimeOffset.UtcNow.ToString("O")
            };
        }

        private static string[] ReadStringArray(JsonElement obj, string propName)
        {
            if (!obj.TryGetProperty(propName, out JsonElement arr) || arr.ValueKind != JsonValueKind.Array)
                return Array.Empty<string>();
            var list = new string[arr.GetArrayLength()];
            int i = 0;
            foreach (JsonElement el in arr.EnumerateArray())
                list[i++] = el.GetString();
            return list;
        }

        public void Dispose()
        {
            if (_disposed) return;
            _disposed = true;
            _cts.Cancel();
            _pipe.Dispose();
            _writeLock.Dispose();
            _cts.Dispose();
        }

        public async ValueTask DisposeAsync()
        {
            if (_disposed) return;
            _disposed = true;
            _cts.Cancel();
            await _pipe.DisposeAsync().ConfigureAwait(false);
            try { await _readLoop.ConfigureAwait(false); } catch { }
            _writeLock.Dispose();
            _cts.Dispose();
        }
    }
}
