# Roda as a full Windows 11 shell: gap analysis

Written 9 Dec 2026 (main at 188de93, after PR #26). Rows marked "13 Dec" were tried with Roda as the logon shell in
a Windows 11 VM (main at bb00219f). Rows marked "16 Dec" were re-checked against the code on main at a8183972 (about
830 commits later); card numbers point into `ROADMAP.md`, whose status columns were last audited 11 Dec, so the code
decided each row. Rows marked "19 Dec" were re-checked against main at 82183ecd (390 commits after a8183972) by reading
the code, `ROADMAP.md` and `action-centre-handover.md`; no VM run was made for that update. Rows marked "19 Dec, evening"
were changed after the Windows apps work (PRs #473 and #474), tried in a test VM (see "Windows' app host" below), and
rows marked "20 Dec" after the desktop menu fix (PR #477, tried in the test VM before it was merged). The latest
release, Roda 0.4.1375 (18 Dec), is older than all of these: a row that says "not released" is on main only.
Not tried on 13 Dec: safely remove hardware, AutoPlay, gestures, a second screen or a resolution change, PowerToys,
dead tray icons, sign-out and restart, Shift at sign-in.

**Summary (25 Dec).** Of 109 shell jobs, Roda has 63, has 27 in part, misses 15, and 4 are still untried
(24 Dec: 63, 26, 16 and 4; 19 Dec, evening: 61, 26, 18 and 4; earlier on 19 Dec: 57, 28, 20 and 4; 17 Dec: 56, 26, 23 and 4; 16 Dec: 49, 25, 31 and 4;
9 Dec: 40, 15, 50 and 4). The change on 24 Dec is two built jobs, night light and the emoji panel (PRs #622 and #626, on
main only), which went from Missing to Has. The change during 19 Dec is Windows' app host, which Roda as the shell now starts itself (PR #473): the Settings app, the
Windows Update and Display links, other programs' toasts on screen and Alt+Tab went to Has, and Snap went from Missing
to Part. Neither that nor the power-mode change is released: release 0.4.1375 has 57, 27 in part, 21 missing and 4
untried. Of the 13 Dec risks, the fallback from a crash loop was seen working in a VM on 18 Dec, other programs' toasts
reach the status panel, and on 19 Dec the Settings app opened and Win+E, I, R, D and S did their own jobs, not the
Programs menu, with Roda as the shell in a VM. The desktop menu fix of 20 Dec leaves the counts as they are: virtual
desktops stays in Part until the rest of it has been tried as the shell.

**The code cannot settle everything.** A row marked "VM re-test" had its status from the 13 Dec VM run, and code since
then targets it, but only another VM run can show it works. Of the rows still marked Missing, the Explorer-hosted ones
are Win+X, Task View and the touch keyboard.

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
| Run the Run/RunOnce keys and Startup folders | Part | ManagedShell `StartupRunner`. 13 Dec: Edge's Run entry ran; Windows Security's tray program (machine Run key) was not running after sign-in. 16 Dec: no fix for that in the code; the Startup list window (PRs #319-#329) shows and turns off entries, it does not start them. 25 Dec: seen in the VM that everything in the Run keys started twice, by Roda and by Windows' app host, and the Startup folders again when Explorer took over. Now once (`StartupOnce`): the app host starts the Run keys and the Store apps' tasks, Roda the Startup folders, and Roda starts everything `StartupRunner` knows where the app host does not. Tried in the VM the same day: once each, and nothing lost when Explorer takes over early | - |
| Signal "shell ready" to Windows | Has | `ShellHelper.SetShellReadyEvent` | - |
| Restart after a crash, fall back to Explorer | Part | `Watchdog.cs` is now a ladder: restart, safe mode, then a rescue panel (`RescuePanel.cs`), then Explorer; a crash is also counted when Windows restarts Roda first (63c65e36), which fits the 13 Dec symptom (two kills 12 s apart, no Explorer). Shift at sign-in starts Explorer (not retried). 19 Dec: tried in the VM 18 Dec (round 2820 below): one kill restarts Roda, a second soon after brings up the rescue panel, and Explorer starts when chosen. Still open: Shift at sign-in, which needs a real keyboard. 24 Dec: killed once, Roda is ready again after 9 s (VM round of 24 Dec below) | 482 |
| Replace a bar that hangs (not crashed) | Part | Built 14 Dec: `Watchdog.cs` probes Roda's windows and ends the whole Roda after a silent limit, so the ladder takes over. It does not replace one bar alone. Not tried live | 934 |
| Broadcast `TaskbarCreated` so tray icons come back | Has | ManagedShell notification area (not re-read 16 Dec) | - |
| Lock, sign out, sleep, hibernate, restart, shut down | Has | System menu, ManagedShell `PowerHelper`/`ShellHelper`. 19 Dec: VM 18 Dec (Z03), typed in the search: sign out, restart and shut down each ask first and work. 24 Dec: called off on Windows' screen because a program has unsaved work, each of the three left no shell; fixed in PR 630 and tried in the VM (round of 24 Dec below) | 483 |
| Switch user | Has | 16 Dec: "Switch user" in the Roda menu's This PC box and typed in the search ("switch user", "bytt bruker"); it goes to the sign-in screen and keeps the session. 19 Dec: VM 18 Dec (Z04), it went to the sign-in screen and back to the same bars; programs staying open was not tried | 885 |
| Alt+F4 on the desktop opens Shut down | Part | Code is there (`Desktop.xaml.cs`, from Cairo); untested, so one box on every press is not shown | 901 |
| Ctrl+Alt+Del screen, UAC prompts | Has | Windows' own (Winlogon, consent.exe); not the shell's job | - |
| Start-up speed | Part | "Start faster at sign-in" and a loading wheel built (1b624923, 11 Dec); not measured on a real desktop | 498 |

## 2. Start menu and launching

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| All programs, desktop and Store apps | Has | Programs menu, AppGrabber, freedesktop categories | 485, 2370C-2389A |
| Hide, uninstall, reorder | Has | Edit mode (PR #26), "Uninstall..." in the right-click menu | 2383A-2389A |
| Pinned programs | Has | App bar pins; taskbar and desktop icons also sit on top of the menu | 3i |
| Most used / recent programs first | Part | 16 Dec (878): Roda counts each program it starts (`LaunchCounts`, file `programs-used.txt`), adds Windows' own UserAssist count, and ranks the Programs menu search and the box and Alt+Space search by it. Not tried live. The "Most used" group in the strip on top of the menu was built 25 Dec 2026 (4320A) and tried in a VM 26 Dec. VM 17 Dec (E06): programs-used.txt counted Notepad 2 and PowerShell 1 after those starts | 878 |
| Word-start and loose matching | Part | 16 Dec (879): the Programs menu search and the box search (Alt+Space, menu-bar box) need every typed word to start a word of the program's name. No loose matching ("vs" for Visual Studio Code, 880, Later). VM 17 Dec (E06): "win pow" found Windows PowerShell, "ote" found no program (open-window rows still match inside titles), "note pad" found no Notepad | 879, 880 |
| MSI-advertised and shell-item shortcuts | Part | 16 Dec: an advertised (Windows Installer) shortcut that names no program file is resolved to the installed program (`AppGrabberService.ResolveAdvertisedShortcut`). Shell-item shortcuts (no file path) are not resolved. Not tried live | 883 |
| App Paths and PATH programs | Missing | Later | 882 |
| Explorer's right-click menu on entries | Missing | Later; the Programs menu has its own menu | 884 |
| Win key opens the menu | Part | `MenuBarHotKeyService.cs`. 13 Dec: opened when Win went down, so a Win shortcut nothing else handled opened the Programs menu. 13 Dec fix (759b74cb): the menu now opens on a tap of Win (HSHELL_TASKMAN) and on Ctrl+Esc. Not seen in a VM since, nor in Win+Shift+S captures. 19 Dec, evening: with the app host up, Windows sends the lone Win key and Ctrl+Esc to the host, so a keyboard hook (`WinKeyHook.cs`, PR #473) catches both. VM: each opens the Programs menu, typing works there, and a second Win press closes it. Still open: Win+Shift+S captures; in a program run as administrator the hook does not see the key | - |
| Win+R Run dialog | Has | `ShowRunDialogCommand.cs` (Windows' own dialog) | - |
| Win+X power-user menu | Missing ⚠ | Roda's own power tools menu is built (22 Dec 2026, PR 558 and after, cards 3986A-3992A, ROADMAP section 3be). Tried in the VM (22 Dec, 23:00-23:45): Win+X opens it in the middle of the screen, with the power buttons as a foot row, and Esc closes it. It needed the keyboard hook: the app host keeps Win+X from RegisterHotKey (nothing opened before, PR 568). Not tried: a click outside, the right-click on the Roda button, the Tools line, the Admin lines, opening any tool, blur. Left Missing until those are tried | - |
| Jump lists (recent files, tasks) | Missing | Later | 930 |
| Recommended programs to install | Has | "Install programs" window: a list of 77 programs, installed through Spoke-Capio (Chocolatey); the Programs menu itself offers it (902cec4c, 248d6972). Not tried live | - |

## 3. Search

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Find files | Has | RodaFind, RodaSearchHost (now the Spoke-Indago part, not read 16 Dec), menu-bar box, Win+S. 19 Dec, evening: Win+S did nothing with search in the status panel's rail and a bar on every screen; fixed (PR #474). VM: it opens and closes the box | 4c |
| Find programs by typing | Has | Programs menu | 485 |
| Find Settings pages by name | Has | The Settings menu has a search line. 16 Dec (881): the Programs menu search and the box and Alt+Space search also list matching Windows Settings pages (not Control Panel applets or Windows tools), hidden while Roda is the logon shell, where Settings may not open (484). VM 17 Dec (E05, Roda as the shell): "bluetooth" shows no Settings group, as intended; beside Explorer (D05 setup, Alt+Space) "bluetooth" shows a Settings group (USB, Mouse, Radios, Devices) and Enter opened Settings at Bluetooth & devices > USB; the Programs menu search and the menu-bar box were not tried. 19 Dec, evening: with the app host up they are listed as the shell too (PR #473; by the code, not tried) | 881 |
| Sums, commands, open windows by typing | Part | In the box and Alt+Space search only: sums, switch to a window by name, and commands for the clock (timer, stopwatch, and since 16 Dec "week" and "date"), volume, brightness, airplane, Wi-Fi, Bluetooth and dark mode. 16 Dec: lock, sleep, hibernate, sign out, restart, shut down and "my ip" too. "switch user" too (885). "empty recycle bin" too (900). Re-checked in code 16 Dec: the sums and the window switching are in the box and Alt+Space (911, 912 were marked Not built by mistake). VM 17 Dec (E07): "my ip", "week", "date", lock (and signing in again), restart and shut down (each asks first) worked; sleep has a row (not run); hibernate has none in the VM | 911, 912, 913 |
| Web results | Has | A Bing row, last in the box search (5e619e5e, 11 Dec); not shown for sums and clock commands. "Not wanted so far" no longer holds | - |

## 4. Taskbar

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| One button per window, state, close | Has | RodaBar, plus own EnumWindows sweep; a "flat entries" option (PR #334). End now on the button's menu since 16 Dec (871; "End task" until 24 Dec) | - |
| Not-responding and attention states | Has | `IsHungAppWindow`, HSHELL_FLASH | - |
| Bar on every screen, windows per screen | Has | ManagedShell 0.0.374 | 491, 907 |
| Reserve screen space (app bar) | Has | ManagedShell app bar (not re-read 16 Dec) | - |
| Show desktop | Has | RodaBar, Win+D; a right-click on the button minimises only that screen's windows (659c72f9) | 499, 876 |
| Window switcher | Has | RodaBar Switch, Window list | - |
| Auto-hide | Part | Built 25 Dec 2026, off at first, not yet seen in a running Roda. "Hide only when needed" is built as a third choice (25 Dec 2026), not yet seen in a running Roda | 867, 933 |
| Group by program | Part | App bar groups by program; RodaBar does not | 3i |
| Middle-click new copy, Ctrl+Shift as admin | Part | Ctrl+Shift+click as administrator and a menu line "Start a new copy as administrator" built (3c50ce72). 16 Dec: middle-click starts a new copy or closes (Settings > Window bar, shown again), Shift does the other. VM 17 Dec (E01): Notepad works, both ways. On a File Explorer window no new window opened, but Roda started a stray explorer.exe (parent Roda, no window), which ran RunOnce and popped up a cmd.exe window. Fixed in code 17 Dec (File Explorer and Store windows now start nothing, also for Shift+Win+N and the administrator line). VM 17 Dec, by keyboard only: Shift+Win+1 on an Explorer window started nothing visible (no cmd window, no new window) while Shift+Win+2 on Notepad opened a second copy; the middle-click itself and the process list are not yet checked, so the row stays Part | 868 |
| Drag a file over a button | Part | 16 Dec: a drag resting 500 ms on a button brings that window forward; on Show desktop it shows the desktop. VM 17 Dec (E03): the button part works and nothing is dropped. The Show desktop part could not be tried: with the status rail on the right the bar has no Show desktop button (it is a right-click on the Desktop 1 button since 16 Dec), so the drag only works where the bar shows its own foot | 869 |
| Reorder the buttons by dragging | Has | Built 27 Dec 2026, not yet seen in a running Roda. The order holds while the windows are open, also after a change of desktop; Win+1 to Win+9 and the window list follow it | 4381A |
| Progress strip and overlay badge (`ITaskbarList3`) | Has | 16 Dec: the window bar's buttons show a progress strip (green, yellow paused, red error) and the program's badge on the icon, from ManagedShell's window record. VM 17 Dec (E04, a classic console window, Roda as the logon shell): the strip showed amber, red and pale, then green, and the badge dot on the icon, in 36 screenshots. The tooltip text was not checked. A Windows Terminal window gets nothing from a script that sets progress on the hidden console window (the script's limit, not Roda's) | 870 |
| End task, Move, Size on a button | Has | 16 Dec: on the button's right-click menu; End task never ends Roda, Explorer or the Store app host. 24 Dec: the line is "End now", as in the Tasks window (3963A), under a double line with "Unsaved work is lost", and when Windows refuses, Roda asks to try as administrator. VM 24 Dec: all of it works, and "Close" lets Notepad ask about its text. VM 17 Dec (E02): Move and Size work, Size and Move are greyed when maximised, End task ended Notepad with unsaved text at once with no question, and on File Explorer the line is shown greyed | 871 |
| Thumbnail previews and peek | Part | 19 Dec: resting on a window-bar button shows the window's live picture with its title and state (tried in a test VM on one screen; released; RodaPE keeps the text tip). No peek (full-size preview) | 931, 3260A, 3261A |
| Thumbnail toolbar buttons (play/pause in preview) | Part | Built 25 Dec, not seen in a running Roda: previous, play or pause, and next under a window's live picture, for programs that play music or video (4265A). A program's own buttons are not shown: the owner chose the three | 4265A, 3260A |
| Minimise animation into the button | Missing | Decided | 872 |
| Win+1..9 | Has | 16 Dec: Win+N brings forward or minimises the Nth button's window, Shift+Win+N starts a new copy; only where Roda owns the Win keys. VM 17 Dec (E08, Roda as the shell): Win+1 brought a window forward and minimised it again, Shift+Win+1 opened a new copy, Win+9 did nothing (tried with Terminal windows) | 903 |
| Mouse wheel on buttons | Missing | Later | 875 |
| Re-initialise after Explorer restarts | Has | VM 17 Dec (D05, Roda started by hand beside Explorer): Explorer ended and started again twice, Roda kept running, its bars and window buttons stayed right, Windows' taskbar stayed hidden (window check, no flash in 45 frames 0.3 s apart). 25 Dec: the strips of the side panels and a room's own bar were unknown to the new Explorer, and maximised windows went under them until Roda was started again; both now register again (`AppBars.RegisterWithNewExplorer`), and the space was right 4 to 7 s after Explorer's end in the VM. Not tried: Roda as the logon shell when Explorer comes back (the shell flag is read once at start, below). Before the test it was judged Part: bars reopen on `TaskbarCreated` (Cairo code) and the virtual-desktop service reconnects (a30ee358). Re-reading the window list and shell flags is not built, and 16 Dec it was judged not small: ManagedShell already sets its taskbar-list window again and hides Explorer's taskbar again, and the shell flag is read once at start (changing it live is a decision). VM test row D05 | 877 |

## 5. Notification area and system items

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Host other programs' tray icons | Has | ManagedShell; `SystemTray.xaml.cs`, now on the status panel rail. 13 Dec: the Windows Security icon showed only after Roda had been restarted; no fix seen. VM re-test. 19 Dec: the rail shows only the chosen icons and one button opens them all (3707A, released); an icon can belong to a room (3700A, part built), and some start in one (4322A) | - |
| Overflow and hidden icons | Has | `SystemTray.xaml`; 19 Dec: the tray list, `TrayList.cs` (3707A) | - |
| Own icon order, dead icons removed | Missing | Decided | 874 |
| Clock, calendar, world clocks | Has | `Roda.Clock`, now in the status panel; a clock window (card 3100, 16 Dec) | 1909B-1922A, 3100 |
| Task list by the calendar | Has | `ClockTasks.cs` (a `tasks.md` checklist), `PanelWindow.Tasks.cs` | 3w |
| Clock menu tidy-up | Part | The clock moved into the status panel; a left click on the time gives "Roda clock" or "Windows' date and time". Whether the lines in 2420B-2426B are met was not clear from the code | 2420B-2426B |
| Network | Has | Network item, repair, internet check; an airplane row and a Wi-Fi scanner | 486 |
| Tailscale and headscale | Part | `Tailscale.cs` reads the peer list in the Machines panel. The network item does not show Tailscale; no connect, sign-in or headscale code found. 19 Dec: building it in is decided (ROADMAP 3y) | 3w, 3y |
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
| Battery saver, power mode | Part | 19 Dec: a power plan item on the rail switches Windows' power plans and has a Keep awake switch (tried in the VM 18 Dec). 23 Dec: on a PC with a single plan it switches Windows' power mode (tried in the VM 23 Dec). No battery saver: a Settings link only | 899, 3830A |
| Night light | Has | Built 24 Dec (PR #622, on main only): in the Brightness menu a switch, a slider for how warm and a slider to dim further than the screen can by itself, on Roda's own evening and night (16 to 04) or on hours set in the menu. Each screen's normal colours come back when warm ends, when the switch goes off, when Roda ends (also by `Environment.Exit`), at the next start and from the watchdog. Tried in the test VM: the Windows calls (set, read back, restore after a killed process) and the menu's controls with real clicks. The VM's screen shows no colour change, so how it looks was not seen. Not tried: a real screen, a screen in HDR (HDR and wide-colour screens are left alone and named in the menu). Windows takes a ramp only down to half, so the warmest is about 3250 K; Windows' own night light is not detected | 4273A |
| Mobile hotspot | Has | Built 27 Dec: a switch in the network menu that works Windows' own hotspot. While it is on, the menu shows its name, its password and how many devices are connected, with a button to Windows' page to change the name or password. Hidden on a PC that cannot be a hotspot. Reading the state was tried on a PC with Wi-Fi 7 (27 Dec); turning a real hotspot on from Roda was not | 4380A |
| Accessibility toggles | Missing | Not decided; only a Settings link | - |
| Cast (Win+K), project (Win+P) | Has | Windows' own panels open (13 Dec); Roda registers neither key | 902 |
| Media controls (now playing) | Has | `MediaSessions.cs`: the media desktop, the window bar's pictures (4265A) and, 25 Dec, the Now Playing item on the menu bar, which can be moved to the status panel (1927A), tried in the VM on one screen | 3m, 1927A |
| Volume and brightness pop-up on the keys | Untested ⚠ | Explorer draws it. 13 Dec: volume up showed nothing, but Roda's volume button was greyed, so not conclusive | 902 |
| Windows' own Quick Settings panel | Has | Opens with Win+A and `ms-availablenetworks:` (13 Dec); no Roda code | 890 |

## 7. Notifications

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Roda's own alerts, history, urgent toast | Has | Action centre, `AlertCenter.cs`, `ToastWindow.cs`; a rail bell with four levels (840e108b) | 3f, 1774 |
| Do not disturb, full-screen quiet | Has | `DndPolicy.cs` (manual, full-screen, Presenting); the switch is the rail bell: Full Alert, Quiet Alert, Do not disturb, Presentation Mode. It is not on the clock | 894, 3055A |
| Other programs' toasts on screen | Has ⚠ | 19 Dec: Roda reads Windows' toasts into the status panel (`WindowsToastAlerts.cs`, on by default, released). VM 17 Dec, Roda as the shell: they reached the panel. By the code they also pop up as Roda's own toast with the bell on Full Alert (not noted as tried). Hiding Windows' own banner (3271C) is unproven: that VM showed no banner even with the option off. 19 Dec, evening: with the app host, Windows' own banners show as the shell, and Roda's hiding of them was seen working (first trial). Not checked with the built-in start: whether one shows twice | 487, 3270A-3277B |
| Other programs' notification history | Has | 19 Dec: Windows' toasts are listed in the panel and kept across restarts; dismissing works both ways; Open starts the app, not the exact message. VM 17 Dec, Roda as the shell: seen working. Released | 487, 1764 |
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
| Alt+Tab | Has ⚠ | 13 Dec: switches windows, but draws no switcher. No Alt+Tab code in Roda. 19 Dec, evening: with the app host Windows draws its switcher with previews (first trial; not tried again with the built-in start) | 902 |
| Task View (Win+Tab) | Missing ⚠ | 13 Dec: Win+Tab opened the Programs menu; the key is now held with no action (759b74cb). `TaskViewCommand.cs` is not offered when Roda is the shell. 19 Dec, evening: with the app host, which now takes Win+Tab, Task View still did not appear (first trial). 20 Dec: the desktop menu, now shown as the shell, has its Task View line greyed there, without saying why. 25 Dec: Roda's own overview of windows and desktops is built for both (4321A, `DesktopOverview.cs`); not tried in a VM yet | 484 |
| Snap layouts, Win+arrows | Part ⚠ | 13 Dec: Win+Left and Win+Z opened the Programs menu; nothing snapped. The keys are now held with no action; nothing snaps. 19 Dec, evening: with the app host Win+Left snaps (first trial). Snap layouts (Win+Z, the maximise button) not tried | 902 |
| Virtual desktops | Part ⚠ | `Roda.VirtualDesktops`; registry fallback; until 19 Dec there were no desktops as the shell (1862C). 14 Dec: read off the UI thread and full control back after an Explorer restart (a30ee358); VM re-test. 19 Dec: every screen but the main one has desktops of Roda's own (2340A-2355C; tried 17 Dec in a VM with three screens, with Explorer as the shell; not released). The main screen still uses Windows'. 19 Dec, evening: with the app host Windows' desktops work as the shell (Win+Ctrl+D and switching, first trial), but Roda's own switcher did not show on the menu bar (built-in start). 20 Dec: it shows them (PR #477: Roda had looked only for Explorer's taskbar; not released). VM: switching, the list, New and Close this desktop, also after a host crash. Not tried as the shell: renaming, the mouse wheel, moving a window to a desktop, show on every desktop, the per-screen desktops, several screens. Safe mode has no desktops. Roda's own desktops on the main screen (1862C) are not built | 494 |
| Feature desktops, Machines menu | Has | Roda's own | 3l-3n |

## 10. Keys, input and accessibility

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Win, Win+D, E, R, S, I, Pause | Has | `ShellHotKeyService.cs`. 13 Dec: D, E and R worked, I opened Control Panel, S opened the Programs menu; Pause not tried. Win alone and Ctrl+Esc now come through HSHELL_TASKMAN (759b74cb). 19 Dec, evening, with the app host: Win, Ctrl+Esc, D, E, R, I, S and Alt+D worked in a VM, Win and Ctrl+Esc through the keyboard hook; Pause not tried | 499 |
| Which Win shortcuts Windows still handles | Has | Known (13 Dec): Windows answers A, K and P; Roda answers V, D, E, R, I, S and Shift+S. Since then Roda also holds X, Z, N, Tab, the four arrows and period with no action, so nothing answers them. 19 Dec, evening: the app host takes further keys when it starts (Win+X, Z, Tab, F, G, W, PrtSc and many Win+Ctrl and Win+Alt ones; measured in a VM), so Roda's hold on X, Z and Tab no longer applies. Roda holds its own shortcuts before starting it. 24 Dec: Win+. now opens Roda's own emoji panel (4270A), so it is no longer a key held with no action. 25 Dec: Win+Tab opens Roda's overview (4321A), through the keyboard hook while the app host is up, as Win+X does; not tried in a VM yet | 488 |
| Clipboard history (Win+V) | Has | Roda's own history (`Roda.Clipboard`, `MenuExtraHotKeyService.cs`); opened in the 13 Dec VM | 902 |
| Emoji panel (Win+.) | Has | Built 24 Dec (PR #626, on main only): Roda's own panel (`EmojiPanelWindow`) opens on Win+. under the text cursor of the program in front, or in the middle of the screen. A search in Norwegian and English, a Recent tab and nine group tabs; the pick is typed into the program in front with Unicode keyboard input. Tried in the test VM with Roda as the shell, in Notepad and in Windows Terminal: the key, search, a pick with Enter, a click and the arrow keys, a joined emoji and a flag, Esc and a click outside. Left out: GIFs, kaomoji, stickers, a skin tone picker and six joined emoji the font has no picture for. Not tried: the owner's own screens (several screens, scaling), a program run as administrator, programs that ignore Unicode keyboard input. Before this: 13 Dec the key opened the Programs menu; 19 Dec, evening, no panel with the app host either | 4270A |
| Screen grab (Win+Shift+S) | Has | Roda's screen grabber; Win+Shift+T is a text extractor | 3d |
| Touch keyboard | Missing ⚠ | Explorer's tray button starts it; nothing in Roda. 13 Dec: starting TabTip opened no window the test could see | - |
| Touch and touchpad gestures | Part ⚠ | Three- and four-finger swipes are Explorer's, and work with Roda beside it (a laptop, 27 Dec); with Roda as the shell they have not been tried. Each can be given to Roda instead (Settings, Keys; `TouchpadSwipeService.cs`). A touch screen has not been tried | 4279A |
| Screen reader names on Roda's own controls | Part | `AccessibleNames.cs` names a button or a menu line by the words it shows, and one with only a drawing by its tooltip (cb13e285, 25 Dec). Not tried with a screen reader | - |
| Narrator, Magnifier keys | Has | Windows' own | - |

## 11. Look and settings

| Job | Status | In Roda / what is missing | Cards |
| --- | --- | --- | --- |
| Light and dark mode | Has | `WindowsMode.cs`, theme service | - |
| Roda's own themes | Has | | 3o |
| Windows' accent colour | Missing | 19 Dec: no longer read; the unused reader was removed in the code review (455729e5) and no theme follows Windows' colour. Later | 1882B |
| Screen added, removed, DPI changed | Part | Handled; the .NET 10 fix untested with a screen change. 19 Dec: switching virtual screens off and on was tried with the per-screen desktops (VM, 17 Dec); a real monitor unplugged was not. 25 Dec: three screens in the VM, going and coming back in every order, another scale and another main screen while Roda runs: the bars follow and the windows come back (below) | 908 |
| Settings app (ms-settings) | Has ⚠ | 13 Dec: `ms-settings:` and `ms-actioncenter:` links failed with error 0x80040900; classic Control Panel worked. 16 Dec: no fix for the error. The Settings menu greys the Windows pages in shell mode and says why (2049A). 19 Dec, evening: Roda as the shell starts Windows' app host and Settings opens (PR #473; VM: at a fresh sign-in, after a host crash and after a Roda crash). Not in safe mode, which runs without the host; `ms-actioncenter:` not tried | 484 |
| Windows Update, Display links | Has | Pages in the Settings menu (`WindowsSettingsPages.cs`) and a default pin for Windows Update; 19 Dec, evening: no longer greyed as the shell while the app host is up (PR #473). VM: an alert's "Open Windows Update" button and `ms-settings:display` opened Settings, and the Settings menu showed no greyed lines. The old "Windows tools strip" is gone | 1778 |
| Roda's own updates | Has | `SettingsUpdatesPanel.cs` (Check now, Update now, Go back, Update all), `RodaUpdater.cs`, a daily check; PR #19 is in main. The installer end to end was not tried. 19 Dec: updates are now read from one signed manifest (8f07c952; not released) | 490, 500 |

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

## Windows' app host (19 Dec 2026, evening)

Roda as the logon shell now starts Windows' `ShellAppRuntime.exe` before anything of its own takes the shell window
(PR #473). The host is started again if it ends, and is ended before Explorer is started. Beside Explorer, and in
RodaPE, none of this starts. Tried in a test VM, Windows build 26200: first with the host started by hand before Roda
(the "first trial"), then with the built-in start.

| What | Tried with | Seen |
| --- | --- | --- |
| Settings | built-in start | Opens at a fresh sign-in, after a host crash and after a Roda crash |
| Win alone, Ctrl+Esc | built-in start | Roda's Programs menu |
| Win+E, I, R, D, S (PR #474), Alt+D; the desktop's right-click menu | built-in start | Work |
| Host crash, Roda crash, rescue panel to Explorer | built-in start | All recover; Explorer takes over and the host ends |
| Start-up cost | built-in start | 0.3 to 0.5 s |
| Alt+Tab, Win+Left snap, Windows' virtual desktops, banners and Roda hiding them | first trial | Work |
| Task View; emoji panel | first trial | Did not appear (Roda holds Win+. itself) |
| Roda's own desktop menu on the menu bar | built-in start | Did not show, though it did with Explorer as the shell. Fixed 20 Dec (PR #477) |
| A click on Roda's wallpaper | built-in start, 25 Dec | Put the whole desktop in front of the open programs, every time: the host holds Windows' shell window, so Roda's desktop was an ordinary window. Fixed 25 Dec: Roda keeps it under all others itself |
| A program's new window while Roda is in front | test VM, 27 Dec | It opened under the wallpaper, with only its taskbar button to show for it: Windows puts such a window behind the one in front, and the desktop is an ordinary window where the host holds Windows' shell window. Fixed 27 Dec: while one of Roda's windows is in front, the desktop goes under all others again each time a window opens |

Not tried: lock and sleep, media keys, several screens, whether a notification shows twice, Windows build 26100.

Limits: in a program run as administrator Windows' Start menu should still open on the Win key (from how the hook works,
not tried); safe mode runs without the host; the host keeps further Win shortcuts for itself.

## VM round of 22 Dec (an old build, 0.4.1323)

**This round did not test main.** The VM held Roda 0.4.1323+92e248138f, files dated 17 Dec 2026, not the 0.4.1526
(449058c4) it was meant to hold; the deploy never reached it. That build predates the Windows app host of 19 Dec
(`WindowsAppsHost`, PR #473): neither it nor `WinKeyHook` is in its DLLs, and `ShellAppRuntime.exe` was not running
after a fresh sign-in with no Explorer (checked 22 Dec, 18:15 to 18:21). So nothing below says anything about what the
19 and 20 Dec rows describe; read every line as "the 17 Dec build did this". A re-run needs a current build in the VM.

Roda 0.4.1323 as the logon shell of user Roda-Test in the Hyper-V VM win11-test (Windows build 26200.10251, 1024x768),
13:02 to 13:40. Every verdict is read from screenshots of the VM screen with keys injected by Hyper-V; nobody watched
live. A screenshot cannot judge what lasts under about 3 s, sound, touch, a second screen or the mouse (the injected
mouse had no visible effect on the VM). **Explorer was not running at 13:02 but was from 13:14** (a File Explorer window
was opened on the results folder; closed at 13:31, one windowless explorer.exe stayed). Every row below except A01 to A03
was therefore judged with explorer.exe alive. The table does not change the status words or the counts at the top: that
is for the owner after he has read it. Not run: Z01 to Z04, D01, D03 to D05, E01 to E03, E05, E09, B17 to B19, C03.

| Row above | 22 Dec in the VM | Reads against the table |
| --- | --- | --- |
| Win+V | Roda's own clipboard panel opened | Agrees (Has) |
| Cast (Win+K), project (Win+P), Quick Settings (Win+A) | Windows' own flyouts opened (Cast: "connect a cable"; Project: cannot project; Quick Settings) | Agrees (Has) |
| Windows' own Quick Settings panel | `ms-availablenetworks:` opened Quick Settings, not the network page | Part: the link opens the panel only |
| Settings app (ms-settings) | `ms-actioncenter:` failed with error 0x80040900 after about 40 s, no window. Win+I opened an "All Control Panel Items" Explorer window, not Settings | Not comparable with "Settings opens" (19 Dec): this build has no app host |
| Alt+Tab | No switcher drawn with Alt held 1.2 s | Not comparable with 19 Dec, evening ("Windows draws its switcher"): this build has no app host |
| Task View (Win+Tab) | Nothing appeared | Agrees (Missing) |
| Snap layouts, Win+arrows | Win+Left did not snap; Win+Z showed nothing | Not comparable on Win+Left (19 Dec: snaps, with the app host); Win+Z agrees (not working) |
| Virtual desktops | Win+Ctrl+D: Ctrl+D reached the terminal as ^D; 0 desktops in the registry | Not comparable with 19 Dec, evening (works with the app host): this build has no app host |
| Win+X power-user menu | Nothing appeared | Agrees (Missing) |
| Emoji panel (Win+.) | Nothing appeared | Agrees (Missing) |
| Touch keyboard | Nothing appeared; the VM has no touch screen | Agrees, not conclusive |
| Win+N (notification centre) | Nothing appeared | Not in the tables above |
| Other programs' toasts on screen | A test toast gave no banner; Roda's bell went from 2 to 3 | Part: it reached the status panel, no banner seen |
| Which Win shortcuts Windows still handles (D02) | Win+E opened This PC in Explorer; Win+I opened Control Panel; Win+S showed no flyout at 3 s; Win+D showed the desktop and a second press restored the windows. Win+L, Win+Shift+S, Win+Ctrl+Left/Right not tried | Win+E and Win+I opened Explorer windows, which needs explorer.exe running: not a clean shell-only result |
| Recycle Bin | The icon sits on the desktop with the empty picture. Delete, full picture, menu and double-click not tried (mouse) | Part: icon seen only |
| Progress strip and overlay badge | Not judged: the script's pixel probe read nothing for all five states and three-second screenshots showed no strip | Not confirmed; could be missing or a timing miss |
| Win+1..9 | Win+1 on Windows Terminal (button 1) minimised it; a second press brought it back; Win+9 did nothing visible. Starting a closed program with Win+N not tried | Part: bring forward and minimise seen |
| Most used first, word-start matching (E06) | Alt+Space opens the search. "notep" lists Notepad; "note pad" lists no program. Enter straight after typing opened Find files (the "Fast file search is off" row), not Notepad; Down then Enter launched Notepad. Counts not re-read after the launches | Matching agrees; counting after launches not confirmed. New: Enter with no row picked goes to the Find files row |
| Typed commands (E07) | "my ip" 172.27.132.15, "week" week 52, "date" Tuesday 22 December 2026, "restart" shows Restart the PC (asks first) | Agrees; lock, shut down, sleep, hibernate not tried |

## VM re-run of 22 Dec, evening (main at 72af0848)

Roda 0.4.1550+72af0848a2 as the logon shell of the same VM, 19:26 to 19:31, after a fresh sign-in with no Explorer:
`ShellAppRuntime.exe` was running (started 19:26:57) and explorer.exe was not (checked 19:28). Same limits as above:
screenshots with keys injected by Hyper-V, nobody watching live. It answers the five rows that read "Not comparable".

| Row above | In the VM on 0.4.1550 | Reads against the table |
| --- | --- | --- |
| Alt+Tab | Windows' own switcher with window previews appeared | Agrees (Has) |
| Snap layouts, Win+arrows | Win+Left snapped the terminal to the left half. Win+Z not tried | Agrees on Win+Left |
| Virtual desktops | Win+Ctrl+D made "Desktop 2" (shown on the menu bar); Win+Ctrl+F4 closed it | Agrees (switching and New work) |
| Settings app (ms-settings) | `ms-settings:` opened Settings; `ms-actioncenter:` opened the Notifications panel with the earlier test toast | Agrees, and `ms-actioncenter:`, not tried on 19 Dec, works |
| Win+I | Opened "All Control Panel Items", not Settings | Agrees: Win+I is Roda's own key for Control Panel (`ShellHotKeyService.cs`, `OpenControlPanel`). Windows 11 itself opens Settings on Win+I; whether Roda should follow that is not decided |
| Win+E, Win+S, Win+D | Win+E opened a This PC window (caught while loading); Win+S showed Roda's search box; Win+D showed the desktop | Agrees |

Not tried in this re-run: Win+Z, Win+Shift+S, Win+L, Task View, Win+X, Win+., the touch keyboard, the progress strip,
anything with a second screen.

The Prepare script's old default `-TestUser rodatest` (now required, PR #546) is not this VM's user (`Roda-Test`): it put its starter in the wrong
profile, and the build never reached the VM until the starter was made by hand in the right one.

## VM test of 22 Dec, 19:42 to 19:44 (main at 72af0848)

Same VM and build as the evening re-run (0.4.1550+72af0848a2, app host up, no explorer.exe: the test script's own facts
read "Explorer running: False" at 19:43). Same limits: screenshots with keys injected by Hyper-V, nobody watching live.

| Row above | In the VM | Reads against the table |
| --- | --- | --- |
| Snap layouts, Win+arrows | Win+Z showed Windows' Snap layouts flyout (four layouts) | Agrees: Win+Left and Win+Z both work with the app host; the maximise-button flyout not tried |
| Win key opens the menu (Win+Shift+S captures) | Win+Shift+S started the snipping overlay ("Drag to crop ...") | Closes the "still open: Win+Shift+S" item for a normal (non-administrator) program; the capture itself was not completed |
| Win+X power-user menu | Nothing appeared | Agrees (Missing) |
| Emoji panel (Win+.) | Nothing appeared | Agrees (Missing) |
| Task View (Win+Tab) | No Task View. The menu bar title changed to "Desktop 1" and the terminal's bar button dimmed; nothing was drawn | Agrees (Missing) |
| Win+N | Nothing appeared | No row for it |
| Progress strip and overlay badge | Not seen: 18 screenshots about 0.8 s apart over the 15 s test step showed no strip on the button, and the script's pixel probe read zero for every state. The button is Windows Terminal's (it hosts the test's console), which may not forward taskbar progress | Agrees (Has), seen at 19:56 with a program that sets progress on its own window (a WPF window, `TaskbarItemInfo`, one state every 4 s): green at 60 %, yellow paused, red error, a pale strip indeterminate, green at 80 %, then none, on the program's own button. The overlay badge (red dot) and the strip's length were not checked. The 19:44 miss was Windows Terminal's button, which does not forward progress; the old build on 22 Dec, 13:35 showed the same miss for the same reason |

Not tried: Win+L, anything needing the mouse (middle click, drag, right-click menus), Task View's own keys once open,
the touch keyboard, a second screen, Z01 to Z04.

## VM round of 24 Dec (the design review's fixes, PR 630)

Roda as the logon shell in the `Roda-Test` VM (one screen, 1024x768, no network, no sound device), builds 0.4.1715 to
0.4.1733 of the pull request's branch. Clicks and keys were sent through Hyper-V or by a helper in the session; the
verdicts are read from pictures, Roda's logs and the files afterwards. What failed was fixed on the branch and tried
again, and the table says how the last try went. "Before" was seen in the VM on a build without the fix, except where
it says [I]: read in the code.

| Case | Before | With PR 630 |
| --- | --- | --- |
| Shut down, restart or sign out from Roda's menu with unsaved text in Notepad, then Cancel on Windows' screen | A black screen: the text was safe, but no Roda and nothing to start it with | Roda is back after 5 to 9 s, the text is still there |
| The same from the rescue panel | A black screen | The panel is back within 1.5 s |
| Shut down for real | Not timed | Off 11 s after Roda's own question, 15 s after the rescue panel's |
| Ctrl+Alt+Del, Shut down, with the rescue panel up | The panel held it up, still after 28 s | Only the program with unsaved text holds it up |
| The rescue panel after `/quit` with Notepad in use | Behind Notepad | On top, and Notepad keeps the keyboard |
| "Explorer for now", and Explorer by itself after half a minute | A second Roda came up beside Explorer | Explorer alone |
| "Start Roda again" and "Run a program" on the panel | Not compared | Work |
| Roda killed | Not compared | Ready again after 9 s |
| Roda's folder moved, same drive, from Settings | The window that moves it ended with an error before it began [I]; that fixed, the rescue panel covered it and the move stopped | Moved, Roda back about half a minute after the press, never an empty screen. 1,173 files, the same names and sizes but for logs and lists written since. The logon shell and the parts list name the new place |
| The move called off, to another drive letter (`subst`) | Not compared | Roda back in about 7 s, nothing left of the copy |
| The same move with a file this account may not read | The move stopped | The file stays, the window and a note in the log name it, the rest moves |
| "New password" | In the clipboard history's file as plain text | Not in the history or its backup, off the clipboard after 30 s; what is copied meanwhile is left alone |
| "Close" and "End now" on a window button | "End task" ended Notepad at once (17 Dec) | Close lets the program ask, End now ends it at once and says so, and a program run as administrator gives Roda's question, then Windows' |
| By keyboard: Programs, Machines, Files, the desktop list, Night light, Keep awake, the power plans, Timers and alarms | Not compared | Lines, headings, buttons and choices are reached and seen, Space and Enter press them, Esc closes |
| The Windows key | Not compared | Opens Programs (one screen) |
| Switched-on buttons in the seven themes, Dark's amber hover, the information stamp in Wood Light, the dialogs in Metal Dark | Not compared in the VM | Can be read; the hover shows |
| Norwegian: the status panel's clock card, the wheel's theme names, the question before a shutdown | Partly English; the days "On" and "To" read "På" and "Til" | Norwegian |

Not tried: a sound device, the download question (no network), a real second drive, "Show" on a Tailscale computer, the
saved keys' filter, a console game's missing system file; on the rescue panel Start with extras off, Task Manager, Sign out,
Restart and Show what happened. Tried the day after, in the next section: Roda beside Explorer, more screens, Cancel in the
three seconds Roda's own files are copied, and RodaPE.

Seen and left then, since main had it too. All but the last two points have been fixed since (24 and 25 Dec), from reading
the code. The first eight (PR 646) were then seen to work, in the round of 25 Dec below:

- Glass: the open status panel's blur covered the menu bar from the panel's edge to the clock. The panel's window begins
  under the bar now. It was cut off there before, and Windows' blur does not heed the cut.
- An alarm typed as "0730" was refused without a word, and a timer's length typed before Esc stayed in its box. "0730",
  "730", "7.30" and "7" are understood; what cannot be used is said under the boxes; Esc empties them.
- In a room on the only screen the clock was cut off after a start: it stood on the border between the menu bar and the
  room's own bar. It keeps to the menu bar's line.
- "New machine" opened without the keyboard in "Name", and a remote machine's editor had an empty row.
- The Settings menu mixed two languages for a moment after a start; its "Results" and "Pinned" stayed English, as did
  sentences on the AI page. The menu's texts are translated as they are made.
- The bell's tooltip came up in the screen's corner while the data room was there. PR 630 had cured it already: the
  room's chosen tab grew at every layout, so Roda was never done laying out and a tooltip never got its place. Tried
  with the room's window alone: with the old line the tooltip stands at 0,0, now at the pointer.
- Settings, Look: the "Icons:" box stood 8 pixels off the others.
- Names for a screen reader, missing or English: the rows in Programs and in the bell, the status panel's Sleep, Sign
  out, Restart and Shut down, the desktop's icons, the boxes and "More" buttons in Machines, and every name set inside a
  list's template. "On the rail" in the tray list was saved by a click only, not by a screen reader's toggle.
- Found with the names: other buttons and lines whose words stand beside an icon had no name either, among them the
  desktop button, the folder menus, the program panel's lines and a room's programs. They are named by the words they show,
  and the boxes for timers, alarms and tasks have a name (25 Dec). Tried in tests only, not with Narrator.
- Found with those: only the drawing said which one is chosen of the program panel's tabs, the choices in the Settings menu
  and the desktops in the desktop menu, and that a program or an Android app runs; a screen reader is told now. The Data
  room's tabs, their pencils and "+", and the Settings menu's pinned buttons were only drawn; they are buttons that Tab
  reaches. Tried in those windows alone, with key presses and a program that reads the screen as a screen reader does; not in
  a running Roda and not with Narrator. The program panel still cannot be reached without the mouse: design.md, section 11.
- Found with those: with Roda in Norwegian, a name that is one of Roda's words too was shown translated: a program called
  "Settings", a desktop called "Home", a chat called "Family". Programs (Windows' own too), windows, Android apps, desktops,
  machines, games, chats, alarms, jobs and what the Data room holds keep their names now, on the screen and for a screen
  reader, and Roda's sentences around a name are Norwegian (25 Dec). Tried in Norwegian with the program panel, the desktop
  menu, a room's bar and wallpaper, the games, Machines, the chats and the Data room, each alone on a desktop nobody sees;
  the rest is read in the code. Not tried in a running Roda or with Narrator. A name in an alert is still translated.
- Fixed after those (25 Dec): a menu line that is ticked because it is the one in use (an Android app's window size, the
  clock's faces, a program's category) says so, and one that is turned on and off (the clock's "Pin the box", a web app's
  browser, a window or a program on every desktop) is a switch. The Data room's dialog has names on its boxes, and its row of
  places keeps the keyboard when a place is added or taken away. In Norwegian the Settings menu's headings are no longer read
  as "Fold sammen sammen System", and "+ place", "+ link", the program panel's "(pinned)" and "(running)", and the current
  theme in the list of themes are Norwegian.
- Fixed after those (25 Dec): a screen reader is told which speaker is the chosen one in the volume box, for the PC and for one
  program, which step the power plan and the idle timers stand on, which group the Tasks window shows and which network is
  in use, whose name no longer begins with "✓". In Norwegian the clock menu's lines for its faces and the title over a new
  place in the Data room are Norwegian. Read with UI Automation in Norwegian, each part alone on a desktop nobody sees, the
  volume box's and the Wi-Fi list's rows with made-up names; not tried in a running Roda or with Narrator.
- Fixed after those (25 Dec): a power plan that is in use says so in the menu and in the plan editor, where the chosen one is
  told too; Tab reaches the filters over the editor's table; the volume box's line names the speaker in use, and a speaker
  called "Speakers" keeps its name in Norwegian.
  In the editor's table Tab reaches the headings that fold, which say if they are folded, and each box and "back" button is
  named by its setting.
- Not fixed, found with those by reading: a power plan the person called "Fast" is shown and read in Norwegian, since every
  plan's name is looked up.
- Not fixed, choices of look: the keyboard's frame cannot be seen on a thing that is all accent colour (a switched-on
  button, a chosen card), and tooltips are Windows' white box in every theme. The Data room is light in every theme: in the
  dark ones the keyboard's frame is faint there and "+ place" is dark blue on a dark button, and in Glass the words on its
  other buttons can hardly be seen.

## VM round of 25 Dec (PR 646)

Build 0.4.1743 in the `Roda-Test2` VM, one screen, no graphics card: as the logon shell in Norwegian (Glass, Dark and Metal
Light, the panel on either side, 1600x1200, 150 percent, the menu bar at the bottom), and most of it again beside Explorer,
in English and partly in Norwegian. Names were read with UI Automation, not with Narrator. What the pull request set out to
fix works. Not tried: two screens, RodaPE, a graphics card.

Seen there and fixed since (25 Dec, PR 680), and seen to work in the second round below unless it says otherwise there:

- The Settings menu took 5 to 12 seconds to open in Norwegian, and once over 20: the watchdog ended Roda and started it again.
  The translation asked each text for its `Inlines`, and WPF answers that with a layout of all of Roda's windows: 148 for one
  opening, where English has 2. Fixed in PR 708, and tried in the VM: from the click until it is drawn, 1.2 seconds, as in
  English. The real menu on a hidden desktop of the build PC took 4.6 to 8.3 seconds before, and 0.2 to 0.9 now. (There the
  first opening after a start was quick before too, unless a UI Automation client listened.)
- Glass: the clock at the corner had a darker ground than the bar it lies on. The two see-through grounds added up; on the
  bar the clock has none of its own now.
- A screen reader found nothing on the pages of Roda's settings window, only the tabs, and the boxes there had no name.
- Programs and settings found by a search in Programs were not read. WPF gives a plain list rows of its own for a screen
  reader, and a row found again by the next letter kept its old line there, off the screen.
- Rows in the clipboard history and the search box were read by the name of their class. So were those of the networks, the
  tasks, the Startup list and the printers, found by reading.
- A machine called "Kontor_PC" was read as "KontorPC".
- The arrow keys did not work in the menu of the power button, nor in the other menus with a title line and a cross.
- Still English in Norwegian: "No alerts." and the other headings of the alerts, "once" under an alarm, the lines of the
  search box and of the clipboard history, and the tooltips of the network, the desktop switch and the panel's pin.

Seen there and still open:

- As the logon shell, a click on the empty desktop puts it in front of every window. Windows no longer keeps ManagedShell's
  shell window down since the app host holds that place (19 Dec), and the desktop is a child of it.

### Second round, 25 Dec (PR 680 and 681 together)

The same VM, one screen of 1024x768, as the logon shell in Norwegian. Names were read with UI Automation. Both pull requests
do what they say, with a web page open in the Data room too. Not tried: Narrator, two screens, RodaPE, a graphics card, and
of PR 680 the rows of the tasks, the Startup list, the printers and the Wi-Fi networks.

Seen there and fixed in the same pull request:

- Still English in Norwegian: the theme in use in the menu of themes, and two lines of the network menu. Tried again there.
- The text boxes of the search and of the keyboard menu had no name for a screen reader. Not tried again.

Seen there and still open:

- With another program in front, no menu on the rail gets the keyboard: the arrows and Esc go to that program, and a click there
  leaves the menu open. So the arrow keys in the power button's menu, fixed above, work only with a window of Roda's own in
  front. PR 691 (3153A) gives every menu the keyboard, and gives it back.
- With the menu bar at the bottom, the clock's ground in Glass is still darker than the rail.

## VM round of 25 Dec (Roda beside Explorer, three screens)

Roda beside Explorer in the `Roda-Test` VM: first on its own screen (1024x768), then with two virtual ones (1920x1080)
from a driver that went again with the round. They stood side by side, or above and to the left of the main one, some at
another scale. Builds 0.4.1739 to 0.4.1810: main as it was that day, and the fixes. What failed was fixed and tried
again; the last column says how the last try went. "Before" was seen in the VM on a build without the fix.

| Case | Before | Now |
| --- | --- | --- |
| Roda's watchdog | None after 2 of 9 starts by something else than Explorer, and after 2 of 3 starts within five seconds of Exit Roda | One after each of 12 such starts |
| Shut down, restart or sign out with unsaved text, then Cancel | Not compared | Roda is back after 5 to 6 s, the text is still there |
| Roda's folder moved, also to another drive letter (`subst`) and back; called off in the window that moves it, or while Roda copies its own files | Called off in the window: an empty folder stayed that only an administrator could delete | Moved, and Roda is watched in the new place. Called off, nothing stays |
| Menus and flyouts with the keyboard (3153A) | One opened with its key did not answer the arrows or Esc, those of the rail never had the keyboard, and after Esc typing went to the bar | Each takes the keyboard, and gives it back after Esc, Alt+F4, a second click or a click beside it |
| Alt+F4 in the status panel, the clipboard history or the emoji panel | Gone until Roda was started again | Closed, and there again at the next click |
| A screen with windows on it becomes a room | They were only centred there, and a minimised one came up | They go to a screen that is free |
| The status panel and the program panel | An empty column at each free right edge; the pointer opened the status panel from the screen beside it; the program panel slid in over that screen | The panel and its column stand on one screen, and neither panel is drawn over the one beside it |
| Another scale, or another main screen, while Roda runs | The menu bar and the window bar kept their size until Roda was started again. An empty strip above a room's bar, or under the window bar | The bars follow in some seconds, with no strip |
| Screens unplugged and plugged in again, one or more, in every order | Windows stayed on the main screen, or minimised | They stand where they stood, also those on a desktop that was not shown |
| A room's screen goes and comes back | A media program could come back on another screen | The room and its programs are back, also in a place drawn by hand |
| Only the room's screen is left | The rail lay over the room, and an alert came for every other window | The rail has its own space, and no alerts |
| All screens go at once | The menu bar stopped with an error | No error |
| "Keep here" beside the rail (4257A), with a real drag | 2 pixels wide, which could not be seen | It shows. A shortcut went in from the desktop, and out into a folder on another screen |
| A place drawn by hand in a room, and drawn again (4260A, 4311A) | Not compared | Windows Media Player opened exactly there, moved when it was drawn again, and stayed after Esc |
| RodaPE, started once as the shell | The search icon was black on black | It starts, its menus and its search work with the keyboard, and the icon shows |

The last build was also tried for a moment with Roda as the shell: the Windows key, Win+X and Win+. take the keyboard and
give it back, and the bars follow another scale and the menu bar moved to the bottom and back.

Not tried: real monitors (all were virtual), a screen that goes within half a minute of a start, the volume flyout (no sound
device), sending to a device from "Keep here", touch, and, with Roda as the shell, a click on the empty desktop beside an open
menu: the desktop then no longer gets the keyboard, a rule that came after the round.

Seen and left:

- As the shell, a room's bar stays where it is when the menu bar is switched off, with an empty strip above it: Explorer is
  not there to tell it.
- Two monitors of the same make without a serial number count as one: a room can come up on the twin when its own is gone.
- Every bar that takes its place tells the others to take theirs, about 1,000 times in all at a start with three screens
  and again when a screen comes back. Main did the same before.
- Two quick clicks on Shut down in the status panel ask twice.

## VM round of 25 Dec, evening (the choices of look, PR 704)

The twelve choices of look (4330A to 4341A) in the `Roda-Test` VM: Roda beside Explorer on the VM's own screen (1024x768) and
a virtual one (1920x1080), and at the end for a moment as the shell. Builds of the pull request's branch with main as it was
that evening. The verdicts are read from pictures and from the colours on the screen.

Faults of the choices themselves, not seen in the drawings made off screen, fixed on the branch and seen right afterwards:

| Fault | Now |
| --- | --- |
| The wheel on the menu bar was black in every theme, so nearly gone in Metal Dark, Dark and Glass (4339A) | The colour of the icons beside it; black on Wood Dark's brass only |
| On Wood Dark's brass the brightness sign, the power plan's arc and the arrows beside the desktop's name were not black (4339A) | Black. The battery and the small dots had the same fault in the code; they were not on the VM's screen |
| The headings in Programs kept the accent colour (4336A) | The text's colour, or the box's own |
| The button to press now in a question had no bold text (4335A) | Bold in all seven themes |
| The chosen line in the Tasks window had no mark (4334A) | A 3 px mark beside the stripe that says whose the task is |
| The time on the menu bar was not in Roda's font (4341A) | Jost |

An older fault was fixed too: "Block" was cut off in the Clock window.

| Tried | Result |
| --- | --- |
| The time on the screen without the panel: the click's menu, the right-click's, the hover text, the minute, the other screen taken away and given back, the panel on the left side | Works |
| Programs, Machines, the status panel with alerts and the question before a shutdown in all seven themes; the settings window and Tasks in six (not Dark) | Can be read; hovered and chosen lines are told apart |
| The keyboard's outer frame with real Tab keys in the settings, Programs, Machines, Files and Tasks | Shown whole, never cut off |
| Glass with the blur off: a dark wallpaper, a light one, one light at the top only, and back | The menu bar and the rail turn firmer and back: within 14 s beside Explorer, 4 s as the shell |
| The Settings menu in Norwegian (PR 708) | On the screen after 0.9 s, as in English |

Not tried: Windows' blur itself (the VM draws plain white in its place whatever the wallpaper), real monitors, another scale
than 100 percent, touch, a battery.

Seen and left:

- The window bar was not see-through in Glass, though its setting names it: its window was made without transparency. Fixed the
  same evening and seen in the VM with the blur off, in all seven themes. Its ground and line end where the status panel begins,
  so the panel is the same all the way down.
- The settings window's theme box does not follow when the theme is changed from outside the window.
- As the shell, one wallpaper picture lies across both screens; Explorer shows one on each.
- "Copy long date" follows Windows' language, not Roda's.

## The Explorer-hosted list

These 13 jobs, marked ⚠ in the tables, decide how much of Windows 11 still works with Roda as the shell. For each, the
VM round answers one question: does it work, does it work after Roda starts its host, or must Roda build it?

Win+X menu, safely remove hardware, AutoPlay, the volume/brightness pop-up, other programs' toasts,
Alt+Tab, Task View, Snap, virtual desktops, Win+., the touch keyboard, touch gestures, and the Settings app.

Two more worked in the 13 Dec VM through Windows' own panels, so they are Has: Cast and Project, and Quick Settings
(890). Win+V left the list on 13 Dec, when Roda's own clipboard history opened, and notification history on 19 Dec.

19 Dec, evening, with Windows' app host: Settings, Alt+Tab, virtual desktops, other programs' toasts and Snap (Win+Left)
work; Task View does not appear. Win+X, safely remove hardware, AutoPlay, the volume/brightness pop-up, the touch
keyboard and touch gestures have not been tried with it.

## Built since 9 Dec with no row above

Not a gap, but the document did not know about them: Win alone and Ctrl+Esc through HSHELL_TASKMAN, the "hold with no
action" list for Windows shortcuts, Win+Shift+T text extractor, a CPU and RAM meter, a mouse and keyboard device item,
the Light/dark and Presenting items, a Wi-Fi scanner window and the location-block handling, search-box commands for
volume, brightness and the radios, timers and a stopwatch, the Machines panel, keep-on-top pins on title bars, and the
hiding of Windows' duplicate volume, network and battery tray icons (7105fb49). 19 Dec: swapping the top and bottom bars
or the left and right panels, and a right-click menu on the rail.

## Roadmap for what is left (19 Dec 2026)

A plan, not a schedule: nothing starts until the owner says so. Each of the 46 rows that is not Has is in exactly one
stage. Sizes are the ones on the cards in `ROADMAP.md`; "-" means no card gives one. On 24 Dec night light and the emoji
panel were built (PRs #622 and #626) and left stage D.

### Stage A: try what is built (19 rows, no new code)

First, because the results say what stages B and C still have to build. The same VM run should re-test the other rows
marked "VM re-test", and run card 915 (PowerToys with Roda as the shell) if Windows' own snapping is not enough. What has not
been tried with the app host (lock and sleep, media keys, several screens, double notifications, build 26100) belongs in
the same run.

| Row | Try | Where |
| --- | --- | --- |
| Run/RunOnce and Startup folders | Windows Security's tray program runs after sign-in | VM |
| Restart after a crash | Shift at sign-in starts Explorer | Real keyboard |
| Bar that hangs | `fault kind=hang`: Roda is ended and restarted | VM |
| Alt+F4 on the desktop | One Shut down box, every time | VM |
| Start-up speed | Time from sign-in to usable bars (498) | Real PC |
| Win key | Win+Shift+S; the key in a program run as administrator | VM |
| Snap layouts, Win+arrows | Win+Z, the maximise button, the other arrows | VM |
| Virtual desktops | As the shell: rename, the mouse wheel, move a window, show on every desktop, the per-screen desktops | VM, two screens |
| Sums, commands, windows by typing | Sleep and hibernate | Real PC |
| Middle-click new copy | Middle-click a File Explorer button; check the process list | VM |
| Drag a file over a button | The Show desktop half, on a bar with its own foot | VM |
| Clock menu tidy-up | Compare with 2420B-2426B | VM |
| Keyboard layout | With "different input method for each app window" on | VM |
| Safely remove hardware | A USB stick | Real PC |
| AutoPlay | A new drive | Real PC |
| Volume and brightness pop-up | Keys, with a working sound device | Real PC |
| Touch and touchpad gestures | Windows' swipes and those given to Roda, with Roda as the shell; a touch screen | Real touchpad |
| Screen reader names | Narrator over the bars and menus | VM |
| Screen added, removed, DPI | Unplug a real monitor, a docking station | Real PC |

### Stage B: what stands in the way of Roda as the shell (1 row)

Seven rows earlier on 19 Dec: the app host did four, and Snap moved to stage A. On 20 Dec virtual desktops moved to
stage A too: Roda's switcher shows Windows' desktops as the shell (PR #477), so Task View no longer waits for it. Still
open, with no row of its own: whether Roda also gets desktops of its own on the main screen (1862C), and the release of
the per-screen desktops.

| Order | Row | Work | Depends on | Cards, size |
| --- | --- | --- | --- | --- |
| 1 | Task View | An overview of the desktops, reusing the live pictures (`DwmThumbnail.cs`) | Built 25 Dec (4321A), to be tried in a VM | 484, 4321A |

### Stage C: decided, ready to build (10 rows)

Most used every day first.

| Order | Row | Card, size |
| --- | --- | --- |
| 1 | "Hide only when needed" (auto-hide is built). Built 25 Dec 2026, waits for a try in the VM | 933, medium |
| 2 | Own tray icon order, dead icons removed | 874, medium |
| 3 | Bluetooth pairing and connecting | 2362A, - |
| 4 | Sign for microphone, camera, location in use | 935A, 1926B, small to medium |
| 5 | Headset batteries | 935, medium |
| 6 | "This file is in use", with End task | 918, medium |
| 7 | Shell-item shortcuts in the Programs menu | 883, small |
| 8 | Tailscale and headscale in the network item | 3y, medium |
| 9 | Now Playing on the menu bar (built 25 Dec 2026) | 1927A, small |
| 10 | Minimise animation into the button | 872, medium |

### Stage D: needs the owner's decision first (6 rows)

These can be put on one decision page while A and B run.

| Row | The question |
| --- | --- |
| Most used on top of the Programs menu | Decided and built (4320A, 25 Dec 2026): a second group of icons in the strip. Tried in a VM 26 Dec; what that mended (a narrow screen, Up and Down) not yet |
| Win+X menu | Decided and built (3986A-3992A). VM 22 Dec: Win+X and Esc tried and work; right-click, Tools line, Admin lines, tools and blur not tried |
| Touch keyboard | Start Windows' own, build one, or go without? |
| Battery saver, power mode | Power mode is decided and built (899). A battery saver switch in Roda, or is the Settings link enough? |
| Accessibility toggles | Which, if any? |
| Wallpaper per screen, slideshow | Wanted at all? |

### Stage E: Later, or suggested to close (8 rows)

| Row | State |
| --- | --- |
| Word-start and loose matching | Loose matching is Later (880) |
| App Paths and PATH programs | Later (882) |
| Explorer's menu on Programs entries | Later (884) |
| Jump lists | Later, mockups first (930) |
| Mouse wheel on bar buttons | Later (875) |
| Thumbnail previews and peek | Peek is Later (931) |
| Windows' accent colour | Later (1882B) |
| Group by program on RodaBar | Suggest closing: the nearest card, grouping when crowded (906), was dropped |

Failures of the shell itself (crashes, hangs, safe mode) have their own plan in `shell-robustness.md`.
