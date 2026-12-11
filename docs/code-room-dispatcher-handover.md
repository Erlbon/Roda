# The Code room's job dispatcher and quota indicator: handover

Written 11 Dec 2026, 15:42, by the session that built the test dispatcher. Platform of every result below: Windows 11 x64,
Windows PowerShell 5.1, a per-user scheduled task (no admin). Nothing here is built into Roda yet.

## What Erlend asked for (his words, 11 Dec 2026, in order)

1. "is there absolutely NO way to have a reliable claude job dispatcher demon going?" (a watcher of his had died).
2. "I meant this as a general Claude watcher, not just LiberNT".
3. "I want the test dispatcher to work in Roda, for the Code room" (the Code room is card 2530A in ROADMAP.md; the AI room
   as it becomes Code; engine Spoke-Struo).
4. "ideally, not just for Claude, but for all AI agents".
5. "the Code room also needs an indicator of the weekly and 5h quotas".
6. "Yes, build the test dispatcher first" (then the Roda card afterwards). After the test: "Remove it" (the scheduled task).
7. "Write the handover, we will pick this up at another instance."

Why it started: a thread's background watcher on his PC died when Git Bash could not start a new process, so a
finished CI build never triggered the VM tests that were meant to follow. A job that belongs to a thread ends with the
thread (see the taskbar note in ROADMAP and CLAUDE.md rule A about programs a thread starts).

## Design (proposed by Claude, agreed in outline by Erlend, no card yet)

- **Agent-neutral job:** a condition plus a command line. Claude Code, Codex, Gemini CLI or a plain script differ only in
  the command line. One small adapter file per agent later (how to start it headless, where its answer is, where its
  quota comes from). Which agents can run headless on his PC is not checked.
- **A separate dispatcher process, not inside Roda.** Roda is a shell and can be restarted or killed; a watcher inside it
  would die the same way. The dispatcher is its own program (an engine: its own process, Roda works without it), started
  by Windows Task Scheduler at logon. The Code room only shows the queue, the log and the results, and adds or cancels jobs.
- **Storage:** the queue folder lives in the user's normal profile, not under the Claude app's private AppData copy
  (a process the app starts writes to a private copy of `%LOCALAPPDATA%`; see CLAUDE.md on starting programs from a thread).
  Nothing private goes into this public repo.
- **Guard rails:** at most two jobs at once, a clock-timed log line before each job starts, no network shares.
- **Quota indicator:** one strip in the Code room: the 5-hour window, the weekly window, and the weekly per-model window
  where the agent has one, each with percent used and reset time. An agent with no known quota source shows "unknown";
  never a guessed number. Jobs may carry "do not start while the 5-hour window is above X%" or "wait for the reset".

## What the Claude app exposes (measured 11 Dec 2026, 15:31)

The app's own usage read-out (the `get_usage` tool in the session tools) returns, for a Team plan: "5-hour limit",
"Weekly, all models" and "Weekly, <model>" with `percentUsed`, `resetsAt` and `resetsIn`, plus an `extraUsage` flag, and a
per-session context window (tokens used, percent, where auto-compact starts). **Not verified:** how Roda or any
program outside the app can read these numbers (a CLI command, a status-line feed, an API). **Not verified:** the
quota sources of other agents.

## The test dispatcher: what was built and measured (11 Dec 2026, 15:33 to 15:40)

Files: `docs/code-room-dispatcher-prototype/` (scrubbed copies; no drive paths). `install.ps1` registers task
`AgentDispatcherTest` (every minute, hidden through `conhost --headless`), `dispatcher.ps1` is one tick, `runjob.ps1`
runs one job, `enqueue.ps1` adds one, `uninstall.ps1` removes the task. Folders it makes beside the scripts: `queue`,
`running`, `done`, `logs`, plus `heartbeat.txt` and `dispatcher.log`. Job conditions: `-After <time>`, `-FileExists
<path>`, `-ProcessExited <pid>`, or none.

Measured:
- The scheduler called the tick every minute, last result 0, no window flashed.
- Four queued jobs: three started at the 15:34 and 15:35 ticks without any session running them.
- `claude.exe --version` ran from the scheduler and printed "2.1.303 (Claude Code)": the agent starts outside the app.
  (No real prompt was run: that costs quota.)
- `survive.ps1` started 15:35:03 and ended 15:37:37, longer than the tick that launched it: a job outlives its tick.
- Parentage: the job's parent was the dispatcher's own runner process, whose parent (the tick) had already exited;
  I could not trace further up. The job was inside a Windows Job Object (IsProcessInJob true) and still survived.
- The task was removed again at 15:40 at Erlend's word. Nothing was committed or pushed from the scratch copy.

**Not tested:** the "closed app" proof (`tests/closed-app-proof.ps1` is due at a clock time and records whether the
Claude app is running; run `install.ps1`, enqueue it, close the app, read the file); a real headless prompt
(`claude -p`); sleep, hibernate and reboot; a job that needs a logged-off user; waking a running session when a job ends
(`SendMessage` exists only inside the app: an outside program may not be able to; the fallback is a result file the session
reads on its next turn); any other agent than Claude; any quota read from outside the app.

## Decided, not built, and open (nothing here has a question number yet)

- **Decided by Erlend (11 Dec):** a test dispatcher first (done), then the Code room card. The dispatcher serves all AI
  agents, and the Code room shows the 5-hour and weekly quotas.
- **Not built:** the Roda card and its question numbers, the Code-room queue panel, the quota strip, agent adapters,
  Spoke-Struo as the home of the dispatcher.
- **Open, Erlend's to decide (put them on a decision page, his rule for two or more choices):**
  1. Where the dispatcher code lives: its own Spoke-Struo repo (his rule: engines get repos of their own), or a folder here first.
  2. Where Roda reads the Claude quota from (needs a measurement first: what an outside program can read).
  3. Whether jobs wait on quota (a quota-aware scheduler) or the strip only shows it.
  4. Which agents get an adapter first, and whether the dispatcher may start a real agent prompt.
  5. Task Scheduler "only when logged on" (what the test used) against "whether logged on or not" (needs his password stored).

## Recommended next steps for the next instance

1. Ask Erlend to close the app once for the closed-app proof, or accept the measurement as it stands.
2. One real headless test: a tiny prompt through `claude -p` as a queued job (tell him the quota cost first).
3. Measure how a program outside the app can read the quota; only then write the card.
4. Claim question numbers in `docs/action-centre-handover.md` (section "Threads: write your claim here before you use a
   number") and write the Code-room card: queue panel, quota strip, adapters, the five open choices above.

## Notes for the next instance

- Roda hooks: every commit is a full Release build and every push the tests (about 10 minutes each); run them in the
  background. Pull requests: `gh pr create --repo Erlbon/Roda`. Ask Erlend before merging.
- This repo is public: no drive paths, no private output.
- His rules: ask in plain text, one point at a time; clock times on every progress line; link every file the moment it
  exists; do not search network places.
