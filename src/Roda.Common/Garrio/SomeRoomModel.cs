// Roda addition (new file, 16 Dec 2026, cards 3240A-3247B). Licensed under the Apache License 2.0.
// The rules of the first SoMe room, with no window code: what the engine's events do to the account list and the
// conversation list, what the banner and the history strip say, unread counts, and the history of a conversation.
// The window (src/Roda/SomeWindow.cs) only draws this. Threading: not thread-safe; the caller hands it one event at a time.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.Json;

namespace Roda.Common.Garrio
{
    public sealed class SomeRoomModel
    {
        public const string WhatsApp = "prpl-hehoe-whatsmeow";

        public sealed class Account
        {
            public string Id;
            public string Protocol;
            public string Name;
            /// <summary>0 disconnected, 1 disconnecting, 2 connected, 3 connecting (INTERFACE.md, account_state); -1 before the first report.</summary>
            public int State = -1;
            public string Error = "";
            public List<(string Id, string Name)> Contacts = new List<(string, string)>();
            /// <summary>The engine waits for this account's password (password_needed) and Roda holds none that works.</summary>
            public bool NeedsPassword;
            public bool PasswordRejected;
            /// <summary>The QR code the account's phone must scan (event "qr"), until the account connects; else null.</summary>
            public string LinkQr;
            /// <summary>The code to type on the phone instead of scanning.</summary>
            public string LinkCode = "";

            public bool Connected => State == 2;

            /// <summary>3244A: a dropped account says why in the engine's own words; an account that waits for its password or its phone does too.</summary>
            public bool NeedsAttention => NeedsPassword || LinkQr != null || (State == 0 && Error.Length > 0);

            public string Title => string.IsNullOrEmpty(Name) ? Id : Name;
        }

        public sealed class Line
        {
            public string From;
            public bool Own;
            public string Text;
            public DateTime Time;
            public bool Failed;
        }

        public sealed class Conversation
        {
            public string Id;
            public string AccountId;
            public string Title;
            public bool Group;
            public int Unread;
            public List<Line> Lines = new List<Line>();
            public bool HistoryRequested;
        }

        private readonly Func<string, (string Key, object Value)[], bool> _send;
        private readonly Func<DateTime> _now;
        private readonly Queue<(string Protocol, string Name)> _pendingAdds = new Queue<(string, string)>();
        private readonly Queue<string> _pendingOpens = new Queue<string>();
        private readonly Queue<(string Conversation, string Text)> _unconfirmedOwn = new Queue<(string, string)>();

        public SomeRoomModel(Func<string, (string Key, object Value)[], bool> send, Func<DateTime> now = null)
        {
            _send = send;
            _now = now ?? (() => DateTime.Now);
        }

        public List<Account> Accounts { get; } = new List<Account>();
        public List<Conversation> Conversations { get; } = new List<Conversation>();
        public List<(string Id, string Name)> Protocols { get; } = new List<(string, string)>();
        public Conversation Selected { get; private set; }
        public GarrioState State { get; private set; } = GarrioState.Stopped;
        public GarrioHistoryState History { get; private set; } = GarrioHistoryState.Unknown;
        public string EngineReason { get; private set; } = "Garrio is off";

        /// <summary>Raised after anything changed; the window redraws.</summary>
        public event Action Changed;

        public bool Available => State == GarrioState.Connected;

        /// <summary>The engine's own name for a protocol ("Demo" for prpl-demo); the id while it is not known.</summary>
        public string ProtocolName(string id) => Protocols.FirstOrDefault(p => p.Id == id).Name ?? id;

        /// <summary>3251A: true when the engine is not on this PC (so "Get Spoke-Garrio..." belongs under the greyed line):
        /// before the client started, no program and no running pipe; after, the client's own Missing state.</summary>
        public static bool EngineMissing(bool clientStarted, bool engineThere, GarrioState state) =>
            clientStarted ? state == GarrioState.Missing : !engineThere;

        /// <summary>3242A: the strip above the room while the engine is not connected; null when it is.</summary>
        public string Banner => Available ? null : EngineReason + "...";

        /// <summary>3245A: a strip above the messages only for a closed history, and a quiet line for an unencrypted one.
        /// Null when the history is open and encrypted, or not known yet.</summary>
        public string HistoryStrip => History switch
        {
            GarrioHistoryState.KeyNeeded => "No history key: older messages are closed, and new ones are not saved.",
            GarrioHistoryState.WrongKey => "History closed: wrong key. New messages wait in memory.",
            GarrioHistoryState.OpenPlain => "History is not encrypted.",
            _ => null
        };

