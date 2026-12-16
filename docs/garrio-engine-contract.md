# Roda and the Garrio engine: Roda's side of the contract

Decision 3110B (Erlend, 15 Dec 2026): Roda starts the chat engine if it is not running and finds the running one again;
the engine survives a Roda restart and ends at logoff or on "Stop Garrio". The engine is Spoke-Garrio, a program of its
own (private repository, GPL-2.0-or-later, built on libpurple 3). Roda is Apache 2.0 and talks to it over a named pipe; it
never links, copies or includes it, and Spoke-Garrio is not a submodule of Roda. The engine's message set is its own
`docs/INTERFACE.md`; this note is only what Roda does.

Built 16 Dec 2026 in `src/Roda.Common/Garrio` (`GarrioClient`, `GarrioOptions`), tests in
`src/Roda.Settings.Tests/GarrioClientTests.cs`. There is no "Room - SoMe" code in Roda yet: the client is a library the
room will use, and nothing in the menus or bars uses it so far.

## The pipe
- Name `Garrio.<SessionId>` (`GarrioOptions.DefaultPipeName`, one constant; Roda's own pipes are `<Name>.<SessionId>`; the
  name is not decided by Erlend). Roda passes it to the engine in the environment variable `GARRIO_PIPE`.
- The engine serves `\\.\pipe\<name>`, owner and SYSTEM only, one client at a time, and keeps running when the client
  leaves. The client opens it with `PipeOptions.CurrentUserOnly`.
- One JSON object per line, UTF-8. Commands go as `{"cmd": ..., fields}`; every line from the engine with an `"event"` field
  is raised as `EventReceived(name, body)`. Unknown events and fields are ignored by the client (INTERFACE.md, section 5).
  The engine sends `{"event":"ready"}` to every client that connects. Events sent while no client is connected are
  dropped, so a room that wants a conversation's past reads the history (`history_read`), not the pipe.

## Start or find (`GarrioClient.Start`)
1. Try to connect (300 ms). Connected: this is the engine.
2. Else, if the engine program is there and the one Roda started earlier is not still running, start it with
   `GARRIO_PIPE` set, no window (`CreateNoWindow`), and poll for the pipe for up to `StartTimeout` (20 s).
3. If the program exits with code 3 the pipe name is taken: another engine runs, so keep connecting to that one. Any other
   exit code, or no pipe in time: state `Failed`.
4. No program where Roda looks and no engine running: state `Missing`.
5. When the pipe drops (the engine ended, or "Stop Garrio"), go round again at once; after `Missing` or `Failed`, again
   every 10 s. Roda never starts a second engine: the engine itself refuses a second one on a name (exit 3).
6. `Dispose` ends the client only. The engine keeps running. "Stop Garrio" is the `quit` command.

## The Spoke rule (greying out)
`GarrioClient.IsAvailable` is true only while connected; `Reason` is the line to show on a greyed item ("Garrio is not
installed", "Garrio is starting", "Garrio did not start"); `StateChanged` tells a window to redraw. Roda works without
the engine; what needs it greys out (ROADMAP section 5, 2628A "Get it..." belongs to a greyed item). No item in Roda
needs it yet, so nothing is greyed yet.

## Secrets and the history key (3111B, 3112B; documented 16 Dec 2026, not built)
**Decided** (Erlend, 15 Dec 2026, decision page "Garrio engine"):
- 3111B: secrets are kept in Windows credential storage, per user; never in a settings file.
- 3112B: history is stored locally as csv.zip archives, encrypted with a key the user makes ("with an encryption key the
  user needs to make, which can be stored in windows credential storage"). Later the same day: "set your password to blank
  to have your archive unencrypted": a blank key is an opt-in, after a warning and an explicit confirm, never by accident.

**Changed 16 Dec 2026 (Erlend):** "just document it properly, and we can always go back to it later. We need the Spoke-Ego
for secrets and credentials to do everything proper." So Roda builds no credential store of its own for Garrio. The holder
of secrets and of the history key is Spoke-Ego, the identity store (ROADMAP section 3z: decided 9 Dec 2026, no cards, not
built). A Credential Manager version was built and tested on 16 Dec 2026 and then discarded unmerged (a patch is kept in
the session notes, not in the repository).

**How it works, engine side** (INTERFACE.md sections 2, 3 and 5):
- The engine never stores a secret or the history key. They come over the pipe and live in its memory only:
  `add_account.secret`, `history_open.password`, and `history_open.confirm_plain` for a blank password. Nothing is written
  to a settings file or the engine's log.
- The engine opens history only when a client sends `history_open`; until then rows wait in memory, and are lost if the
  engine ends first.

**Until Ego exists:** Garrio has no stored secret and no stored history key. `GarrioClient` sends no `history_open` by
itself, so history stays closed unless a client supplies a key at run time (the engine's own `test\history.ps1` does; Roda's tests do not use history). No
protocol needs an account secret yet (the Demo protocol needs none).

**What Garrio will need from Ego** (requirements for Ego's future design; **not designed**):
1. Give a named secret (an account's, or the history key) to a named client or part, under a grant, at the moment it is
   needed (after every engine `ready`, reconnects included), and never to another part.
2. Store the history key, and the user's recorded confirm for unencrypted history. The holder records that confirm; the
   client never guesses it from an empty key.
3. Tell Garrio when a grant is revoked, so Garrio forgets the secret it holds in memory.
4. Keep these out of `settings.json`, the logs and the control channel, as section 3z already says.
5. Garrio must still run when Ego is missing: Garrio then has no key, history stays closed and the room says so.

**What the room must offer once Ego exists** (not built; a decision for Erlend with a mockup): create the key; change it;
a blank key with the warning and the confirm; forget it; and the states "history key needed", "history closed: wrong key",
"history open, encrypted or unencrypted".

**Known gaps:**
- Changing the key needs the old key, because the engine cannot re-encrypt archives yet (an engine gap).
- The WhatsApp plugin's own session file, `whatsmeow.db` in the engine's data folder, is unencrypted and is not covered by
  any of this (INTERFACE.md section 6b).
- A wrong key is not seen at `history_open`: the engine reads an existing archive only when it has rows to add, so
  `history_open` answers `ok:true` and the "history closed, rows kept in memory" error comes with the first flush, a few
  seconds after the first message (found by a test on 16 Dec 2026; for the engine session to know).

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
without starting another, and that after `quit` the client starts an engine again. They run only when
`RODA_TEST_GARRIO_HOST`, `RODA_TEST_GARRIO_PREFIX`, `RODA_TEST_GARRIO_MSYS2` and `RODA_TEST_GARRIO_PLUGINS` are set (see
the top of the file) and are skipped otherwise. The engine is a console program started with no window; the tests open no
Roda window.

## Not built, or not checked
- Packaging the engine and its DLLs into `Spokes\Garrio` and a `spokes.json` entry (the Spoke Manager).
- Secrets (3111B) and the history key (3112B): waits for Spoke-Ego (section above).
- That the engine outlives Roda when Roda itself runs inside a job object that is closed: a child of Roda stays in
  whatever job Roda is in. Not checked (the tests end the engine with `quit`, and Roda was not run).
- A connection from another user account, and a Roda in another session (the pipe name carries the session id).
- The room, its look and its decisions.
