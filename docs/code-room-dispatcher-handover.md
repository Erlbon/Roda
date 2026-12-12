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

## Design (proposed by Claude; the choices were answered on 11 Dec 2026, cards 2750-2755, see below)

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

## Quota measurement for card 2751A (12 Dec 2026, 00:02 to 00:08; Windows 11 x64, Claude Code 2.1.303)

Read-only: no credential file opened, no API call, no change to the user settings (the test used a separate settings file passed with `--settings`).

- **No command line route.** `claude` has no usage or quota command (agents, attach, auth, auto-mode, doctor, gateway, import, install, logs, mcp, plugin).
- **The app's own file `plan-usage-history.json`** (in the Claude app's data folder): 107 samples, 11 Nov to 11 Dec 2026, each with the five-hour and seven-day percent (fields `fh` and `sd`; the reading is ours, not documented). No reset times, no per-model figure, sampled rarely (last write 11 Dec 12:22). Stale, not live.
- **The app's `get_usage` session tool** gives the 5-hour, weekly and per-model weekly limits with percent and reset time, live, but only to a session running inside the app.
- **A status-line script gets the numbers, but only in an interactive terminal `claude`.** Measured: the script ran twice in a terminal session (Haiku, one prompt) and received `rate_limits.five_hour` and `rate_limits.seven_day`, each with `used_percentage` and `resets_at` (Unix seconds); no per-model weekly field. It did NOT run in print mode (`claude -p`) or in a Code-tab session started after the setting was added. The documented side (read by an agent from the Claude Code docs, not re-read by us): https://code.claude.com/docs/en/statusline.
- **Two accounts.** The terminal `claude` was signed in to a Max plan; the app's tool reports a Team plan. At 00:07 the terminal feed said 5-hour 45% and weekly 27%; at 00:08 the app said 5-hour 10% and weekly 58%, with other reset times. A status-line feed therefore shows the quota of the account the `claude` command uses, which is not necessarily the account the Code tab uses.
- **Not done, not recommended:** reading usage with the OAuth token from the credentials file (undocumented, handles a credential).
- **Answered for 2751A (Erlend, 12 Dec 2026, about 00:10, option A):** the strip shows the terminal account (Max), labelled "Claude Code CLI (Max)", filled from the status-line file with the file's age shown. The Team account (the app's) can be added later. Why A was recommended: the dispatcher starts jobs with `claude.exe` from the scheduler, so jobs run on the terminal account, and quota limits on jobs (2752B) apply to it; it is also the only feed a program outside the app can read. Consequences to build for: the feed needs a `statusLine` entry in the user settings and is fresh only while an interactive terminal `claude` session runs, so the strip must show the age and never a guessed number; no per-model weekly figure on this route. The script used for the measurement is `docs/code-room-dispatcher-prototype/statusline-dump.ps1` (writes its stdin JSON to a file next to itself and prints nothing).

## Decided (11 Dec 2026, 23:4x; ROADMAP section 3ah, cards 2750-2755), not built

- **Before the cards (his words and rules):** a test dispatcher first (done); the dispatcher serves all AI agents; the Code room shows the 5-hour and weekly quotas.
- **Erlend answered all six cards as recommended:** 2750A, 2751A, 2752B, 2753A, 2754B, 2755A.
  1. 2750A: the dispatcher's code lives inside Spoke-Struo. The repo was made on 12 Dec 2026 (github.com/Erlbon/Spoke-Struo, Apache 2.0, public), with the test scripts copied from `docs/code-room-dispatcher-prototype` and a design note; this folder's copy stays as the record of the test.
  2. 2751A: measure first what a program outside the Claude app can read of the quotas; build the strip after, from what works; "unknown" until then.
  3. 2752B: a job may carry a quota limit; jobs without one start as today.
  4. 2753A: Claude Code gets the first adapter; other agents run as plain commands for now.
  5. 2754B: an agent prompt job waits for his OK (Allow) in the Code room; scripts start on their own.
  6. 2755A: the scheduled task runs only while the user is logged on.