        /// <summary>True when the strip is a problem (amber, with the button to the key screens), not the quiet line.</summary>
        public bool HistoryNeedsKey => History == GarrioHistoryState.KeyNeeded || History == GarrioHistoryState.WrongKey;

        public bool HistoryOpen => History == GarrioHistoryState.OpenEncrypted || History == GarrioHistoryState.OpenPlain;

        public int UnreadTotal => Conversations.Sum(c => c.Unread);

        public void SetEngine(GarrioState state, string reason)
        {
            State = state;
            EngineReason = reason;
            Changed?.Invoke();
        }

        public void SetHistory(GarrioHistoryState state)
        {
            History = state;
            if (HistoryOpen && Selected != null) RequestHistory(Selected);
            Changed?.Invoke();
        }

        /// <summary>3243A: sends add_account; the account shows once the engine answers account_added.</summary>
        public bool AddAccount(string protocol, string name, string password = "")
        {
            // A WhatsApp account is its phone number, and the plugin reads the setting without checking that it is there
            if (protocol == WhatsApp) name = new string(name.Where(char.IsAsciiDigit).ToArray());
            if (name.Length == 0) return false;
            var fields = new List<(string, object)> { ("protocol", protocol), ("name", name) };
            if (protocol == WhatsApp) fields.Add(("settings", new Dictionary<string, string> { ["e164_phone_number"] = name }));
            if (password.Length > 0) fields.Add(("secret", password));
            bool ok = _send("add_account", fields.ToArray());
            if (ok) _pendingAdds.Enqueue((protocol, name));
            return ok;
        }

        /// <summary>The answer to an account that needs its password.</summary>
        public bool SetPassword(string accountId, string password)
        {
            var a = Accounts.FirstOrDefault(x => x.Id == accountId);
            if (a == null || !_send("set_password", new (string, object)[] { ("account", accountId), ("password", password) })) return false;
            a.NeedsPassword = false;
            Changed?.Invoke();
            return true;
        }

        /// <summary>3244A "Try again": a disconnected account starts a new attempt (engine command enable_account).</summary>
        public bool Retry(string accountId) => _send("enable_account", new (string, object)[] { ("account", accountId) });

        /// <summary>The plugin shows one code per sign-in and never a fresh one, so a new code is a new sign-in.</summary>
        public bool NewCode(string accountId)
        {
            var a = Accounts.FirstOrDefault(x => x.Id == accountId);
            if (a == null || !_send("disable_account", new (string, object)[] { ("account", accountId) })) return false;
            a.LinkQr = null;
            Changed?.Invoke();
            return Retry(accountId);
        }

        /// <summary>The account and its chats leave the room; saved history stays on this PC.</summary>
        public bool RemoveAccount(string accountId)
        {
            // Engine 0.1.0 has no remove_account, so switch the account off first; it keeps none past its own run anyway
            if (!_send("disable_account", new (string, object)[] { ("account", accountId) })) return false;
            _send("remove_account", new (string, object)[] { ("account", accountId) });
            Accounts.RemoveAll(a => a.Id == accountId);
            Conversations.RemoveAll(c => c.AccountId == accountId);
            if (Selected?.AccountId == accountId) Selected = null;
            Changed?.Invoke();
            return true;
        }

        public bool OpenChat(string accountId, string contactId)
        {
            bool ok = _send("open_dm", new (string, object)[] { ("account", accountId), ("contact", contactId) });
            if (ok) _pendingOpens.Enqueue(accountId);
            return ok;
        }

        public void Select(Conversation conversation)
        {
            Selected = conversation;
            if (conversation != null)
            {
                conversation.Unread = 0;
                if (HistoryOpen) RequestHistory(conversation);
            }
            Changed?.Invoke();
        }

        /// <summary>Called when the window closes: from then on a message counts as unread (3246A).</summary>
        public void Deselect() => Select(null);

        /// <summary>Sends text in the selected conversation. The line shows at once; "sent" with ok:false marks it failed.</summary>
        public bool SendText(string text)
        {
            var c = Selected;
            if (c == null || string.IsNullOrWhiteSpace(text)) return false;
            var line = new Line { From = "You", Own = true, Text = text, Time = _now() };
            c.Lines.Add(line);
            bool ok = _send("send", new (string, object)[] { ("account", c.AccountId), ("conversation", c.Id), ("text", text) });
            if (ok) _unconfirmedOwn.Enqueue((c.Id, text));
            else line.Failed = true;
            Changed?.Invoke();
            return ok;
        }

