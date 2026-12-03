# Roda roadmap: the daily-driver (desktop) build

What is decided for Roda as an everyday Windows 11 shell, beyond what is built. RodaPE (the Ianitor rescue build) is planned in the Ianitor handover, not here. Card numbers are Erlend's decisions; the letter after a number is the option he picked. Nothing below is scheduled until he says so.

Started 3 Dec 2026. Sources: the daily-driver gap review (cards 482-500, 2 Dec), the file-search decision (item 4c, cards 821-833) the Muelle ideas (cards 930-935, 3 Dec) and the shell survey (cards 866-910, 4 Dec).

## 1. Built, waiting for a test with Roda as the logon shell (Windows 11 VM)

- 482 (455C) watchdog: restart after a crash, Explorer after a second crash within a minute, Shift at sign-in starts Explorer.
- 483 full system menu, 485 (450C) Programs menu, 489 (451A) pins, 491 a bar on every screen, 493 desktop-icon keys, 499 (452A) Win+D / Win+E, 490 + 500 (453A, 454A) Roda's own installer and updates.
- 4c (821-833) file search: RodaFind window, RodaSearchHost helper, search box in the menu bar. Test list in `roda-search\DONE.md`.

## 2. Decided Yes, depends on the VM test first

- 484 Windows Settings, Task View and the notification centre when Roda is the shell.
- 486 network, volume and battery: something to click. Network part built 4 Dec 2026 (1177A-1181C, commit f0b190f):
  the menu-bar network item in both builds, with a "Network" tick in Roda Settings on the desktop. Additions built the
  same day (1190A-1202A, commit 36d70e5): Renew address, Repair, the step-by-step internet check and sign-in page,
  Details, Forget, hidden networks, public DNS, Wi-Fi radio on, bands, Windows' failure reasons, WPA3-Personal; in
  RodaPE also networks remembered on the stick and a driver search in the PC's own Windows. Volume and battery
  still open.
- 487 app notifications (toasts) and their history.
- 488 Windows-key shortcuts: which ones Windows still handles.
- 498 speed on a real desktop, measured.

## 3. Decided Yes, from Muelle (3 Dec; ideas only, our own C#)

Muelle (github.com/crafter-station/Muelle, MIT) is a macOS-style dock for Windows. Nothing is copied: Muelle is Rust. Where we follow its code closely, its MIT notice goes into Roda's notices. Review: `C:\Temp\Claude\muelle-review\REVIEW.md`; cards: `C:\Temp\Claude\muelle-review\ideas.md`.

| Card | What | Effort | Note |
|---|---|---|---|
| 930 | Jump lists: right-click a program on RodaBar for its pinned and recent files and its tasks, with icons | large | First on this list. Muelle's reader (over 1,000 lines) is the model. Replaces 495's Later. |
| 931 | Window previews: hover a RodaBar button for live pictures of its windows; hover one for a full-size peek; click to switch | medium | Bring Cairo's own preview code (`TaskThumbWindow`, `TaskThumbnail`) back from the parent of `c968d87` (413), then add the peek. |
| 933 | "Hide only when needed": the bar hides only while the active window reaches under it | medium | A third mode beside always visible and auto-hide. |
| 934 | Replace a bar that has stopped responding (hung, not crashed) | medium | Extends the 482 watchdog: a timed check that Roda's windows answer, then the crash rule. |
| 935 | Menu bar: a sign when the microphone or camera is in use (and by which program); battery levels of wireless mice and headsets that report them | medium | Both parts Yes (935A). |

## 3b. Decided Yes, from the shell survey (4 Dec 2026)

Survey of the Windows 11 shell against Roda and of open-source shells and tools: `C:\Temp\Claude\roda-survey\survey.md`; cards in `C:\Temp\Claude\roda-survey\roda-shell-survey-cards.md` (each has the source file and line, licence and fix); answers `C:\Temp\Claude\roda-survey\answers-2026-12-04.md`. MIT, BSD and Apache code is ported with its notice in Roda's notices; GPL, LGPL and AGPL sources are ideas only.

