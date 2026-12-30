# Roda as the shell: failing gracefully, and the part that is always left

Written 12 Dec 2026. A design and a plan, not a build: no product code changes with this page. The work cards are in
`ROADMAP.md`, section 3ap (cards 2820-2854); the questions for the owner are 2810-2817 (claimed in
`action-centre-handover.md`), all answered on 12 Dec 2026.

What started it (the owner, 12 Dec 2026): the screen grabber's picker closed twice, and that one error showed a "Restart
Roda?" box for the whole shell. "We need applications to close a lot nicer than this. If it is not system threatening,
showing the message in the panel is enough", "if a screen grabber fails, why should the system panic?", and for this
page: "I want actionable tasks to make it more robust, for when we use it as a shell. It has to fail gracefully, and
there must be a minimum viable part left."

So two requirements frame everything below:

1. **Roda fails gracefully.** A fault in one part costs the user that part, for as short a time as possible, and
   nothing else.
2. **A minimum part is always left.** Whatever fails, the user can still start a program, reach their windows, sign
   out or shut down, get Explorer or Task Manager, and see what went wrong.

## Questions for the owner: answered

Each changes what Roda looks like or does for the user, so each was a choice (CLAUDE.md, "Choices, not fixes").

**Answered 12 Dec 2026: option A on all eight** (2810A to 2817A), picked by the owner from the options below, as worded
here. He chose the direction and has not seen mockups. So how the rescue panel (2810A), safe mode's line (2811A), the
mark on the panel button (2812A), the "Presenting" switch (2813A) and the developer channel's mark (2815A) are drawn
is still his choice: a decision page with mockups comes before each of those is built. The option taken is in bold.

| No | Question | Options (A was taken) |
|---|---|---|
| 2810A | **When Roda cannot stay up, what is left on the screen?** Today Explorer starts and a Windows message box says why | **A, taken: Roda's own rescue panel, drawn by the watchdog: Start Roda again, Start with extras off, Run a program, Task Manager, Explorer for now, Sign out, Restart, Shut down, Show what happened; Explorer starts by itself after half a minute with no choice made.** **B** As today: Explorer by itself and a message. **C** The rescue panel only; Explorer is a button and never starts by itself |
| 2811A | **What does safe mode (Roda with its extras off) look like?** | **A, taken: Roda's own two bars as usual, the extras missing, and one plain line on the menu bar ("Extras are off") that opens "Start everything again" and "Show what happened".** **B** A look of its own that cannot be taken for the normal Roda (one bar, no theme). **C** No safe mode: straight from a second failure to 2810 |
| 2812A | **What does an error in a part say, and may it interrupt?** Today the alert carries the technical message; an alert with do not disturb off only sits in a closed panel, and nothing on the menu bar shows that one is waiting | **A, taken: one plain sentence and a button ("The screen grabber stopped and is ready again", "Show what happened"); the technical text only behind the button. A waiting alert puts a mark on the panel button. "Switched off" and "Roda started again" count as urgent, so they pass the manual do not disturb.** **B** As A, but nothing passes do not disturb. **C** As today |
| 2813A | **While the screen is shared or presented, what happens to alerts?** Roda has the switch (`SetScreenSharing`) but nothing turns it on | **A, taken: Roda holds the text by itself when Windows reports a presentation or a fullscreen program, and a "Presenting" switch in the panel does it by hand; only the mark on the panel button shows.** **B** Only the switch by hand. **C** Leave it |
| 2814A | **Roda fell back to Explorer at the last two sign-ins. What happens at the third?** Today Roda tries again every time | **A, taken: Roda starts with its extras off and says so (2811A).** **B** The watchdog asks first: "Try Roda" or "Use Explorer". **C** As today |
| 2815A | **The developer channel, while it is on.** Any program running as the user can then read the log, take pictures of the screen and change settings through it | **A, taken: a mark on the menu bar while it is on, and it is off again at the next start unless "Keep on" is ticked.** **B** The mark only. **C** As today |
| 2816A | **`Roda.exe /quit` (and the developer channel's quit) while Roda is the shell.** Today it leaves an empty screen: no bars, no Explorer, nothing watching | **A, taken: Roda ends and the rescue panel of 2810A takes its place.** **B** Refused while Roda is the shell ("Roda is the shell here; sign out instead"). **C** Roda ends and Explorer starts |
| 2817A | **RodaPE.** It keeps its own bars unless a card says otherwise. Do the watchdog, the ladder and safe mode go into RodaPE too? There Roda runs as SYSTEM, has no status panel, and nothing in this repository restarts it | **A, taken: yes, the watchdog and safe mode, with Ianitor's own tools in place of Explorer as the last step; Ianitor is told.** **B** Only the fixes that are not choices (stick trust, themes). **C** Leave RodaPE as it is |

## 1. How this was made

Read on main at `6e93898c` (12 Dec 2026): `docs/design.md`, the roadmap's "Decided, not built" list, cards 482 and
934, sections 3z, 3aa and 5, `docs/vm-shell-test.md`, `docs/shell-gap-analysis.md`, and the code named in each row.
ManagedShell is a NuGet package (0.0.374) with no source in the repository, so what it does inside is inferred from
how Roda uses it.

Evidence marks: **[V]** the line was read; **[I]** inferred from the code around it, not seen happening. Nothing here
was run: the running Roda was not touched, and the `Roda-Test` VM round (`docs/vm-shell-test.md`) has never been run,
so the watchdog itself is still untested as the shell (ROADMAP section 1). A file named without its folder is in `src/Roda`, or in the folder the same row or the row above gave for it.

**In flight, not repeated here** (branch `fix/errors-in-panel`, not merged): the picker's double close is fixed in
Spoke-Fanum; an error on the UI thread that does not threaten Roda goes to the status panel and Roda carries on
(`ErrorReport`); errors on background threads, timers and `async void` are caught process-wide and told the same way;
exit codes are named (`ExitCodes`: 1 on purpose, 3 gave up, 4 restarting), so the give-up path and a restarted copy
that fails the single-instance check no longer look like an end on purpose. The cards below build on that branch.

**Who is trusted.** Windows does not separate programs that run as the same user at the same level: one of them can
already read the user's files, end Roda and edit Roda's settings. So this page does not try to defend Roda against a
program running as the user. The lines that can be held, and that the threat model checks, are these:

- from the user's rights up to administrator rights (nothing of Roda's may hand that over without a prompt the user
  understands);