        public void Handle(string name, JsonElement body)
        {
            switch (name)
            {
                case "ready":
                    // A new connection, maybe to a new engine: what the last one reported may no longer exist
                    Accounts.Clear();
                    Conversations.Clear();
                    Selected = null;
                    _pendingAdds.Clear();
                    _pendingOpens.Clear();
                    _unconfirmedOwn.Clear();
                    _send("protocols", Array.Empty<(string, object)>());
                    break;
                case "protocols":
                    Protocols.Clear();
                    foreach (var item in Items(body)) Protocols.Add((Str(item, "id"), Str(item, "name")));
                    break;
                case "account_added":
                    AccountAdded(body);
                    break;
                case "account_state":
                    AccountState(body);
                    break;
                case "password_needed":
                    PasswordNeeded(body);
                    break;
                case "qr":
                    LinkCodeSeen(body);
                    break;
                case "contacts":
                    Contacts(body);
                    break;
                case "conversation":
                    ConversationSeen(body);
                    break;
                case "message":
                    MessageSeen(body);
                    break;
                case "sent":
                    if (body.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.False) MarkLastOwnFailed(Str(body, "conversation"));
                    break;
                case "history_months":
                    HistoryMonths(body);
                    break;
                case "history":
                    HistoryRead(body);
                    break;
                default:
                    return;
            }
            Changed?.Invoke();
        }

        private void AccountAdded(JsonElement body)
        {
            string id = Str(body, "account");
            if (id.Length == 0 || Accounts.Any(a => a.Id == id)) return;
            var pending = _pendingAdds.Count > 0 ? _pendingAdds.Dequeue() : (Protocol: "", Name: "");
            // Engine 0.1.0 names neither, so what was asked for is all there is; newer engines say, also for saved accounts
            string protocol = Str(body, "protocol"), name = Str(body, "name");
            Accounts.Add(new Account { Id = id, Protocol = protocol.Length > 0 ? protocol : pending.Protocol, Name = name.Length > 0 ? name : pending.Name });
        }

