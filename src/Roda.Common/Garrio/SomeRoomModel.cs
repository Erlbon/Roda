// Roda addition (new file, 16 Dec 2026, cards 3240A-3247B). Licensed under the Apache License 2.0.
// The rules of the first SoMe room, with no window code: what the engine's events do to the account list and the
// conversation list, what the banner and the history strip say, unread counts, and the history of a conversation.
// The window (src/Roda/SomeWindow.cs) only draws this. Threading: not thread-safe; the caller hands it one event at a time.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Roda.Common.Localization;

namespace Roda.Common.Garrio
{
    public sealed class SomeRoomModel
    {
        public const string WhatsApp = "prpl-hehoe-whatsmeow";
        public const string Discord = "prpl-garrio-discord";
        public const string Messenger = "prpl-garrio-messenger";
        public const string Instagram = "prpl-garrio-instagram";
        public const string Slack = "prpl-garrio-slack";
        public const string Teams = "prpl-garrio-teams";

        /// <summary>How far a message of one's own has got (3942A), in the order it gets there.</summary>
        public enum Receipt { None, Delivered, Read, Played }

        /// <summary>What a file goes as on WhatsApp, said before it is sent (3940B).</summary>
        public enum FileKind { Photo, Sticker, Voice, Audio, Video, Document }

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
            /// <summary>The account's own id, once it has connected.</summary>
            public string SelfId = "";
            /// <summary>This PC was taken off the phone's Linked devices, here or on the phone (3949A).</summary>
            public bool SignedOut;
            /// <summary>WhatsApp: the groups the account is in (3947C).</summary>
            public List<(string Id, string Name, int Members)> Groups = new List<(string, string, int)>();

            public bool Connected => State == 2;

            /// <summary>3244A: a dropped account says why in the engine's own words; an account that waits for its password or its phone does too.</summary>
            public bool NeedsAttention => NeedsPassword || LinkQr != null || (State == 0 && Error.Length > 0);

            /// <summary>The name others see, as the service knows it; "" while not connected.</summary>
            public string SelfName = "";
            /// <summary>Your own label for the account, on this PC.</summary>
            public string Mine;

            /// <summary>Your label, else the account's name; a WhatsApp account is named by its number, written in full
            /// once the service has said it (what was typed may lack the country code).</summary>
            public string Title => Mine ?? (string.IsNullOrEmpty(Name) ? Id
                : Protocol != WhatsApp || !Name.All(char.IsDigit) ? Name
                : SelfId.EndsWith("@s.whatsapp.net", StringComparison.Ordinal) ? Number(SelfId.Split('@', ':')[0] + "@s.whatsapp.net")
                : Name.Length > 8 ? Number(Name + "@s.whatsapp.net") : Name);
        }

        public sealed class Area
        {
            public string Id { get; set; }
            public string Name { get; set; }
            public string Icon { get; set; }
            public List<string> Accounts { get; set; } = new List<string>();
            /// <summary>Turned off by hand: its accounts are signed off until it is turned on.</summary>
            public bool Off { get; set; }
            /// <summary>Active only from <see cref="From"/> to <see cref="To"/>, in minutes of the day, on <see cref="Days"/>.</summary>
            public bool Timed { get; set; }
            public int From { get; set; } = 8 * 60;
            public int To { get; set; } = 16 * 60;
            public List<DayOfWeek> Days { get; set; } = new List<DayOfWeek>
                { DayOfWeek.Monday, DayOfWeek.Tuesday, DayOfWeek.Wednesday, DayOfWeek.Thursday, DayOfWeek.Friday };
            public DateTime? AwakeUntil { get; set; }

            public bool Active(DateTime now)
            {
                return !Off && (!Timed || now < AwakeUntil || InHours(now));
            }

            /// <summary>Active past its hours, with "One more hour".</summary>
            public bool Extended(DateTime now) => !Off && Timed && now < AwakeUntil && !InHours(now);

            /// <summary>When its hours begin next; null with no day chosen.</summary>
            public DateTime? Wakes(DateTime now) => Enumerable.Range(0, 8).Select(i => now.Date.AddDays(i).AddMinutes(From))
                .Where(at => at > now && Days.Contains(at.DayOfWeek)).Cast<DateTime?>().FirstOrDefault();

            private bool InHours(DateTime now)
            {
                int minute = now.Hour * 60 + now.Minute;
                if (From < To) return Days.Contains(now.DayOfWeek) && minute >= From && minute < To;
                // Past midnight belongs to the day it began
                return Days.Contains(now.DayOfWeek) && minute >= From || Days.Contains(now.AddDays(-1).DayOfWeek) && minute < To;
            }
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
            /// <summary>Why it was not sent, in the engine's words; "" when it gave none.</summary>
            public string Reason = "";
            /// <summary>Failed after some of its files went: the line holds what did not.</summary>
            public bool PartlySent;
            public List<Attachment> Attachments = new List<Attachment>();
            /// <summary>The emoji people put on it, as the service counts them.</summary>
            public List<Reaction> Reactions = new List<Reaction>();
            /// <summary>The protocol's id of who wrote it.</summary>
            public string SenderId = "";
            /// <summary>The message this one answers (3941A), else null.</summary>
            public Quote ReplyTo;
            public Receipt Receipt;
            /// <summary>Who has read it, for "Read by 2" in a group.</summary>
            public HashSet<string> ReadBy = new HashSet<string>();
            /// <summary>Files on their way: the line stands until the engine says how it went.</summary>
            public bool Sending;
            /// <summary>Your own, taken back for everyone (3973).</summary>
            public bool Deleted;
            public bool Edited;
            /// <summary>What an edit starts with, when <see cref="Text"/> has a link's preview after the words; else null.</summary>
            public string Words;
            /// <summary>WhatsApp, Messenger, Instagram: the message this line edits or reacts to; else null. With that message
            /// here the line goes into it (<see cref="Fold"/>), else its words stand as they came.</summary>
            public string About;
            /// <summary>With <see cref="About"/>: the emoji put on it, "" for one taken back, null for an edit.</summary>
            public string Emoji;
            /// <summary>Who reacted with what, where the service tells of each and not of the count; "" is you.</summary>
            public readonly List<(string Id, string Name, string Emoji)> ReactedBy = new List<(string, string, string)>();
        }

        /// <summary>Who: their names, where the service says who it was.</summary>
        public readonly record struct Reaction(string Emoji, int Count, bool Own, string Who = "");

        public sealed class Quote
        {
            public string Id;
            public string From;
            public string Text;
        }

        public sealed class Member
        {
            public string Id;
            public string Name;
            public bool Admin;
            public bool You;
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
            /// <summary>The copy the engine gave of a stored file, and whether it was already asked for to show it.</summary>
            public string Copy;
            public bool Asked;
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
            /// <summary>The name you gave on this PC, if any; else the service's.</summary>
            public string Title { get => Mine ?? Given; set => Given = value; }
            public string Mine, Given;
            public bool Group;
            /// <summary>Where the service keeps the chat, when that is not the ordinary inbox (Messenger).</summary>
            public string Folder;
            public int Unread;
            public List<Line> Lines = new List<Line>();
            public readonly HashSet<string> TakenBack = new HashSet<string>();
            /// <summary>The edits and reactions that stand in their messages: history does not bring them again.</summary>
            public readonly HashSet<string> Folded = new HashSet<string>();
            public bool HistoryRequested;
            /// <summary>The months of saved history asked for so far, and the next older one; null while the engine has not
            /// said, or when there is none.</summary>
            public readonly HashSet<string> MonthsAsked = new HashSet<string>();
            public string OlderMonth;
            /// <summary>The engine has not yet said which months there are.</summary>
            public bool MonthsDue;
            /// <summary>Messages from before those on this PC: asked of the phone, all had, or why that failed.</summary>
            public bool AskingPhone, PhoneHasNoMore;
            public string PhoneError = "";
            /// <summary>3945A: only while the chat is watched; LastSeen only when WhatsApp gives it.</summary>
            public bool Online;
            public DateTime? LastSeen;
            public Dictionary<string, (string Name, bool Recording)> Typing = new Dictionary<string, (string, bool)>();
            /// <summary>A group's members, once the engine has said; else null.</summary>
            public List<Member> Members;
        }

        /// <summary>The call that is on (3976A), as the engine last told it. State is ringing, connecting, active or ended.</summary>
        public sealed class Call
        {
            public string Id, AccountId, Conversation, Name, State, Key;
            /// <summary>Why it ended: "declined", "timeout", "busy" or another word of the service's.</summary>
            public string Reason = "";
            public bool Incoming, Video;
            public int Port;
            public bool TheirCamera, TheyAskVideo, MyCamera, IAskVideo;
            /// <summary>Quarter turns clockwise that make their picture stand upright.</summary>
            public int TheirTurn;
        }

        public Call OnCall { get; private set; }

        /// <summary>A call rings, goes on or has ended; an ended one is told once and is no longer <see cref="OnCall"/>.</summary>
        public event Action<Call> CallChanged;

