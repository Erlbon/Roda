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
        public const string Discord = "prpl-garrio-discord";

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
            /// <summary>The engine's message id; null for a line Roda showed itself, until the engine reports it, and in
            /// history written by engine 0.1.0.</summary>
            public string Id;
            public string From;
            public bool Own;
            public string Text;
            public DateTime Time;
            public bool Failed;
            public List<Attachment> Attachments = new List<Attachment>();
        }

        /// <summary>A file that came with a message: only what the engine says about it, nothing is fetched.</summary>
        public sealed class Attachment
        {
            /// <summary>With <see cref="Stored"/>, the engine keeps the file and gives a copy on request.</summary>
            public string Id;
            public bool Stored;
            public string Name;
            public long Size;
            /// <summary>file: and http(s): addresses as the engine gives them; see <see cref="LocalFile"/> and <see cref="WebLink"/>.</summary>
            public string Local;
            public string Remote;
        }

        /// <summary>One thing that can be set when an account of a service is added (the "protocols" reply).</summary>
        public sealed class Setting
        {
            public string Key;
            public string Label;
            /// <summary>"string", "bool", "int" or "choice".</summary>
            public string Type;
            public object Default;
            public bool Advanced;
            public List<(string Id, string Label)> Choices = new List<(string, string)>();
        }

        /// <summary>A login question other than the password (a code, say): the engine's "prompt".</summary>
        public sealed class Prompt
        {
            public string Id;
            public string Title;
            public string Subtitle;
            public List<Field> Fields = new List<Field>();
        }

        public sealed class Field
        {
            public string Key;
            public string Label;
            /// <summary>"string", "password", "multiline", "bool", "int", "choice" or "label" (text only).</summary>
            public string Kind;
            public bool Required;
            public object Value;
            public List<(string Id, string Label)> Choices = new List<(string, string)>();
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
        private readonly Queue<(Conversation Conversation, Line Line)> _unconfirmedOwn = new Queue<(Conversation, Line)>();
        private readonly Dictionary<string, List<Setting>> _settings = new Dictionary<string, List<Setting>>();
        private readonly Dictionary<string, Conversation> _lastInTab = new Dictionary<string, Conversation>();
        private string _tab;

        public SomeRoomModel(Func<string, (string Key, object Value)[], bool> send, Func<DateTime> now = null)
        {
            _send = send;
            _now = now ?? (() => DateTime.Now);
        }

        public List<Account> Accounts { get; } = new List<Account>();
        public List<Conversation> Conversations { get; } = new List<Conversation>();
        public List<(string Id, string Name)> Protocols { get; } = new List<(string, string)>();
        public List<Prompt> Prompts { get; } = new List<Prompt>();
        public Conversation Selected { get; private set; }
        public GarrioState State { get; private set; } = GarrioState.Stopped;
        public GarrioHistoryState History { get; private set; } = GarrioHistoryState.Unknown;
        public string EngineReason { get; private set; } = "Garrio is off";

        /// <summary>Raised after anything changed; the window redraws.</summary>
        public event Action Changed;

        /// <summary>The engine has made the copy <see cref="OpenAttachment"/> asked for, at this path.</summary>
        public event Action<string> FileReady;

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

        /// <summary>One tab for each service that has an account, so that work and private chats never share a list.</summary>
        public List<string> Tabs => Accounts.Select(a => a.Protocol).Distinct().ToList();

        /// <summary>The service whose accounts and chats are shown; null with no account.</summary>
        public string Tab => Tabs.Contains(_tab) ? _tab : Tabs.FirstOrDefault();

        public int UnreadIn(string protocol) => Conversations.Where(c => ProtocolOf(c) == protocol).Sum(c => c.Unread);

        public bool AttentionIn(string protocol) => Accounts.Any(a => a.Protocol == protocol && a.NeedsAttention);

        /// <summary>Shows a service's tab, with the chat that was last open in it, if any.</summary>
        public void ShowTab(string protocol)
        {
            _tab = protocol;
            Select(_lastInTab.TryGetValue(protocol, out var last) && Conversations.Contains(last) ? last : null);
        }

        private string ProtocolOf(Conversation c) => Accounts.FirstOrDefault(a => a.Id == c.AccountId)?.Protocol;

        /// <summary>What the Add form asks for beside name and password. The password field turns "require-password" on by
        /// itself, and a WhatsApp account's number is its name, so neither is asked twice.</summary>
        public List<Setting> SettingsFor(string protocol) =>
            _settings.TryGetValue(protocol ?? "", out var all)
                ? all.Where(s => s.Key != "require-password" && s.Key != "e164_phone_number").ToList()
                : new List<Setting>();

        /// <summary>The path of an attachment that is a file on this PC's drives, else null. A share (\\server\...) is
        /// refused: just looking for the file would sign in to whatever server a sender names.</summary>
        public static string LocalFile(string uri) =>
            Uri.TryCreate(uri, UriKind.Absolute, out var u) && u.IsFile && !u.IsUnc ? u.LocalPath : null;

        /// <summary>The address of an attachment that may be opened in the browser, else null.</summary>
        public static string WebLink(string uri) =>
            Uri.TryCreate(uri, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps)
                ? u.AbsoluteUri : null;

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
        public bool AddAccount(string protocol, string name, string password = "", IReadOnlyDictionary<string, object> settings = null)
        {
            // A WhatsApp account is its phone number, and the plugin reads the setting without checking that it is there
            if (protocol == WhatsApp) name = new string(name.Where(char.IsAsciiDigit).ToArray());
            if (name.Length == 0) return false;
            var fields = new List<(string, object)> { ("protocol", protocol), ("name", name) };
            var chosen = new Dictionary<string, object>(settings ?? new Dictionary<string, object>());
            if (protocol == WhatsApp) chosen["e164_phone_number"] = name;
            if (chosen.Count > 0) fields.Add(("settings", chosen));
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

        /// <summary>A new code is a new sign-in: the WhatsApp plugin never shows a fresh one by itself.</summary>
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
                if (ProtocolOf(conversation) is string protocol)
                {
                    _tab = protocol;
                    _lastInTab[protocol] = conversation;
                }
                conversation.Unread = 0;
                if (HistoryOpen) RequestHistory(conversation);
            }
            Changed?.Invoke();
        }

        /// <summary>Called when the window closes: from then on a message counts as unread (3246A).</summary>
        public void Deselect() => Select(null);

        /// <summary>Asks for a readable copy of a file the engine keeps.</summary>
        public void OpenAttachment(Conversation c, Attachment a) =>
            _send("open_attachment", new (string, object)[] { ("protocol", ProtocolOf(c)), ("conversation", c.Id), ("attachment", a.Id) });

        /// <summary>Sends text in the selected conversation. The line shows at once; "sent" with ok:false marks it failed.</summary>
        public bool SendText(string text)
        {
            var c = Selected;
            if (c == null || string.IsNullOrWhiteSpace(text)) return false;
            var line = new Line { From = "You", Own = true, Text = text, Time = _now() };
            c.Lines.Add(line);
            bool ok = _send("send", new (string, object)[] { ("account", c.AccountId), ("conversation", c.Id), ("text", text) });
            if (ok) _unconfirmedOwn.Enqueue((c, line));
            else line.Failed = true;
            Changed?.Invoke();
            return ok;
        }

        /// <summary>Answers a login question. The engine asks again if something needed is missing.</summary>
        public bool AnswerPrompt(string promptId, IReadOnlyDictionary<string, object> values) =>
            ClosePrompt(promptId, ("values", values));

        public bool CancelPrompt(string promptId) => ClosePrompt(promptId, ("cancel", true));

        private bool ClosePrompt(string promptId, (string, object) answer)
        {
            if (!_send("prompt_answer", new (string, object)[] { ("prompt", promptId), answer })) return false;
            Prompts.RemoveAll(p => p.Id == promptId);
            Changed?.Invoke();
            return true;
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
                    _lastInTab.Clear();
                    Prompts.Clear();
                    _send("protocols", Array.Empty<(string, object)>());
                    break;
                case "protocols":
                    Protocols.Clear();
                    foreach (var item in Items(body))
                    {
                        Protocols.Add((Str(item, "id"), Str(item, "name")));
                        _settings[Str(item, "id")] = Elements(item, "settings").Select(ReadSetting).ToList();
                    }
                    break;
                case "prompt":
                    PromptSeen(body);
                    break;
                case "prompt_closed":
                    Prompts.RemoveAll(p => p.Id == Str(body, "prompt"));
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
                case "conversation_removed":
                    ConversationRemoved(body);
                    break;
                case "message":
                    MessageSeen(body);
                    break;
                case "attachment":
                    if (Str(body, "path") is { Length: > 0 } path) FileReady?.Invoke(path);
                    return;
                case "sent":
                    if (body.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.False) MarkLastOwnFailed(Find(body));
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
            // The event names no account (libpurple hands the engine only the code), so the code itself says whose it is
            string protocol = Str(body, "text").StartsWith("https://discord.com/ra/", StringComparison.Ordinal) ? Discord : WhatsApp;
            var a = Accounts.LastOrDefault(x => x.Protocol == protocol && !x.Connected);
            if (a == null) return;
            a.LinkQr = Str(body, "text");
            a.LinkCode = Str(body, "alt");
        }

        private void Contacts(JsonElement body)
        {
            // Engine 0.1.0 names no account: the answer belongs to the last connected account that has no contacts yet
            string id = Str(body, "account");
            var a = id.Length > 0 ? Accounts.FirstOrDefault(x => x.Id == id)
                : Accounts.LastOrDefault(x => x.Connected && x.Contacts.Count == 0) ?? Accounts.LastOrDefault(x => x.Connected);
            if (a == null) return;
            a.Contacts = Items(body).Select(i => (Str(i, "id"), Str(i, "name"))).ToList();
        }

        private void PromptSeen(JsonElement body)
        {
            var prompt = new Prompt
            {
                Id = Str(body, "prompt"), Title = Str(body, "title"), Subtitle = Str(body, "subtitle"),
                Fields = Elements(body, "fields").Select(f => new Field
                {
                    Key = Str(f, "key"), Label = Str(f, "label"), Kind = Str(f, "kind"), Required = True(f, "required"),
                    Value = Value(f, "value"), Choices = Choices(f)
                }).ToList()
            };
            Prompts.RemoveAll(p => p.Id == prompt.Id);
            Prompts.Add(prompt);
        }

        private static Setting ReadSetting(JsonElement s) => new Setting
        {
            Key = Str(s, "key"), Label = Str(s, "label"), Type = Str(s, "type"), Advanced = True(s, "advanced"),
            Default = Value(s, "default"), Choices = Choices(s)
        };

        /// <summary>The conversation an event is about. Engine 0.1.0 names no account, so there the id has to do.</summary>
        private Conversation Find(JsonElement body)
        {
            string id = Str(body, "conversation"), account = Str(body, "account");
            return Conversations.FirstOrDefault(c => c.Id == id && (account.Length == 0 || c.AccountId == account));
        }

        private void ConversationSeen(JsonElement body)
        {
            string id = Str(body, "conversation");
            if (id.Length == 0) return;
            string account = Str(body, "account");
            bool opened = _pendingOpens.Count > 0 && (account.Length == 0 || _pendingOpens.Peek() == account);
            var known = Find(body);
            if (known != null)
            {
                // A name learnt later comes as the same event again
                if (Str(body, "title") is { Length: > 0 } renamed) known.Title = renamed;
                // open_dm for a contact that already has a chat answers with the same "conversation" event
                if (opened) { _pendingOpens.Dequeue(); Select(known); }
                return;
            }
            // With no account named (engine 0.1.0): the one Roda opened the chat for, else the only one, else the first connected
            string asked = opened ? _pendingOpens.Dequeue() : null;
            if (account.Length == 0)
                account = asked ?? (Accounts.Count == 1 ? Accounts[0].Id : Accounts.FirstOrDefault(x => x.Connected)?.Id ?? "");
            string title = Str(body, "title");
            var added = new Conversation
            {
                Id = id, AccountId = account, Title = title.Length > 0 ? title : id, Group = Str(body, "kind") == "group"
            };
            Conversations.Add(added);
            if (opened) Select(added);   // the chat the user just asked for opens by itself
        }

        /// <summary>The engine found that two chats are one (WhatsApp knows a person by two ids): what was on screen
        /// moves over to the one that stays.</summary>
        private void ConversationRemoved(JsonElement body)
        {
            var old = Find(body);
            if (old == null) return;
            Conversations.Remove(old);
            var kept = Conversations.FirstOrDefault(c => c.Id == Str(body, "replaced_by") && c.AccountId == old.AccountId);
            if (kept != null)
            {
                kept.Lines = kept.Lines.Concat(old.Lines).OrderBy(l => l.Time).ToList();
                kept.Unread += old.Unread;
            }
            if (Selected == old) Select(kept);
        }

        private void MessageSeen(JsonElement body)
        {
            var c = Find(body);
            if (c == null) return;
            string text = Str(body, "text"), id = Str(body, "id");
            bool own = True(body, "own");
            if (own && ConsumeUnconfirmed(c, text) is Line shown)   // the line Roda already showed when the user sent it
            {
                if (id.Length > 0) shown.Id = id;
                return;
            }
            var line = new Line
            {
                // Engine 0.1.0 sends no name, only the id
                Id = id.Length > 0 ? id : null, From = own ? "You" : Str(body, "from_name") is { Length: > 0 } who ? who : Str(body, "from"), Own = own, Text = text,
                Time = LocalTime(Str(body, "time")) ?? _now(), Attachments = Elements(body, "attachments").Select(ReadAttachment).ToList()
            };
            // By its own time: messages replayed after a connect are older than what is already on screen
            int at = c.Lines.Count;
            while (at > 0 && c.Lines[at - 1].Time > line.Time) at--;
            c.Lines.Insert(at, line);
            if (!own && c != Selected) c.Unread++;
        }

        private Line ConsumeUnconfirmed(Conversation conversation, string text)
        {
            var kept = new Queue<(Conversation, Line)>();
            Line found = null;
            foreach (var u in _unconfirmedOwn)
            {
                if (found == null && u.Conversation == conversation && u.Line.Text == text) found = u.Line;
                else kept.Enqueue(u);
            }
            _unconfirmedOwn.Clear();
            foreach (var u in kept) _unconfirmedOwn.Enqueue(u);
            return found;
        }

        private static void MarkLastOwnFailed(Conversation c)
        {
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

        private Conversation FindByHistory(JsonElement body) =>
            Conversations.FirstOrDefault(c => c.Id == Str(body, "conversation") && ProtocolOf(c) == Str(body, "protocol"));

        private void HistoryMonths(JsonElement body)
        {
            var c = FindByHistory(body);
            if (c == null) return;
            string latest = Elements(body, "months").Select(m => m.GetString() ?? "").OrderBy(m => m, StringComparer.Ordinal).LastOrDefault();
            if (string.IsNullOrEmpty(latest)) return;
            _send("history_read", new (string, object)[] { ("protocol", Str(body, "protocol")), ("conversation", c.Id), ("month", latest) });
        }

        /// <summary>The latest month of an open history joins this session's lines. A row already on screen is known by its
        /// message id; a row without one (engine 0.1.0) is left out when it is not older than the first line of this
        /// session, because the engine may already have flushed those to the archive.</summary>
        private void HistoryRead(JsonElement body)
        {
            var c = FindByHistory(body);
            if (c == null) return;
            DateTime? firstLive = c.Lines.Count > 0 ? c.Lines.Min(l => l.Time) : (DateTime?)null;
            var live = new HashSet<string>(c.Lines.Where(l => l.Id != null).Select(l => l.Id));
            var old = new List<Line>();
            foreach (var row in ParseCsv(Str(body, "csv")))
            {
                if (row.Count < 4 || row[0] == "time" || LocalTime(row[0]) is not DateTime local) continue;
                string id = row.Count > 4 && row[4].Length > 0 ? row[4] : null;
                if (id != null ? live.Contains(id) : firstLive != null && local >= firstLive) continue;
                bool own = row[2] == "1";
                old.Add(new Line
                {
                    Id = id, From = own ? "You" : row[1], Own = own, Text = row[3], Time = local,
                    Attachments = row.Count > 5 ? ReadAttachments(row[5]) : new List<Attachment>()
                });
            }
            c.Lines = old.Concat(c.Lines).OrderBy(l => l.Time).ToList();
        }

        private static DateTime? LocalTime(string utc) =>
            DateTime.TryParse(utc, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t)
                ? t.ToLocalTime() : null;

        private static List<Attachment> ReadAttachments(string json)
        {
            if (json.Length == 0) return new List<Attachment>();
            try
            {
                using var document = JsonDocument.Parse(json);
                return document.RootElement.ValueKind == JsonValueKind.Array
                    ? document.RootElement.EnumerateArray().Select(ReadAttachment).ToList()
                    : new List<Attachment>();
            }
            catch (JsonException)
            {
                return new List<Attachment>();   // a damaged row keeps its text
            }
        }

        private static Attachment ReadAttachment(JsonElement a) => new Attachment
        {
            Id = Str(a, "id"), Stored = True(a, "stored"), Name = Str(a, "name"), Local = Str(a, "local"), Remote = Str(a, "remote"),
            Size = a.TryGetProperty("size", out var size) && size.TryGetInt64(out var bytes) ? bytes : 0
        };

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

        private static IEnumerable<JsonElement> Items(JsonElement body) => Elements(body, "items");

        private static IEnumerable<JsonElement> Elements(JsonElement body, string name)
            => body.TryGetProperty(name, out var a) && a.ValueKind == JsonValueKind.Array ? a.EnumerateArray() : Enumerable.Empty<JsonElement>();

        private static List<(string, string)> Choices(JsonElement e) => Elements(e, "choices").Select(c => (Str(c, "id"), Str(c, "label"))).ToList();

        private static bool True(JsonElement e, string name) => e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.True;

        private static object Value(JsonElement e, string name)
        {
            if (!e.TryGetProperty(name, out var v)) return null;
            return v.ValueKind switch
            {
                JsonValueKind.String => v.GetString(),
                JsonValueKind.Number => v.TryGetInt32(out var i) ? i : (object)null,
                JsonValueKind.True => true,
                JsonValueKind.False => false,
                _ => null
            };
        }

        private static string Str(JsonElement e, string name)
            => e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() ?? "" : "";
    }
}