- from another account on the same PC;
- from data, as opposed to programs: a file, a window title, a tray icon, a pipe message must not be able to break or
  steer the shell;
- from the rescued PC's disks into RodaPE, which runs as SYSTEM;
- from what Roda writes or shows to people who should not see it (logs, alerts, a shared screen).

A program running as the user still matters for robustness: when it can stop the shell by accident, a script or a
badly written program will.

## 2. Where Roda stands

What holds today:

- A watchdog restarts Roda after a crash and starts Explorer after a second crash within a minute; Shift at sign-in
  starts Explorer (`src/Roda/Watchdog.cs:68-93`, `:138-151`) [V].
- Settings are read with a backup and fall back to defaults; they are written to a temporary file and swapped in
  (`src/Roda.Common/SettingsFile.cs:94-117`, `:133`) [V].
- Menu-bar items and the one shell extension are each started inside a try/catch
  (`src/Roda.MenuBar/MenuBar.xaml.cs:334-350`, `src/Roda.Infrastructure/Services/ExtensionService.cs:21-34`) [V].
- Both pipes are open only to this user in this session (`PipeOptions.CurrentUserOnly`:
  `src/Roda/ControlChannel.cs:148-149`, `src/Roda/AiStateChannel.cs:212-213`) [V]. The plug-in loader that loaded any
  DLL from a folder is gone (`src/Roda/Program.cs:169-171`) [V].
- Other programs' windows are asked for their icons with a time limit, off the UI thread
  (`src/Roda.Taskbar/RodaBarNative.cs:168-172`, `src/Roda.Taskbar/RodaBar.xaml.cs:368-390`) [V].
- Engines that are programs of their own (QEMU, Aesop Fenestra, scrcpy, adb, the web engine, the search helper) are
  already outside the shell, most with time limits (`src/Roda.Machines/Phone.cs:453-456`,
  `src/Roda.Machines/AesopFenestra.cs:404-406`) [V].
- Roda's folder sets its own permissions when it makes a folder (`src/Roda.Machines/RodaDrive.cs:99-131`) [V].

What does not hold, in short (the evidence is in sections 5 and 6):

- Several ordinary ends leave **no shell and no watchdog**: a normal restart, `/quit`, a first start that cannot take
  its single-instance name.
- A **hung** Roda is never noticed.
- There is **nothing between "an error box" and "Explorer"**: no way to switch one part off, no start with the extras
  off, no memory of a slow crash loop.
- One failing bar or the desktop at start **takes the whole start down**.
- A **search helper runs with administrator rights from a folder the user's programs can write to**.
- Third-party code (shell extensions) runs **inside the shell on its UI thread**.
- Alerts can go **unseen when they matter** and **seen when they should not be**.

## 3. Inventory: Roda's parts

"Core" is what the minimum part needs (section 4). "Loses" is what the user loses while the part is stopped.
Everything runs in `Roda.exe` on the UI thread unless the row says otherwise. Desktop build; RodaPE differences are
in section 6.8.