        private bool _calls;   // the engine has the call commands
        private bool _reactEdit;   // the engine has "react" and "edit"
        private bool _older;       // the engine has "older"

        public bool Calls(Conversation c) => _calls && c != null && !c.Group && c.Id != "status@broadcast" && ProtocolOf(c) == WhatsApp && Live(c);

        public void StartCall(Conversation c, bool video)
        {
            if (Calls(c) && OnCall == null) _send("call", new (string, object)[] { ("account", c.AccountId), ("conversation", c.Id), ("video", video) });
        }

        public void Answer() => TellCall("call_answer");
        public void HangUp() => TellCall("call_end");
        public void MuteCall(bool on) => TellCall("call_mute", ("on", on));
        public void CallCamera(bool on) => TellCall("call_camera", ("on", on));

        private void TellCall(string command, params (string, object)[] more)
        {
            if (OnCall is { } call) _send(command, new (string, object)[] { ("account", call.AccountId), ("call_id", call.Id) }.Concat(more).ToArray());
        }

        private void CallSeen(JsonElement body)
        {
            string id = Str(body, "call_id"), account = Str(body, "account"), chat = Str(body, "conversation"), state = Str(body, "state");
            if (state == "ended")
            {
                if (OnCall?.Id == id) CallOver(Str(body, "reason"));
                return;
            }
            int Number(string name) => body.TryGetProperty(name, out var n) && n.TryGetInt32(out int value) ? value : 0;
            var call = OnCall?.Id == id ? OnCall : new Call { Id = id, AccountId = account, Conversation = chat, Incoming = True(body, "incoming") };
            call.Name = Conversations.FirstOrDefault(c => c.AccountId == account && c.Id == chat)?.Title ?? Called(Str(body, "name"), chat);
            call.State = state;
            (call.Port, call.Key, call.TheirTurn) = (Number("media_port"), Str(body, "media_key"), Number("their_turn"));
            (call.Video, call.TheirCamera, call.TheyAskVideo) = (True(body, "video"), True(body, "their_camera"), True(body, "they_ask_video"));
            (call.MyCamera, call.IAskVideo) = (True(body, "my_camera"), True(body, "i_ask_video"));
            OnCall = call;
            CallChanged?.Invoke(call);
        }

        private void CallOver(string reason)
        {
            if (OnCall is not { } call) return;
            OnCall = null;
            (call.State, call.Reason) = ("ended", reason);
            CallChanged?.Invoke(call);
        }

        /// <summary>When each chat was last written in, by "account/chat": what orders the list, also after a restart when
        /// no lines are loaded yet. The window keeps it in a file.</summary>
        public Dictionary<string, DateTime> Touched { get; } = new Dictionary<string, DateTime>();

        /// <summary>Your own names for people and groups, kept on this PC; keyed by account and id.</summary>
        public Dictionary<string, string> Names { get; } = new Dictionary<string, string>();

        private static string NameKey(string account, string id) => account + "|" + id;

        public string NameOf(string account, string id, string fallback) => Names.TryGetValue(NameKey(account, id), out var mine) ? mine : fallback;

        /// <summary>An empty name goes back to the service's.</summary>
        public void Rename(string account, string id, string name)
        {
            name = name?.Trim() ?? "";
            if (name.Length > 0) Names[NameKey(account, id)] = name;
            else Names.Remove(NameKey(account, id));
            foreach (var c in Conversations.Where(c => c.AccountId == account && c.Id == id)) c.Mine = name.Length > 0 ? name : null;
            // No id: the account itself
            if (id.Length == 0 && Accounts.FirstOrDefault(a => a.Id == account) is { } labelled) labelled.Mine = name.Length > 0 ? name : null;
            Revision++;
            Changed?.Invoke();
        }

        // A chat first seen by its number takes a name as soon as one is known
        private static void Learn(Conversation c, string name)
        {
            if (!c.Group && c.Given == Called("", c.Id) && name != null && Called(name, c.Id) is var known && known != c.Given) c.Given = known;
        }

        /// <summary>Goes up when <see cref="Touched"/> changes, for the one that keeps it.</summary>
        public int Touches { get; private set; }

        public DateTime LastActivity(Conversation c)
        {
            Touched.TryGetValue(c.AccountId + "/" + c.Id, out var kept);
            return c.Lines.Count > 0 && c.Lines[c.Lines.Count - 1].Time > kept ? c.Lines[c.Lines.Count - 1].Time : kept;
        }

        private void Touch(Conversation c, DateTime time)
        {
            if (Touched.TryGetValue(c.AccountId + "/" + c.Id, out var kept) && time <= kept) return;
            Touched[c.AccountId + "/" + c.Id] = time;
            Touches++;
        }

        /// <summary>The number behind a WhatsApp person's id, as they write it; "" for a group or another service.</summary>
        public static string Number(string id)
        {
            if (id == null || !id.EndsWith("@s.whatsapp.net", StringComparison.Ordinal)) return "";
            string digits = id.Substring(0, id.IndexOf('@'));
            // Norway's eight digits are written 400 00 123
            return digits.Length == 10 && digits.StartsWith("47", StringComparison.Ordinal)
                ? $"+47 {digits.Substring(2, 3)} {digits.Substring(5, 2)} {digits.Substring(7)}" : "+" + digits;
        }

        /// <summary>What a person or chat is called on screen, never a raw id: without a name, the WhatsApp number, else
        /// plain words. Messenger's, Instagram's and Discord's ids are bare numbers; other services' ids are names already.</summary>
        public static string Called(string name, string id, bool group = false)
        {
            bool Jid(string s) => s.EndsWith("@s.whatsapp.net", StringComparison.Ordinal) || s.EndsWith("@lid", StringComparison.Ordinal)
                || s.EndsWith("@g.us", StringComparison.Ordinal);
            string plain = AutoTranslate.Text(group ? "Unnamed group" : "Unknown person");
            if (!Jid(id))
            {
                // The engine falls back to the id when it knows no name
                if (name.Length > 0 && name != id) return name;
                return id.Length > 0 && id.All(char.IsAsciiDigit) ? plain : id;
            }
            // The engine falls back to the digits of an id when it knows no name
            if (name.Length > 0 && !Jid(name) && !name.TrimStart('+').All(char.IsDigit)) return name;
            return Number(id) is { Length: > 0 } number ? number : plain;
        }

        private static bool Matches(string query, string name, string id) =>
            (name ?? "").Contains(query, StringComparison.OrdinalIgnoreCase)
            || query.Any(char.IsDigit) && Number(id).Replace("+", "").Replace(" ", "").Contains(query.Replace(" ", "").TrimStart('+'), StringComparison.Ordinal);

        /// <summary>3960C: an account's chats, the latest written in first; with a query, those that match it.</summary>
        /// <summary>Pinned above the other chats; keyed as <see cref="Names"/> are.</summary>
        public HashSet<string> Favourites { get; } = new HashSet<string>();

        public bool IsFavourite(string account, string id) => Favourites.Contains(NameKey(account, id));

        public void SetFavourite(string account, string id, bool on)
        {
            if (on) Favourites.Add(NameKey(account, id));
            else Favourites.Remove(NameKey(account, id));
            Revision++;
            Changed?.Invoke();
        }

        /// <summary>The server rooms you ticked (true) or left out (false), keyed as <see cref="Names"/> are by the
        /// contact's id. One you never chose about is listed once it has been opened.</summary>
        public Dictionary<string, bool> Rooms { get; } = new Dictionary<string, bool>();

        // The engine calls a chat it opened for a contact by the contact's id with this before it
        private const string OpenedFor = "garrio-dm-";

        private static string ContactOf(string chat) => chat.StartsWith(OpenedFor, StringComparison.Ordinal) ? chat.Substring(OpenedFor.Length) : chat;

        public bool HasChat(string account, string contact) => Conversations.Any(c => c.AccountId == account && ContactOf(c.Id) == contact);

        /// <summary>A room you left out: neither listed nor counted as unread.</summary>
        public bool LeftOut(Conversation c) => Rooms.TryGetValue(NameKey(c.AccountId, ContactOf(c.Id)), out var on) && !on;

        /// <summary>All rooms of a server that the account can see, by the contact's id.</summary>
        public List<(string Id, string Name, bool Listed)> RoomsOf(Account a, string server) => NamesOf(a)
            .DistinctBy(p => p.Id).Where(p => ServerChannel(a, p.Name)?.Server == server)
            .Select(p => (p.Id, Name: NameOf(a.Id, p.Id, NameOf(a.Id, OpenedFor + p.Id, ServerChannel(a, p.Name).Value.Channel)),
                Listed: Rooms.TryGetValue(NameKey(a.Id, p.Id), out var on) ? on : HasChat(a.Id, p.Id) || IsFavourite(a.Id, p.Id)))
            .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        public List<string> ServersOf(Account a) => NamesOf(a).Select(p => ServerChannel(a, p.Name)?.Server).Where(server => server != null)
            .Distinct().OrderBy(n => n, StringComparer.CurrentCultureIgnoreCase).ToList();