- **Built since (12 Dec 2026, in Spoke-Struo; the Roda copy of the prototype stays as the record of the test):** the Spoke-Struo repo (2750A); the Claude Code adapter (2753A: command line, answer, quota file from the status-line feed) and the dispatcher's Allow gate with `allow-job.ps1` (the start of 2754B), tested with a stand-in for claude, 41 checks, not run with a real prompt. The quota measurement is done (2751A).
- **Built 12 Dec 2026 (Roda):** the quota strip on the Code room's bar (2751A, his pick "A, on the bar"): `src/Roda.Ai/ClaudeQuota.cs` (reads the quota file the adapter writes), `src/Roda.FeatureDesktops/QuotaStrip.cs` (draws it), tests in `Roda.Ai.Tests` and `Roda.FeatureDesktops.Tests`. A real `claude -p` job ran once through the adapter (a Haiku "ok", his yes). Not seen yet: the strip in a running Roda, and the status line feeding the file from a live terminal (the `statusLine` entry is not in the user settings, so the strip says "Quota unknown").
- **Built 12 Dec 2026 (Roda), the Jobs list (2754B, his pick "A, Jobs button"):** a Jobs button on the Code room's bar, left of the quota strip, with an amber badge for jobs waiting for Allow; a click opens the list (waiting, queued, running, done today) with Allow and Cancel buttons, and a line saying whether the dispatcher ran in the last 3 minutes. `src/Roda.Ai/JobQueue.cs` (reads the dispatcher folder, Allow, Cancel), `src/Roda.FeatureDesktops/JobsButton.cs` (draws it), tests in `Roda.Ai.Tests`. It needs Spoke-Struo's data folder `%USERPROFILE%\.spoke-struo\dispatcher` (Spoke-Struo PR 3, with `cancel-job.ps1`). Not seen yet in a running Roda (that needs a build with the list). **Tested from Task Scheduler (12 Dec 2026, 20:26 to 20:29, his yes):** `install.ps1` registered the task `AgentDispatcherTest` (it runs `dispatcher.ps1` from the Spoke-Struo checkout in the scratch folder, so it needs that checkout to stay); a Haiku job waited for Allow through the scheduler's tick, was allowed with `allow-job.ps1`, started by the next tick and ended `done`, answer "ok", about 0.0055 US dollars. The task is left installed; remove it with Spoke-Struo's `uninstall.ps1`.
- **Built 12 Dec 2026, quota limits on jobs (2752B, his "Yes, quota limits"):** in Spoke-Struo, `dispatcher/quota-limit.ps1` and `enqueue-claude.ps1 -MaxFiveHourPercent / -MaxWeekPercent / -WaitForFiveHourReset`: a limited job starts only on a fresh quota reading (not older than an hour, window not reset since it was written); no file, an old file or a reset window means "unknown" and the job is held, with the reason in its file (`quotaHold`). Exactly at the limit may start. In Roda, `JobQueue.cs` reads `quotaLimit` and `quotaHold` and the Jobs list shows "Limit: ..." and "Held: ...". Tested in both repositories. The `statusLine` entry was added to the user settings on 12 Dec 2026 at his yes (backup of the old settings in the scratch folder `statusline-setup`); the command was tested with sample input, and no real terminal reading has been seen yet, so until one arrives every limited job is held as "no quota reading yet".
- **Built 12 Dec 2026, the New job form (his "Yes, build it"; allow choice "A"):** in the Jobs list, a "New job" button opens a form in the list's place: tool (Claude Code CLI, with its quota beside it), model (Default, Haiku, Sonnet, Opus as radio buttons), name, prompt, work folder (a typed path; no Browse button, because a folder dialog would close the list), start (next check, after a clock time, when a file appears), quota limit (none, not while the 5-hour limit is above N%, wait for the reset, plus "also not while the week is above N%"), and the box "Allow it to start (no second OK)", ticked by default: ticked, the file already carries `allowedAt`; unticked, the job waits for Allow. `JobQueue.Enqueue` writes the same file `enqueue-claude.ps1` does (agent `claude-code`, command `claude`, the arguments `-p --output-format json [--model m]`, the prompt as `stdin`); `JobQueue.Validate` is the form's check. A clock time means the next time the clock shows it (tomorrow when it has passed today). Tested in `JobQueueTests` (round trip through the list, the file's shape, the checks) and by a scratch harness that rendered the form and clicked through it. Not seen in a running Roda, and typing into the list's text boxes has not been tried there (the list is a popup).
- **Not built:** the dispatcher proper (the test version runs and is scheduled), a Browse button for the work folder, other tools than Claude Code in the Tool row (Gemini and Antigravity wait for an adapter), the Jobs list's whole-answer view in a WebView2 pane.
- **Question numbers:** 2750-2759 are claimed in `docs/action-centre-handover.md`; 2756-2759 are unused.

## Recommended next steps for the next instance

1. Ask Erlend to close the app once for the closed-app proof, or accept the measurement as it stands.
2. One real headless test: a tiny prompt through `claude -p` as a queued job (tell him the quota cost first).
3. 2751A: measured and answered (A, section above); the strip is built after the Claude Code adapter (2753A) exists.
4. Numbers 2750-2759 are claimed. The Spoke-Struo repo exists (2750A). The Claude Code adapter is merged in Spoke-Struo (2753A). Built since: the quota strip (2751A), the Jobs list (2754B), one real `claude -p` job. Quota limits on jobs (2752B) are built too. Still to build, order not yet decided with Erlend: the dispatcher proper and the status-line feed.

## Notes for the next instance

- Roda hooks: every commit is a full Release build and every push the tests (about 10 minutes each); run them in the
  background. Pull requests: `gh pr create --repo Erlbon/Roda`. Ask Erlend before merging.
- This repo is public: no drive paths, no private output.
- His rules: ask in plain text, one point at a time; clock times on every progress line; link every file the moment it
  exists; do not search network places.
