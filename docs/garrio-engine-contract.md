# Roda and the Garrio engine: Roda's side of the contract

Decision 3110B (the owner, 15 Dec 2026): Roda starts the chat engine if it is not running and finds the running one again;
the engine survives a Roda restart and ends at logoff or on "Turn chats off" (3970B). The engine is Spoke-Garrio, a program of its
own (private repository, GPL-2.0-or-later, built on libpurple 3). Roda is Apache 2.0 and talks to it over a named pipe; it
never links, copies or includes it, and Spoke-Garrio is not a submodule of Roda. The engine's message set is its own
`docs/INTERFACE.md`; this note is only what Roda does.

Built 16 Dec 2026 in `src/Roda.Common/Garrio` (`GarrioClient`, `GarrioOptions`), tests in
`src/Roda.Settings.Tests/GarrioClientTests.cs`. The first SoMe window uses it (see "The first SoMe window" below).

Names (the owner, 21 Dec 2026): SoMe is the room, where Garrio and other utilities live; Garrio is the interface, and the
chat window is titled so; the engine is libpurple. "SoMe" names only the room, never a function: whatever opens or
mentions the chats says Garrio (the owner, 23 Dec 2026). "The engine" below is the Spoke-Garrio program that carries it.

## The pipe
- Name `Garrio.<SessionId>` (`GarrioOptions.DefaultPipeName`, one constant; Roda's own pipes are `<Name>.<SessionId>`; the
  name is not decided by the owner). Roda passes it to the engine in the environment variable `GARRIO_PIPE`.
- The engine serves `\\.\pipe\<name>`, owner and SYSTEM only, one client at a time, and keeps running when the client
  leaves. The client opens it with `PipeOptions.CurrentUserOnly`.
- One JSON object per line, UTF-8. Commands go as `{"cmd": ..., fields}`; every line from the engine with an `"event"` field
  is raised as `EventReceived(name, body)`. Unknown events and fields are ignored by the client (INTERFACE.md, section 5).
  The engine sends `{"event":"ready"}` to every client that connects. Events sent while no client is connected are
  dropped, so a room that wants a conversation's past reads the history (`history_read`), not the pipe.

## Start or find (`GarrioClient.Start`)
1. Try to connect (300 ms). Connected: this is the engine.
2. Else, if the engine program is there and the one Roda started earlier is not still running, start it with
   `GARRIO_PIPE` set, no window (`CreateNoWindow`), and poll for the pipe for as long as the program runs.
3. If the program exits with code 3 the pipe name is taken: another engine runs, so keep connecting to that one, for up
   to `StartTimeout` (20 s) after the start. Any other exit code, or no pipe in time: state `Failed`.
4. No program where Roda looks and no engine running: state `Missing`.
5. When the pipe drops (the engine ended), go round again at once; after `Missing` or `Failed`, again
   every 10 s. Roda never starts a second engine: the engine itself refuses a second one on a name (exit 3).
6. `Dispose` ends the client only. The engine keeps running. "Turn chats off" disposes the client, then sends `quit`, so
   that nothing starts it again until "Turn chats on" or SoMe is next opened.