        private IEnumerable<(string Id, string Name)> NamesOf(Account a) => a.Contacts
            .Concat(Conversations.Where(c => c.AccountId == a.Id).Select(c => (ContactOf(c.Id), c.Given)));

        /// <summary>Lists a room and follows it, or leaves it out.</summary>
        public void SetRoom(string account, string contact, bool on)
        {
            Rooms[NameKey(account, contact)] = on;
            if (on) Follow(account, contact);
            else
            {
                Favourites.Remove(NameKey(account, contact));
                Favourites.Remove(NameKey(account, OpenedFor + contact));
            }
            Revision++;
            Changed?.Invoke();
        }

        public void ListAgain(Conversation c) => SetRoom(c.AccountId, ContactOf(c.Id), true);

        // Opens the chat in the engine, so that its messages arrive, without showing it
        private void Follow(string account, string contact)
        {
            if (!HasChat(account, contact) && Accounts.Any(a => a.Id == account && a.Connected)
                && _send("open_dm", new (string, object)[] { ("account", account), ("contact", contact) }))
                _followed.Add(NameKey(account, contact));
        }

        /// <summary>Chats with nothing since this day go into their service's Older folder; a month back when not set.</summary>
        public DateTime? Since { get; private set; }

        public void SetSince(DateTime? day)
        {
            Since = day?.Date;
            Revision++;
            Changed?.Invoke();
        }

        /// <summary>Never a favourite or an unread chat, nor one whose time nothing has told.</summary>
        public bool Older(Conversation c)
        {
            var last = LastActivity(c);
            return c.Unread == 0 && !IsFavourite(c.AccountId, c.Id) && last != default && last < (Since ?? _now().Date.AddDays(-30));
        }

