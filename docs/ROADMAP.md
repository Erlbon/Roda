# Roda roadmap: the daily-driver (desktop) build

What is decided for Roda as an everyday Windows 11 shell, beyond what is built. RodaPE (the Ianitor rescue build) is planned in the Ianitor handover, not here. Card numbers are Erlend's decisions; the letter after a number is the option he picked. Nothing below is scheduled until he says so.

Started 3 Dec 2026. Sources: the daily-driver gap review (cards 482-500, 2 Dec), the file-search decision (item 4c, cards 821-833) and the Muelle ideas (cards 930-935, 3 Dec).

## 1. Built, waiting for a test with Roda as the logon shell (Windows 11 VM)

- 482 (455C) watchdog: restart after a crash, Explorer after a second crash within a minute, Shift at sign-in starts Explorer.
- 483 full system menu, 485 (450C) Programs menu, 489 (451A) pins, 491 a bar on every screen, 493 desktop-icon keys, 499 (452A) Win+D / Win+E, 490 + 500 (453A, 454A) Roda's own installer and updates.
- 4c (821-833) file search: RodaFind window, RodaSearchHost helper, search box in the menu bar. Test list in `roda-search\DONE.md`.

## 2. Decided Yes, depends on the VM test first

- 484 Windows Settings, Task View and the notification centre when Roda is the shell.
- 486 network, volume and battery: something to click. Network part built 4 Dec 2026 (1177A-1181C, commit f0b190f):
  the menu-bar network item in both builds, with a "Network" tick in Roda Settings on the desktop. Volume and battery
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

## 4. Later (ask again when this list is planned)

- 932 pins grouped into one icon (Muelle idea).
- 492 wallpaper and icons across screens.
- 494 virtual desktops.
- 496 light and dark, and Roda's own themes.
- 497 screen readers and keyboard-only use.

## 5. Platform

- .NET 6 to .NET 10 after the first release (403B). .NET 6 has had no security fixes since November 2024, so this should follow the release soon.
- First Roda release only on Erlend's go (219A).