| Part | What it does | Process, thread | Untrusted input | Native or third-party code | Loses | Core |
|---|---|---|---|---|---|---|
| Start-up and host (`src/Roda/Program.cs`, `RodaApplication.xaml.cs`) | Command-line verbs, single instance, the WPF application, the error handler | Main thread | The command line; named mutex and events any program in the session can open | .NET, WPF | Everything | Yes |
| Watchdog (`src/Roda/Watchdog.cs`) | Restarts Roda, falls back to Explorer | A second `Roda.exe`, no window; only on a sign-in start as the shell (`:71`) | Process names in the session (`:170-188`) | None | The way back after a crash | Yes |
| Menu bar (`src/Roda.MenuBar`) | Roda, Programs, Places, Machines and Settings menus; hosts the items | UI thread; about 23 background tasks | Menu text files (`MenuBar.xaml.cs:249-326`); shell folders for Places (`:553`) | Shell folders (ManagedShell) | Menus, and with them the power commands | Yes, cut down |
| Window bar (`src/Roda.Taskbar`) | One button per window, Show desktop, Window list | UI thread, 1 s timer (`RodaBar.xaml.cs:106-107`); icons on a worker | Window titles and icons of every program | ManagedShell's task list (shell hook) [I] | Reaching windows by mouse | Yes |
| Desktop (`src/Roda.DynamicDesktop`) | Wallpaper, desktop icons, overlay, info stamp | UI thread, 8 timers | Files on the desktop, pictures as wallpaper (`Desktop.xaml.cs:465-470`), right-click menus | **Shell extensions of other programs** (`Desktop.xaml.cs:223`, `DesktopIcons.xaml.cs:252`); a graphics-card DLL for temperatures (`src/Roda.InfoStamp/TempReader.cs:188-231`) | Desktop icons, wallpaper, the stamp | No |
| Tray (`src/Roda.MenuBarExtensions/SystemTray.xaml.cs`) | Other programs' tray icons and balloons | UI thread [I] | Icon, tooltip and balloon text from any program (WM_COPYDATA to ManagedShell's tray window) [I] | ManagedShell's tray | Tray icons; some programs can then only be reached by their window | No |
| Status panel and program panel (`src/Roda.ActionCentre`) | Alerts, do not disturb, timers, calendar, account, power strip, pinned programs | UI thread, 17 timers | Alert text from the pipes; window titles; the account picture | None | Alerts and the power strip | No (alerts move to a small fallback) |
| Menu-bar items (`src/Roda.MenuBarExtensions`) | Volume, network, battery, clock, keyboard layout, search box | UI thread, 12 timers, 8 `async void` | Network names, device names | Core Audio, WLAN, Windows' own | That item | Clock only |
| Hot keys (`src/Roda.Common/HotKeyManager.cs`, `src/Roda/Services/ShellHotKeyService.cs`) | Win key, Win+R, Win+D, Win+E, Win+S and the rest | UI thread | Key presses | None | Keyboard ways in | Win+R only |
| Screen grabber (`fanum.exe`, Spoke-Fanum, outside since 22 Dec 2026) | Grabs, the picker, text reading | A program of its own, the keyboard hook with it; `ScreenGrabService` on the UI thread asks it | Its messages; the pictures it gives Roda | None in Roda | Screen grabs | No |
| Speech (`enuntio.exe`, Spoke-Enuntio, 29 Dec 2026; only when the user has fetched it) | Speaking to the PC, marked text read aloud, captions of what the PC plays | A program of its own, the keyboard hook with it; `SpeechService` on the UI thread asks it | Its messages; the sound of the microphone, the sound the PC plays and the marked text stay in it | None in Roda | The microphone on the menu bar, Win+H, Win+Shift+H and Win+Ctrl+L | No |
| Search (Spoke-Indago: `src/Roda.Search.Shell` in Roda; `RodaSearchHost.exe`, `RodaFind.exe` outside) | The search boxes; the file index | The boxes on the UI thread; the index in a helper that runs **with administrator rights** from a sign-in task | Typed text; file names; the helper's answers over a pipe | None in Roda | File search | No |
| Programs (Spoke-Capio's `capio.exe` and `RodaPrograms.exe`, both outside) | Offers, installs and updates programs | Pool threads; the helper with administrator rights after a prompt | Output of winget and choco | winget, choco | Program updates | No |
| Program list (`src/Roda.AppGrabber`) | Finds installed programs and their icons | 3 own threads, 2 timers | `.lnk` files, icons of any program | Icon handlers of other programs [I] | A fresh Programs menu (the saved list still shows) | Saved list only |
| Rooms (`src/Roda.FeatureDesktops`) | Rooms, web pages, games, media | UI thread, 8 timers, window-event hooks | Web pages; other programs' windows | WebView2 (its engine is a process of its own) | Rooms | No |
| Machines, Android, Phone (`src/Roda.Machines`) | Hyper-V, QEMU, WSL, Aesop Fenestra, scrcpy | Pool threads; engines outside | Output of the engines; APK files; a phone | None in Roda | Machines and phone | No |
| Virtual desktops (`src/Roda.VirtualDesktops`) | Windows' desktops, the desktop button | UI thread, window-event hook (`DesktopService.cs:68`) | Registry values | Windows' own | The desktop button | No |
| AI states and Send to AI (`src/Roda/AiStateChannel.cs`, `SendToAi.cs`) | AI sessions on the menu bar; sending to an AI window | A pipe thread and pool threads; UI thread | Pipe messages from any program of this user; the clipboard | None | AI marks | No |
| Developer channel (`src/Roda/ControlChannel.cs`) | Scripts drive Roda; off by default | One pipe thread | Pipe messages from any program of this user | None | Nothing for a user | No |
| Themes (`src/Roda/Services/RodaApplicationThemeService.cs`) | Loads theme files | UI thread | **XAML files from the data folder** (`:28-31`, `:316-319`) | A XAML file can make any .NET object [I] | The chosen look (the built-in one remains) | Built-in only |
| Updates and parts (`src/Roda/Updates`, `src/Roda.Common/Spokes`) | Roda's own update; fetching Spokes | Pool threads; the setup outside | Downloads | The setup program | Updates | No |
| Start-up programs (`RodaApplication.xaml.cs:179-183`) | Runs the Run keys and Startup folders when Roda is the shell | UI thread at start | Registry and folder entries | Whatever they start | The user's start-up programs | Once per sign-in |

Counts that size the work [V by search]: 16 `async void` methods, 6 with no try/catch at all; about 64
`DispatcherTimer`s; about 72 background tasks; 13 own threads. There is no shared safe-handler helper, and no common
way to stop and start one part: only `IShellExtension.Start/Stop`, with a single implementer
(`src/Roda.MenuBarExtensions/MenuBarExtensionsShellExtension.cs`). Twenty-odd `Enable...` settings exist
(`src/Roda.Common/Settings.cs:153-789`), but only three are applied live with a real start and stop: the status
panel, the program panel and the screen grabber (`ScreenGrabService.cs:184-189`).

## 4. The minimum viable shell

### What must always be possible

| Need | Why |
|---|---|
| Start a program | Without it the PC is a picture |
| Reach the open windows | Work in progress must be reachable and savable. Alt+Tab cannot be counted on: Windows draws it inside Explorer, so it may be gone when Roda is the shell (gap row B02, not yet tested) |
| Sign out, restart, shut down, lock | The way out, and the way to leave the PC safely |
| Get Explorer or Task Manager | The known tools for everything else |
| See what went wrong | So the user, or whoever helps them, can act |

### Three floors

The minimum part is not one thing: it is three floors, each smaller and harder to break than the one above. The user
falls only as far as needed.

**Floor 2: Roda's core, with the extras off (safe mode).** Still Roda, in the shell process:

- the menu bar with the Roda menu (Run, Task Manager, Windows Settings, Roda settings, Lock, Sign out, Restart, Shut
  down) and the Programs menu from the saved list;
- the window bar with one button per window;
- the clock, Win+R, and one line that says the extras are off (2811).

Off: the tray, desktop icons and wallpaper services, the status and program panels, every Spoke, rooms, machines, the
keyboard hook, both pipes, the info stamp, themes from the data folder (the built-in theme is used), see-through and
hardware drawing (software drawing, which also covers a failing display driver; today's
`ForceSoftwareRendering`, `RodaApplication.xaml.cs:135-138`). The rule that keeps this floor honest: **the core
never calls into an optional part, loads no other program's code, and reads no file it cannot do without.**

**Floor 1: the watchdog, a small program of its own.** Alive for the whole session, also beside Explorer. It owns
what must not die with Roda:

- noticing that Roda ended or hangs, and the restart rules (in its memory, not in a file);
- putting Explorer's taskbar back;
- the rescue panel (2810) when no Roda is running: the five needs as plain buttons, drawn with Windows' own controls,
  no WPF, none of Roda's libraries.

It is a candidate for a tiny program because it has one job, needs no Roda code, and must start when Roda's own
files are half-replaced by a failed update. Today it is a second copy of `Roda.exe` (`Watchdog.cs:85`), so whatever
stops `Roda.exe` from loading stops the watchdog too [I].

**Floor 0: Windows' own.** Not Roda's and not replaceable: Ctrl+Alt+Del (Lock, Sign out, Task Manager, the power
button) and Shift at sign-in. The rescue panel and the fallback message name them, so a user who lands here knows.

### Where each need is met

| Need | Floor 2 (Roda's core) | Floor 1 (watchdog's rescue panel) | Floor 0 (Windows) |
|---|---|---|---|
| Start a program | Programs menu, Run | "Run a program" (Windows' own Run box) | Task Manager, Run new task |
| Reach windows | Window bar | A plain list of open windows | Task Manager |
| Sign out, power, lock | Roda menu | Buttons | Ctrl+Alt+Del |
| Explorer, Task Manager | Roda menu | Buttons | Ctrl+Alt+Del |
| What went wrong | The "extras are off" line | "Show what happened" | The log folder |

### What is decided, and what is still open

Decided 12 Dec 2026: the rescue panel with Explorer starting by itself after half a minute (2810A), safe mode as
Roda's normal bars with one line (2811A), safe mode at the third sign-in after two fallbacks (2814A), and the rescue
panel after an end on purpose (2816A). How the panel and the line are drawn is open until the owner has seen mockups.
One thing is technical and is settled by the VM round (card 2820): whether the watchdog should be the program
Windows starts as the shell, starting Roda itself, instead of the other way round as today. That would mean no start
of Roda is ever unwatched and Windows' own shell restart never meets Roda's exit codes; it is only worth it if the
round shows Windows reacting badly to today's order.

## 5. The failure ladder

Every part that is not core climbs the same ladder. A rung is tried only when the one below did not hold.

| Rung | What triggers it | What Roda does | What the user sees | What is logged |
|---|---|---|---|---|
| 1. Caught where it happens | An error inside a handler, timer tick or task that the part wraps itself (`Part.Guard`, card 2830) | The handler ends; the part's state is as before | Nothing, or the part's own plain line where the user asked for something ("Could not copy the picture") | A warning with the part's name and the error |
| 2. The part recovers | An error nobody caught reaches the global handlers (UI thread or background) and is traced to a part; the first or second time in ten minutes | The part's `Recover`: its windows closed, mouse and keyboard capture released, hooks checked, its state reset; then it is ready again | A panel alert: "The screen grabber stopped and is ready again." Button: "Show what happened" | An error with the stack, the part, and what Recover did |
| 3. The part is switched off | A third unhandled error from the same part within ten minutes, or its Recover failing | The part is stopped and stays off until "Start again" or the next start of Roda. The rest of Roda is untouched | An alert that stays: "The screen grabber keeps failing, so Roda has switched it off." Buttons: "Start again", "Show what happened". Its menu line is greyed with the reason | An error: the part, the count, the three stacks' first lines |
| 4. Roda restarts | An error that threatens Roda (`ErrorReport.ThreatensRoda`), five errors in ten seconds, a core part failing, Roda's windows not answering for about twenty seconds, or the process ending | The watchdog (or Roda itself) starts a new copy; open programs are untouched; alerts that were showing are kept | The bars go and come back within seconds, then: "Roda started again after an error." Button: "Show what happened" | The crash note, the watchdog's line with the exit code, and for a hang which window did not answer |
| 5. Safe mode | A second unexpected end within five minutes, or five in one session; a second sign-in in a row that ended in Explorer (2814) | The watchdog starts Roda with only its core (floor 2) | Roda's bars with the extras missing and one line: "Extras are off, because Roda stopped twice." "Start everything again", "Show what happened" (2811) | The watchdog's line; which parts were on when it failed |
| 6. The rescue panel, Explorer | Safe mode ending unexpectedly within five minutes, or Roda not starting at all | The watchdog shows the rescue panel; Explorer by itself or as a button (2810) | "Roda could not stay up." and the five needs as buttons; Ctrl+Alt+Del is named | The watchdog's line; where the crash note is |

Notes on the rungs:

- **A boundary at a part's entry point is not enough.** The picker's error came from a window event inside
  `ShowDialog`'s own message loop, so a try/catch around "start a grab" never saw it. That is why rung 1 sits at the
  handler, and rung 2 at the global handler with a route back to the part. The route exists in the in-flight branch
  as `ErrorReport.PartName` (the first known namespace in the stack); the part list (card 2830) gives it something
  to call.
- **Rung 3 exists because a slow, repeating error never trips the storm rule.** Five in ten seconds catches a layout
  error on every frame; it does not catch a timer that fails once a minute for ever. Counting per part does.
- **Core parts skip rungs 2 and 3**: a menu bar or window bar that fails goes straight to rung 4, because without
  them there is nothing to show an alert in.
- **Numbers** (three in ten minutes, twenty seconds, five minutes) are starting values to be tried in the VM, kept in
  one place in the code.
- **Every sentence above goes through the language tables.** Plain words and a button are decided (2812A); the
  exact sentences are the owner's to word.

What already fails gracefully and stays as it is: a part that is missing is greyed with the reason (2150B); a failed
download says so; settings fall back to the backup.

## 6. Threat model

Severity: **high** leaves the user with no shell, or hands over administrator or SYSTEM rights; **medium** loses a
part or the session's safety net, or shows what should not be shown; **low** is a nuisance or needs an unlikely
set-up. "Card" is the roadmap card that fixes it.

### 6.1 Ends that leave no shell

| # | Scenario | Evidence | Severity | Fix | Card |
|---|---|---|---|---|---|
| A1 | The user restarts Roda while it is the shell (Shift on Exit, the "Restart Roda" button, the developer channel). The old copy ends with code 1, the watchdog reads "on purpose" and stops before it looks for a new Roda; the new copy was started with `/restart=true`, which starts no watchdog. The rest of the session is unwatched | `RodaApplication.xaml.cs:244-249`, `:397`; `Watchdog.cs:120` before `:122`; `Watchdog.cs:71` [V]; not run | High | An ordinary restart ends with the "restarting" code, so the watchdog follows the new copy | 2821 |
| A2 | `Roda.exe /quit`, or the developer channel's `quit`, while Roda is the shell: Roda ends with code 1, nothing takes its place. "Exit Roda" is hidden as the shell, but these two are not | `QuitSignal.cs:52-56`, `Program.cs:242`, `ControlChannel.cs:184`, `ExitRodaCommand.cs:55` [V] | High | Roda ends and the rescue panel takes its place (2816A) | 2842 |
| A3 | A first start as the shell cannot take its single-instance name (another program made a mutex called "Roda" in the session; the name is that plain). It waits ten seconds and ends with code 1; the watchdog it had just started stops | `Program.cs:30`, `:105`, `:119-122`, `:326`; `Watchdog.cs:120` [V] | Medium | A name of Roda's own; a start as the shell that finds no other Roda ends as "gave up", not "on purpose" | 2823 |
| A4 | Another program holds the name `Roda.Watchdog`: the watchdog ends at once and Roda runs unwatched. The quit and APK events are opened without checking they are new, so one made first with other rights can make the start fail | `Watchdog.cs:27`, `:97-98`; `QuitSignal.cs:55`; `ApkSignal.cs` Listen [V]; the failing start [I] | Low | Names of Roda's own, a check that each was made new, a try around each | 2823 |
| A5 | Roda hangs (a deadlock on the UI thread, a shell extension that never returns). The watchdog only waits for the process to end, so the bars stay frozen for ever | `Watchdog.cs:108` [V]; card 934 not built | High | The watchdog asks Roda's windows whether they answer; after about twenty seconds it writes a note, ends Roda and applies the crash rule | 2827 |
| A6 | A crash every two minutes: each one is "the first within a minute", so Roda restarts for ever and never reaches Explorer or safe mode | `Watchdog.cs:138`, `:150` [V] | Medium | The watchdog keeps the session's history: a second end in five minutes or five in a session is rung 5 | 2829 |
| A7 | After a crash the watchdog takes any process named Roda in the session for the restarted Roda, including the short-lived `Roda.exe /ctl`, `/quit` and AI-hook clients. If that one ends with code 1 (as `/ctl` does on an error), the watchdog stops with no shell | `Watchdog.cs:122-128`, `:170-188`; `ControlChannel.cs:40`, `:62` [V]; the timing [I] | Medium | Follow only the copy that holds Roda's single-instance name and runs from the watchdog's own folder | 2822 |
| A8 | One bar or the desktop fails while starting (a broken wallpaper file, a screen that vanishes mid-start). Nothing guards the three steps, so the start ends in the error box; "Yes" restarts into the same error | `RodaApplicationInitializationService.InitializationRoutines.cs:93-108`; `MenuBarWindowService.cs:94-97`; `TaskbarWindowService.cs:73-80` [V] | High | Each step in its own guard: an optional part that fails is switched off with an alert; a core part that fails ends Roda as "gave up" so the ladder applies | 2824 |
| A9 | A settings file that holds only `null` reads without error and leaves Roda with no settings object | `SettingsFile.cs:97-98` [V]; the crash [I] | Low | Treat a null or half-read result as unreadable: backup, then defaults | 2824 |
| A10 | Beside Explorer there is no watchdog. Roda crashes; Explorer's taskbar stays on auto-hide until Roda is started again, and nothing offers to | `Watchdog.cs:71`; `TaskbarNote.cs` (AtStart, PutBackAfterCrash) [V] | Medium | The watchdog always runs; beside Explorer it puts the taskbar back and starts Roda once | 2828 |
| A11 | The restart guard keeps its count in a file in the temp folder, which any program can write or delete | `RestartGuard.cs:19`, `:29-47` [V] | Low | The count moves into the watchdog's memory | 2829 |
| A12 | An update while Roda is the shell: the setup ends every `Roda.exe` by force, the watchdog included, then writes over the files in place. If it fails half-way (disk full, a locked file) there is a Roda of mixed versions, no watchdog and no way back but a manual download | `Installer/Roda.nsi:154`, `:170`; `src/Roda/Updates/RodaUpdater.cs:109-117`, `:142` [V]; the half-way state [I] | High | First: the watchdog as its own program survives the setup. Then: the new version goes into a folder of its own and the old one is kept until the new one has stayed up | 2840, 2848 |

### 6.2 Crafted input from files and other programs' windows

| # | Scenario | Evidence | Severity | Fix | Card |
|---|---|---|---|---|---|
| B1 | A right-click on a desktop icon or a stack item loads other programs' menu handlers into Roda, on its UI thread. A crashing handler ends the shell past any catch; a slow one (a dead network drive, a cloud-sync handler) freezes every bar | `src/Roda.DynamicDesktop/Desktop.xaml.cs:223`, `DesktopIcons.xaml.cs:252`, `src/Roda.MenuBar/StacksScroller.xaml.cs:229` [V]; the handlers' behaviour [I] | High | Section 7: first hang detection (A5) so a freeze heals; then these calls move to a helper program | 2827, 2854 |
| B2 | Icons for programs, files and search results come through other programs' icon handlers, on one worker thread with no time limit. One hung handler stops all icon loading for the session; a crashing one ends Roda | `src/Roda.AppGrabber/ApplicationInfo.cs:194-226`, `:433-437`; `RodaBar.xaml.cs:390`; `src/Roda.Search.Shell/SearchSession.cs:603-604` [V] | Medium | A time limit per icon and a fresh worker after a miss; a file type that failed twice gets the plain icon for the session; then the helper | 2833, 2854 |
| B3 | Any program can send tray data to the tray window. Roda's handlers for balloons and clicks have no try/catch, and one dereferences a value that can be null | `src/Roda.MenuBarExtensions/SystemTray.xaml.cs:79-123`; `SystemTrayIcon.xaml.cs:151-217`, `:182` [V]; the route through ManagedShell [I] | Medium | Guards on the handlers; tooltip and balloon text cut to a length; the tray as a part that can be switched off (rung 3) | 2833, 2830 |
| B4 | A hot key's action throws (a menu toggle on a bar that is closing): nothing catches it between the key and the error box | `src/Roda.Common/HotKeyManager.cs:19-37` [V] | Medium | One guard in the dispatch | 2833 |
| B5 | The Places menu builds shell folders on the UI thread with no try and no time limit: an unreachable mapped folder stalls the menu bar's start | `src/Roda.MenuBar/MenuBar.xaml.cs:553` [V] | Medium | Built off the UI thread with a time limit; an entry that does not answer is shown greyed | 2833 |
| B6 | A clipboard write throws when another program holds the clipboard (clipboard managers, remote desktop) | `src/Roda/Commands/CopyFileCommand.cs:37`; `src/Roda/SendToAi.cs:291` [V] | Low | Try, retry briefly, then say so in plain words | 2833 |
| B7 | A wallpaper picture is decoded at full size on the UI thread: a huge or broken file stalls or fails the desktop | `src/Roda.DynamicDesktop/Desktop.xaml.cs:465-470` [V] | Low | Decode at screen size, off the UI thread; on failure the plain ground and an alert | 2833 |
| B8 | A window title or a program's name is shown as plain text and written to the log in warnings. No way was found for a title to run anything | `src/Roda.Taskbar/RodaBarNative.cs:133-139`; `RodaBar.xaml.cs:624` [V] | Low | None needed beyond 6.7 (what the log holds) | - |

### 6.3 Third-party and native code inside the shell

| # | Scenario | Evidence | Severity | Fix | Card |
|---|---|---|---|---|---|
| C1 | **Gone 23 Dec 2026**: no Spoke is compiled into Roda any more (Capio was the last). As it was: an error in one was an error in the shell. This is what started the page | `src/Roda/Roda.csproj:145-155` [V] | Medium | The ladder; the screen grabber is a program of its own (2853) | 2830-2832, 2853 |
| C2 | **Closed 22 Dec 2026 (2853): the hook is in `fanum.exe`.** As it was: the grabber's keyboard hook runs in the shell. Its callback is fast but has no try/catch, and an error there ends the process; if Windows drops a slow hook, nothing puts it back and the grab keys are dead until Roda restarts | `Spokes/Spoke-Fanum/src/Fanum.Engine/GrabKeyWatcher.cs:98-109`, `:127-158` [V] | Medium | A try in the callback; the part's Recover checks the hook and sets it again; the hook leaves with the grabber when it moves out | 2831, 2853 |
| C3 | **Closed 22 Dec 2026 (2853): the picker is `fanum.exe`'s and goes with it.** As it was: a failed grab can leave the picker's frozen full-screen picture on top of everything: nothing closes it on an error, and an alert posted then sits beneath it | `Spokes/Spoke-Fanum/src/Fanum.Engine/ScreenGrabber.cs:155-157`, `:204-212`; `RegionPickerWindow.cs:53-62`, `:128` [V]; the stuck window [I] | High | The grabber's Recover closes its windows first; only then is the alert posted | 2831 |
| C4 | The info stamp calls a graphics-card DLL in the shell for temperatures; a fault there is past any catch | `src/Roda.InfoStamp/TempReader.cs:188-231` [V] | Low | Stays, as a part that safe mode leaves off; moves to Spoke-Sincere's helper when that exists | 2838 |
| C5 | A theme is a XAML file loaded from the data folder, and a XAML file can create any .NET object, so a theme file is code. On the desktop that is a program of the user's writing a file the user's shell loads (no line crossed); in RodaPE it is 6.8 | `RodaApplicationThemeService.cs:28-31`, `:298`, `:316-319` [V]; the object creation [I] | Low on the desktop | The theme's name may hold no path; safe mode never loads from the data folder | 2849 |

### 6.4 The pipes and named signals

| # | Scenario | Evidence | Severity | Fix | Card |
|---|---|---|---|---|---|
| D1 | The AI-state pipe is always on. Each connection takes a pool thread that reads with no time limit, and there is no cap on connections: a client that connects and says nothing, many times over, uses up the pool that Roda's own background work needs | `AiStateChannel.cs:212-222`, `:240-246` [V] | Medium | A two-second read limit, at most eight connections at once | 2845 |
| D2 | Through the same pipe any program of the user can post an alert with its own words in the title ("... is waiting for you") and a "Show it" button that brings a window of its choice forward | `AiStateChannel.cs:262-271`; `src/Roda.Ai/AiStateMessage.cs:33` (200 characters) [V] | Low | The alert names its source as "AI" in a fixed place; a rate limit per client | 2845 |
| D3 | The developer channel, when on, lets any program of the user read the log, list window titles, take pictures of any screen or window, change any setting, and end or restart Roda. It is off by default, but a program of the user can tick the setting in the settings file itself, so the tick guards against accidents, not against such a program | `ControlChannel.cs:121-125`, `:184-185`; `ControlCommands.cs:505-514`, `:546-562`, `:564-586` [V]; editing the file [I] | Low | 2815: a mark while it is on, off again at the next start. One reader thread with no time limit is fixed with D1 | 2851, 2845 |
| D4 | The search helper's pipe: three clients that connect and never read block all three workers; any client can send "stop"; Roda's own read has no time limit, so its searches pile up | `Spokes/Spoke-Indago/src/Indago.Host/Program.cs:103-104`, `:149-150`, `:157-159`; `Indago.Engine/SearchPipe.cs:60` [V] | Low | Time limits both ways; "stop" only from an elevated caller | 2845 |
| D5 | A program that makes the pipe `Roda.Search.<user>` first makes the helper give up, and can then answer Roda's searches with paths of its choosing, which the user opens | `Indago.Host/Program.cs:95-109` [V]; the answering [I] | Low | The helper claims the name as its first instance; Roda checks that the pipe's server is the helper before it trusts an answer | 2845 |

### 6.5 The restart, update and elevation paths

| # | Scenario | Evidence | Severity | Fix | Card |
|---|---|---|---|---|---|
| E1 | **The search helper runs with administrator rights at every sign-in, with no prompt, from Roda's install folder, which is the user's own and writable by any program of theirs.** Replace that file once and the next sign-in runs the replacement as administrator. This crosses the line from user to administrator | `Spokes/Spoke-Indago/src/Indago.Host/LogonTask.cs:33` (`HighestAvailable`), `:46`, `:53-54`; `Installer/Roda.nsi:27-29` [V] | High | The step that already asks for administrator rights copies the helper to a folder only administrators can write, checks it, and points the task there | 2825 |
| E2 | `RodaPrograms.exe` takes a source, a package name and a result file on its command line and checks none of them. Any program of the user can start it with a prompt that carries Roda's name; a yes installs any package and writes a file to any path as administrator. It also sits in the user-writable folder | `src/Roda.Programs.Elevated/Program.cs:20-23`, `:52`; `src/Roda.Programs/ProgramsService.cs:170-198` [V] | High | The helper accepts only what Roda's list offers, writes its result only into Roda's own folder, refuses names that start with a dash, and lives where E1's helper does | 2843 |
| E3 | Elevated starts by bare name or through the user's environment: `powercfg`, `powershell`, choco found through an environment variable, winget through the search path; `Roda.exe` itself started elevated from the user-writable folder for the W11PPI switch | `src/Roda.Common/SystemPower.cs:87-90`; `src/Roda.Machines/HyperV.cs:246-248`; `Whpx.cs:35-42`; `Spokes/Spoke-Capio/src/Capio.Engine/Managers/Chocolatey/ChocolateyManager.cs:308-314`; `Managers/WinGet/WingetCli.cs:150-156`; `src/Roda.DynamicDesktop/InfoStamp/InfoStampService.cs:314` [V]; a planted program winning [I] | Medium | Full system paths for Windows' own tools; the elevated helper finds choco and winget itself in fixed places; the W11PPI switch moves into the helper | 2844 |
| E4 | An update is checked against a hash from the same release it came from, with no signature; the checked setup then waits in a user-writable folder while a dialog is open and is not checked again before it runs | `src/Roda.Common/Updates/ReleaseFetch.cs:124-150`; `src/Roda/SettingsUpdatesPanel.cs:208-230`; `src/Roda/Updates/RodaUpdater.cs:142`; `src/Roda.Common/Spokes/PartSignature.cs:6`, `:37-58` [V] | Medium | Check again at the moment of running, from a handle kept open; the signer check that already exists is switched on when code signing arrives (3x) | 2847 |
| E5 | A part's update deletes the old files before it moves the new ones in: a failure between the two leaves half a part | `src/Roda.Common/Spokes/PartState.cs:214-239` [V] | Low | Rename the old aside, move the new in, delete the old last; put it back on failure | 2847 |
| E6 | A program hung by choco or by the elevated helper is waited for with no limit while holding the one lock for program work: every later check and update waits silently for ever | `Spokes/Spoke-Capio/src/Capio.Engine/Managers/WinGet/WingetCli.cs:39-40`; `ProgramsService.cs:154`, `:195` [V] | Medium | A time limit, then the process tree is ended and the user is told | 2833 |
| E7 | On a shared PC, another account can make a folder inside Roda's folder before this user does (signed-in accounts may make folders there, and own what they make). Roda sets permissions only on folders it makes itself, so it would later run QEMU or a Spoke from a folder someone else controls | `src/Roda.Machines/RodaDrive.cs:45`, `:66`, `:87`, `:111-113` [V]; the planting [I] | Medium, shared PCs only | Before running anything from an existing folder, check who owns it and who may write; refuse and say so if it is not this user or an administrator | 2846 |
| E8 | The Winlogon `Shell` value is written as a bare path without quotes; a path with a space is read by Windows as a program and its arguments [I] | `src/Roda/ShellSwitch.cs:53-55`; `Installer/Roda.nsi:118` [V] | Low | Quote it; the VM round checks that Windows accepts the quoted form | 2823 |

### 6.6 Lock, sign-out and power

| # | Scenario | Evidence | Severity | Fix | Card |
|---|---|---|---|---|---|
| F1 | Lock: the result is thrown away and the command always reports success. Where locking is switched off by policy or fails, the user walks away from an open PC believing it locked | `src/Roda/Commands/LockCommand.cs:15-19` [V]; what ManagedShell's `Lock` returns [I] | Medium | Call Windows' lock directly, check the answer, and on a failure say so at once in the middle of the screen, not in the panel | 2834 |
| F2 | Sign out, Restart and Shut down each go through a dialog Roda draws. When Roda's windows are the thing that is broken, Roda offers no way out | `src/Roda.Common/SystemPower.cs:9-37`, `:106-114` [V] | Medium | The rescue panel has them without Roda's code; Ctrl+Alt+Del is named in every fallback message | 2841 |
| F3 | None of these commands can be reached through the pipes or by typing in the search box (only Roda's own quit and restart can) | `ControlChannel.cs:184-185`; `src/Roda.Common/QuickCommands.cs:36-109` [V] | - | Keep it so; card 913 (commands by typing) must ask before sign out, restart and shut down | - |
| F4 | A shutdown, restart or sign-out is called off, because a program has unsaved work. Roda had closed itself already and the watchdog ended with it, so Cancel left a black screen and no shell | `Watchdog.cs` before PR 630 [V]; seen in the `Roda-Test` VM, 24 Dec 2026 | High | Built 24 Dec 2026 (PR 630): the watchdog has Windows close it after the other programs, waits until the session ends or goes on, and if it goes on starts Roda again, or shows the rescue panel again if that was up | 2842 |

### 6.7 What logs and alerts disclose

| # | Scenario | Evidence | Severity | Fix | Card |
|---|---|---|---|---|---|
| G1 | The error box shows the message and the stack, which hold file paths with the account's name. The in-flight panel alert carries the first 300 characters of the message | `RodaApplication.xaml.cs:286-302`, `:326` [V]; `ErrorReport.ToAlert` on the in-flight branch [V] | Medium | 2812: one plain sentence; the technical text only behind "Show what happened" | 2835 |
| G2 | Screen sharing is never detected: the switch exists and nothing sets it. A red alert pops up over any fullscreen program with whatever text it carries | `src/Roda.ActionCentre/AlertCenter.cs:131` (no caller); `DndPolicy.cs:26-27` [V] | Medium | 2813 | 2850 |
| G3 | With do not disturb off, an alert only sits in a closed panel, and nothing on the menu bar shows one is waiting. A pop-up is placed on top once and can be covered by another topmost window, such as the picker's picture | `DndPolicy.cs:22-23`; `src/Roda.MenuBarExtensions/ActionCenter.xaml:17-21`; `src/Roda.ActionCentre/ToastWindow.cs:58-68` [V] | Medium | 2812: a mark on the panel button; a part's alert is posted after its windows are closed (C3) | 2836 |
| G4 | Alerts and their history live only in memory: a restart after an error wipes the alert that said why, and with the panel switched off alerts are dropped | `AlertCenter.cs:16-19`, `:157-163`; `src/Roda/Program.cs:249-250`; `AiStateChannel.cs:252-260` [V] | Medium | Roda's own error alerts are written to a small file and shown again after a restart; with no panel, the error goes to the fallback line or the box | 2837 |
| G5 | The log holds file paths, program arguments, download addresses and, in warnings, window titles; it is kept seven days. No clipboard contents, AI text or pipe messages were found in it | `src/Roda.MenuBar/MenuBar.xaml.cs:266`; `RodaBar.xaml.cs:624`; `src/Roda.Common/Logging/Other/ManagedShellLoggerProvider.cs:132-191` [V]; the absence, by sampling [I] | Low | Window titles leave the warnings (the window's program is enough); "Show what happened" shows the account folder as `~` | 2835 |

### 6.8 RodaPE, running as SYSTEM

| # | Scenario | Evidence | Severity | Fix | Card |
|---|---|---|---|---|---|
| H1 | RodaPE reads its settings from the first drive that holds `ianitorpe\stick.id`, internal disks included. The disk of the PC being rescued can therefore pose as the stick; its settings name a theme, a theme is a XAML file, and a XAML file is code: code from the rescued disk runs as SYSTEM | `src/Roda.Common/RodaStick.cs:27-48`; `src/Roda.Common/Settings.cs:41-44`; `RodaApplicationThemeService.cs:316-319` [V]; the whole chain [I], not tried | High | The stick is the drive RodaPE started from (or a removable one that carries Ianitor's mark), never a fixed disk found by a file name; themes in RodaPE come only from beside `Roda.exe`; the theme's name may hold no path. Ianitor is told | 2852, 2849 |
| H2 | No watchdog, no status panel: an error shows the box with the stack, and if `Roda.exe` ends nothing in this repository starts it again. What Ianitor's start-up does then is not written down here | `Watchdog.cs:13`; `MenuBarExtensionsShellExtension.cs:91-110`; no winpeshl or startnet notes in `docs/` or `dev/` [V] | Medium | 2817; first find out from Ianitor what happens today | 2852 |
| H3 | `Roda.exe /quit` works in RodaPE too, for anything running there | `QuitSignal.cs`, `Program.cs:242` (outside `#if !RODAPE`) [V] | Low | Follows 2816's answer | 2842 |
| H4 | Everything RodaPE starts runs as SYSTEM: Run, the menu text files' entries, files opened from the desktop. That is what a rescue stick is for; the rule is that nothing from the rescued disk may be started or loaded unasked | `ShellHotKeyService.cs:56-67`; `MenuBar.xaml.cs:261-326` [V] | - | Keep the rule in the Ianitor handover; H1 is the one break of it found | 2852 |

## 7. What moves out of the shell, and what gets a boundary inside it

The rule comes from the roadmap's own section 5: an engine is a program of its own, and Roda works without it. For
robustness the test is narrower: **a part moves out when its faults cannot be caught inside** (native code, other
programs' code, a hook that Windows calls) **or when it needs rights the shell must not have.** Everything else stays
in, behind the part boundary of section 5, because a boundary costs days and a process costs weeks.

| Part | Decision | Why | Cost | Order |
|---|---|---|---|---|
| Watchdog | **Out**, into a small program of its own with no WPF and none of Roda's libraries; always running | It is the floor under everything; today it shares every way `Roda.exe` can fail to load, and the setup kills it | Medium | 1 |
| Search helper and programs helper | Already out; **move to an administrator-only folder** and tighten what they accept | They hold rights the shell must not hand out (E1, E2) | Medium | 2 (security; can go in parallel with 1) |
| Every optional part | **In, behind the part list**: guard, recover, switch off | Managed errors can be caught; this is the cheap, general answer to "why should the system panic?" | Medium, then small per part | 3 |
| Screen grabber (Spoke-Fanum) | **Out** (built 22 Dec 2026), kept running by Roda, the hook with it | A full-screen topmost window, a low-level hook and the clipboard are the three things most able to hurt a shell; section 5 already calls it an engine. The shell keeps only "start it" and "show its result" | Medium to large: the grab keys, the camera menu, grabs in the status panel and Send to AI all talk to it today | 4 |
| Shell extensions: right-click menus, then icons and thumbnails for files | **Out**, into a helper that the shell asks and can abandon | Other programs' native code on the shell's UI thread; no catch reaches it (B1, B2). Until then: time limits and hang detection | Large; measured first (how often the crash notes name another program's module) | 5 |
| Tray | **In**, with guards and length limits, as a part | It is managed code reading data; Windows expects the tray window in the shell, and moving it means sending every icon across a process line | Small | With 3 |
| Keyboard hook | Leaves with the grabber; until then **in, on its own thread**, with a try and a check that it is still set | Windows calls it; it must answer fast and never throw | Small | With 3 |
| Graphics-card temperature DLL | In, off in safe mode; out when Spoke-Sincere's helper exists | Native, but rarely called and already optional | Small | Later |
| Rooms, machines, phone, Android | In, as parts; their engines are out already | QEMU, Aesop Fenestra, scrcpy and the web engine are separate programs with time limits | Small | With 3 |
| AI-state pipe, developer channel | In, with limits | Small managed readers; the risk is unbounded waiting, which is a few lines | Small | With 3 |
| Themes | In; built-in only in safe mode and RodaPE | A boundary cannot make loose XAML safe; where it is loaded from can | Small | With 2 |
| Updater | In; the setup is already out. Later: versions side by side | So a failed update can be undone by starting the old folder | Large | Last |

Why this order: steps 1 to 3 are what make the two requirements true, and none of them needs a part rewritten. Steps
4 and 5 remove the two kinds of fault that no boundary inside the process can catch, and each is weeks, so they come
after the ladder has shown in the crash notes how often they really happen.

## 8. The work

ROADMAP section 3ap holds one card per task, 2820 to 2854, in the order to build them: what to build, where in the
code, its size, what it waits on, and how it is tested in the `Roda-Test` VM. The first cards make what already
exists true (the watchdog tested and its gaps closed); then the administrator-rights gap; then the part list and the
ladder; then the minimum part (safe mode, the watchdog as its own program, the rescue panel); then alerts, the
smaller security fixes, and the two moves out of the process.

Not looked at, and worth their own pass later: ManagedShell's own code (it is a package; a fork or its source would
be needed), the WebView2 pages' settings, the Android and phone paths as input (APK files, a phone's app names),
Spoke-Vigil and Aesop Fenestra (other repositories), and the installer's uninstall path.