        public List<Conversation> ChatsOf(Account a, string query = "") => Conversations
            .Where(c => c.AccountId == a.Id && (query.Length == 0 || Matches(query, c.Title, c.Id)))
            .OrderByDescending(LastActivity).ThenBy(c => c.Title, StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>The folder a chat is listed in within its service, "" for none, and what it is called there.
        /// Ours: the folder's name is one of Roda's words, not a server's.</summary>
        public (string Folder, bool Ours, string Title) Place(Account a, Conversation c)
        {
            // Messenger's own names; "e2ee_cutover" alone is an ordinary encrypted chat
            string kept = c.Folder?.Replace("e2ee_cutover_", "") switch
            {
                "pending" => "Message requests",
                "archived" => "Archived",
                "other" => "Other",
                "spam" => "Spam",
                "montage" => "Stories",
                _ => null
            };
            if (kept != null) return (kept, true, c.Title);
            if (ServerChannel(a, c.Given) is var (server, channel)) return (server, false, c.Mine ?? channel);
            return (c.Group ? "Groups" : "", true, c.Title);
        }

        /// <summary>A Discord server's channel, which the engine writes as "#channel · Server"; else null.</summary>
        public static (string Server, string Channel)? ServerChannel(Account a, string name) =>
            a.Protocol == Discord && name?.StartsWith('#') == true && name.IndexOf(" · ", StringComparison.Ordinal) is var at && at > 0
                ? (name.Substring(at + 3), name.Substring(0, at)) : null;

        /// <summary>The folders you opened or closed yourself.</summary>
        public Dictionary<string, bool> Folds { get; } = new Dictionary<string, bool>();

        public bool IsOpen(string key, bool byDefault) => Folds.TryGetValue(key, out var open) ? open : byDefault;

        public void SetOpen(string key, bool open)
        {
            Folds[key] = open;
            Revision++;
            Changed?.Invoke();
        }

        /// <summary>The accounts in the order you dragged them; one not placed yet comes last.</summary>
        public List<string> Order { get; } = new List<string>();

        public List<Account> Ordered => Accounts.OrderBy(a => Order.IndexOf(a.Id) is var at && at < 0 ? int.MaxValue : at).ToList();

        /// <summary>Puts one account where another is.</summary>
        public void Move(string account, string to)
        {
            var ids = Ordered.Select(a => a.Id).ToList();
            int from = ids.IndexOf(account), at = ids.IndexOf(to);
            if (from < 0 || at < 0 || from == at) return;
            ids.RemoveAt(from);
            ids.Insert(at, account);
            Order.Clear();
            Order.AddRange(ids);
            Revision++;
            Changed?.Invoke();
        }

        /// <summary>3960C: the people who match and have no chat yet, by name.</summary>
        public List<(string Id, string Name)> PeopleOf(Account a, string query) => query.Length == 0 ? new List<(string, string)>()
            : a.Contacts.Select(p => (p.Id, Name: NameOf(a.Id, p.Id, p.Name)))
                .Where(p => Matches(query, p.Name, p.Id) && !HasChat(a.Id, p.Id))
                .OrderBy(p => p.Name, StringComparer.CurrentCultureIgnoreCase).ToList();

        /// <summary>Your own groups of accounts (Work, Play), in the order they stand on the strip. "Area" here, as a
        /// group is a group chat everywhere else.</summary>
        public List<Area> Areas { get; private set; } = new List<Area>();

        /// <summary>The group the list shows; null for all.</summary>
        public Area Shown { get; private set; }

        // Accounts a group signed off when it was turned off: only these are signed on again with it
        public HashSet<string> SignedOffByArea { get; private set; } = new HashSet<string>();

        /// <summary>The groups, or what a group did, changed: the one that keeps them on disk listens.</summary>
        public event Action AreasChanged;

        public Area AreaOf(string account) => Areas.FirstOrDefault(g => g.Accounts.Contains(account));

        /// <summary>Its group is off or outside its hours: the chats are left out of "All" and count as nothing unread.</summary>
        public bool Rests(string account) => AreaOf(account) is { } area && !area.Active(_now());

        public bool Active(Area area) => area.Active(_now());

        public bool InView(Account a) => Shown == null ? !Rests(a.Id) : !Shown.Off && Shown.Accounts.Contains(a.Id);

        public int UnreadIn(Area area) => area != null && !Active(area) ? 0
            : Conversations.Where(c => !LeftOut(c) && (area == null ? !Rests(c.AccountId) : area.Accounts.Contains(c.AccountId))).Sum(c => c.Unread);

        public void ReadAreas(IEnumerable<Area> areas, IEnumerable<string> signedOff)
        {
            Areas = areas.ToList();
            SignedOffByArea = signedOff.ToHashSet();
        }

        public void Show(Area area)
        {
            Shown = area;
            Changed?.Invoke();
        }

        public Area AddArea(string name, string icon)
        {
            var area = new Area { Id = Guid.NewGuid().ToString("N"), Name = name, Icon = icon };
            Areas.Add(area);
            AreaChanged();
            return area;
        }

        /// <summary>The group goes; its accounts and chats stay.</summary>
        public void RemoveArea(Area area)
        {
            Areas.Remove(area);
            if (Shown == area) Shown = null;
            AreaChanged();
        }

        public void PlaceArea(Area area, int at)
        {
            Areas.Remove(area);
            Areas.Insert(Math.Clamp(at, 0, Areas.Count), area);
            AreaChanged();
        }

        /// <summary>An account is in one group at most.</summary>
        public void PutInArea(string account, Area area)
        {
            foreach (var other in Areas) other.Accounts.Remove(account);
            area?.Accounts.Add(account);
            AreaChanged();
        }

        public void TurnArea(Area area, bool on)
        {
            area.Off = !on;
            area.AwakeUntil = null;
            AreaChanged();
        }

        public void OneMoreHour(Area area)
        {
            var now = _now();
            area.AwakeUntil = (area.AwakeUntil > now ? area.AwakeUntil.Value : now).AddHours(1);
            AreaChanged();
        }

        /// <summary>After any change to a group.</summary>
        public void AreaChanged()
        {
            SettleAreas();
            AreasChanged?.Invoke();
            Changed?.Invoke();
        }

        /// <summary>Signs the accounts of a group that is off off, and those it signed off on again.</summary>
        private void SettleAreas()
        {
            if (!Available) return;
            foreach (var a in Accounts)
            {
                bool off = AreaOf(a.Id)?.Off == true;
                // One you signed off yourself, or not reported yet, is left as it is
                if (off && (a.State >= 2 || a.State == 0 && a.Error.Length > 0) && SignOff(a.Id))
                {
                    a.State = 1;   // asked for once, not again before the engine answers
                    a.Error = "";
                    SignedOffByArea.Add(a.Id);
                }
                else if (!off && SignedOffByArea.Contains(a.Id) && Retry(a.Id)) SignedOffByArea.Remove(a.Id);
            }
            if (Selected != null && AreaOf(Selected.AccountId)?.Off == true) Deselect();
        }

        private readonly Func<string, (string Key, object Value)[], bool> _send;
        private readonly Func<DateTime> _now;
        private readonly Queue<(string Protocol, string Name)> _pendingAdds = new Queue<(string, string)>();
        private readonly Queue<string> _pendingOpens = new Queue<string>();
        private readonly HashSet<string> _followed = new HashSet<string>();
        private readonly Queue<(Conversation Conversation, Line Line)> _unconfirmedOwn = new Queue<(Conversation, Line)>();
        private readonly Dictionary<string, List<Setting>> _settings = new Dictionary<string, List<Setting>>();
        private readonly List<(Conversation Conversation, Line Line, bool Files)> _inFlight = new List<(Conversation, Line, bool)>();
        // A picture's path by the person's or group's id: null while asked for, "" when there is none to see
        private readonly Dictionary<string, string> _pictures = new Dictionary<string, string>();
        private bool _front;
        private Conversation _watched;
        private bool _typing;
        private DateTime _typingSent;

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
        /// <summary>Goes up when what the messages look like has changed, so that the window draws them again only then.</summary>
        public int Revision { get; private set; }
        public GarrioState State { get; private set; } = GarrioState.Stopped;
        public GarrioHistoryState History { get; private set; } = GarrioHistoryState.Unknown;
        public string EngineReason { get; private set; } = "Garrio is off";

        /// <summary>Raised after anything changed; the window redraws.</summary>
        public event Action Changed;

        /// <summary>The engine has made the copy <see cref="OpenAttachment"/> asked for, at this path.</summary>
        public event Action<string, string> FileReady;   // the attachment's id, the engine's copy of it
        /// <summary>An account's settings as the engine holds them, after they were asked for.</summary>
        public event Action<string, Dictionary<string, object>> SettingsRead;
        // What was asked for and not yet answered; the engine answers in order
        private readonly Queue<(Attachment File, bool ToShow)> _asked = new Queue<(Attachment, bool)>();

        /// <summary>The engine could not do something the person asked for: "join", "logout" or "file", and why.</summary>
        public event Action<string, string> Failed;

        public bool Available => State == GarrioState.Connected;

        /// <summary>The engine's own name for a protocol ("Demo" for prpl-demo); the id while it is not known.</summary>
        public string ProtocolName(string id) => Protocols.FirstOrDefault(p => p.Id == id).Name ?? id;

        /// <summary>3251A: true when the engine is not on this PC (so "Get Spoke-Garrio..." belongs under the greyed line):
        /// before the client started, no program and no running pipe; after, the client's own Missing state.</summary>
        public static bool EngineMissing(bool clientStarted, bool engineThere, GarrioState state) =>
            clientStarted ? state == GarrioState.Missing : !engineThere;

        /// <summary>3242A: the strip above the room while the engine is not connected; null when it is.</summary>
        public string Banner => Available ? null : AutoTranslate.Text(EngineReason) + "...";

        /// <summary>3245A: a strip above the messages only for a closed history, and a quiet line for an unencrypted one.
        /// Null when the history is open and encrypted, or not known yet.</summary>
        public string HistoryStrip => History switch
        {
            GarrioHistoryState.KeyNeeded => "No history key: older messages are closed, and new ones are not saved.",
            GarrioHistoryState.WrongKey => "History closed: wrong key. New messages wait in memory.",
            GarrioHistoryState.Unreadable => "History closed: a saved file could not be read. New messages wait in memory.",
            GarrioHistoryState.KeyRefused => "History closed: Spoke-Ego did not hand out the key. New messages are not saved.",
            GarrioHistoryState.OpenPlain => "History is not encrypted.",
            _ => null
        };

        /// <summary>True when a key is what the strip asks for: it has the button to the key screens.</summary>
        public bool HistoryNeedsKey => History == GarrioHistoryState.KeyNeeded || History == GarrioHistoryState.WrongKey;

        public bool HistoryOpen => History == GarrioHistoryState.OpenEncrypted || History == GarrioHistoryState.OpenPlain;

        public int UnreadTotal => UnreadIn(null);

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
        /// <summary>The first Facebook reel or video a message links to, else null: what can be played from its bubble.</summary>
        public static string ReelLink(string text) =>
            System.Text.RegularExpressions.Regex.Match(text ?? "", @"https?://(www\.|m\.)?(facebook\.com/(reel/|share/(r|v)/|watch[/?]|[^/\s]+/videos/)|fb\.watch/)\S+")
                is { Success: true } found ? found.Value.TrimEnd('.', ',', ')') : null;

        public static string WebLink(string uri) =>
            Uri.TryCreate(uri, UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttp || u.Scheme == Uri.UriSchemeHttps)
                ? u.AbsoluteUri : null;

        private static readonly Regex Address = new Regex(@"https?://[^\s<>""]+", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

        /// <summary>The web addresses in a message's words, without the punctuation of the sentence around them.</summary>
        public static List<(int Start, int Length, string Link)> Links(string text)
        {
            var links = new List<(int, int, string)>();
            foreach (Match found in Address.Matches(text))
            {
                string link = found.Value;
                while (".,;:!?'*]}".Contains(link[^1]) || link[^1] == ')' && link.Count(c => c == ')') > link.Count(c => c == '('))
                    link = link.Substring(0, link.Length - 1);
                if (WebLink(link) is string address) links.Add((found.Index, link.Length, address));
            }
            return links;
        }

        public void SetEngine(GarrioState state, string reason)
        {
            State = state;
            EngineReason = reason;
            // An engine that is gone answers nothing: a picture not yet here is asked for again
            if (state != GarrioState.Connected)
                while (_asked.Count > 0) _asked.Dequeue().File.Asked = false;
            if (state != GarrioState.Connected) CallOver("failed");
            Changed?.Invoke();
        }

        public void SetHistory(GarrioHistoryState state)
        {
            // Closed on purpose: what is in the archive leaves the screen too, and is read back when it opens again. A
            // message that was not sent is in no archive, so it stays
            if (HistoryOpen && (state == GarrioHistoryState.KeyNeeded || state == GarrioHistoryState.KeyRefused))
            {
                foreach (var c in Conversations)
                {
                    c.Lines.RemoveAll(l => !l.Failed && !l.Sending);
                    c.HistoryRequested = false;
                    c.MonthsAsked.Clear();
                    c.OlderMonth = null;
                }
                Revision++;
            }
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
            SignedOffByArea.Remove(accountId);
            if (AreaOf(accountId) != null) PutInArea(accountId, null);
            if (Selected?.AccountId == accountId) Selected = null;
            if (_watched?.AccountId == accountId) _watched = null;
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
                // With saved lines still to come, HistoryRead asks once they are here
                if (!HistoryOpen || conversation.HistoryRequested) Refresh(conversation);
                if (HistoryOpen) RequestHistory(conversation);
                if (conversation.Group && Live(conversation))
                    _send("members", new (string, object)[] { ("account", conversation.AccountId), ("conversation", conversation.Id) });
            }
            Watch();
            MarkRead();
            Changed?.Invoke();
        }

        /// <summary>Called when the window closes: from then on a message counts as unread (3246A).</summary>
        public void Deselect() => Select(null);

        // Saved lines hold no reactions and no later edits: Discord is asked what the latest messages say now
        private void Refresh(Conversation c)
        {
            if (Accounts.Any(a => a.Id == c.AccountId && a.Protocol == Discord && a.Connected))
                _send("refresh", new (string, object)[] { ("account", c.AccountId), ("conversation", c.Id) });
        }

        private void AskGroups(string accountId) => _send("groups", new (string, object)[] { ("account", accountId) });

        /// <summary>Asks for a readable copy of a file the engine keeps.</summary>
        public void OpenAttachment(Conversation c, Attachment a) => AskFor(c, a, false);

        /// <summary>Asks once for a stored picture, to draw it in the chat; if it cannot be had, nothing is said.</summary>
        public void Preview(Conversation c, Attachment a)
        {
            if (a.Asked) return;
            a.Asked = true;
            AskFor(c, a, true);
        }

        private void AskFor(Conversation c, Attachment a, bool toShow)
        {
            if (_send("open_attachment", new (string, object)[] { ("protocol", ProtocolOf(c)), ("conversation", c.Id), ("attachment", a.Id) }))
                _asked.Enqueue((a, toShow));
        }

        /// <summary>Whether this service's engine does files, replies, read marks, presence, pictures, groups and signing out
        /// (3940B-3949A). WhatsApp's newer plugin, Messenger and Instagram do, told by the setting they bring: an older WhatsApp one
        /// would drop an attached file without a word.</summary>
        public bool Extras(string protocol) =>
            protocol is WhatsApp or Messenger or Instagram && _settings.TryGetValue(protocol, out var all) && all.Any(s => s.Key == "send_receipts");

        public bool HasExtras(Conversation c) => c != null && Extras(ProtocolOf(c));

        /// <summary>Your own message, sent, in a chat whose service can take it back.</summary>
        public bool CanDelete(Conversation c, Line l) =>
            l.Own && l.Id != null && !l.Failed && !l.Sending && !l.Deleted && c != null && c.Id != "status@broadcast" && Live(c);

        public void Delete(Conversation c, Line l)
        {
            if (CanDelete(c, l))
                _send("delete", new (string, object)[] { ("account", c.AccountId), ("conversation", c.Id), ("message_id", l.Id) });
        }

        private bool CanAlter(Conversation c, Line l) =>
            _reactEdit && l.Id != null && l.About == null && !l.Failed && !l.Sending && !l.Deleted && c != null && c.Id != "status@broadcast"
            && ProtocolOf(c) is WhatsApp or Messenger or Instagram or Discord or Slack or Teams && Accounts.Any(a => a.Id == c.AccountId && a.Connected);

        public bool CanReact(Conversation c, Line l) => CanAlter(c, l);

        /// <summary>WhatsApp's older messages are on the phone, which gives those before one it knows: the oldest line here,
        /// once all that is saved on this PC is on screen.</summary>
        public bool CanAskPhone(Conversation c) =>
            _older && c != null && c.Id != "status@broadcast" && ProtocolOf(c) == WhatsApp && !c.PhoneHasNoMore
            && !(HistoryOpen && (c.MonthsDue || c.OlderMonth != null)) && OldestOf(c) != null
            && Accounts.Any(a => a.Id == c.AccountId && a.Connected);

        private static Line OldestOf(Conversation c) =>
            c.Lines.FirstOrDefault(l => l.Id != null && l.About == null && !l.Id.StartsWith("call-", StringComparison.Ordinal));

        public void AskPhone(Conversation c)
        {
            if (c.AskingPhone || !CanAskPhone(c)) return;
            var first = OldestOf(c);
            c.PhoneError = "";
            c.AskingPhone = _send("older", new (string, object)[] { ("account", c.AccountId), ("conversation", c.Id), ("message_id", first.Id),
                ("own", first.Own), ("time", first.Time.ToUniversalTime().ToString("s", CultureInfo.InvariantCulture) + "Z") });
            Revision++;
            Changed?.Invoke();
        }

        /// <summary>The reactions offered first. Teams takes no others.</summary>
        public IReadOnlyList<string> QuickReactions(Conversation c) =>
            ProtocolOf(c) == Teams ? new[] { "👍", "❤️", "😆", "😮", "😢", "😠" } : new[] { "👍", "❤️", "😂", "😮", "😢", "🙏" };

        public bool AnyReaction(Conversation c) => ProtocolOf(c) != Teams;

        /// <summary>Puts your reaction on a message, or takes it back when it is there already.</summary>
        public void React(Conversation c, Line l, string emoji)
        {
            if (!CanReact(c, l)) return;
            var there = l.Reactions.FirstOrDefault(r => Plain(r.Emoji) == Plain(emoji));
            _send("react", new (string, object)[]
            {
                ("account", c.AccountId), ("conversation", c.Id), ("message_id", l.Id), ("from", l.Own ? "" : l.SenderId),
                ("reaction", there.Emoji ?? emoji), ("on", !there.Own)
            });
        }

        /// <summary>Your own words, for as long as the service lets them be changed. Where that time runs out, a message that
        /// is a file cannot be edited either.</summary>
        public bool CanEdit(Conversation c, Line l) =>
            l.Own && l.Text.Length > 0 && CanAlter(c, l) && ProtocolOf(c) switch
            {
                WhatsApp => l.Attachments.Count == 0 && _now() - l.Time < TimeSpan.FromMinutes(20),
                Messenger or Instagram => l.Attachments.Count == 0 && _now() - l.Time < TimeSpan.FromMinutes(15),
                _ => true
            };

        /// <summary>False when the message can no longer be edited. The message changes once the engine says so.</summary>
        public bool Edit(Conversation c, Line l, string text) => CanEdit(c, l) && _send("edit", new (string, object)[]
        {
            ("account", c.AccountId), ("conversation", c.Id), ("message_id", l.Id), ("text", text),
            ("time", l.Time.ToUniversalTime().ToString("yyyy-MM-dd'T'HH:mm:ss'Z'", CultureInfo.InvariantCulture))
        });

        // One service writes a heart with the mark that asks for a coloured picture, another without
        private static string Plain(string emoji) => emoji?.Replace("\uFE0F", "");

        /// <summary>Puts an edit or a reaction into the message it is about; false when that one is not among those loaded.</summary>
        private static bool Fold(Conversation c, Line line)
        {
            // Messenger and Instagram: a file of a message is a line of its own, named after it with "#" and a number
            var target = c.Lines.LastOrDefault(l => l.Id == line.About && l.About == null)
                ?? c.Lines.FirstOrDefault(l => l.Id != null && l.About == null && l.Id.StartsWith(line.About + "#", StringComparison.Ordinal));
            if (target == null) return false;
            if (line.Emoji == null)
            {
                // Only its author can edit a message
                if (target.Own != line.Own || !line.Own && target.SenderId != line.SenderId) return false;
                if (!target.Deleted)
                {
                    target.Text = line.Text.StartsWith("Edited: ", StringComparison.Ordinal) ? line.Text.Substring("Edited: ".Length) : line.Text;
                    target.Edited = true;
                }
            }
            else
            {
                string who = line.Own ? "" : line.SenderId;
                target.ReactedBy.RemoveAll(r => r.Id == who);
                if (line.Emoji.Length > 0) target.ReactedBy.Add((who, line.Own ? AutoTranslate.Text("You") : line.From, line.Emoji));
                target.Reactions = target.ReactedBy.GroupBy(r => Plain(r.Emoji))
                    .Select(g => new Reaction(g.First().Emoji, g.Count(), g.Any(r => r.Id == ""), string.Join(", ", g.Select(r => r.Name)))).ToList();
            }
            if (line.Id != null) c.Folded.Add(line.Id);
            return true;
        }

        /// <summary>Empties your deleted messages among those loaded; false if this one is not among them.</summary>
        private static bool TakeBack(Conversation c, string id)
        {
            c.TakenBack.Add(id);
            bool found = false;
            foreach (var line in c.Lines.Where(l => l.Own && l.Id == id))
            {
                line.Deleted = found = true;
                line.Text = "";
                line.ReplyTo = null;
                line.Attachments.Clear();
            }
            return found;
        }

        /// <summary>A chat with those whose account is connected: what the engine's commands for them can be sent for.</summary>
        private bool Live(Conversation c) => HasExtras(c) && Accounts.Any(a => a.Id == c.AccountId && a.Connected);

        /// <summary>True while files are on their way in this chat: the next send waits, so that each answer is matched.</summary>
        public bool Sending(Conversation c) => _inFlight.Any(s => s.Conversation == c && s.Files);

        /// <summary>Sends in the selected conversation: words, files (absolute paths) and the message answered. The line
        /// shows at once; "sent" with ok:false marks it failed.</summary>
        public bool SendText(string text, IReadOnlyList<string> files = null, Line replyTo = null)
        {
            var c = Selected;
            files ??= Array.Empty<string>();
            if (c == null || Sending(c) || (files.Count == 0 && string.IsNullOrWhiteSpace(text))) return false;
            if (string.IsNullOrWhiteSpace(text)) text = "";
            var line = new Line
            {
                From = "You", Own = true, Text = text, Time = _now(), Sending = files.Count > 0,
                Attachments = files.Select(f => new Attachment { Name = Path.GetFileName(f) }).ToList()
            };
            var fields = new List<(string, object)> { ("account", c.AccountId), ("conversation", c.Id), ("text", text) };
            if (files.Count > 0) fields.Add(("files", files.ToArray()));
            if (replyTo?.Id != null)
            {
                line.ReplyTo = new Quote { Id = replyTo.Id, From = replyTo.From, Text = QuoteText(replyTo) };
                // "" is this account: the engine puts its own id in
                fields.Add(("reply_to", new Dictionary<string, object>
                    { ["id"] = replyTo.Id, ["from"] = replyTo.Own ? "" : replyTo.SenderId, ["text"] = line.ReplyTo.Text }));
            }
            c.Lines.Add(line);
            Touch(c, line.Time);
            bool ok = _send("send", fields.ToArray());
            if (ok)
            {
                _inFlight.Add((c, line, files.Count > 0));
                if (files.Count == 0) _unconfirmedOwn.Enqueue((c, line));
                Typed(false);
            }
            else
            {
                line.Failed = true;
                line.Sending = false;
            }
            Revision++;
            Changed?.Invoke();
            return ok;
        }

        /// <summary>The words a quote shows of a message: its text, or the name of its file.</summary>
        public static string QuoteText(Line line) => line.Text.Length > 0 ? line.Text : line.Attachments.FirstOrDefault()?.Name ?? "";

        /// <summary>Called when SoMe comes to the front or another window takes over (3943A, 3944A).</summary>
        public void SetFront(bool front)
        {
            if (_front == front) return;
            _front = front;
            Watch();
            MarkRead();
            Changed?.Invoke();
        }

        // 3943A: the others see "read" when the chat is open with the window in front; the engine sends nothing when
        // nothing waits
        private void MarkRead()
        {
            if (_front && Live(Selected))
                _send("mark_read", new (string, object)[] { ("account", Selected.AccountId), ("conversation", Selected.Id) });
        }

        // 3944A: online, and told who types, only while SoMe is in front with a chat open
        private void Watch()
        {
            var want = _front && Live(Selected) ? Selected : null;
            if (want == _watched) return;
            var old = _watched;
            if (old != null) Typed(false);
            _watched = want;
            // The new one first, so that going from chat to chat does not pass through offline
            if (want != null) SendWatch(want, true);
            if (old != null)
            {
                SendWatch(old, false);
                Forget(old);
            }
        }

        private void SendWatch(Conversation c, bool on) =>
            _send("watch", new (string, object)[] { ("account", c.AccountId), ("conversation", c.Id), ("on", on) });

        private static void Forget(Conversation c)
        {
            c.Online = false;
            c.LastSeen = null;
            c.Typing.Clear();
        }

        /// <summary>The reply field was typed in (true), or emptied or left alone for a while (false). WhatsApp drops
        /// "typing" by itself, so it is said again every ten seconds.</summary>
        public void Typed(bool writing)
        {
            if (_watched == null || (!writing && !_typing)) return;
            if (writing && _typing && _now() - _typingSent < TimeSpan.FromSeconds(10)) return;
            _typing = writing;
            _typingSent = _now();
            _send("typing", new (string, object)[] { ("account", _watched.AccountId), ("conversation", _watched.Id), ("on", writing) });
        }

        /// <summary>3942A: the words under your own messages: "Read" under the newest one read, "Delivered" under a newer
        /// one that only arrived.</summary>
        public static List<(Line Line, Receipt Receipt, int ReadBy)> Marks(Conversation c)
        {
            var marks = new List<(Line, Receipt, int)>();
            for (int i = c.Lines.Count - 1; i >= 0; i--)
            {
                var line = c.Lines[i];
                if (!line.Own) continue;
                if (line.Receipt >= Receipt.Read)
                {
                    marks.Add((line, line.Receipt, line.ReadBy.Count));
                    break;
                }
                if (line.Receipt == Receipt.Delivered && marks.Count == 0) marks.Add((line, line.Receipt, 0));
            }
            return marks;
        }

        /// <summary>3946B: the path of a person's or group's picture, asking for it once; null while there is none to show.</summary>
        public string Picture(string accountId, string id)
        {
            if (id == null || !(id.EndsWith("@s.whatsapp.net", StringComparison.Ordinal) || id.EndsWith("@g.us", StringComparison.Ordinal))) return null;
            if (_pictures.TryGetValue(id, out var path)) return string.IsNullOrEmpty(path) ? null : path;
            if (Accounts.Any(a => a.Id == accountId && Extras(a.Protocol) && a.Connected)
                && _send("avatar", new (string, object)[] { ("account", accountId), ("conversation", id) }))
                _pictures[id] = null;
            return null;
        }

        /// <summary>Opens a chat by its protocol id: a group, or a member of one.</summary>
        public void OpenById(string accountId, string id)
        {
            var known = Conversations.FirstOrDefault(c => c.AccountId == accountId && c.Id == id);
            if (known != null) Select(known);
            else if (_send("open_chat", new (string, object)[] { ("account", accountId), ("id", id) })) _pendingOpens.Enqueue(accountId);
        }

        /// <summary>3947C: joins the group an invitation link leads to.</summary>
        public bool Join(string accountId, string link) =>
            _send("join", new (string, object)[] { ("account", accountId), ("link", link) });

        /// <summary>Signs a service without a linked device off; the account and its sign-in are kept.</summary>
        public bool SignOff(string accountId) => _send("disable_account", new (string, object)[] { ("account", accountId) });

        public bool AskSettings(string accountId) => _send("account_settings", new (string, object)[] { ("account", accountId) });

        public bool ChangeSettings(string accountId, IReadOnlyDictionary<string, object> changed) =>
            _send("set_settings", new (string, object)[] { ("account", accountId), ("settings", changed) });

        /// <summary>3949A: takes this PC off the phone's Linked devices; the account and its chats stay.</summary>
        public bool SignOut(string accountId) => _send("logout", new (string, object)[] { ("account", accountId) });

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
                    CallOver("failed");
                    _calls = True(body, "calls");
                    _reactEdit = True(body, "react_edit");
                    _older = True(body, "older");
                    // A new connection, maybe to a new engine: what the last one reported may no longer exist
                    Accounts.Clear();
                    Conversations.Clear();
                    Selected = null;
                    _pendingAdds.Clear();
                    _pendingOpens.Clear();
                    _followed.Clear();
                    _unconfirmedOwn.Clear();
                    Prompts.Clear();
                    _inFlight.Clear();
                    _pictures.Clear();
                    _watched = null;
                    _typing = false;
                    Revision++;
                    _send("protocols", Array.Empty<(string, object)>());
                    break;
                case "protocols":
                    Protocols.Clear();
                    foreach (var item in Items(body))
                    {
                        // The plugin calls itself "WhatsApp (whatsmeow)"
                        Protocols.Add((Str(item, "id"), Str(item, "id") == WhatsApp ? "WhatsApp" : Str(item, "name")));
                        _settings[Str(item, "id")] = Elements(item, "settings").Select(ReadSetting).ToList();
                    }
                    // The accounts an engine already has are told before this answer
                    foreach (var a in Accounts.Where(a => a.Connected && Extras(a.Protocol))) AskGroups(a.Id);
                    Watch();
                    MarkRead();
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
                    if (Settled()) AreasChanged?.Invoke();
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
                case "message_changed":
                    MessageChanged(body);
                    break;
                case "older":
                    if (Find(body) is not { } asked) return;
                    asked.AskingPhone = false;
                    asked.PhoneHasNoMore = !True(body, "more");
                    asked.PhoneError = Str(body, "error") ?? "";
                    Revision++;
                    break;
                case "message_expired":
                    MessageExpired(body);
                    break;
                case "error":
                    // The other errors change nothing on screen: a lost history key has its own strip
                    string why = Str(body, "text");
                    if (why.StartsWith("Cannot get the file: ", StringComparison.Ordinal) && _asked.Count > 0 && _asked.Dequeue().ToShow) return;
                    foreach (var (command, start) in new[] { ("join", "Cannot join the group: "), ("logout", "Cannot sign out: "), ("file", "Cannot get the file: "), ("delete", "Cannot delete the message: "), ("react", "Cannot react: "), ("edit", "Cannot edit the message: "), ("wipe", "Cannot remove it from history: "), ("damaged", "A saved history file could not be read "), ("call", "Cannot call: "), ("call", "Cannot answer: ") })
                        if (why.StartsWith(start, StringComparison.Ordinal)) Failed?.Invoke(command, why.Substring(start.Length));
                    return;
                case "account_settings":
                    if (body.TryGetProperty("values", out var values) && values.ValueKind == JsonValueKind.Object)
                        SettingsRead?.Invoke(Str(body, "account"), values.EnumerateObject().ToDictionary(v => v.Name, v => v.Value.ValueKind switch
                        {
                            JsonValueKind.True => true,
                            JsonValueKind.False => false,
                            JsonValueKind.Number => (object)v.Value.GetInt32(),
                            _ => v.Value.GetString() ?? ""
                        }));
                    return;
                case "attachment":
                    if (Str(body, "path") is not { Length: > 0 } path) return;
                    var (file, toShow) = _asked.Count > 0 ? _asked.Dequeue() : default;
                    if (file != null) file.Copy = path;
                    if (!toShow)
                    {
                        FileReady?.Invoke(Str(body, "attachment"), path);
                        return;
                    }
                    Revision++;
                    break;
                case "sent":
                    Sent(body);
                    break;
                case "receipt":
                    ReceiptSeen(body);
                    break;
                case "call":
                    CallSeen(body);
                    break;
                case "typing":
                    TypingSeen(body);
                    break;
                case "presence":
                    PresenceSeen(body);
                    break;
                case "groups":
                    if (AccountOf(body) is { } owner)
                        owner.Groups = Items(body).Select(g => (Str(g, "id"), Called(Str(g, "name"), Str(g, "id"), true),
                            g.TryGetProperty("members", out var n) && n.TryGetInt32(out var members) ? members : 0)).ToList();
                    break;
                case "members":
                    MembersSeen(body);
                    break;
                case "joined":
                    if (Find(body) is { } joined) Select(joined);
                    if (AccountOf(body) is { } joiner) AskGroups(joiner.Id);
                    break;
                case "avatar":
                    _pictures[Str(body, "contact")] = Str(body, "path");
                    Revision++;
                    break;
                case "logged_out":
                    if (AccountOf(body) is { } gone)
                    {
                        gone.SignedOut = true;
                        gone.LinkQr = null;
                    }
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
            Accounts.Add(new Account { Id = id, Protocol = protocol.Length > 0 ? protocol : pending.Protocol, Name = name.Length > 0 ? name : pending.Name, Mine = NameOf(id, "", null) });
            // Added while a group is open: it belongs there
            if (pending.Protocol.Length > 0 && Shown != null) PutInArea(id, Shown);
        }