        private void AccountState(JsonElement body)
        {
            var a = Accounts.FirstOrDefault(x => x.Id == Str(body, "account"));
            if (a == null) return;
            a.State = body.TryGetProperty("state", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetInt32() : a.State;
            a.Error = a.State == 2 ? "" : Str(body, "error");
            if (a.State == 0 || a.Connected) a.LinkQr = null;
            if (!a.Connected) return;
            a.NeedsPassword = false;
            _send("contacts", new (string, object)[] { ("account", a.Id) });
        }

        private void PasswordNeeded(JsonElement body)
        {
            var a = Accounts.FirstOrDefault(x => x.Id == Str(body, "account"));
            if (a == null) return;
            a.NeedsPassword = true;
            a.PasswordRejected = Str(body, "error").Length > 0;
        }

        private void LinkCodeSeen(JsonElement body)
        {
            // The event names no account (libpurple hands the engine only the code), and only WhatsApp shows one
            var a = Accounts.LastOrDefault(x => x.Protocol == WhatsApp && !x.Connected);
            if (a == null) return;
            a.LinkQr = Str(body, "text");
            a.LinkCode = Str(body, "alt");
        }

        private void Contacts(JsonElement body)
        {
            // The event carries no account: it answers the request sent when an account connected, so it belongs to
            // the last connected account that has no contacts yet (a limit of INTERFACE.md; checked with one account).
            var a = Accounts.LastOrDefault(x => x.Connected && x.Contacts.Count == 0) ?? Accounts.LastOrDefault(x => x.Connected);
            if (a == null) return;
            a.Contacts = Items(body).Select(i => (Str(i, "id"), Str(i, "name"))).ToList();
        }

        private void ConversationSeen(JsonElement body)
        {
            string id = Str(body, "conversation");
            if (id.Length == 0) return;
            var known = Conversations.FirstOrDefault(c => c.Id == id);
            if (known != null)
            {
                // open_dm for a contact that already has a chat answers with the same "conversation" event
                if (_pendingOpens.Count > 0) { _pendingOpens.Dequeue(); Select(known); }
                return;
            }
            // The event names no account either: the one Roda opened the chat for, else the only account, else the first connected.
            bool opened = _pendingOpens.Count > 0;
            string account = opened ? _pendingOpens.Dequeue()
                : Accounts.Count == 1 ? Accounts[0].Id
                : Accounts.FirstOrDefault(x => x.Connected)?.Id ?? "";
            string title = Str(body, "title");
            var added = new Conversation
            {
                Id = id, AccountId = account, Title = title.Length > 0 ? title : id, Group = Str(body, "kind") == "group"
            };
            Conversations.Add(added);
            if (opened) Select(added);   // the chat the user just asked for opens by itself
        }

        private void MessageSeen(JsonElement body)
        {
            string id = Str(body, "conversation");
            var c = Conversations.FirstOrDefault(x => x.Id == id);
            if (c == null) return;
            string text = Str(body, "text");
            bool own = body.TryGetProperty("own", out var o) && o.ValueKind == JsonValueKind.True;
            if (own && ConsumeUnconfirmed(id, text)) return;   // the line Roda already showed when the user sent it
            c.Lines.Add(new Line { From = own ? "You" : Str(body, "from"), Own = own, Text = text, Time = _now() });
            if (!own && c != Selected) c.Unread++;
        }

        private bool ConsumeUnconfirmed(string conversation, string text)
        {
            var kept = new Queue<(string, string)>();
            bool found = false;
            foreach (var u in _unconfirmedOwn)
            {
                if (!found && u.Item1 == conversation && u.Item2 == text) found = true;
                else kept.Enqueue(u);
            }
            _unconfirmedOwn.Clear();
            foreach (var u in kept) _unconfirmedOwn.Enqueue(u);
            return found;
        }

        private void MarkLastOwnFailed(string conversation)
        {
            var c = Conversations.FirstOrDefault(x => x.Id == conversation);
            var line = c?.Lines.LastOrDefault(l => l.Own && !l.Failed);
            if (line != null) line.Failed = true;
        }

        private void RequestHistory(Conversation c)
        {
            if (c.HistoryRequested) return;
            var account = Accounts.FirstOrDefault(a => a.Id == c.AccountId);
            if (account == null || account.Protocol.Length == 0) return;
            c.HistoryRequested = true;
            _send("history_months", new (string, object)[] { ("protocol", account.Protocol), ("conversation", c.Id) });
        }

        private void HistoryMonths(JsonElement body)
        {
            var c = Conversations.FirstOrDefault(x => x.Id == Str(body, "conversation"));
            if (c == null || !body.TryGetProperty("months", out var months) || months.ValueKind != JsonValueKind.Array) return;
            string latest = months.EnumerateArray().Select(m => m.GetString() ?? "").OrderBy(m => m, StringComparer.Ordinal).LastOrDefault();
            if (string.IsNullOrEmpty(latest)) return;
            _send("history_read", new (string, object)[] { ("protocol", Str(body, "protocol")), ("conversation", c.Id), ("month", latest) });
        }

        /// <summary>The latest month of an open history goes in front of this session's lines; rows at or after the first
        /// line shown this session are left out, because the engine may already have flushed them to the archive.</summary>
        private void HistoryRead(JsonElement body)
        {
            var c = Conversations.FirstOrDefault(x => x.Id == Str(body, "conversation"));
            if (c == null) return;
            DateTime? firstLive = c.Lines.Count > 0 ? c.Lines.Min(l => l.Time) : (DateTime?)null;
            var old = new List<Line>();
            foreach (var row in ParseCsv(Str(body, "csv")))
            {
                if (row.Count < 4 || row[0] == "time") continue;
                if (!DateTime.TryParse(row[0], CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var utc)) continue;
                var local = utc.ToLocalTime();
                if (firstLive != null && local >= firstLive) continue;
                bool own = row[2] == "1";
                old.Add(new Line { From = own ? "You" : row[1], Own = own, Text = row[3], Time = local });
            }
            c.Lines.InsertRange(0, old);
        }

        /// <summary>Comma separated, every field may be quoted, a doubled quote is a quote, a quoted field may hold line breaks.</summary>
        public static List<List<string>> ParseCsv(string csv)
        {
            var rows = new List<List<string>>();
            if (string.IsNullOrEmpty(csv)) return rows;
            var row = new List<string>();
            var field = new StringBuilder();
            bool quoted = false, any = false;
            for (int i = 0; i < csv.Length; i++)
            {
                char ch = csv[i];
                if (quoted)
                {
                    if (ch == '"' && i + 1 < csv.Length && csv[i + 1] == '"') { field.Append('"'); i++; }
                    else if (ch == '"') quoted = false;
                    else field.Append(ch);
                }
                else if (ch == '"') { quoted = true; any = true; }
                else if (ch == ',') { row.Add(field.ToString()); field.Clear(); any = true; }
                else if (ch == '\n' || ch == '\r')
                {
                    if (ch == '\r' && i + 1 < csv.Length && csv[i + 1] == '\n') i++;
                    if (any || field.Length > 0) { row.Add(field.ToString()); rows.Add(row); }
                    row = new List<string>(); field.Clear(); any = false;
                }
                else { field.Append(ch); any = true; }
            }
            if (any || field.Length > 0) { row.Add(field.ToString()); rows.Add(row); }
            return rows;
        }

        private static IEnumerable<JsonElement> Items(JsonElement body)
            => body.TryGetProperty("items", out var items) && items.ValueKind == JsonValueKind.Array ? items.EnumerateArray() : Enumerable.Empty<JsonElement>();

        private static string Str(JsonElement e, string name)
            => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    }
}
