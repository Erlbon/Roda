# The VM round: Roda as the logon shell in Windows 11

The test that turns every ⚠ and Untested row of `shell-gap-analysis.md` into Has, Part or Missing. It covers the
logon basics (1863B), the 17 Explorer-hosted jobs, Windows' own panels (890), the rest of the VM list (902) and
PowerToys (915). Written 9 Dec 2026; run it on the PC that hosts the Hyper-V VM, not in a cloud session (it needs
the VM and its screen).

Scripts: `dev/vm-shell-test/Host-RodaVm.ps1` (on the host) and `dev/vm-shell-test/Test-RodaShell.ps1` (in the VM).
To see a small change in a VM that is prepared already, use [Update](#seeing-a-change-update).
Prepare was run on 12 Dec 2026 and works; the test script itself has not been run yet.

## What it needs

- A Windows 11 Hyper-V VM with a local test user that has no password and signs in automatically (a test VM needs
  no password, and nobody has to type one). The test user's name goes to `-TestUser` (default `rodatest`).
- A Roda build for the VM: the publish folder with `Roda.exe` (x64).
- A PowerShell on the host with the Hyper-V module. Where scripts are blocked, start it as
  `powershell -NoProfile -ExecutionPolicy Bypass -File .\Host-RodaVm.ps1 ...`. Optional: a USB stick or a spare
  VHD (B17), an .iso (B18), and in Roda's Settings the Developer tools tick, so the script can read Roda's status
  and log through `Roda.exe /ctl`.

Collect, Explorer and Tailscaled still use PowerShell Direct, and Windows refuses that for a user without a
password. Until they move to another way, copy results by hand and restore the checkpoint instead of `-Action
Explorer`.

## Steps

1. **Prepare** (host): `.\Host-RodaVm.ps1 -Action Prepare -VMName <vm> -RodaFolder <publish folder> -TestUser <test user>`
   (the test user's folder name under `C:\Users` in the VM; there is no default).
   It checkpoints the VM ("Before Roda shell test"), copies Roda zipped, `Prepare-InVm.ps1` and the test script to
   `C:\RodaTest` with Copy-VMFile (Hyper-V's guest services, no password), puts a one-line starter in the test
   user's Startup folder and restarts the VM. At the automatic sign-in `Prepare-InVm.ps1` unpacks Roda, sets the
   test user's `Shell` value to `C:\RodaTest\Roda\Roda.exe` (the change `Roda.exe /makeshell` makes), writes
   `C:\RodaTest\prepare.log` and restarts Windows again. It also puts a starter for `Watch-InVm.ps1` in the Startup
   folder, for Update.
2. **Roda starts** at the next automatic sign-in. Note how long it takes until Roda's bars are up.
3. **Run the test** (VM, a normal Windows PowerShell 5.1 window, opened with Win+R or Ctrl+Shift+Esc > Run new task):
   `powershell -ExecutionPolicy Bypass -File C:\RodaTest\Test-RodaShell.ps1`.
   It gathers the facts first, then goes through the checks one by one: it says what it will do, presses the keys
   or opens the page, takes a screenshot, lists the windows that appeared, and asks for a verdict (W works,
   P partly, M missing, N cannot test here) and a note. Click back into its window to answer.
   `-FactsOnly` stops after the facts; `-Only B01,B02` runs those checks; `-NoEndChecks` leaves out round Z.
4. **Round Z last.** Z01 and Z02 kill Roda to test the watchdog (482); after Z02 the rescue panel is up (restart, then safe mode, then the panel; Explorer only when chosen), so sign out.
   Z03 (sign out, restart, shut down, Shift at sign-in) is answered in a second run: `-Only Z03`.
5. **Collect** (host): `.\Host-RodaVm.ps1 -Action Collect -VMName <vm>` copies `C:\RodaTest\results` to
   `dev\vm-shell-test\results\<vm>` (not checked in: screenshots are large and show the VM).
6. **Restore** (host): `.\Host-RodaVm.ps1 -Action Restore -VMName <vm>` reverts to the checkpoint (asks first), or
   `-Action Explorer` makes Explorer the shell again and keeps the VM as it is.

Ways back if Roda will not start: hold Shift while signing in (Explorer starts), the watchdog's fallback, or
Restore from the host.

## Seeing a change: Update

    .\Host-RodaVm.ps1 -Action Update -VMName <vm> -RodaFolder <publish folder>

Publish into the same folder as for Prepare, then run this. Update and Prepare return when Roda is ready in the VM, so
there is nothing to wait for or guess: `Watch-InVm.ps1` puts a square in the middle of the VM's screen for three seconds
(magenta: ready; yellow: failed, and the command ends with an error), which the host reads from Hyper-V's thumbnail of
the screen. A screen that has gone to sleep is black there, so `Watch-InVm.ps1` keeps the VM's screen on for as long as
it runs. "Ready" is Roda's own log line `Roda ready in`. Update copies only the files that differ from what Prepare put
in the VM (and deletes the ones that are gone) with Copy-VMFile. `Watch-InVm.ps1` in the VM sees them, ends Roda with
`Roda.exe /quit`, puts the files in and starts Roda and its watchdog again. No Windows restart, no password, nothing
typed in the VM. Its log is `C:\RodaTest\update.log`, which also says why when
Roda did not become ready. If no Roda was running (it crashed twice and Explorer took over),
it restarts Windows instead, so Roda comes up as the shell.

Measured 13 Dec 2026: Update returned after 38 to 45 s with Roda ready, most of that Roda's own start in the VM; a
refused one after 3 s. Prepare returned after about 2 minutes. A start can be much slower (90 s on 20 Dec 2026), so
Roda gets 150 s to say it is ready before the update counts as failed. The VM is shared: look when the command returns, then
leave it to the next one.

Run a full Prepare instead:

- the first time, after restoring a checkpoint from before that Prepare, and after a Prepare from a branch without
  Update (the VM refuses the Update and nothing changes);
- after a change to the scripts in `dev/vm-shell-test`;
- to test anything about sign-in or shell start-up: the start-up programs, the watchdog, the start screen, first run,
  becoming the shell. Update starts Roda the way the watchdog does after a crash (`/restart=true`), in the session that
  is already signed in.

The record of what Prepare put in is a file in the VM's own folder on the host (`RodaDeploy\<id>.csv`), and the same id
is in `C:\RodaTest\Roda\deploy.id` in the VM. `Watch-InVm.ps1` refuses an Update whose id is another, so a restore to
before the Prepare, or a Prepare by an older copy of the scripts, cannot leave a mixed build. A file sent once is sent
with every later Update, which also repairs an Update that failed in the VM.

## What it gathers without asking (facts.json)

| Fact | Why |
| --- | --- |
| Windows build, the `Shell` value for the user and for every user | Which shell this session really is |
| Which shell hosts run: explorer, sihost, ShellExperienceHost, StartMenuExperienceHost, SearchHost, TextInputHost, ctfmon, SystemSettings, TabTip and more | The Explorer-hosted jobs need these; a host that never starts explains a Missing |
| Run keys and Startup folders, each with enabled and running | Start-up programs (A03) |
| Store apps' start-up tasks, each with running | 1861B |
| Active Setup components that would run for this user, with their commands | 1861B: the owner wants to check each against the "Not wanted" list before Roda runs any |
| Virtual desktops in the registry | Whether Windows' desktops exist with Roda as the shell (1862C, 494) |
| Permission to read other programs' notifications | Decides 487 (902) |
| Screens; Roda's version, status and logged errors | Context for every verdict |

## The checks and the gap rows they settle

| Round | Checks | Gap rows |
| --- | --- | --- |
| A, logon basics (1863B) | A01 Roda is the shell; A02 wallpaper per screen; A03 start-up programs; A04 tray icons; A05-A07 Settings app, Personalisation, Lock screen; A08 Control Panel | Be the logon shell; Wallpaper; Run keys; Tray icons; Settings app |
| B, Explorer-hosted | B01 Win+X; B02 Alt+Tab; B03 Task View; B04 Win+Left; B05 Win+Z; B06-B07 a virtual desktop made and closed; B08 Win+V; B09 Win+.; B10 Win+K; B11 Win+P; B12 Win+A; B13 Win+N; B14 volume key pop-up; B15 a program's toast; B16 touch keyboard; B17 safely remove; B18 AutoPlay; B19 gestures | The 17 ⚠ rows |
| C, Windows' panels by route (890) | C01 `ms-availablenetworks:`; C02 `ms-actioncenter:`; C03 Roda's Task View command | Quick Settings panel; Task View |
| D, the rest of 902 and 915 | D01 dead tray icons; D02 the other Win shortcuts; D03 resolution and scale changes (908); D04 PowerToys | Tray icons (874); Win shortcuts (488); Screen changes; 915 |
| E, built 16 Dec 2026, not tried live | E01 middle-click a bar button (868); E02 End now ("End task" until 24 Dec), Move, Size on its menu (871); E03 drag a file over a button and Show desktop (869); E04 progress strip and badge, set by the script on its own window (870); E05 Settings pages in the search (881: left out while Roda is the shell, shown beside Explorer); E06 word-start search and the launch-count file (879, 878); E07 typed commands (913); E08 Win+1..9 (903); E09 keyboard layout follows the focused window (897). D05 (877) and D06 (900) belong to the same day | Each card's row in `shell-gap-analysis.md` (Has, not tried live, until answered) |
| Z, ends the session | Z01 one kill, Roda comes back; Z02 two kills, safe mode, then the rescue panel; Z04 Switch user (885); Z03 sign out, restart, shut down, Shift at sign-in | Crash recovery (482); Power and session (483); Switch user |

Not covered here: B19 touch gestures need a touch screen or touchpad, which a Hyper-V VM lacks; answer N. The touchpad's
swipes were tried on a laptop on 27 Dec 2026, with Roda beside Explorer (4279A). 890's second route (calling the shell's experience managers from Roda) needs Roda code; this
round only shows whether the plain routes work.

## After the run

1. Bring `results.md` back (a cloud session can read it once it is in a branch or pasted into chat).
2. Each check names its gap row: set that row in `shell-gap-analysis.md` to Has (W), Part (P) or Missing (M), and
   drop the ⚠ where Windows' own feature works with Roda as the shell.
3. New cards for what the round finds missing and wanted; the Active Setup list goes to the owner as its own page
   (1861B).

## Making Roda fail on purpose (card 2826)

With the Developer channel ticked, `Roda.exe /ctl fault` makes Roda fail in one named way, so a test does not have to
wait for a real fault. Each is made after the command has answered. The command does not exist with the Developer
channel off, and never in RodaPE.

| Command | What happens |
|---|---|
| `Roda.exe /ctl fault kind=ui` | An error nothing catches, on the UI thread |
| `Roda.exe /ctl fault kind=pool` | The same on a thread-pool thread |
| `Roda.exe /ctl fault kind=timer` | The same in a timer's tick on the UI thread |
| `Roda.exe /ctl fault kind=hang seconds=N` | The UI thread does nothing for N seconds (1 to 600) |
| `Roda.exe /ctl fault kind=wait seconds=N` | The UI thread waits for a task for N seconds (1 to 600): it handles sent messages, but no clicks or keys |
| `Roda.exe /ctl fault kind=exit code=N` | Roda ends at once with exit code N (0 to 255), with no tidying up |
| `Roda.exe /ctl fault kind=kill` | Roda is ended as Task Manager would end it |

`part=<name>` (the fault inside one named part) comes with the list of parts, card 2830. Never use these on a PC in
use: `kill`, `exit` and `pool` end Roda.