| Card | What | Effort | Source |
|---|---|---|---|
| 866 | Settings > Taskbar: hide Cairo's dock options that RodaBar ignores; show each again with the card that gives it a meaning | small | Roda |
| 867 | RodaBar auto-hide (honour the display-mode setting); keep the bar shown while its own menu is open. Before 933 | medium | ManagedShell; RetroBar (Apache) |
| 868 | Middle-click a bar button: new copy (setting: or close); Shift reverses; Ctrl+Shift+click as administrator | small | RetroBar (Apache) |
| 869 | Drag a file over a bar button: that window comes forward; the same on Show desktop | small | RetroBar `DelayedActivationHandler` (Apache) |
| 870 | Progress strip and badge on bar buttons | medium | ManagedShell data; RetroBar (Apache) |
| 871 | End task, then Move and Size, on a bar button's menu (never Roda's own process) | small | RetroBar (Apache) |
| 872 | Minimise animation into the button (`GetButtonRect`); check `CanMinimize` first. VM test | medium | RetroBar, Cairo branch remove-noactivate (Apache) |
| 873 | Pins: drop a program or file on the bar to pin; drag to reorder | medium | RetroBar (Apache) |
| 874 | Tray: own icon order by drag, kept; icons of dead programs removed | medium | RetroBar (Apache); Seelen (idea) |
| 877 | After Explorer restarts: re-initialise the window list, re-read the shell flag | small | RetroBar `ExplorerMonitor` (Apache) |
| 878 | Programs menu: often-used programs first (own launch count plus Windows' UserAssist counts); "Most used" on top | medium | Open-Shell (MIT), rofi (MIT) |
| 879 | Programs menu: match the start of each word, every typed word must match | small | Open-Shell `MatchTextInt` (MIT) |
| 881 | Type-to-find also finds Windows Settings pages by name. After 484's test | medium | Flow Launcher `WindowsSettings.json` (MIT) |
| 883 | Resolve MSI-advertised and shell-item shortcuts, so every installed program is listed | small | ManagedShell `ShellLinkHelper.GetLinkTarget`; Cairo branch better-link-target (Apache) |
| 885 | Switch user in the system menu | small | Roda |
| 887 | Per-program volume and default output device in 486's volume panel | large | EarTrumpet (MIT, keep its exclusion clause) |
| 888 | Scroll on the volume item changes the volume; volume events instead of the polling timer | small | Core Audio (documented) |
| 889 | Wi-Fi list and connect. **Already covered** by the network item built 4 Dec (f0b190f, 1177A-1181C); ManagedNativeWifi (MIT) only if WPA3 or enterprise joining is wanted later | - | - |
| 890 | Test tool in the VM round: do Windows' own network, volume, battery, clock and Quick Settings panels open from Roda (URI route, then the shell's experience managers); use what works | medium | ExplorerPatcher (idea, GPL) |
| 894 | 487's design: do-not-disturb switch on the clock, automatic in full screen, urgent ones pass, history capped, same tag replaces | small | dunst (BSD-3) |
| 897 | Keyboard-layout item reads the focused thread (`GetGUIThreadInfo`): right layout in Teams, WebView2, new Notepad | small | ManagedShell 5e19e4d (Apache) |
| 898 | Week numbers (`W`, `WW`) in the clock formats; only unquoted W is replaced | small | Cairo 3d657f1 (Apache) |
| 900 | Recycle Bin icon on the desktop: full / empty, Open, Empty | small | documented shell calls; YASB (MIT) |
| 901 | Alt+F4 on the empty desktop opens Shut down every time; one box only | small | Cairo 5f1b985 (Apache) |
| 902 | VM round also checks: Win+K, Win+P, safely-remove icon, dead tray icons, Win+V, volume pop-up, Win+arrow snap, permission to read notifications (decides 487), 890's routes | small | - |
| 903 | Win+1..9 (488): Shift+Win+N starts a new copy; Win+N on the window in front minimises it | small | RetroBar (Apache) |
| 907 | ManagedShell 0.0.337 to 0.0.374 (mixed-DPI second screen as shell, DeferWorkArea, separate window list per bar); five `GWL_*` call sites change. Before the VM round | medium | ManagedShell (Apache) |
| 908 | Screen-list reset looks for `screens` and `s_screens` (needed for .NET 10) | small | Cairo 6306375 (Apache) |

## 4. Later (ask again when this list is planned)

- 932 pins grouped into one icon (Muelle idea).
- From the shell survey (4 Dec): 875 mouse wheel on bar buttons; 876 Show desktop per screen; 880 typo-tolerant matching; 882 App Paths and PATH programs; 884 Explorer's right-click menu on Programs entries; 886 Update and restart, Advanced restart; 891 Bluetooth on/off and connect; 892 brightness; 893 now playing and media keys; 895 keep awake; 896 own clipboard history (only if Win+V fails); 899 power mode; 904 window grid; 905 saved layouts; 906 group windows when crowded; 909 RodaBar's words in the language tables; 910 script-driven menu-bar items.
- 492 wallpaper and icons across screens.
- 494 virtual desktops.
- 496 light and dark, and Roda's own themes.
- 497 screen readers and keyboard-only use.

## 5. Platform

- .NET 6 to .NET 10 after the first release (403B). .NET 6 has had no security fixes since November 2024, so this should follow the release soon.
- First Roda release only on Erlend's go (219A).
