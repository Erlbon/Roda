# Roda as a full Windows 11 shell: gap analysis

Written 9 Dec 2026 (main at 188de93, after PR #26). Rows marked "13 Dec" were tried with Roda as the logon shell in
a Windows 11 VM (main at bb00219f). Rows marked "16 Dec" were re-checked against the code on main at a8183972 (about
830 commits later); card numbers point into `ROADMAP.md`, whose status columns were last audited 11 Dec, so the code
decided each row.
Not tried on 13 Dec: safely remove hardware, AutoPlay, gestures, a second screen or a resolution change, PowerToys,
dead tray icons, sign-out and restart, Shift at sign-in.

**Summary (17 Dec).** Of 109 shell jobs, Roda has 56, has 26 in part, misses 23, and 4 are
still untried (17 Dec VM round E: 870, 900 and 877 went to Has, 868, 869 and 897 to Part; before that 56, 26, 23 and 4; counted row by row 16 Dec; 9 Dec: 40, 15, 50 and 4; the 16 Dec re-check gave 49, 25, 31 before 868, 871, 869, 903, 885, 897 and 900 were built, and 883 half built; then 881 built, 870 built with delivery unproven, and 878 half built). The 13 Dec risks (Win shortcuts opening the Programs menu, no fallback to Explorer
from a crash loop, the Settings app, other programs' toasts) are partly answered in code: the first two have fixes that
no VM has seen yet, the last two have none.

**The code cannot settle everything.** A row marked "VM re-test" had its status from the 13 Dec VM run, and code since
then targets it, but only a second VM round can show it works. Of the rows still marked Missing, the Explorer-hosted
ones (Win+X, Task View, Snap, Win+., the touch keyboard, other programs' toasts) have no fix at all.

Status words:
- **Has**: built in Roda (or in Cairo/ManagedShell code Roda carries).
- **Part**: built, with a named part missing, or built but not yet tried live.
- **Missing**: not built; the card says whether it is decided.
- **Untested**: Windows' own feature, which may or may not work with Roda as the shell.
- **Explorer-hosted**: a Windows feature that lives in explorer.exe or a host it starts. Roda must replace it, start
  its host, or go without. Marked with ⚠.

## 1. Start-up, session and recovery

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Be the logon shell (Winlogon `Shell`), switch back | Has | `ShellSwitch.cs` | - |
| Run the Run/RunOnce keys and Startup folders | Part | ManagedShell `StartupRunner`. 13 Dec: Edge's Run entry ran; Windows Security's tray program (machine Run key) was not running after sign-in. 16 Dec: no fix for that in the code; the Startup list window (PRs #319-#329) shows and turns off entries, it does not start them. VM re-test | - |
| Signal "shell ready" to Windows | Has | `ShellHelper.SetShellReadyEvent` | - |
| Restart after a crash, fall back to Explorer | Part | `Watchdog.cs` is now a ladder: restart, safe mode, then a rescue panel (`RescuePanel.cs`), then Explorer; a crash is also counted when Windows restarts Roda first (63c65e36), which fits the 13 Dec symptom (two kills 12 s apart, no Explorer). Shift at sign-in starts Explorer (not retried). Not tried in a VM since | 482 |
| Replace a bar that hangs (not crashed) | Part | Built 14 Dec: `Watchdog.cs` probes Roda's windows and ends the whole Roda after a silent limit, so the ladder takes over. It does not replace one bar alone. Not tried live | 934 |
| Broadcast `TaskbarCreated` so tray icons come back | Has | ManagedShell notification area (not re-read 16 Dec) | - |
| Lock, sign out, sleep, hibernate, restart, shut down | Has | System menu, ManagedShell `PowerHelper`/`ShellHelper` | 483 |
| Switch user | Has | 16 Dec: "Switch user" in the Roda menu's This PC box and typed in the search ("switch user", "bytt bruker"); it goes to the sign-in screen and keeps the session. Not tried live | 885 |
| Alt+F4 on the desktop opens Shut down | Part | Code is there (`Desktop.xaml.cs`, from Cairo); untested, so one box on every press is not shown | 901 |
| Ctrl+Alt+Del screen, UAC prompts | Has | Windows' own (Winlogon, consent.exe); not the shell's job | - |
| Start-up speed | Part | "Start faster at sign-in" and a loading wheel built (1b624923, 11 Dec); not measured on a real desktop | 498 |

## 2. Start menu and launching

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| All programs, desktop and Store apps | Has | Programs menu, AppGrabber, freedesktop categories | 485, 2370C-2389A |
| Hide, uninstall, reorder | Has | Edit mode (PR #26), "Uninstall..." in the right-click menu | 2383A-2389A |
| Pinned programs | Has | App bar pins; taskbar and desktop icons also sit on top of the menu | 3i |
| Most used / recent programs first | Part | 16 Dec (878): Roda counts each program it starts (`LaunchCounts`, file `programs-used.txt`), adds Windows' own UserAssist count, and ranks the Programs menu search and the box and Alt+Space search by it. Not tried live. The "Most used" group on top of the menu is not built: the card's place ("above Recently installed") is gone, so where it goes is Erlend's choice. VM 17 Dec (E06): programs-used.txt counted Notepad 2 and PowerShell 1 after those starts | 878 |
| Word-start and loose matching | Part | 16 Dec (879): the Programs menu search and the box search (Alt+Space, menu-bar box) need every typed word to start a word of the program's name. No loose matching ("vs" for Visual Studio Code, 880, Later). VM 17 Dec (E06): "win pow" found Windows PowerShell, "ote" found no program (open-window rows still match inside titles), "note pad" found no Notepad | 879, 880 |
| MSI-advertised and shell-item shortcuts | Part | 16 Dec: an advertised (Windows Installer) shortcut that names no program file is resolved to the installed program (`AppGrabberService.ResolveAdvertisedShortcut`). Shell-item shortcuts (no file path) are not resolved. Not tried live | 883 |
| App Paths and PATH programs | Missing | Later | 882 |
| Explorer's right-click menu on entries | Missing | Later; the Programs menu has its own menu | 884 |
| Win key opens the menu | Part | `MenuBarHotKeyService.cs`. 13 Dec: opened when Win went down, so a Win shortcut nothing else handled opened the Programs menu. 13 Dec fix (759b74cb): the menu now opens on a tap of Win (HSHELL_TASKMAN) and on Ctrl+Esc. Not seen in a VM since, nor in Win+Shift+S captures. VM re-test | - |
| Win+R Run dialog | Has | `ShowRunDialogCommand.cs` (Windows' own dialog) | - |
| Win+X power-user menu | Missing ⚠ | Explorer-hosted; not decided. The key is now held with no action (759b74cb), so it should no longer open the Programs menu; no menu is built. VM re-test | - |
| Jump lists (recent files, tasks) | Missing | Later | 930 |
| Recommended programs to install | Has | "Install programs" window: a list of 77 programs, installed through Spoke-Capio (Chocolatey); the Programs menu itself offers it (902cec4c, 248d6972). Not tried live | - |

## 3. Search

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Find files | Has | RodaFind, RodaSearchHost (now the Spoke-Indago part, not read 16 Dec), menu-bar box, Win+S | 4c |
| Find programs by typing | Has | Programs menu | 485 |
| Find Settings pages by name | Has | The Settings menu has a search line. 16 Dec (881): the Programs menu search and the box and Alt+Space search also list matching Windows Settings pages (not Control Panel applets or Windows tools), hidden while Roda is the logon shell, where Settings may not open (484). VM 17 Dec (E05, Roda as the shell): "bluetooth" shows no Settings group, as intended; beside Explorer (D05 setup, Alt+Space) "bluetooth" shows a Settings group (USB, Mouse, Radios, Devices) and Enter opened Settings at Bluetooth & devices > USB; the Programs menu search and the menu-bar box were not tried | 881 |
| Sums, commands, open windows by typing | Part | In the box and Alt+Space search only: sums, switch to a window by name, and commands for the clock (timer, stopwatch, and since 16 Dec "week" and "date"), volume, brightness, airplane, Wi-Fi, Bluetooth and dark mode. 16 Dec: lock, sleep, hibernate, sign out, restart, shut down and "my ip" too. "switch user" too (885). "empty recycle bin" too (900). Re-checked in code 16 Dec: the sums and the window switching are in the box and Alt+Space (911, 912 were marked Not built by mistake). VM 17 Dec (E07): "my ip", "week", "date", lock (and signing in again), restart and shut down (each asks first) worked; sleep has a row (not run); hibernate has none in the VM | 911, 912, 913 |
| Web results | Has | A Bing row, last in the box search (5e619e5e, 11 Dec); not shown for sums and clock commands. "Not wanted so far" no longer holds | - |

## 4. Taskbar

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| One button per window, state, close | Has | RodaBar, plus own EnumWindows sweep; a "flat entries" option (PR #334). End task on the button's menu since 16 Dec (871) | - |
| Not-responding and attention states | Has | `IsHungAppWindow`, HSHELL_FLASH | - |
| Bar on every screen, windows per screen | Has | ManagedShell 0.0.374 | 491, 907 |
| Reserve screen space (app bar) | Has | ManagedShell app bar (not re-read 16 Dec) | - |
| Show desktop | Has | RodaBar, Win+D; a right-click on the button minimises only that screen's windows (659c72f9) | 499, 876 |
| Window switcher | Has | RodaBar Switch, Window list | - |
| Auto-hide | Missing | Decided; also "hide only when needed" | 867, 933 |
| Group by program | Part | App bar groups by program; RodaBar does not | 3i |
| Middle-click new copy, Ctrl+Shift as admin | Part | Ctrl+Shift+click as administrator and a menu line "Start a new copy as administrator" built (3c50ce72). 16 Dec: middle-click starts a new copy or closes (Settings > Window bar, shown again), Shift does the other. VM 17 Dec (E01): Notepad works, both ways. On a File Explorer window no new window opened, but Roda started a stray explorer.exe (parent Roda, no window), which ran RunOnce and popped up a cmd.exe window. Fixed in code 17 Dec (File Explorer and Store windows now start nothing, also for Shift+Win+N and the administrator line). VM 17 Dec, by keyboard only: Shift+Win+1 on an Explorer window started nothing visible (no cmd window, no new window) while Shift+Win+2 on Notepad opened a second copy; the middle-click itself and the process list are not yet checked, so the row stays Part | 868 |
| Drag a file over a button | Part | 16 Dec: a drag resting 500 ms on a button brings that window forward; on Show desktop it shows the desktop. VM 17 Dec (E03): the button part works and nothing is dropped. The Show desktop part could not be tried: with the status rail on the right the bar has no Show desktop button (it is a right-click on the Desktop 1 button since 16 Dec), so the drag only works where the bar shows its own foot | 869 |
| Progress strip and overlay badge (`ITaskbarList3`) | Has | 16 Dec: the window bar's buttons show a progress strip (green, yellow paused, red error) and the program's badge on the icon, from ManagedShell's window record. VM 17 Dec (E04, a classic console window, Roda as the logon shell): the strip showed amber, red and pale, then green, and the badge dot on the icon, in 36 screenshots. The tooltip text was not checked. A Windows Terminal window gets nothing from a script that sets progress on the hidden console window (the script's limit, not Roda's) | 870 |
| End task, Move, Size on a button | Has | 16 Dec: on the button's right-click menu; End task never ends Roda, Explorer or the Store app host. VM 17 Dec (E02): Move and Size work, Size and Move are greyed when maximised, End task ended Notepad with unsaved text at once with no question, and on File Explorer the line is shown greyed | 871 |
| Thumbnail previews and peek | Missing | Later (Cairo's code can come back) | 931 |
| Thumbnail toolbar buttons (play/pause in preview) | Missing | Not decided; needs 931 | - |
| Minimise animation into the button | Missing | Decided | 872 |
| Win+1..9 | Has | 16 Dec: Win+N brings forward or minimises the Nth button's window, Shift+Win+N starts a new copy; only where Roda owns the Win keys. VM 17 Dec (E08, Roda as the shell): Win+1 brought a window forward and minimised it again, Shift+Win+1 opened a new copy, Win+9 did nothing (tried with Terminal windows) | 903 |
| Mouse wheel on buttons | Missing | Later | 875 |
| Re-initialise after Explorer restarts | Has | VM 17 Dec (D05, Roda started by hand beside Explorer): Explorer ended and started again twice, Roda kept running, its bars and window buttons stayed right, Windows' taskbar stayed hidden (window check, no flash in 45 frames 0.3 s apart). Not tried: Roda as the logon shell when Explorer comes back (the shell flag is read once at start, below). Before the test it was judged Part: bars reopen on `TaskbarCreated` (Cairo code) and the virtual-desktop service reconnects (a30ee358). Re-reading the window list and shell flags is not built, and 16 Dec it was judged not small: ManagedShell already sets its taskbar-list window again and hides Explorer's taskbar again, and the shell flag is read once at start (changing it live is a decision). VM test row D05 | 877 |

## 5. Notification area and system items

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Host other programs' tray icons | Has | ManagedShell; `SystemTray.xaml.cs`, now on the status panel rail. 13 Dec: the Windows Security icon showed only after Roda had been restarted; no fix seen. VM re-test | - |
| Overflow and hidden icons | Has | `SystemTray.xaml` | - |
| Own icon order, dead icons removed | Missing | Decided | 874 |
| Clock, calendar, world clocks | Has | `Roda.Clock`, now in the status panel; a clock window (card 3100, 16 Dec) | 1909B-1922A, 3100 |
| Task list by the calendar | Has | `ClockTasks.cs` (a `tasks.md` checklist), `PanelWindow.Tasks.cs` | 3w |
| Clock menu tidy-up | Part | The clock moved into the status panel; a left click on the time gives "Roda clock" or "Windows' date and time". Whether the lines in 2420B-2426B are met was not clear from the code | 2420B-2426B |
| Network | Has | Network item, repair, internet check; an airplane row and a Wi-Fi scanner | 486 |
| Tailscale and headscale | Part | `Tailscale.cs` reads the peer list in the Machines panel. The network item does not show Tailscale; no connect, sign-in or headscale code found | 3w |
| Volume, mute, wheel | Has | `VolumePanelItem.cs` | 1761 |
| Per-program volume, output device | Has | `AudioService.cs` (per-app audio sessions, default speaker); PR #106 per the roadmap | 887 |
| Volume events instead of polling | Has | `AudioService.cs` registers endpoint and control-change callbacks | 888 |
| Battery | Has | `BatteryItem.cs`, redrawn 15-16 Dec | 1761 |
| Wireless device batteries | Part | `BluetoothBatteries.cs`, `LogitechDevices.cs`, a ring per mouse or keyboard. No headsets found | 935 |
| Bluetooth | Part | PR #281, `BluetoothFlyout`: radio on/off and connected devices with battery. No pairing, no connecting to paired devices | 2362A |
| Brightness | Has | PR #282, `BrightnessFlyout.cs`: a slider per screen, WMI for built-in and DDC/CI for external screens | 2362A |
| Keyboard layout | Part | Was wrong in Teams, WebView2, new Notepad (13 Dec). 16 Dec: reads the layout of the thread with the keyboard focus (`GetGUIThreadInfo`). VM 17 Dec (E09): the item opens a picker with both layouts and its tooltip changed to the chosen one, but Windows used one layout for every window (Notepad twice and Explorer all read 0414:0414), so "follows the window with the focus" was not shown. Needs a run with "different input method for each app window" turned on | 897 |
| Mic, camera, location in use | Missing | Decided | 935, 1926B |
| Safely remove hardware | Untested ⚠ | Comes as a tray icon; no Roda code; on the VM list | 902 |
| AutoPlay on a new drive | Untested ⚠ | Shell Hardware Detection service starts it; Explorer shows it | - |

## 6. Quick Settings and flyouts

Windows 11's Quick Settings, notification centre and flyouts run in ShellExperienceHost, which Explorer starts.

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Wi-Fi on/off | Has | Network item | 486 |
| Airplane mode | Has | PR #285: a switch in the Wi-Fi flyout (`QuickSettings.cs`); Windows' own page opens if Windows refuses | - |
| Bluetooth on/off | Has | PR #281 | 2362A |
| Battery saver, power mode | Missing | Not decided; only a Settings link | - |
| Night light | Missing | Only a Settings link | - |
| Mobile hotspot | Missing | Not decided; only a Settings link | - |
| Accessibility toggles | Missing | Not decided; only a Settings link | - |
| Cast (Win+K), project (Win+P) | Has | Windows' own panels open (13 Dec); Roda registers neither key | 902 |
| Media controls (now playing) | Part | `MediaSessions.cs` on the media desktop only | 3m |
| Volume and brightness pop-up on the keys | Untested ⚠ | Explorer draws it. 13 Dec: volume up showed nothing, but Roda's volume button was greyed, so not conclusive | 902 |
| Windows' own Quick Settings panel | Has | Opens with Win+A and `ms-availablenetworks:` (13 Dec); no Roda code | 890 |

## 7. Notifications

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Roda's own alerts, history, urgent toast | Has | Action centre, `AlertCenter.cs`, `ToastWindow.cs`; a rail bell with four levels (840e108b) | 3f, 1774 |
| Do not disturb, full-screen quiet | Has | `DndPolicy.cs` (manual, full-screen, Presenting); the switch is the rail bell: Full Alert, Quiet Alert, Do not disturb, Presentation Mode. It is not on the clock | 894, 3055A |
| Other programs' toasts on screen | Missing ⚠ | Explorer-hosted. 13 Dec: a test toast opened no window and did not reach Roda's alerts. No `UserNotificationListener` code in `src` | 487 |
| Other programs' notification history | Missing ⚠ | As above | 487 |
| Permission to read notifications | Has | Windows answers "Allowed" with Roda as the shell (13 Dec) | 902 |

## 8. Desktop

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Desktop icons, keys, drag and drop | Has | `Roda.DynamicDesktop` | 493 |
| Right-click menus, New menu, file operations | Has | ManagedShell `ShellItemContextMenu`, `ShellNewMenu`, `FileOperationWorker` (not re-read 16 Dec) | - |
| Wallpaper, per screen, slideshow | Part | Wheel wallpapers (set on every screen) and the info stamp. A picture of its own per screen, or a slideshow, was not found in `WheelWallpaperService.cs` | 3p, 3s |
| Recycle Bin | Has | Built 16 Dec: the bin is a desktop icon with Windows' own menu (Open, Empty), its picture follows full / empty (checked every 3 s), and "empty recycle bin" works typed. VM 17 Dec (D06): all of it seen working; the picture was full in the first screenshot after a delete, about 14 s later, so the 3 s was not timed. Windows' own "hide the icon" setting is not read | 900 |
| "File in use" with End task | Missing | Decided | 918 |
| Show desktop per screen | Has | Right-click on the Show desktop button (659c72f9) | 876 |

## 9. Windows and desktops

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Alt+Tab | Part ⚠ | 13 Dec: switches windows, but draws no switcher. No Alt+Tab code in Roda. VM re-test | 902 |
| Task View (Win+Tab) | Missing ⚠ | 13 Dec: Win+Tab opened the Programs menu; the key is now held with no action (759b74cb). `TaskViewCommand.cs` is not offered when Roda is the shell. VM re-test | 484 |
| Snap layouts, Win+arrows | Missing ⚠ | 13 Dec: Win+Left and Win+Z opened the Programs menu; nothing snapped. The keys are now held with no action; nothing snaps. VM re-test | 902 |
| Virtual desktops | Part ⚠ | `Roda.VirtualDesktops`; registry fallback; as the shell there are no desktops (1862C), reach is None. 14 Dec: read off the UI thread and full control back after an Explorer restart (a30ee358). Roda's own switching not tried. VM re-test | 494 |
| Feature desktops, Machines menu | Has | Roda's own | 3l-3n |

## 10. Keys, input and accessibility

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Win, Win+D, E, R, S, I, Pause | Has | `ShellHotKeyService.cs`. 13 Dec: D, E and R worked, I opened Control Panel, S opened the Programs menu; Pause not tried. Win alone and Ctrl+Esc now come through HSHELL_TASKMAN (759b74cb). VM re-test | 499 |
| Which Win shortcuts Windows still handles | Has | Known (13 Dec): Windows answers A, K and P; Roda answers V, D, E, R, I, S and Shift+S. Since then Roda also holds X, Z, N, Tab, the four arrows and period with no action, so nothing answers them. VM re-test | 488 |
| Clipboard history (Win+V) | Has | Roda's own history (`Roda.Clipboard`, `MenuExtraHotKeyService.cs`); opened in the 13 Dec VM | 902 |
| Emoji panel (Win+.) | Missing ⚠ | 13 Dec: opened the Programs menu. The key is now held with no action; no panel. VM re-test | - |
| Screen grab (Win+Shift+S) | Has | Roda's screen grabber; Win+Shift+T is a text extractor | 3d |
| Touch keyboard | Missing ⚠ | Explorer's tray button starts it; nothing in Roda. 13 Dec: starting TabTip opened no window the test could see | - |
| Touch and touchpad gestures | Untested ⚠ | Three- and four-finger gestures are Explorer's | - |
| Screen reader names on Roda's own controls | Part | `AccessibleNames.cs` names drawing-only buttons and menu headers from their tooltips (cb13e285). Not tried with a screen reader | - |
| Narrator, Magnifier keys | Has | Windows' own | - |

## 11. Look and settings

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Light and dark mode | Has | `WindowsMode.cs`, theme service | - |
| Roda's own themes | Has | | 3o |
| Windows' accent colour | Part | Read (`WindowsThemeColorManager.GetAccent`), not used as the highlight | 1882B |
| Screen added, removed, DPI changed | Part | Handled; the .NET 10 fix untested with a screen change | 908 |
| Settings app (ms-settings) | Missing ⚠ | 13 Dec: `ms-settings:` and `ms-actioncenter:` links failed with error 0x80040900; classic Control Panel worked. 16 Dec: no fix for the error. The Settings menu greys the Windows pages in shell mode and says why (2049A). VM re-test | 484 |
| Windows Update, Display links | Part | Pages in the Settings menu (`WindowsSettingsPages.cs`) and a default pin for Windows Update; greyed in shell mode because `ms-settings:` fails. The old "Windows tools strip" is gone | 1778 |
| Roda's own updates | Has | `SettingsUpdatesPanel.cs` (Check now, Update now, Go back, Update all), `RodaUpdater.cs`, a daily check; PR #19 is in main. The installer end to end was not tried | 490, 500 |

## VM round 2820: Roda ending as the shell (18 Dec 2026)

Roda as the logon shell with its watchdog, main at `f75c2be6` (Roda 0.4.1369), in the second test VM. Round Z was run by hand, step by step, not through the interactive `Test-RodaShell.ps1`. Faults made with the developer channel's `fault` command (card 2826). Seen on the screen and in `roda-watchdog.txt`; each row is one run.

| Case | Seen | Verdict |
| --- | --- | --- |
| Ends with code 3 | Roda back in 1 s, watchdog kept running, Explorer not started. Log: "it has already been started again" | Holds |
| Ends with code 4 | Back in 2 s, no log line | Holds |
| Ends with code 0 | Back in 2 s. A second end within five minutes started Roda in safe mode ("Extras are off") | Holds |
| Killed as Task Manager would (`0xFFFFFFFF`) | Back in 1 s | Holds |
| Ends with code 1 (on purpose) | No Roda, watchdog alive, the rescue panel up, Explorer not started. Explorer started by itself 31 s later ("Rescue panel: Explorer") | Holds |
| A1, ordinary restart (`/ctl restart`) | New copy with `/restart=true` after 12 s; still one watchdog, same process id; Explorer not started | Holds; the gap in `shell-robustness.md` A1 did not show on this build |
| A2, `/quit` as the shell | The rescue panel, no empty screen. Enter on "Start Roda again" started Roda, Explorer not started | Holds |
| Z01, killed once | New Roda 10 s later, watchdog kept running, Explorer not started | Holds |
| Z02, killed twice 8 s apart | The first kill started Roda in safe mode, the second brought up the rescue panel; Explorer did not start by itself ("Explorer will not start by itself"), "Explorer for now" started it when chosen | Holds; the old expectation "Explorer starts" is out of date |
| Z04, Switch user | Typed "switch user" in the search: "Enter: do it", no question, then the sign-in screen; signing back in showed the same Roda bars | Holds; programs staying open was not tried |
| Z03, sign out, restart, shut down (typed in the search) | Each asks "Are you sure ...?" first. Sign out: the sign-in screen, then a fresh Roda. Restart: the VM rebooted and Roda came back, no Explorer. Shut down: the VM off within 6 s | Holds |
| Z03, Shift at sign-in starts Explorer | Roda started normally. A control run showed Hyper-V's held Shift seen down in 6 of 120 polls over 12 s, so the run shows nothing either way | Not decided; needs a real keyboard |

What this does not show:

- For codes 3, 0 and the kill, the log says the new Roda was "already started" when the watchdog looked, so something other than the watchdog started it in 1 to 2 s; Windows restarting its shell is likely and was not confirmed.
- After the restart in A1 the shell Roda had a different process id when `/quit` ran 80 s later (1464 before, 2620 after); not explained.
- A mouse click on "Start Roda again" through Hyper-V's mouse did nothing, while Enter on the same button worked; panel bug or the input path, not decided.
- In safe mode the control pipes are off (`Program.cs`), so no fault can be made there. A round must start each case from a normal Roda, or two ends in a row hide the next fault.
- Not run: a kill during a restart, E8 (a quoted `Shell` value), the faults ui, pool, timer and hang, the "Show what happened" button, and the search helper's install, update and uninstall (PR #165).

## The Explorer-hosted list

These 14 jobs, marked ⚠ in the tables, decide how much of Windows 11 still works with Roda as the shell. For each, the
VM round answers one question: does it work, does it work after Roda starts its host, or must Roda build it?

Win+X menu, safely remove hardware, AutoPlay, the volume/brightness pop-up, other programs' toasts, their history,
Alt+Tab, Task View, Snap, virtual desktops, Win+., the touch keyboard, touch gestures, and the Settings app.

Two more worked in the 13 Dec VM through Windows' own panels, so they are Has: Cast and Project, and Quick Settings
(890). Win+V left the list on 13 Dec, when Roda's own clipboard history opened.

## Built since 9 Dec with no row above

Not a gap, but the document did not know about them: Win alone and Ctrl+Esc through HSHELL_TASKMAN, the "hold with no
action" list for Windows shortcuts, Win+Shift+T text extractor, a CPU and RAM meter, a mouse and keyboard device item,
the Light/dark and Presenting items, a Wi-Fi scanner window and the location-block handling, search-box commands for
volume, brightness and the radios, timers and a stopwatch, the Machines panel, keep-on-top pins on title bars, and the
hiding of Windows' duplicate volume, network and battery tray icons (7105fb49).

## Order to close the gaps

1. **A second VM round** (`vm-shell-test.md`, scripts in `dev/vm-shell-test`). Re-test every row marked "VM re-test",
   and try what 13 Dec did not reach: safely remove hardware, AutoPlay, gestures, a screen change, dead tray icons,
   sign-out and restart, Shift at sign-in.
2. **What is still Missing and daily:** the Settings app (484; no fix yet), other programs' toasts (487), Snap and
   Task View (the keys are held but nothing answers).
3. **Small taskbar ports from RetroBar (Apache):** 877 tried in the VM 17 Dec (nothing lost beside Explorer), then auto-hide 867 (868, 871, 869 and 903
   built 16 Dec).
4. **Daily-use gaps:** 878's "Most used" group on top (the count and the ranking are built; where the group goes is
   Erlend's choice), 901 Alt+F4 (test it) (870 progress and badge, 881 Settings pages in search, 879, 885 Switch user,
   897 keyboard layout and 900 desktop Recycle Bin built 16 Dec).
5. **Quick Settings:** Bluetooth, brightness and airplane mode are built; battery saver, night light, mobile
   hotspot and the accessibility toggles have no card yet, so they need Erlend's decision first. Bluetooth
   pairing is the open part of 2362A.