## The Spoke rule (greying out)
`GarrioClient.IsAvailable` is true only while connected; `Reason` is the line to show on a greyed item ("Garrio is not
installed", "Garrio is starting", "Garrio did not start"); `StateChanged` tells a window to redraw. Roda works without
the engine; what needs it greys out (ROADMAP section 5, 2628A "Get it..." belongs to a greyed item). No item in Roda
needs it yet, so nothing is greyed yet.

Garrio is opened from the Programs menu and from the launcher ("Open your chats"; 27 Dec 2026), not from the Roda menu. A menu
line for it is greyed this way (16 Dec 2026), and "Get Spoke-Garrio..." sits under it while the
engine is not on the PC (3251A); it opens the Spokes page at Garrio and starts the Add. The manager's row is `garrio` in
`spokes.json`: releases of `Erlbon/Spoke-Garrio-releases` (public; the engine's own repository stays private, 3250B), the
zip `Spoke-Garrio-<version>-win-x64.zip` with `garrio-host.exe` and its DLLs at the top, SHA256SUMS, `part.json` and the
source zip. Update and Remove while the engine runs: the manager asks, ends Roda's client, sends `quit` on a connection of
its own and waits for the pipe to go (3253A, `GarrioClient.QuitEngineAsync`); nothing restarts the engine until SoMe is
opened. `QuitEngineAsync` was run against the real engine of release v0.1.0 on 16 Dec 2026 (pipe gone after 0.1 s); the
manager's Add of that release was refused because its SHA256SUMS did not list `part.json` (every file the manager
downloads must be listed). The licence line on the Spokes page says GPL-2.0-or-later for the engine and GPL-3.0 for the
package, whose WhatsApp plugin carries libsignal (GPL-3.0), as the engine's maker reported.

## Secrets and the history key (3111B, 3112B; built interim 16 Dec 2026, UI 3230A-3239B)
**Decided** (the owner, 15 Dec 2026, decision page "Garrio engine"):
- 3111B: secrets are kept in Windows credential storage, per user; never in a settings file.
- 3112B: history is stored locally as csv.zip archives, encrypted with a key the user makes ("with an encryption key the
  user needs to make, which can be stored in windows credential storage"). Later the same day: "set your password to blank
  to have your archive unencrypted": a blank key is an opt-in, after a warning and an explicit confirm, never by accident.

**Later, 16 Dec 2026 (the owner):** "We need the Spoke-Ego for secrets and credentials to do everything proper." Spoke-Ego,
the identity store (ROADMAP section 3z: decided 9 Dec 2026, no cards, not built), is to hold secrets and the history key in
the end. Until it exists, Roda holds them itself, **interim**, in Windows Credential Manager. Ego replaces this when it is
built.

**The engine stores nothing** (INTERFACE.md sections 2, 3 and 5), except a sign-in that a service renewed (Teams, Discord,
Messenger, Instagram): decided 30 Dec 2026, because one renewed while Roda was closed was lost if the engine then ended. The
engine writes it to disk, encrypted for this Windows user, and gives the copy's number in `password_changed` (`copy`). Once
the client has stored it, it sends `password_kept` (`account`, `copy`) and the engine deletes its copy. When Roda cannot store
it, the copy stays and signs in after a restart, so Roda does not warn. Any other secret or the history key comes over the pipe and lives in
the engine's memory only: `add_account.secret`, `set_password.password`, `history_open.password`, and `history_open.confirm_plain` for a blank
password. The engine opens history only when a client sends `history_open`; until then its rows wait in memory and are lost
if it ends first.

**Roda's interim holder** (`src/Roda.Common/Garrio`, built 16 Dec 2026):
- `WindowsCredentials` reads, writes and deletes generic Windows credentials (current user, kept on this PC only). A secret
  is never logged, never in a settings file and never in an exception message. `GarrioSecrets` names them:
  `Roda/Garrio/history-key`, `Roda/Garrio/history-plain-confirmed` (the recorded confirm for unencrypted history) and
  `Roda/Garrio/account/<protocol>/<name>`.
- After every `ready` (each connect, reconnects too) the client calls `OpenHistory()`: key stored: `history_open` with it;
  no key but the confirm recorded: `history_open` with a blank password and `confirm_plain`; neither: `history_close` is
  sent, because the engine can still be open from before, and `HistoryState` is `KeyNeeded`. The room calls `OpenHistory()` again after the user makes, changes or forgets the key.
  A blank key never opens history without the recorded confirm.
- `GarrioClient.HistoryState` (`HistoryStateChanged`): `Unknown` (not connected), `KeyNeeded` ("history key needed"),
  `OpenEncrypted`, `OpenPlain`, `WrongKey` ("history closed: wrong key": the engine's error "history closed, rows kept in
  memory: ..." ending in "password provided", the archive left untouched, new rows waiting in memory until the right key
  is sent), `Unreadable` (the same error for any other reason: a damaged archive with engine 0.1.2, or one in use). A newer
  engine renames a damaged archive, keeps history open and sends an `error`, which the room shows. A connected client
  sends the key again when the user makes or changes it. When it is forgotten, or when Spoke-Ego takes back the
  permission for it, the client sends `history_close`. An engine whose `ready` has no `history_close:true` does not have
  that command: it keeps history open until it restarts.
- A key that the user has just made is sent with `new_key:true` until the engine has opened history with it. Saved chats that
  are locked with another key are then moved whole to `history-locked/<time>` in Garrio's data folder, and a new history
  starts. A key typed in "Enter the history key" is never new, so a mistyped one moves nothing.
- Account passwords (19 Dec 2026): `AddAccount` stores a password typed in the Add form and sends it in `secret`. The
  engine asks with `password_needed` (`account`, `protocol`, `name`, and `error` when the last one was rejected). Without
  `error` and with a stored password the client answers `set_password` itself; otherwise the room shows "Needs its
  password" or "The password was not accepted" with a "Password..." button, and what is typed is stored and sent.
  Removing the account forgets it. Run in the test VM with IRC against a server inside the VM.
- Other login questions (19 Dec 2026): the engine's `prompt` (`title`, `subtitle`, `fields`) names no account, so it shows
  above whichever tab is open with an "Answer..." button; the window draws the fields and sends `prompt_answer` with the
  values, or `cancel`. What is typed is sent and not stored. `prompt_closed` takes it away. No protocol in the build asks
  one; tried in the test VM with a test plugin.
- WhatsApp linking (19 Dec 2026): the engine's `qr` (`title`, `description`, `text`, `alt`) names no account, so the room
  gives it to the last unconnected WhatsApp account: "Waiting to be linked to your phone" with a window that draws
  `text` as a QR code and `alt` as the code to type. It opens by itself when SoMe is open (21 Dec 2026); after Close it is
  behind "Show code...". The plugin (c24f36a) shows one code per sign-in and never a
  fresh one, so "New code" sends `disable_account`, then `enable_account`. The account is its phone number: the Add form
  asks for it instead of a name and sends it as the setting `e164_phone_number`, without which the plugin cannot sign in.
  Run in the test VM with a stand-in engine, not with WhatsApp.

**Decided 30 Dec 2026 (the owner: "all four, with the key in Spoke-Ego"):**
- **The first history key.** Where nobody ever made a key or chose none, `OpenHistory()` makes one while Spoke-Ego is connected
  (`MakeFirstHistoryKey`). An alert asks the user to copy it until they say they have ("Show the key..."). Without Ego the
  user is asked for a key, as before.
- **The key to the login files.** An engine whose `ready` has `logins` encrypts the login files of WhatsApp, Messenger and
  Instagram. Roda makes that key (`garrio/login-key`) only when Ego is connected and no file is encrypted yet, and sends it
  as `login_key` after every `ready` and when Ego connects. While the files are `locked` and Ego does not give the key, the
  accounts wait and a yellow alert says so. When there is no key, or another one, a red alert has "Sign in again...": after a
  confirm, Roda makes a new key and sends it with `fresh`, and the engine puts the locked files aside.
- **Older WhatsApp messages.** With `older` in `ready`, a WhatsApp chat has "Load older messages" above its oldest line, once
  the saved months are read.
- **Disappearing messages.** `message_expired` takes the line off the screen. The engine takes it out of the history.

**The UI** (decided 16 Dec 2026, cards 3230A-3239B, every answer the page's recommendation; built the same day, not run
live). Where: a "Chat history" tab in Roda's Settings (`SettingsHistoryKeyPanel.cs`), desktop build only. It needs no
engine: it only changes Credential Manager. The windows are `HistoryKeyWindow.cs`; the rules and the words are
`Roda.Common.Garrio.HistoryKeyRules`.
1. Make the key (3232C, 3233B, 3234B): typed twice, or "Make one for me" (32 random symbols in groups of four, shown with a
   Copy button); at least 10 characters, no other rule; a strength hint that never blocks; the notice that a lost key cannot
   be recovered, with a tick before "Make key" works. A link in this window leads to the blank key.
2. Change the key (3235A): old key typed (checked against the key Roda holds, `GarrioSecrets.ChangeHistoryKey`), new key as
   above, a warning and a tick: the engine cannot re-encrypt an archive yet, so a new key opens only new archives and the
   old ones stay closed on disk. Not checked against the real engine: which archives count as "new" (a day's archive may
   still be under the old key and show "wrong key" at the next message).
3. A blank key (3236A): the warning that anyone who can open the files can read the chats, a tick, and a button named
   "Keep unencrypted"; only then `ConfirmPlainHistory()`.
4. Forget the key (3238A): one confirm window that says no chats are deleted. **A second chance through Spoke-Ego** (the owner,
   27 Dec 2026): where Ego runs and the PC has Windows Hello, `ForgetHistoryKeyForNow()` lets Ego keep the key as
   `garrio/history-key-forgotten`, which only Roda can read, and only after Windows Hello. The tab then has "Open my chats
   again..." and "Delete the key for good...", and "Make a key..." first offers the old key back; the old key is deleted once a new one is stored. Elsewhere forgetting is
   final (`ForgetHistoryKey()`), and the window says so. "Change key..." has "I do not remember the old key", which fills it in
   after Windows Hello.
5. State words (3239B), from `HistoryKeyRules.Describe`: "No history key yet", "History closed: wrong key", "History open,
   encrypted", "History open, unencrypted", each with a sentence on what it means. With no engine connected the tab says
   only what Roda holds ("History key set", "Garrio is not running...").
6. Alerts in the status panel (3231B, 3237A), `GarrioHistoryAlerts` in Roda.ActionCentre: yellow "Chat history is not being
   saved" (Make a key..., Later) and red "Chat history is closed: wrong key" (Enter the key..., Forget key...) or "...: a saved file could not be read" (no button).
   `SomeRoomHost` attaches them to its client when SoMe is first opened; `GarrioClient` listens to
   `GarrioSecrets.HistoryChanged` itself.

**What Garrio will need from Spoke-Ego** (requirements for Ego's future design; **not designed**):
1. Give a named secret (an account's, or the history key) to a named client or part, under a grant, at the moment it is
   needed (after every engine `ready`, reconnects included), and never to another part.
2. Store the history key, and the user's recorded confirm for unencrypted history. The holder records that confirm; the
   client never guesses it from an empty key.
3. Tell Garrio when a grant is revoked, so Garrio forgets the secret it holds in memory.
4. Keep these out of `settings.json`, the logs and the control channel, as section 3z already says.
5. Garrio must still run when Ego is missing: with no holder there is no key, history stays closed and the room says so.

**Known gaps:**
- Changing the key needs the old key, because the engine cannot re-encrypt archives yet (an engine gap).
- With an engine whose `ready` has no `logins`, the login files are not encrypted (INTERFACE.md section 6b).
- A wrong key is not seen at `history_open`: the engine reads an existing archive only when it has rows to add, so
  `history_open` answers `ok:true` (state `OpenEncrypted`) and the "history closed" error comes with the first flush, a
  few seconds after the first message (found by a test on 16 Dec 2026; for the engine session to know).
- Any program running as the user can read Credential Manager (ROADMAP section 3z says the same of Windows' store); this
  interim holder does not check which program asks.

## The first SoMe window (cards 3240A-3247B, the owner, 16 Dec 2026; built the same day, not run live)
Answers: 3240A a window (not a room on a whole screen), 3241A conversations grouped by account, 3242A the menu line greys with
the reason, 3243A an Add account dialog from the engine's protocol list, 3244A a dropped account shows the engine's own words
and no pairing screen, 3245A a strip over the messages only for a closed history (and a quiet line for an unencrypted one),
3246A unread counts in the window only, 3247B the conversation list lives for the session only.

Changed on 19 Dec 2026 (the owner): a tab per service, so that work chats (Teams, Slack) stay apart from private ones
(Discord, WhatsApp, Facebook); this changes 3241A. And the roadmap's "list existing conversations": the engine now keeps
its chat list and tells it after every `ready`, so the list is no longer for the session only (3247B).

Code: the rules are in `Roda.Common/Garrio/SomeRoomModel.cs` (no window code; tested in `SomeRoomModelTests`), the window in
`src/Roda/SomeWindow.xaml(.cs)`, the one client and model for the whole run in `SomeRoomHost.cs`, the menu line is
`OpenSomeRoomCommand` (run by the launcher's "Open your chats", and by the Start menu shortcut `GarrioShortcut` through `GarrioSignal`). A command may implement `IRodaCommandGreyed` to grey its menu line
with a reason beside it. The client starts when SoMe is first opened, not with Roda (the owner, 16 Dec 2026, 3B: resource-light, services
are not started before they are needed). Before that, the menu line only checks that the engine's program or its pipe exists
(two file checks) and greys with "Garrio is not installed" when neither does; after the first open it follows the engine's state.
Desktop build only: RodaPE does not carry the window.

What the model does with the engine's messages, and where INTERFACE.md leaves it guessing (so the limits are Roda's):
- `conversation`, `message`, `contacts` and `sent` name their `account` (19 Dec 2026), and a chat is known by account and
  id. Engine 0.1.0 names none: there a chat Roda opened (`open_dm`) belongs to the account it was opened for, a chat a
  protocol makes itself goes to the only account, else the first connected one, and contacts go to the last connected
  account that has none.
- Tabs show from two services up. A tab has its service's accounts, chats, unread count and attention dot, and keeps the
  chat that was open in it; "New chat" lists only that service's contacts. Two accounts on one service share a tab.
- The Add form also shows the service's own settings from `protocols`, the advanced ones behind a tick box, and sends only
  what was changed. `require-password` and `e164_phone_number` are not asked: the password field and the phone number set
  them.
- A message carries `id`, `time` and `attachments`; history rows carry `id` and `attachments`, which is how a row already
  on screen is recognised. An attachment shows its name and size; a file on this PC's own drives gets "Show in folder", an
  http(s) address "Open link". Nothing a sender names is run or fetched by Roda, and a network share is not even looked at.
- A file the engine keeps itself (`stored`) gets "Show in folder" while the history is open: Roda sends `open_attachment`
  and shows the copy the engine answers with (`attachment`).
- A `conversation` event for a chat already listed updates its title. `conversation_removed` moves the chat's lines and
  unread count to `replaced_by`.
- A sent line shows at once; the engine's `message` with `own: true` and the same text is taken as that line, not shown twice.
  The engine answers each `send` with one `sent`, taken in order per chat; `ok: false` marks the line "not sent" with
  the reason in `text`. When that says "only a part was sent", the line keeps only the files that did not go. Roda does not
  send again in a chat until the answer has come.
- A `message` with `old: true` (WhatsApp history, sent after a device is linked) is put in by its time and is neither unread
  nor marked read.
- Unread counts messages from others that arrive while the conversation is not open in the window; it is lost at restart.
- With the history open, the newest month is read (`history_months`, `history_read`) and put before this session's lines.
  Scrolling up reads the older ones, one at a time; each `history_read` is followed by a `history_months`, whose answer
  shows that the read is over, also when it failed. Of rows without an `id`,
  rows at or after the first line shown this session are dropped, because the engine may have flushed them already.
- "Try again" on a dropped account sends `enable_account` (engine command built 16 Dec 2026; checked with the Demo protocol
  only, by an engine test that disables and enables an account; not with WhatsApp).
- A new connection (`ready`) empties the accounts and conversations: engine 0.1.0 does not report the ones it already has.
  A newer engine that keeps accounts sends them again after `ready` (run in the test VM on 19 Dec 2026 with an unreleased
  Spoke-Garrio build: a Demo account survived a restart of the PC, and stayed gone after Remove).
- Accounts has a Remove for each account (19 Dec 2026). It sends `disable_account`, then `remove_account`, which 0.1.0 does
  not know.
- WhatsApp only, with an engine newer than 0.1.0.1, which Roda knows by the `send_receipts` setting in `protocols` (cards 3940B-3949A, 21 Dec 2026; checked against made-up events, not run
  with an engine): `send` with `files` and `reply_to`; `receipt` as "Read" or "Delivered" under your newest; `mark_read` for a
  chat opened with the window in front; `watch` and `typing` only while the window is in front with a chat open; `presence`
  and `typing` under the chat's name; `avatar` pictures; `groups`, `members` and `join`; `logout` and "Link again...".
  With the account's `send_receipts` off, `mark_read` tells only your own devices (Spoke-Garrio 3686c3f).
- Discord (23 Dec 2026; checked against made-up events, not run with an engine): `message_changed` puts an edit, a link's
  preview or new reaction counts on the message already shown, and is never a new message. `refresh` is sent when a Discord
  chat is opened or its account connects, after the saved lines are read; an engine that does not know it answers an error
  that is not shown. An opened chat's id is `garrio-dm-` and the contact's id, which is how a room is known in both lists.
  A room ticked under "Choose rooms..." is opened with `open_dm` without being shown, so that its messages arrive. The
  ticks are kept in `garrio-list.json`; an unticked room's messages still arrive and are saved, but are not counted.
- Reactions and edits (29 Dec 2026; checked against made-up events, not run with an engine): `react` and `edit` are offered only when
  `ready` says `react_edit`. WhatsApp, Messenger and Instagram tell of each as a `message` with `reacts_to` or `edits`: it goes into
  the message it is about when that one is loaded, and counts as nothing unread; else it stands as a line until history brings that
  message. The seventh column of a saved row says the same. The limits (WhatsApp 20 minutes, Messenger and Instagram 15) are in
  `SomeRoomModel.CanEdit`; the services have the last word, and a refusal is shown.
- The strip's "History key..." button opens the key window (Enter after a wrong key, else Make).

## Developer setting
The engine's libpurple DLLs are not packaged, so the engine's program and variables come from `garrio-dev.json` in
Roda's data folder (`GarrioOptions.Load`):

    { "exe": "<path to garrio-host.exe>", "pipe": "Garrio.dev", "env": { "PATH": "<libpurple bin>;<MSYS2 ucrt64 bin>;%PATH%",
      "GSETTINGS_BACKEND": "memory", "GSETTINGS_SCHEMA_DIR": "...", "PURPLE_PLUGINS_SKIP": "1", "PURPLE_PLUGIN_PATH": "...",
      "GARRIO_DATA_DIR": "..." } }

Without the file the program is `Spokes\Garrio\garrio-host.exe` in the Roda folder. The file holds paths of the developer's
own PC and is never committed.

## Tests
`GarrioClientTests` starts the real engine through the Demo protocol (add_account, open_dm, send, the echo comes back),
checks the engine stays after the client leaves and is found again, that a new client connects to a running engine
without starting another, and that after `quit` the client starts an engine again. The history tests use a credential
prefix of their own per test (`Roda/Garrio/test-<guid>`, deleted afterwards, the real credentials are never read): a stored
key opens encrypted history and a message reads back with `history_read`; no key leaves history closed (`KeyNeeded`, no
archive written); a wrong key gives `WrongKey` and the archive stays byte for byte the same; a blank key opens plain
history only after `ConfirmPlainHistory()`. `WindowsCredentialsTests` (no engine needed) writes, reads and deletes a test
credential. The engine tests run only when
`RODA_TEST_GARRIO_HOST`, `RODA_TEST_GARRIO_PREFIX`, `RODA_TEST_GARRIO_MSYS2` and `RODA_TEST_GARRIO_PLUGINS` are set (see
the top of the file) and are skipped otherwise. The engine is a console program started with no window; the tests open no
Roda window.

## Not built, or not checked
- Packaging the engine and its DLLs into the release zip (Spoke-Garrio's side). The `spokes.json` entry is done (3250B).
- Changing or forgetting the key live, the history alerts, account passwords with a real IRC service (only a test server was used), and Spoke-Ego as the
  final holder (section above).
- That the engine outlives Roda when Roda itself runs inside a job object that is closed: a child of Roda stays in
  whatever job Roda is in. Not checked (the tests end the engine with `quit`, and Roda was not run).
- A connection from another user account, and a Roda in another session (the pipe name carries the session id).
- Run live on 19 Dec 2026 (test VM, release 0.1.0, Demo protocol only): install, chat, making a key and reading history
  back. Later that day, with an unreleased engine: IRC sign-in with a password against a test server. WhatsApp has not been run
  from Roda, so neither has the linking code.