        private Account AccountOf(JsonElement body) => Accounts.FirstOrDefault(x => x.Id == Str(body, "account"));

        private bool Settled()
        {
            int before = SignedOffByArea.Count;
            SettleAreas();
            return SignedOffByArea.Count != before;
        }

        private void AccountState(JsonElement body)
        {
            var a = AccountOf(body);
            if (a == null) return;
            a.State = body.TryGetProperty("state", out var s) && s.ValueKind == JsonValueKind.Number ? s.GetInt32() : a.State;
            a.Error = a.State == 2 ? "" : Str(body, "error");
            if (a.State == 0 || a.Connected) a.LinkQr = null;
            if (!a.Connected)
            {
                // The connection took the watching with it
                if (_watched?.AccountId == a.Id)
                {
                    Forget(_watched);
                    _watched = null;
                    _typing = false;
                }
                return;
            }
            a.NeedsPassword = false;
            a.SignedOut = false;
            a.SelfId = Str(body, "self");
            a.SelfName = Str(body, "self_name");
            _send("contacts", new (string, object)[] { ("account", a.Id) });
            if (Selected?.AccountId == a.Id) Refresh(Selected);
            if (!Extras(a.Protocol)) return;
            AskGroups(a.Id);
            Watch();
            MarkRead();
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
            // Ticked while the account was not connected
            foreach (var p in a.Contacts.Where(p => Rooms.TryGetValue(NameKey(a.Id, p.Id), out var on) && on)) Follow(a.Id, p.Id);
            foreach (var c in Conversations.Where(c => c.AccountId == a.Id)) Learn(c, a.Contacts.FirstOrDefault(p => p.Id == c.Id).Name);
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
            bool opened = !_followed.Remove(NameKey(account, ContactOf(id))) && _pendingOpens.Count > 0 && (account.Length == 0 || _pendingOpens.Peek() == account);
            var known = Find(body);
            if (known != null)
            {
                // A name learnt later comes as the same event again
                if (Str(body, "title") is { Length: > 0 } renamed) known.Title = Called(renamed, id, known.Group);
                Placed(known, body);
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
                Id = id, AccountId = account, Title = Called(title, id, Str(body, "kind") == "group"), Group = Str(body, "kind") == "group",
                Mine = NameOf(account, id, null)
            };
            Learn(added, Accounts.FirstOrDefault(x => x.Id == account)?.Contacts.FirstOrDefault(p => p.Id == id).Name);
            Conversations.Add(added);
            Placed(added, body);
            if (opened) Select(added);   // the chat the user just asked for opens by itself
        }

        // Both are on every "conversation" event once the service has said them
        private void Placed(Conversation c, JsonElement body)
        {
            c.Folder = Str(body, "folder");
            if (LocalTime(Str(body, "last_activity")) is DateTime last) Touch(c, last);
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
                Touch(kept, LastActivity(old));
                // Its saved months now hold the other chat's too
                kept.HistoryRequested = false;
                kept.MonthsAsked.Clear();
                kept.OlderMonth = null;
            }
            if (Selected == old) Select(kept);
            else if (kept != null && Selected == kept && HistoryOpen) RequestHistory(kept);
            Revision++;
        }

        private void MessageSeen(JsonElement body)
        {
            var c = Find(body);
            if (c == null) return;
            string text = Str(body, "text"), id = Str(body, "id"), from = Str(body, "from");
            bool own = True(body, "own");
            // Your own deletion empties the message it names; without that one here, the words about it show instead
            if (own && Str(body, "deletes") is { Length: > 0 } gone && TakeBack(c, gone))
            {
                Revision++;
                return;
            }
            // From the history a new link brings: read or answered long ago
            bool old = True(body, "old");
            Quote reply = null;
            if (body.TryGetProperty("reply_to", out var r) && r.ValueKind == JsonValueKind.Object)
            {
                reply = new Quote { Id = Str(r, "id"), From = Called(Str(r, "from_name"), Str(r, "from")), Text = Str(r, "text") };
                text = Unquoted(text);
            }
            if (!own) Learn(c, Str(body, "from_name"));
            var attachments = Elements(body, "attachments").Select(ReadAttachment).ToList();
            c.Typing.Remove(from);
            Revision++;
            // Nothing to show: no empty row for it
            if (text.Length == 0 && attachments.Count == 0) return;
            if (own && !old && ConsumeUnconfirmed(c, text) is Line shown)   // the line Roda already showed when the user sent it
            {
                if (id.Length > 0) (shown.Id, shown.SenderId) = (id, from);
                return;
            }
            // Words sent with files come back with one of them, which may be told of after "sent"
            if (own && !old && text.Length > 0 && c.Lines.LastOrDefault(l => l.Text == text && (l.Sending || l.PartlySent)) is { } waiting) waiting.Text = "";
            var line = new Line
            {
                // Engine 0.1.0 sends no name, only the id
                Id = id.Length > 0 ? id : null, From = own ? "You" : Called(Str(body, "from_name"), from), Own = own, Text = text,
                SenderId = from, ReplyTo = reply,
                Time = LocalTime(Str(body, "time")) ?? _now(), Attachments = attachments, Reactions = ReadReactions(body),
                Edited = True(body, "edited"), Words = OwnWords(body)
            };
            if (Str(body, "reacts_to") is { Length: > 0 } reactsTo) (line.About, line.Emoji) = (reactsTo, Str(body, "reaction"));
            else if (Str(body, "edits") is { Length: > 0 } edits) line.About = edits;
            if (line.About != null && Fold(c, line)) return;
            // By its own time: messages replayed after a connect are older than what is already on screen
            int at = c.Lines.Count;
            while (at > 0 && c.Lines[at - 1].Time > line.Time) at--;
            c.Lines.Insert(at, line);
            Touch(c, line.Time);
            if (!own && !old && c != Selected) c.Unread++;
            if (!own && !old && c == Selected) MarkRead();
        }

        // An answer's text starts with the quote as a "> " line, for a client that shows nothing else
        private static string Unquoted(string text) =>
            !text.StartsWith("> ", StringComparison.Ordinal) ? text : text.IndexOf('\n') is var end && end >= 0 ? text.Substring(end + 1) : "";

        private static string OwnWords(JsonElement body) => Str(body, "edit_text") is { Length: > 0 } words ? words : null;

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

        // The engine answers each send once, in the order they were made
        private void Sent(JsonElement body)
        {
            var c = Find(body);
            int at = _inFlight.FindIndex(s => s.Conversation == c);
            if (at < 0) return;
            var (_, line, files) = _inFlight[at];
            _inFlight.RemoveAt(at);
            line.Sending = false;
            Revision++;
            if (body.TryGetProperty("ok", out var ok) && ok.ValueKind == JsonValueKind.False)
            {
                line.Failed = true;
                line.Reason = Str(body, "text");
                KeepUnsent(line);
            }
            // What went came back as the engine's own messages, one a file
            else if (files) c.Lines.Remove(line);
        }

        /// <summary>Files go one message each, in order. When one fails, the engine names those that went and those that did
        /// not (INTERFACE.md, "sent"); what went is on screen as messages of its own, so the line keeps only the rest.
        /// Engine 0.1.2 gives only a reason, and the line stays whole.</summary>
        private static void KeepUnsent(Line line)
        {
            for (int left = 1; left <= line.Attachments.Count; left++)
            {
                // A PNG or a still GIF goes as a .jpg, and is named so
                var names = line.Attachments.TakeLast(left).Select(a => $"(?:{Regex.Escape(a.Name)}|{Regex.Escape(Path.ChangeExtension(a.Name, ".jpg"))})");
                var told = Regex.Match(line.Reason, @"^only a part was sent: (?<text>the text(?=, |\. Not sent: ))?.*\. Not sent: " + string.Join(", ", names) + @"\. Reason: (?<why>.*)$", RegexOptions.Singleline);
                if (!told.Success) continue;
                line.Attachments.RemoveRange(0, line.Attachments.Count - left);
                if (told.Groups["text"].Success) line.Text = "";
                line.ReplyTo = null;   // the first part carried it
                line.Reason = told.Groups["why"].Value;
                line.PartlySent = true;
                return;
            }
        }

        private void ReceiptSeen(JsonElement body)
        {
            var c = Find(body);
            if (c == null) return;
            Receipt state;
            switch (Str(body, "state"))
            {
                case "delivered": state = Receipt.Delivered; break;
                case "read": state = Receipt.Read; break;
                case "played": state = Receipt.Played; break;
                case "read_on_phone": c.Unread = 0; return;
                default: return;
            }
            var ids = new HashSet<string>(Elements(body, "ids").Select(i => i.GetString()));
            foreach (var line in c.Lines.Where(l => l.Own && l.Id != null && ids.Contains(l.Id)))
            {
                if (state > line.Receipt) line.Receipt = state;
                if (state >= Receipt.Read) line.ReadBy.Add(Str(body, "by"));
                Revision++;
            }
        }

        private void TypingSeen(JsonElement body)
        {
            var c = Find(body);
            if (c == null) return;
            if (True(body, "on")) c.Typing[Str(body, "contact")] = (Called(Str(body, "name"), Str(body, "contact")), True(body, "recording"));
            else c.Typing.Remove(Str(body, "contact"));
        }

        private void PresenceSeen(JsonElement body)
        {
            string contact = Str(body, "contact"), account = Str(body, "account");
            var c = Conversations.FirstOrDefault(x => x.Id == contact && x.AccountId == account);
            if (c == null) return;
            c.Online = Str(body, "primitive") == "available";
            c.LastSeen = LocalTime(Str(body, "last_seen")) ?? c.LastSeen;
        }

        private void MembersSeen(JsonElement body)
        {
            var c = Find(body);
            if (c == null) return;
            var a = Accounts.FirstOrDefault(x => x.Id == c.AccountId);
            c.Members = Items(body).Select(m => new Member
            {
                Id = Str(m, "id"), Name = Called(Str(m, "name"), Str(m, "id")), Admin = True(m, "admin"),
                // A WhatsApp account's name is its number
                You = a != null && (Str(m, "id") == a.SelfId || Str(m, "id") == a.Name + "@s.whatsapp.net")
            }).ToList();
        }

        /// <summary>What a file will go as, by the engine's own rule (by its first bytes, then its name); nothing is
        /// converted but PNG and a still GIF.</summary>
        public static FileKind SendsAs(string name, byte[] head, bool movingGif)
        {
            bool Has(int at, params byte[] bytes) => head.Length >= at + bytes.Length && head.AsSpan(at, bytes.Length).SequenceEqual(bytes);
            bool Says(int at, string word) => Has(at, Encoding.ASCII.GetBytes(word));
            if (Has(0, 0xFF, 0xD8, 0xFF) || Has(0, 0x89, 0x50, 0x4E, 0x47) || (Says(0, "GIF8") && !movingGif)) return FileKind.Photo;
            if (Says(0, "RIFF") && Says(8, "WEBPVP")) return FileKind.Sticker;
            if (Says(0, "OggS") && head.AsSpan(0, Math.Min(head.Length, 64)).IndexOf(Encoding.ASCII.GetBytes("OpusHead")) >= 0) return FileKind.Voice;
            if (Path.GetExtension(name).ToLowerInvariant() is ".mp3" or ".m4a" or ".aac" or ".amr") return FileKind.Audio;
            if (Says(4, "ftyp"))
                for (int at = 8; at + 4 <= Math.Min(head.Length, (head[2] << 8) | head[3]); at += 4)
                    if (at != 12 && Says(at, "mp4")) return FileKind.Video;
            return FileKind.Document;
        }

        private void RequestHistory(Conversation c)
        {
            if (c.HistoryRequested) return;
            var account = Accounts.FirstOrDefault(a => a.Id == c.AccountId);
            if (account == null || account.Protocol.Length == 0) return;
            c.HistoryRequested = true;
            AskMonths(c);
        }

        private void AskMonths(Conversation c) =>
            c.MonthsDue = _send("history_months", new (string, object)[] { ("protocol", ProtocolOf(c)), ("conversation", c.Id) });

        /// <summary>Asks for the next older month of saved messages, if the engine has named one.</summary>
        public void LoadOlder(Conversation c)
        {
            if (HistoryOpen && c.OlderMonth != null) ReadMonth(c, c.OlderMonth);
        }

        // An "error" does not say which month it is about. The engine answers in order, so its answer to history_months
        // comes when the month is here or could not be read, and the next one can be asked for either way
        private void ReadMonth(Conversation c, string month)
        {
            c.OlderMonth = null;
            c.MonthsAsked.Add(month);
            _send("history_read", new (string, object)[] { ("protocol", ProtocolOf(c)), ("conversation", c.Id), ("month", month) });
            AskMonths(c);
        }

        private Conversation FindByHistory(JsonElement body) =>
            Conversations.FirstOrDefault(c => c.Id == Str(body, "conversation") && ProtocolOf(c) == Str(body, "protocol"));

        private void HistoryMonths(JsonElement body)
        {
            var c = FindByHistory(body);
            if (c == null) return;
            c.MonthsDue = false;
            string next = Elements(body, "months").Select(m => m.GetString()).Where(m => !c.MonthsAsked.Contains(m)).Max(StringComparer.Ordinal);
            if (next != null && c.MonthsAsked.Count == 0) ReadMonth(c, next);
            else c.OlderMonth = next;
        }

        /// <summary>A message on screen was edited, got a link's preview or was reacted to.</summary>
        private void MessageChanged(JsonElement body)
        {
            if (Find(body)?.Lines.FirstOrDefault(l => l.Id == Str(body, "id") && !l.Deleted) is not { } line) return;
            string text = line.ReplyTo != null ? Unquoted(Str(body, "text")) : Str(body, "text");
            bool edited = True(body, "edited");
            var reactions = ReadReactions(body);
            line.Words = OwnWords(body);
            var more = Elements(body, "attachments").Select(ReadAttachment).Where(a => line.Attachments.All(had => had.Id != a.Id)).ToList();
            if (text == line.Text && edited == line.Edited && more.Count == 0 && reactions.SequenceEqual(line.Reactions)) return;
            line.Text = text;
            line.Edited = edited;
            line.Reactions = reactions;
            line.Attachments.AddRange(more);
            Revision++;
        }

        /// <summary>A message of a chat where they disappear has run out: it goes, with the lines about it that are still their
        /// own. The sender must match, since a sender chooses the ids of their own messages.</summary>
        private void MessageExpired(JsonElement body)
        {
            string id = Str(body, "id"), from = Str(body, "from");
            foreach (var c in Conversations.Where(c => c.Id == Str(body, "conversation") && ProtocolOf(c) == Str(body, "protocol")))
                if (c.Lines.RemoveAll(l => l.Id == id && l.SenderId == from) > 0)
                {
                    c.Lines.RemoveAll(l => l.About == id);
                    Revision++;
                }
        }

        private static List<Reaction> ReadReactions(JsonElement body) => Elements(body, "reactions")
            .Select(r => new Reaction(Str(r, "emoji"), r.GetProperty("count").GetInt32(), True(r, "own"))).ToList();

        /// <summary>A month of an open history joins this session's lines. A row already on screen is known by its
        /// message id; a row without one (engine 0.1.0) is left out when it is not older than the first line of this
        /// session, because the engine may already have flushed those to the archive.</summary>
        private void HistoryRead(JsonElement body)
        {
            var c = FindByHistory(body);
            if (c == null) return;
            DateTime? firstLive = c.Lines.Count > 0 ? c.Lines.Min(l => l.Time) : (DateTime?)null;
            var live = new HashSet<string>(c.Lines.Where(l => l.Id != null).Select(l => l.Id).Concat(c.Folded));
            var old = new List<Line>();
            foreach (var row in ParseCsv(Str(body, "csv")))
            {
                if (row.Count < 4 || row[0] == "time" || LocalTime(row[0]) is not DateTime local) continue;
                string id = row.Count > 4 && row[4].Length > 0 ? row[4] : null;
                bool own = row[2] == "1";
                // A deletion of your own: its row names the message it took back, maybe in an older month
                if (own && id != null && id.StartsWith("deletes:", StringComparison.Ordinal))
                {
                    c.TakenBack.Add(id.Substring("deletes:".Length));
                    continue;
                }
                if (id != null ? live.Contains(id) : firstLive != null && local >= firstLive) continue;
                var files = row.Count > 5 ? ReadAttachments(row[5]) : new List<Attachment>();
                // A deleted message of your own: its words were taken out of history, the row is kept
                string about = row.Count > 6 ? row[6] : "";
                bool deleted = own && about == "deleted";
                if (!deleted && row[3].Length == 0 && files.Count == 0) continue;
                // A row holds the sender's id only: in a chat with one person that is the chat's name
                var book = Accounts.FirstOrDefault(a => a.Id == c.AccountId)?.Contacts.FirstOrDefault(p => p.Id == row[1]).Name;
                var line = new Line
                {
                    Id = id, From = own ? "You" : !c.Group && row[1] == c.Id ? c.Title : Called(book ?? "", row[1]), SenderId = row[1], Own = own,
                    Text = row[3], Time = local, Attachments = files
                };
                // INTERFACE.md, "history": reaction:<emoji>:<message>, or the id of the message an edit changed
                if (about.Split(':', 3) is ["reaction", var emoji, var reactsTo]) (line.About, line.Emoji) = (reactsTo, emoji);
                else if (about.Length > 0 && !deleted) line.About = about;
                old.Add(line);
                if (deleted && id != null) c.TakenBack.Add(id);
            }
            c.Lines = old.Concat(c.Lines).OrderBy(l => l.Time).ToList();
            foreach (var id in c.TakenBack.ToList()) TakeBack(c, id);
            foreach (var line in c.Lines.Where(l => l.About != null).ToList())
                if (Fold(c, line)) c.Lines.Remove(line);
            // The latest messages are all in the first month read
            if (c == Selected && c.MonthsAsked.Count <= 1) Refresh(c);
            Revision++;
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
